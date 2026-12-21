using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>
/// Plan 10.5d: fault injection. A good verified solid is damaged in the ways the plan lists (shifted tile, dropped vertex, flipped face, duplicated node, swapped axes, a lifted vertex)
/// and the verifier must refuse each one; then every guarantee AC-1 to AC-10 is attacked on its own, mutation-style, to show that each can fail and each can pass for the right reason.
/// </summary>
public class VerifierFaultTests
{
	/// <summary>A verified solid of a paraboloid with 12 x 10 cells of 0.5 m, flat base at 90.</summary>
	private sealed class Case
	{
		public ArraySource Src;
		public Aoi Aoi;
		public double[] V;
		public int[] T;
		public int TopTriangles;

		public static Case Make(Func<double, double, double> f = null, Func<int, int, bool> hole = null)
		{
			Case c = new Case();
			c.Src = f == null && hole == null ? MKit.Paraboloid(13, 11, 0.5, 0.0625, 100) : MKit.Grid(13, 11, 0.5, f ?? ((p, q) => 100 + 0.0625 * ((p - 3) * (p - 3) + (q - 2.5) * (q - 2.5))), hole);
			c.Aoi = MKit.Whole(c.Src);
			SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
			c.TopTriangles = top.TriangleCount;
			if (hole != null)
			{
				// a solid cannot be closed over a void (E401): a case with a hole is a surface only
				c.V = top.Vertices;
				c.T = top.Triangles;
				return c;
			}
			SolidResult solid = SolidBuilder.Build(top, new SolidOptions { BaseElevation = 90, CleanWalls = true });
			c.V = solid.Vertices;
			c.T = solid.Triangles;
			return c;
		}
	}

	private static VerificationReport Verify(Case c, double[] v = null, int[] t = null, VerifyContext ctx = null, bool solid = true, ModelTransform xf = null)
	{
		ctx = ctx ?? new VerifyContext { Mode = "EXACT", Tolerance = 0.0, TerrainTriangleCount = c.TopTriangles };
		return Verifier.Verify(c.Src, c.Aoi, v ?? c.V, t ?? c.T, xf ?? new ModelTransform(), ctx, solid);
	}

	private static string Status(VerificationReport r, string id) => r.Guarantees.Single(g => g.Id == id).Status;

	private static VerifyContext Ctx(Case c, Action<VerifyContextBuilder> edit = null)
	{
		VerifyContextBuilder b = new VerifyContextBuilder { TerrainTriangleCount = c.TopTriangles };
		edit?.Invoke(b);
		return b.Build();
	}

	/// <summary>VerifyContext has init-only properties: this small builder collects the few that the tests vary.</summary>
	private sealed class VerifyContextBuilder
	{
		public string Mode = "EXACT"; public double Tolerance; public double PrecisionTolerance; public double? PlacementDeviation; public bool? SeamsExact; public bool SeamRatioOk = true;
		public long NodataFilled; public ISet<(int col, int row)> Filled; public bool Stamped; public string PreviousHash; public bool IsGround = true; public string Product = "MNT"; public int? TerrainTriangleCount;
		public bool ExpectGenusZero = true; public string Attribution = "";
		public VerifyContext Build() => new VerifyContext
		{
			Mode = Mode, Tolerance = Tolerance, PrecisionTolerance = PrecisionTolerance, PlacementDeviation = PlacementDeviation, SeamsExact = SeamsExact, SeamRatioOk = SeamRatioOk,
			NodataFilled = NodataFilled, FilledNodes = Filled, ExaggerationStamped = Stamped, PreviousHash = PreviousHash, ProductIsGround = IsGround, Product = Product,
			TerrainTriangleCount = TerrainTriangleCount, ExpectGenusZero = ExpectGenusZero, Attribution = Attribution, SeamDetail = "test seam"
		};
	}

	[Fact]
	public void TheGoodSolid_IsVerified_WithEveryGuaranteePassOrNotApplicable()
	{
		Case c = Case.Make();
		VerificationReport r = Verify(c);
		Assert.True(r.Verified, string.Join("; ", r.Guarantees.Where(g => g.Failed).Select(g => g.Id + " " + g.Detail)));
		Assert.Equal("VERIFIED", r.StatusBadge);
		Assert.Equal(new[] { "AC-1", "AC-2", "AC-3", "AC-4", "AC-5", "AC-6", "AC-7", "AC-8", "AC-9", "AC-10" }, r.Guarantees.Select(g => g.Id).ToArray());
		Assert.True(r.Topology.IsValidSolid);
		Assert.Equal(2, r.Topology.EulerCharacteristic);
		Assert.Equal(0.0, r.Nodes.MaxAbs, 12);
		Assert.Equal(0.0, r.Nodes.MaxAbsAtVertices, 12);
		Assert.Equal(13 * 11, r.Nodes.NodesChecked);
	}

	// ---- the five faults of the plan, and one more --------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(0.25, 0.0)]   // half a pixel: the plan's own example of a shifted tile
	[InlineData(0.5, 0.0)]    // a whole cell east
	[InlineData(0.0, 0.5)]    // a whole cell north
	[InlineData(0.01, 0.01)]  // a centimetre: far below a cell, still above the exact-grid tolerance of zero
	public void AShiftedTile_IsFlagged(double dx, double dy)
	{
		Case c = Case.Make();
		VerificationReport r = Verify(c, v: FaultInjection.ShiftXY(c.V, dx, dy));
		Assert.False(r.Verified);
		Assert.Equal("FAIL", Status(r, "AC-5"));   // the surface no longer meets the source nodes
		Assert.Equal("FAILED VERIFICATION", r.StatusBadge);
	}

	[Fact]
	public void ADroppedVertex_LeavesAHoleThatTheTopologyAndTheGuaranteesCatch()
	{
		Case c = Case.Make();
		int vertex = c.V.Length / 3 / 2;   // somewhere in the middle of the list
		// pick a top-surface vertex that is an interior node: the node at column 6, row 5 of the grid
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		vertex = top.NodeToVertex.Get(6, 5);
		int[] dropped = FaultInjection.DropVertex(c.T, vertex);
		Assert.Equal(c.T.Length - 6 * 3, dropped.Length);   // an interior vertex of a regular grid belongs to six triangles
		VerificationReport r = Verify(c, t: dropped);
		Assert.False(r.Topology.Closed);
		Assert.False(r.Topology.IsValidSolid);
		Assert.Equal("FAIL", Status(r, "AC-6"));
		Assert.Equal("FAIL", Status(r, "AC-5"));   // the node under the hole is no longer covered
		Assert.False(r.Verified);
	}

	[Fact]
	public void AFlippedFace_BreaksTheOrientationAndTheSolid()
	{
		Case c = Case.Make();
		VerificationReport r = Verify(c, t: FaultInjection.FlipFace(c.T, 7));
		Assert.False(r.Topology.Oriented);
		Assert.False(r.Topology.IsValidSolid);
		Assert.Equal("FAIL", Status(r, "AC-6"));
		Assert.False(r.Verified);
		// a face of the flat base, too
		Assert.Equal("FAIL", Status(Verify(c, t: FaultInjection.FlipFace(c.T, c.T.Length / 3 - 1)), "AC-6"));
	}

	[Fact]
	public void ADuplicatedNode_IsFlagged_AsDuplicateVerticesAndAnOpenSurface()
	{
		Case c = Case.Make();
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		int vertex = top.NodeToVertex.Get(6, 5);
		(double[] v, int[] t) = FaultInjection.DuplicateVertex(c.V, c.T, vertex);
		Assert.Equal(c.V.Length + 3, v.Length);
		VerificationReport r = Verify(c, v: v, t: t);
		Assert.True(r.Topology.DuplicateVertices > 0, "two vertices at one position");
		Assert.False(r.Topology.IsValidSolid);
		Assert.Equal("FAIL", Status(r, "AC-6"));
		Assert.False(r.Verified);
	}

	[Fact]
	public void SwappedAxes_MirrorTheModel_AndAreFlagged()
	{
		// a symmetric paraboloid would survive a swap by luck: use a surface with an east-west tilt
		Case c = Case.Make((p, q) => 100 + 0.25 * p + 0.0625 * q);
		VerificationReport r = Verify(c, v: FaultInjection.SwapXY(c.V));
		Assert.False(r.Verified);
		Assert.Equal("FAIL", Status(r, "AC-6"));    // mirrored: inside out
		Assert.True(r.Topology.SignedVolume < 0, "a mirrored solid has a negative volume");
		Assert.Equal("FAIL", Status(r, "AC-5"));    // and it is not where the source is
	}

	[Fact]
	public void ALiftedVertex_IsFlagged_ByTheNodeFidelityGuarantees_AndATolerancePastTheLimitIsRefusedNotAccepted()
	{
		Case c = Case.Make();
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		int vertex = top.NodeToVertex.Get(4, 4);
		VerificationReport r = Verify(c, v: FaultInjection.BumpVertex(c.V, vertex, 0.004));   // 4 mm
		Assert.Equal("FAIL", Status(r, "AC-1"));
		Assert.Equal("FAIL", Status(r, "AC-5"));
		Assert.Equal(0.004, r.Nodes.MaxAbs, 6);
		Assert.Equal(4, r.Nodes.WorstCol);
		Assert.Equal(4, r.Nodes.WorstRow);
		// the tolerance cannot be loosened to hide it: Verify.Tolerance is limited to a micrometre (plus the stated single-precision allowance), anything above is refused
		VerificationReport loose = Verify(c, v: FaultInjection.BumpVertex(c.V, vertex, 0.004), ctx: Ctx(c, b => b.Tolerance = 0.005));
		Assert.Equal("FAIL", Status(loose, "AC-5"));
		Assert.Contains("REFUSED", loose.Guarantees.Single(g => g.Id == "AC-5").Detail);
		// a lift of half a micrometre is inside the allowed tolerance of one micrometre, and outside the default of zero
		double[] hair = FaultInjection.BumpVertex(c.V, vertex, 5e-7);
		Assert.Equal("FAIL", Status(Verify(c, v: hair), "AC-5"));
		Assert.Equal("PASS", Status(Verify(c, v: hair, ctx: Ctx(c, b => b.Tolerance = 1e-6)), "AC-5"));
		Assert.Equal("FAIL", Status(Verify(c, v: FaultInjection.BumpVertex(c.V, vertex, 5e-6), ctx: Ctx(c, b => b.Tolerance = 1e-6)), "AC-5"));
	}

	[Fact]
	public void TheFaultHelpers_DoWhatTheyAreNamed_AndNeverChangeTheirInput()
	{
		double[] v = { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 };
		int[] t = { 0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3 };
		double[] vk = (double[])v.Clone();
		int[] tk = (int[])t.Clone();
		Assert.Equal(new double[] { 2, 3, 0, 3, 3, 0, 2, 4, 0, 2, 3, 1 }, FaultInjection.ShiftXY(v, 2, 3));
		Assert.Equal(new[] { 0, 1, 2, 0, 1, 3, 0, 3, 2, 1, 2, 3 }, FaultInjection.FlipFace(t, 0));
		Assert.Equal(new[] { 0, 2, 1, 0, 3, 2, 1, 2, 3 }, FaultInjection.DropFace(t, 1));
		Assert.Equal(new[] { 0, 3, 2 }, FaultInjection.DropVertex(t, 1));   // the three faces that used vertex 1 are gone
		Assert.Equal(0.5, FaultInjection.BumpVertex(v, 1, 0.5)[5]);
		Assert.Equal(new double[] { 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 1 }, FaultInjection.SwapXY(v));
		(double[] dv, int[] dt) = FaultInjection.DuplicateVertex(v, t, 0);
		Assert.Equal(5, dv.Length / 3);
		Assert.Equal(new[] { 4, 2, 1 }, dt.Take(3).ToArray());   // the first face that used vertex 0 now uses the copy
		Assert.Equal(new[] { 0, 0, 0 }, dv.Skip(12).ToArray().Select(x => (int)x).ToArray());
		Assert.Equal(vk, v);
		Assert.Equal(tk, t);
	}

	// ---- mutation-style checks of AC-1 .. AC-10 -------------------------------------------------------------------------------------------

	[Fact]
	public void AC1_NodeFidelityAtVertices_FailsOnALiftedVertex_PassesWithinTolerance_IsNotApplicableWithoutVerticesOnNodes_AndRefusesAnImpossibleTolerance()
	{
		Case c = Case.Make();
		Assert.Equal("PASS", Status(Verify(c), "AC-1"));
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		double[] lifted = FaultInjection.BumpVertex(c.V, top.NodeToVertex.Get(3, 3), 0.01);
		Assert.Equal("FAIL", Status(Verify(c, v: lifted), "AC-1"));
		Assert.Equal("FAIL", Status(Verify(c, v: lifted, ctx: Ctx(c, b => b.Tolerance = 1e-6)), "AC-1"));   // a centimetre is far above the largest allowed tolerance
		double[] hair = FaultInjection.BumpVertex(c.V, top.NodeToVertex.Get(3, 3), 5e-7);
		Assert.Equal("FAIL", Status(Verify(c, v: hair), "AC-1"));
		Assert.Equal("PASS", Status(Verify(c, v: hair, ctx: Ctx(c, b => b.Tolerance = 1e-6)), "AC-1"));
		// moved half a cell (0.25 m) in x and y: no vertex coincides with a node any more
		Assert.Equal("NA", Status(Verify(c, v: FaultInjection.ShiftXY(c.V, 0.25, 0.25)), "AC-1"));
		foreach (double bad in new[] { double.NaN, -1.0, 1e-3, 1e9 })
		{
			VerificationReport r = Verify(c, ctx: Ctx(c, b => b.Tolerance = bad));
			Assert.Equal("FAIL", Status(r, "AC-1"));
			Assert.Contains("REFUSED", r.Guarantees.Single(g => g.Id == "AC-1").Detail);
		}
		// the allowance for single-precision data widens the limit by exactly what the caller states
		Assert.Equal("PASS", Status(Verify(c, ctx: Ctx(c, b => { b.Tolerance = 4e-4; b.PrecisionTolerance = 5e-4; })), "AC-1"));
	}

	[Fact]
	public void AC2_PlacementAgreement_IsNotApplicableWithoutACrossCheck_AndFailsAboveAMillimetre()
	{
		Case c = Case.Make();
		Assert.Equal("NA", Status(Verify(c), "AC-2"));
		Assert.Equal("PASS", Status(Verify(c, ctx: Ctx(c, b => b.PlacementDeviation = 0.0)), "AC-2"));
		Assert.Equal("PASS", Status(Verify(c, ctx: Ctx(c, b => b.PlacementDeviation = 0.001)), "AC-2"));
		Assert.Equal("FAIL", Status(Verify(c, ctx: Ctx(c, b => b.PlacementDeviation = 0.0011)), "AC-2"));
		Assert.False(Verify(c, ctx: Ctx(c, b => b.PlacementDeviation = 5.0)).Verified);
	}

	[Fact]
	public void AC3_SeamlessJoins_NeedBothExactSeamsAndAGoodRatio()
	{
		Case c = Case.Make();
		Assert.Equal("NA", Status(Verify(c), "AC-3"));
		Assert.Equal("PASS", Status(Verify(c, ctx: Ctx(c, b => b.SeamsExact = true)), "AC-3"));
		Assert.Equal("FAIL", Status(Verify(c, ctx: Ctx(c, b => b.SeamsExact = false)), "AC-3"));
		Assert.Equal("FAIL", Status(Verify(c, ctx: Ctx(c, b => { b.SeamsExact = true; b.SeamRatioOk = false; })), "AC-3"));
		Assert.Contains("test seam", Verify(c, ctx: Ctx(c, b => b.SeamsExact = true)).Guarantees.Single(g => g.Id == "AC-3").Detail);
	}

	[Fact]
	public void AC4_NodataNeverSilentlyElevation_FailsWhenTheModelCoversAHoleNobodyFilled_AndPassesWhenFillingIsFlaggedAndCounted()
	{
		// a source with one nodata node; the genuine build leaves a void there (a surface: a solid cannot be closed over a void, E401)
		Func<int, int, bool> hole = (col, row) => col == 6 && row == 5;
		Case holed = Case.Make(hole: hole);
		SurfaceResult honestTop = ExactGrid.Build(holed.Src, holed.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		VerifyContext plain = new VerifyContext { Mode = "EXACT", Tolerance = 0.0 };
		VerificationReport honest = Verifier.Verify(holed.Src, holed.Aoi, honestTop.Vertices, honestTop.Triangles, new ModelTransform(), plain, false);
		Assert.Equal("PASS", Status(honest, "AC-4"));
		Assert.Equal(1, honest.Nodes.NodataNodes);
		Assert.Equal(0, honest.Nodes.NodataInvented);
		Assert.Equal("PASS", Status(honest, "AC-5"));
		// the full surface, built from the same plane without the hole, is judged against the holed source: it carries a height at the nodata node and nobody said so
		Case full = Case.Make();
		SurfaceResult fullTop = ExactGrid.Build(full.Src, full.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		VerificationReport lie = Verifier.Verify(holed.Src, holed.Aoi, fullTop.Vertices, fullTop.Triangles, new ModelTransform(), plain, false);
		Assert.Equal("FAIL", Status(lie, "AC-4"));
		Assert.True(lie.Nodes.NodataInvented > 0);
		Assert.False(lie.Verified);
		// the same model with the node declared as filled, and the build's own count agreeing with the verifier's: accepted
		ISet<(int, int)> filled = new HashSet<(int, int)> { (6, 5) };
		VerificationReport declared = Verifier.Verify(holed.Src, holed.Aoi, fullTop.Vertices, fullTop.Triangles, new ModelTransform(), new VerifyContext { Mode = "EXACT", Tolerance = 0.0, FilledNodes = filled, NodataFilled = 1 }, false);
		Assert.Equal("PASS", Status(declared, "AC-4"));
		// ... but not when the build's count disagrees with the list it gave
		VerificationReport miscount = Verifier.Verify(holed.Src, holed.Aoi, fullTop.Vertices, fullTop.Triangles, new ModelTransform(), new VerifyContext { Mode = "EXACT", Tolerance = 0.0, FilledNodes = filled, NodataFilled = 3 }, false);
		Assert.Equal("FAIL", Status(miscount, "AC-4"));
	}

	[Fact]
	public void AC5_SurfaceWithinEOfEverySourceNode_ChecksTheModeAndTheBound()
	{
		Case c = Case.Make();
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		double[] lifted = FaultInjection.BumpVertex(c.V, top.NodeToVertex.Get(5, 5), 0.2);
		// adaptive mode: the limit is the build's own e (MaxError), not the zero tolerance of an exact build
		VerifyContext adaptiveOk = new VerifyContext { Mode = "ADAPTIVE", Tolerance = 0.0, MaxError = 0.25, TerrainTriangleCount = c.TopTriangles };
		VerifyContext adaptiveBad = new VerifyContext { Mode = "ADAPTIVE", Tolerance = 0.0, MaxError = 0.1, TerrainTriangleCount = c.TopTriangles };
		Assert.Equal("PASS", Status(Verify(c, v: lifted, ctx: adaptiveOk), "AC-5"));
		Assert.Equal("FAIL", Status(Verify(c, v: lifted, ctx: adaptiveBad), "AC-5"));
		Assert.Equal("FAIL", Status(Verify(c, v: lifted), "AC-5"));   // exact mode: any difference
		// a source node the model does not cover at all
		int[] half = c.T.Take(3 * c.TopTriangles / 2).ToArray();
		Assert.Equal("FAIL", Status(Verify(c, t: half), "AC-5"));
		// a vertex coordinate that is not a number: reported, never an exception (it threw OverflowException in the triangle index while x or y was NaN or infinite)
		foreach (int slot in new[] { 7, 6, 8 })   // y, x and z of one vertex
		{
			foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
			{
				double[] broken = (double[])c.V.Clone();
				broken[slot] = bad;
				VerificationReport r = Verify(c, v: broken);
				Assert.Equal("FAIL", Status(r, "AC-5"));
				Assert.Contains("non-finite vertex coordinates: 1", r.Guarantees.Single(g => g.Id == "AC-5").Detail);
				Assert.False(r.Verified);
			}
		}
	}

	[Fact]
	public void AC6_ClosedOrientedManifoldSolid_IsASolidRuleForSolidsAndAHeightFieldRuleForSurfaces()
	{
		Case c = Case.Make();
		Assert.Equal("PASS", Status(Verify(c), "AC-6"));
		Assert.Equal("Closed, oriented, manifold solid with independent volume", Verify(c).Guarantees.Single(g => g.Id == "AC-6").Name);
		// a solid with a missing face
		Assert.Equal("FAIL", Status(Verify(c, t: c.T.Take(c.T.Length - 3).ToArray()), "AC-6"));
		// two solids in one file: the components rule
		(double[] v, int[] t) = (c.V.Concat(MKit.Transform(c.V, 100, 0, 0, 0, 1)).ToArray(), c.T.Concat(c.T.Select(i => i + c.V.Length / 3)).ToArray());
		Assert.False(Verify(c, v: v, t: t).Topology.Components == 1);
		Assert.Equal("FAIL", Status(Verify(c, v: v, t: t), "AC-6"));
		// a surface-only build asks a different question: no downward faces and the whole footprint covered
		Case s = Case.Make();
		SurfaceResult top = ExactGrid.Build(s.Src, s.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		VerifyContext surfaceCtx = new VerifyContext { Mode = "EXACT", Tolerance = 0.0 };
		VerificationReport surface = Verifier.Verify(s.Src, s.Aoi, top.Vertices, top.Triangles, new ModelTransform(), surfaceCtx, false);
		Assert.Equal("PASS", Status(surface, "AC-6"));
		Assert.Equal("Surface is a complete height field (surface-only build)", surface.Guarantees.Single(g => g.Id == "AC-6").Name);
		VerificationReport flippedSurface = Verifier.Verify(s.Src, s.Aoi, top.Vertices, FaultInjection.FlipFace(top.Triangles, 3), new ModelTransform(), surfaceCtx, false);
		Assert.Equal("FAIL", Status(flippedSurface, "AC-6"));
		VerificationReport holeSurface = Verifier.Verify(s.Src, s.Aoi, top.Vertices, FaultInjection.DropFace(top.Triangles, 3), new ModelTransform(), surfaceCtx, false);
		Assert.Equal("FAIL", Status(holeSurface, "AC-6"));   // the footprint area no longer matches the cells with data
	}

	[Fact]
	public void AC7_ExaggerationStamp_IsRequiredExactlyWhenTheHeightIsExaggerated()
	{
		Case c = Case.Make();
		ModelTransform ex2 = new ModelTransform(Exaggeration: 2.0);
		double[] scaled = c.V.Select((x, i) => i % 3 == 2 ? x * 2.0 : x).ToArray();
		Assert.Equal("PASS", Status(Verify(c), "AC-7"));
		Assert.Equal("FAIL", Status(Verify(c, v: scaled, xf: ex2), "AC-7"));
		Assert.Equal("PASS", Status(Verify(c, v: scaled, xf: ex2, ctx: Ctx(c, b => b.Stamped = true)), "AC-7"));
		Assert.False(Verify(c, v: scaled, xf: ex2).Verified);
		Assert.True(Verify(c, v: scaled, xf: ex2, ctx: Ctx(c, b => b.Stamped = true)).Verified);
	}

	[Fact]
	public void AC8_Reproducibility_RecordsTheHash_PassesOnTheSameHash_AndFailsOnAnyChange()
	{
		Case c = Case.Make();
		VerificationReport first = Verify(c);
		Assert.Equal("INFO", Status(first, "AC-8"));
		Assert.Equal(64, first.GeometryHash.Length);
		Assert.Equal("PASS", Status(Verify(c, ctx: Ctx(c, b => b.PreviousHash = first.GeometryHash)), "AC-8"));
		Assert.Equal(first.GeometryHash, Verify(c).GeometryHash);
		SurfaceResult top = ExactGrid.Build(c.Src, c.Aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		double[] nudged = FaultInjection.BumpVertex(c.V, top.NodeToVertex.Get(2, 2), 1e-9);   // one coordinate, one billionth of a metre
		VerificationReport other = Verify(c, v: nudged, ctx: Ctx(c, b => b.PreviousHash = first.GeometryHash));
		Assert.NotEqual(first.GeometryHash, other.GeometryHash);
		Assert.Equal("FAIL", Status(other, "AC-8"));
	}

	[Fact]
	public void AC9_NeverClaimsBetterThanTheSource_AndAC10_GroundOnlyFailsForAnyOtherProduct()
	{
		Case c = Case.Make();
		VerificationReport r = Verify(c);
		Guarantee ac9 = r.Guarantees.Single(g => g.Id == "AC-9");
		Assert.Equal("PASS", ac9.Status);
		Assert.Contains("does not improve on the source accuracy", ac9.Detail);
		Assert.Contains("reproduces the supplied elevation data", ac9.Detail);
		Assert.Equal("PASS", Status(r, "AC-10"));
		VerificationReport canopy = Verify(c, ctx: Ctx(c, b => { b.IsGround = false; b.Product = "MNS"; }));
		Assert.Equal("FAIL", Status(canopy, "AC-10"));
		Assert.Contains("MNS", canopy.Guarantees.Single(g => g.Id == "AC-10").Detail);
		Assert.False(canopy.Verified);
	}

	[Fact]
	public void TheVerdict_IsVerifiedOnlyWhenNoGuaranteeFails_AndOneFailureIsEnough()
	{
		Case c = Case.Make();
		VerificationReport good = Verify(c);
		Assert.True(good.Verified);
		foreach ((string id, Func<VerificationReport> broken) in new (string, Func<VerificationReport>)[]
		{
			("AC-2", () => Verify(c, ctx: Ctx(c, b => b.PlacementDeviation = 1.0))),
			("AC-3", () => Verify(c, ctx: Ctx(c, b => b.SeamsExact = false))),
			("AC-7", () => Verify(c, v: c.V.Select((x, i) => i % 3 == 2 ? x * 3.0 : x).ToArray(), xf: new ModelTransform(Exaggeration: 3.0))),
			("AC-8", () => Verify(c, ctx: Ctx(c, b => b.PreviousHash = new string('0', 64)))),
			("AC-10", () => Verify(c, ctx: Ctx(c, b => b.IsGround = false))),
		})
		{
			VerificationReport r = broken();
			Assert.Equal("FAIL", Status(r, id));
			Assert.False(r.Verified, id + " alone must make the report unverified");
			Assert.Equal(1, r.Guarantees.Count(g => g.Failed));
		}
	}

	[Fact]
	public void ARotatedAndScaledModel_IsVerifiedAgainstTheTransformedSource_AndNotAgainstTheOriginalOne()
	{
		Case c = Case.Make();
		ModelTransform xf = new ModelTransform(OriginX: MKit.X0, OriginY: MKit.YTop - 2.5, RotationDeg: 30.0, Scale: 0.01);
		double[] model = new double[c.V.Length];
		for (int i = 0; i < c.V.Length; i += 3)
		{
			(double x, double y, double z) = xf.Apply(c.V[i], c.V[i + 1], c.V[i + 2]);
			model[i] = x; model[i + 1] = y; model[i + 2] = z;
		}
		VerifyContext ctx = new VerifyContext { Mode = "EXACT", Tolerance = 1e-9, TerrainTriangleCount = c.TopTriangles, Slack = 0.0 };
		VerificationReport r = Verifier.Verify(c.Src, c.Aoi, model, c.T, xf, ctx, true);
		Assert.Equal("PASS", Status(r, "AC-5"));
		Assert.True(r.Topology.IsValidSolid);
		Assert.Contains(r.Notes, n => n.Contains("Rotation 30"));
		Assert.Contains(r.Notes, n => n.Contains("Scale"));
		VerificationReport wrong = Verifier.Verify(c.Src, c.Aoi, c.V, c.T, xf, ctx, true);   // the untransformed vertices claimed to be the transformed model
		Assert.Equal("FAIL", Status(wrong, "AC-5"));
	}
}
