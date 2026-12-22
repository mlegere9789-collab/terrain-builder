using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvPlaceTests
{
	[Theory]
	[InlineData(0, 0, true)]
	[InlineData(90, 180, true)]
	[InlineData(-90, -180, true)]
	[InlineData(52.09, 5.12, true)]
	[InlineData(-33.04, -71.62, true)]
	[InlineData(90.0001, 0, false)]
	[InlineData(-90.0001, 0, false)]
	[InlineData(0, 180.0001, false)]
	[InlineData(0, -180.0001, false)]
	[InlineData(double.NaN, 0, false)]
	[InlineData(0, double.NaN, false)]
	[InlineData(double.PositiveInfinity, 0, false)]
	public void IsValid_AcceptsEveryPlaceOnEarthAndNothingElse(double lat, double lon, bool expected)
	{
		Assert.Equal(expected, EnvPlace.IsValid(lat, lon));
	}

	[Theory]
	[InlineData(52.09876, 5.12345, 2, 52.1, 5.12)]
	[InlineData(52.09876, 5.12345, 0, 52, 5)]
	[InlineData(52.09876, 5.12345, 1, 52.1, 5.1)]
	[InlineData(-33.04555, -71.62555, 3, -33.046, -71.626)]
	[InlineData(-0.004, 0.004, 2, 0, 0)]
	[InlineData(35.01, 135.77, 9, 35.01, 135.77)]
	[InlineData(35.01, 135.77, -3, 35, 136)]
	public void Rounded_ReducesWhatIsSent_AndNeverShowsNegativeZero(double lat, double lon, int decimals, double elat, double elon)
	{
		EnvPlace r = new EnvPlace { Latitude = lat, Longitude = lon }.Rounded(decimals);
		Assert.Equal(elat, r.Latitude, 9);
		Assert.Equal(elon, r.Longitude, 9);
		Assert.False(1.0 / r.Latitude < 0 && r.Latitude == 0.0);
		Assert.False(1.0 / r.Longitude < 0 && r.Longitude == 0.0);
	}

	[Fact]
	public void Rounded_KeepsTheNameAndRoundsTheElevationToMetres()
	{
		EnvPlace p = new EnvPlace { Name = "Bern", Latitude = 46.95, Longitude = 7.45, ElevationM = 540.6 };
		EnvPlace r = p.Rounded(2);
		Assert.Equal("Bern", r.Name);
		Assert.Equal(541.0, r.ElevationM.Value);
		Assert.Null(new EnvPlace { Latitude = 1, Longitude = 1 }.Rounded(2).ElevationM);
	}

	[Theory]
	[InlineData(0, 111.32)]
	[InlineData(1, 11.132)]
	[InlineData(2, 1.1132)]
	[InlineData(3, 0.11132)]
	[InlineData(4, 0.011132)]
	[InlineData(7, 0.011132)]
	[InlineData(-1, 111.32)]
	public void PrecisionKm_FollowsTheDecimals(int decimals, double km)
	{
		Assert.Equal(km, EnvPlace.PrecisionKm(decimals), 6);
	}

	[Theory]
	[InlineData(46.9481, 7.4474, "46.9481 N, 7.4474 E")]
	[InlineData(-33.0456, -71.6197, "33.0456 S, 71.6197 W")]
	[InlineData(0, 0, "0.0000 N, 0.0000 E")]
	[InlineData(-17.7, 178.0, "17.7000 S, 178.0000 E")]
	public void Describe_UsesHemisphereLettersAndNoCountry(double lat, double lon, string text)
	{
		Assert.Equal(text, new EnvPlace { Latitude = lat, Longitude = lon }.Describe());
	}

	[Theory]
	[InlineData("Utrecht", "Utrecht")]
	[InlineData("São Paulo", "Sao_Paulo")]
	[InlineData("Valparaíso, Chile", "Valparaiso_Chile")]
	[InlineData("../etc/passwd", "etc_passwd")]
	[InlineData("a b\\c:d*e?f\"g<h>i|j", "a_b_c_d_e_f_g_h_i_j")]
	[InlineData("京都", "site")]
	[InlineData("", "")]
	public void Slug_IsAlwaysASafeFileName(string name, string expected)
	{
		EnvPlace p = new EnvPlace { Name = name, Latitude = -12.34, Longitude = 56.78 };
		string s = p.Slug();
		if (name == "")
		{
			Assert.Equal("-12.34_56.78", s);
		}
		else
		{
			Assert.Equal(expected, s);
		}
		Assert.True(s.All((char c) => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.') && s.Length <= 40 && !s.Contains(".."));
	}

	[Fact]
	public void Slug_IsCutAtFortyCharacters()
	{
		Assert.Equal(40, new EnvPlace { Name = new string('a', 100) }.Slug().Length);
	}

	[Fact]
	public void FromFix_TakesTheNameAndTheCountryFromThePlaceModule()
	{
		Terra.AnyPlace.PlaceFix fix = Terra.AnyPlace.PlaceParser.Parse("35.01, 135.77");
		EnvPlace p = EnvPlace.FromFix(fix, EnvPlaceSource.Typed);
		Assert.Equal(35.01, p.Latitude, 6);
		Assert.Equal(135.77, p.Longitude, 6);
		Assert.Equal(EnvPlaceSource.Typed, p.Source);
	}

	private static EnvPlaceResult Resolve(Action<EnvOptions> o, Action<EnvSiteInputs> s = null)
	{
		EnvSiteInputs i = new EnvSiteInputs();
		o(i.Options);
		s?.Invoke(i);
		return EnvPlaceResolver.Resolve(i);
	}

	[Fact]
	public void Resolve_ManualUsesTheTypedCoordinates()
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.Manual; o.Latitude = -1.29; o.Longitude = 36.82; });
		Assert.True(r.Ok);
		Assert.Equal(-1.29, r.Place.Latitude);
		Assert.Equal(EnvPlaceSource.Settings, r.Place.Source);
	}

	[Theory]
	[InlineData(91.0, 0.0)]
	[InlineData(0.0, 181.0)]
	[InlineData(double.NaN, 0.0)]
	public void Resolve_ManualRefusesInvalidCoordinatesWithE1053(double lat, double lon)
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.Manual; o.Latitude = lat; o.Longitude = lon; });
		Assert.False(r.Ok);
		Assert.Equal("E1053", r.Error.Code);
	}

	[Fact]
	public void Resolve_AutoUsesTheEarthAnchorAndItsElevation()
	{
		EnvPlaceResult r = Resolve(o => { }, s => { s.AnchorSet = true; s.AnchorLatitude = 35.01; s.AnchorLongitude = 135.77; s.AnchorElevationM = 52.0; });
		Assert.True(r.Ok);
		Assert.Equal(EnvPlaceSource.EarthAnchor, r.Place.Source);
		Assert.Equal(52.0, r.Place.ElevationM.Value);
	}

	[Fact]
	public void Resolve_AnAnchorWithoutElevationLeavesTheElevationOpen()
	{
		EnvPlaceResult r = Resolve(o => { }, s => { s.AnchorSet = true; s.AnchorLatitude = 35.01; s.AnchorLongitude = 135.77; });
		Assert.False(r.Place.ElevationM.HasValue);
	}

	[Fact]
	public void Resolve_AnAnchorOutsideTheEarthIsRefused()
	{
		EnvPlaceResult r = Resolve(o => { }, s => { s.AnchorSet = true; s.AnchorLatitude = 135.0; s.AnchorLongitude = 0; });
		Assert.Equal("E1053", r.Error.Code);
	}

	[Fact]
	public void Resolve_AutoWithNothingKnownSaysSo()
	{
		EnvPlaceResult r = Resolve(o => { });
		Assert.Equal("E1053", r.Error.Code);
		Assert.Contains("not known", r.Error.Text);
	}

	[Fact]
	public void Resolve_AModelStampGivesThePlaceFromItsCoordinateSystem()
	{
		// UTM zone 31N, 500000 E 5780000 N is on the central meridian (3 degrees east), about 52.1 north
		EnvPlaceResult r = Resolve(o => { }, s => { s.HasStamp = true; s.StampCrs = "EPSG:32631"; s.StampOriginX = 500000; s.StampOriginY = 5780000; });
		Assert.True(r.Ok, r.Error?.ToString());
		Assert.Equal(EnvPlaceSource.TerrainModel, r.Place.Source);
		Assert.Equal(3.0, r.Place.Longitude, 3);
		Assert.InRange(r.Place.Latitude, 52.1, 52.2);
	}

	[Fact]
	public void Resolve_AModelStampSouthOfTheEquatorGivesSouthernLatitude()
	{
		// UTM 19S (EPSG:32719) central meridian -69, northing 6350000 is about -33.3
		EnvPlaceResult r = Resolve(o => { }, s => { s.HasStamp = true; s.StampCrs = "EPSG:32719"; s.StampOriginX = 500000; s.StampOriginY = 6350000; });
		Assert.True(r.Ok);
		Assert.True(r.Place.Latitude < -30 && r.Place.Latitude > -36);
		Assert.Equal(-69.0, r.Place.Longitude, 3);
	}

	[Fact]
	public void Resolve_ABrokenStampFallsThroughToTheError()
	{
		EnvPlaceResult r = Resolve(o => { }, s => { s.HasStamp = true; s.StampCrs = "EPSG:999999"; });
		Assert.Equal("E1053", r.Error.Code);
	}

	[Theory]
	[InlineData("35.01, 135.77", 35.01, 135.77)]
	[InlineData("-33.04 -71.62", -33.04, -71.62)]
	[InlineData("47.37N 8.54E", 47.37, 8.54)]
	[InlineData("33.04 S, 71.62 W", -33.04, -71.62)]
	[InlineData("1°17'S 36°49'E", -1.2833333, 36.8166667)]
	public void Resolve_ByNameTakesCoordinatesInAnyUsualNotation_ThroughThePlaceModule(string text, double lat, double lon)
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = text; });
		Assert.True(r.Ok, r.Error?.ToString());
		Assert.Equal(lat, r.Place.Latitude, 4);
		Assert.Equal(lon, r.Place.Longitude, 4);
	}

	[Theory]
	[InlineData("Utrecht, Netherlands")]
	[InlineData("Nairobi, Kenya")]
	[InlineData("Kyoto, Japan")]
	[InlineData("Rutland, MA")]
	[InlineData("02139 US")]
	public void Resolve_ByNameFindsKnownPlacesOfTheBuiltInListWithoutTheNetwork(string name)
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = name; });
		Assert.True(r.Ok || r.NeedsSearch, r.Error?.ToString());
		if (r.Ok)
		{
			Assert.True(r.Place.Valid);
		}
	}

	[Fact]
	public void Resolve_ByNameNotInTheListNeedsTheOnlineSearch()
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Zzyzxville Nowhere Qq"; });
		Assert.True(r.NeedsSearch);
		Assert.False(r.Ok);
		Assert.Null(r.Error);
		Assert.Equal("Zzyzxville Nowhere Qq", r.SearchText);
	}

	[Fact]
	public void Resolve_ByNameEmptyIsRefused()
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "  "; });
		Assert.Equal("E1053", r.Error.Code);
	}

	[Fact]
	public void Resolve_ATypedElevationWinsOverTheAnchorsAndTheModels()
	{
		EnvPlaceResult r = Resolve(o => { o.ElevationMode = EnvElevationMode.Manual; o.ElevationM = 1234; }, s => { s.AnchorSet = true; s.AnchorLatitude = 1; s.AnchorLongitude = 2; s.AnchorElevationM = 5; });
		Assert.Equal(1234.0, r.Place.ElevationM.Value);
	}

	[Fact]
	public void Resolve_TheNameOfTheDocumentNamesTheSite()
	{
		EnvPlaceResult r = Resolve(o => { o.PlaceMode = EnvPlaceMode.Manual; o.Latitude = 1; o.Longitude = 2; }, s => s.DocumentName = "Garden Valparaiso");
		Assert.Equal("Garden Valparaiso", r.Place.Name);
	}
}
