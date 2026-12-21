using System;
using System.Linq;
using Terra.Core;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>
/// Known-answer tests of the 1.0.0 surface core: the exact-grid triangulator, the adaptive TIN and the solid builder, on analytic surfaces.
/// Every expected number is derived on paper (the derivation is next to it), none is copied from the code.
/// </summary>
public class SurfaceCoreTests
{
	private static readonly DiagonalRule[] Rules = { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.Alternating, DiagonalRule.Shortest, DiagonalRule.BestFit };

	[Fact]
	public void ExactGrid_Plane_HasTwoTrianglesPerCell_AndTheExactAreaAndVolume_ForEveryDiagonalRule()
	{
		// z = 100 + 0.125 p - 0.0625 q on 10 x 8 cells of 0.5 m: every height is exact in float32, so nothing but the mesh can differ from the formula
		const int nx = 10, ny = 8;
		const double h = 0.5, a = 0.125, b = -0.0625, z0 = 100;
		ArraySource src = MKit.Plane(nx + 1, ny + 1, h, a, b, z0);
		double L = nx * h, W = ny * h;
		foreach (DiagonalRule rule in Rules)
		{
			SurfaceResult s = MKit.Exact(src, rule);
			Assert.Equal((nx + 1) * (ny + 1), s.VertexCount);
			Assert.Equal(2 * nx * ny, s.TriangleCount);
			Assert.Equal(Math.Sqrt(1 + a * a + b * b) * L * W, MKit.Area(s.Vertices, s.Triangles), 9);
			// volume under the surface down to z = 90: (mean height - 90) * L * W
			SolidResult solid = MKit.Solid(s, 90, cleanWalls: false);
			double expected = (z0 + a * L / 2 + b * W / 2 - 90) * L * W;
			Assert.Equal(expected, MKit.SignedVolume(solid.Vertices, solid.Triangles), 8);
		}
	}

	[Fact]
	public void ExactGrid_VerticesSitAtTheNodeCoordinatesWithTheNodeHeights()
	{
		ArraySource src = MKit.Plane(6, 5, 2.0, 0.25, 0.5, 40);
		SurfaceResult s = MKit.Exact(src);
		GridInfo g = src.Info;
		float[] z = new float[g.Cols * g.Rows];
		src.Read(g.Full, z);
		for (int r = 0; r < g.Rows; r++)
		{
			for (int c = 0; c < g.Cols; c++)
			{
				int v = s.NodeToVertex.Get(c, r);
				Assert.True(v >= 0, "every node of a full grid has a vertex");
				Assert.Equal(g.X(c), s.Vertices[3 * v]);
				Assert.Equal(g.Y(r), s.Vertices[3 * v + 1]);
				Assert.Equal((double)z[r * g.Cols + c], s.Vertices[3 * v + 2]);
			}
		}
	}

	[Fact]
	public void ExactGrid_Paraboloid_VolumeIsTheIntegralPlusTheDerivedInterpolationExcess_ForEveryDiagonalRule()
	{
		// f = z0 + k ((p - L/2)^2 + (q - W/2)^2). Integral over L x W: z0 L W + k (W L^3 + L W^3) / 12.
		// A right isosceles triangle of legs h has vertex scatter sum |v - g|^2 = 4 h^2 / 3, so the linear interpolant lies above f by k * (4 h^2/3) / 4 on average
		// (mean(I f - f) = k * sum|v-g|^2 * (1/3 - 1/12)); with area h^2/2 the excess is k h^4 / 6 per triangle, 2 nx ny triangles: nx ny k h^4 / 3.
		const int nx = 16, ny = 12;
		const double h = 0.5, k = 0.0625, z0 = 100;
		ArraySource src = MKit.Paraboloid(nx + 1, ny + 1, h, k, z0);
		double L = nx * h, W = ny * h;
		double integral = z0 * L * W + k * (W * L * L * L + L * W * W * W) / 12;
		double excess = nx * ny * k * Math.Pow(h, 4) / 3;
		foreach (DiagonalRule rule in Rules)
		{
			SolidResult solid = MKit.Solid(MKit.Exact(src, rule), 90, cleanWalls: true);
			double expected = integral + excess - 90 * L * W;
			Assert.Equal(expected, MKit.SignedVolume(solid.Vertices, solid.Triangles), 7);
		}
	}

	[Fact]
	public void ExactGrid_Saddle_VolumeIsExactlyTheIntegral_BecauseTheInterpolationExcessCancels()
	{
		// f = z0 + k ((p - L/2)^2 - (q - W/2)^2): the two second derivatives cancel in the triangle average, so the mesh volume equals the integral z0 L W + k (W L^3 - L W^3) / 12
		const int nx = 16, ny = 12;
		const double h = 0.5, k = 0.0625, z0 = 100;
		ArraySource src = MKit.Saddle(nx + 1, ny + 1, h, k, z0);
		double L = nx * h, W = ny * h;
		double baseZ = 80;
		foreach (DiagonalRule rule in Rules)
		{
			SolidResult solid = MKit.Solid(MKit.Exact(src, rule), baseZ, cleanWalls: false);
			double expected = z0 * L * W + k * (W * L * L * L - L * W * W * W) / 12 - baseZ * L * W;
			Assert.Equal(expected, MKit.SignedVolume(solid.Vertices, solid.Triangles), 7);
		}
	}

	[Fact]
	public void ExactGrid_Sinusoid_VolumeErrorFallsByFourWhenTheStepIsHalved_AndTendsToTheClosedFormIntegral()
	{
		// z0 + A sin(kx p) sin(ky q) with 1.25 waves over a 16 m square: kx = ky = 2 pi 1.25 / 16, cos(kx L) = cos(2.5 pi) = 0, so the integral is z0 L^2 + A (1 / kx)(1 / ky) = z0 L^2 + A L^2 / (2.5 pi)^2.
		// (A whole number of waves would integrate to z0 L^2 and the trapezoid rule is then nearly exact: the O(h^2) behaviour only shows on a partial wave.)
		const double L = 16, A = 3.0, z0 = 100;
		double exact = z0 * L * L + A * L * L / Math.Pow(2.5 * Math.PI, 2);
		double[] err = new double[3];
		double[] steps = { 1.0, 0.5, 0.25 };
		for (int i = 0; i < 3; i++)
		{
			int n = (int)Math.Round(L / steps[i]);
			ArraySource src = MKit.Sinusoid(n + 1, n + 1, steps[i], A, 1.25, z0);
			SolidResult solid = MKit.Solid(MKit.Exact(src), 90, cleanWalls: true);
			err[i] = Math.Abs(MKit.SignedVolume(solid.Vertices, solid.Triangles) - (exact - 90 * L * L));
		}
		Assert.InRange(err[0] / err[1], 3.0, 5.0);
		Assert.InRange(err[1] / err[2], 3.0, 5.0);
		Assert.True(err[2] < 0.5, "the finest grid is within 0.5 m3 of the closed-form volume, got " + err[2]);
	}

	[Fact]
	public void ExactGrid_Steps_VolumeIsTheTrapezoidSumAlongTheStairs()
	{
		// treads 2 m wide, risers 1 m, nodes 1 m apart: the riser cells are ramps; in a cell between heights u and w the volume is h^2 (u + w) / 2 whatever the diagonal
		const int nx = 12, ny = 6;
		ArraySource src = MKit.Steps(nx + 1, ny + 1, 1.0, 2.0, 1.0, 50);
		SolidResult solid = MKit.Solid(MKit.Exact(src, DiagonalRule.FixedNE), 40, cleanWalls: false);
		double expected = 0;
		for (int c = 0; c < nx; c++)
		{
			double u = 50 + Math.Floor(c / 2.0 + 1e-9), w = 50 + Math.Floor((c + 1) / 2.0 + 1e-9);
			expected += ny * (u + w) / 2 - ny * 40;
		}
		Assert.Equal(expected, MKit.SignedVolume(solid.Vertices, solid.Triangles), 8);
	}

	[Fact]
	public void ExactGrid_ANodataNodeLeavesAVoid_WithoutItsFourCellsAndWithoutAVertexAtTheNode()
	{
		const int nx = 8, ny = 8;
		ArraySource src = MKit.Grid(nx + 1, ny + 1, 1.0, (p, q) => 10 + 0.5 * p, hole: (c, r) => c == 4 && r == 4);
		SurfaceResult s = MKit.Exact(src);
		Assert.Equal(2 * (nx * ny - 4), s.TriangleCount);
		Assert.Equal((nx + 1) * (ny + 1) - 1, s.VertexCount);
		Assert.True(s.NodeToVertex.Get(4, 4) < 0, "the nodata node has no vertex");
		MKit.Topo t = MKit.Topology(s.Triangles);
		Assert.Equal(4 * nx + 8, t.EdgesUsedOnce);   // the outer ring plus the 2 x 2 block of lost cells
		Assert.Equal(0, t.Euler);   // an annulus
	}

	[Fact]
	public void ExactGrid_ANodataNodeTouchingTheBorderAndTheAllNodataGridAreHandled()
	{
		ArraySource corner = MKit.Grid(5, 5, 1.0, (p, q) => 5 + p, hole: (c, r) => c == 0 && r == 0);
		SurfaceResult s = MKit.Exact(corner);
		Assert.Equal(2 * 15, s.TriangleCount);   // only the corner cell is lost
		ArraySource none = MKit.Grid(5, 5, 1.0, (p, q) => 5, hole: (c, r) => true);
		TerraException ex = Assert.Throws<TerraException>(() => MKit.Exact(none));
		Assert.Equal("E130", ex.Msg.Code);
	}

	[Fact]
	public void ExactGrid_ConstantFillMakesTheHoleAFlatPatch_AndFlagsExactlyTheFilledNodes()
	{
		ArraySource src = MKit.Grid(9, 9, 1.0, (p, q) => 20 + p, hole: (c, r) => c >= 3 && c <= 4 && r >= 3 && r <= 4);
		SurfaceResult s = ExactGrid.Build(src, MKit.Whole(src), new SurfaceOptions { Nodata = NodataPolicy.Constant, FillConstant = 7.0, FaceBudget = long.MaxValue });
		Assert.Equal(2 * 64, s.TriangleCount);
		Assert.NotNull(s.FilledMask);
		Assert.Equal(4, s.FilledMask.Count(x => x));
		foreach ((int c, int r) in new[] { (3, 3), (4, 3), (3, 4), (4, 4) })
		{
			int v = s.NodeToVertex.Get(c, r);
			Assert.Equal(7.0, s.Vertices[3 * v + 2]);
			Assert.True(s.FilledMask[r * 9 + c], "the filled node is flagged");
		}
	}

	[Fact]
	public void ExactGrid_RefusesAMeshAboveTheFaceBudget_AndAnAreaOutsideTheData()
	{
		ArraySource src = MKit.Plane(11, 11, 1.0, 0, 0, 5);
		TerraException big = Assert.Throws<TerraException>(() => ExactGrid.Build(src, MKit.Whole(src), new SurfaceOptions { FaceBudget = 199 }));
		Assert.Equal("E140", big.Msg.Code);
		ExactGrid.Build(src, MKit.Whole(src), new SurfaceOptions { FaceBudget = 200 });   // 2 * 10 * 10 triangles fit exactly
		GridInfo g = src.Info;
		Aoi away = Aoi.Rect(g.X0 + 1000, g.Y0 + 1000, g.X0 + 1010, g.Y0 + 1010);
		TerraException none = Assert.Throws<TerraException>(() => ExactGrid.Build(src, away, new SurfaceOptions()));
		Assert.Equal("E130", none.Msg.Code);
	}

	[Fact]
	public void ExactGrid_AnAreaInsideTheGridTakesOnlyItsNodes()
	{
		ArraySource src = MKit.Plane(21, 21, 1.0, 0.25, 0.25, 30);
		GridInfo g = src.Info;
		Aoi aoi = Aoi.Rect(g.X(5), g.Y(14), g.X(12), g.Y(3));   // columns 5..12 and rows 3..14: 8 x 12 nodes
		SurfaceResult s = ExactGrid.Build(src, aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		Assert.Equal(8 * 12, s.VertexCount);
		Assert.Equal(2 * 7 * 11, s.TriangleCount);
		for (int i = 0; i < s.VertexCount; i++)
		{
			Assert.InRange(s.Vertices[3 * i], g.X(5), g.X(12));
			Assert.InRange(s.Vertices[3 * i + 1], g.Y(14), g.Y(3));
		}
	}

	// ---- solid ----------------------------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(5, 4, false)]
	[InlineData(5, 4, true)]
	[InlineData(20, 20, false)]
	[InlineData(20, 20, true)]
	[InlineData(3, 9, false)]
	[InlineData(3, 9, true)]
	public void Solid_FlatBase_FaceCountFollowsTheClosedFormula_AndIsAClosedOrientedManifoldOfEulerTwo(int nx, int ny, bool cleanWalls)
	{
		// top = 2 nx ny; boundary edges B = 2 (nx + ny); corners C = 4.
		// walls kept as one quad per boundary edge: B * 2 wall triangles + an ear-clipped base ring of B vertices (B - 2) = top + 3 B - 2 (82,398 for 200 x 200 cells).
		// merged coplanar walls: each wall is one polygon, the base keeps its four corners: top + B + 2 C - 2 (80,806 for 200 x 200).
		ArraySource src = MKit.Paraboloid(nx + 1, ny + 1, 1.0, 0.03125, 60);
		SurfaceResult top = MKit.Exact(src);
		SolidResult solid = MKit.Solid(top, 50, cleanWalls);
		int B = 2 * (nx + ny);
		int expectedFaces = cleanWalls ? 2 * nx * ny + B + 2 * 4 - 2 : 2 * nx * ny + 3 * B - 2;
		Assert.Equal(expectedFaces, solid.Triangles.Length / 3);
		Assert.Equal((nx + 1) * (ny + 1) + (cleanWalls ? 4 : B), solid.Vertices.Length / 3);
		MKit.Topo t = MKit.Topology(solid.Triangles);
		Assert.True(t.ClosedManifold, "closed, every edge used by two faces, every directed edge once");
		Assert.Equal(2, t.Euler);
		Assert.True(MKit.SignedVolume(solid.Vertices, solid.Triangles) > 0, "outward orientation gives a positive volume");
		Assert.Equal(50.0, solid.BaseElevation);
		Assert.Equal(2 * nx * ny, solid.TopTriangleCount);
	}

	[Fact]
	public void Solid_BaseElevationAtOrAboveTheLowestPointIsRefused_E410_AndANonFiniteOneE412()
	{
		SurfaceResult top = MKit.Exact(MKit.Plane(5, 5, 1.0, 0.5, 0, 10));
		TerraException a = Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { BaseElevation = 10.0 }));
		Assert.Equal("E410", a.Msg.Code);
		TerraException b = Assert.Throws<TerraException>(() => SolidBuilder.Build(top, new SolidOptions { BaseElevation = double.NaN }));
		Assert.Equal("E412", b.Msg.Code);
		SolidBuilder.Build(top, new SolidOptions { BaseElevation = 9.999 });
	}

	[Fact]
	public void Solid_DefaultBaseIsFiveMetresBelowTheLowestPointRoundedDown_AndADepthIsRelativeToTheLowestPoint()
	{
		SurfaceResult top = MKit.Exact(MKit.Plane(5, 5, 1.0, 0.5, 0, 33.5));   // lowest 33.5
		Assert.Equal(28.0, SolidBuilder.Build(top, new SolidOptions()).BaseElevation);   // floor(33.5 - 5)
		Assert.Equal(30.5, SolidBuilder.Build(top, new SolidOptions { BaseDepth = 3.0 }).BaseElevation);
		Assert.Equal(20.0, SolidBuilder.Build(top, new SolidOptions { BaseElevation = 20.0, BaseDepth = 3.0 }).BaseElevation);   // an explicit elevation wins
	}

	[Fact]
	public void Solid_VolumeDoesNotDependOnWhetherWallsAreMerged()
	{
		SurfaceResult top = MKit.Exact(MKit.Sinusoid(31, 31, 1.0, 2.0, 2.0, 70));
		double v0 = MKit.SignedVolume(MKit.Solid(top, 60, false).Vertices, MKit.Solid(top, 60, false).Triangles);
		SolidResult merged = MKit.Solid(top, 60, true);
		double v1 = MKit.SignedVolume(merged.Vertices, merged.Triangles);
		Assert.Equal(v0, v1, 8);
		Assert.InRange(Math.Abs(v1 - 10.0 * 30 * 30), 0.0, 5.0);   // whole waves integrate to z0 (the trapezoid rule is near exact on whole periods), so the volume is (70 - 60) * 30 * 30 to within a few m3
	}

	[Fact]
	public void Solid_ACircularAreaGivesAClosedSolidWhoseFaceCountIsTopPlusBoundaryFormula()
	{
		ArraySource src = MKit.Paraboloid(41, 41, 1.0, 0.0078125, 80);
		GridInfo g = src.Info;
		Aoi circle = Aoi.Circle(g.X(20), g.Y(20), 12.5);
		SurfaceResult top = ExactGrid.Build(src, circle, new SurfaceOptions { FaceBudget = long.MaxValue });
		foreach (bool clean in new[] { false, true })
		{
			SolidResult solid = SolidBuilder.Build(top, new SolidOptions { BaseElevation = 70, CleanWalls = clean });
			MKit.Topo t = MKit.Topology(solid.Triangles);
			Assert.True(t.ClosedManifold);
			Assert.Equal(2, t.Euler);
			// the top is a disc: its boundary edges
			MKit.Topo tt = MKit.Topology(top.Triangles);
			int B = tt.EdgesUsedOnce;
			if (!clean) Assert.Equal(top.TriangleCount + 3 * B - 2, solid.Triangles.Length / 3);
		}
	}

	// ---- adaptive TIN ---------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Tin_OfAPlane_KeepsOnlyTheBorderRing_AndReproducesThePlaneExactly()
	{
		const int n = 20;
		ArraySource src = MKit.Plane(n + 1, n + 1, 1.0, 0.125, -0.0625, 100);
		SurfaceResult s = MKit.Tin(src, 0.01);
		int ring = 4 * n;   // the perimeter nodes are always kept (so that neighbours and walls line up)
		Assert.Equal(ring, s.VertexCount);
		Assert.Equal(ring - 2, s.TriangleCount);   // a triangulated polygon of ring vertices with no interior vertex
		Assert.True(MKit.MaxNodeError(src, s.Vertices, s.Triangles) <= 1e-9);
		Assert.Equal(Math.Sqrt(1 + 0.125 * 0.125 + 0.0625 * 0.0625) * n * n, MKit.Area(s.Vertices, s.Triangles), 8);
		Assert.Equal("ADAPTIVE", s.ModeLabel);
	}

	[Theory]
	[InlineData(0.5)]
	[InlineData(0.1)]
	[InlineData(0.02)]
	public void Tin_OfAParaboloid_StaysWithinTheRequestedErrorAtEverySourceNode(double e)
	{
		ArraySource src = MKit.Paraboloid(41, 41, 0.5, 0.0625, 100);   // relief 0.0625 * 2 * 100 = 12.5 m
		SurfaceResult s = MKit.Tin(src, e);
		double worst = MKit.MaxNodeError(src, s.Vertices, s.Triangles);
		Assert.True(worst <= e + 1e-9, "worst node error " + worst + " above " + e);
		Assert.True(s.AchievedMaxError <= e + 1e-9);
		MKit.Topo t = MKit.Topology(s.Triangles);
		Assert.Equal(0, t.EdgesUsedMore);
		Assert.True(t.Oriented);
		Assert.Equal(1, t.Euler);   // a triangulated disc
		Assert.Equal(4 * 40, t.EdgesUsedOnce);   // the border ring is intact
	}

	[Fact]
	public void Tin_ATighterErrorNeverUsesFewerFaces_AndAnErrorAboveTheReliefUsesTheMinimum()
	{
		ArraySource src = MKit.Sinusoid(41, 41, 0.5, 3.0, 1.5, 100);
		long previous = 0;
		foreach (double e in new[] { 3.0, 1.0, 0.3, 0.1, 0.03 })
		{
			long faces = MKit.Tin(src, e).TriangleCount;
			Assert.True(faces >= previous, "faces " + faces + " at e=" + e + " after " + previous);
			previous = faces;
		}
		Assert.True(MKit.Tin(src, 50.0).TriangleCount <= MKit.Tin(src, 0.03).TriangleCount / 4);
	}

	[Fact]
	public void Tin_KeepsASharpCliff_WithinTheErrorBoundAtEveryNode()
	{
		// a 10 m wall between two flat levels: the only way to stay within 0.05 m at every node is to put vertices on both sides of it
		ArraySource src = MKit.Grid(41, 41, 0.5, (p, q) => p < 10.0 ? 100.0 : 110.0);
		SurfaceResult s = MKit.Tin(src, 0.05);
		Assert.True(MKit.MaxNodeError(src, s.Vertices, s.Triangles) <= 0.05 + 1e-9);
	}

	[Fact]
	public void Tin_RefusesNodata_E150_AndAnAreaSmallerThanOneCell_E130()
	{
		ArraySource holed = MKit.Grid(11, 11, 1.0, (p, q) => 10 + p, hole: (c, r) => c == 5 && r == 5);
		TerraException a = Assert.Throws<TerraException>(() => MKit.Tin(holed, 0.1));
		Assert.Equal("E150", a.Msg.Code);
		ArraySource src = MKit.Plane(11, 11, 1.0, 0.5, 0, 10);
		GridInfo g = src.Info;
		TerraException b = Assert.Throws<TerraException>(() => TinBuilder.Build(src, Aoi.Rect(g.X(2) + 0.1, g.Y(2) - 0.1, g.X(2) + 0.4, g.Y(2) - 0.4), new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin }));
		Assert.Equal("E130", b.Msg.Code);
	}

	[Fact]
	public void Tin_RefusesANegativeOrNonFiniteError_E171()
	{
		ArraySource src = MKit.Plane(11, 11, 1.0, 0.5, 0, 10);
		foreach (double bad in new[] { -0.1, double.NaN, double.PositiveInfinity })
		{
			TerraException ex = Assert.Throws<TerraException>(() => MKit.Tin(src, bad));
			Assert.Equal("E171", ex.Msg.Code);
		}
	}

	[Fact]
	public void Tin_TargetFacesModeLandsWithinTheTolerance_AndPercentOfReliefScalesTheError()
	{
		ArraySource src = MKit.Sinusoid(61, 61, 0.5, 3.0, 2.0, 100);
		SurfaceOptions so = new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, FaceBudget = long.MaxValue };
		TinJobOptions target = new TinJobOptions { ErrorMode = TinErrorMode.TargetFaces, TargetFaces = 800, TargetFaceTolerance = 0.05 };
		SurfaceResult s = TinBuilder.Build(src, MKit.Whole(src), so, target);
		Assert.InRange(s.TriangleCount, 800 * 0.95, 800 * 1.05);
		// relief 6 m: 1 % of relief = 0.06 m
		TinJobOptions pct = new TinJobOptions { ErrorMode = TinErrorMode.PercentOfRelief, PercentOfRelief = 1.0 };
		SurfaceResult p = TinBuilder.Build(src, MKit.Whole(src), so, pct);
		double worst = MKit.MaxNodeError(src, p.Vertices, p.Triangles);
		Assert.True(worst <= 0.0600001 + 1e-4, "worst " + worst);
	}

	[Fact]
	public void Tin_IsDeterministic_SameInputSameBytes()
	{
		ArraySource src = MKit.Sinusoid(41, 41, 0.5, 3.0, 1.5, 100);
		SurfaceResult a = MKit.Tin(src, 0.1);
		SurfaceResult b = MKit.Tin(src, 0.1);
		Assert.Equal(a.Triangles, b.Triangles);
		Assert.Equal(a.Vertices, b.Vertices);
	}
}
