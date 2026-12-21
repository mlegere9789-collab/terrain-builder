using System;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>GD3: cliff and step edges: triangulation sensitivity and adaptive-TIN stress.</summary>
public class Gd3CliffTests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private const string Adaptive = "Surface.Mode=AdaptiveTin;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0;Surface.MaxError=";

	private ArraySource Cliff() => GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, (x, y) => x < GoldenKit.X0 + 25 ? 100.0 : 110.0);

	private ArraySource Terraces() => GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, (x, y) => 100 + Math.Floor((x - GoldenKit.X0) / 5.0));

	[Fact]
	public void ATenMetreCliff_IsKeptByTheExactGridAndByTheAdaptiveTin_AtEveryErrorBound()
	{
		ArraySource src = Cliff();
		string path = _kit.Tif("cliff", src);
		using (PipelineResult exact = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), GoldenKit.Exact))
		{
			GoldenKit.AssertAccepted(exact, 0.0, "cliff exact");
			Assert.Equal(0.0, GoldenKit.Verification(exact).Nodes.MaxAbs);
		}
		int previousFaces = 0;
		foreach (double e in new[] { 5.0, 1.0, 0.25, 0.05, 0.01 })
		{
			using PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Adaptive + e.ToString(System.Globalization.CultureInfo.InvariantCulture));
			GoldenKit.AssertAccepted(r, e, "cliff e=" + e);
			int faces = r.Parts[0].Triangles.Length / 3;
			Assert.True(faces >= previousFaces, "faces " + faces + " at e=" + e + " after " + previousFaces);
			Assert.True(faces < 20406 / 5, "an edge needs far fewer faces than the whole grid: " + faces);
			previousFaces = faces;
		}
	}

	[Fact]
	public void TheTerraces_KeepEveryRiser_WhenTheErrorBoundIsBelowTheRiser_AndMayDropThemAboveIt()
	{
		ArraySource src = Terraces();
		string path = _kit.Tif("terraces", src);
		int fine, coarse;
		using (PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Adaptive + "0.05"))
		{
			GoldenKit.AssertAccepted(r, 0.05, "terraces e=0.05");
			fine = r.Parts[0].Triangles.Length / 3;
			Assert.True(GoldenKit.Verification(r).Nodes.MaxAbs <= 0.05);
		}
		using (PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), Adaptive + "2"))
		{
			GoldenKit.AssertAccepted(r, 2.0, "terraces e=2");
			coarse = r.Parts[0].Triangles.Length / 3;
		}
		// a bound above the 1 m risers lets the TIN drop every interior node: only the 400 border nodes stay (they always do), a polygon of 400 vertices has 398 triangles,
		// and the solid adds B = 400 wall edges, 2 * 4 corners - 2: 398 + 400 + 8 - 2 = 804
		Assert.Equal(804, coarse);
		Assert.True(coarse < fine, "a bound below the riser needs more: " + fine);
	}

	[Fact]
	public void ADiagonalCliff_IsWhereTheTwoTriangulationsDisagree_ByTheDerivedAmounts()
	{
		// z = 100 below the line p + q = 40 and 110 on or above it, on 80 x 80 cells of 0.5 m. A cell with corner sum s = p + q (lower corner) is crossed when s = 39 or s = 39.5.
		// At its centre the two triangulations differ by |z00 + z11 - z10 - z01| / 2 = 10 / 2 = 5 m. 79 cells have s = 39, 80 cells have s = 39.5: 159 of 6,400 cells.
		ArraySource src = GoldenKit.Tile(81, 81, 0.5, GoldenKit.X0, GoldenKit.YTop, (x, y) => (x - GoldenKit.X0) + (y - (GoldenKit.YTop - 40)) < 40 ? 100.0 : 110.0);
		SensitivityReport rep = SensitivityMath.Compute(src, MKit.Whole(src));
		Assert.Equal(6400, rep.Cells);
		Assert.Equal(5.0, rep.Max, 9);
		Assert.Equal(0.0, rep.Median, 9);
		Assert.Equal(5.0, rep.P99, 9);   // 159 cells are 2.5 % of 6,400: above the 1 % tail
		Assert.Equal(159.0 / 6400.0, rep.FractionOver10cm, 9);
		Assert.Equal(159.0 / 6400.0, rep.FractionOver1cm, 9);
		// the volume of the two fixed rules differs by h^2 / 6 * sum(z00 + z11 - z10 - z01) = 0.25 / 6 * (79 * 10 - 80 * 10): the cells of the two diagonals have opposite signs and nearly cancel
		double baseZ = 90;
		double v0 = Volume(src, DiagonalRule.FixedNE, baseZ), v1 = Volume(src, DiagonalRule.FixedNW, baseZ);
		Assert.Equal(0.25 / 6.0 * 10.0, Math.Abs(v0 - v1), 6);
		// a grid-aligned cliff and a plane have no sensitivity at all
		ArraySource plane = MKit.Plane(41, 41, 0.5, 0.125, -0.0625, 100);
		Assert.Equal(0.0, SensitivityMath.Compute(plane, MKit.Whole(plane)).Max, 12);
		ArraySource aligned = Cliff();
		Assert.Equal(0.0, SensitivityMath.Compute(aligned, MKit.Whole(aligned)).P99, 12);
	}

	private static double Volume(ArraySource src, DiagonalRule rule, double baseZ)
	{
		SolidResult s = SolidBuilder.Build(MKit.Exact(src, rule), new SolidOptions { BaseElevation = baseZ, CleanWalls = true });
		return MKit.SignedVolume(s.Vertices, s.Triangles);
	}

	[Fact]
	public void ATallThinWall_AndASingleSpike_AreReproducedExactly_AndTheAuditReportsTheSpike()
	{
		// a 3 m ridge one node wide and a 40 m spike on one node, on flat ground
		ArraySource src = GoldenKit.Tile(81, 81, 0.5, GoldenKit.X0, GoldenKit.YTop, (x, y) => 100.0);
		float[] z = MKit.ReadAll(src);
		for (int r = 10; r < 70; r++) z[r * 81 + 20] = 103f;
		z[60 * 81 + 60] = 140f;
		ArraySource shaped = new ArraySource(src.Info, z);
		string path = _kit.Tif("ridge", shaped);
		using PipelineResult r1 = GoldenKit.Build(new[] { path }, GoldenKit.Whole(shaped), GoldenKit.Exact);
		GoldenKit.AssertAccepted(r1, 0.0, "ridge exact");
		using PipelineResult r2 = GoldenKit.Build(new[] { path }, GoldenKit.Whole(shaped), Adaptive + "0.05");
		GoldenKit.AssertAccepted(r2, 0.05, "ridge adaptive");
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, path);
		string spike = TerraApi.Audit(job).First(l => l.StartsWith("A-13", StringComparison.Ordinal));
		Assert.Contains("isolated nodes differ from all 8 neighbours by more than 2.0 m (reported, never removed)", spike);
		Assert.StartsWith("A-13 WARN", spike);
		Assert.Contains("1 isolated", spike);   // the spike; the ridge nodes have ridge neighbours at the same height
	}
}
