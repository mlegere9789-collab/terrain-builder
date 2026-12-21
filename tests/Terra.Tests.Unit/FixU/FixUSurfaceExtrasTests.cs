using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-2, part 2: the surface and solid extras of the plan (S-07 to S-11, S-13, L-04 to L-06, L-11, V-06, Z-06). The surfaces are analytic and every expected number is derived by hand
/// (areas, volumes, thicknesses, counts); the mesh measures come from the independent helpers of MKit, not from Terra.Verify.
/// </summary>
public sealed class FixUSurfaceExtrasTests
{
	// ---- S-09 quad mesh --------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheQuadMeshOfAGrid_HasOneQuadPerCell_EachOfTheAreaOfACell_CounterClockwiseSeenFromAbove()
	{
		ArraySource src = MKit.Plane(9, 6, 0.5, 0.2, -0.1, 30.0);        // 8 x 5 cells of 0.5 m
		SurfaceResult s = MKit.Exact(src);
		QuadMesh q = QuadMesh.FromExactGrid(s);
		Assert.Equal(8 * 5, q.QuadCount);
		Assert.Equal(9 * 6, q.VertexCount);
		double area = 0.0;
		for (int i = 0; i < q.QuadCount; i++)
		{
			double[] px = new double[4], py = new double[4];
			for (int k = 0; k < 4; k++)
			{
				px[k] = q.Vertices[3 * q.Quads[4 * i + k]];
				py[k] = q.Vertices[3 * q.Quads[4 * i + k] + 1];
			}
			double a = 0.0;                                        // shoelace: positive when counter-clockwise seen from above
			for (int k = 0; k < 4; k++)
			{
				a += px[k] * py[(k + 1) % 4] - px[(k + 1) % 4] * py[k];
			}
			Assert.Equal(0.25, a / 2.0, 9);
			area += a / 2.0;
		}
		Assert.Equal(8 * 5 * 0.25, area, 9);
		// split into triangles it has the area of the plane: 40 cells of 0.25 m2 on a plane of gradient (0.2, -0.1) -> the sloping area is larger by sqrt(1 + 0.04 + 0.01)
		int[] tri = q.ToTriangles();
		Assert.Equal(2 * q.QuadCount * 3, tri.Length);
		Assert.Equal(40 * 0.25 * Math.Sqrt(1.05), MKit.Area(q.Vertices, tri), 9);
	}

	[Fact]
	public void TheQuadMesh_IsExactAtEveryNode_LeavesNoQuadOverAHole_AndRoundTripsThroughObj()
	{
		ArraySource bowl = MKit.Paraboloid(7, 7, 1.0, 0.1, 5.0);
		SurfaceResult s = MKit.Exact(bowl);
		QuadMesh q = QuadMesh.FromExactGrid(s);
		QuadCheck check = q.Check(bowl, MKit.Whole(bowl));
		Assert.True(check.Exact, check.ToString());
		Assert.Equal(49, check.NodesChecked);
		Assert.Equal(0, check.Missing);
		Assert.Equal(0.0, check.MaxAbs);
		// a node with no data removes the four quads around it
		ArraySource holed = MKit.Grid(7, 7, 1.0, (p, qq) => 5.0 + 0.1 * p, (c, r) => c == 3 && r == 3);
		QuadMesh withHole = QuadMesh.FromExactGrid(MKit.Exact(holed));
		Assert.Equal(36 - 4, withHole.QuadCount);
		string path = Path.Combine(Path.GetTempPath(), "terra-fixu-quad-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".obj");
		try
		{
			q.WriteObj(path, "paraboloid");
			QuadMesh back = QuadMesh.ReadObj(path);
			Assert.Equal(q.Quads, back.Quads);
			Assert.Equal(q.Vertices.Length, back.Vertices.Length);
			for (int i = 0; i < q.Vertices.Length; i++)
			{
				Assert.Equal(q.Vertices[i], back.Vertices[i], 9);
			}
		}
		finally
		{
			File.Delete(path);
		}
		// the quad mesh needs the exact grid: an adaptive surface is refused
		SurfaceResult tin = MKit.Tin(MKit.Plane(9, 9, 1.0, 0.1, 0.0, 3.0), 0.05);
		Assert.Equal("E790", Assert.Throws<TerraException>(() => QuadMesh.FromExactGrid(tin)).Msg.Code);
	}

	// ---- S-08 control-point surface ------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheControlSurface_ReproducesAPlaneAndAParaboloid_AndItsReportedDeviationIsTheMeasuredOne()
	{
		foreach (ArraySource src in new[] { MKit.Plane(21, 21, 1.0, 0.3, -0.2, 40.0), MKit.Paraboloid(21, 21, 1.0, 0.02, 10.0) })
		{
			ControlSurface cs = ControlSurface.Fit(src, MKit.Whole(src), 0.01);
			Assert.True(cs.MeetsTolerance);
			Assert.True(cs.MaxDeviation < 1e-5, "a surface of degree 3 reproduces a quadratic up to the rounding of 32-bit heights: " + cs.MaxDeviation);
			Assert.Equal(441, cs.NodeCount);
			Assert.Equal("APPROXIMATING", ControlSurface.Label);
			Assert.Contains("APPROXIMATING", cs.Description);
			Assert.Equal(0.01, cs.Tolerance);
		}
	}

	[Fact]
	public void TheControlSurface_OfAWavySurface_MeetsItsToleranceWithFewerControlPointsThanNodes_AndTheDeviationIsMeasuredIndependently()
	{
		ArraySource wave = MKit.Sinusoid(33, 33, 1.0, 1.5, 1.0, 20.0);        // one full wave over 32 m
		double tolerance = 0.05;
		ControlSurface cs = ControlSurface.Fit(wave, MKit.Whole(wave), tolerance);
		Assert.True(cs.MeetsTolerance, cs.Description);
		Assert.True(cs.CountU * cs.CountV < 33 * 33, "an approximating surface has fewer control points than nodes");
		Assert.True(cs.CountU >= cs.DegreeU + 1);
		// measure it ourselves: the surface evaluated at every node against the node height
		float[] z = MKit.ReadAll(wave);
		double worst = 0.0, sum2 = 0.0;
		for (int r = 0; r < 33; r++)
		{
			for (int c = 0; c < 33; c++)
			{
				double d = cs.HeightAt(wave.Info.X(c), wave.Info.Y(r)) - z[r * 33 + c];
				worst = Math.Max(worst, Math.Abs(d));
				sum2 += d * d;
			}
		}
		Assert.Equal(cs.MaxDeviation, worst, 6);
		Assert.Equal(cs.RmsDeviation, Math.Sqrt(sum2 / (33.0 * 33.0)), 6);
		Assert.True(worst <= tolerance);
		// a tighter tolerance never uses fewer control points
		ControlSurface tight = ControlSurface.Fit(wave, MKit.Whole(wave), 0.005);
		Assert.True(tight.CountU * tight.CountV >= cs.CountU * cs.CountV);
		Assert.True(tight.MaxDeviation <= cs.MaxDeviation + 1e-9);
	}

	// ---- S-10 smoothing -------------------------------------------------------------------------------------------------------------------

	private static float[] Spike(int n, float background, float height) { float[] z = Enumerable.Repeat(background, n * n).ToArray(); z[(n / 2) * n + n / 2] = background + height; return z; }

	[Fact]
	public void Smoothing_IsOffByDefault_AndNeverChangesAConstantOrAnInteriorPlane()
	{
		int n = 15;
		float[] plane = Enumerable.Range(0, n * n).Select(i => (float)(10.0 + 0.5 * (i % n) - 0.25 * (i / n))).ToArray();
		Assert.False(new SmoothingOptions().Enabled);
		Assert.Equal(plane, Smoothing.Apply(plane, n, n, -9999f, new SmoothingOptions()));
		foreach (SmoothingMethod m in new[] { SmoothingMethod.Gaussian, SmoothingMethod.Median, SmoothingMethod.Laplacian })
		{
			SmoothingOptions o = new SmoothingOptions { Method = m, Strength = 1.0, Iterations = 2 };
			float[] constant = Smoothing.Apply(Enumerable.Repeat(7.5f, n * n).ToArray(), n, n, -9999f, o);
			Assert.All(constant, v => Assert.Equal(7.5f, v));
			// a plane is unchanged away from the border (the average of a symmetric neighbourhood of a plane is its centre)
			float[] sm = Smoothing.Apply(plane, n, n, -9999f, o);
			int margin = Smoothing.Margin(o) + 1;
			for (int r = margin; r < n - margin; r++)
			{
				for (int c = margin; c < n - margin; c++)
				{
					Assert.Equal(plane[r * n + c], sm[r * n + c], 4);
				}
			}
		}
	}

	[Fact]
	public void GaussianSmoothingOfASpike_LowersItByTheSeparableKernelWeight_AndSpreadsItsHeight()
	{
		int n = 21;
		double sigma = 1.0;
		float[] z = Spike(n, 0f, 9f);
		float[] sm = Smoothing.Apply(z, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Gaussian, Strength = sigma });
		int R = (int)Math.Ceiling(3 * sigma);
		double[] g = Enumerable.Range(-R, 2 * R + 1).Select(j => Math.Exp(-0.5 * j * j / (sigma * sigma))).ToArray();
		double sum = g.Sum();
		// the spike value is 9 * (w0 / sum)^2, its direct neighbour 9 * (w0 w1) / sum^2, a diagonal neighbour 9 * (w1 w1) / sum^2
		double w0 = 1.0, w1 = Math.Exp(-0.5);
		int c0 = n / 2;
		Assert.Equal(9.0 * w0 * w0 / (sum * sum), sm[c0 * n + c0], 5);
		Assert.Equal(9.0 * w0 * w1 / (sum * sum), sm[c0 * n + c0 + 1], 5);
		Assert.Equal(9.0 * w1 * w1 / (sum * sum), sm[(c0 + 1) * n + c0 + 1], 5);
		// the volume of a Gaussian filter inside the interior is kept: the sum of the heights is unchanged
		Assert.Equal(9.0, sm.Sum(v => (double)v), 3);
		Assert.True(sm[c0 * n + c0] < 9f);
	}

	[Fact]
	public void MedianSmoothing_RemovesASpikeCompletely_AndKeepsAStraightEdgeExactly_WhereGaussianBlursIt()
	{
		int n = 15;
		float[] spike = Spike(n, 3f, 20f);
		float[] cleaned = Smoothing.Apply(spike, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Median, Strength = 1.0 });
		Assert.All(cleaned, v => Assert.Equal(3f, v));
		// a step edge of 10 m between column 6 and 7: the 3 x 3 median keeps every node on its side of the edge
		float[] step = Enumerable.Range(0, n * n).Select(i => (i % n) < 7 ? 0f : 10f).ToArray();
		float[] med = Smoothing.Apply(step, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Median, Strength = 1.0 });
		Assert.Equal(step, med);
		float[] gauss = Smoothing.Apply(step, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Gaussian, Strength = 1.0 });
		Assert.NotEqual(step, gauss);
		Assert.InRange(gauss[7 * n + 6], 0.5f, 5f);        // a Gaussian lifts the node next to the edge
	}

	[Fact]
	public void LaplacianSmoothing_MovesANodeTowardsTheMeanOfItsEightNeighboursByTheStrength()
	{
		int n = 9;
		float[] z = Spike(n, 0f, 8f);
		float[] full = Smoothing.Apply(z, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Laplacian, Strength = 1.0, Iterations = 1 });
		int c0 = n / 2;
		Assert.Equal(0f, full[c0 * n + c0]);                     // the spike becomes the mean of its neighbours, 0
		Assert.Equal(1f, full[c0 * n + c0 + 1]);                 // a neighbour gets one eighth of the spike (8 neighbours, one of them the spike)
		Assert.Equal(1f, full[(c0 + 1) * n + c0 + 1]);
		Assert.Equal(0f, full[(c0 + 2) * n + c0]);
		float[] half = Smoothing.Apply(z, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Laplacian, Strength = 0.5, Iterations = 1 });
		Assert.Equal(4f, half[c0 * n + c0]);                     // halfway from 8 to 0
		Assert.Equal(0.5f, half[c0 * n + c0 + 1]);
		float[] twice = Smoothing.Apply(z, n, n, -9999f, new SmoothingOptions { Method = SmoothingMethod.Laplacian, Strength = 1.0, Iterations = 2 });
		Assert.Equal(1f, twice[c0 * n + c0], 4);                 // after the first pass the eight neighbours are 1 each: the centre becomes their mean, 1
	}

	[Fact]
	public void Smoothing_LeavesNodataAlone_AndDoesNotUseItAsAHeight()
	{
		int n = 7;
		float nd = -9999f;
		float[] z = Enumerable.Repeat(5f, n * n).ToArray();
		z[3 * n + 3] = nd;
		foreach (SmoothingMethod m in new[] { SmoothingMethod.Gaussian, SmoothingMethod.Median, SmoothingMethod.Laplacian })
		{
			float[] sm = Smoothing.Apply(z, n, n, nd, new SmoothingOptions { Method = m, Strength = 1.0, Iterations = 1 });
			Assert.Equal(nd, sm[3 * n + 3]);
			Assert.All(sm.Where((v, i) => i != 3 * n + 3), v => Assert.Equal(5f, v, 4));
		}
		Assert.Throws<ArgumentException>(() => Smoothing.Apply(z, 3, 3, nd, new SmoothingOptions { Method = SmoothingMethod.Gaussian }));
		// a strength of 0 or below switches smoothing off (Enabled is false): the heights come back as they were
		Assert.Equal(z, Smoothing.Apply(z, n, n, nd, new SmoothingOptions { Method = SmoothingMethod.Gaussian, Strength = -1.0 }));
	}

	[Fact]
	public void TheSmoothingReport_CountsAndMeasuresTheChange_AndSaysSMOOTHED()
	{
		int n = 9;
		float[] z = Spike(n, 2f, 6f);
		SmoothingOptions o = new SmoothingOptions { Method = SmoothingMethod.Median, Strength = 1.0 };
		float[] sm = Smoothing.Apply(z, n, n, -9999f, o);
		SmoothingReport r = Smoothing.Compare(z, sm, n, n, -9999f, o);
		Assert.Equal(81, r.NodesChecked);
		Assert.Equal(1, r.NodesChanged);
		Assert.Equal(6.0, r.MaxChange);
		Assert.Equal(6.0 / 81.0, r.MeanAbsChange, 12);
		Assert.Equal(Math.Sqrt(36.0 / 81.0), r.Rms, 12);
		Assert.Equal(4, r.MaxCol);
		Assert.Equal(4, r.MaxRow);
		Assert.StartsWith("SMOOTHED: Median", r.Describe());
		// a mask restricts the check to the nodes inside it
		bool[] mask = new bool[81];
		mask[0] = true;
		Assert.Equal(0, Smoothing.Compare(z, sm, n, n, -9999f, o, null, mask).NodesChanged);
	}

	// ---- S-11 mesh quality -------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void MeshQuality_WeldsExactlyCoincidentVerticesOnly()
	{
		// two triangles of a square with the shared edge written twice (4 + 2 duplicated vertices), and a vertex that is 1e-9 away (not welded)
		double[] v = { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 0, 0, 1, 1, 0, 0, 1, 0, 1e-9 + 5, 5, 0 };
		int[] t = { 0, 1, 2, 3, 4, 5 };
		MeshQualityResult r = MeshQuality.Run(v, t, new MeshQualityOptions { WeldExact = true });
		Assert.Equal(2, r.Report.WeldedVertices);
		Assert.Equal(2, r.Report.TrianglesOut);
		Assert.Equal(r.Triangles[0], r.Triangles[3]);       // both triangles now start at the same vertex
		Assert.Equal(7, r.Report.VerticesIn);
		Assert.Equal(new[] { 0, 1, 2, 0, 2, 3 }, r.Triangles);
		// almost coincident vertices are kept apart
		double[] near = { 0, 0, 0, 1e-9, 0, 0, 0, 1, 0 };
		Assert.Equal(0, MeshQuality.Run(near, new[] { 0, 1, 2 }, new MeshQualityOptions { WeldExact = true }).Report.WeldedVertices);
	}

	[Fact]
	public void MeshQuality_RemovesDegenerateTriangles_AndSaysHowManyOfEachKind()
	{
		double[] v = { 0, 0, 0, 1, 0, 0, 0, 1, 0, 2, 0, 0, 4, 0, 0, double.NaN, 0, 0 };
		int[] t =
		{
			0, 1, 2,        // good, area 1/2
			0, 0, 1,        // repeated vertex
			0, 3, 4,        // three points on a line: zero area
			0, 1, 5,        // a vertex that is not a number
			1, 3, 2,        // good
		};
		MeshQualityResult r = MeshQuality.Run(v, t, new MeshQualityOptions { RemoveDegenerate = true });
		Assert.Equal(1, r.Report.RepeatedVertexTriangles);
		Assert.Equal(1, r.Report.ZeroAreaTriangles);
		Assert.Equal(1, r.Report.NonFiniteTriangles);
		Assert.Equal(3, r.Report.RemovedTriangles);
		Assert.Equal(2, r.Report.TrianglesOut);
		Assert.Equal(new[] { 0, 1, 2, 1, 3, 2 }, r.Triangles);
		Assert.Equal(new[] { 0, -1, -1, -1, 1 }.Length, r.TriangleMap.Length);
		Assert.Equal(0, r.TriangleMap[0]);
		Assert.Equal(1, r.TriangleMap[4]);
		// the area threshold: a sliver of area 0.01 stays at 0 and goes at 0.1
		double[] sliver = { 0, 0, 0, 1, 0, 0, 0, 0.02, 0 };
		Assert.Equal(1, MeshQuality.Run(sliver, new[] { 0, 1, 2 }, new MeshQualityOptions { RemoveDegenerate = true }).Report.TrianglesOut);
		Assert.Equal(0, MeshQuality.Run(sliver, new[] { 0, 1, 2 }, new MeshQualityOptions { RemoveDegenerate = true, DegenerateArea = 0.1 }).Report.TrianglesOut);
	}

	[Fact]
	public void MeshQuality_UnifiesNormals_SoAClosedSolidIsOutwardWithPositiveVolume()
	{
		(double[] v, int[] t) = MKit.Box(0, 0, 0, 2, 3, 4);
		Assert.Equal(24.0, MKit.SignedVolume(v, t), 9);
		// one face flipped
		int[] oneFlipped = (int[])t.Clone();
		(oneFlipped[7], oneFlipped[8]) = (oneFlipped[8], oneFlipped[7]);      // a triangle of the top face (a face through the first vertex would not change the volume taken about it)
		Assert.NotEqual(24.0, MKit.SignedVolume(v, oneFlipped), 6);
		MeshQualityResult fixedFace = MeshQuality.Run(v, oneFlipped, new MeshQualityOptions { UnifyNormals = true });
		Assert.Equal(24.0, MKit.SignedVolume(v, fixedFace.Triangles), 9);
		Assert.Equal(1, fixedFace.Report.FlippedTriangles);
		Assert.Equal(1, fixedFace.Report.Components);
		Assert.Equal(0, fixedFace.Report.NonManifoldEdges);
		// the whole solid inside out
		int[] inside = new int[t.Length];
		for (int i = 0; i < t.Length; i += 3)
		{
			inside[i] = t[i];
			inside[i + 1] = t[i + 2];
			inside[i + 2] = t[i + 1];
		}
		Assert.Equal(-24.0, MKit.SignedVolume(v, inside), 9);
		MeshQualityResult turned = MeshQuality.Run(v, inside, new MeshQualityOptions { UnifyNormals = true });
		Assert.Equal(24.0, MKit.SignedVolume(v, turned.Triangles), 9);
		Assert.Equal(1, turned.Report.ComponentsFlippedOutward);
		// the quality tools change nothing when they are all off
		MeshQualityResult same = MeshQuality.Run(v, t, new MeshQualityOptions());
		Assert.Equal(t, same.Triangles);
		Assert.Equal(v, same.Vertices);
	}

	// ---- L-04 shell, L-05 plinth, L-06 stepped base -------------------------------------------------------------------------------------------

	[Fact]
	public void AShell_OfATiltedPlane_HasTheVolumeOfItsSlopingAreaTimesTheThickness_BothOffsets()
	{
		double a = 0.3, b = -0.1, t = 0.75;
		SurfaceResult top = MKit.Exact(MKit.Plane(9, 9, 1.0, a, b, 20.0));           // 8 x 8 m
		double sloping = 64.0 * Math.Sqrt(1.0 + a * a + b * b);
		SolidResult normal = SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Shell, ShellThickness = t, ShellOffset = ShellOffset.Normal, CleanWalls = false });
		Assert.Equal("SHELL", normal.BaseKind);
		Assert.True(normal.IsShell);
		Assert.Equal(t, normal.ShellThickness);
		MKit.Topo topo = MKit.Topology(normal.Triangles);
		Assert.True(topo.ClosedManifold);
		Assert.Equal(2, topo.Euler);
		Assert.Equal(sloping * t, MKit.SignedVolume(normal.Vertices, normal.Triangles), 6);      // an oblique prism between two parallel planes t apart
		SolidResult vertical = SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Shell, ShellThickness = t, ShellOffset = ShellOffset.Vertical, CleanWalls = false });
		Assert.True(MKit.Topology(vertical.Triangles).ClosedManifold);
		Assert.Equal(64.0 * t, MKit.SignedVolume(vertical.Vertices, vertical.Triangles), 6);      // measured straight down, the volume is the area times the thickness
		Assert.Equal(top.Vertices.Length / 3, vertical.TopVertexCount);
	}

	[Fact]
	public void AShell_NeedsAPositiveThickness_E411()
	{
		SurfaceResult top = MKit.Exact(MKit.Plane(5, 5, 1.0, 0.0, 0.0, 10.0));
		Assert.Equal("E411", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Shell, ShellThickness = 0.0 })).Msg.Code);
		Assert.Equal("E411", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Shell, ShellThickness = -1.0 })).Msg.Code);
		// a thickness drawn for a print: 1.2 mm at 1:500 is 0.6 m
		Assert.Equal(0.6, new SolidOptions { ShellThicknessPrintedMm = 1.2 }.ResolveShell(500.0), 12);
		Assert.Equal(5.0, new SolidOptions().ResolveShell(500.0));
	}

	[Fact]
	public void APlinth_AddsABorderOfTheChosenWidthAndHeight_ToTheVolumeOfTheTerrainPrism()
	{
		// flat terrain at 10 m over 8 x 8 m, base 0, a plinth 2 m wide and 1 m high: 10 * 64 + 1 * (12 * 12 - 64) = 720
		SurfaceResult top = MKit.Exact(MKit.Plane(9, 9, 1.0, 0.0, 0.0, 10.0));
		SolidResult s = SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 2.0, PlinthHeight = 1.0 });
		Assert.Equal("PLINTH", s.BaseKind);
		MKit.Topo topo = MKit.Topology(s.Triangles);
		Assert.True(topo.ClosedManifold);
		Assert.Equal(2, topo.Euler);
		Assert.Equal(720.0, MKit.SignedVolume(s.Vertices, s.Triangles), 9);
		// the outline of the base is the terrain grown by the width on every side
		double minX = double.MaxValue, maxX = double.MinValue;
		for (int i = 0; i < s.Vertices.Length; i += 3)
		{
			minX = Math.Min(minX, s.Vertices[i]);
			maxX = Math.Max(maxX, s.Vertices[i]);
		}
		Assert.Equal(12.0, maxX - minX, 9);
		// a wider plinth, a taller one, the same terrain: the volume follows the formula
		SolidResult wide = SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 3.0, PlinthHeight = 2.0 });
		Assert.Equal(10.0 * 64.0 + 2.0 * (14.0 * 14.0 - 64.0), MKit.SignedVolume(wide.Vertices, wide.Triangles), 9);
	}

	[Fact]
	public void APlinth_ThatWouldStandAboveTheTerrain_OrHasNoSize_IsRefused()
	{
		SurfaceResult top = MKit.Exact(MKit.Plane(9, 9, 1.0, 0.0, 0.0, 10.0));
		Assert.Equal("E780", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 1.0, PlinthHeight = 10.0 })).Msg.Code);
		Assert.Equal("E781", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 0.0, PlinthHeight = 1.0 })).Msg.Code);
		Assert.Equal("E781", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 1.0, PlinthHeight = 0.0 })).Msg.Code);
		Assert.Equal("E781", Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { Base = BaseType.Plinth, BaseElevation = 0.0, PlinthWidth = 500.0, PlinthHeight = 1.0 })).Msg.Code);
	}

	[Fact]
	public void ASteppedBase_FollowsTheTerrainInSheetsOfTheChosenThickness_WithAtLeastTheMinimumThicknessEverywhere()
	{
		// z = 10 + x over 8 x 8 cells of 1 m; sheets of 3 m from 0, at least 1 m of material: the floor of the column of cells i is
		// 3 * floor((10 + i - 1) / 3): 9 9 9 12 12 12 15 15 -> cell thickness 10.5 + i minus the floor, summed over the 8 columns and 8 rows
		SurfaceResult top = MKit.Exact(MKit.Plane(9, 9, 1.0, 1.0, 0.0, 10.0));
		SolidOptions o = new SolidOptions { Base = BaseType.Stepped, BaseElevation = 0.0, CleanWalls = false, Extras = new SolidExtras { LayerThickness = 3.0, StepMinThickness = 1.0 } };
		SolidResult s = SolidBuilder.Build(top, o);
		Assert.Equal("STEPPED", s.BaseKind);
		MKit.Topo topo = MKit.Topology(s.Triangles);
		Assert.True(topo.ClosedManifold);
		Assert.Equal(2, topo.Euler);
		double perRow = 0.0;
		double[] floors = { 9, 9, 9, 12, 12, 12, 15, 15 };
		for (int i = 0; i < 8; i++)
		{
			perRow += 10.5 + i - floors[i];
			Assert.True(10.0 + i - floors[i] >= 1.0 - 1e-9, "the thinnest place of a cell keeps the minimum thickness");
		}
		Assert.Equal(8.0 * perRow, MKit.SignedVolume(s.Vertices, s.Triangles), 9);
		Assert.Equal(152.0, MKit.SignedVolume(s.Vertices, s.Triangles), 9);
		// the plan says the same: the level of a cell times the sheet is its floor
		List<int> loop = BoundaryLoop(top);
		SteppedPlan plan = SteppedPlan.Build(top.Vertices, top.Triangles, loop, 0.0, 3.0, 1.0);
		Assert.Equal(3.0 * plan.Level[0, 0], plan.FloorZ(plan.Level[0, 0]));
		Assert.Equal(9.0, plan.FloorZ(plan.Level[0, 4]));
		Assert.Equal(15.0, plan.FloorZ(plan.Level[7, 4]));
		Assert.Equal(0, plan.Adjustments);
	}

	private static List<int> BoundaryLoop(SurfaceResult top)
	{
		// the boundary of a regular grid surface, counter-clockwise, found from the edges used once
		Dictionary<int, int> next = new Dictionary<int, int>();
		HashSet<long> used = new HashSet<long>();
		for (int i = 0; i < top.Triangles.Length; i += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				used.Add(((long)top.Triangles[i + k] << 32) | (uint)top.Triangles[i + (k + 1) % 3]);
			}
		}
		for (int i = 0; i < top.Triangles.Length; i += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = top.Triangles[i + k], b = top.Triangles[i + (k + 1) % 3];
				if (!used.Contains(((long)b << 32) | (uint)a))
				{
					next[a] = b;
				}
			}
		}
		int start = next.Keys.Min();
		List<int> loop = new List<int>();
		int cur = start;
		do
		{
			loop.Add(cur);
			cur = next[cur];
		}
		while (cur != start);
		return loop;
	}

	[Fact]
	public void ASteppedBase_RefusesASheetOrAMinimumThatIsNotPositive_E782()
	{
		SurfaceResult top = MKit.Exact(MKit.Plane(9, 9, 1.0, 1.0, 0.0, 10.0));
		List<int> loop = BoundaryLoop(top);
		Assert.Equal("E782", Assert.Throws<TerraException>(() => SteppedPlan.Build(top.Vertices, top.Triangles, loop, 0.0, 0.0, 1.0)).Msg.Code);
		Assert.Equal("E782", Assert.Throws<TerraException>(() => SteppedPlan.Build(top.Vertices, top.Triangles, loop, 0.0, 3.0, 0.0)).Msg.Code);
		Assert.Equal("E782", Assert.Throws<TerraException>(() => SteppedPlan.Build(top.Vertices, top.Triangles, loop, 0.0, double.NaN, 1.0)).Msg.Code);
	}

	// ---- L-11 cut and fill ------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void CutAndFill_OfFlatGroundAgainstAPlane_AreTheAreaTimesTheDifference()
	{
		SurfaceResult flat = MKit.Exact(MKit.Plane(11, 11, 2.0, 0.0, 0.0, 10.0));       // 20 x 20 m = 400 m2 at z = 10
		CutFillResult down = CutFill.ComputePlane(flat, 7.0);
		Assert.Equal(3.0 * 400.0, down.Cut, 9);
		Assert.Equal(0.0, down.Fill, 12);
		Assert.Equal(-1200.0, down.Net, 9);                    // net = fill - cut: negative is a surplus to export
		Assert.Equal(400.0, down.CutArea, 9);
		Assert.Equal(400.0, down.CoveredArea, 9);
		Assert.Equal(0.0, down.UncoveredArea, 9);
		CutFillResult up = CutFill.ComputePlane(flat, 12.5);
		Assert.Equal(0.0, up.Cut, 12);
		Assert.Equal(2.5 * 400.0, up.Fill, 9);
		Assert.Equal(1000.0, up.Net, 9);
		Assert.Equal(400.0, up.FillArea, 9);
		CutFillResult same = CutFill.ComputePlane(flat, 10.0);
		Assert.Equal(0.0, same.Cut, 12);
		Assert.Equal(0.0, same.Fill, 12);
	}

	[Fact]
	public void CutAndFill_OfASlopeAgainstAPlaneThroughItsMiddle_AreEqual_AndTheWedgeVolumeIsExact()
	{
		// z = 10 + 0.5 x over 20 x 10 m. The plane at the middle height 15 cuts the east half (wedge: 0.5 * 10 m * 5 m height * 10 m width = 0.5 * 10 * 5 * 10 / ... ):
		// the east half rises to 5 m above the plane: the wedge is a triangular prism, area 0.5 * 10 * 5 = 25 m2 across, 10 m along: 250 m3; the fill is the same on the west
		SurfaceResult slope = MKit.Exact(MKit.Plane(21, 11, 1.0, 0.5, 0.0, 10.0));
		CutFillResult r = CutFill.ComputePlane(slope, 15.0);
		Assert.Equal(250.0, r.Cut, 9);
		Assert.Equal(250.0, r.Fill, 9);
		Assert.Equal(0.0, r.Net, 9);
		Assert.Equal(100.0, r.CutArea, 9);        // the east half, 10 x 10 m
		Assert.Equal(100.0, r.FillArea, 9);
		Assert.Equal(200.0, r.CoveredArea, 9);
		// a tilted design that is the terrain itself: nothing to move
		CutFillResult none = CutFill.Compute(slope.Vertices, slope.Triangles, DesignSurface.Tilted(10.0, 0.5, 0.0, MKit.X0, MKit.YTop - 10.0));
		Assert.Equal(0.0, none.Cut, 6);
		Assert.Equal(0.0, none.Fill, 6);
		// a design lower by 1 m everywhere: cut = area * 1
		CutFillResult one = CutFill.Compute(slope.Vertices, slope.Triangles, DesignSurface.Tilted(9.0, 0.5, 0.0, MKit.X0, MKit.YTop - 10.0));
		Assert.Equal(200.0, one.Cut, 6);
		Assert.Equal(0.0, one.Fill, 6);
	}

	[Fact]
	public void CutAndFill_AgainstADesignMesh_CountsOnlyTheAreaTheDesignCovers()
	{
		SurfaceResult flat = MKit.Exact(MKit.Plane(11, 11, 1.0, 0.0, 0.0, 10.0));       // 10 x 10 m
		// the design: a flat sheet at z = 8 over the west 4 m of the area only
		double x0 = MKit.X0, y0 = MKit.YTop - 10.0;
		double[] v = { x0, y0, 8, x0 + 4, y0, 8, x0 + 4, y0 + 10, 8, x0, y0 + 10, 8 };
		int[] t = { 0, 1, 2, 0, 2, 3 };
		CutFillResult r = CutFill.Compute(flat.Vertices, flat.Triangles, DesignSurface.Mesh(v, t, "sheet"));
		Assert.Equal(2.0 * 40.0, r.Cut, 9);
		Assert.Equal(40.0, r.CutArea, 9);
		Assert.Equal(40.0, r.CoveredArea, 9);
		Assert.Equal(60.0, r.UncoveredArea, 9);
		Assert.Contains("area without a design 60.00 m2", r.ToString());
	}

	// ---- V-06 sea level -----------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void SeaLevelDetection_FindsTheLargeNearZeroAreas_AndFlatteningSetsThemToExactlyZero()
	{
		int W = 20, H = 20;
		float[] z = new float[W * H];
		for (int i = 0; i < z.Length; i++)
		{
			z[i] = 5f;
		}
		for (int r = 2; r < 12; r++)
		{
			for (int c = 3; c < 13; c++)
			{
				z[r * W + c] = ((r + c) % 2 == 0) ? 0.04f : -0.03f;      // a 10 x 10 node lake that is not quite flat
			}
		}
		z[17 * W + 17] = 0.0f;                                         // a one-node puddle
		SeaLevelOptions o = new SeaLevelOptions { Detect = true, Flatten = true, ThresholdM = 0.05, MinAreaM2 = 50.0 };
		var (water, report) = SeaLevel.Detect(z, W, H, -9999f, o, 1.0);
		Assert.Equal(1, report.Components);
		Assert.Equal(100, report.WaterNodes);
		Assert.Equal(100.0, report.AreaM2, 9);
		Assert.Equal(100, water.Count(w => w));
		Assert.True(water[2 * W + 3] && water[11 * W + 12]);
		Assert.False(water[17 * W + 17]);
		Assert.False(water[2 * W + 13]);
		Assert.Equal(100, report.LargestComponentNodes);
		float[] flat = (float[])z.Clone();
		WaterReport flattened = SeaLevel.Flatten(flat, water, report);
		Assert.Equal(100L, flattened.Flattened);
		Assert.Equal(0.04, flattened.MaxChange, 6);
		for (int i = 0; i < z.Length; i++)
		{
			Assert.Equal(water[i] ? 0f : z[i], flat[i]);
		}
		// a threshold of 0.02 leaves nothing of the lake: its nodes are 0.03-0.04 away from zero
		Assert.Equal(0, SeaLevel.Detect(z, W, H, -9999f, new SeaLevelOptions { Detect = true, ThresholdM = 0.02, MinAreaM2 = 50.0 }, 1.0).Item2.Components);
		// and a minimum area above the lake leaves none
		Assert.Equal(0, SeaLevel.Detect(z, W, H, -9999f, new SeaLevelOptions { Detect = true, ThresholdM = 0.05, MinAreaM2 = 100.0 }, 1.0).Item2.Components);
	}

	// ---- Z-06 chunked build ---------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheChunkPlan_CoversTheWindowWithBlocksThatShareOneRowAndOneColumnOfNodes()
	{
		GridWindow win = new GridWindow(5, 7, 41, 33);
		List<ChunkPlanItem> plan = ChunkedBuild.Plan(win, 16);          // 15 cells per block: 40 / 15 -> 3 blocks across, 32 / 15 -> 3 down
		Assert.Equal(9, plan.Count);
		Assert.Equal(Enumerable.Range(0, 9), plan.Select(p => p.Index));
		Assert.Equal(5, plan[0].Window.Col0);
		Assert.Equal(16, plan[0].Window.Cols);
		Assert.Equal(5 + 15, plan[1].Window.Col0);                      // the next block starts on the last column of the previous one
		Assert.Equal(5 + 30, plan[2].Window.Col0);
		Assert.Equal(41 - 30, plan[2].Window.Cols);                       // the last block is the remainder (nodes 35..45)
		Assert.Equal(win.Col0 + win.Cols - 1, plan[2].Window.Col0 + plan[2].Window.Cols - 1);
		Assert.Equal(win.Row0 + win.Rows - 1, plan[8].Window.Row0 + plan[8].Window.Rows - 1);
		// every cell of the window lies in exactly one block
		long cells = plan.Sum(p => (long)(p.Window.Cols - 1) * (p.Window.Rows - 1));
		Assert.Equal((long)(win.Cols - 1) * (win.Rows - 1), cells);
		Assert.Equal("E188", Assert.Throws<TerraException>(() => ChunkedBuild.Plan(win, 7)).Msg.Code);
		Assert.Equal(129, ChunkedBuild.BlockNodesForBudget(1, adaptive: false));
		Assert.Equal(4097, ChunkedBuild.BlockNodesForBudget(long.MaxValue / 4, adaptive: true));
		Assert.True(ChunkedBuild.BlockNodesForBudget(100_000_000, adaptive: true) > ChunkedBuild.BlockNodesForBudget(100_000_000, adaptive: false));
	}

	[Fact]
	public void AnExactBuildInBlocks_IsTheSameMeshAsTheBuildInOnePiece_ByTheCanonicalHash()
	{
		ArraySource src = MKit.Sinusoid(53, 41, 0.5, 2.0, 2.0, 100.0);
		Aoi aoi = MKit.Whole(src);
		SurfaceOptions so = new SurfaceOptions { Diagonal = DiagonalRule.FixedNW, FaceBudget = long.MaxValue };
		SurfaceResult whole = ExactGrid.Build(src, aoi, so);
		foreach (int block in new[] { 8, 11, 17, 30 })
		{
			SurfaceResult chunked = ChunkedBuild.Build(src, aoi, so, null, new ChunkOptions { Mode = ChunkMode.Fixed, BlockNodes = block });
			Assert.Equal(whole.VertexCount, chunked.VertexCount);
			Assert.Equal(whole.TriangleCount, chunked.TriangleCount);
			Assert.Equal(CanonicalMesh.Hash(whole.Vertices, whole.Triangles), CanonicalMesh.Hash(chunked.Vertices, chunked.Triangles));
		}
		// the same holds for every diagonal rule and a surface with holes
		ArraySource holed = MKit.Grid(40, 40, 1.0, (p, q) => 50 + 0.3 * p - 0.1 * q + Math.Sin(p / 3.0), (c, r) => (c - 20) * (c - 20) + (r - 18) * (r - 18) < 20);
		foreach (DiagonalRule rule in new[] { DiagonalRule.FixedNW, DiagonalRule.Alternating, DiagonalRule.Shortest, DiagonalRule.BestFit })
		{
			SurfaceOptions o2 = new SurfaceOptions { Diagonal = rule, FaceBudget = long.MaxValue };
			SurfaceResult a = ExactGrid.Build(holed, MKit.Whole(holed), o2);
			SurfaceResult b = ChunkedBuild.Build(holed, MKit.Whole(holed), o2, null, new ChunkOptions { Mode = ChunkMode.Fixed, BlockNodes = 13 });
			Assert.Equal(CanonicalMesh.Hash(a.Vertices, a.Triangles), CanonicalMesh.Hash(b.Vertices, b.Triangles));
		}
	}

	[Fact]
	public void AnAdaptiveBuildInBlocks_KeepsEveryNodeWithinTheErrorBound_JoinsTheBlocksAtTheirSeams_AndIsRepeatable()
	{
		ArraySource src = MKit.Sinusoid(49, 49, 1.0, 3.0, 2.0, 60.0);
		SurfaceOptions so = new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = 0.05, FaceBudget = long.MaxValue };
		TinJobOptions tin = new TinJobOptions();
		ChunkOptions ch = new ChunkOptions { Mode = ChunkMode.Fixed, BlockNodes = 17 };
		SurfaceResult a = ChunkedBuild.Build(src, MKit.Whole(src), so, tin, ch);
		SurfaceResult b = ChunkedBuild.Build(src, MKit.Whole(src), so, tin, ch);
		Assert.Equal(CanonicalMesh.Hash(a.Vertices, a.Triangles), CanonicalMesh.Hash(b.Vertices, b.Triangles));
		Assert.True(MKit.MaxNodeError(src, a.Vertices, a.Triangles) <= 0.05 + 1e-9, "AC-5: every node within e");
		// the model is one surface: every interior edge is shared by two triangles (no crack at a seam)
		MKit.Topo topo = MKit.Topology(a.Triangles);
		Assert.True(topo.EdgesUsedMore == 0);
		int border = 4 * 48;
		Assert.True(topo.EdgesUsedOnce <= border + 8, "only the border edges are used once (a few more are allowed where a border run is split)");
		Assert.True(a.TriangleCount < 2 * 48 * 48, "an adaptive surface of a smooth wave has fewer triangles than the exact grid");
	}

	// ---- S-13 level-of-detail set ----------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheLodSet_HasACoarseMediumAndFineSurface_EachWithinItsOwnBound_WithMoreFacesAsTheBoundTightens()
	{
		string dir = FixUKit.NewDir("lod");
		try
		{
			ArraySource src = MKit.Sinusoid(61, 61, 1.0, 4.0, 3.0, 100.0);
			string tif = FixUKit.WriteTile(dir, "wave", src, 0);
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, tif);
			TerraApi.SetRectangle(job, src.Info.X0, src.Info.Y(src.Info.Rows - 1), src.Info.X(src.Info.Cols - 1), src.Info.Y0);
			Assert.True(string.IsNullOrEmpty(TerraApi.Set(job, "Surface.Mode=AdaptiveTin;Surface.MaxError=0.02;Solid.Enabled=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0")));
			job.Tin.Lod = new LodOptions { Enabled = true };
			using PipelineResult r = PipelineRunner.Run(job);
			Assert.Equal(new[] { "Coarse", "Medium", "Fine" }, r.Lods.Select(l => l.Name).ToArray());
			double[] bound = { 0.02 * 25.0, 0.02 * 5.0, 0.02 };
			int[] faces = r.Lods.Select(l => l.Faces).ToArray();
			Assert.True(faces[0] < faces[1] && faces[1] < faces[2], "faces: " + string.Join(", ", faces));
			for (int i = 0; i < 3; i++)
			{
				Assert.Equal(bound[i], r.Lods[i].EffectiveError, 9);
				Assert.True(MKit.MaxNodeError(r.Source, r.Lods[i].Part.Surface.Vertices, r.Lods[i].Part.Surface.Triangles) <= bound[i] + 1e-9, r.Lods[i].Name);
			}
			Assert.Equal(3, r.Lods.Select(l => l.LayerName).Distinct().Count());
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void ALodSetWithTwoLevelsOfTheSameName_OrNoBound_IsRefused_E187()
	{
		string dir = FixUKit.NewDir("lod2");
		try
		{
			string tif = FixUKit.WriteTile(dir, "plane", FixUKit.PlaneTile(0), 0);
			foreach (LodOptions lod in new[]
			{
				new LodOptions { Enabled = true, Levels = new List<LodLevel>() },
				new LodOptions { Enabled = true, Levels = new List<LodLevel> { new LodLevel { Name = "A", ErrorFactor = 5 }, new LodLevel { Name = "a", ErrorFactor = 1 } } },
				new LodOptions { Enabled = true, Levels = new List<LodLevel> { new LodLevel { Name = "A" } } },
				new LodOptions { Enabled = true, Levels = new List<LodLevel> { new LodLevel { Name = "A", ErrorFactor = 2 }, new LodLevel { Name = "B", ErrorFactor = 2 } } },
			})
			{
				Job job = TerraApi.NewJob();
				TerraApi.AddSource(job, tif);
				TerraApi.SetRectangle(job, MKit.X0 + 1, MKit.YTop - 9, MKit.X0 + 9, MKit.YTop - 1);
				job.AcknowledgeAllWarnings = true;
				job.Tin.Lod = lod;
				TerraException ex = Assert.Throws<TerraException>(() => PipelineRunner.Run(job).Dispose());
				Assert.Equal("E187", ex.Msg.Code);
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}
}

/// <summary>S-07: the NURBS patches. The Rhino object is made by the shell; the layout of the patches and the interpolating surface through each patch's nodes are headless and tested here.</summary>
public sealed class FixUNurbsTests
{
	[Theory]
	[InlineData(20, 8, 1)]
	[InlineData(17, 8, 1)]
	[InlineData(16, 8, 1)]
	[InlineData(33, 33, 1)]
	[InlineData(100, 33, 1)]
	[InlineData(100, 33, 3)]
	[InlineData(9, 5, 2)]
	[InlineData(4, 3, 1)]
	public void ThePatchRanges_CoverEveryNode_ShareTheirOverlap_AndEachHasAtLeastThreeNodes(int nodes, int block, int overlap)
	{
		var ranges = NurbsLayout.Ranges(nodes, block, overlap);
		Assert.Equal(0, ranges[0].start);
		Assert.Equal(nodes - 1, ranges[ranges.Count - 1].end);
		for (int i = 0; i < ranges.Count; i++)
		{
			Assert.True(ranges[i].end - ranges[i].start + 1 >= 3, "patch " + i + " has " + (ranges[i].end - ranges[i].start + 1) + " nodes");
			Assert.True(ranges[i].end - ranges[i].start + 1 <= block + 2, "a patch is not much larger than the block");
			if (i > 0)
			{
				Assert.Equal(ranges[i].start, ranges[i - 1].end - (overlap - 1));          // the next patch starts where the last one ends, back by the overlap
			}
		}
		// the patches of a grid are the ranges of its rows times the ranges of its columns
		var patches = NurbsLayout.Patches(nodes, nodes + 3, block, overlap);
		Assert.Equal(ranges.Count * NurbsLayout.Ranges(nodes + 3, block, overlap).Count, patches.Count);
	}

	[Fact]
	public void ThePatchLayoutRefusesAPatchTooSmallOrAnOverlapTooBig()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => NurbsLayout.Ranges(20, 2));
		Assert.Throws<ArgumentOutOfRangeException>(() => NurbsLayout.Ranges(20, 8, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => NurbsLayout.Ranges(20, 8, 7));
		Assert.Throws<ArgumentOutOfRangeException>(() => NurbsLayout.Ranges(20, 40, 9));
		Assert.Equal(3, NurbsLayout.PatchDegree(10, 3 - 0));
		Assert.Equal(2, NurbsLayout.PatchDegree(3, 3));
		Assert.Equal(1, NurbsLayout.PatchDegree(2, 3));
	}

	private static double[] Points(int nu, int nv, Func<double, double, double> f)
	{
		double[] p = new double[3 * nu * nv];
		for (int j = 0; j < nu; j++)
		{
			for (int i = 0; i < nv; i++)
			{
				int k = 3 * (j * nv + i);
				p[k] = 1000.0 + 1.5 * j;
				p[k + 1] = 2000.0 + 1.0 * i;
				p[k + 2] = f(p[k], p[k + 1]);
			}
		}
		return p;
	}

	[Fact]
	public void TheInterpolatingSurface_PassesThroughEveryNodeOfItsPatch()
	{
		int nu = 9, nv = 7;
		double[] pts = Points(nu, nv, (x, y) => 30.0 + 0.02 * (x - 1000.0) * (x - 1000.0) - 0.05 * (y - 2000.0) * (y - 2000.0) + Math.Sin(0.7 * x));
		NurbsSurfaceData s = NurbsGrid.Interpolate(pts, nu, nv, 3, "patch");
		Assert.Equal(3, s.DegreeU);
		Assert.Equal(3, s.DegreeV);
		Assert.Equal(nu, s.CountU);
		Assert.Equal(nv, s.CountV);
		var (u, v) = NurbsGrid.NodeParameters(pts, nu, nv);
		double worst = 0.0;
		for (int j = 0; j < nu; j++)
		{
			for (int i = 0; i < nv; i++)
			{
				var (x, y, z) = NurbsGrid.Evaluate(s, u[j], v[i]);
				int k = 3 * (j * nv + i);
				worst = Math.Max(worst, Math.Max(Math.Abs(x - pts[k]), Math.Max(Math.Abs(y - pts[k + 1]), Math.Abs(z - pts[k + 2]))));
			}
		}
		Assert.True(worst < 1e-7, "an interpolating surface meets every node: " + worst);
	}

	[Fact]
	public void TheInterpolatingSurface_OfAPlane_IsThatPlaneBetweenTheNodesToo_AndSmallGridsLowerTheDegree()
	{
		int nu = 8, nv = 8;
		Func<double, double, double> plane = (x, y) => 12.0 + 0.3 * (x - 1000.0) - 0.2 * (y - 2000.0);
		double[] pts = Points(nu, nv, plane);
		NurbsSurfaceData s = NurbsGrid.Interpolate(pts, nu, nv, 3);
		foreach (double u in new[] { 0.05, 0.2, 0.5, 0.77, 0.99 })
		{
			foreach (double v in new[] { 0.1, 0.4, 0.63, 0.9 })
			{
				var (x, y, z) = NurbsGrid.Evaluate(s, u, v);
				Assert.True(Math.Abs(z - plane(x, y)) < 1e-7, "z - plane at (" + u + ", " + v + ") = " + (z - plane(x, y)));
			}
		}
		NurbsSurfaceData tiny = NurbsGrid.Interpolate(Points(3, 2, plane), 3, 2, 3);
		Assert.Equal(2, tiny.DegreeU);                    // three nodes cannot carry a cubic
		Assert.Equal(1, tiny.DegreeV);
		Assert.Throws<ArgumentException>(() => NurbsGrid.Interpolate(Points(1, 2, plane), 1, 2, 3));
	}
}

/// <summary>DG-07: terrain under buildings. A region is where the point cloud holds no ground point; the ones with building points over them are marked as terrain interpolated under a building.</summary>
public sealed class FixUCoverageTests
{
	// a 30 x 24 m site of 1 m cells (x0 = 1000, y1 = 2000): ground points at every cell centre except in the holes the test cuts out
	private static PointSet Site(Func<int, int, bool> hole, Func<int, int, bool> roof)
	{
		PointSet ps = new PointSet();
		for (int row = 0; row < 24; row++)
		{
			for (int col = 0; col < 30; col++)
			{
				double x = 1000.0 + col + 0.5, y = 2000.0 - row - 0.5;
				if (hole(col, row))
				{
					if (roof(col, row))
					{
						ps.Add(x, y, 15.0, 6, 1, 1, 100);          // the roof of a building
					}
				}
				else
				{
					ps.Add(x, y, 10.0, 2, 1, 1, 100);            // the ground
				}
			}
		}
		return ps;
	}

	[Fact]
	public void AGapWithBuildingPointsOverIt_IsTerrainUnderABuilding_AndOneWithNothingOverItIsNot()
	{
		CoverageGrid grid = new CoverageGrid(1000.0, 2000.0, 1.0, 30, 24);
		// a 10 x 6 m building (columns 10 to 19, rows 12 to 17) with a roof; a 5 x 5 m bare hole (columns 22 to 26, rows 3 to 7) with nothing in it; a 3 x 3 m hole (9 m2) that is too small to report
		Func<int, int, bool> building = (c, r) => c >= 10 && c <= 19 && r >= 12 && r <= 17;
		Func<int, int, bool> bare = (c, r) => c >= 22 && c <= 26 && r >= 3 && r <= 7;
		Func<int, int, bool> tiny = (c, r) => c >= 2 && c <= 4 && r >= 19 && r <= 21;
		PointSet ps = Site((c, r) => building(c, r) || bare(c, r) || tiny(c, r), building);
		UnderBuildingResult res = GroundCoverage.FromPoints(ps, new HashSet<int> { 2, 9 }, 6, grid, null, null, new UnderBuildingOptions { MinArea = 16.0, MinBuildingFraction = 0.25 });
		Assert.Equal(30L * 24L, res.CellsAnalysed - 0 > 0 ? res.CellsAnalysed : -1);          // every cell between the ground points is looked at (the extent of the ground points covers the whole site)
		Assert.Equal(60 + 25 + 9, res.CellsInGaps);
		Assert.Equal(1, res.DiscardedSmall);                                                  // the 9 m2 hole
		Assert.Equal(2, res.Regions.Count);
		UnderBuildingRegion under = res.Regions.Single(r => r.Kind == "UnderBuilding");
		Assert.Equal(60, under.Cells);
		Assert.Equal(60.0, under.Area, 9);
		Assert.Equal(1.0, under.BuildingFraction, 12);
		Assert.Equal(1010.0, under.XMin, 9);
		Assert.Equal(1020.0, under.XMax, 9);
		Assert.Equal(2000.0 - 18.0, under.YMin, 9);
		Assert.Equal(2000.0 - 12.0, under.YMax, 9);
		Assert.Equal(1015.0, under.CentroidX, 9);
		Assert.Equal(2000.0 - 15.0, under.CentroidY, 9);
		Assert.Equal(32.0, under.Perimeter, 9);                                               // 2 x (10 + 6)
		UnderBuildingRegion nothing = res.Regions.Single(r => r.Kind == "NoGroundPoints");
		Assert.Equal(25.0, nothing.Area, 9);
		Assert.Equal(0.0, nothing.BuildingFraction, 12);
		Assert.Equal(20.0, nothing.Perimeter, 9);
		Assert.Contains("terrain interpolated under a building", under.ToText());
		Assert.Contains("no ground point (no building point either)", nothing.ToText());
		Assert.Equal(85.0, res.GapArea, 9);
		// a smaller minimum area keeps the 9 m2 hole too; an area filter takes out what lies outside it
		UnderBuildingResult all = GroundCoverage.FromPoints(ps, new HashSet<int> { 2, 9 }, 6, grid, null, null, new UnderBuildingOptions { MinArea = 1.0 });
		Assert.Equal(3, all.Regions.Count);
		UnderBuildingResult leftHalf = GroundCoverage.FromPoints(ps, new HashSet<int> { 2, 9 }, 6, grid, (x, y) => x < 1021.0, null, new UnderBuildingOptions { MinArea = 16.0 });
		Assert.Equal(new[] { 60.0 }, leftHalf.Regions.Select(r => r.Area).ToArray());
	}

	[Fact]
	public void TheHeightsOfTheModelUnderTheGap_AreReported_AndNodataInTheElevationGridIsAGapToo()
	{
		CoverageGrid grid = new CoverageGrid(0.0, 20.0, 1.0, 20, 20);
		float[] z = new float[400];
		for (int r = 0; r < 20; r++)
		{
			for (int c = 0; c < 20; c++)
			{
				z[r * 20 + c] = 50.0f + c;                                   // the model rises 1 m per column
			}
		}
		for (int r = 5; r < 10; r++)
		{
			for (int c = 6; c < 12; c++)
			{
				z[r * 20 + c] = -9999f;                                      // nodata: 6 columns x 5 rows
			}
		}
		UnderBuildingResult res = GroundCoverage.FromNodata(z, -9999f, grid, null, new UnderBuildingOptions { MinArea = 16.0 });
		UnderBuildingRegion g = Assert.Single(res.Regions);
		Assert.Equal("NoData", g.Kind);
		Assert.Equal(30, g.Cells);
		Assert.Equal(30.0, g.Area, 9);
		Assert.Equal(400L, res.CellsAnalysed);
		Assert.Equal(30L, res.CellsInGaps);
		Assert.Equal(9.0, g.CentroidX, 9);                                    // columns 6..11: centres 6.5 .. 11.5
		Assert.Equal(20.0 - 7.5, g.CentroidY, 9);                              // rows 5..9: centres 5.5 .. 9.5 from the top
		Assert.Equal("elevation grid (nodata nodes)", res.Origin);
		Assert.Throws<ArgumentException>(() => GroundCoverage.FromNodata(new float[10], -9999f, grid, null, new UnderBuildingOptions()));
		// a grid with no point of ground at all says so and compares nothing
		UnderBuildingResult none = GroundCoverage.FromPoints(new PointSet(), new HashSet<int> { 2 }, 6, grid, null, null, new UnderBuildingOptions());
		Assert.Empty(none.Regions);
		Assert.Contains(none.Notes, n => n.Contains("no ground point"));
	}
}
