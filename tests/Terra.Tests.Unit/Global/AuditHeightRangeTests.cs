using System.Collections.Generic;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// The wizard's colour ramp editor asks the audit for the height range of the data (TerrainWizard.DataHeightRange used `_r.Audit?.Tiles.Where(...)` on the recovered code, which
/// a decompiler had put together from a null-conditional chain: it must give null, not an exception, for every shape of audit). The logic is a headless helper now.
/// </summary>
public class AuditHeightRangeTests
{
	private static TileInfo Tile(string name, float min, float max, long valid = 100, Msg error = null, bool noStats = false)
	{
		GridInfo grid = new GridInfo(0, 100, 1, -1, 10, 10, -9999f, "EPSG:32631", "");
		TileStats stats = noStats ? null : new TileStats(valid, 0, 0, min, max, (min + max) / 2.0, null, 0, 0);
		return new TileInfo(name, name, grid, null, null, null, "00", 1, stats, error);
	}

	private static AuditReport Report(params TileInfo[] tiles) => new AuditReport(new List<AuditItem>(), tiles, null, null, true, "");

	[Fact]
	public void NoAuditGivesNoRange()
	{
		Assert.Null(AuditHeightRange.Of(null));
	}

	[Fact]
	public void AnAuditWithoutTilesOrWithANullTileListGivesNoRange()
	{
		Assert.Null(AuditHeightRange.Of(Report()));
		AuditReport broken = new AuditReport(new List<AuditItem>(), null, null, null, true, "");
		Assert.Null(AuditHeightRange.Of(broken));
	}

	[Fact]
	public void TheRangeIsTheLowestAndHighestHeightOfTheLoadedTiles()
	{
		(double, double)? r = AuditHeightRange.Of(Report(Tile("a", 120.5f, 180f), Tile("b", 95.25f, 140f), Tile("c", 130f, 210.75f)));
		Assert.Equal((95.25, 210.75), r.Value);
	}

	[Fact]
	public void TilesThatFailedOrHaveNoStatisticsAreLeftOut()
	{
		Msg error = new Msg("E201", Severity.Block, "bad", "", "");
		(double, double)? r = AuditHeightRange.Of(Report(Tile("a", 300f, 320f), Tile("bad", 0f, 9000f, error: error), Tile("none", 0f, 0f, noStats: true)));
		Assert.Equal((300.0, 320.0), r.Value);
		Assert.Null(AuditHeightRange.Of(Report(Tile("bad", 0f, 9000f, error: error), Tile("none", 0f, 0f, noStats: true))));
	}

	[Fact]
	public void ATileWithNoValidNodeDoesNotPullTheRangeDownToZero()
	{
		// the statistics of a tile that is all no-data are zeros: the recovered code took them for heights (a range of 0 to 600 m for a site at 500 to 600 m)
		(double, double)? r = AuditHeightRange.Of(Report(Tile("a", 500f, 600f), Tile("empty", 0f, 0f, valid: 0)));
		Assert.Equal((500.0, 600.0), r.Value);
		Assert.Null(AuditHeightRange.Of(Report(Tile("empty", 0f, 0f, valid: 0))));
	}

	[Fact]
	public void NonFiniteStatisticsAreIgnored()
	{
		(double, double)? r = AuditHeightRange.Of(Report(Tile("nan", float.NaN, float.NaN), Tile("inf", float.NegativeInfinity, float.PositiveInfinity), Tile("a", -3.5f, 12f)));
		Assert.Equal((-3.5, 12.0), r.Value);
	}

	[Fact]
	public void NegativeHeightsBelowSeaLevelAreKept()
	{
		(double, double)? r = AuditHeightRange.Of(Report(Tile("polder", -6.75f, -0.25f), Tile("dyke", -1f, 7.5f)));
		Assert.Equal((-6.75, 7.5), r.Value);
	}
}
