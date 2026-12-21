using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>GD9 (PixelIsPoint and PixelIsArea twins offset by half a pixel) and GD10 (tiles with one-node overlap and one-node gap).</summary>
public class Gd9Gd10Tests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	private static double Plane(double x, double y) => 100 + 0.125 * (x - GoldenKit.X0) - 0.0625 * (y - GoldenKit.YTop);

	// ---- GD9 ------------------------------------------------------------------------------------------------------------------------------

	/// <summary>The three georeferencing facts of a classic little-endian GeoTIFF, read straight from its bytes: the tie point, the pixel scale and the raster-type key.</summary>
	private static (double[] tie, double[] scale, int rasterType, long keyValueOffset) Tags(string path)
	{
		byte[] b = File.ReadAllBytes(path);
		Assert.Equal((byte)'I', b[0]);
		Assert.Equal(42, BitConverter.ToUInt16(b, 2));
		int ifd = (int)BitConverter.ToUInt32(b, 4);
		int n = BitConverter.ToUInt16(b, ifd);
		double[] tie = null, scale = null;
		int[] keys = null;
		long keyOffset = -1;
		for (int i = 0; i < n; i++)
		{
			int e = ifd + 2 + 12 * i;
			int tag = BitConverter.ToUInt16(b, e), type = BitConverter.ToUInt16(b, e + 2);
			int count = (int)BitConverter.ToUInt32(b, e + 4);
			long off = BitConverter.ToUInt32(b, e + 8);
			if (tag == 33922 || tag == 33550)   // ModelTiepoint, ModelPixelScale: doubles stored away from the entry
			{
				Assert.Equal(12, type);
				double[] d = Enumerable.Range(0, count).Select(k => BitConverter.ToDouble(b, (int)off + 8 * k)).ToArray();
				if (tag == 33922) tie = d; else scale = d;
			}
			else if (tag == 34735)   // GeoKeyDirectory: shorts
			{
				keys = Enumerable.Range(0, count).Select(k => (int)BitConverter.ToUInt16(b, (int)off + 2 * k)).ToArray();
				keyOffset = off;
			}
		}
		Assert.NotNull(tie);
		Assert.NotNull(scale);
		Assert.NotNull(keys);
		int raster = -1;
		long valueOffset = -1;
		for (int k = 0; k < keys[3]; k++)
		{
			int baseIdx = 4 + 4 * k;
			if (keys[baseIdx] == 1025) { raster = keys[baseIdx + 3]; valueOffset = keyOffset + 2 * (baseIdx + 3); }   // GTRasterTypeGeoKey
		}
		return (tie, scale, raster, valueOffset);
	}

	[Fact]
	public void TheTwins_DifferByHalfAPixelInTheirTiePoint_AndByTheRasterTypeKey_ButDescribeTheSameNodes()
	{
		ArraySource src = GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane);
		string area = _kit.Tif("area", src, pixelIsArea: true), point = _kit.Tif("point", src, pixelIsArea: false);
		var ta = Tags(area);
		var tp = Tags(point);
		Assert.Equal(1, ta.rasterType);   // PixelIsArea
		Assert.Equal(2, tp.rasterType);   // PixelIsPoint
		Assert.Equal(new[] { 0.5, 0.5, 0.0 }, ta.scale);
		Assert.Equal(ta.scale, tp.scale);
		// the area file's tie point is the outer corner of its first pixel, the point file's is the node itself: half a pixel apart in x and in y
		Assert.Equal(tp.tie[3] - 0.25, ta.tie[3], 9);
		Assert.Equal(tp.tie[4] + 0.25, ta.tie[4], 9);
		using GeoTiffSource a = new GeoTiffSource(area);
		using GeoTiffSource p = new GeoTiffSource(point);
		Assert.Equal(src.Info, a.Info);
		Assert.Equal(src.Info, p.Info);
		Assert.Equal(MKit.ReadAll(src), MKit.ReadAll(a));
		Assert.Equal(MKit.ReadAll(src), MKit.ReadAll(p));
	}

	[Fact]
	public void TheRasterTypeKeyAloneDecidesTheNodePositions_FlippingItMovesTheModelByExactlyHalfAPixel()
	{
		ArraySource src = GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane);
		string area = _kit.Tif("area2", src, pixelIsArea: true);
		var t = Tags(area);
		byte[] bytes = File.ReadAllBytes(area);
		bytes[t.keyValueOffset] = 2;   // declare the same file PixelIsPoint
		string flipped = Path.Combine(_kit.Dir, "flipped.tif");
		File.WriteAllBytes(flipped, bytes);
		using GeoTiffSource f = new GeoTiffSource(flipped);
		Assert.Equal(src.Info.X0 - 0.25, f.Info.X0, 9);   // the tie point is now a node instead of a corner: the grid moves a quarter metre (half a pixel)
		Assert.Equal(src.Info.Y0 + 0.25, f.Info.Y0, 9);
		Assert.Equal(src.Info.Cols, f.Info.Cols);
		// the audit says which type it read, for both twins
		Job ja = TerraApi.NewJob(); TerraApi.AddSource(ja, area);
		Job jf = TerraApi.NewJob(); TerraApi.AddSource(jf, flipped);
		Assert.Contains(TerraApi.Audit(ja), l => l.StartsWith("A-06 PASS", StringComparison.Ordinal) && l.Contains("PixelIsArea handled explicitly"));
		Assert.Contains(TerraApi.Audit(jf), l => l.StartsWith("A-06 PASS", StringComparison.Ordinal) && l.Contains("PixelIsPoint handled explicitly"));
	}

	[Fact]
	public void BuildingFromEitherTwin_GivesTheSameModel_ToTheBit()
	{
		ArraySource src = GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane);
		string area = _kit.Tif("a", src, true), point = _kit.Tif("b", src, false);
		double[] rect = { GoldenKit.X0 + 5, GoldenKit.YTop - 45, GoldenKit.X0 + 45, GoldenKit.YTop - 5 };
		using PipelineResult ra = GoldenKit.Build(new[] { area }, rect, GoldenKit.Exact);
		using PipelineResult rp = GoldenKit.Build(new[] { point }, rect, GoldenKit.Exact);
		GoldenKit.AssertAccepted(ra, 0.0, "area twin");
		GoldenKit.AssertAccepted(rp, 0.0, "point twin");
		Assert.Equal(GoldenKit.Verification(ra).GeometryHash, GoldenKit.Verification(rp).GeometryHash);
	}

	[Fact]
	public void TwoTilesOfDifferentRasterType_LieOnOneGrid_AndMakeASeamlessMosaic()
	{
		string left = _kit.Tif("L", GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane), pixelIsArea: true);
		string right = _kit.Tif("R", GoldenKit.Tile(40, 101, 0.5, GoldenKit.X0 + 61 * 0.5, GoldenKit.YTop, Plane), pixelIsArea: false);   // adjacent: no shared node
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, left);
		TerraApi.AddSource(job, right);
		string[] audit = TerraApi.Audit(job);
		Assert.Contains(audit, l => l.StartsWith("A-07 PASS", StringComparison.Ordinal) && l.Contains("max residual 0.0E+000 steps"));
		Assert.Contains(audit, l => l.StartsWith("A-09 PASS", StringComparison.Ordinal));
		using PipelineResult r = GoldenKit.Build(new[] { left, right }, new[] { GoldenKit.X0 + 5, GoldenKit.YTop - 45, GoldenKit.X0 + 45, GoldenKit.YTop - 5 }, GoldenKit.Exact);
		GoldenKit.AssertAccepted(r, 0.0, "mixed raster types");
	}

	// ---- GD10 -----------------------------------------------------------------------------------------------------------------------------

	private static readonly double[] Rect = { GoldenKit.X0 + 5, GoldenKit.YTop - 45, GoldenKit.X0 + 45, GoldenKit.YTop - 5 };

	private string Tiles(out string a, out string b, int overlapNodes, int gapNodes, double jump = 0.0, string tag = "")
	{
		// A has columns 0..60 (61 nodes); B starts at column 61 - overlapNodes + gapNodes
		int bStart = 61 - overlapNodes + gapNodes;
		a = _kit.Tif("A" + tag, GoldenKit.Tile(61, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		b = _kit.Tif("B" + tag, GoldenKit.Tile(101 - bStart, 101, 0.5, GoldenKit.X0 + bStart * 0.5, GoldenKit.YTop, (x, y) => Plane(x, y) + jump));
		return bStart.ToString();
	}

	[Fact]
	public void AOneNodeOverlap_IsAskedAbout_E120_AndAnyChosenRuleGivesTheSameModelAsOneTile()
	{
		Tiles(out string a, out string b, overlapNodes: 1, gapNodes: 0);
		TerraException ex = Assert.Throws<TerraException>(() => GoldenKit.Build(new[] { a, b }, Rect, GoldenKit.Exact));
		Assert.Equal("E120", ex.Msg.Code);
		Assert.Contains("share 1x101 nodes", ex.Msg.Evidence);
		string whole = _kit.Tif("whole", GoldenKit.Tile(101, 101, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane));
		using PipelineResult one = GoldenKit.Build(new[] { whole }, Rect, GoldenKit.Exact + ";OverlapRule=First");
		string hash = GoldenKit.Verification(one).GeometryHash;
		foreach (string rule in new[] { "First", "Last", "Average" })
		{
			using PipelineResult r = GoldenKit.Build(new[] { a, b }, Rect, GoldenKit.Exact + ";OverlapRule=" + rule);
			GoldenKit.AssertAccepted(r, 0.0, "overlap " + rule);
			Assert.Equal(hash, GoldenKit.Verification(r).GeometryHash);   // the shared nodes carry the same values: the model is the same bytes as the one-tile model
			Assert.Contains(r.Messages, m => m.Code == "W120" && m.Text.Contains(rule));
		}
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, a);
		TerraApi.AddSource(job, b);
		Assert.Contains(TerraApi.Audit(job), l => l.StartsWith("A-09 WARN", StringComparison.Ordinal) && l.Contains("101 nodes covered by more than one tile"));
	}

	[Fact]
	public void AOneNodeGap_IsNeverBridged_TheSolidIsRefused_AndASurfaceBuildKeepsTheVoidAndCountsIt()
	{
		Tiles(out string a, out string b, overlapNodes: 0, gapNodes: 1);   // A ends at column 60, B starts at column 62: column 61 is missing
		Job gapJob = TerraApi.NewJob();
		TerraApi.AddSource(gapJob, a);
		TerraApi.AddSource(gapJob, b);
		string[] gapAudit = TerraApi.Audit(gapJob);
		Assert.Contains(gapAudit, l => l.StartsWith("A-08 WARN", StringComparison.Ordinal) && l.Contains("Gap between tiles") && l.Contains("1 node(s) (0.5 m) missing between the two tiles, east-west"));   // fix round Q: the audit names it
		Assert.Equal("E401", GoldenKit.Code(() => GoldenKit.Build(new[] { a, b }, Rect, GoldenKit.Exact + ";OverlapRule=First").Dispose()));
		using PipelineResult r = GoldenKit.Build(new[] { a, b }, Rect, "Surface.Mode=ExactGrid;Solid.Enabled=false;AcknowledgeAllWarnings=true;Style.ContourInterval=0;OverlapRule=First");
		VerificationReport v = GoldenKit.Verification(r);
		Assert.True(v.Verified, GoldenKit.Why(v));
		Assert.Equal("PASS", GoldenKit.Status(v, "AC-4"));
		Assert.Equal(0, v.Nodes.NodataInvented);
		// the AOI rows 5..45 m = 81 node rows cross the missing column: those nodes are counted as nodata, and the cells either side of the column are not built
		Assert.Equal(81, v.Nodes.NodataNodes);
		Assert.Equal(2 * (80 * 80 - 2 * 80), r.Parts[0].Triangles.Length / 3);   // 80 x 80 cells, the two cell columns that touch the missing node column are lost
		// filling it closes the model, and says so
		using PipelineResult filled = GoldenKit.Build(new[] { a, b }, Rect, GoldenKit.Exact + ";OverlapRule=First;Surface.Nodata=Idw;Surface.MaxFillDistance=5");
		GoldenKit.AssertAccepted(filled, 0.0, "gap filled");
		Assert.Equal(81, GoldenKit.Verification(filled).Nodes.NodataNodes);
	}

	[Fact]
	public void AbuttingTiles_HaveASeamSpacingEqualToTheGridStep_AndAJumpAtTheSeamIsReported()
	{
		Tiles(out string a, out string b, overlapNodes: 0, gapNodes: 0);
		Job clean = TerraApi.NewJob();
		TerraApi.AddSource(clean, a);
		TerraApi.AddSource(clean, b);
		Assert.Contains(TerraApi.Audit(clean), l => l.StartsWith("A-09 PASS", StringComparison.Ordinal));
		string[] cleanAudit = TerraApi.Audit(clean);
		string seam = cleanAudit.First(l => l.StartsWith("A-10", StringComparison.Ordinal));
		Assert.Contains("seam spacing = grid step exactly", seam);
		Assert.DoesNotContain("A-10 WARN", string.Join("\n", cleanAudit));
		using PipelineResult ok = GoldenKit.Build(new[] { a, b }, Rect, GoldenKit.Exact);
		GoldenKit.AssertAccepted(ok, 0.0, "abutting tiles");
		Assert.Equal("PASS", GoldenKit.Status(GoldenKit.Verification(ok), "AC-3"));   // seamless joins: the seam is as smooth as the interior
		// the same tiles with the right-hand one 3 m higher: a cliff at the seam. With only 101 sample pairs it used to be shown and not judged (fix round Q: every pair is used and the limits are widened for the few pairs, so the cliff is flagged)
		Tiles(out string a2, out string b2, overlapNodes: 0, gapNodes: 0, jump: 3.0, tag: "_jump");
		Job jumped = TerraApi.NewJob();
		TerraApi.AddSource(jumped, a2);
		TerraApi.AddSource(jumped, b2);
		string few = TerraApi.Audit(jumped).First(l => l.StartsWith("A-10", StringComparison.Ordinal));
		Assert.StartsWith("A-10 WARN", few);
		Assert.Contains("seam 3.0625 m vs interior 0.0625 m over 101 pairs", few);   // seam |dz| = step slope 0.0625 + the 3 m jump, against 0.0625 inside the tiles
		// with 2,001 sample pairs along the seam (the size of a real tile edge) the ratio limits are those of the options and the jump is flagged
		ArraySource tallA = GoldenKit.Tile(21, 2001, 0.5, GoldenKit.X0, GoldenKit.YTop, Plane), tallB = GoldenKit.Tile(20, 2001, 0.5, GoldenKit.X0 + 21 * 0.5, GoldenKit.YTop, (x, y) => Plane(x, y) + 3.0);
		Job tall = TerraApi.NewJob();
		TerraApi.AddSource(tall, _kit.Tif("tallA", tallA));
		TerraApi.AddSource(tall, _kit.Tif("tallB", tallB));
		string many = TerraApi.Audit(tall).First(l => l.StartsWith("A-10", StringComparison.Ordinal));
		Assert.DoesNotContain("few samples", many);
		Assert.False(many.StartsWith("A-10 PASS", StringComparison.Ordinal), many);
		ArraySource cleanB = GoldenKit.Tile(20, 2001, 0.5, GoldenKit.X0 + 21 * 0.5, GoldenKit.YTop, Plane);
		Job tallClean = TerraApi.NewJob();
		TerraApi.AddSource(tallClean, _kit.Tif("tallA2", tallA));
		TerraApi.AddSource(tallClean, _kit.Tif("tallB2", cleanB));
		string fine = TerraApi.Audit(tallClean).First(l => l.StartsWith("A-10", StringComparison.Ordinal));
		Assert.StartsWith("A-10 PASS", fine);
		Assert.DoesNotContain("few samples", fine);
	}
}
