using System;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m2: the two Greek datums (EPSG:4120 Greek, EPSG:4815 Greek (Athens)) have an operation to WGS 84 in PROJ (a geographic offset and a translation: "Greek to WGS 84 (1)", 6 m and 5 m); the registry had none,
/// so a strict conversion was refused and a ballpark of 193 m was unstated. The generator now keeps the best 7-parameter fit of such an operation (residual 9 m) with its accuracy inflated by that residual.
/// PROJ's own numbers (pyproj 3.8.0, PROJ 9.8.1, always_xy) are the reference.
/// </summary>
public sealed class GreekDatumTests
{
	// place, longitude and latitude on the Greek datum (Greenwich), then PROJ's longitude and latitude on WGS 84
	public static readonly object[][] Points =
	{
		new object[] { "Athens", 23.7275, 37.9838, 23.72927261587891, 37.98477112741026 },
		new object[] { "Thessaloniki", 22.9444, 40.6401, 22.94621307807689, 40.641065941366904 },
		new object[] { "Heraklion", 25.1442, 35.3387, 25.145956670710216, 35.33966309293682 },
		new object[] { "Corfu", 19.92, 39.62, 19.92168976805769, 39.62101614393294 },
		new object[] { "Rhodes", 28.22, 36.43, 28.22186665684241, 36.430913571548245 },
		new object[] { "Ioannina", 20.85, 39.67, 20.851721442183695, 39.67100282696226 }
	};

	public static System.Collections.Generic.IEnumerable<object[]> AllPoints() => Points;

	private static double Metres(double lon, double lat, double lon2, double lat2)
	{
		double kLat = 111132.0;
		double kLon = 111320.0 * Math.Cos(lat * Math.PI / 180.0);
		return Math.Sqrt(Math.Pow((lon2 - lon) * kLon, 2) + Math.Pow((lat2 - lat) * kLat, 2));
	}

	[Theory]
	[MemberData(nameof(AllPoints))]
	public void TheGreekDatumConvertsToWgs84WithoutBallparkWithinItsStatedAccuracy(string place, double lon, double lat, double projLon, double projLat)
	{
		// strict: no AllowBallpark
		CrsTransformer t = CrsTransformer.Create("EPSG:4120", "EPSG:4326");
		(double x, double y, double _) = t.Transform(lon, lat);
		double diff = Metres(projLon, projLat, x, y);
		Assert.False(double.IsNaN(t.AccuracyM), place + ": the accuracy is not stated");
		Assert.InRange(t.AccuracyM, 6.0, 15.0);
		Assert.True(diff <= t.AccuracyM, place + ": " + diff.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m from PROJ, stated " + t.AccuracyM.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m");
		Assert.True(diff < 10.0, place + ": " + diff + " m from PROJ (the ballpark is 193 m)");
	}

	[Theory]
	[MemberData(nameof(AllPoints))]
	public void TheAthensVariantOfTheGreekDatumDoesTheSame(string place, double lon, double lat, double projLon, double projLat)
	{
		double athensPm = 23.7163375;
		CrsTransformer t = CrsTransformer.Create("EPSG:4815", "EPSG:4326");
		(double x, double y, double _) = t.Transform(lon - athensPm, lat);
		Assert.False(double.IsNaN(t.AccuracyM), place + ": the accuracy is not stated");
		double diff = Metres(projLon, projLat, x, y);
		Assert.True(diff <= t.AccuracyM, place + ": " + diff + " m from PROJ, stated " + t.AccuracyM + " m");
		Assert.True(diff < 10.0, place + ": " + diff + " m from PROJ");
	}
}
