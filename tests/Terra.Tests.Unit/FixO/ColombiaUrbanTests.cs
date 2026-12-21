using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>S1 (fix agent O): the 32 urban grids of Colombia (EPSG method 1052, PROJ col_urban) are implemented and agree with PROJ to 5 cm at 160 points, forward and back.</summary>
public sealed class ColombiaUrbanTests
{
	private static List<(int Code, double Lon, double Lat, double X, double Y)> Rows()
	{
		var rows = new List<(int, double, double, double, double)>();
		foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "col_urban_proj_reference.csv")))
		{
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("code,", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			string[] f = line.Split(',');
			var inv = CultureInfo.InvariantCulture;
			rows.Add((int.Parse(f[0], inv), double.Parse(f[1], inv), double.Parse(f[2], inv), double.Parse(f[3], inv), double.Parse(f[4], inv)));
		}
		return rows;
	}

	[Fact]
	public void ThirtyTwoUrbanGridsAreRegisteredAndNoLongerReportedAsNotImplemented()
	{
		for (int code = 6244; code <= 6275; code++)
		{
			Assert.True(CrsRegistry.TryGet("EPSG:" + code, out ICrs crs), "EPSG:" + code);
			Assert.IsType<ProjectedCrs>(crs);
			Assert.False(CrsRegistry.TryGetNotImplemented("EPSG:" + code, out _, out _), "EPSG:" + code);
		}
		Assert.Contains("col_urban", Projection.SupportedMethods);
		Assert.Empty(CrsRegistry.NotImplementedCodes());   // fix round Q implemented the last 26
	}

	[Fact]
	public void TheProjectionAgreesWithProjToFiveCentimetresAtOneHundredAndSixtyPointsForwardAndBack()
	{
		var rows = Rows();
		Assert.Equal(160, rows.Count);
		Assert.Equal(32, rows.Select(r => r.Code).Distinct().Count());
		double worst = 0.0, worstBack = 0.0;
		foreach (var g in rows.GroupBy(r => r.Code))
		{
			CrsTransformer t = CrsTransformer.Create("EPSG:4326", "EPSG:" + g.Key.ToString(CultureInfo.InvariantCulture), new TransformOptions { AllowBallpark = true });
			foreach (var r in g)
			{
				(double x, double y, double _) = t.Transform(r.Lon, r.Lat);
				worst = Math.Max(worst, Math.Sqrt((x - r.X) * (x - r.X) + (y - r.Y) * (y - r.Y)));
				(double lon, double lat, double _) = t.Inverse.Transform(r.X, r.Y);
				double back = Math.Sqrt(Math.Pow((lon - r.Lon) * 111320.0 * Math.Cos(r.Lat * Math.PI / 180.0), 2) + Math.Pow((lat - r.Lat) * 110574.0, 2));
				worstBack = Math.Max(worstBack, back);
			}
		}
		Assert.True(worst < 0.05, "largest forward difference to PROJ: " + worst.ToString("0.0000", CultureInfo.InvariantCulture) + " m");
		Assert.True(worstBack < 0.05, "largest inverse difference to PROJ: " + worstBack.ToString("0.0000", CultureInfo.InvariantCulture) + " m");
	}

	[Fact]
	public void TheHeightOfTheProjectionPlaneScalesTheGridAndZeroIsTheTransverseCase()
	{
		Ellipsoid grs80 = CrsRegistry.Get("EPSG:6247") is ProjectedCrs p ? p.Datum.Ellipsoid : null;
		Assert.NotNull(grs80);
		double lat0 = 4.68125 * Math.PI / 180.0;
		var plane = new ColombiaUrban(grs80, lat0, 2600.0);
		var sea = new ColombiaUrban(grs80, lat0, 0.0);
		plane.Forward(0.001, lat0 + 0.0005, out double xp, out double yp);
		sea.Forward(0.001, lat0 + 0.0005, out double xs, out double ys);
		// a plane 2600 m up is larger than the same angle on the ellipsoid by about h/a = 4e-4
		Assert.InRange(xp / xs, 1.0003, 1.0005);
		Assert.InRange(yp / ys, 1.0003, 1.0005);
		plane.Inverse(xp, yp, out double lam, out double phi);
		Assert.Equal(0.001, lam, 10);
		Assert.Equal(lat0 + 0.0005, phi, 10);
	}
}
