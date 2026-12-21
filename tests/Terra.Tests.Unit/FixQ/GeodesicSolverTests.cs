using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixQ;

/// <summary>
/// Fix round Q, finding 1: the geodesic problems that the ellipsoidal Azimuthal Equidistant projection needs (EPSG method 1125 and 9832), solved by <see cref="GeodesicSolver"/> on the
/// auxiliary sphere with the integrals of Karney (2013). The reference is Karney's own algorithm as built into PROJ (<c>pyproj.Geod</c>), read from
/// <c>Geodesy/Data/geodesic_reference_karney.csv</c> (written by tools/CrsRef/gen_geodesic_reference.py): 1 152 lines on WGS 84, Clarke 1866 and International 1924, among them short
/// lines, meridians, the equator, lines through the poles and pairs 0.05 to 3 degrees from antipodal.
/// </summary>
public sealed class GeodesicSolverTests
{
	private const double D2R = Math.PI / 180.0;

	private static readonly Dictionary<string, Ellipsoid> Ellipsoids = new Dictionary<string, Ellipsoid>
	{
		["WGS84"] = new Ellipsoid("WGS 84", 6378137.0, 298.257223563),
		["Clarke1866"] = new Ellipsoid("Clarke 1866", 6378206.4, 294.9786982138982),
		["Intl1924"] = new Ellipsoid("International 1924", 6378388.0, 297.0)
	};

	private static List<(string Kind, string Ell, double[] V)> Rows()
	{
		var rows = new List<(string, string, double[])>();
		foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "geodesic_reference_karney.csv")))
		{
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("kind,", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			string[] f = line.Split(',');
			double[] v = new double[7];
			for (int i = 0; i < 7; i++)
			{
				v[i] = double.Parse(f[2 + i], CultureInfo.InvariantCulture);
			}
			rows.Add((f[0], f[1], v));
		}
		return rows;
	}

	private static double AzimuthDifferenceDegrees(double a, double b)
	{
		return Math.Abs((((a - b) % 360.0) + 540.0) % 360.0 - 180.0);
	}

	[Fact]
	public void TheInverseProblemAgreesWithKarneyToTenMicrometresInDistanceAndAMillimetreInAzimuthTimesDistance()
	{
		int n = 0;
		double worstS = 0.0, worstAzimuth = 0.0;
		foreach (var (kind, ell, v) in Rows())
		{
			if (kind != "inv")
			{
				continue;
			}
			n++;
			var g = new GeodesicSolver(Ellipsoids[ell]);
			g.Inverse(v[0] * D2R, v[2] * D2R, (v[3] - v[1]) * D2R, out double s12, out double azi1);
			worstS = Math.Max(worstS, Math.Abs(s12 - v[4]));
			bool pole = Math.Abs(v[0]) > 89.99999 || Math.Abs(v[2]) > 89.99999;
			if (!pole)
			{
				// the azimuth matters through the point it leads to: azimuth error in radians times the distance (at most 10 000 km: beyond it the point comes back)
				worstAzimuth = Math.Max(worstAzimuth, AzimuthDifferenceDegrees(azi1 / D2R, v[5]) * D2R * Math.Min(v[4], 1.0E7));
			}
		}
		Assert.True(n >= 570, "inverse cases: " + n);
		Assert.True(worstS < 1.0E-5, "largest distance difference " + worstS.ToString("E3", CultureInfo.InvariantCulture) + " m");
		Assert.True(worstAzimuth < 1.0E-3, "largest azimuth-as-position difference " + worstAzimuth.ToString("E3", CultureInfo.InvariantCulture) + " m");
	}

	[Fact]
	public void TheDirectProblemAgreesWithKarneyToTenMicrometres()
	{
		int n = 0;
		double worst = 0.0;
		foreach (var (kind, ell, v) in Rows())
		{
			if (kind != "dir")
			{
				continue;
			}
			n++;
			var g = new GeodesicSolver(Ellipsoids[ell]);
			g.Direct(v[0] * D2R, v[2] * D2R, v[3], out double lat2, out double dLon, out double azi2);
			double dlat = Math.Abs(lat2 / D2R - v[4]) * 111132.0;
			double lon2 = v[1] + dLon / D2R;
			double dlon = AzimuthDifferenceDegrees(lon2, v[5]) * 111320.0 * Math.Max(0.0, Math.Cos(lat2));
			worst = Math.Max(worst, Math.Max(dlat, dlon));
			Assert.True(AzimuthDifferenceDegrees(azi2 / D2R, v[6]) < 1.0E-6 || Math.Abs(v[4]) > 89.9999, "arrival azimuth of " + ell + " line " + n);
		}
		Assert.Equal(450, n);
		Assert.True(worst < 1.0E-5, "largest position difference " + worst.ToString("E3", CultureInfo.InvariantCulture) + " m");
	}

	[Fact]
	public void TheDirectProblemUndoesTheInverseProblemOnRandomPairs()
	{
		var rnd = new Random(4242);
		var g = new GeodesicSolver(Ellipsoids["WGS84"]);
		for (int i = 0; i < 400; i++)
		{
			double la1 = (rnd.NextDouble() * 170.0 - 85.0) * D2R, lo1 = (rnd.NextDouble() * 360.0 - 180.0) * D2R;
			double la2 = (rnd.NextDouble() * 170.0 - 85.0) * D2R, lo2 = (rnd.NextDouble() * 360.0 - 180.0) * D2R;
			g.Inverse(la1, la2, lo2 - lo1, out double s, out double azi);
			g.Direct(la1, azi, s, out double lat, out double dLon, out _);
			double dlat = Math.Abs(lat - la2) * 6.4E6;
			double dlon = Math.Abs(Math.IEEERemainder(lo1 + dLon - lo2, 2.0 * Math.PI)) * 6.4E6 * Math.Cos(la2);
			Assert.True(dlat < 1.0E-5 && dlon < 1.0E-5, "pair " + i + ": " + dlat.ToString("E2", CultureInfo.InvariantCulture) + " m / " + dlon.ToString("E2", CultureInfo.InvariantCulture) + " m");
		}
	}

	[Fact]
	public void TheEquatorIsAGeodesicOfLengthATimesTheLongitudeAndAMeridianOfTheMeridianArc()
	{
		var g = new GeodesicSolver(Ellipsoids["WGS84"]);
		g.Inverse(0.0, 0.0, 0.5, out double s, out double azi);
		Assert.Equal(6378137.0 * 0.5, s, 6);
		Assert.Equal(Math.PI / 2.0, azi, 12);
		g.Inverse(0.0, 0.0, -0.5, out s, out azi);
		Assert.Equal(6378137.0 * 0.5, s, 6);
		Assert.Equal(-Math.PI / 2.0, azi, 12);
		// the quarter meridian of WGS 84 is 10 001 965.729 m (published value)
		g.Inverse(0.0, Math.PI / 2.0, 0.0, out s, out azi);
		Assert.Equal(10001965.729, s, 2);
		Assert.Equal(0.0, azi, 12);
		g.Inverse(0.0, -Math.PI / 2.0, 0.0, out s, out azi);
		Assert.Equal(10001965.729, s, 2);
		Assert.Equal(Math.PI, Math.Abs(azi), 12);
	}

	[Fact]
	public void TheLineWhoseEndsAreOnTheSamePointIsOfZeroLength()
	{
		var g = new GeodesicSolver(Ellipsoids["WGS84"]);
		g.Inverse(0.7, 0.7, 0.0, out double s, out _);
		Assert.Equal(0.0, s, 9);
	}
}
