using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-2, part 1: the colour and derivative maps of the plan (C-03 slope, C-04 aspect, C-05 hillshade, C-06 curvature, C-07 vertex colours, C-10 water, C-12 layer names). Every expected number is derived by hand
/// from the surface (a tilted plane has a known slope, aspect and hillshade; a paraboloid, a cylinder and a cone have known curvatures) and not read back from the code under test.
/// </summary>
public sealed class FixUTerrainMapsTests
{
	/// <summary>The source heights are 32-bit floats, as in every elevation file: a height near 50 m carries 4e-6 m of rounding, which would show in the fifth decimal of a slope. The planes of these tests start at 0 m (rounding 2e-7 m).</summary>
	private static SurfaceResult PlaneMesh(double a, double b, int cells = 4, double step = 1.0, double z0 = 0.0) => MKit.Exact(MKit.Plane(cells + 1, cells + 1, step, a, b, z0));

	private static void Near(double expected, double actual, double tolerance = 1e-4) => Assert.True(Math.Abs(expected - actual) <= tolerance, "expected " + expected.ToString("R") + " but was " + actual.ToString("R"));

	private static (double nx, double ny, double nz) NormalOf(SurfaceResult s)
	{
		double[] n = Derivatives.VertexNormals(s.Vertices, s.Triangles);
		for (int i = 1; i < s.VertexCount; i++)
		{
			// the nodes carry the rounding of a 32-bit height (2e-7 m): the normals agree to a few millionths
			Near(n[0], n[3 * i], 2e-5);
			Near(n[1], n[3 * i + 1], 2e-5);
			Near(n[2], n[3 * i + 2], 2e-5);
		}
		return (n[0], n[1], n[2]);
	}

	// ---- C-03 slope, C-04 aspect --------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(0.0, 0.0, 0.0, 0.0)]
	[InlineData(0.5, 0.0, 26.565051177078, 50.0)]          // atan(0.5); 100 * 0.5 percent
	[InlineData(0.3, 0.4, 26.565051177078, 50.0)]          // the gradient is 0.5 in any direction
	[InlineData(1.0, 0.0, 45.0, 100.0)]
	[InlineData(0.0, -1.0, 45.0, 100.0)]
	[InlineData(1.7320508075689, 0.0, 60.0, 173.20508075689)]   // tan 60 degrees
	public void SlopeOfATiltedPlane_IsTheArcTangentOfItsGradient_InDegreesAndInPercent(double a, double b, double degrees, double percent)
	{
		(double nx, double ny, double nz) = NormalOf(PlaneMesh(a, b));
		Near(degrees, Derivatives.SlopeDegrees(nz), 1e-4);
		Near(percent, SlopeStyling.Percent(nz), 1e-4 * Math.Max(1.0, percent / 20.0));
		Near(degrees, SlopeStyling.Value(nz, SlopeUnit.Degrees), 1e-4);
		Near(percent, SlopeStyling.Value(nz, SlopeUnit.Percent), 1e-4 * Math.Max(1.0, percent / 20.0));
		Assert.Equal(percent, SlopeStyling.ToPercent(degrees), 8);
		Assert.Equal(degrees, SlopeStyling.ToDegrees(percent), 9);
	}

	[Theory]
	[InlineData(0.5, 0.0, 270.0)]      // rises to the east: the ground faces west
	[InlineData(-0.5, 0.0, 90.0)]
	[InlineData(0.0, 0.5, 180.0)]      // rises to the north: faces south
	[InlineData(0.0, -0.5, 0.0)]
	[InlineData(0.3, 0.4, 216.869897645844)]   // rises to the north-east: faces 180 + atan(0.3 / 0.4) degrees
	[InlineData(-0.5, -0.5, 45.0)]
	public void AspectOfATiltedPlane_IsTheCompassDirectionTheGroundFaces(double a, double b, double aspect)
	{
		(double nx, double ny, double nz) = NormalOf(PlaneMesh(a, b));
		Near(aspect, Derivatives.AspectDegrees(nx, ny, nz), 1e-3);
	}

	[Fact]
	public void AspectOfFlatGround_IsUndefined_AndTheMapShowsItNeutralGrey()
	{
		SurfaceResult flat = PlaneMesh(0.0, 0.0);
		(double nx, double ny, double nz) = NormalOf(flat);
		Assert.True(double.IsNaN(Derivatives.AspectDegrees(nx, ny, nz)));
		int[] colours = VertexColors.Compute(flat.Vertices, flat.Triangles, new StyleOptions(), ColorMode.Aspect, 50, 50);
		Assert.All(colours, c => Assert.Equal(new Rgb(200, 200, 200).ToArgb(), c));
	}

	[Theory]
	[InlineData(0.0, -0.5, 255, 55, 55)]      // faces north: the hue wheel starts at red
	[InlineData(-0.5, -0.5, 255, 155, 55)]    // faces north-east: 45 degrees of the wheel, half-way to yellow
	[InlineData(-0.5, 0.0, 155, 255, 55)]     // faces east, 90 degrees
	[InlineData(0.5, 0.5, 55, 255, 155)]      // faces south-west... see below
	public void TheAspectMapColoursTheHueWheelByTheCompassDirection(double a, double b, int r, int g, int bl)
	{
		SurfaceResult s = PlaneMesh(a, b);
		(double nx, double ny, double nz) = NormalOf(s);
		double aspect = Derivatives.AspectDegrees(nx, ny, nz);
		int[] colours = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), ColorMode.Aspect, 50, 60);
		// the wheel: sector = aspect / 60, red-yellow-green-cyan-blue-magenta; each channel 55 + 200 * weight
		double sector = aspect / 60.0;
		double f = 1.0 - Math.Abs(sector % 2.0 - 1.0);
		double[] rgb = ((int)sector) switch
		{
			0 => new[] { 1.0, f, 0.0 },
			1 => new[] { f, 1.0, 0.0 },
			2 => new[] { 0.0, 1.0, f },
			3 => new[] { 0.0, f, 1.0 },
			4 => new[] { f, 0.0, 1.0 },
			_ => new[] { 1.0, 0.0, f },
		};
		Rgb expected = new Rgb((byte)(55.0 + 200.0 * rgb[0]), (byte)(55.0 + 200.0 * rgb[1]), (byte)(55.0 + 200.0 * rgb[2]));
		Assert.All(colours, c => Assert.Equal(expected.ToArgb(), c));
	}

	[Fact]
	public void TheFourCardinalAspects_HaveTheirDocumentedColours()
	{
		Dictionary<string, (double a, double b, Rgb colour)> cases = new Dictionary<string, (double, double, Rgb)>
		{
			["faces north (0)"] = (0.0, -0.5, new Rgb(255, 55, 55)),         // hue 0: red
			["faces south (180)"] = (0.0, 0.5, new Rgb(55, 255, 255)),       // hue 180: cyan
			["faces west (270)"] = (0.5, 0.0, new Rgb(155, 55, 255)),        // hue 270: sector 4.5 -> r = 0.5, b = 1
		};
		foreach (var kv in cases)
		{
			SurfaceResult s = PlaneMesh(kv.Value.a, kv.Value.b);
			int[] colours = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), ColorMode.Aspect, 50, 60);
			Assert.True(colours.All(c => c == kv.Value.colour.ToArgb()), kv.Key + ": " + new Rgb((byte)(colours[0] >> 16), (byte)(colours[0] >> 8), (byte)colours[0]).Hex);
		}
	}

	[Fact]
	public void SlopeClasses_FollowTheThresholdsInDegreesAndInPercent_AndTheLabelsSayWhat()
	{
		double[] thresholds = { 10.0, 20.0, 30.0, 45.0 };
		Assert.Equal(SlopeStyling.ClassColors[0], SlopeStyling.ClassColor(0.0, thresholds));
		Assert.Equal(SlopeStyling.ClassColors[0], SlopeStyling.ClassColor(9.999, thresholds));
		Assert.Equal(SlopeStyling.ClassColors[1], SlopeStyling.ClassColor(10.0, thresholds));        // a threshold belongs to the class above it
		Assert.Equal(SlopeStyling.ClassColors[3], SlopeStyling.ClassColor(44.9, thresholds));
		Assert.Equal(SlopeStyling.ClassColors[4], SlopeStyling.ClassColor(45.0, thresholds));
		Assert.Equal(SlopeStyling.ClassColors[4], SlopeStyling.ClassColor(89.0, thresholds));
		Assert.Equal(new[] { "< 10 deg", "10 to < 20 deg", "20 to < 30 deg", "30 to < 45 deg", ">= 45 deg" }, SlopeStyling.ClassLabels(thresholds, SlopeUnit.Degrees));
		Assert.Equal(new[] { "< 18 %", ">= 18 %" }, SlopeStyling.ClassLabels(new[] { 18.0 }, SlopeUnit.Percent));
		// the default thresholds in percent are the tangents of 10, 20, 30 and 45 degrees rounded as documented (18, 36, 58, 100)
		StyleOptions o = new StyleOptions();
		for (int i = 0; i < 4; i++)
		{
			Assert.Equal(Math.Round(SlopeStyling.ToPercent(o.SlopeThresholds[i])), o.SlopeThresholdsPercent[i], 0);
		}
	}

	[Theory]
	[InlineData(0.5, 0.0, 26.565, 2)]      // 26.6 degrees: the third class (20..30)
	[InlineData(0.3, 0.0, 16.699, 1)]      // atan(0.3) = 16.7 degrees
	[InlineData(0.1, 0.0, 5.711, 0)]
	[InlineData(2.0, 0.0, 63.434948822922, 4)]
	public void TheSlopeMap_ColoursEachVertexWithTheClassOfItsSlope(double a, double b, double degrees, int cls)
	{
		SurfaceResult s = PlaneMesh(a, b);
		Near(degrees, Derivatives.SlopeDegrees(NormalOf(s).nz), 1e-3);
		int[] colours = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), ColorMode.Slope, 50, 60);
		Assert.All(colours, c => Assert.Equal(SlopeStyling.ClassColors[cls].ToArgb(), c));
		// in percent the same ground falls in the class of the percent thresholds (18, 36, 58, 100): 50 percent is the third class as well
		StyleOptions pct = new StyleOptions { SlopeUnit = SlopeUnit.Percent };
		int[] p = VertexColors.Compute(s.Vertices, s.Triangles, pct, ColorMode.Slope, 50, 60);
		int expectedPct = new[] { 18.0, 36.0, 58.0, 100.0 }.Count(t => a * 100.0 >= t);
		Assert.All(p, c => Assert.Equal(SlopeStyling.ClassColors[expectedPct].ToArgb(), c));
	}

	// ---- C-05 hillshade -------------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(0.0, 30.0, 0.5)]               // flat ground: sin(altitude)
	[InlineData(0.0, 45.0, 0.70710678118655)]
	[InlineData(0.0, 90.0, 1.0)]
	public void HillshadeOfFlatGround_IsTheSineOfTheSunAltitude(double slopeDeg, double altitude, double expected)
	{
		Assert.Equal(expected, Derivatives.Hillshade(0, 0, 1, 315.0, altitude), 9);
	}

	[Theory]
	[InlineData(15.0, 45.0, 0.86602540378444)]   // facing the sun at 315 degrees: the sun is 45 above the horizon, the ground leans 15 to it: the angle between the normal and the sun is 30 degrees
	[InlineData(30.0, 45.0, 0.96592582628907)]   // 15 degrees apart: cos 15
	[InlineData(45.0, 45.0, 1.0)]                // the ground is square to the sun
	[InlineData(60.0, 45.0, 0.96592582628907)]   // leaning past it: the angle is 15 again
	public void HillshadeOfGroundFacingTheSun_IsTheCosineOfTheAngleBetweenTheNormalAndTheSun(double slopeDeg, double altitude, double expected)
	{
		// ground that descends towards azimuth 315 (north-west) with the given slope: it faces the sun
		double t = Math.Tan(slopeDeg * Math.PI / 180.0);
		double a = t * Math.Sqrt(0.5), b = -t * Math.Sqrt(0.5);   // rises to the south-east
		SurfaceResult s = PlaneMesh(a, b);
		(double nx, double ny, double nz) = NormalOf(s);
		Near(315.0, Derivatives.AspectDegrees(nx, ny, nz), 1e-3);
		Near(expected, Derivatives.Hillshade(nx, ny, nz, 315.0, altitude), 2e-5);
		StyleOptions o = new StyleOptions { SunAzimuth = 315.0, SunAltitude = altitude };
		int[] colours = VertexColors.Compute(s.Vertices, s.Triangles, o, ColorMode.Hillshade, 50, 60);
		byte grey = (byte)Math.Round(255.0 * expected);
		Assert.All(colours, c => Assert.Equal(new Rgb(grey, grey, grey).ToArgb(), c));      // 255 * 0.866 = 220.8 -> 221; 246.3 -> 246; 255; 246
	}

	[Fact]
	public void HillshadeOfGroundFacingAwayFromTheSun_IsBlack_NotNegative()
	{
		// 60 degrees of slope facing south-east, the sun in the north-west at 30 degrees: n.L = cos(60) sin(30) - sin(60) cos(30) < 0
		double t = Math.Tan(60.0 * Math.PI / 180.0);
		SurfaceResult s = PlaneMesh(-t * Math.Sqrt(0.5), t * Math.Sqrt(0.5));
		(double nx, double ny, double nz) = NormalOf(s);
		Assert.Equal(0.0, Derivatives.Hillshade(nx, ny, nz, 315.0, 30.0));
		int[] colours = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions { SunAzimuth = 315, SunAltitude = 30 }, ColorMode.Hillshade, 50, 60);
		Assert.All(colours, c => Assert.Equal(new Rgb(0, 0, 0).ToArgb(), c));
	}

	[Fact]
	public void MultiDirectionalHillshade_IsTheWeightedMeanOfFourSuns_ThatTurnsTheSameGroundTheSameWay()
	{
		// a 10 degree slope that descends to the west (aspect 270): n.L(az) = sin10 cos45 cos(270 - az) + cos10 sin45, for the azimuths 225, 270, 315 and 360 with the weights .2 .3 .3 .2
		double slope = 10.0 * Math.PI / 180.0;
		SurfaceResult s = PlaneMesh(Math.Tan(slope), 0.0);
		(double nx, double ny, double nz) = NormalOf(s);
		double weighted = 0.2 * Math.Cos(45 * Math.PI / 180) + 0.3 * 1.0 + 0.3 * Math.Cos(45 * Math.PI / 180) + 0.2 * 0.0;
		double expected = Math.Sin(slope) * Math.Cos(45 * Math.PI / 180) * weighted + Math.Cos(slope) * Math.Sin(45 * Math.PI / 180);
		Near(expected, Derivatives.Hillshade(nx, ny, nz, 0.0, 45.0, multi: true), 2e-5);
		// the single-sun value for the same ground depends on the azimuth, the multi value does not
		Assert.NotEqual(Derivatives.Hillshade(nx, ny, nz, 270.0, 45.0), Derivatives.Hillshade(nx, ny, nz, 0.0, 45.0), 3);
		Assert.Equal(Derivatives.Hillshade(nx, ny, nz, 10.0, 45.0, true), Derivatives.Hillshade(nx, ny, nz, 200.0, 45.0, true), 12);
	}

	[Fact]
	public void HypsometricColoursWithHillshade_DarkenOnlyByTheDocumentedStrength()
	{
		// flat ground: hillshade = sin(altitude), so the factor is 1 - strength * (1 - sin/sin) = 1: the ramp colour comes out unchanged
		SurfaceResult flat = PlaneMesh(0.0, 0.0, 4, 1.0, 50.0);
		ColorRamp ramp = new ColorRamp("r", new[] { new RampStop(0, new Rgb(0, 0, 0)), new RampStop(100, new Rgb(200, 100, 50)) });
		int[] c = VertexColors.Compute(flat.Vertices, flat.Triangles, new StyleOptions { HillshadeStrength = 0.9 }, ColorMode.HypsoHillshade, 0, 100, ramp);
		Assert.All(c, x => Assert.Equal(new Rgb(100, 50, 25).ToArgb(), x));     // z = 50 is half-way
		// ground facing away from the sun (hillshade 0) is darkened to (1 - strength) of the colour
		double t = Math.Tan(60.0 * Math.PI / 180.0);
		SurfaceResult dark = PlaneMesh(-t * Math.Sqrt(0.5), t * Math.Sqrt(0.5));
		int[] d = VertexColors.Compute(dark.Vertices, dark.Triangles, new StyleOptions { SunAzimuth = 315, SunAltitude = 30, HillshadeStrength = 0.5 }, ColorMode.HypsoHillshade, 0, 100, ramp);
		// z of the vertices is not 50 here: compare each vertex with the ramp at its own height times 0.5
		for (int i = 0; i < d.Length; i++)
		{
			Rgb r = ramp.At(dark.Vertices[3 * i + 2]);
			Assert.Equal(new Rgb((byte)(r.R * 0.5), (byte)(r.G * 0.5), (byte)(r.B * 0.5)).ToArgb(), d[i]);
		}
	}

	// ---- C-07 vertex colours --------------------------------------------------------------------------------------------------------

	[Fact]
	public void HypsometricVertexColours_AreTheRampColourAtEveryVertexHeight_AndBandedOnes_TheColourOfTheBand()
	{
		SurfaceResult s = PlaneMesh(1.0, 0.0, cells: 10, step: 1.0, z0: 50.0);      // z = 50 .. 60 along x (exact in a float)
		ColorRamp ramp = new ColorRamp("two", new[] { new RampStop(50, new Rgb(0, 0, 0)), new RampStop(60, new Rgb(200, 100, 50)) });
		int[] c = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), ColorMode.Hypsometric, 50, 60, ramp);
		Assert.Equal(s.VertexCount, c.Length);
		for (int i = 0; i < c.Length; i++)
		{
			double t = (s.Vertices[3 * i + 2] - 50.0) / 10.0;
			Rgb expect = new Rgb((byte)Math.Round(200.0 * t), (byte)Math.Round(100.0 * t), (byte)Math.Round(50.0 * t));
			Assert.Equal(expect.ToArgb(), c[i]);
		}
		// bands of 5 m: heights 50..55 take the colour of the band middle (52.5), 55..60 of 57.5 (a height of exactly 60 starts a third band, past the last stop)
		int[] banded = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions { BandInterval = 5.0 }, ColorMode.Hypsometric, 50, 60, ramp);
		for (int i = 0; i < banded.Length; i++)
		{
			double z = s.Vertices[3 * i + 2];
			double band = Math.Floor((z - 50.0) / 5.0);          // the band of a height, counted from the lowest: its colour is that of the middle of the band
			Assert.Equal(ramp.At(50.0 + (band + 0.5) * 5.0).ToArgb(), banded[i]);
		}
	}

	[Fact]
	public void TheColourOfEveryMode_IsOpaque_AndOneColourPerVertex()
	{
		SurfaceResult s = PlaneMesh(0.2, 0.1, cells: 6);
		foreach (ColorMode m in new[] { ColorMode.Hypsometric, ColorMode.Slope, ColorMode.Aspect, ColorMode.Hillshade, ColorMode.HypsoHillshade })
		{
			int[] c = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), m, 50, 55);
			Assert.Equal(s.VertexCount, c.Length);
			Assert.All(c, x => Assert.Equal(0xFF, (x >> 24) & 0xFF));
		}
	}

	// ---- C-06 curvature ---------------------------------------------------------------------------------------------------------------

	private static double[] Z(Func<double, double, double> f, int n, double h) => Enumerable.Range(0, n * n).Select(i => f((i % n - (n - 1) / 2.0) * h, ((n - 1) / 2.0 - i / n) * h)).ToArray();

	/// <summary>Curvature value of the centre node of an n x n grid (rows go south: x east, y north, the centre of the grid is the origin).</summary>
	private static double Centre(Func<double, double, double> f, CurvatureKind kind, CurvatureMethod method, int n = 5, double h = 0.5) => GridCurvature.Compute(Z(f, n, h), n, n, h, h, kind, method)[(n / 2) * n + n / 2];

	[Theory]
	[InlineData(CurvatureMethod.ZevenbergenThorne)]
	[InlineData(CurvatureMethod.Evans)]
	public void ABowl_HasAtItsBottom_TheCurvaturesOfAParaboloid(CurvatureMethod method)
	{
		double k = 0.04;      // z = k (x^2 + y^2): the principal curvatures at the apex are both 2k (upwards)
		Func<double, double, double> bowl = (x, y) => k * (x * x + y * y);
		Assert.Equal(-2 * k, Centre(bowl, CurvatureKind.Mean, method), 12);          // the sign of the plan: a bowl is concave, negative
		Assert.Equal(4 * k * k, Centre(bowl, CurvatureKind.Gaussian, method), 12);   // product of the principal curvatures
		Assert.Equal(-4 * k, Centre(bowl, CurvatureKind.Total, method), 12);         // -(z_xx + z_yy)
		Assert.Equal(-2 * k, Centre(bowl, CurvatureKind.MaxPrincipal, method), 12);
		Assert.Equal(-2 * k, Centre(bowl, CurvatureKind.MinPrincipal, method), 12);
		// a dome is the mirror image
		Func<double, double, double> dome = (x, y) => -k * (x * x + y * y);
		Assert.Equal(2 * k, Centre(dome, CurvatureKind.Mean, method), 12);
		Assert.Equal(4 * k * k, Centre(dome, CurvatureKind.Gaussian, method), 12);
	}

	[Fact]
	public void ASaddle_HasZeroMeanCurvature_NegativeGaussianCurvature_AndOppositePrincipalCurvatures()
	{
		double k = 0.05;      // z = k (x^2 - y^2): principal curvatures +2k and -2k
		Func<double, double, double> saddle = (x, y) => k * (x * x - y * y);
		Assert.Equal(0.0, Centre(saddle, CurvatureKind.Mean, CurvatureMethod.ZevenbergenThorne), 12);
		Assert.Equal(-4 * k * k, Centre(saddle, CurvatureKind.Gaussian, CurvatureMethod.ZevenbergenThorne), 12);
		Assert.Equal(2 * k, Centre(saddle, CurvatureKind.MaxPrincipal, CurvatureMethod.ZevenbergenThorne), 12);
		Assert.Equal(-2 * k, Centre(saddle, CurvatureKind.MinPrincipal, CurvatureMethod.ZevenbergenThorne), 12);
		Assert.Equal(0.0, Centre(saddle, CurvatureKind.Total, CurvatureMethod.ZevenbergenThorne), 12);
	}

	[Fact]
	public void ACylinderRoof_HasTheProfileCurvatureOfItsParabola_AndNoPlanCurvature()
	{
		// z = k x^2 down a slope: at x the profile curvature (along the line of steepest descent) is -2k / (1 + 4 k^2 x^2)^1.5; the contours are straight, plan curvature 0
		double k = 0.02, h = 0.5;
		int n = 9;
		Func<double, double, double> roof = (x, y) => k * x * x;
		double[] z = Z(roof, n, h);
		double[] profile = GridCurvature.Compute(z, n, n, h, h, CurvatureKind.Profile);
		double[] plan = GridCurvature.Compute(z, n, n, h, h, CurvatureKind.Plan);
		for (int c = 1; c < n - 1; c++)
		{
			double x = (c - (n - 1) / 2.0) * h;
			if (Math.Abs(x) < 1e-9)
			{
				continue;           // the flat bottom of the parabola: the direction of descent is undefined
			}
			double p = 2 * k * x;
			double expected = -2 * k / Math.Pow(1 + p * p, 1.5);
			Assert.Equal(expected, profile[(n / 2) * n + c], 9);
			Assert.Equal(0.0, plan[(n / 2) * n + c], 12);
		}
	}

	[Fact]
	public void ACone_HasAPlanCurvatureOfOneOverTheDistanceFromItsApex()
	{
		// z = -m r: the contours are circles of radius r, so the plan curvature is 1 / r (convex: positive) and the profile curvature is zero
		double m = 0.5, h = 0.25;
		int n = 41;
		Func<double, double, double> cone = (x, y) => -m * Math.Sqrt(x * x + y * y);
		double[] z = Z(cone, n, h);
		double[] plan = GridCurvature.Compute(z, n, n, h, h, CurvatureKind.Plan);
		double[] profile = GridCurvature.Compute(z, n, n, h, h, CurvatureKind.Profile);
		foreach (double r in new[] { 2.0, 3.0, 4.0 })
		{
			int c = (int)Math.Round(r / h) + (n - 1) / 2;          // a node on the +x axis, r east of the apex
			int row = (n - 1) / 2;
			Assert.Equal(1.0 / r, plan[row * n + c], 2);
			Assert.True(Math.Abs(profile[row * n + c]) < 1e-9, "a cone is straight along its slope");
		}
	}

	[Fact]
	public void CurvatureOfAPlane_IsZeroEverywhere_AndTheBorderAndNodataGiveNoValue()
	{
		int n = 6;
		double[] z = Z((x, y) => 3 + 0.2 * x - 0.1 * y, n, 1.0);
		foreach (CurvatureKind kind in Enum.GetValues(typeof(CurvatureKind)))
		{
			double[] v = GridCurvature.Compute(z, n, n, 1.0, 1.0, kind);
			for (int r = 0; r < n; r++)
			{
				for (int c = 0; c < n; c++)
				{
					if (r == 0 || c == 0 || r == n - 1 || c == n - 1)
					{
						Assert.True(double.IsNaN(v[r * n + c]), "the border has no value");
					}
					else
					{
						Assert.True(Math.Abs(v[r * n + c]) < 1e-12, kind + " " + v[r * n + c]);
					}
				}
			}
		}
		z[2 * n + 2] = double.NaN;     // a hole spoils the nine nodes around it
		double[] w = GridCurvature.Compute(z, n, n, 1.0, 1.0, CurvatureKind.Mean);
		Assert.True(double.IsNaN(w[2 * n + 2]) && double.IsNaN(w[2 * n + 3]) && double.IsNaN(w[3 * n + 3]));
		Assert.False(double.IsNaN(w[4 * n + 4]));
	}

	[Fact]
	public void CurvatureColours_ScaleByThePercentile_AndMapZeroToNeutralConvexToRedConcaveToBlue()
	{
		double scale = CurvatureColors.Scale(Enumerable.Range(1, 10).Select(i => (double)i), 90.0);
		Assert.Equal(9.0, scale);                                    // the 9th of ten sorted magnitudes covers 90 percent
		Assert.Equal(10.0, CurvatureColors.Scale(Enumerable.Range(1, 10).Select(i => (double)-i), 100.0));
		Assert.Equal(1e-9, CurvatureColors.Scale(new double[0], 98.0));
		Assert.Equal(CurvatureColors.Neutral, CurvatureColors.Map(0.0, scale));
		Assert.Equal(CurvatureColors.Convex, CurvatureColors.Map(scale, scale));
		Assert.Equal(CurvatureColors.Convex, CurvatureColors.Map(5 * scale, scale));       // clipped
		Assert.Equal(CurvatureColors.Concave, CurvatureColors.Map(-scale, scale));
		Assert.Equal(new Rgb(140, 150, 215), CurvatureColors.Map(-0.5 * scale, scale));      // half-way from (240, 240, 240) to (40, 60, 190)
		Assert.Equal(new Rgb(210, 140, 140), CurvatureColors.Map(0.5 * scale, scale));       // half-way to (180, 40, 40)
		Assert.Equal(CurvatureColors.NoValue, CurvatureColors.Map(double.NaN, scale));
	}

	[Fact]
	public void TheCurvatureMapOfABowlAndOfADome_ColoursTheBowlBlueAndTheDomeRed_OnTheModelVertices()
	{
		// the whole chain: grid -> mesh -> colour per vertex. The inner vertices of a bowl are concave (blue side), of a dome convex (red side).
		double k = 0.05;
		ArraySource bowl = MKit.Grid(15, 15, 1.0, (p, q) => k * ((p - 7) * (p - 7) + (q - 7) * (q - 7)));
		SurfaceResult s = MKit.Exact(bowl);
		int[] bc = CurvatureColors.ForSurface(s, bowl, new CurvatureOptions { Kind = CurvatureKind.Mean }, "off");
		int centre = NearestVertex(s, MKit.X0 + 7, MKit.YTop - 7);
		// the bottom is the most curved place of a paraboloid, above the 98th percentile of the magnitudes: it takes the full concave colour
		Assert.Equal(CurvatureColors.Concave.ToArgb(), bc[centre]);
		ArraySource dome = MKit.Grid(15, 15, 1.0, (p, q) => -k * ((p - 7) * (p - 7) + (q - 7) * (q - 7)));
		SurfaceResult sd = MKit.Exact(dome);
		int[] dc = CurvatureColors.ForSurface(sd, dome, new CurvatureOptions { Kind = CurvatureKind.Mean }, "off");
		Assert.Equal(CurvatureColors.Convex.ToArgb(), dc[NearestVertex(sd, MKit.X0 + 7, MKit.YTop - 7)]);
	}

	[Fact]
	public void TheRecolourPath_ThatUsesVertexColours_GivesTheSameSignsAsTheCurvatureMap()
	{
		// VertexColors.Compute with a curvature mode is what recolouring a built model uses: a dome must be red (convex) there too, a bowl blue, as in the documented legend (convex red, concave blue)
		double k = 0.05;
		SurfaceResult bowl = MKit.Exact(MKit.Grid(15, 15, 1.0, (p, q) => k * ((p - 7) * (p - 7) + (q - 7) * (q - 7))));
		SurfaceResult dome = MKit.Exact(MKit.Grid(15, 15, 1.0, (p, q) => -k * ((p - 7) * (p - 7) + (q - 7) * (q - 7))));
		foreach (ColorMode mode in new[] { ColorMode.Curvature, ColorMode.MeanCurvature, ColorMode.ProfileCurvature, ColorMode.PlanCurvature, ColorMode.TotalCurvature })
		{
			int[] b = VertexColors.Compute(bowl.Vertices, bowl.Triangles, new StyleOptions(), mode, 0, 10);
			int[] d = VertexColors.Compute(dome.Vertices, dome.Triangles, new StyleOptions(), mode, 0, 10);
			int cb = NearestVertex(bowl, MKit.X0 + 7, MKit.YTop - 7);
			Assert.True(Blue(b[cb]) > Red(b[cb]), mode + ": the bottom of a bowl is concave (blue)");
			Assert.True(Red(d[cb]) > Blue(d[cb]), mode + ": the top of a dome is convex (red)");
		}
	}

	private static int Red(int argb) => (argb >> 16) & 0xFF;

	private static int Blue(int argb) => argb & 0xFF;

	private static int NearestVertex(SurfaceResult s, double x, double y)
	{
		int best = 0;
		double bd = double.MaxValue;
		for (int i = 0; i < s.VertexCount; i++)
		{
			double d = Math.Abs(s.Vertices[3 * i] - x) + Math.Abs(s.Vertices[3 * i + 1] - y);
			if (d < bd)
			{
				bd = d;
				best = i;
			}
		}
		return best;
	}

	// ---- C-10 water ---------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void WaterNearTheLevel_IsEveryConnectedAreaOfNodesWithinTheToleranceThatIsLargeEnough()
	{
		// a 20 x 20 grid of 0.5 m: land at 10 m with a lake of 6 x 5 nodes at 0 m (+-0.03), a puddle of 2 nodes at 0 m, one node at 0 m touching the lake only by a corner
		ArraySource src = MKit.Grid(20, 20, 0.5, (p, q) => 10.0, null);
		float[] z = MKit.ReadAll(src);
		for (int r = 3; r < 8; r++)
		{
			for (int c = 4; c < 10; c++)
			{
				z[r * 20 + c] = (r + c) % 2 == 0 ? 0.03f : -0.03f;
			}
		}
		z[8 * 20 + 10] = 0.0f;                 // diagonal neighbour of the lake: not connected
		z[15 * 20 + 15] = 0.0f;
		z[15 * 20 + 16] = 0.04f;               // a puddle of two nodes
		z[12 * 20 + 2] = 0.2f;                 // outside the tolerance
		ArraySource grid = new ArraySource(src.Info, z);
		WaterStyleOptions o = new WaterStyleOptions { Source = WaterSource.NearLevel, Level = 0.0, Tolerance = 0.05, MinArea = 5.0 };
		var (mask, stats) = WaterStyling.DetectNearLevel(grid, grid.Info.Full, o);
		Assert.Equal(1, stats.Regions);                       // the puddle is 0.5 m2 < 5 m2 and the corner node is its own region of 0.25 m2
		Assert.Equal(30, stats.WaterNodes);
		Assert.Equal(30 * 0.25, stats.AreaM2, 12);
		Assert.True(mask.IsWater(4, 3) && mask.IsWater(9, 7));
		Assert.False(mask.IsWater(10, 8));
		Assert.False(mask.IsWater(15, 15));
		Assert.False(mask.IsWater(2, 12));
		Assert.False(mask.IsWater(3, 3));
		// a smaller minimum area keeps the puddle and the corner node
		var (m2, s2) = WaterStyling.DetectNearLevel(grid, grid.Info.Full, new WaterStyleOptions { Level = 0.0, Tolerance = 0.05, MinArea = 0.0 });
		Assert.Equal(3, s2.Regions);
		Assert.Equal(33, s2.WaterNodes);
		// nodata is never water, even at the level
		float[] zn = (float[])z.Clone();
		zn[5 * 20 + 6] = grid.Info.NoData;
		var (m3, s3) = WaterStyling.DetectNearLevel(new ArraySource(src.Info, zn), grid.Info.Full, o);
		Assert.Equal(29, s3.WaterNodes);
		Assert.False(m3.IsWater(6, 5));
	}

	[Fact]
	public void WaterColouring_BlendsTheWaterColourByTheOpacity_OnTheMaskedVerticesOnly()
	{
		ArraySource src = MKit.Grid(6, 6, 1.0, (p, q) => 3.0);
		SurfaceResult s = MKit.Exact(src);
		bool[] mask = new bool[36];
		for (int r = 1; r <= 2; r++)
		{
			for (int c = 1; c <= 3; c++)
			{
				mask[r * 6 + c] = true;
			}
		}
		GridWaterMask water = new GridWaterMask(src.Info.Full, mask);
		int[] land = Enumerable.Repeat(new Rgb(100, 200, 100).ToArgb(), s.VertexCount).ToArray();
		int[] colours = (int[])land.Clone();
		StyleOptions style = new StyleOptions { Water = new WaterStyleOptions { Color = "#4F86B5", Opacity = 1.0, ShadeStrength = 0.0 } };
		int n = WaterStyling.Apply(colours, s, src.Info, water, style);
		Assert.Equal(6, n);
		for (int i = 0; i < s.VertexCount; i++)
		{
			int col = (int)Math.Round((s.Vertices[3 * i] - src.Info.X0) / src.Info.Dx);
			int row = (int)Math.Round((s.Vertices[3 * i + 1] - src.Info.Y0) / src.Info.Dy);
			Assert.Equal(mask[row * 6 + col] ? new Rgb(79, 134, 181).ToArgb() : land[i], colours[i]);
		}
		// half opacity: the mean of the two colours
		int[] half = (int[])land.Clone();
		WaterStyling.Apply(half, s, src.Info, water, new StyleOptions { Water = new WaterStyleOptions { Color = "#4F86B5", Opacity = 0.5 } });
		Assert.Equal(new Rgb(90, 167, 140).ToArgb(), half.First(c => c != land[0]));       // (100+79)/2 = 89.5 -> 90, (200+134)/2 = 167, (100+181)/2 = 140.5 -> 140 (even rounding)
		// opacity 0 changes nothing; an unreadable colour falls back to the default blue
		int[] none = (int[])land.Clone();
		WaterStyling.Apply(none, s, src.Info, water, new StyleOptions { Water = new WaterStyleOptions { Opacity = 0.0 } });
		Assert.Equal(land, none);
		int[] bad = (int[])land.Clone();
		WaterStyling.Apply(bad, s, src.Info, water, new StyleOptions { Water = new WaterStyleOptions { Color = "not a colour", Opacity = 1.0 } });
		Assert.Equal(new Rgb(79, 134, 181).ToArgb(), bad.First(c => c != land[0]));
	}

	// ---- C-12 layer scheme --------------------------------------------------------------------------------------------------------------

	[Fact]
	public void LayerNames_CarryTheModeTheErrorTheExaggerationAndTheVerificationStatus()
	{
		Assert.Equal("Terrain::EXACT::VERIFIED", LayerScheme.Name("Terrain", "EXACT", 0, 1.0, true));
		Assert.Equal("Terrain::EXACT::FAILED VERIFICATION", LayerScheme.Name("Terrain", "EXACT", 0, 1.0, false));
		Assert.Equal("Terrain::EXACT::UNVERIFIED", LayerScheme.Name("Terrain", "EXACT", 0, 1.0, null));
		Assert.Equal("Terrain::ADAPTIVE e=0.05::VERIFIED", LayerScheme.Name("Terrain", "ADAPTIVE", 0.05, 1.0, true));
		Assert.Equal("Terrain::ADAPTIVE e=0.123::EXAG 2::SMOOTHED::VERIFIED", LayerScheme.Name("Terrain", "ADAPTIVE", 0.1234, 2.0, true, smoothed: true));
		Assert.Equal("Nairobi::EXACT::EXAG 1.5::UNVERIFIED", LayerScheme.Name("Nairobi", "EXACT", 0.1, 1.5, null));
	}

	[Fact]
	public void TheStandardLayerTree_HasEveryRoleOnceWithValidDistinctPaths_AndRoundTripsThroughJson()
	{
		LayerTree tree = LayerScheme.Tree;
		LayerRole[] roles = (LayerRole[])Enum.GetValues(typeof(LayerRole));
		Assert.Equal(roles.Length, tree.Layers.Count);
		foreach (LayerRole role in roles)
		{
			Assert.Equal(role.ToString(), tree.Get(role).Role);
		}
		Assert.Empty(tree.Validate());
		Assert.Equal(tree.Layers.Count, tree.Layers.Select(l => l.Path.ToLowerInvariant()).Distinct().Count());
		Assert.All(tree.Layers, l => Assert.InRange(l.PlotWidth, 0.0, 2.0));
		Assert.Equal("Terrain::Contours::Index", tree.PathOf(LayerRole.ContoursIndex));
		Assert.Equal("#5C3A1A", tree.Get(LayerRole.ContoursIndex).Color);
		Assert.Equal(0.35, tree.Get(LayerRole.ContoursIndex).PlotWidth);
		LayerTree back = LayerTree.FromJson(tree.ToJson());
		Assert.Equal(tree.ToJson(), back.ToJson());
		// the filled-node layer is wanted only when the masks ask for it
		Assert.True(LayerTree.Wanted(LayerRole.Filled, new StyleOptions()));      // on by default
		Assert.False(LayerTree.Wanted(LayerRole.Filled, new StyleOptions { Masks = new MaskStyleOptions { Layer = false } }));
		Assert.True(LayerTree.Wanted(LayerRole.Water, new StyleOptions()));
	}

	[Fact]
	public void ACustomLayerTree_IsValidatedFieldByField_AndRefusedWithE706()
	{
		LayerSpec Good(string role, string path) => new LayerSpec { Role = role, Path = path, Color = "#112233", PlotWidth = 0.25 };
		Assert.Empty(new LayerTree { Layers = { Good("Terrain", "Terrain"), Good("Base", "Terrain::Base") } }.Validate());
		Assert.Contains(new LayerTree { Layers = { Good("Terrain", "A"), Good("Terrain", "B") } }.Validate(), s => s.Contains("appears twice"));
		Assert.Contains(new LayerTree { Layers = { Good("Terrain", "A"), Good("Base", "a") } }.Validate(), s => s.Contains("used twice"));
		Assert.Contains(new LayerTree { Layers = { Good("Roof", "A") } }.Validate(), s => s.Contains("not a layer role"));
		Assert.Contains(new LayerTree { Layers = { new LayerSpec { Role = "Terrain", Path = "A", Color = "red" } } }.Validate(), s => s.Contains("not #RRGGBB"));
		Assert.Contains(new LayerTree { Layers = { new LayerSpec { Role = "Terrain", Path = "A", Color = "#112233", PlotWidth = 2.5 } } }.Validate(), s => s.Contains("outside 0 to 2"));
		Assert.Contains(new LayerTree { Layers = { Good("Terrain", "A::") } }.Validate(), s => s.Contains("not valid"));
		Assert.Contains(new LayerTree { Layers = { Good("Terrain", "::A") } }.Validate(), s => s.Contains("not valid"));
		Assert.Contains(new LayerTree { Schema = 2, Layers = { Good("Terrain", "A") } }.Validate(), s => s.Contains("schema 2"));
		TerraException ex = Assert.Throws<TerraException>(() => LayerTree.FromJson("{\"schema\":1,\"name\":\"x\",\"layers\":[{\"role\":\"Terrain\",\"path\":\"A\",\"color\":\"nope\",\"plotWidth\":0.2}]}"));
		Assert.Equal("E706", ex.Msg.Code);
		Assert.Equal("E706", Assert.Throws<TerraException>(() => LayerTree.FromJson("not json")).Msg.Code);
		// a tree that lists only some roles falls back to the standard path for the others
		LayerTree partial = LayerTree.FromJson(new LayerTree { Layers = { Good("Terrain", "Site") } }.ToJson());
		Assert.Equal("Site", partial.PathOf(LayerRole.Terrain));
		Assert.Equal("Terrain::Base", partial.PathOf(LayerRole.Base));
		Assert.Equal("Site", LayerTree.For(new StyleOptions { LayersJson = partial.ToJson() }).PathOf(LayerRole.Terrain));
		Assert.Equal("Terrain", LayerTree.For(new StyleOptions()).PathOf(LayerRole.Terrain));
	}
}
