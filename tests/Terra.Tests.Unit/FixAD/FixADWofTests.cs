using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixAD;

/// <summary>
/// AD-3: the villages of GeoNames that Who's On First carries (records below 500 inhabitants, 250 country repositories read through codeload.github.com) are in the list for the countries where OpenStreetMap is thin.
/// The cases are villages typed as a person types them; the positions are the GeoNames records. The numbers of the coverage document (per country and in total) are those of the file, and the document says
/// which hosts were reached and which were refused.
/// </summary>
[Collection("Localization")]
public sealed class FixADWofTests
{
	private const double ToleranceKm = 1.0;

	[Fact]
	public void TheCasesAreFiftyVillagesOfTwentyFiveCountries()
	{
		List<object[]> cases = FixADWofCases.Villages().ToList();
		Assert.Equal(50, cases.Count);
		Assert.True(cases.Select(c => (string)c[1]).Distinct().Count() >= 25);
	}

	[Theory]
	[MemberData(nameof(FixADWofCases.Villages), MemberType = typeof(FixADWofCases))]
	public void AVillageOfGeoNamesTypedWithItsCountryIsInTheListAtItsPosition(string typed, string iso, double lat, double lon, string name)
	{
		Localization.French = false;
		IReadOnlyList<GazetteerPlace> found = PlaceNames.Lookup(typed);
		Assert.True(found.Any(p => p.Iso2 == iso && FixADTownTests.Km(p.Lat, p.Lon, lat, lon) <= ToleranceKm), typed + ": no place within " + ToleranceKm + " km of " + lat + ", " + lon + "; found " + string.Join(" | ", found.Take(5).Select(p => p + " " + p.Lat + "," + p.Lon)));
		PlaceFix fix;
		Msg error;
		if (PlaceParser.TryParse(typed, out fix, out error))
		{
			Assert.Equal(iso, fix.Country);
			Assert.True(FixADTownTests.Km(fix.Lat, fix.Lon, lat, lon) <= ToleranceKm || (fix.Warnings.Count == 1 && fix.Warnings[0].Code == "I1411"), typed + " resolved elsewhere and said nothing");
		}
		else
		{
			Assert.Equal("E1410", error.Code);
			Assert.Contains(PlaceParser.Choices(typed), c => c.Fix.Country == iso && FixADTownTests.Km(c.Fix.Lat, c.Fix.Lon, lat, lon) <= ToleranceKm);
		}
	}

	[Fact]
	public void TheCoverageDocumentHasTheWhosOnFirstColumnAndItsNumbersAreTheFilesNumbers()
	{
		string doc = File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("docs", "PLACES_COVERAGE.md"));
		Assert.Contains("| Country | Overture rows | repeats | English forms | GeoNames | GNIS kept | Who's On First kept | hand-made | one place | bundled |", doc);
		long wof = 0;
		foreach (Match m in Regex.Matches(doc, @"^\| .+? \(([A-Z]{2})\) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \|$", RegexOptions.Multiline | RegexOptions.CultureInvariant))
		{
			wof += long.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture);
			Assert.Equal(Gazetteer.CountOf(m.Groups[1].Value), int.Parse(m.Groups[10].Value, CultureInfo.InvariantCulture));
		}
		Assert.True(wof > 500_000, "Who's On First rows kept: " + wof);
		// the second table says how the rows were read, country by country, and the totals agree
		long kept = 0;
		foreach (Match m in Regex.Matches(doc, @"^\| .+? \(([A-Z]{2})\) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \|$", RegexOptions.Multiline | RegexOptions.CultureInvariant))
		{
			int read = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), same = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), near = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture), outside = int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture), unusable = int.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture), k = int.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture);
			Assert.Equal(read, same + near + outside + unusable + k);
			kept += k;
		}
		Assert.Equal(wof, kept);
	}

	[Fact]
	public void TheDocumentListsTheHostsThatWereReachedAndTheOnesThatWereRefused_AndSaysItIsNotComplete()
	{
		string doc = File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("docs", "PLACES_COVERAGE.md"));
		Assert.Contains("No claim of completeness", doc);
		foreach (string host in new[] { "codeload.github.com", "raw.githubusercontent.com", "registry.npmjs.org", "pypi.org", "download.geonames.org", "dist.whosonfirst.org", "www.wikidata.org", "dr5hn/countries-states-cities-database" })
		{
			Assert.Contains(host, doc);
		}
		string notices = File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("docs", "THIRD-PARTY-NOTICES.md"));
		Assert.Contains("Who's On First", notices);
		Assert.Contains("Overture Maps", notices);
		string sources = File.ReadAllText(Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("tools", "gazetteer", "WOF_SOURCES.txt"));
		Assert.True(sources.Split('\n').Count(l => l.Length > 0 && l[0] != '#') >= 240);
	}
}
