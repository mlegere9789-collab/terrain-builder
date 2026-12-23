using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// The list of places holds the named places of every country whatever their size (fix round Y): villages and hamlets resolve with the coordinates of the GeoNames rows, a small town such as Rutland, Massachusetts
/// resolves by its name and by its postal code, a name with no qualifier and several places is a list, and the number of places of each country is the number the coverage document states.
/// </summary>
[Collection("Localization")]
public sealed class FixYPlacesTests
{
	private static bool Near(GazetteerPlace p, double lat, double lon)
	{
		return Math.Abs(p.Lat - lat) < 0.2 && Math.Abs(p.Lon - lon) < 0.2;   // a row of two sources within 15 km is one place: the list keeps one position of it
	}

	[Theory]
	[MemberData(nameof(FixYVillageCases.Villages), MemberType = typeof(FixYVillageCases))]
	public void AVillageOrHamletTypedWithItsStateOrCountryIsInTheListAtTheGeoNamesPosition(string typed, string iso, double lat, double lon, string name)
	{
		Localization.French = false;
		IReadOnlyList<GazetteerPlace> found = PlaceNames.Lookup(typed);
		Assert.True(found.Any(p => p.Iso2 == iso && Near(p, lat, lon)), typed + " (" + iso + ") is not in the list at " + lat + ", " + lon + "; found " + string.Join(" | ", found.Take(5).Select(p => p + " " + p.Lat + "," + p.Lon)));
		// the box resolves it to that place, or to a place of a higher kind with the same name (a town among villages), and then it says so (I1411), or it shows a list: never a silent pick
		PlaceFix fix;
		Msg error;
		if (PlaceParser.TryParse(typed, out fix, out error))
		{
			Assert.Equal(iso, fix.Country);
			bool same = Math.Abs(fix.Lat - lat) < 0.2 && Math.Abs(fix.Lon - lon) < 0.2;
			Assert.True(same || (fix.Warnings.Count == 1 && fix.Warnings[0].Code == "I1411"), typed + " resolved to " + fix.Lat + ", " + fix.Lon + " and said nothing");
		}
		else
		{
			Assert.Equal("E1410", error.Code);
		}
	}

	[Fact]
	public void RutlandMassachusettsIsFoundByItsNameAndByItsPostalCode()
	{
		Localization.French = false;
		foreach (string typed in new[] { "rutland, ma", "Rutland, Massachusetts", "Rutland MA", "RUTLAND , MASSACHUSETTS, USA", "rutland ma 01543", "Rutland, MA 01543", "01543 us", "us 01543", "01543, USA" })
		{
			PlaceFix f;
			Msg e;
			Assert.True(PlaceParser.TryParse(typed, out f, out e), typed + ": " + (e == null ? "" : e.ToString()));
			Assert.Equal("US", f.Country);
			Assert.True(Math.Abs(f.Lat - 42.37) < 0.03 && Math.Abs(f.Lon + 71.95) < 0.05, typed + " -> " + f.Lat + ", " + f.Lon);
			Assert.Contains("Massachusetts", f.FullName);
		}
		// the number alone: the countries that use it, as a list, with the United States among them
		PlaceFix g;
		Msg e2;
		Assert.False(PlaceParser.TryParse("01543", out g, out e2));
		Assert.Equal("E1410", e2.Code);
		Assert.Contains(PlaceParser.Choices("01543"), c => c.Fix.Country == "US" && c.Display.Contains("Rutland"));
		// the hamlets and the districts of the town, from the US gazetteer
		Assert.Equal("Massachusetts", Regions.Find("US", Fix("West Rutland, MA").Label.Split(',')[1].Trim()).Name);
		Assert.Contains("Massachusetts", Fix("North Rutland, MA").FullName);
		// a bare name that many places share is a list, and the town is in it or one qualifier away
		Msg list;
		PlaceFix none;
		Assert.False(PlaceParser.TryParse("rutland", out none, out list));
		Assert.Equal("E1410", list.Code);
		Assert.InRange(list.Evidence.Split(new[] { " | " }, StringSplitOptions.None).Length, 2, PlaceParser.MaxChoices + 1);
		Assert.Contains(PlaceNames.Lookup("rutland"), p => p.Region == "MA");
	}

	private static PlaceFix Fix(string text)
	{
		PlaceFix f;
		Msg e;
		Assert.True(PlaceParser.TryParse(text, out f, out e), text + ": " + (e == null ? "" : e.ToString()));
		return f;
	}

	[Fact]
	public void ACountryPlaceThatIsInNoTableIsOneShortLineWithTheOnlineSearchTip()
	{
		Localization.French = false;
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("Xyzzyville, MA", out f, out e));
		Assert.Equal("E1041", e.Code);
		string text = e.ToString();
		Assert.Contains("Online place search", text);
		Assert.True(text.Length < 230, text);
	}

	[Fact]
	public void EveryNameOfTheListIsFoundInTheShardThatTheBuilderPutItIn()
	{
		// the key of a name (and so its shard) is computed by the builder (Python) and by the program (C#): a sample of places, among them every non-Latin script, is looked up by name and found
		List<GazetteerPlace> sample = GazetteerSample.Every25th.Where((p, i) => i % 120 == 0).ToList();
		sample.AddRange(GazetteerSample.Every25th.Where(p => p.Name.Any(c => c > 0x2ff)).Take(150));
		sample.AddRange(GazetteerSample.Every25th.Where(p => p.Name.Any(c => c > 0x7f && c < 0x250)).Take(150));
		Assert.True(sample.Count > 300);
		foreach (GazetteerPlace p in sample.OrderBy(q => Gazetteer.ShardOf(Gazetteer.Key(q.Name)), StringComparer.Ordinal))
		{
			Assert.True(Gazetteer.Find(p.Name).Any(q => q.Iso2 == p.Iso2 && Math.Abs(q.Lat - p.Lat) < 1e-9 && Math.Abs(q.Lon - p.Lon) < 1e-9), p.Name + " (" + p.Iso2 + ") is not found by its name in shard " + Gazetteer.ShardOf(Gazetteer.Key(p.Name)));
		}
	}

	[Fact]
	public void TheNumberOfPlacesOfEveryCountryIsTheNumberTheCoverageDocumentStates()
	{
		string doc = SourceTree.Read("docs/PLACES_COVERAGE.md");
		Dictionary<string, int[]> rows = new Dictionary<string, int[]>(StringComparer.Ordinal);
		foreach (Match m in Regex.Matches(doc, @"^\| .+? \(([A-Z]{2})\) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \|$", RegexOptions.Multiline | RegexOptions.CultureInvariant))
		{
			rows[m.Groups[1].Value] = Enumerable.Range(2, 9).Select(i => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture)).ToArray();
		}
		Assert.Equal(Gazetteer.CountsByCountry.Count, rows.Count);
		long total = 0, overture = 0;
		foreach (KeyValuePair<string, int> kv in Gazetteer.CountsByCountry)
		{
			int[] r = rows[kv.Key];   // overture, repeats, english forms, geonames, gnis kept, Who's On First kept (round AD), hand-made, one place, bundled
			Assert.Equal(r[8], kv.Value);
			Assert.Equal(r[0] - r[1] + r[2] + r[3] + r[4] + r[5] + r[6] - r[7], r[8]);
			Assert.True(r[8] >= r[3] - r[7], kv.Key + ": the GeoNames rows are bundled (a place that two sources name is kept once)");
			total += kv.Value;
			overture += r[0];
		}
		Assert.Equal(Gazetteer.Count, total);
		Assert.Contains(overture.ToString("N0", CultureInfo.InvariantCulture) + " places of the world", doc);
		Assert.True(Gazetteer.CountOf("US") > 250_000 && Gazetteer.CountOf("IN") > 300_000 && Gazetteer.CountOf("CN") > 100_000 && Gazetteer.CountOf("BR") > 100_000, "the larger countries are full");
		Assert.True(Gazetteer.CountsByCountry.Count >= 220);
		// the sources and their licences are named, with the hash of every file read
		Assert.Contains("76aa551488ef9e04b932d1c749ea2096dc47a280baab727be394a168a5314b4b", doc);
		Assert.Contains("070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c", doc);
		Assert.Contains("b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4", doc);
		Assert.Contains("ODbL", doc);
		string notices = SourceTree.Read("docs/THIRD-PARTY-NOTICES.md");
		Assert.Contains("`places.bin`", notices);
		Assert.Contains("Overture Maps", notices);
		Assert.Contains("OpenStreetMap contributors", notices);
		Assert.Contains("GNIS", notices);
	}

	[Fact]
	public void TheMainCountriesAreBundledInFull_NothingIsDownloaded()
	{
		foreach (string iso in new[] { "US", "CA", "GB", "IE", "AU", "NZ", "DE", "FR", "ES", "IT", "NL", "BR", "MX", "IN", "NG", "PL", "JP", "ZA", "KE", "AR", "CL", "CO" })
		{
			Assert.True(Gazetteer.CountOf(iso) > 1000, iso + " " + Gazetteer.CountOf(iso));
		}
		string code = SourceTree.Read("src/Terra.AnyPlace/Gazetteer.cs");
		Assert.DoesNotContain("HttpClient", code);
		Assert.DoesNotContain("https://", code.Replace("https://docs.overturemaps.org", ""));
	}
}
