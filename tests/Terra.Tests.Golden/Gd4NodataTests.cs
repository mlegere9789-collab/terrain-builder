using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>GD4: nodata patterns (single node, strip, large block, edge, corner, all) against every gap policy: a gap is never silently turned into elevation.</summary>
public class Gd4NodataTests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private static double Scene(double x, double y) => 100 + 0.125 * (x - GoldenKit.X0) - 0.0625 * (y - GoldenKit.YTop) + 2.0 * Math.Sin((x - GoldenKit.X0) / 7.0);

	// 101 x 101 nodes (100 x 100 cells of 0.5 m); the hole is given in node columns and rows
	private static readonly (string Name, Func<int, int, bool> Hole, int Nodes)[] Patterns =
	{
		("single", (c, r) => c == 40 && r == 40, 1),
		("strip", (c, r) => r >= 48 && r <= 50, 3 * 101),            // three rows across the whole tile: it splits the data in two
		("block", (c, r) => c >= 30 && c <= 60 && r >= 30 && r <= 60, 31 * 31),
		("edge", (c, r) => c <= 2, 3 * 101),
		("corner", (c, r) => c <= 3 && r <= 3, 16),
	};

	private string Make(string name, Func<int, int, bool> hole, out ArraySource src)
	{
		src = GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Scene, hole);
		return _kit.Tif("nd_" + name, src);
	}

	private static string Settings(string policy, double maxFill = 100) => GoldenKit.Exact + ";Surface.Nodata=" + policy + ";Surface.FillConstant=95;Surface.MaxFillDistance=" + maxFill.ToString(System.Globalization.CultureInfo.InvariantCulture);

	public static IEnumerable<object[]> PatternsAndFills() => Patterns.SelectMany(p => new[] { "Constant", "Interpolate", "Idw", "Tin", "MinCurvature" }.Select(f => new object[] { p.Name, f }));

	[Theory, MemberData(nameof(PatternsAndFills))]
	public void EveryFillPolicy_ClosesEveryPattern_FlagsTheFilledNodes_AndTheVerifierCountsThemAsFilledNotInvented(string pattern, string policy)
	{
		var p = Patterns.Single(x => x.Name == pattern);
		string path = Make(pattern, p.Hole, out ArraySource src);
		using PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Settings(policy));
		GoldenKit.AssertAccepted(r, 0.0, pattern + " " + policy);
		VerificationReport v = GoldenKit.Verification(r);
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-4"));
		Assert.Equal(p.Nodes, v.Nodes.NodataNodes);                   // re-counted from the source
		Assert.Equal(0, v.Nodes.NodataInvented);
		Assert.Equal(p.Nodes, r.Parts[0].Surface.FilledMask.Count(x => x));   // and flagged by the build
		Assert.Equal(20406, r.Parts[0].Triangles.Length / 3);         // the whole 100 x 100 cells again: 20,000 top + B (400) + 2 * 4 corners - 2
		if (policy == "Constant")
		{
			// every flagged node carries the constant (in model heights; the model height offset is the transform's)
			ModelPart part = r.Parts[0];
			SurfaceResult surf = part.Surface;
			ModelTransform xf = r.Transform;
			int seen = 0;
			for (int row = 0; row < 101; row++)
			{
				for (int col = 0; col < 101; col++)
				{
					if (!p.Hole(col, row)) continue;
					int vtx = surf.NodeToVertex.Get(col, row);
					Assert.True(vtx >= 0);
					Assert.Equal(xf.Apply(0, 0, 95.0).Z, part.Vertices[3 * vtx + 2], 9);
					seen++;
				}
			}
			Assert.Equal(p.Nodes, seen);
		}
		else
		{
			// any other fill is a value between the highest and lowest heights around the hole (these gaps are narrow enough for that to hold)
			ModelPart part = r.Parts[0];
			ModelPart pr = r.Parts[0];
			for (int row = 0; row < 101; row++)
			{
				for (int col = 0; col < 101; col++)
				{
					if (!p.Hole(col, row)) continue;
					double filled = pr.Vertices[3 * pr.Surface.NodeToVertex.Get(col, row) + 2];
					double truth = xf(r, Scene(src.Info.X(col), src.Info.Y(row)));
					Assert.InRange(Math.Abs(filled - truth), 0.0, 4.5);   // the hidden truth is a gentle slope with a 2 m sine: a fill is within 4.5 m of it everywhere in these holes
				}
			}
		}
	}

	private static double xf(PipelineResult r, double z) => r.Transform.Apply(0, 0, z).Z;

	[Theory]
	[InlineData("single")]
	[InlineData("strip")]
	[InlineData("block")]
	public void AnInteriorGap_CannotBeClosedIntoASolidWithoutAFill_E401_NothingIsInvented(string pattern)
	{
		var p = Patterns.Single(x => x.Name == pattern);
		string path = Make(pattern, p.Hole, out ArraySource src);
		Assert.Equal("E401", GoldenKit.Code(() => GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Settings("Void")).Dispose()));
		// the same gap in a surface-only build is a void, counted and flagged, never filled
		using PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), "Surface.Mode=ExactGrid;Solid.Enabled=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0;Surface.Nodata=Void");
		VerificationReport v = GoldenKit.Verification(r);
		Assert.True(v.Verified, GoldenKit.Why(v));
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-4"));
		Assert.Equal(p.Nodes, v.Nodes.NodataNodes);
		Assert.Equal(0, v.Nodes.NodataInvented);
		long cells = Patterns.Single(x => x.Name == pattern).Name == "single" ? 4 : pattern == "strip" ? 100 * 4 : 32 * 32;   // cells that touch a nodata node: 2 x 2 around a node, 4 rows of 100, 32 x 32
		Assert.Equal(2 * (100 * 100 - cells), r.Parts[0].Triangles.Length / 3);
	}

	[Fact]
	public void AnEdgeOrCornerGap_IsJustASmallerModel_WithTheDerivedFaceCount()
	{
		// edge: three nodata columns remove the three cell columns that touch them: 97 x 100 cells; B = 2 (97 + 100) = 394 boundary edges, 4 corners: 2 * 9,700 + 394 + 8 - 2 = 19,800
		string pe = Make("edge", Patterns.Single(x => x.Name == "edge").Hole, out ArraySource se);
		using (PipelineResult r = GoldenKit.Build(new[] { pe }, GoldenKit.Whole(se), Settings("Void")))
		{
			GoldenKit.AssertAccepted(r, 0.0, "edge void");
			Assert.Equal(2 * 97 * 100 + 394 + 8 - 2, r.Parts[0].Triangles.Length / 3);
			Assert.Equal(19800, r.Parts[0].Triangles.Length / 3);
		}
		// corner: a 4 x 4 nodata block removes 16 cells (the cells whose corner nodes are in it, 4 x 4): 9,984 cells; the outline is an L with 6 corners and still 400 boundary edges:
		// 2 * 9,984 + 400 + 2 * 6 - 2 = 20,378
		string pc = Make("corner", Patterns.Single(x => x.Name == "corner").Hole, out ArraySource sc);
		using (PipelineResult r = GoldenKit.Build(new[] { pc }, GoldenKit.Whole(sc), Settings("Void")))
		{
			GoldenKit.AssertAccepted(r, 0.0, "corner void");
			Assert.Equal(2 * 9984 + 400 + 2 * 6 - 2, r.Parts[0].Triangles.Length / 3);
			Assert.Equal(20378, r.Parts[0].Triangles.Length / 3);
		}
	}

	[Fact]
	public void ATileWithNoDataAtAll_IsRefused_E130_UnderEveryPolicy()
	{
		string path = Make("all", (c, r) => true, out ArraySource src);
		foreach (string policy in new[] { "Void", "Constant", "Interpolate", "Idw", "Tin", "MinCurvature" })
		{
			Assert.Equal("E130", GoldenKit.Code(() => GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Settings(policy)).Dispose()));
		}
	}

	[Fact]
	public void TheMaximumFillDistance_DecidesWhetherALargeGapIsFilled()
	{
		// the 31 x 31 block is 16 nodes deep (8 m at 0.5 m): a fill reaches it at 8 m and not at 3 m
		var p = Patterns.Single(x => x.Name == "block");
		string path = Make("block_depth", p.Hole, out ArraySource src);
		Assert.Equal("E401", GoldenKit.Code(() => GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Settings("Idw", maxFill: 3)).Dispose()));
		using PipelineResult ok = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Settings("Idw", maxFill: 8));
		GoldenKit.AssertAccepted(ok, 0.0, "block filled to its depth");
		Assert.Equal(20406, ok.Parts[0].Triangles.Length / 3);
	}
}
