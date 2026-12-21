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

/// <summary>GD2: analytic surfaces (plane, paraboloid, sinusoid, saddle, and the cone and pyramid of the known-answer set) on a 0.5 m grid: known exact heights and volumes.</summary>
public class Gd2AnalyticTests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	public static IEnumerable<object[]> Surfaces() => KnownAnswers.Names.Select(n => new object[] { n });

	private ArraySource Build(KnownSurface ks, out string path)
	{
		ArraySource src = MKit.Grid(81, 81, 0.5, ks.Height);
		path = _kit.Tif(ks.Name, src);
		return src;
	}

	private static double BaseOf(ArraySource src) => Math.Floor(MKit.ReadAll(src).Min() - 5.0);   // the default base: 5 m below the lowest point, rounded down

	[Theory, MemberData(nameof(Surfaces))]
	public void TheBuiltSolid_ReproducesEveryNodeToTheBit_HasEulerTwo_AndTheExactIntegralWithinItsBound(string name)
	{
		KnownSurface ks = KnownAnswers.Create(name, 81, 81, 0.5);
		ArraySource src = Build(ks, out string path);
		using PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), GoldenKit.Exact);
		VerificationReport v = GoldenKit.Verification(r);
		GoldenKit.AssertAccepted(r, 0.0, name);
		Assert.Equal(0.0, v.Nodes.MaxAbs);                     // plan 10.3: exact mode, bit-identical
		Assert.Equal(0.0, v.Nodes.MaxAbsAtVertices);
		Assert.Equal(81 * 81, v.Nodes.NodesChecked);
		double baseZ = BaseOf(src);
		double exact = ks.ExactVolumeAbove(baseZ);
		double tolerance = ks.VolumeTolerance(0.5) + 1e-6;
		Assert.True(Math.Abs(v.VolumeMesh - exact) <= tolerance, name + ": mesh volume " + v.VolumeMesh + " against the integral " + exact + " (bound " + tolerance + ")");
		Assert.InRange(Math.Abs(v.VolumeMesh - v.VolumeIndependent) / v.VolumeMesh, 0.0, 1e-9);   // plan 10.3: relative 1e-9 target for polyhedral solids
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-1"));
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-5"));
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-6"));
	}

	[Fact]
	public void ThePlaneAndTheSaddle_HaveTheirVolumesExactly_ToTheRoundingOfTheSummation()
	{
		foreach (string name in new[] { "plane", "saddle" })
		{
			KnownSurface ks = KnownAnswers.Create(name, 81, 81, 0.5);
			ArraySource src = Build(ks, out string path);
			using PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), GoldenKit.Exact);
			double exact = ks.ExactVolumeAbove(BaseOf(src));
			// heights are rounded to float32 on the way into the file: that is the only inexactness (about 1e-7 of the height per node)
			Assert.InRange(Math.Abs(GoldenKit.Verification(r).VolumeMesh - exact) / exact, 0.0, 2e-7);
		}
	}

	[Theory, MemberData(nameof(Surfaces))]
	public void TheGeometryHash_IsTheSameOnEveryRepeatedBuildAndAtEveryThreadCount(string name)
	{
		KnownSurface ks = KnownAnswers.Create(name, 61, 61, 0.5);
		ArraySource src = MKit.Grid(61, 61, 0.5, ks.Height);
		string path = _kit.Tif("hash_" + name, src);
		List<string> hashes = new List<string>();
		foreach (int degree in new[] { 0, 1, 2, 4 })   // 0 = the machine's own degree
		{
			using (Par.Scope(degree))
			using (PipelineResult r = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), GoldenKit.Exact))
			{
				hashes.Add(GoldenKit.Verification(r).GeometryHash);
			}
		}
		Assert.Single(hashes.Distinct());
		Assert.Equal(64, hashes[0].Length);
	}

	[Theory]
	[InlineData("plane")]
	[InlineData("paraboloid")]
	[InlineData("sinusoid")]
	[InlineData("saddle")]
	public void TheAdaptiveSolid_IsWithinTheRequestedErrorAtEveryNode_AndMuchSmallerThanTheExactOne(string name)
	{
		KnownSurface ks = KnownAnswers.Create(name, 81, 81, 0.5);
		ArraySource src = Build(ks, out string path);
		using PipelineResult exact = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), GoldenKit.Exact);
		using PipelineResult adaptive = GoldenKit.Build(new[] { path }, GoldenKit.Whole(src), "Surface.Mode=AdaptiveTin;Surface.MaxError=0.05;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0");
		GoldenKit.AssertAccepted(adaptive, 0.05, name + " adaptive");
		VerificationReport v = GoldenKit.Verification(adaptive);
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-5"));
		Assert.True(v.Nodes.MaxAbs <= 0.05, "max node difference " + v.Nodes.MaxAbs);
		Assert.True(adaptive.Parts[0].Triangles.Length < exact.Parts[0].Triangles.Length / (name == "sinusoid" ? 2 : 10), name + ": " + adaptive.Parts[0].Triangles.Length + " against " + exact.Parts[0].Triangles.Length);
	}

	[Fact]
	public void TheKnownAnswerSet_PassesForEverySurfaceAndEveryDiagonalRule_AtTwoGridSizes()
	{
		foreach ((int cols, int rows, double step) in new[] { (101, 101, 0.5), (61, 81, 0.5) })
		{
			List<KnownAnswers.Row> rowsOut = KnownAnswers.RunAll(cols, rows, step);
			Assert.Equal(KnownAnswers.Names.Length * 3, rowsOut.Count);
			Assert.All(rowsOut, row => Assert.True(row.Pass, row.Surface + " " + row.Diagonal + ": " + row.Detail));
			Assert.All(rowsOut, row => { Assert.True(row.Topology); Assert.True(row.Verified); });
		}
	}

	[Fact]
	public void TheThreeDiagonalRules_AgreeOnAPlane_AndDifferOnABowlByLessThanTheDocumentedBound()
	{
		KnownSurface plane = KnownAnswers.Create("plane", 81, 81, 0.5);
		KnownSurface bowl = KnownAnswers.Create("paraboloid", 81, 81, 0.5);
		foreach (KnownSurface ks in new[] { plane, bowl })
		{
			ArraySource src = MKit.Grid(81, 81, 0.5, ks.Height);
			double baseZ = BaseOf(src);
			List<double> volumes = new List<double>();
			foreach (DiagonalRule rule in new[] { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.BestFit })
			{
				SolidResult s = SolidBuilder.Build(MKit.Exact(src, rule), new SolidOptions { BaseElevation = baseZ, CleanWalls = true });
				volumes.Add(MKit.SignedVolume(s.Vertices, s.Triangles));
			}
			double spread = volumes.Max() - volumes.Min();
			Assert.True(spread <= (ks == plane ? 1e-6 : 2 * ks.VolumeBound(0.5)), ks.Name + " spread " + spread);
		}
	}
}
