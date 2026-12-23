using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixAF;

/// <summary>AF-2: the edge cases of "Add files" and "Add folder", one test each. Each test states what the person must be told.</summary>
public sealed class AfEdgeCaseTests : IDisposable
{
	private readonly string _t = AfKit.TempDir();

	public void Dispose()
	{
		try { Directory.Delete(_t, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
	}

	private static string Cloud(string n) => Path.Combine(RepoFiles.Root, "tests", "data", "lidar_delivery", "clouds", n);

	private string Make(string name)
	{
		string d = Path.Combine(_t, name);
		Directory.CreateDirectory(d);
		return d;
	}

	private static AfRow Row(IEnumerable<AfRow> rows, string file) => rows.Single(r => Path.GetFileName(r.Path) == file);

	[Fact]
	public void AF2_01_EmptyFolder_SaysSo_NamesTheFolder_AndGivesANextStep()
	{
		string empty = Make("Empty Folder");
		var (read, plan) = AfPlan.Run(new[] { empty });
		Assert.Empty(read.Result.Items);
		IntakeNote n = Assert.Single(plan.Notes);
		Assert.Equal("folder.empty", n.Kind);
		Assert.Contains("Empty Folder", n.Text);
		Assert.Contains("no files", n.Text);
		Assert.False(string.IsNullOrWhiteSpace(n.NextStep));
		DataLine line = DataIntake.NoteLine(n);
		Assert.Equal(DataLineStatus.Notice, line.Status);
		DataLineSummary sum = DataLines.Summarise(new[] { line }, false);
		Assert.Contains("no files", sum.Headline);
		Assert.True(sum.OfferFindData);
	}

	[Fact]
	public void AF2_02_FolderWithOnlyUnsupportedFiles_EveryFileHasAReasonAndAStep_AndFindDataIsOffered()
	{
		string junk = Make("junk");
		File.WriteAllBytes(Path.Combine(junk, "a.exe"), new byte[] { 0x4d, 0x5a, 0, 1, 2 });
		File.WriteAllBytes(Path.Combine(junk, "b.bin"), new byte[] { 9, 8, 7, 6 });
		File.WriteAllText(Path.Combine(junk, "c.txt"), "hello");
		List<AfRow> rows = AfKit.Add(new[] { junk });
		Assert.Equal(3, rows.Count);
		AfInvariants.AssertClean(rows);
		DataLineSummary sum = DataLines.Summarise(rows.Select(r => r.Line).ToList(), false);
		Assert.True(sum.OfferFindData);
		Assert.Equal(0, sum.Ok);
	}

	[Theory]
	[InlineData("tif")]
	[InlineData("las")]
	[InlineData("laz")]
	[InlineData("xyz")]
	[InlineData("asc")]
	[InlineData("jp2")]
	public void AF2_03_ZeroByteFile_SaysItIsEmpty_NotThatItIsUnknown(string ext)
	{
		string d = Make("zero_" + ext);
		File.WriteAllBytes(Path.Combine(d, "empty." + ext), new byte[0]);
		AfRow row = Assert.Single(AfKit.Add(new[] { Path.Combine(d, "empty." + ext) }));
		Assert.Equal(DataLineStatus.Cannot, row.Line.Status);
		Assert.Contains("empty", row.Line.Text);
		Assert.Contains("0 bytes", row.Line.Text);
		Assert.DoesNotContain("not an elevation grid", row.Line.Text);
		Assert.Contains("again", row.Line.NextStep);
		AfInvariants.AssertClean(new[] { row });
	}

	[Fact]
	public void AF2_04_LasCutInsideItsHeader_SaysTheFileWasCutShort()
	{
		string d = Make("cut");
		byte[] las = File.ReadAllBytes(Cloud("utm19n_las12_fmt0.las"));
		string f = Path.Combine(d, "cut_header.las");
		File.WriteAllBytes(f, las.Take(100).ToArray());
		AfRow row = Assert.Single(AfKit.Add(new[] { f }));
		Assert.Equal(DataLineStatus.Cannot, row.Line.Status);
		Assert.Contains("cut short", row.Line.Text);
		Assert.DoesNotContain("recognized elevation format", row.Line.Text);
		Assert.Contains("again", row.Line.NextStep);
	}

	[Fact]
	public void AF2_05_FileOpenInAnotherProgram_SaysSo_WithoutRawTextOrPath_AndTheRightNextStep()
	{
		string f = Path.Combine(_t, "locked.las");
		File.Copy(Cloud("utm19n_las12_fmt0.las"), f);
		AfRow row;
		using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			row = Assert.Single(AfKit.Add(new[] { f }));
		}
		Assert.Equal(DataLineStatus.Cannot, row.Line.Status);
		Assert.Contains("open in another program", row.Line.Text);
		Assert.DoesNotContain("process cannot access", row.Line.Text);
		Assert.DoesNotContain(_t, row.Line.Text + row.Line.NextStep + row.CheckText);
		Assert.Contains("Close", row.Line.NextStep);
		Assert.DoesNotContain("Copy or download it again", row.Line.NextStep);
	}

	[Fact]
	public void AF2_06_SameFileAddedTwice_IsNotAddedAgain_AndTheListSaysSo()
	{
		string f = Cloud("utm19n_las12_fmt0.las");
		// already in the list, spelled another way
		string other = Path.Combine(Path.GetDirectoryName(f)!, ".", Path.GetFileName(f));
		var (_, plan) = AfPlan.Run(new[] { other }, new HashSet<string> { f });
		Assert.Empty(plan.Data);
		IntakeNote n = Assert.Single(plan.Notes);
		Assert.Equal("duplicate", n.Kind);
		Assert.Contains("utm19n_las12_fmt0.las", n.Text);
		Assert.Contains("already in the list", n.Text);
		Assert.False(string.IsNullOrWhiteSpace(n.NextStep));
		// twice in one choice
		var (_, plan2) = AfPlan.Run(new[] { f, f });
		Assert.Single(plan2.Data);
		Assert.Equal("duplicate", Assert.Single(plan2.Notes).Kind);
	}

	[Fact]
	public void AF2_07_InputThatIsNotThereAnyMore_SaysItWasNotFound_NotThatTheFormatIsUnknown()
	{
		string missing = Path.Combine(_t, "moved away.las");
		var (_, plan) = AfPlan.Run(new[] { missing });
		IntakeNote n = Assert.Single(plan.Notes);
		Assert.Equal("input.notfound", n.Kind);
		Assert.Contains("moved away.las", n.Text);
		Assert.Contains("was not found", n.Text);
		Assert.DoesNotContain("recognized elevation format", n.Text + n.NextStep);
		Assert.False(string.IsNullOrWhiteSpace(n.NextStep));
	}

	[Fact]
	public void AF2_08_CompanionFileWithoutItsDataFile_NamesTheDataFileItBelongsTo()
	{
		string d = Make("side");
		File.WriteAllText(Path.Combine(d, "orphan.tfw"), "1\n0\n0\n-1\n500000\n4500000\n");
		File.WriteAllText(Path.Combine(d, "Lidar.jp2.xml"), "<metadata/>");
		File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, "nosidecar.las"));
		List<AfRow> rows = AfKit.Add(new[] { d });
		Assert.Contains("orphan", Row(rows, "orphan.tfw").Line.NextStep);
		Assert.Contains("Lidar.jp2", Row(rows, "Lidar.jp2.xml").Line.NextStep);
		AfRow data = Row(rows, "nosidecar.las");
		Assert.Equal(DataLineStatus.Ok, data.Line.Status);
		Assert.DoesNotContain("note:", data.Line.Text);
	}

	[Fact]
	public void AF2_09_PrjThatDisagreesWithTheHeader_IsReported_AndTheHeaderIsUsed()
	{
		string d = Make("prj");
		File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, "tile.las"));
		File.WriteAllText(Path.Combine(d, "tile.prj"), "PROJCS[\"WGS_1984_UTM_Zone_33N\",GEOGCS[\"GCS_WGS_1984\",DATUM[\"D_WGS_1984\",SPHEROID[\"WGS_1984\",6378137.0,298.257223563]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"False_Easting\",500000.0],PARAMETER[\"False_Northing\",0.0],PARAMETER[\"Central_Meridian\",15.0],PARAMETER[\"Scale_Factor\",0.9996],PARAMETER[\"Latitude_Of_Origin\",0.0],UNIT[\"Meter\",1.0]]");
		AfRow row = Row(AfKit.Add(new[] { d }), "tile.las");
		Assert.Equal(DataLineStatus.Ok, row.Line.Status);
		Assert.Contains("tile.prj", row.Line.Text);
		Assert.Contains("UTM zone 33N", row.Line.Text);
		Assert.Contains("UTM zone 19N", row.Line.Text);
		Assert.Contains("file's own", row.Line.Text);
	}

	[Fact]
	public void AF2_09b_PrjThatAgreesWithTheHeader_SaysNothing()
	{
		string d = Make("prj_same");
		File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, "tile.las"));
		File.WriteAllText(Path.Combine(d, "tile.prj"), "PROJCS[\"NAD_1983_UTM_Zone_19N\",GEOGCS[\"GCS_North_American_1983\",DATUM[\"D_North_American_1983\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"False_Easting\",500000.0],PARAMETER[\"False_Northing\",0.0],PARAMETER[\"Central_Meridian\",-69.0],PARAMETER[\"Scale_Factor\",0.9996],PARAMETER[\"Latitude_Of_Origin\",0.0],UNIT[\"Meter\",1.0]]");
		AfRow row = Row(AfKit.Add(new[] { d }), "tile.las");
		Assert.DoesNotContain("tile.prj", row.Line.Text);
	}

	[Fact]
	public void AF2_10_MixedCoordinateSystems_AreNamedWithTheirFileCounts()
	{
		string d = Make("mix");
		foreach (string n in new[] { "utm19n_las12_fmt0.las", "geokeys_2249_las12_fmt1.las", "wkt2_26986_las14_fmt7.laz" })
		{
			File.Copy(Cloud(n), Path.Combine(d, n));
		}
		List<AfRow> rows = AfKit.Add(new[] { d });
		var groups = DataLines.SystemGroups(rows.Select(r => r.Facts).ToList());
		Assert.Equal(3, groups.Count);
		string text = DataLines.MixedText(groups, false);
		Assert.Contains("different coordinate systems", text);
		Assert.Contains("UTM zone 19N", text);
		Assert.Contains("Massachusetts Mainland", text);
	}

	[Fact]
	public void AF2_11_VeryLongPath_IsListedByItsFileName()
	{
		string lp = _t;
		for (int i = 0; i < 8; i++)
		{
			lp = Path.Combine(lp, new string((char)('a' + i), 60));
		}
		Directory.CreateDirectory(lp);
		File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(lp, "tile.las"));
		Assert.True(lp.Length > 480);
		AfRow row = Assert.Single(AfKit.Add(new[] { lp }));
		Assert.Equal(DataLineStatus.Ok, row.Line.Status);
		Assert.Equal("tile.las", row.Line.FileName);
	}

	[Fact]
	public void AF2_12_NonAsciiNames_AreShownAsTheyAre()
	{
		string d = Make("na");
		string[] names = { "Würzburg élévation.las", "北京 地形 データ.las", "Ünï cödé 😀.las" };
		foreach (string n in names)
		{
			File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, n));
		}
		List<AfRow> rows = AfKit.Add(new[] { d });
		Assert.Equal(names.OrderBy(x => x, StringComparer.Ordinal), rows.Select(r => r.Line.FileName).OrderBy(x => x, StringComparer.Ordinal));
		Assert.All(rows, r => Assert.Equal(DataLineStatus.Ok, r.Line.Status));
	}

	[Fact]
	public void AF2_13_Hundreds_OfFiles_AreRead_AndTheListIsRebuiltOnlyAFewTimes()
	{
		string d = Make("many");
		for (int i = 0; i < 300; i++)
		{
			File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, "tile_" + i.ToString("D4") + ".las"));
		}
		Stopwatch sw = Stopwatch.StartNew();
		List<AfRow> rows = AfKit.Add(new[] { d });
		long readMs = sw.ElapsedMilliseconds;
		Assert.Equal(300, rows.Count);
		Assert.All(rows, r => Assert.Equal(DataLineStatus.Ok, r.Line.Status));
		Assert.True(readMs < 60000, "reading 300 files took " + readMs + " ms");
		// the list is rebuilt when a file finishes; with a throttle it is rebuilt a few times, not 300 times
		List<DataFileInfo> facts = rows.Select(r => r.Facts).ToList();
		int refreshesThrottled = 0;
		int refreshesNaive = 0;
		RefreshThrottle th = new RefreshThrottle();
		Stopwatch naive = Stopwatch.StartNew();
		for (int i = 0; i < 300; i++)
		{
			long now = i; // 300 files finish within 300 ms
			if (th.ShouldRefresh(now, 300 - 1 - i))
			{
				refreshesThrottled++;
				var lines = DataLines.Build(facts.Take(i + 1), false);
				DataLines.Summarise(lines, false);
			}
			refreshesNaive++;
		}
		long throttledMs = naive.ElapsedMilliseconds;
		AfKit.Dump("af2_hundreds_timing", "files=300\nread+check+describe (headless core) ms=" + readMs + "\nrefreshes with the throttle=" + refreshesThrottled + " (naive=" + refreshesNaive + ")\nrebuild of lines with the throttle ms=" + throttledMs + "\n");
		Assert.True(refreshesThrottled <= 5, "refreshes: " + refreshesThrottled);
		Assert.True(th.ShouldRefresh(10_000, 0), "the last file always refreshes");
	}

	[Fact]
	public void AF2_13b_Throttle_RefreshesAtMostOncePerInterval_AndAlwaysOnTheLastFile()
	{
		RefreshThrottle th = new RefreshThrottle();
		Assert.True(th.ShouldRefresh(0, 10));
		Assert.False(th.ShouldRefresh(50, 9));
		Assert.False(th.ShouldRefresh(149, 8));
		Assert.True(th.ShouldRefresh(200, 7));
		Assert.False(th.ShouldRefresh(201, 6));
		Assert.True(th.ShouldRefresh(202, 0));
	}

	[Fact]
	public void AF2_14_CancelInTheMiddleOfListing_KeepsWhatWasRead_AndSaysHowMuch()
	{
		string d = Make("many_cancel");
		for (int i = 0; i < 300; i++)
		{
			File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, "tile_" + i.ToString("D4") + ".las"));
		}
		CancellationTokenSource cts = new CancellationTokenSource();
		int seen = 0;
		var (read, plan) = AfPlan.Run(new[] { d }, null, false, false, cts.Token, new SyncProgress(p =>
		{
			if (p.Stage == "reading" && ++seen == 100)
			{
				cts.Cancel();
			}
		}));
		Assert.True(read.Cancelled);
		Assert.Equal(300, read.Expected);
		Assert.InRange(read.Result.Items.Count, 90, 299);
		Assert.Equal(read.Result.Items.Count, plan.Data.Count);
		IntakeNote n = plan.Notes.Single(x => x.Kind == "stopped");
		Assert.Contains("of 300", n.Text);
		Assert.Contains(read.Result.Items.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), n.Text);
		Assert.Contains("again", n.NextStep);
	}

	[Fact]
	public void AF2_15_FolderWithSubFolders_StatesTheRuleInItsResult()
	{
		string d = Make("sub");
		Directory.CreateDirectory(Path.Combine(d, "north", "deep"));
		Directory.CreateDirectory(Path.Combine(d, "south"));
		foreach (string rel in new[] { "top.las", "north/n.las", "north/deep/d.las", "south/s.las" })
		{
			File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(d, rel.Replace('/', Path.DirectorySeparatorChar)));
		}
		var (read, plan) = AfPlan.Run(new[] { d });
		Assert.Equal(4, plan.Data.Count);
		IntakeNote n = plan.Notes.Single(x => x.Kind == "subfolders");
		Assert.Contains("4 files", n.Text);
		Assert.Contains("sub-folders", n.Text);
		Assert.Contains("3 sub-folders", n.Text);
		// a folder without sub-folders says nothing about them
		string flat = Make("flat");
		File.Copy(Cloud("utm19n_las12_fmt0.las"), Path.Combine(flat, "a.las"));
		Assert.DoesNotContain(AfPlan.Run(new[] { flat }).Plan.Notes, x => x.Kind == "subfolders");
	}

	[Fact]
	public void AF2_15b_TheAddFolderButtonAndItsHint_StateTheRecursionRule()
	{
		Assert.Contains("sub-folders", Localization.Table("en")["add.folder"]);
		string rule = Localization.Table("en")["intake.folder.rule"];
		Assert.Contains("every file", rule);
		Assert.Contains("sub-folders", rule);
		string wizard = File.ReadAllText(Path.Combine(RepoFiles.Root, "src", "Terra.UI", "Terra.UI", "TerrainWizard.cs"));
		Assert.Contains("intake.folder.rule", wizard);
	}

	[Fact]
	public void AF2_16_AFileWhoseCheckWasStopped_IsNotShownAsCheckingForEver()
	{
		DataFileInfo f = new DataFileInfo { Path = "/data/tile_0001.las", Kind = DataKind.PointCloud, NotChecked = true };
		DataLine line = DataLines.One(f, false);
		Assert.Equal(DataLineStatus.Stopped, line.Status);
		Assert.DoesNotContain("Checking", line.Text);
		Assert.Contains("stopped", line.Text);
		Assert.Contains("again", line.NextStep);
		DataLineSummary sum = DataLines.Summarise(new[] { line }, false);
		Assert.Contains("not checked", sum.Headline);
	}
}
