using System;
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

	[Fact]
	public void EveryGazetteerPlaceIsInItsCountryOrWithinTheCoastTolerance()
	{
		int checkedPlaces = 0;
		foreach (GazetteerPlace p in Gazetteer.All)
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
			if (p.Iso2 == "PR" || p.Iso2 == "GU")
			{
				same = new[] { p.Iso2, "US" };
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
			if (p.Name == "Mount Everest" || p.Name == "Mont Blanc" || p.Name == "Matterhorn" || p.Name == "Jerusalem")
			{
				continue; // on a disputed or shared border: either side is right
			}
			Assert.True(same.Contains(iso) || iso == "", p.Name + " (" + p.Iso2 + ") located in " + iso);
			checkedPlaces++;
		}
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
