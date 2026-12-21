using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of splitting a model into printable tiles (with and without pins and slots) and of re-detailing a region of an adaptive model.</summary>
public class TileSplitTests
{
	private const double BaseZ = 90.0;

	// z = 100 + k ((p - 20)^2 + (q - 20)^2) on 40 x 40 m with 1 m cells; k = 1/64 keeps every height exact in float32
	private const double K = 0.015625;

	private static ArraySource Bowl() => MKit.Grid(41, 41, 1.0, (p, q) => 100 + K * ((p - 20) * (p - 20) + (q - 20) * (q - 20)));

	private static (SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) Split(int cols, int rows)
	{
		ArraySource src = Bowl();
		SurfaceResult whole = MKit.Exact(src);
		List<Aoi> aois = PipelineRunner.SplitAois(MKit.Whole(src), src.Info, cols, rows);
		return (whole, TileSplit.Partition(whole, src.Info, aois, cols, rows), src.Info);
	}

	// the exact volume of the whole piecewise-linear bowl above BaseZ: integral + interpolation excess (see SurfaceCoreTests)
	private static double WholeVolume()
	{
		const double L = 40, n = 40, h = 1.0;
		return (100 - BaseZ) * L * L + K * (L * L * L * L / 12 * 2) + n * n * K * Math.Pow(h, 4) / 3;
	}

	[Fact]
	public void Partition_GivesEveryTriangleToExactlyOneTile_AndKeepsTheTilesWatertightAtTheirJoins()
	{
		(SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) = Split(2, 2);
		Assert.Equal(4, parts.Count);
		Assert.Equal(whole.TriangleCount, parts.Sum(p => p.TriangleCount));
		Assert.All(parts, p => Assert.Equal(800, p.TriangleCount));   // 20 x 20 cells x 2
		Assert.All(parts, p => Assert.Equal(21 * 21, p.VertexCount));
		// the area of the tiles adds up to the area of the whole, and a triangle is only ever moved, never changed
		Assert.Equal(MKit.Area(whole.Vertices, whole.Triangles), parts.Sum(p => MKit.Area(p.Vertices, p.Triangles)), 6);
		HashSet<string> wholeTris = new HashSet<string>(Triangles(whole));
		foreach (SurfaceResult p in parts) Assert.All(Triangles(p), t => Assert.Contains(t, wholeTris));
		// neighbouring tiles carry the same nodes along their common edge (same x, y and z): west tile / east tile at x = X0 + 20
		double xEdge = g.X(20);
		var west = EdgeNodes(parts[0], xEdge);
		var east = EdgeNodes(parts[1], xEdge);
		Assert.Equal(21, west.Count);
		Assert.Equal(west, east);
	}

	private static IEnumerable<string> Triangles(SurfaceResult s)
	{
		for (int i = 0; i < s.Triangles.Length; i += 3)
		{
			string[] pts = Enumerable.Range(0, 3).Select(k => $"{s.Vertices[3 * s.Triangles[i + k]]:R},{s.Vertices[3 * s.Triangles[i + k] + 1]:R},{s.Vertices[3 * s.Triangles[i + k] + 2]:R}").ToArray();
			// rotate so that the smallest vertex is first (orientation kept): a stable key per triangle
			int m = Array.IndexOf(pts, pts.Min(StringComparer.Ordinal));
			yield return pts[m] + ";" + pts[(m + 1) % 3] + ";" + pts[(m + 2) % 3];
		}
	}

	private static List<(double y, double z)> EdgeNodes(SurfaceResult s, double x)
	{
		return Enumerable.Range(0, s.VertexCount).Where(i => s.Vertices[3 * i] == x).Select(i => (s.Vertices[3 * i + 1], s.Vertices[3 * i + 2])).OrderBy(t => t.Item1).ToList();
	}

	[Theory]
	[InlineData(1, 2)]
	[InlineData(2, 2)]
	[InlineData(4, 1)]
	public void TileSolids_AreClosedOrientedManifolds_AndTheirVolumesAddUpToTheWholeSolid(int cols, int rows)
	{
		(SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) = Split(cols, rows);
		Assert.Equal(cols * rows, parts.Count);
		double sum = 0;
		foreach (SurfaceResult p in parts)
		{
			SolidResult s = TileSplit.BuildTileSolid(p, BaseZ, new List<KeySpec>(), cleanWalls: false, new BuildLog());
			MKit.Topo t = MKit.Topology(s.Triangles);
			Assert.True(t.ClosedManifold);
			Assert.Equal(2, t.Euler);
			sum += MKit.SignedVolume(s.Vertices, s.Triangles);
		}
		Assert.Equal(WholeVolume(), sum, 6);
	}

	[Fact]
	public void TileSolid_MergedWallsKeepTheVolume_AndABaseAboveTheLowestPointIsRefused()
	{
		(SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) = Split(2, 1);
		SolidResult a = TileSplit.BuildTileSolid(parts[0], BaseZ, new List<KeySpec>(), cleanWalls: false, new BuildLog());
		SolidResult b = TileSplit.BuildTileSolid(parts[0], BaseZ, new List<KeySpec>(), cleanWalls: true, new BuildLog());
		Assert.Equal(MKit.SignedVolume(a.Vertices, a.Triangles), MKit.SignedVolume(b.Vertices, b.Triangles), 7);
		Assert.True(b.Triangles.Length < a.Triangles.Length);
		TerraException ex = Assert.Throws<TerraException>(() => TileSplit.BuildTileSolid(parts[0], 100.0, new List<KeySpec>(), false, new BuildLog()));
		Assert.Equal("E410", ex.Msg.Code);
	}

	[Fact]
	public void Keys_PinsOnOneTileAreMatchedByEqualSlotsInItsNeighbour_SoTheTotalVolumeIsUnchanged()
	{
		(SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) = Split(2, 2);
		TileKeyOptions o = new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, CountPerEdge = 1, WidthNodes = 6, Depth = 2.0, HeightFraction = 0.5 };
		List<KeySpec>[] plan = TileSplit.PlanKeys(parts, 2, 2, o, BaseZ, 1.0);
		Assert.Equal(4, plan.Length);
		// 2 x 2 tiles have 4 shared faces, each with one key: 4 pins and 4 slots in all
		Assert.Equal(4, plan.Sum(l => l.Count(k => k.Pin)));
		Assert.Equal(4, plan.Sum(l => l.Count(k => !k.Pin)));
		// the pin height: the lowest terrain near the key is z = 100 + K * 6^2 = 100.5625 (the key is 6 m from the middle line of the bowl at its nearest), the key stands HeightFraction of the way up from the base
		double expectedTop = BaseZ + 0.5 * (100 + K * 36 - BaseZ);
		Assert.All(plan.SelectMany(l => l), k => Assert.Equal(expectedTop, k.TopZ, 9));
		double pinVolume = 6.0 * 2.0 * (expectedTop - BaseZ);
		double sum = 0;
		for (int i = 0; i < 4; i++)
		{
			SolidResult plain = TileSplit.BuildTileSolid(parts[i], BaseZ, new List<KeySpec>(), false, new BuildLog());
			SolidResult keyed = TileSplit.BuildTileSolid(parts[i], BaseZ, plan[i], false, new BuildLog());
			MKit.Topo t = MKit.Topology(keyed.Triangles);
			Assert.True(t.ClosedManifold, "tile " + i);
			Assert.Equal(2, t.Euler);
			double delta = MKit.SignedVolume(keyed.Vertices, keyed.Triangles) - MKit.SignedVolume(plain.Vertices, plain.Triangles);
			Assert.Equal(pinVolume * (plan[i].Count(k => k.Pin) - plan[i].Count(k => !k.Pin)), delta, 6);
			sum += MKit.SignedVolume(keyed.Vertices, keyed.Triangles);
		}
		Assert.Equal(WholeVolume(), sum, 5);
	}

	[Fact]
	public void Keys_AreNotPlannedWithoutTheModeOrWithASingleTile_AndImpossibleKeysAreRefused_E783()
	{
		(SurfaceResult whole, List<SurfaceResult> parts, GridInfo g) = Split(2, 1);
		Assert.All(TileSplit.PlanKeys(parts, 2, 1, new TileKeyOptions { Mode = TileKeyMode.None }, BaseZ, 1.0), l => Assert.Empty(l));
		Assert.All(TileSplit.PlanKeys(new[] { whole }, 1, 1, new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots }, BaseZ, 1.0), l => Assert.Empty(l));
		Func<TileKeyOptions, string> code = o => Assert.Throws<TerraException>(() => TileSplit.PlanKeys(parts, 2, 1, o, BaseZ, 1.0)).Msg.Code;
		Assert.Equal("E783", code(new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, Depth = 5.0 }));         // depth must be below a quarter of the 20 m tile
		Assert.Equal("E783", code(new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, CountPerEdge = 8 }));     // eight 6-node keys do not fit on a 41-node face
		Assert.Equal(4, TileSplit.PlanKeys(parts, 2, 1, new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, CountPerEdge = 4 }, BaseZ, 1.0)[0].Count);   // four do fit, 8 nodes apart
		Assert.Equal("E783", code(new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, WidthNodes = 0 }));
		Assert.Equal("E783", code(new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, HeightFraction = 0.95 }));
		Assert.Equal("E783", code(new TileKeyOptions { Mode = TileKeyMode.PinsAndSlots, Depth = double.NaN }));
	}

	// ---- local re-detail ----------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Redetail_RebuildsOnlyTheRegion_FinerThanBefore_AndLeavesTheRestOfTheModelUntouched()
	{
		ArraySource src = MKit.Sinusoid(61, 61, 0.5, 3.0, 1.5, 100);
		SurfaceResult coarse = MKit.Tin(src, 0.6);
		GridInfo g = src.Info;
		Aoi region = LocalRedetail.RegionOf(g, new GridWindow(20, 20, 21, 21));   // the 10 x 10 m block in the middle
		List<int> inside = LocalRedetail.SelectTriangles(coarse, region);
		Assert.NotEmpty(inside);
		RedetailResult r = LocalRedetail.Apply(src, coarse, region, 0.05);
		Assert.True(r.Changed, r.Note);
		Assert.Equal(inside.Count, r.ReplacedTriangles);
		Assert.True(r.NewTriangles > r.ReplacedTriangles, "a finer e needs more triangles");
		Assert.Equal(coarse.TriangleCount - r.ReplacedTriangles + r.NewTriangles, r.Surface.TriangleCount);
		Assert.Equal(coarse.VertexCount + r.AddedVertices, r.Surface.VertexCount);
		// triangles whose centre lies outside the region are exactly those of the coarse model
		HashSet<string> before = new HashSet<string>(Triangles(coarse));
		HashSet<int> insideSet = new HashSet<int>(inside);
		List<string> keptCoarse = Triangles(coarse).Where((t, i) => !insideSet.Contains(i)).ToList();
		HashSet<string> after = new HashSet<string>(Triangles(r.Surface));
		Assert.All(keptCoarse, t => Assert.Contains(t, after));
		// the result is still a disc with the same border, and the whole model is no worse than before
		MKit.Topo tb = MKit.Topology(coarse.Triangles), ta = MKit.Topology(r.Surface.Triangles);
		Assert.Equal(1, ta.Euler);
		Assert.Equal(0, ta.EdgesUsedMore);
		Assert.True(ta.Oriented);
		Assert.Equal(tb.EdgesUsedOnce, ta.EdgesUsedOnce);
		Assert.True(MKit.MaxNodeError(src, r.Surface.Vertices, r.Surface.Triangles) <= MKit.MaxNodeError(src, coarse.Vertices, coarse.Triangles) + 1e-9);
	}

	[Fact]
	public void Redetail_EveryNodeUnderAReplacedTriangleMeetsTheFinerBound()
	{
		ArraySource src = MKit.Sinusoid(61, 61, 0.5, 3.0, 1.5, 100);
		SurfaceResult coarse = MKit.Tin(src, 0.6);
		GridInfo g = src.Info;
		Aoi region = LocalRedetail.RegionOf(g, new GridWindow(20, 20, 21, 21));
		HashSet<int> replaced = new HashSet<int>(LocalRedetail.SelectTriangles(coarse, region));
		RedetailResult r = LocalRedetail.Apply(src, coarse, region, 0.05);
		float[] all = MKit.ReadAll(src);
		int checkedNodes = 0;
		double worst = 0;
		for (int row = 0; row < g.Rows; row++)
		{
			for (int col = 0; col < g.Cols; col++)
			{
				int tri = TriangleContaining(coarse, g.X(col), g.Y(row));
				if (tri < 0 || !replaced.Contains(tri)) continue;
				double h = MKit.HeightAt(r.Surface.Vertices, r.Surface.Triangles, g.X(col), g.Y(row));
				Assert.False(double.IsNaN(h));
				worst = Math.Max(worst, Math.Abs(h - all[row * g.Cols + col]));
				checkedNodes++;
			}
		}
		Assert.True(checkedNodes > 50, "nodes under the replaced triangles: " + checkedNodes);
		Assert.True(worst <= 0.05 + 1e-9, "worst node error under the replaced triangles " + worst);
	}

	private static int TriangleContaining(SurfaceResult s, double x, double y)
	{
		for (int i = 0; i < s.Triangles.Length / 3; i++)
		{
			double[] v = s.Vertices;
			int a = 3 * s.Triangles[3 * i], b = 3 * s.Triangles[3 * i + 1], c = 3 * s.Triangles[3 * i + 2];
			double det = (v[b] - v[a]) * (v[c + 1] - v[a + 1]) - (v[c] - v[a]) * (v[b + 1] - v[a + 1]);
			if (det <= 0) continue;
			double l1 = ((x - v[a]) * (v[c + 1] - v[a + 1]) - (v[c] - v[a]) * (y - v[a + 1])) / det;
			double l2 = ((v[b] - v[a]) * (y - v[a + 1]) - (x - v[a]) * (v[b + 1] - v[a + 1])) / det;
			if (l1 > 1e-9 && l2 > 1e-9 && 1 - l1 - l2 > 1e-9) return i;   // strictly inside: a node on an edge belongs to two triangles and is skipped
		}
		return -1;
	}

	[Fact]
	public void Redetail_DoesNothing_WhenTheErrorIsNotFinerOrTheModelIsNotAdaptive_AndSaysWhy()
	{
		ArraySource src = MKit.Sinusoid(41, 41, 0.5, 3.0, 1.5, 100);
		SurfaceResult coarse = MKit.Tin(src, 0.3);
		Aoi region = LocalRedetail.RegionOf(src.Info, new GridWindow(10, 10, 15, 15));
		RedetailResult same = LocalRedetail.Apply(src, coarse, region, 0.3);
		Assert.False(same.Changed);
		Assert.Contains("not finer", same.Note);
		Assert.Same(coarse, same.Surface);
		RedetailResult exact = LocalRedetail.Apply(src, MKit.Exact(src), region, 0.01);
		Assert.False(exact.Changed);
		Assert.Contains("exact grid", exact.Note);
		Assert.Equal("E186", Assert.Throws<TerraException>(() => LocalRedetail.Apply(src, coarse, region, double.NaN)).Msg.Code);
		Assert.Equal("E186", Assert.Throws<TerraException>(() => LocalRedetail.Apply(src, coarse, region, -1.0)).Msg.Code);
		Aoi away = Aoi.Rect(src.Info.X0 + 1000, src.Info.Y0 + 1000, src.Info.X0 + 1010, src.Info.Y0 + 1010);
		Assert.Throws<TerraException>(() => LocalRedetail.Apply(src, coarse, away, 0.01));
	}
}
