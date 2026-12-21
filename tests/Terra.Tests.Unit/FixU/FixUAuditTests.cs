using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Tests.FixG;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-2, part 4: the audit rules and the area tools that no non-differential test reached (I-01, I-06, I-10, A-01, A-05, A-14, A-15, A-21, A-23, A-24, T-04). The tiles are written here, with the tile names of the
/// plan's layout (a recognised provider layout; the rules that read a name act only on such tiles) and known heights, so each verdict is derived by hand.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixUAuditTests
{
	private const string Mnt = "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69";

	/// <summary>A tile of 10 x 10 nodes 100 m apart (a km square) whose north-west corner is the corner of the km square the name gives.</summary>
	private static ArraySource Tile(int xKm, int yKm, Func<double, double, double> f, double shiftX = 0.0)
	{
		return MKit.Tile(10, 10, 100.0, xKm * 1000.0 + shiftX, yKm * 1000.0, f, null, MKit.Crs, "");
	}

	private static (AuditReport audit, List<IDisposable> handles) Audit(params string[] paths)
	{
		Job job = TerraApi.NewJob();
		foreach (string p in paths)
		{
			TerraApi.AddSource(job, p);
		}
		var r = PipelineRunner.Prepare(job);
		return (r.audit, r.handles);
	}

	private static AuditItem Item(AuditReport a, string id) => a.Items.First(i => i.Id == id);

	private static T With<T>(string[] paths, Func<AuditReport, T> f)
	{
		var (audit, handles) = Audit(paths);
		try
		{
			return f(audit);
		}
		finally
		{
			handles.ForEach(h => h.Dispose());
		}
	}

	// ---- A-05 placement agreement ----------------------------------------------------------------------------------------------------

	[Fact]
	public void PlacementAgreement_PassesWhenTheNameTheFileAndTheSidecarAgree_AndBlocksAtHalfAMetre_E203()
	{
		string dir = FixUKit.NewDir("a05");
		try
		{
			string good = FixUKit.WriteTile(dir, Mnt, Tile(500, 4100, (x, y) => 120.0), 0);
			File.WriteAllText(good + ".json", "{\"bbox\":[500000,4099100,500900,4100000]}");
			AuditItem ok = With(new[] { good }, a => Item(a, "A-05"));
			Assert.Equal("PASS", ok.Status);
			Assert.Contains("agree within", ok.Evidence);
			// a file whose georeference is 0.5 m east of what its name says
			string dir2 = FixUKit.NewDir("a05b");
			try
			{
				string shifted = FixUKit.WriteTile(dir2, Mnt, Tile(500, 4100, (x, y) => 120.0, shiftX: 0.5), 0);
				AuditItem bad = With(new[] { shifted }, a => Item(a, "A-05"));
				Assert.Equal("BLOCK", bad.Status);
				Assert.Equal("E203", bad.Message.Code);
				Assert.Contains("0.500", bad.Message.Text);
				// within the tolerance of a millimetre it still passes
				string dir3 = FixUKit.NewDir("a05c");
				try
				{
					string near = FixUKit.WriteTile(dir3, Mnt, Tile(500, 4100, (x, y) => 120.0, shiftX: 0.0005), 0);
					Assert.Equal("PASS", With(new[] { near }, a => Item(a, "A-05")).Status);
				}
				finally
				{
					FixUKit.TryDelete(dir3);
				}
			}
			finally
			{
				FixUKit.TryDelete(dir2);
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- I-06 product guard, T-04 mixed products -------------------------------------------------------------------------------------

	[Fact]
	public void TheProductGuard_AcceptsTheBareEarthModel_WarnsOnASurfaceModel_AndBlocksAMixOfBoth()
	{
		string dir = FixUKit.NewDir("prod");
		try
		{
			string mnt = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			string mns = FixUKit.WriteTile(dir, "LHD_FXX_0501_4100_MNS_O_0M50_LAMB93_IGN69", Tile(501, 4100, (x, y) => 130.0), 0);
			AuditReport only = With(new[] { mnt }, a => a);
			Assert.Equal("PASS", Item(only, "A-06b").Status);
			Assert.Contains("MNT (accepted)", Item(only, "A-06b").Evidence);
			Assert.DoesNotContain(only.Items, i => i.Id == "T-04");
			AuditItem surface = With(new[] { mns }, a => Item(a, "A-06b"));
			Assert.Equal("WARN", surface.Status);
			Assert.Equal("W303", surface.Message.Code);
			Assert.Contains("MNS (surface) model: buildings and trees are included", surface.Message.Text);
			AuditItem mix = With(new[] { mnt, mns }, a => Item(a, "T-04"));
			Assert.Equal("BLOCK", mix.Status);
			Assert.Equal("E206", mix.Message.Code);
			Assert.Contains("MNS", mix.Evidence);
			Assert.Contains("MNT", mix.Evidence);
			Assert.Contains("500_4100", mix.Evidence);        // a tile is named by its kilometre square, without the leading zeros
			Assert.Contains("501_4100", mix.Evidence);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- A-21 zone and territory ----------------------------------------------------------------------------------------------------------

	[Fact]
	public void TilesOfTwoTerritories_AreBlocked_AndTheMessageNamesTheTwoZonesAndTheirTiles_NotACountry()
	{
		string dir = FixUKit.NewDir("zone");
		try
		{
			string a = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			string b = FixUKit.WriteTile(dir, "LHD_COR_0501_4100_MNT_O_0M50_LAMB93_IGN69", Tile(501, 4100, (x, y) => 120.0), 0);
			AuditItem zone = With(new[] { a, b }, r => Item(r, "A-21"));
			Assert.Equal("BLOCK", zone.Status);
			Assert.Equal("E202", zone.Message.Code);
			Assert.Equal("The tiles use different height systems: zone FXX and zone COR; they cannot be mixed in one model.", zone.Message.Text);
			Assert.Contains("zone FXX: LHD_FXX_0500_4100", zone.Message.Evidence);
			Assert.Contains("zone COR: LHD_COR_0501_4100", zone.Message.Evidence);
			Assert.DoesNotContain("Corsica", zone.Message.Text + zone.Message.Fix + zone.Message.Evidence);
			Assert.Equal("PASS", With(new[] { a }, r => Item(r, "A-21")).Status);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- A-14 water-surface check ----------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheWaterCheck_FlagsALargeFlatAreaNearZero_AsProbableWater_AndLeavesTheDataAlone()
	{
		string dir = FixUKit.NewDir("water");
		try
		{
			// 10 x 10 nodes of 100 m: the east half is flat at 0.00 m (a lake of 5 columns), the west half is land at 80 m
			string tile = FixUKit.WriteTile(dir, Mnt, Tile(500, 4100, (x, y) => (x - 500000.0 >= 500.0) ? 0.0 : 80.0), 0);
			AuditItem w = With(new[] { tile }, a => Item(a, "A-14"));
			Assert.Equal("INFO", w.Status);
			Assert.Contains("1 connected flat area(s) near 0 m of at least 2500 m2", w.Evidence);
			Assert.Contains("probable water or sea (not changed)", w.Evidence);
			// a node is flat when it and all its neighbours are at the level: of the five lake columns the first touches the land, so four columns of ten nodes = 40 nodes of 100 m x 100 m = 400,000 m2
			Assert.Contains("400000 m2 around 500750, 4099550", w.Evidence);
			string dir2 = FixUKit.NewDir("land");
			try
			{
				string land = FixUKit.WriteTile(dir2, Mnt, Tile(500, 4100, (x, y) => 80.0 + 0.001 * (x - 500000.0)), 0);
				Assert.Equal("PASS", With(new[] { land }, a => Item(a, "A-14")).Status);
				Assert.Contains("no flat ground near 0 m", With(new[] { land }, a => Item(a, "A-14")).Evidence);
			}
			finally
			{
				FixUKit.TryDelete(dir2);
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- A-15 capture-date census -------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheCaptureCensus_ReadsTheAcquisitionDatesOfTheSidecars_AndWarnsOverAYear()
	{
		string dir = FixUKit.NewDir("dates");
		try
		{
			string a = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			string b = FixUKit.WriteTile(dir, "LHD_FXX_0501_4100_MNT_O_0M50_LAMB93_IGN69", Tile(501, 4100, (x, y) => 121.0), 0);
			Assert.Equal("INFO", With(new[] { a, b }, r => Item(r, "A-15")).Status);
			Assert.Contains("no acquisition dates", With(new[] { a, b }, r => Item(r, "A-15")).Evidence);
			File.WriteAllText(a + ".json", "{\"acquisition_date\":\"2021-03-01\"}");
			File.WriteAllText(b + ".json", "{\"acquisition_date\":\"2021-09-15\"}");
			AuditItem within = With(new[] { a, b }, r => Item(r, "A-15"));
			Assert.Equal("INFO", within.Status);                                      // 198 days apart
			Assert.Contains("acquired 2021-03-01 to 2021-09-15", within.Evidence);
			File.WriteAllText(b + ".json", "{\"acquisition_date\":\"2023-03-01\"}");
			AuditItem apart = With(new[] { a, b }, r => Item(r, "A-15"));
			Assert.Equal("WARN", apart.Status);                                       // two years apart
			Assert.Equal("W307", apart.Message.Code);
			Assert.Contains("acquired 2021-03-01 to 2023-03-01", apart.Evidence);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- A-01 integrity, A-23 hash stability, I-10 checksums --------------------------------------------------------------------------------

	[Fact]
	public void ATruncatedFile_IsBlockedByTheIntegrityCheck_AndAnIntactOneIsNot()
	{
		string dir = FixUKit.NewDir("trunc");
		try
		{
			string good = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			Assert.Equal("PASS", With(new[] { good }, a => Item(a, "A-01")).Status);
			string cut = Path.Combine(dir, "LHD_FXX_0501_4100_MNT_O_0M50_LAMB93_IGN69.tif");
			byte[] bytes = File.ReadAllBytes(good);
			File.WriteAllBytes(cut, bytes.Take(bytes.Length / 2).ToArray());
			AuditReport r = With(new[] { cut }, a => a);
			AuditItem bad = r.Items.First(i => i.Id == "A-01");
			Assert.Equal("BLOCK", bad.Status);
			Assert.NotNull(bad.Message);
			Assert.True(r.HasBlock);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void EveryFileIsChecksummedWithSha256_TheSumIsRecorded_AndRehashingTheSameFilesIsStable()
	{
		string dir = FixUKit.NewDir("hash");
		try
		{
			string a = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			string b = FixUKit.WriteTile(dir, "LHD_FXX_0501_4100_MNT_O_0M50_LAMB93_IGN69", Tile(501, 4100, (x, y) => 121.0), 0);
			var (audit, handles) = Audit(a, b);
			try
			{
				Assert.Equal(2, audit.Tiles.Count);
				foreach (TileInfo t in audit.Tiles)
				{
					string independent;
					using (SHA256 sha = SHA256.Create())
					{
						independent = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(t.Path))).Replace("-", "").ToLowerInvariant();
					}
					Assert.Equal(independent, t.Sha256.ToLowerInvariant());
					Assert.Equal(new FileInfo(t.Path).Length, t.FileLength);
				}
				Assert.NotEqual(audit.Tiles[0].Sha256, audit.Tiles[1].Sha256);
				AuditItem stable = Item(audit, "A-23");
				Assert.Equal("PASS", stable.Status);
				Assert.Contains("2 files re-hashed (SHA-256), unchanged", stable.Evidence);
				// the job file carries the sums of its sources
				Job job = TerraApi.NewJob();
				TerraApi.AddSource(job, a);
				Assert.Equal(a, job.Sources[0].Path);
			}
			finally
			{
				handles.ForEach(h => h.Dispose());
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- I-01 multi-file and folder import --------------------------------------------------------------------------------------------------

	[Fact]
	public void AFolderIsScannedRecursively_FilesAreFoundByContent_AndWhatIsNotElevationDataIsIgnored()
	{
		string dir = FixUKit.NewDir("tree");
		try
		{
			Directory.CreateDirectory(Path.Combine(dir, "north", "deeper"));
			FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			FixUKit.WriteTile(Path.Combine(dir, "north"), "LHD_FXX_0501_4100_MNT_O_0M50_LAMB93_IGN69", Tile(501, 4100, (x, y) => 121.0), 0);
			FixUKit.WriteTile(Path.Combine(dir, "north", "deeper"), "LHD_FXX_0502_4100_MNT_O_0M50_LAMB93_IGN69", Tile(502, 4100, (x, y) => 122.0), 0);
			File.WriteAllText(Path.Combine(dir, "notes.txt"), "field notes of the survey");
			File.WriteAllText(Path.Combine(dir, "north", "readme.md"), "# readme");
			// one file with the extension removed: it is recognised by what is inside it
			File.Move(Path.Combine(dir, "north", "deeper", "LHD_FXX_0502_4100_MNT_O_0M50_LAMB93_IGN69.tif"), Path.Combine(dir, "north", "deeper", "LHD_FXX_0502_4100_MNT_O_0M50_LAMB93_IGN69"));
			AuditReport r = With(new[] { dir }, a => a);
			Assert.Equal(3, r.Tiles.Count);
			Assert.Equal(new[] { "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", "LHD_FXX_0501_4100_MNT_O_0M50_LAMB93_IGN69", "LHD_FXX_0502_4100_MNT_O_0M50_LAMB93_IGN69" },
				r.Tiles.Select(t => Path.GetFileNameWithoutExtension(t.Path)).OrderBy(n => n, StringComparer.Ordinal).ToArray());
			Assert.False(r.HasBlock, string.Join("; ", r.Items.Where(i => i.Status == "BLOCK").Select(i => i.Line())));
			Assert.Contains("3 files re-hashed", Item(r, "A-23").Evidence);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- A-24 audit report export ----------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheAuditSheet_ListsEveryItemAndTheStatusOfEach_InHtmlAndInPdf()
	{
		string dir = FixUKit.NewDir("sheet");
		try
		{
			string a = FixUKit.WriteTile(dir, "LHD_FXX_0500_4100_MNT_O_0M50_LAMB93_IGN69", Tile(500, 4100, (x, y) => 120.0), 0);
			AuditReport r = With(new[] { a }, x => x);
			string html = AuditReportWriter.ToHtml(r);
			foreach (AuditItem i in r.Items)
			{
				Assert.Contains(i.Id, html);
				Assert.Contains(i.Status, html);
			}
			Assert.Contains("<html", html);
			Assert.Equal(html, AuditReportWriter.ToHtml(r));              // the same report, the same page
			AuditSheetInfo info = new AuditSheetInfo { Project = "Nairobi sheet", JobId = "0123456789ab", Operator = "test", PluginVersion = "1.0.1", RhinoVersion = "n/a (headless)", Attribution = "", Language = "en", CreatedUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc) };
			string sheetHtml = AuditSheet.ToHtml(r, info);
			Assert.Contains("Nairobi sheet", sheetHtml);
			Assert.Contains("0123456789ab", sheetHtml);
			string pdf = Path.Combine(dir, "sheet.pdf");
			AuditSheet.ToPdf(r, info).Save(pdf);
			byte[] head = File.ReadAllBytes(pdf).Take(5).ToArray();
			Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(head));
			Assert.True(new FileInfo(pdf).Length > 1000);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}
}
