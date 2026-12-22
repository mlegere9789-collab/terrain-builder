using System;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.AnyPlace;

[Collection("Localization")]
public class PlaceParserTests
{
	private static PlaceFix P(string s)
	{
		return PlaceParser.Parse(s);
	}

	[Theory]
	[InlineData("52.0907, 5.1214", 52.0907, 5.1214)]
	[InlineData("52.0907 5.1214", 52.0907, 5.1214)]
	[InlineData("52.0907;5.1214", 52.0907, 5.1214)]
	[InlineData("52.0907 / 5.1214", 52.0907, 5.1214)]
	[InlineData("-33.0472, -71.6127", -33.0472, -71.6127)]
	[InlineData("-1.2921 36.8219", -1.2921, 36.8219)]
	[InlineData("lat 35.0116 lon 135.7681", 35.0116, 135.7681)]
	[InlineData("lon=135.7681 lat=35.0116", 35.0116, 135.7681)]
	[InlineData("30,2672 -97,7431", 30.2672, -97.7431)]
	[InlineData("46,9481 ; 7,4474", 46.9481, 7.4474)]
	[InlineData("46,9481, 7,4474", 46.9481, 7.4474)]
	[InlineData("122.5 -33.0", -33.0, 122.5)]
	public void DecimalPairs(string text, double lat, double lon)
	{
		PlaceFix f = P(text);
		Assert.Equal(lat, f.Lat, 6);
		Assert.Equal(lon, f.Lon, 6);
	}

	[Theory]
	[InlineData("52.0907N 5.1214E", 52.0907, 5.1214)]
	[InlineData("N52.0907 E5.1214", 52.0907, 5.1214)]
	[InlineData("5.1214E, 52.0907N", 52.0907, 5.1214)]
	[InlineData("33.0472S 71.6127W", -33.0472, -71.6127)]
	[InlineData("33.0472 S, 71.6127 W", -33.0472, -71.6127)]
	[InlineData("48.85N 2.35O", 48.85, -2.35)]
	[InlineData("North 46.9481 East 7.4474", 46.9481, 7.4474)]
	[InlineData("48.85 Nord 2.35 Est", 48.85, 2.35)]
	[InlineData("33.0472 sud 71.6127 ouest", -33.0472, -71.6127)]
	public void HemisphereLetters(string text, double lat, double lon)
	{
		PlaceFix f = P(text);
		Assert.Equal(lat, f.Lat, 6);
		Assert.Equal(lon, f.Lon, 6);
	}

	[Theory]
	[InlineData("35°0'41.76\"N 135°46'5.16\"E", 35.0116, 135.7681)]
	[InlineData("35° 0′ 41.76″ N, 135° 46′ 5.16″ E", 35.0116, 135.7681)]
	[InlineData("35d0m41.76sN 135d46m5.16sE", 35.0116, 135.7681)]
	[InlineData("N 35 0 41.76 E 135 46 5.16", 35.0116, 135.7681)]
	[InlineData("35 0 41.76, 135 46 5.16", 35.0116, 135.7681)]
	[InlineData("35°0.696'N 135°46.086'E", 35.0116, 135.7681)]
	[InlineData("33°2'49.92\"S 71°36'45.72\"W", -33.0472, -71.6127)]
	public void DegreesMinutesSeconds(string text, double lat, double lon)
	{
		PlaceFix f = P(text);
		Assert.Equal(lat, f.Lat, 5);
		Assert.Equal(lon, f.Lon, 5);
		Assert.Equal(PlaceKind.DegreesMinutesSeconds, f.Kind);
	}

	[Fact]
	public void Iso6709Forms()
	{
		PlaceFix a = P("+52.0907+005.1214/");
		Assert.Equal(52.0907, a.Lat, 6);
		Assert.Equal(5.1214, a.Lon, 6);
		PlaceFix b = P("+3500.696-07136.000");
		Assert.Equal(35.01160, b.Lat, 4);
		Assert.Equal(-71.6, b.Lon, 4);
	}

	[Theory]
	[InlineData("43.7 200.0")]
	[InlineData("91.0 10.0 N")]
	[InlineData("10N 20N")]
	[InlineData("35°70'0\"N 10°E")]
	[InlineData("-35 S 10 E")]
	[InlineData("12")]
	[InlineData("")]
	[InlineData("   ")]
	public void RejectsNonsense(string text)
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse(text, out f, out e));
		Assert.NotNull(e);
		Assert.True(e.Code == "E1040" || e.Code == "E1041");
	}

	[Fact]
	public void BareNumbersAreLatLonNeverAProjectedGuess()
	{
		// the 1.0.0 parser guessed Lambert-93 from the range of big numbers; any place may not
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("1059291.97 6305807.22", out f, out e));
		Assert.Equal("E1040", e.Code);
	}

	[Theory]
	[InlineData("31U 500000 5770000")]
	[InlineData("UTM 31N 500000 5770000")]
	[InlineData("UTM zone 31 north 500000 5770000")]
	[InlineData("31 U E 500000 N 5770000")]
	[InlineData("31U, 500000, 5770000")]
	[InlineData("31N 500000 5770000")]
	[InlineData("zone 31, north, 500000.0 m, 5770000.0 m")]
	public void UtmForms(string text)
	{
		PlaceFix f = P(text);
		Assert.Equal(PlaceKind.Utm, f.Kind);
		Assert.Equal(3.0, f.Lon, 6);
		Assert.True(f.Lat > 52.0 && f.Lat < 52.1, "lat " + f.Lat);
	}

	[Fact]
	public void UtmSouthernHemisphere()
	{
		PlaceFix f = P("UTM 19 south 263000 6370000");
		Assert.True(f.Lat < -32.5 && f.Lat > -33.0, f.Lat.ToString());
		Assert.True(f.Lon < -71.0 && f.Lon > -72.0);
		PlaceFix g = P("19H 263000 6370000");
		Assert.Equal(f.Lat, g.Lat, 8);
		Assert.Equal(f.Lon, g.Lon, 8);
	}

	[Fact]
	public void UtmBandMustMatchPosition()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("31T 500000 5770000", out f, out e));
		Assert.Equal("E1040", e.Code);
	}

	[Fact]
	public void UtmEastingRangeChecked()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("UTM 31N 50000 5770000", out f, out e));
	}

	[Theory]
	[InlineData(52.0907, 5.1214)]
	[InlineData(-33.0472, -71.6127)]
	[InlineData(-1.2921, 36.8219)]
	[InlineData(35.0116, 135.7681)]
	[InlineData(46.9481, 7.4474)]
	[InlineData(30.2672, -97.7431)]
	[InlineData(60.0, 5.0)]
	[InlineData(78.2232, 15.6267)]
	[InlineData(-77.85, 166.67)]
	[InlineData(0.0001, -179.9)]
	public void MgrsRoundTrip(double lat, double lon)
	{
		string code = Mgrs.Format(lat, lon, 5);
		PlaceFix f = P(code);
		Assert.Equal(PlaceKind.Mgrs, f.Kind);
		Assert.Equal(lat, f.Lat, 4);
		Assert.Equal(lon, f.Lon, 4);
		string coarse = Mgrs.Format(lat, lon, 2);
		PlaceFix g = P(coarse);
		Assert.True(DistanceM(g.Lat, g.Lon, lat, lon) <= g.AccuracyM * 1.05, "coarse reference must contain the point");
		Assert.True(g.AccuracyM > 500.0 && g.AccuracyM < 1500.0);
	}

	internal static double DistanceM(double lat1, double lon1, double lat2, double lon2)
	{
		double r = 6371008.8;
		double dLat = (lat2 - lat1) * Math.PI / 180.0;
		double dLon = (lon2 - lon1) * Math.PI / 180.0;
		double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
		return 2 * r * Math.Asin(Math.Sqrt(a));
	}

	[Fact]
	public void MgrsKnownReferences()
	{
		// the White House, Washington: 18S UJ 23387 07396 (38.89770, -77.03655)
		PlaceFix w = P("18S UJ 23387 07396");
		Assert.True(DistanceM(w.Lat, w.Lon, 38.8977, -77.0365) < 15.0);
		Assert.Equal("18S UJ 23478 06483", Mgrs.Format(38.8895, -77.0353, 5));
		PlaceFix f = P("4QFJ12345678");
		Assert.Equal(PlaceKind.Mgrs, f.Kind);
		Assert.True(f.Lat > 21.0 && f.Lat < 21.5, f.Lat.ToString());
		Assert.True(f.Lon > -158.5 && f.Lon < -157.5, f.Lon.ToString());
	}

	[Fact]
	public void MgrsWithOddDigitsRejected()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("31UFU123", out f, out e));
	}

	[Fact]
	public void PlusCodeFullAndShort()
	{
		PlaceFix f = P("849VCWC8+R9");
		Assert.Equal(PlaceKind.PlusCode, f.Kind);
		Assert.Equal(37.4221, f.Lat, 3);
		Assert.Equal(-122.0841, f.Lon, 3);
		PlaceFix g = P("CWC8+R9 San Jose, California");
		Assert.Equal(PlaceKind.PlusCode, g.Kind);
		Assert.Equal(f.Lat, g.Lat, 6);
		Assert.Equal(f.Lon, g.Lon, 6);
	}

	[Theory]
	[InlineData(47.365590, 8.524997, 10)]
	[InlineData(-33.0472, -71.6127, 10)]
	[InlineData(0.0, 0.0, 10)]
	[InlineData(-89.9999, 179.9999, 10)]
	[InlineData(89.9999, -179.9999, 10)]
	[InlineData(35.0116, 135.7681, 11)]
	[InlineData(35.0116, 135.7681, 8)]
	[InlineData(35.0116, 135.7681, 6)]
	public void PlusCodeEncodeDecodeRoundTrip(double lat, double lon, int len)
	{
		string code = PlusCode.Encode(lat, lon, len);
		Assert.True(PlusCode.IsFull(code), code);
		(double la, double lo, double h, double w) = PlusCode.Decode(code);
		Assert.True(Math.Abs(la - lat) <= h / 2.0 + 1e-9, code + " lat " + la);
		Assert.True(Math.Abs(lo - lon) <= w / 2.0 + 1e-9, code + " lon " + lo);
	}

	[Fact]
	public void PlusCodeOfficialExamples()
	{
		// from the Open Location Code specification test data
		Assert.Equal("7FG49Q00+", PlusCode.Encode(20.375, 2.775, 6));
		Assert.Equal("7FG49QCJ+2V", PlusCode.Encode(20.3700625, 2.7821875, 10));
		Assert.Equal("8FVC9G8F+6X", PlusCode.Encode(47.365590, 8.524997, 10));
		Assert.Equal("849VCWC8+R9", PlusCode.Encode(37.4220625, -122.0840625, 10));
	}

	[Fact]
	public void ShortPlusCodeWithoutPlaceIsRefused()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("CWC8+R9", out f, out e));
		Assert.Equal("E1040", e.Code);
	}

	[Theory]
	[InlineData("https://www.google.com/maps/@47.3769,8.5417,15z", 47.3769, 8.5417)]
	[InlineData("https://www.openstreetmap.org/#map=16/-1.2921/36.8219", -1.2921, 36.8219)]
	[InlineData("geo:35.0116,135.7681", 35.0116, 135.7681)]
	[InlineData("https://www.openstreetmap.org/?mlat=30.2672&mlon=-97.7431#map=12/30.2672/-97.7431", 30.2672, -97.7431)]
	[InlineData("https://maps.google.com/?q=46.9481,7.4474", 46.9481, 7.4474)]
	public void MapLinks(string text, double lat, double lon)
	{
		PlaceFix f = P(text);
		Assert.Equal(PlaceKind.MapLink, f.Kind);
		Assert.Equal(lat, f.Lat, 5);
		Assert.Equal(lon, f.Lon, 5);
	}

	[Fact]
	public void EpsgCoordinates()
	{
		PlaceFix f = P("EPSG:32631 500000 5770000");
		Assert.Equal(3.0, f.Lon, 6);
		PlaceFix g = P("EPSG:4326 52.0907 5.1214");
		Assert.Equal(52.0907, g.Lat, 6);
		PlaceFix h = P("EPSG:28992 155000 463000");
		// the origin of the Dutch RD grid, Amersfoort
		Assert.True(DistanceM(h.Lat, h.Lon, 52.1552, 5.3872) < 20.0);
	}

	[Theory]
	[InlineData("Utrecht, Netherlands", "NL")]
	[InlineData("utrecht, nl", "NL")]
	[InlineData("Utrecht Netherlands", "NL")]
	[InlineData("Utrecht, Pays-Bas", "NL")]
	[InlineData("Valparaiso, Chile", "CL")]
	[InlineData("Valparaíso, Chili", "CL")]
	[InlineData("Nairobi, Kenya", "KE")]
	[InlineData("Nairobi, KE", "KE")]
	[InlineData("Kyoto, Japan", "JP")]
	[InlineData("Kioto, Japon", "JP")]
	[InlineData("Bern, Switzerland", "CH")]
	[InlineData("Berne, Suisse", "CH")]
	[InlineData("Austin, Texas, USA", "US")]
	[InlineData("Austin (Texas, United States)", "US")]
	[InlineData("Londres, Royaume-Uni", "GB")]
	[InlineData("Pékin, Chine", "CN")]
	[InlineData("São Paulo, Brazil", "BR")]
	[InlineData("Zürich, Suisse", "CH")]
	[InlineData("Tromso, Norway", "NO")]
	[InlineData("Reykjavik, Iceland", "IS")]
	public void PlaceNames(string text, string iso)
	{
		PlaceFix f = P(text);
		Assert.Equal(PlaceKind.Gazetteer, f.Kind);
		Assert.Equal(iso, f.Country);
	}

	[Fact]
	public void AmbiguousNameAsksWhichOneAndNeverTakesTheLargest()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("San José", out f, out e));
		Assert.Equal("E1410", e.Code);
		Assert.True(PlaceParser.Choices("San José").Count >= 2);
		PlaceFix g = P("San José, Costa Rica");
		// one place of a higher kind than the others of the name: taken, and the person is told (never silently)
		Assert.Equal("I1411", Assert.Single(g.Warnings).Code);
		Assert.Equal("CR", g.Country);
	}

	[Fact]
	public void UnknownPlaceIsAnErrorNotAGuess()
	{
		PlaceFix f;
		Msg e;
		Assert.False(PlaceParser.TryParse("Nowhereville, Chile", out f, out e));
		Assert.Equal("E1041", e.Code);
		Assert.False(PlaceParser.TryParse("Utrecht, Chile", out f, out e));
		Assert.Equal("E1041", e.Code);
	}

	[Fact]
	public void DescribeIsLocalised()
	{
		PlaceFix f = P("Bern, Switzerland");
		Assert.Contains("known place", f.Describe(false));
		Assert.Contains("lieu connu", f.Describe(true));
	}

	[Fact]
	public void ErrorMessagesAreLocalised()
	{
		bool before = Localization.French;
		try
		{
			Localization.French = true;
			PlaceFix f;
			Msg e;
			Assert.False(PlaceParser.TryParse("?? ??", out f, out e));
			Assert.Contains("compris", e.ToString());
		}
		finally
		{
			Localization.French = before;
		}
	}
}
