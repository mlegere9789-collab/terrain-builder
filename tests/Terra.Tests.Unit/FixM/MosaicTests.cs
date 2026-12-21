using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of the tile mosaic: placement, overlap rules, resampling, seams and blending, on analytic planes.</summary>
public class MosaicTests
{
	// the scene: z = 200 + 0.125 (x - X0) - 0.0625 (y - YTop) on a 0.5 m grid; every value is exact in float32
	private static double Scene(double x, double y) => 200 + 0.125 * (x - MKit.X0) - 0.0625 * (y - MKit.YTop);

	private static ArraySource SceneTile(int col0, int row0, int cols, int rows, double offset = 0.0, string crs = MKit.Crs)
	{
		return MKit.Tile(cols, rows, 0.5, MKit.X0 + col0 * 0.5, MKit.YTop - row0 * 0.5, (x, y) => Scene(x, y) + offset, crs: crs);
	}

	private static List<(IElevationSource, string)> Quad()
	{
		return new List<(IElevationSource, string)>
		{
			(SceneTile(0, 0, 10, 8), "t00"), (SceneTile(10, 0, 10, 8), "t10"),
			(SceneTile(0, 8, 10, 8), "t01"), (SceneTile(10, 8, 10, 8), "t11"),
		};
	}

	[Fact]
	public void FourAdjacentTiles_FormTheWholeSceneAtEveryNode_InAnyInputOrder()
	{
		float[] reference = null;
		GridInfo refInfo = default;
		foreach (int[] order in new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 1, 0 }, new[] { 2, 0, 3, 1 } })
		{
			List<(IElevationSource, string)> q = Quad();
			MosaicSource m = new MosaicSource(order.Select(i => q[i]).ToList(), OverlapRule.Ask);
			Assert.Equal(20, m.Info.Cols);
			Assert.Equal(16, m.Info.Rows);
			Assert.Equal(MKit.X0, m.Info.X0);
			Assert.Equal(MKit.YTop, m.Info.Y0);
			Assert.Equal(0.5, m.Info.Dx);
			Assert.Equal(-0.5, m.Info.Dy);
			float[] z = MKit.ReadAll(m);
			for (int r = 0; r < 16; r++)
			{
				for (int c = 0; c < 20; c++)
				{
					Assert.Equal((float)Scene(m.Info.X(c), m.Info.Y(r)), z[r * 20 + c]);
				}
			}
			if (reference == null) { reference = z; refInfo = m.Info; }
			else { Assert.Equal(reference, z); Assert.Equal(refInfo, m.Info); }
			Assert.Empty(m.Messages);   // no overlap, no resampling: nothing to warn about
			Assert.Equal(4, m.Tiles.Count);
		}
	}

	[Fact]
	public void AWindowReadOfTheMosaicEqualsTheSameWindowOfTheWholeRead()
	{
		MosaicSource m = new MosaicSource(Quad(), OverlapRule.Ask);
		float[] whole = MKit.ReadAll(m);
		GridWindow w = new GridWindow(7, 5, 9, 8);   // straddles the four tiles
		float[] part = new float[w.Count];
		m.Read(w, part);
		for (int r = 0; r < w.Rows; r++)
		{
			for (int c = 0; c < w.Cols; c++)
			{
				Assert.Equal(whole[(w.Row0 + r) * 20 + w.Col0 + c], part[r * w.Cols + c]);
			}
		}
	}

	[Fact]
	public void AMissingTile_IsListedAndReadsAsNodata()
	{
		List<(IElevationSource, string)> q = Quad();
		q.RemoveAt(2);   // t01 (columns 0..9, rows 8..15)
		MosaicSource m = new MosaicSource(q, OverlapRule.Ask);
		Assert.Equal(new[] { (0, 8) }, m.MissingTiles(10, 8).ToArray());
		float[] z = MKit.ReadAll(m);
		Assert.Equal(MKit.NoData, z[12 * 20 + 3]);
		Assert.Equal((float)Scene(m.Info.X(13), m.Info.Y(12)), z[12 * 20 + 13]);
	}

	[Fact]
	public void TilesOnTheSameGridButOffsetBlocksStillGetTheirOwnPlace()
	{
		// two tiles of different sizes side by side, the right one two rows higher: the mosaic spans both and the lower-left corner is nodata
		MosaicSource m = new MosaicSource(new List<(IElevationSource, string)> { (SceneTile(0, 2, 6, 6), "a"), (SceneTile(6, 0, 4, 4), "b") }, OverlapRule.Ask);
		Assert.Equal(10, m.Info.Cols);
		Assert.Equal(8, m.Info.Rows);
		float[] z = MKit.ReadAll(m);
		Assert.Equal(MKit.NoData, z[0 * 10 + 0]);   // above tile a, left of tile b
		Assert.Equal(MKit.NoData, z[7 * 10 + 9]);   // below tile b
		Assert.Equal((float)Scene(m.Info.X(2), m.Info.Y(4)), z[4 * 10 + 2]);
		Assert.Equal((float)Scene(m.Info.X(8), m.Info.Y(1)), z[1 * 10 + 8]);
	}

	// ---- overlaps ---------------------------------------------------------------------------------------------------------------------

	private static MosaicSource Overlapping(OverlapRule rule, MosaicOptions opt = null)
	{
		// a covers columns 0..9, b covers columns 6..15 (4 shared columns); b is 4 m higher
		return new MosaicSource(new List<(IElevationSource, string)> { (SceneTile(0, 0, 10, 4), "a"), (SceneTile(6, 0, 10, 4, offset: 4.0), "b") }, rule, opt);
	}

	[Fact]
	public void OverlapWithNoRule_IsRefused_E120_AndNamesTheTiles()
	{
		TerraException ex = Assert.Throws<TerraException>(() => Overlapping(OverlapRule.Ask));
		Assert.Equal("E120", ex.Msg.Code);
		Assert.Contains("a and b share 4x4 nodes", ex.Msg.Evidence);
	}

	[Theory]
	[InlineData(OverlapRule.First, 0.0)]
	[InlineData(OverlapRule.Last, 4.0)]
	[InlineData(OverlapRule.Average, 2.0)]
	public void OverlapRules_PickTheDocumentedTileOrTheMean(OverlapRule rule, double offsetInOverlap)
	{
		// tiles are put in name order: a first, b last
		MosaicSource m = Overlapping(rule);
		float[] z = MKit.ReadAll(m);
		for (int c = 0; c < 16; c++)
		{
			double x = m.Info.X(c);
			double expected = Scene(x, m.Info.Y(1)) + (c >= 6 && c <= 9 ? offsetInOverlap : (c > 9 ? 4.0 : 0.0));
			Assert.Equal((float)expected, z[1 * 16 + c]);
		}
		Assert.Contains(m.Messages, msg => msg.Code == "W120" && msg.Text.Contains(rule.ToString()));
	}

	[Fact]
	public void NewestEditionAndHighestDensity_NeedTheirMetadata_E121_AndThenChooseByIt()
	{
		Assert.Equal("E121", Assert.Throws<TerraException>(() => Overlapping(OverlapRule.NewestEdition)).Msg.Code);
		Assert.Equal("E121", Assert.Throws<TerraException>(() => Overlapping(OverlapRule.HighestDensity)).Msg.Code);
		Dictionary<string, TileMeta> older_b = new Dictionary<string, TileMeta>
		{
			["a"] = new TileMeta(new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc), 9000),
			["b"] = new TileMeta(new DateTime(2020, 5, 1, 0, 0, 0, DateTimeKind.Utc), 1000),
		};
		float[] zNewest = MKit.ReadAll(Overlapping(OverlapRule.NewestEdition, new MosaicOptions { Meta = older_b }));
		float[] zDense = MKit.ReadAll(Overlapping(OverlapRule.HighestDensity, new MosaicOptions { Meta = older_b }));
		// tile a is both newer and denser: the overlap carries a's heights (offset 0), the part only b covers carries b's (offset 4)
		MosaicSource ref_ = Overlapping(OverlapRule.First);
		for (int c = 0; c < 16; c++)
		{
			double expected = Scene(ref_.Info.X(c), ref_.Info.Y(0)) + (c > 9 ? 4.0 : 0.0);
			Assert.Equal((float)expected, zNewest[c]);
			Assert.Equal((float)expected, zDense[c]);
		}
		Dictionary<string, TileMeta> newer_b = new Dictionary<string, TileMeta>
		{
			["a"] = new TileMeta(new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Utc), 100),
			["b"] = new TileMeta(new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc), 200),
		};
		float[] zB = MKit.ReadAll(Overlapping(OverlapRule.NewestEdition, new MosaicOptions { Meta = newer_b }));
		Assert.Equal((float)(Scene(ref_.Info.X(7), ref_.Info.Y(0)) + 4.0), zB[7]);
	}

	[Fact]
	public void ASeamChoice_OverridesTheGlobalRuleForThatSeamOnly()
	{
		MosaicOptions opt = new MosaicOptions { PerSeam = new Dictionary<string, OverlapRule> { [MosaicOptions.SeamKey("a", "b")] = OverlapRule.Last } };
		MosaicSource m = Overlapping(OverlapRule.First, opt);
		float[] z = MKit.ReadAll(m);
		Assert.Equal((float)(Scene(m.Info.X(7), m.Info.Y(0)) + 4.0), z[7]);
		Assert.Contains(m.Messages, msg => msg.Code == "W120" && msg.Text.Contains("per-seam choice"));
		Assert.Equal(MosaicOptions.SeamKey("a", "b"), MosaicOptions.SeamKey("b", "a"));
	}

	// ---- resampling -------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ATileOffTheGrid_IsRefusedByDefault_E205_AndResampledOnRequest_WithAWarning()
	{
		ArraySource onGrid = SceneTile(0, 0, 10, 8);
		// the second tile starts a quarter step (0.125 m) east of the first tile's lattice
		ArraySource shifted = MKit.Tile(10, 8, 0.5, MKit.X0 + 5.0 + 0.125, MKit.YTop, Scene);
		var tiles = new List<(IElevationSource, string)> { (onGrid, "a"), (shifted, "b") };
		TerraException ex = Assert.Throws<TerraException>(() => new MosaicSource(tiles, OverlapRule.Ask));
		Assert.Equal("E205", ex.Msg.Code);
		MosaicSource m = new MosaicSource(tiles, OverlapRule.First, new MosaicOptions { Resample = ResamplePolicy.Bilinear });
		Assert.Contains(m.Messages, msg => msg.Code == "W320" && msg.Text.Contains("Bilinear"));
		Assert.Single(m.Resampled);
		Assert.Equal("b", m.Resampled[0].Tile);
		// bilinear interpolation reproduces a plane: the resampled tile carries the plane's heights at the common-grid nodes it covers
		float[] z = MKit.ReadAll(m);
		int checkedNodes = 0;
		for (int c = 12; c < m.Info.Cols - 1; c++)
		{
			float v = z[3 * m.Info.Cols + c];
			if (v == MKit.NoData) continue;
			Assert.InRange(Math.Abs(v - Scene(m.Info.X(c), m.Info.Y(3))), 0.0, 1e-4);
			checkedNodes++;
		}
		Assert.True(checkedNodes >= 3, "the resampled tile covers nodes: " + checkedNodes);
	}

	[Fact]
	public void ATileOnAnotherStep_IsRefusedByDefault_AndResampledToTheFinestStepWhenAsked()
	{
		ArraySource fine = MKit.Tile(11, 11, 0.5, MKit.X0, MKit.YTop, Scene);
		ArraySource coarse = MKit.Tile(6, 6, 1.0, MKit.X0 + 5.0, MKit.YTop, Scene);   // 1 m step, same lattice corners
		var tiles = new List<(IElevationSource, string)> { (fine, "a"), (coarse, "b") };
		Assert.Equal("E205", Assert.Throws<TerraException>(() => new MosaicSource(tiles, OverlapRule.First)).Msg.Code);
		MosaicSource m = new MosaicSource(tiles, OverlapRule.First, new MosaicOptions { Resample = ResamplePolicy.Bilinear });
		Assert.Equal(0.5, m.Info.Step);
		Assert.Equal(0.5, m.Info.Dx);
		float[] z = MKit.ReadAll(m);
		// the node the coarse tile adds on the half step, e.g. x = X0 + 6.0 + 0.5 = between its nodes: interpolated on the plane
		int cols = m.Info.Cols;
		int checkedNodes = 0;
		for (int c = 11; c < cols; c++)
		{
			float v = z[2 * cols + c];
			if (v == MKit.NoData) continue;
			Assert.InRange(Math.Abs(v - Scene(m.Info.X(c), m.Info.Y(2))), 0.0, 1e-4);
			checkedNodes++;
		}
		Assert.True(checkedNodes >= 5, "the coarse tile adds nodes beyond the fine one: " + checkedNodes);
	}

	[Fact]
	public void ResamplePolicies_ReproduceALinearSurfaceAtNodesBetweenSourceNodes()
	{
		// Sample() is the interpolation kernel: a plane through nodes (i, j) -> 3 + 2 i + 5 j, sampled at fractional positions
		foreach (ResamplePolicy policy in new[] { ResamplePolicy.Bilinear, ResamplePolicy.Bicubic })
		{
			foreach ((double fc, double fr) in new[] { (1.25, 2.5), (3.5, 3.75), (2.0, 2.0), (4.9, 1.1) })
			{
				double? V(int c, int r) => 3.0 + 2.0 * c + 5.0 * r;
				double v = ResampledSource.Sample(policy, V, fc, fr, 8, 8, out bool fallback);
				Assert.InRange(Math.Abs(v - (3.0 + 2.0 * fc + 5.0 * fr)), 0.0, 1e-9);
			}
		}
		double nearest = ResampledSource.Sample(ResamplePolicy.Nearest, (c, r) => 10.0 * c + r, 2.4, 3.6, 8, 8, out _);
		Assert.Equal(10.0 * 2 + 4, nearest);
	}

	// ---- refusals and statistics -----------------------------------------------------------------------------------------------------

	[Fact]
	public void TilesInDifferentCoordinateSystemsOrHeightSystemsAreRefused_E1210_E202()
	{
		var crs = new List<(IElevationSource, string)> { (SceneTile(0, 0, 4, 4), "a"), (SceneTile(4, 0, 4, 4, crs: "EPSG:32632"), "b") };
		Assert.Equal("E1210", Assert.Throws<TerraException>(() => new MosaicSource(crs, OverlapRule.Ask)).Msg.Code);   // fix round U: it was E201, the text of a file with no coordinate system
		ArraySource v1 = MKit.Tile(4, 4, 0.5, MKit.X0, MKit.YTop, Scene, vertical: "EPSG:5714");
		ArraySource v2 = MKit.Tile(4, 4, 0.5, MKit.X0 + 2.0, MKit.YTop, Scene, vertical: "EPSG:5773");
		Assert.Equal("E202", Assert.Throws<TerraException>(() => new MosaicSource(new List<(IElevationSource, string)> { (v1, "a"), (v2, "b") }, OverlapRule.Ask)).Msg.Code);
		Assert.Throws<ArgumentException>(() => new MosaicSource(new List<(IElevationSource, string)>(), OverlapRule.Ask));
	}

	[Fact]
	public void SeamStatistics_OfAContinuousPlane_ShowTheSeamIsAsSmoothAsTheInterior()
	{
		MosaicSource m = new MosaicSource(Quad(), OverlapRule.Ask);
		IReadOnlyList<SeamStat> stats = m.SeamStats();
		Assert.Equal(4, stats.Count);   // t00|t10, t00|t01 (a tile has at most one seam per neighbour) and the two on t11
		foreach (SeamStat s in stats)
		{
			Assert.True(s.Pairs > 0);
			double step = s.Vertical ? 0.5 * 0.0625 : 0.5 * 0.125;
			Assert.Equal(step, s.SeamMeanAbs, 6);
			Assert.Equal(step, s.InteriorMeanAbs, 6);
		}
	}

	[Fact]
	public void SeamStatistics_OfAStepAcrossTheSeam_ReportTheStepSize()
	{
		MosaicSource m = new MosaicSource(new List<(IElevationSource, string)> { (SceneTile(0, 0, 10, 8), "a"), (SceneTile(10, 0, 10, 8, offset: 3.0), "b") }, OverlapRule.Ask);
		SeamStat s = Assert.Single(m.SeamStats());
		Assert.False(s.Vertical);
		Assert.Equal(0.5 * 0.125 + 3.0, s.SeamMeanAbs, 6);
	}

	[Fact]
	public void SeamBlending_RemovesTheJumpAtTheSeamAndLeavesTheRestAlone_AndSaysSo()
	{
		const double jump = 3.0;
		var tiles = new List<(IElevationSource, string)> { (SceneTile(0, 0, 10, 8), "a"), (SceneTile(10, 0, 10, 8, offset: jump), "b") };
		MosaicSource raw = new MosaicSource(tiles, OverlapRule.Ask);
		MosaicSource blended = new MosaicSource(tiles, OverlapRule.Ask, new MosaicOptions { BlendWidth = 3 });
		Assert.True(blended.IsModified);
		Assert.False(raw.IsModified);
		Assert.Equal(jump / 2, blended.MaxBlendChange, 6);
		Assert.Contains(blended.Messages, msg => msg.Code == "W352");
		float[] a = MKit.ReadAll(raw), b = MKit.ReadAll(blended);
		int cols = 20;
		// across the seam (columns 9 and 10) the blended surface has the plane's own slope again
		for (int r = 0; r < 8; r++)
		{
			double gradient = 0.5 * 0.125;
			Assert.InRange(Math.Abs((b[r * cols + 10] - b[r * cols + 9]) - gradient), 0.0, 1e-4);
			Assert.InRange(Math.Abs((a[r * cols + 10] - a[r * cols + 9]) - (gradient + jump)), 0.0, 1e-4);
			// nodes further than the blend width from the seam are untouched
			Assert.Equal(a[r * cols + 3], b[r * cols + 3]);
			Assert.Equal(a[r * cols + 16], b[r * cols + 16]);
		}
	}

	[Fact]
	public void SeamBlending_AWidthLargerThanHalfATileIsRefused_E123()
	{
		var tiles = new List<(IElevationSource, string)> { (SceneTile(0, 0, 10, 8), "a"), (SceneTile(10, 0, 10, 8), "b") };
		Assert.Equal("E123", Assert.Throws<TerraException>(() => new MosaicSource(tiles, OverlapRule.Ask, new MosaicOptions { BlendWidth = 5 })).Msg.Code);
		new MosaicSource(tiles, OverlapRule.Ask, new MosaicOptions { BlendWidth = 4 });
	}

	[Fact]
	public void NodataInATile_StaysNodataInTheMosaic_AndAnOverlappingTileCanFillIt()
	{
		ArraySource holed = MKit.Tile(10, 4, 0.5, MKit.X0, MKit.YTop, Scene, hole: (c, r) => c == 8 && r == 1);
		ArraySource full = SceneTile(6, 0, 10, 4);
		MosaicSource m = new MosaicSource(new List<(IElevationSource, string)> { (holed, "a"), (full, "b") }, OverlapRule.First);
		float[] z = MKit.ReadAll(m);
		Assert.Equal((float)Scene(m.Info.X(8), m.Info.Y(1)), z[1 * 16 + 8]);   // a has nodata there, b supplies the value
		MosaicSource alone = new MosaicSource(new List<(IElevationSource, string)> { (holed, "a") }, OverlapRule.First);
		Assert.Equal(MKit.NoData, MKit.ReadAll(alone)[1 * 10 + 8]);
	}

	[Fact]
	public void TileMetadata_IsReadFromTheSidecarInTheDocumentedDateFormats()
	{
		TileMeta m = TileMeta.From(new Dictionary<string, string> { ["Edition date"] = "2023-03-09", ["Number of points"] = " 123456 " });
		Assert.Equal(new DateTime(2023, 3, 9, 0, 0, 0, DateTimeKind.Utc), m.Edition.Value.ToUniversalTime());
		Assert.Equal(123456L, m.Points);
		Assert.Equal(new DateTime(2021, 12, 31).Date, TileMeta.From(new Dictionary<string, string> { ["edition"] = "31/12/2021" }).Edition.Value.Date);
		Assert.Equal(new DateTime(2020, 2, 3).Date, TileMeta.From(new Dictionary<string, string> { ["edition"] = "20200203" }).Edition.Value.Date);
		TileMeta none = TileMeta.From(new Dictionary<string, string> { ["edition"] = "not a date", ["points"] = "many" });
		Assert.Null(none.Edition);
		Assert.Null(none.Points);
	}

	[Fact]
	public void OverlapRuleNames_ParseAndAnUnknownNameIsRefused()
	{
		Assert.Equal(OverlapRule.Average, OverlapRules.Require("average"));
		Assert.Equal(OverlapRule.NewestEdition, OverlapRules.Parse("NewestEdition"));
		Assert.Null(OverlapRules.Parse("fastest"));
		Assert.ThrowsAny<Exception>(() => OverlapRules.Require("fastest"));
	}
}
