using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m2: terra lookup and terra place give one grid for one point, UPS beyond 84 N and 80 S included.</summary>
[Collection("Localization")]
public sealed class GeodesyConsistencyTests
{
	public static IEnumerable<object[]> Points()
	{
		foreach (double lat in new[] { 89.5, 84.0001, 84.0, 83.9, 72.5, 60.0, 0.0, -0.0001, -33.05, -79.99, -80.0, -80.5, -89.9 })
		{
			foreach (double lon in new[] { -179.9, -71.6, 5.0, 10.0, 36.82, 135.77, 179.9 })
			{
				yield return new object[] { lat, lon };
			}
		}
	}

	[Theory]
	[MemberData(nameof(Points))]
	public void TheAutomaticGridOfAPointIsTheSameInTheParserAndInTheZoneTable(double lat, double lon)
	{
		string text = lat.ToString("R", CultureInfo.InvariantCulture) + ", " + lon.ToString("R", CultureInfo.InvariantCulture);
		LocationFix fix = LocationParser.Parse(text);
		Assert.Equal(UtmZones.EpsgFor(lat, lon), fix.Crs);
		Assert.Equal(UtmZones.EpsgFor(lat, lon), LocationParser.AutoUtmId(lat, lon));
		Assert.True(!double.IsNaN(fix.CrsX) && !double.IsNaN(fix.CrsY) && !double.IsInfinity(fix.CrsX) && !double.IsInfinity(fix.CrsY), text);
	}

	[Theory]
	[InlineData("89.5,10", "EPSG:5041")]
	[InlineData("-80.5,5", "EPSG:5042")]
	[InlineData("-33.05,-71.6", "EPSG:32719")]
	[InlineData("52.09,5.12", "EPSG:32631")]
	public void LookupAndPlaceNameTheSameGridForThePointsOfTheReport(string position, string expected)
	{
		(int c1, string o1, string e1) = TestKit.RunTerra("lookup", position, "--size", "500");
		Assert.True(c1 == 0, o1 + e1);
		Assert.Contains(expected, o1);
		Assert.DoesNotContain(expected == "EPSG:5041" ? "32632" : (expected == "EPSG:5042" ? "32731" : "EPSG:5041"), o1);
		(int c2, string o2, string e2) = TestKit.RunTerra("place", position);
		Assert.True(c2 == 0, o2 + e2);
		Assert.Contains(expected, o2);
		// the grid position is a sane number of the polar grids: UPS has its false origin at 2,000,000 m
		if (expected.StartsWith("EPSG:504", StringComparison.Ordinal))
		{
			Match m = Regex.Match(o1, @"X (-?[0-9.]+) Y (-?[0-9.]+)", RegexOptions.CultureInvariant);
			if (m.Success)
			{
				double x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
				Assert.InRange(x, 1.0e6, 3.0e6);
			}
		}
	}
}
