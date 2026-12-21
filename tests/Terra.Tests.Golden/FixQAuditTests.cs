using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>
/// Fix round Q, finding 4: audit A-08 names a strip of missing nodes between two data tiles (a one-node gap included), A-10 judges a seam whatever the number of sample pairs
/// (every pair is used; with fewer than 2,000 the limits are widened by the square root of the shortfall), and tiles in different coordinate systems are refused with E1210
/// whose text says so (before: E201, "No coordinate system found in the file").
/// </summary>
public class FixQAuditTests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private static double Plane(double x, double y) => 100 + 0.125 * (x - GoldenKit.X0) - 0.0625 * (y - GoldenKit.YTop);

	private static string[] AuditOf(params string[] files)
	{
		Job job = TerraApi.NewJob();
		foreach (string f in files)
		{
			TerraApi.AddSource(job, f);
		}
		return TerraApi.Audit(job);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(5)]
	public void AnEastWestGapOfSeveralNodesIsNamedWithItsSizeAndTheSeamCheckSaysThereIsNoSeam(int gapNodes)
	{
		string a = _kit.Tif("A" + gapNodes, GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		int bStart = 61 + gapNodes;
		string b = _kit.Tif("B" + gapNodes, GoldenKit.Tile(101 - bStart, 101, 0.5, GoldenKit.X0 + bStart * 0.5, GoldenKit.YTop, Plane));
		string[] audit = AuditOf(a, b);
		string expected = gapNodes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " node(s) (" + (gapNodes * 0.5).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m) missing between the two tiles, east-west, along 101 nodes";
		Assert.Contains(audit, l => l.StartsWith("A-08 WARN", StringComparison.Ordinal) && l.Contains("Gap between tiles A" + gapNodes + ".tif | B" + gapNodes + ".tif") && l.Contains(expected));
		Assert.Contains(audit, l => l.StartsWith("A-10 WARN", StringComparison.Ordinal) && l.Contains("no adjacent tiles; 1 pair(s) of tiles are cut apart by a gap of a few nodes (see A-08)"));
	}

	[Fact]
	public void ANorthSouthGapIsNamedToo()
	{
		string north = _kit.Tif("N", GoldenKit.Tile(101, 51, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		// 51 rows (0..50), then a missing row 51, the south tile starts at row 52
		string south = _kit.Tif("S", GoldenKit.Tile(101, 49, 0.5, GoldenKit.X0, GoldenKit.YTop - 52 * 0.5, Plane));
		string[] audit = AuditOf(north, south);
		Assert.Contains(audit, l => l.StartsWith("A-08 WARN", StringComparison.Ordinal) && l.Contains("1 node(s) (0.5 m) missing between the two tiles, north-south, along 101 nodes"));
	}

	[Fact]
	public void TilesThatTouchOrOverlapOrAreAWholeTileApartAreNotGaps()
	{
		string a = _kit.Tif("T1", GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		string touching = _kit.Tif("T2", GoldenKit.Tile(40, 101, 0.5, GoldenKit.X0 + 61 * 0.5, GoldenKit.YTop, Plane));
		Assert.DoesNotContain(AuditOf(a, touching), l => l.Contains("Gap between tiles"));
		string overlapping = _kit.Tif("T3", GoldenKit.Tile(41, 101, 0.5, GoldenKit.X0 + 60 * 0.5, GoldenKit.YTop, Plane));
		Assert.DoesNotContain(AuditOf(a, overlapping), l => l.Contains("Gap between tiles"));
		// a gap as wide as the smaller tile is a missing tile, which the tile names are for
		string far = _kit.Tif("T4", GoldenKit.Tile(20, 101, 0.5, GoldenKit.X0 + 90 * 0.5, GoldenKit.YTop, Plane));
		Assert.DoesNotContain(AuditOf(a, far), l => l.Contains("Gap between tiles"));
		// a tile in the gap hides it
		string c1 = _kit.Tif("T5a", GoldenKit.Tile(20, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		string c2 = _kit.Tif("T5b", GoldenKit.Tile(20, 101, 0.5, GoldenKit.X0 + 21 * 0.5, GoldenKit.YTop, Plane));
		string c3 = _kit.Tif("T5c", GoldenKit.Tile(20, 101, 0.5, GoldenKit.X0 + 42 * 0.5, GoldenKit.YTop, Plane));
		string[] audit = AuditOf(c1, c2, c3);
		Assert.DoesNotContain(audit, l => l.Contains("Gap between tiles T5a.tif | T5c.tif"));
	}

	[Fact]
	public void TheGapMessageW1212ExistsInBothLanguages()
	{
		Msg m = PolicyMessages.W1212("A", "B", 1, 0.5);
		Assert.Equal("W1212", m.Code);
		Assert.Equal(Severity.Warn, m.Severity);
		Assert.Contains("A and B", m.Text);
		Assert.Contains("laissent un trou", Localization.Table("fr")["msg.W1212.text"]);
		Assert.Contains("gap", Localization.Table("en")["msg.W1212.text"]);
	}

	[Theory]
	[InlineData(101, 3.0)]
	[InlineData(40, 3.0)]
	[InlineData(12, 3.0)]
	[InlineData(101, 0.7)]
	public void AJumpAtTheSeamIsFlaggedWhateverTheNumberOfSamplePairs(int rows, double jump)
	{
		string a = _kit.Tif("JA" + rows + "_" + jump, GoldenKit.Tile(61, rows, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		string b = _kit.Tif("JB" + rows + "_" + jump, GoldenKit.Tile(40, rows, 0.5, GoldenKit.X0 + 61 * 0.5, GoldenKit.YTop, (x, y) => Plane(x, y) + jump));
		string[] audit = AuditOf(a, b);
		Assert.Contains(audit, l => l.StartsWith("A-10 WARN", StringComparison.Ordinal) && l.Contains("Seam outlier") && l.Contains("over " + rows + " pairs"));
		// and the build is refused: AC-3 (seamless joins) fails on the tiles of the jump
		using PipelineResult r = GoldenKit.Build(new[] { a, b }, new[] { GoldenKit.X0 + 5, GoldenKit.YTop - (rows - 1) * 0.5 + 1, GoldenKit.X0 + 45, GoldenKit.YTop - 1 }, "Surface.Mode=ExactGrid;Solid.Enabled=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0;OverlapRule=First");
		Assert.False(r.Audit.SeamRatioOk);
		Assert.Equal("FAIL", GoldenKit.Status(GoldenKit.Verification(r), "AC-3"));
	}

	[Theory]
	[InlineData(101)]
	[InlineData(40)]
	[InlineData(12)]
	public void ASmoothShortSeamIsNotFlagged(int rows)
	{
		string a = _kit.Tif("CA" + rows, GoldenKit.Tile(61, rows, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		string b = _kit.Tif("CB" + rows, GoldenKit.Tile(40, rows, 0.5, GoldenKit.X0 + 61 * 0.5, GoldenKit.YTop, Plane));
		string[] audit = AuditOf(a, b);
		Assert.DoesNotContain(audit, l => l.StartsWith("A-10 WARN", StringComparison.Ordinal));
		Assert.Contains(audit, l => l.StartsWith("A-10 PASS", StringComparison.Ordinal));
	}

	[Fact]
	public void TilesInDifferentCoordinateSystemsAreRefusedWithE1210AndTheTextNamesBothAndSaysWhatToDo()
	{
		string a = _kit.Tif("ZA", GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane, crs: "EPSG:32631"));
		string b = _kit.Tif("ZB", GoldenKit.Tile(40, 101, 0.5, GoldenKit.X0 + 61 * 0.5, GoldenKit.YTop, Plane, crs: "EPSG:32632"));
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, a);
		TerraApi.AddSource(job, b);
		AuditReport report;
		(IElevationSource _, AuditReport audit, List<IDisposable> handles) = PipelineRunner.Prepare(job);
		report = audit;
		foreach (IDisposable h in handles)
		{
			h.Dispose();
		}
		AuditItem item = report.Items.First(i => i.Id == "A-02" && i.Status == "BLOCK");
		Assert.NotNull(item.Message);
		Assert.Equal("E1210", item.Message.Code);
		Assert.Equal("The tiles use different coordinate systems: EPSG:32631 and EPSG:32632; reproject them to one system.", item.Message.Text);
		Assert.Contains("Reproject the tiles to one coordinate system", item.Message.Fix);
		Assert.DoesNotContain("No coordinate system found", item.Message.Text);
		string code = GoldenKit.Code(() => GoldenKit.Build(new[] { a, b }, new[] { GoldenKit.X0 + 5, GoldenKit.YTop - 45, GoldenKit.X0 + 45, GoldenKit.YTop - 5 }, GoldenKit.Exact).Dispose());
		Assert.Equal("E1210", code);
		// three systems: the list form
		string c = _kit.Tif("ZC", GoldenKit.Tile(20, 101, 0.5, GoldenKit.X0 + 101 * 0.5, GoldenKit.YTop, Plane, crs: "EPSG:32633"));
		Job job3 = TerraApi.NewJob();
		TerraApi.AddSource(job3, a);
		TerraApi.AddSource(job3, b);
		TerraApi.AddSource(job3, c);
		(IElevationSource _, AuditReport audit3, List<IDisposable> handles3) = PipelineRunner.Prepare(job3);
		foreach (IDisposable h in handles3)
		{
			h.Dispose();
		}
		AuditItem item3 = audit3.Items.First(i => i.Id == "A-02" && i.Status == "BLOCK");
		Assert.Equal("The tiles use 3 different coordinate systems: EPSG:32631, EPSG:32632, EPSG:32633; reproject them to one system.", item3.Message.Text);
		// the French catalogue has both texts
		Assert.Contains("systèmes de coordonnées différents : {0} et {1} ; reprojetez-les dans un seul système", Localization.Table("fr")["msg.E1210.text"]);
		Assert.Contains("{0} systèmes de coordonnées différents : {1}", Localization.Table("fr")["msg.E1210.text#2"]);
	}
}
