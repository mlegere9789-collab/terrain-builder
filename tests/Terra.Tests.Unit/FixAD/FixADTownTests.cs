using System;
using System.Collections.Generic;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixAD;

/// <summary>
/// AD-1: 50 more small towns (1,000 to 30,000 inhabitants, 25 countries, none of the 148 of FixYVillageCases) typed as a person types them (name and state or country).
/// Expected positions are the GeoNames cities500 rows of the PyPI wheel geonamescache 3.0.2 (CC BY 4.0), listed by geonameid in FixADTownCases.
/// Tolerance: <see cref="ToleranceKm"/> km. GeoNames is also one of the sources of places.bin, so this checks the name, the qualifier, the country and the kind rules of the place box
/// against the published rows, not the independence of the position data (the rows of a place that another source also names are bundled once, GeoNames winning).
/// </summary>
[Collection("Localization")]
public sealed class FixADTownTests
{
	public const double ToleranceKm = 3.0;

	internal static double Km(double lat1, double lon1, double lat2, double lon2)
	{
		double dy = (lat2 - lat1) * 111.195;
		double dx = (lon2 - lon1) * 111.195 * Math.Cos((lat1 + lat2) * 0.5 * Math.PI / 180.0);
		return Math.Sqrt(dx * dx + dy * dy);
	}

	[Fact]
	public void TheCasesAreFiftyTownsOfAtLeastTwentyFiveCountriesAndNoneIsOneOfTheEarlierVillageCases()
	{
		List<object[]> cases = FixADTownCases.Towns().ToList();
		Assert.Equal(50, cases.Count);
		Assert.True(cases.Select(c => (string)c[1]).Distinct().Count() >= 25);
		Assert.Equal(50, cases.Select(c => (string)c[0]).Distinct().Count());
		HashSet<string> earlier = new HashSet<string>(Terra.Tests.FixY.FixYVillageCases.Villages().Select(c => (string)c[1] + "|" + Gazetteer.Key((string)c[4])));
		foreach (object[] c in cases)
		{
			Assert.DoesNotContain((string)c[1] + "|" + Gazetteer.Key((string)c[4]), earlier);
		}
	}

	[Theory]
	[MemberData(nameof(FixADTownCases.Towns), MemberType = typeof(FixADTownCases))]
	public void ATownTypedWithItsStateOrCountryResolvesToItsGeoNamesPositionOrIsOneClickInTheList(string typed, string iso, double lat, double lon, string name)
	{
		Localization.French = false;
		IReadOnlyList<GazetteerPlace> found = PlaceNames.Lookup(typed);
		Assert.True(found.Any(p => p.Iso2 == iso && Km(p.Lat, p.Lon, lat, lon) <= ToleranceKm), typed + " (" + iso + "): no place of the list within " + ToleranceKm + " km of " + lat + ", " + lon + "; found " + string.Join(" | ", found.Take(5).Select(p => p + " " + p.Lat + "," + p.Lon)));
		PlaceFix fix;
		Msg error;
		if (PlaceParser.TryParse(typed, out fix, out error))
		{
			Assert.Equal(iso, fix.Country);
			bool near = Km(fix.Lat, fix.Lon, lat, lon) <= ToleranceKm;
			Assert.True(near || (fix.Warnings.Count == 1 && fix.Warnings[0].Code == "I1411"), typed + " resolved to " + fix.Lat + ", " + fix.Lon + " (" + Km(fix.Lat, fix.Lon, lat, lon).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km away) and said nothing");
			if (!near)
			{
				// said so (I1411): the place of the higher kind is not the town of the row; the town itself is then one of the places the list gives for the same typed name
				Assert.Contains(PlaceParser.Choices(typed), c => c.Fix.Country == iso && Km(c.Fix.Lat, c.Fix.Lon, lat, lon) <= ToleranceKm);
			}
		}
		else
		{
			Assert.Equal("E1410", error.Code);
			Assert.Contains(PlaceParser.Choices(typed), c => c.Fix.Country == iso && Km(c.Fix.Lat, c.Fix.Lon, lat, lon) <= ToleranceKm);
		}
	}

	[Fact]
	public void MostTownsTypedWithTheirQualifierResolveAtOnceNotAsAList()
	{
		Localization.French = false;
		int atOnce = 0;
		List<string> lists = new List<string>();
		foreach (object[] c in FixADTownCases.Towns())
		{
			PlaceFix fix;
			Msg error;
			if (PlaceParser.TryParse((string)c[0], out fix, out error) && Km(fix.Lat, fix.Lon, (double)c[2], (double)c[3]) <= ToleranceKm)
			{
				atOnce++;
			}
			else
			{
				lists.Add((string)c[0]);
			}
		}
		Assert.True(atOnce >= 45, atOnce + " of 50 resolved at once to the town of the row; the others: " + string.Join(" | ", lists));
	}
}
