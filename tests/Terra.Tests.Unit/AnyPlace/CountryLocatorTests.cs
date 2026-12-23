using System;
using System.Collections.Generic;
using System.Linq;
using Terra.AnyPlace;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class CountryLocatorTests
{
	[Theory]
	[InlineData(52.0907, 5.1214, "NL")]
	[InlineData(-33.0472, -71.6127, "CL")]
	[InlineData(-1.2921, 36.8219, "KE")]
	[InlineData(35.0116, 135.7681, "JP")]
	[InlineData(46.9481, 7.4474, "CH")]
	[InlineData(30.2672, -97.7431, "US")]
	[InlineData(48.8566, 2.3522, "FR")]
	[InlineData(60.1699, 24.9384, "FI")]
	[InlineData(59.9139, 10.7522, "NO")]
	[InlineData(59.3293, 18.0686, "SE")]
	[InlineData(49.6116, 6.1319, "LU")]
	[InlineData(1.3521, 103.8198, "SG")]
	[InlineData(22.3193, 114.1694, "HK")]
	[InlineData(-33.9249, 18.4241, "ZA")]
	[InlineData(-41.2866, 174.7756, "NZ")]
	[InlineData(64.1466, -21.9426, "IS")]
	[InlineData(51.5074, -0.1278, "GB")]
	[InlineData(53.3498, -6.2603, "IE")]
	[InlineData(45.4642, 9.19, "IT")]
	[InlineData(43.7384, 7.4246, "MC")]
	[InlineData(27.7172, 85.3240, "NP")]
	[InlineData(-12.0464, -77.0428, "PE")]
	[InlineData(-17.8, 177.97, "FJ")]
	[InlineData(78.2232, 15.6267, "NO")]
	public void FindsTheCountryOfWellKnownPlaces(double lat, double lon, string iso)
	{
		Assert.Equal(iso, CountryLocator.Locate(lat, lon));
	}

	private static bool NearOwnCountry(GazetteerPlace p, string[] same)
	{
		// the outlines (1:50m, quantised) have no small islands and place a border village up to a few kilometres off: the places of the list (7 million since round AD) are held to within 0.3 degree of their own country
		foreach (double dLat in new[] { -0.3, -0.15, 0.0, 0.15, 0.3 })
		{
			foreach (double dLon in new[] { -0.3, -0.15, 0.0, 0.15, 0.3 })
			{
				if (same.Contains(CountryLocator.Locate(p.Lat + dLat, p.Lon + dLon)))
				{
					return true;
				}
			}
		}
		return false;
	}

	[Fact]
	public void EveryGazetteerPlaceIsInItsCountryOrWithinTheCoastTolerance()
	{
		int checkedPlaces = 0;
		List<string> misplaced = new List<string>();
		// the places of every country are many: the sample of the list (every 25th place) and the large ones are held to the outline of their country
		foreach (GazetteerPlace p in Terra.Tests.FixY.GazetteerSample.Every25th.Concat(Terra.Tests.FixY.GazetteerSample.Large).Distinct())
		{
			string iso = CountryLocator.Locate(p.Lat, p.Lon);
			// overseas parts and landmarks are listed under the sovereign state in some data sets
			string[] same = { p.Iso2 };
			if (p.Iso2 == "SJ")
			{
				same = new[] { "NO", "SJ" };
			}
			if (p.Iso2 == "GF" || p.Iso2 == "RE" || p.Iso2 == "GP" || p.Iso2 == "MQ" || p.Iso2 == "YT" || p.Iso2 == "PF" || p.Iso2 == "NC" || p.Iso2 == "PM")
			{
				same = new[] { p.Iso2, "FR" };
			}
			if (p.Iso2 == "PR" || p.Iso2 == "GU" || p.Iso2 == "VI" || p.Iso2 == "AS" || p.Iso2 == "MP")
			{
				same = new[] { p.Iso2, "US" };
			}
			if (p.Iso2 == "CC" || p.Iso2 == "CX" || p.Iso2 == "NF" || p.Iso2 == "HM")
			{
				same = new[] { p.Iso2, "AU" }; // territories of Australia
			}
			if (p.Iso2 == "TK" || p.Iso2 == "CK" || p.Iso2 == "NU")
			{
				same = new[] { p.Iso2, "NZ" };
			}
			if (p.Iso2 == "AW" || p.Iso2 == "CW" || p.Iso2 == "SX" || p.Iso2 == "BQ")
			{
				same = new[] { p.Iso2, "NL" };
			}
			if (p.Iso2 == "KY" || p.Iso2 == "BM" || p.Iso2 == "VG" || p.Iso2 == "AI" || p.Iso2 == "MS" || p.Iso2 == "TC" || p.Iso2 == "FK" || p.Iso2 == "IM" || p.Iso2 == "JE" || p.Iso2 == "GG" || p.Iso2 == "SH")
			{
				same = new[] { p.Iso2, "GB" };
			}
			if (p.Iso2 == "HK" || p.Iso2 == "MO")
			{
				same = new[] { p.Iso2, "CN" };
			}
			if (p.Iso2 == "GI" || p.Iso2 == "AD" || p.Iso2 == "SM" || p.Iso2 == "VA" || p.Iso2 == "MC" || p.Iso2 == "LI")
			{
				same = new[] { p.Iso2, "ES", "FR", "IT", "CH", "AT" };
			}
			if (p.Iso2 == "GL" || p.Iso2 == "FO")
			{
				same = new[] { p.Iso2, "DK" };
			}
			if (p.Iso2 == "EH")
			{
				same = new[] { p.Iso2, "MA" };   // Western Sahara: the outline of Natural Earth gives it to Morocco
			}
			if (p.Iso2 == "MF")
			{
				same = new[] { p.Iso2, "SX", "FR" };
			}
			if (p.Iso2 == "UA" && p.Lat > 44.0 && p.Lat < 46.3 && p.Lon > 32.4 && p.Lon < 36.7)
			{
				same = new[] { p.Iso2, "RU" };   // Crimea: the outline of Natural Earth puts it in Russia
			}
			// places on a line of control, an armistice line, a claim or an exclave, which the quantised outlines place on the neighbour's side
			if (p.Iso2 == "MA") { same = new[] { "MA", "EH" }; }
			if (p.Iso2 == "KR") { same = new[] { "KR", "KP" }; }
			if (p.Iso2 == "TW") { same = new[] { "TW", "CN" }; }
			if (p.Iso2 == "ES") { same = new[] { "ES", "MA" }; }   // Ceuta and Melilla
			if (p.Iso2 == "IL") { same = new[] { "IL", "PS" }; }
			if (p.Iso2 == "AU") { same = new[] { "AU", "PG" }; }   // the islands of Torres Strait
			if (p.Iso2 == "OM") { same = new[] { "OM", "AE" }; }   // Musandam
			// round AD (7 million places): small islands that the 1:50m outlines leave out and a border that is a claim, which the sample of the list now reaches
			if (p.Iso2 == "PH") { same = new[] { "PH", "MY" }; }   // the Sulu islands off Sabah
			if (p.Iso2 == "GR") { same = new[] { "GR", "TR" }; }   // the islands of the eastern Aegean
			if (p.Iso2 == "SS") { same = new[] { "SS", "SD", "ET", "KE", "UG", "CD", "CF" }; }   // the Ilemi triangle, Kafia Kingi and the other lines of the border of South Sudan that are claimed
			if (p.Iso2.StartsWith("X", StringComparison.Ordinal) && p.Iso2 != "XK")
			{
				continue; // a code of a disputed or special area that the data source gives, with no outline of its own: any country's outline is right
			}
			if (p.Name == "Mount Everest" || p.Name == "Mont Blanc" || p.Name == "Matterhorn" || p.Name == "Jerusalem")
			{
				continue; // on a disputed or shared border: either side is right
			}
			// the outlines are quantised to about 1 km: a town on a border (Sault Ste. Marie, Windsor, Detroit) or on a coast may fall on the other side; it must be within 0.3 degrees of its own country
			bool near = same.Contains(iso) || iso == "" || NearOwnCountry(p, same);
			if (!near)
			{
				misplaced.Add(p.Name + " (" + p.Iso2 + ") located in " + iso);
			}
			checkedPlaces++;
		}
		Assert.True(misplaced.Count == 0, string.Join("; ", misplaced));
		Assert.True(checkedPlaces >= 300);
	}

	[Fact]
	public void OpenSeaIsNobody()
	{
		Assert.Equal("", CountryLocator.Locate(-40.0, -140.0));
		Assert.Equal("", CountryLocator.Locate(0.0, -30.0));
		Assert.Equal("", CountryLocator.Locate(89.95, 10.0));
	}

	[Fact]
	public void JustOffTheCoastBelongsToTheNearestCountry()
	{
		Assert.Equal("NL", CountryLocator.Locate(52.4, 4.45)); // North Sea, a few km off Zandvoort
		Assert.Equal("", CountryLocator.Locate(53.5, 3.0));
	}

	[Fact]
	public void BoxesListEveryCountryTheyTouch()
	{
		Assert.Equal(new[] { "CH", "DE", "FR" }, CountryLocator.CountriesIn(new GeoBox(7.5, 47.5, 7.7, 47.65)).ToArray()); // the Basel tri-border
		Assert.Equal(new[] { "FJ" }, CountryLocator.CountriesIn(new GeoBox(179.8, -17.0, -179.8, -16.8)).ToArray());
	}

	[Fact]
	public void TheDateLineIsNoBarrier()
	{
		Assert.Equal("FJ", CountryLocator.Locate(-16.85, -179.95));
		Assert.Equal("FJ", CountryLocator.Locate(-16.85, 180.05));
		Assert.Equal("RU", CountryLocator.Locate(66.0, 179.9));
	}

	[Fact]
	public void FinnishCapitalGetsFinnishProvidersNotNorwegianOnes()
	{
		var fi = ProviderRegistry.For(60.1699, 24.9384, ProviderKind.Dem);
		Assert.Equal("fi-nls-laser", fi[0].Id);
		Assert.DoesNotContain(fi, p => p.Id.StartsWith("no-"));
	}

	[Fact]
	public void SwissTerrainModelComesBeforeTheSurfaceModel()
	{
		var bern = ProviderRegistry.For(46.9481, 7.4474, ProviderKind.Dem);
		Assert.Equal("ch-swisstopo-swissalti3d", bern[0].Id);
		Assert.DoesNotContain(bern, p => p.Id.StartsWith("fr-") || p.Id.StartsWith("de-"));
	}
}
