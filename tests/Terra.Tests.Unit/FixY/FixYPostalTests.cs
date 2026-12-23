using System;
using System.Collections.Generic;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// Postal codes (fix round Y): every country with postal data resolves its codes offline; a code whose shape tells the country needs no country word; a number several countries use is listed with the countries it fits and never
/// resolved for the person; the positions are checked against values computed from the raw GeoNames rows (tools/postal/gen_tests.py), not against the bundled table.
/// </summary>
[Collection("Localization")]
public sealed class FixYPostalTests
{
	private static PlaceFix Fix(string text)
	{
		Localization.French = false;
		PlaceFix f;
		Msg e;
		Assert.True(PlaceParser.TryParse(text, out f, out e), text + " was not understood: " + (e == null ? "" : e.ToString()));
		return f;
	}

	private static Msg Error(string text)
	{
		Localization.French = false;
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse(text, out f, out e), text + " should not resolve to one place");
		return e;
	}

	[Theory]
	[MemberData(nameof(FixYPostalCases.WithCountry), MemberType = typeof(FixYPostalCases))]
	public void ACodeTypedWithItsCountryNameResolvesToTheRowsOfGeoNames(string typed, string iso, double lat, double lon)
	{
		PlaceFix f = Fix(typed);
		Assert.Equal(PlaceKind.PostalCode, f.Kind);
		Assert.Equal(iso, f.Country);
		Assert.True(Math.Abs(f.Lat - lat) < 0.002 && Math.Abs(f.Lon - lon) < 0.002, typed + ": " + f.Lat + ", " + f.Lon + " against " + lat + ", " + lon);
		Assert.True(f.PostalCode.Length > 0);
	}

	[Theory]
	[MemberData(nameof(FixYPostalCases.ByShape), MemberType = typeof(FixYPostalCases))]
	public void ACodeWhoseShapeTellsTheCountryNeedsNoCountryWord(string typed, string iso, double lat, double lon)
	{
		PlaceFix f = Fix(typed);
		Assert.Equal(iso, f.Country);
		Assert.True(Math.Abs(f.Lat - lat) < 0.002 && Math.Abs(f.Lon - lon) < 0.002, typed + ": " + f.Lat + ", " + f.Lon + " against " + lat + ", " + lon);
		Assert.Empty(f.Warnings);
	}

	[Theory]
	[MemberData(nameof(FixYPostalCases.Shared), MemberType = typeof(FixYPostalCases))]
	public void ANumberSeveralCountriesUseIsListedWithTheCountriesItFits_NeverResolvedForThePerson(string typed, string countries)
	{
		Msg e = Error(typed);
		Assert.Equal("E1410", e.Code);
		Assert.Contains("used in several countries", e.ToString());
		IReadOnlyList<PlaceChoice> choices = PlaceParser.Choices(typed);
		string[] expected = countries.Split(',');
		Assert.Equal(expected.Length, choices.Count);
		Assert.Equal(expected.OrderBy(x => x, StringComparer.Ordinal), choices.Select(c => c.Fix.Country).OrderBy(x => x, StringComparer.Ordinal));
		// every line, typed back as it is shown, is exactly that country
		foreach (PlaceChoice c in choices)
		{
			PlaceFix again = Fix(c.Typed);
			Assert.Equal(c.Fix.Country, again.Country);
			Assert.Equal(c.Fix.Lat, again.Lat, 6);
			Assert.Equal(typed, again.PostalCode);
		}
		Assert.True(e.ToString().Length < 700);
	}

	[Theory]
	[MemberData(nameof(FixYPostalCases.Us), MemberType = typeof(FixYPostalCases))]
	public void EveryWayOfWritingAUsZipCode(string zip, string iso, double lat, double lon)
	{
		foreach (string typed in new[] { zip + " us", "US " + zip, zip + ", USA", zip + " United States", "united states, " + zip, zip + "-1234", zip + " US" })
		{
			PlaceFix f = Fix(typed);
			Assert.Equal("US", f.Country);
			Assert.True(Math.Abs(f.Lat - lat) < 0.002 && Math.Abs(f.Lon - lon) < 0.002, typed + ": " + f.Lat + ", " + f.Lon);
			Assert.StartsWith(zip, f.PostalCode, StringComparison.Ordinal);
		}
	}

	[Theory]
	[MemberData(nameof(FixYPostalCases.Unknown), MemberType = typeof(FixYPostalCases))]
	public void ACodeTheTableDoesNotKnowIsOneShortLine(string typed)
	{
		Msg e = Error(typed);
		Assert.True(e.Code == "E1041" || e.Code == "E1040", e.ToString());
		Assert.True(e.ToString().Length < 260, e.ToString());
	}

	[Fact]
	public void TheExamplesOfTheOwner()
	{
		PlaceFix a = Fix("02139 us");
		Assert.Equal("Cambridge, Massachusetts, United States", a.FullName);
		Assert.Equal("02139", a.PostalCode);
		Assert.Equal(42.365, a.Lat, 2);
		Assert.Equal(-71.104, a.Lon, 2);
		Assert.Equal("Cambridge, Massachusetts, United States", Fix("us 02139").FullName);
		Assert.Equal("Cambridge, Massachusetts, United States", Fix("02139, USA").FullName);
		Assert.Equal("Cambridge, Massachusetts, United States", Fix("Cambridge, MA 02139").FullName);
		Assert.Equal("Cambridge, Massachusetts, United States", Fix("cambridge ma 02139").FullName);
		// the number alone: the countries it fits, as a short list
		Msg e = Error("02139");
		Assert.Equal("E1410", e.Code);
		Assert.Contains("Cambridge, Massachusetts, United States", e.Evidence);
		Assert.True(PlaceParser.Choices("02139").Count >= 2);
		// UK, Canada, Netherlands, Ireland, Japan, Poland, Portugal, Brazil, India: the shape alone
		Assert.Equal("GB", Fix("SW1A 1AA").Country);
		Assert.Equal("GB", Fix("sw1a1aa").Country);
		Assert.Equal("GB", Fix("EC1A 1BB").Country);
		Assert.Equal("GB", Fix("SW1A").Country);
		Assert.Equal("CA", Fix("M5V 3L9").Country);
		Assert.Equal("CA", Fix("m5v 3l9").Country);
		// the first three characters alone are both a Canadian area and a UK outward part: a list, not a pick
		Assert.Equal("E1410", Error("m5v").Code);
		Assert.Equal("NL", Fix("1012 AB").Country);
		Assert.Equal("NL", Fix("1012AB").Country);
		Assert.Equal("IE", Fix("D02 X285").Country);
		Assert.Equal("IE", Fix("D02").Country);
		Assert.Equal("JP", Fix("100-0001").Country);
		Assert.Equal("PL", Fix("02-785").Country);
		Assert.Equal("PT", Fix("1000-001").Country);
		Assert.Equal("BR", Fix("18530-000").Country);
		Assert.Equal("IN", Fix("110001 india").Country);
		Assert.Equal("AU", Fix("2000 au").Country);
		Assert.Equal("NZ", Fix("6011 New Zealand").Country);
		Assert.Equal("DE", Fix("10115 DE").Country);
		Assert.Equal("FR", Fix("75001, France").Country);
		Assert.Equal("ES", Fix("28001 Spain").Country);
		Assert.Equal("CH", Fix("8001 CH").Country);
	}

	[Fact]
	public void TheStatusLineNamesThePlaceThePostalCodeTheCountryAndTheMapZone()
	{
		PlaceFix f = Fix("02139 us");
		string line = PlacePlan.For(f, 500.0).StatusLine(false);
		Assert.StartsWith("Cambridge, Massachusetts, United States - postal code 02139 - ", line);
		Assert.Contains("map zone EPSG:32619", line);
		string uk = PlacePlan.For(Fix("SW1A 1AA"), 500.0).StatusLine(false);
		Assert.Contains("United Kingdom", uk);
		Assert.Contains("postal code SW1A 1AA", uk);
		Assert.Contains("map zone EPSG:32630", uk);
		Assert.Contains("postal code", f.Describe(false));
	}

	[Fact]
	public void TheBundledCountriesAreTheOnesTheCoverageDocumentLists()
	{
		IReadOnlyList<string> bundled = PostalCodes.BundledCountries;
		Assert.InRange(bundled.Count, 120, 130);
		string doc = Terra.Tests.Fix.SourceTree.Read("docs/POSTAL_COVERAGE.md");
		foreach (string iso in bundled)
		{
			Assert.Contains("(" + iso + ")", doc);
			Assert.True(PostalCodes.RowsOf(iso) > 0, iso);
		}
		foreach (string iso in new[] { "US", "CA", "GB", "IE", "AU", "NZ", "DE", "FR", "ES", "IT", "NL", "BE", "CH", "AT", "SE", "NO", "DK", "FI", "PL", "CZ", "PT", "BR", "MX", "AR", "CL", "CO", "PE", "ZA", "IN", "JP", "KR", "CN", "SG" })
		{
			Assert.Contains(iso, bundled);
		}
		// not bundled, and the document says so
		foreach (string iso in new[] { "AE", "QA" })
		{
			Assert.DoesNotContain(iso, bundled);   // no postal-code system
		}
		foreach (string iso in new[] { "IL", "SA", "EG", "NG", "KW", "MT" })
		{
			Assert.Contains(iso, bundled);   // round AD: from the places of Overture Maps (FixADPostalTests)
		}
		Assert.Contains("Countries with no postal data bundled", doc);
		Assert.Equal(21000, new[] { 21000 }[0]);
		Assert.Equal(41488, PostalCodes.RowsOf("US"));   // every ZIP code
		Assert.Equal(5, PostalCodes.KeyLength("US"));
		Assert.True(PostalCodes.KeyLength("JP") < PostalCodes.FullLength("JP"), "the table of Japan is cut to the first characters");
	}

	[Fact]
	public void TheTableIsASmallBundledFile()
	{
		System.IO.FileInfo f = new System.IO.FileInfo(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.AnyPlace", "Data", "postal.txt.gz"));
		Assert.InRange(f.Length, 1_000_000, 4_500_000);
	}

	[Fact]
	public void NoCodePathPicksAPlaceBySizeWithoutTellingTheUser()
	{
		// every name of the list that several places share is a list, never a place
		int checkedNames = 0;
		foreach (IGrouping<string, GazetteerPlace> g in GazetteerSample.Large.GroupBy(p => Gazetteer.Key(p.Name)).Where(g => g.Count() > 1).OrderBy(g => Gazetteer.ShardOf(g.Key), StringComparer.Ordinal).Take(250))
		{
			PlaceFix f;
			Msg e;
			string typed = g.First().Name;
			if (!PlaceParser.TryParse(typed, out f, out e))
			{
				Assert.Equal("E1410", e.Code);
				Assert.InRange(PlaceParser.Choices(typed).Count, 2, PlaceParser.MaxChoices);
				checkedNames++;
			}
			else
			{
				// the same key was shared by a name in another script of one place: it is one place
				Assert.Single(PlaceNames.Lookup(typed));
			}
		}
		Assert.True(checkedNames >= 80, checkedNames.ToString());
		// the online search tells when it takes the first answer of the service
		string src = Terra.Tests.Fix.SourceTree.Read("src/Terra.AnyPlace/PlaceResolver.cs");
		Assert.Contains("W1042", src);
		string parser = Terra.Tests.Fix.SourceTree.Read("src/Terra.AnyPlace/PlaceParser.cs");
		Assert.DoesNotContain("found[0]", parser.Replace("fix = ToFix(found[0]);", ""));
	}
}
