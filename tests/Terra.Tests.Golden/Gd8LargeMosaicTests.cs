using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>
/// GD8: large synthetic mosaics up to 100 million nodes: scalability and memory. Nothing is stored: every tile computes its heights from a formula when a window of it is read,
/// so a mosaic of 10 x 10 tiles of 1,000 x 1,000 nodes (100,000,000 nodes, 400 MB as floats) costs no memory until a window is asked for.
/// </summary>
public class Gd8LargeMosaicTests
{
	/// <summary>A tile whose height is z(x, y) = 100 + 0.01 (x - X0) - 0.02 (y - YTop) + 2 sin((x - X0) / 50), read straight from the formula.</summary>
	private sealed class ProceduralTile : IElevationSource
	{
		public GridInfo Info { get; }

		public SourceProvenance Provenance => SourceProvenance.Empty;

		public long NodesRead;

		public ProceduralTile(int cols, int rows, double step, double x0, double yTop)
		{
			Info = new GridInfo(x0, yTop, step, -step, cols, rows, MKit.NoData, MKit.Crs, "");
		}

		public static float Height(double x, double y) => (float)(100 + 0.01 * (x - MKit.X0) - 0.02 * (y - MKit.YTop) + 2 * Math.Sin((x - MKit.X0) / 50));

		public void Read(GridWindow w, Span<float> dest)
		{
			NodesRead += w.Count;
			for (int r = 0; r < w.Rows; r++)
			{
				double y = Info.Y(w.Row0 + r);
				for (int c = 0; c < w.Cols; c++) dest[r * w.Cols + c] = Height(Info.X(w.Col0 + c), y);
			}
		}
	}

	private static (MosaicSource mosaic, List<ProceduralTile> tiles) Make(int tilesX, int tilesY, int nodes)
	{
		List<ProceduralTile> tiles = new List<ProceduralTile>();
		List<(IElevationSource, string)> list = new List<(IElevationSource, string)>();
		for (int ty = 0; ty < tilesY; ty++)
		{
			for (int tx = 0; tx < tilesX; tx++)
			{
				ProceduralTile t = new ProceduralTile(nodes, nodes, 0.5, MKit.X0 + tx * nodes * 0.5, MKit.YTop - ty * nodes * 0.5);
				tiles.Add(t);
				list.Add((t, "t_" + ty.ToString("D2") + "_" + tx.ToString("D2")));
			}
		}
		return (new MosaicSource(list, OverlapRule.Ask), tiles);
	}

	[Fact]
	public void AHundredMillionNodeMosaic_IsPlacedInstantly_AndAnyWindowOfItIsTheFormula()
	{
		Stopwatch sw = Stopwatch.StartNew();
		long before = GC.GetTotalMemory(true);
		(MosaicSource m, List<ProceduralTile> tiles) = Make(10, 10, 1000);
		Assert.Equal(100_000_000L, m.Info.NodeCount);
		Assert.Equal(10000, m.Info.Cols);
		Assert.Equal(10000, m.Info.Rows);
		Assert.Equal(100, m.Tiles.Count);
		Assert.Empty(m.MissingTiles(1000, 1000));
		Assert.Empty(m.Messages);
		Assert.True(sw.Elapsed.TotalSeconds < 5, "placing 100 tiles took " + sw.Elapsed.TotalSeconds + " s");
		Assert.True(GC.GetTotalMemory(false) - before < 50_000_000, "the mosaic itself holds no node data: " + (GC.GetTotalMemory(false) - before) + " bytes");
		Assert.Equal(0, tiles.Sum(t => t.NodesRead));   // nothing was read yet
		// windows over the seams of four tiles, the corners of the mosaic and one in the middle
		foreach (GridWindow w in new[] { new GridWindow(995, 995, 10, 10), new GridWindow(0, 0, 7, 7), new GridWindow(9993, 9993, 7, 7), new GridWindow(4995, 5495, 12, 9), new GridWindow(9990, 0, 10, 15) })
		{
			float[] z = new float[w.Count];
			m.Read(w, z);
			for (int r = 0; r < w.Rows; r++)
			{
				for (int c = 0; c < w.Cols; c++)
				{
					Assert.Equal(ProceduralTile.Height(m.Info.X(w.Col0 + c), m.Info.Y(w.Row0 + r)), z[r * w.Cols + c]);
				}
			}
		}
		Assert.True(tiles.Sum(t => t.NodesRead) < 2000, "reading windows of a hundred million nodes reads only those windows: " + tiles.Sum(t => t.NodesRead));
	}

	[Fact]
	public void BuildingASmallAreaInsideTheHugeMosaic_CostsTheAreaNotTheMosaic_AndIsVerified()
	{
		(MosaicSource m, List<ProceduralTile> tiles) = Make(10, 10, 1000);
		// a 100 m x 100 m area (200 x 200 cells) across the corner shared by four tiles in the middle of the mosaic
		double cx = m.Info.X(5000), cy = m.Info.Y(5000);
		Aoi aoi = Aoi.Rect(cx - 50, cy - 50, cx + 50, cy + 50, "middle");
		Stopwatch sw = Stopwatch.StartNew();
		SurfaceResult top = ExactGrid.Build(m, aoi, new SurfaceOptions { FaceBudget = long.MaxValue });
		SolidResult solid = SolidBuilder.Build(top, new SolidOptions { CleanWalls = true });
		VerificationReport v = Verifier.Verify(m, aoi, solid.Vertices, solid.Triangles, new ModelTransform(), new VerifyContext { Mode = "EXACT", Tolerance = 0.0, TerrainTriangleCount = top.TriangleCount }, true);
		Assert.True(v.Verified, string.Join("; ", v.Guarantees.Where(g => g.Failed).Select(g => g.Id + " " + g.Detail)));
		Assert.Equal(201 * 201, v.Nodes.NodesChecked);
		Assert.Equal(0.0, v.Nodes.MaxAbs);
		Assert.Equal(80000, top.TriangleCount);   // 200 x 200 cells
		Assert.True(sw.Elapsed.TotalSeconds < 20, "an area of 40,401 nodes took " + sw.Elapsed.TotalSeconds + " s in a 100-million-node mosaic");
		long read = tiles.Sum(t => t.NodesRead);
		Assert.True(read < 1_000_000, "the build read " + read + " nodes of 100,000,000");   // the area is read about twice (build and verify)
	}

	[Fact]
	public void TheCostOfAnAreaDoesNotGrowWithTheMosaic_ThePlanScalabilityRule()
	{
		// the same 200 x 200 cell area in a 1-tile, a 4-tile, a 25-tile and a 100-tile mosaic: the nodes read stay the same (no stage worse than linear-times-log in the INPUT size means: not growing at all for a fixed area)
		List<long> reads = new List<long>();
		foreach (int side in new[] { 1, 2, 5, 10 })
		{
			(MosaicSource m, List<ProceduralTile> tiles) = Make(side, side, 1000);
			double cx = m.Info.X(500), cy = m.Info.Y(500);
			ExactGrid.Build(m, Aoi.Rect(cx - 50, cy - 50, cx + 50, cy + 50), new SurfaceOptions { FaceBudget = long.MaxValue });
			reads.Add(tiles.Sum(t => t.NodesRead));
		}
		Assert.Equal(201L * 201L, reads[0]);
		Assert.All(reads, r => Assert.Equal(reads[0], r));
	}

	[Fact]
	public void AMosaicWithMissingTiles_ListsThemAll_AndReadsNodataThere()
	{
		List<(IElevationSource, string)> list = new List<(IElevationSource, string)>();
		HashSet<(int, int)> missing = new HashSet<(int, int)> { (1, 0), (3, 2), (4, 4), (0, 3) };
		for (int ty = 0; ty < 5; ty++)
		{
			for (int tx = 0; tx < 5; tx++)
			{
				if (missing.Contains((tx, ty))) continue;
				list.Add((new ProceduralTile(1000, 1000, 0.5, MKit.X0 + tx * 500.0, MKit.YTop - ty * 500.0), "t_" + ty + "_" + tx));
			}
		}
		MosaicSource m = new MosaicSource(list, OverlapRule.Ask);
		Assert.Equal(5000, m.Info.Cols);
		IReadOnlyList<(int Col0, int Row0)> gaps = m.MissingTiles(1000, 1000);
		Assert.Equal(missing.Select(p => (p.Item1 * 1000, p.Item2 * 1000)).OrderBy(p => p.Item2).ThenBy(p => p.Item1).ToArray(), gaps.OrderBy(p => p.Row0).ThenBy(p => p.Col0).ToArray());
		float[] z = new float[4];
		m.Read(new GridWindow(1500, 500, 2, 2), z);
		Assert.All(z, v => Assert.Equal(MKit.NoData, v));   // inside the missing tile (1, 0): columns 1000..1999, rows 0..999
	}
}
