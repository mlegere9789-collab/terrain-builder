using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixAD;

/// <summary>
/// AD-3: postal codes of the countries that GeoNames does not give (Israel, Saudi Arabia, Egypt, Nigeria, Kuwait, Malta), read from the places of Overture Maps by tools/postal/read_overture_postcodes.py. The expected
/// positions are the rows of tools/postal/overture_postcodes.tsv (the file the table was built from), read by the test, not the bundled table.
/// </summary>
[Collection("Localization")]
public sealed class FixADPostalTests
{
	private static readonly string[] Countries = { "EG", "IL", "KW", "MT", "NG", "SA" };

	private static List<string[]> Rows()
	{
		string path = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("tools", "postal", "overture_postcodes.tsv");
		return File.ReadAllLines(path).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('|')).ToList();
	}

	private static string Typed(string iso, string code)
	{
		// Malta writes the code with a space after the three letters
		return (iso == "MT" ? code.Substring(0, 3) + " " + code.Substring(3) : code) + " " + iso.ToLowerInvariant();
	}

	[Fact]
	public void TheSourceFileStatesItsReleaseAndOnlyPermissiveLicences()
	{
		string head = File.ReadLines(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("tools", "postal", "overture_postcodes.tsv")).First();
		Assert.StartsWith("#|overture places 2026-12-16.0|licences of the records read: ", head);
		Assert.EndsWith("rejected (not in the permitted list): none", head);
		string licences = head.Split('|')[2].Substring("licences of the records read: ".Length);
		foreach (string l in licences.Split(','))
		{
			Assert.Contains(l.Split('=')[0], new[] { "CDLA-Permissive-2.0", "Apache-2.0", "CC0-1.0", "CC-BY-4.0" });
		}
		List<string[]> rows = Rows();
		foreach (string iso in Countries)
		{
			Assert.True(rows.Count(r => r[0] == iso) >= 250, iso + " has " + rows.Count(r => r[0] == iso) + " codes");
		}
		// every code is carried by at least three places, and none is a filler
		Assert.All(rows, r => Assert.True(int.Parse(r[4], CultureInfo.InvariantCulture) >= 3 && r[1].Distinct().Count() > 1));
	}

	[Fact]
	public void EveryCountryOfTheFileIsInTheTableWithAllItsCodes()
	{
		List<string[]> rows = Rows();
		foreach (string iso in Countries)
		{
			int n = rows.Count(r => r[0] == iso);
			Assert.Equal(n, PostalCodes.RowsOf(iso));
		}
	}

	[Fact]
	public void ACodeTypedWithItsCountryResolvesToTheCentreOfItsPlaces_ForEveryCountryOfTheFile()
	{
		Localization.French = false;
		List<string[]> rows = Rows();
		int checkedCodes = 0;
		foreach (string iso in Countries)
		{
			List<string[]> mine = rows.Where(r => r[0] == iso).ToList();
			for (int i = 0; i < mine.Count; i += Math.Max(1, mine.Count / 60))
			{
				string[] r = mine[i];
				string typed = Typed(iso, r[1]);
				PlaceFix f;
				Msg e;
				Assert.True(PlaceParser.TryParse(typed, out f, out e), typed + " was not understood: " + (e == null ? "" : e.ToString()));
				Assert.Equal(PlaceKind.PostalCode, f.Kind);
				Assert.Equal(iso, f.Country);
				double lat = double.Parse(r[2], CultureInfo.InvariantCulture), lon = double.Parse(r[3], CultureInfo.InvariantCulture);
				Assert.True(Math.Abs(f.Lat - lat) < 0.002 && Math.Abs(f.Lon - lon) < 0.002, typed + ": " + f.Lat + ", " + f.Lon + " against " + lat + ", " + lon);
				checkedCodes++;
			}
		}
		Assert.True(checkedCodes >= 300, "checked " + checkedCodes);
	}

	[Fact]
	public void AMalteseCodeNeedsNoCountryWordBecauseItsShapeTellsTheCountry()
	{
		Localization.French = false;
		string[] r = Rows().First(x => x[0] == "MT");
		PlaceFix f;
		Msg e;
		string typed = r[1].Substring(0, 3) + " " + r[1].Substring(3);
		Assert.True(PlaceParser.TryParse(typed, out f, out e), typed + ": " + (e == null ? "" : e.ToString()));
		Assert.Equal("MT", f.Country);
		Assert.Empty(f.Warnings);
	}

	[Fact]
	public void TheCoverageDocumentNamesTheSixCountriesAndTheirSource()
	{
		string doc = File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("docs", "POSTAL_COVERAGE.md"));
		foreach (string iso in Countries)
		{
			Assert.Matches(@"\| [^|]+ \(" + iso + @"\) \| \d+ \| every code \(Overture Maps places", doc);
		}
		Assert.Contains("CDLA-Permissive-2.0", doc);
		Assert.Contains("Qatar", doc);
		Assert.Contains("United Arab Emirates", doc);
	}
}
