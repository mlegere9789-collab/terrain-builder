using System;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>
/// FIXZ-30..: the path from "Add files" to the list: the queue and its busy flag, the check of one file that never throws, the naming of a coordinate system into the job, and the source of the wizard (compile-only
/// code: its wiring is scanned).
/// </summary>
[Xunit.Collection("Localization")]
public sealed class FixZIntakeTests
{
	[Fact]
	public void TheBusyFlag_IsLetGo_EvenWhenShowingTheResultThrows_AndTheNextInputIsRead()
	{
		var q = new IntakeQueue<string>();
		q.Enqueue("a");
		q.Enqueue("b");
		Assert.True(q.TryBegin(out string first));
		Assert.Equal("a", first);
		Assert.True(q.Busy);
		Assert.False(q.TryBegin(out _));
		Exception seen = null;
		bool finished = q.Complete(() => throw new InvalidOperationException("boom"), e => seen = e);
		Assert.False(finished);
		Assert.NotNull(seen);
		Assert.False(q.Busy);
		Assert.True(q.TryBegin(out string second));
		Assert.Equal("b", second);
	}

	[Fact]
	public void WithoutAHandler_TheExceptionIsThrownAgain_AfterTheFlagIsClear()
	{
		var q = new IntakeQueue<int>();
		q.Enqueue(1);
		q.TryBegin(out _);
		Assert.Throws<InvalidOperationException>(() => q.Complete(() => throw new InvalidOperationException()));
		Assert.False(q.Busy);
	}

	[Fact]
	public void CancelForgetsTheWaitingInputsAndReleasesTheOneBeingRead()
	{
		var q = new IntakeQueue<int>();
		q.Enqueue(1);
		q.Enqueue(2);
		q.TryBegin(out _);
		q.Clear();
		Assert.False(q.Busy);
		Assert.Equal(0, q.Pending);
		Assert.False(q.TryBegin(out _));
	}

	[Fact]
	public void CheckingAFile_NeverThrows_AndAlwaysGivesALine()
	{
		string dir = ZKit.TempDir();
		try
		{
			string junk = Path.Combine(dir, "junk.tif");
			File.WriteAllBytes(junk, new byte[] { 0x49, 0x49, 0x2A, 0x00, 0xFF, 0xFF, 0xFF, 0x7F, 1, 2, 3, 4 });
			var (status, facts) = FileCheck.Run(junk);
			Assert.NotNull(status);
			DataLine line = DataLines.One(facts, false);
			Assert.Equal(DataLineStatus.Cannot, line.Status);
			Assert.StartsWith("Cannot be read: ", line.Text);
			var (s2, f2) = FileCheck.Run(Path.Combine(dir, "does-not-exist.laz"));
			Assert.Equal(DataLineStatus.Cannot, DataLines.One(f2, false).Status);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void NamingASystem_GoesIntoTheJob_ThroughTheThreeValuesTheCommandLineSets_AndComesBack()
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = "/d/a.laz" });
		job.Sources.Add(new JobSource { Path = "/d/b.laz", Crs = "EPSG:32631" });
		Assert.True(CrsNaming.TryCheck("EPSG:2249", out string id, out string name, out _));
		Assert.Equal("EPSG:2249", id);
		Assert.Contains("Massachusetts", name);
		Assert.Equal(1, CrsNaming.Apply(job, new[] { "/d/a.laz" }, new NamedChoice(id, "", "usft")));
		Assert.Equal("EPSG:2249", job.Sources[0].Crs);
		Assert.Equal("usft", job.Sources[0].VerticalUnit);
		Assert.Equal("EPSG:32631", job.Sources[1].Crs);
		Job reread = Job.FromJson(job.ToJson());
		var back = CrsNaming.Read(reread);
		Assert.Equal("usft", back["/d/a.laz"].VerticalUnit);
		Job rebuilt = new Job();
		rebuilt.Sources.Add(new JobSource { Path = "/d/a.laz" });
		CrsNaming.Merge(rebuilt, back);
		Assert.Equal("EPSG:2249", rebuilt.Sources[0].Crs);
		Assert.False(CrsNaming.TryCheck("EPSG:99999999", out _, out _, out string why));
		Assert.False(string.IsNullOrEmpty(why));
	}

	[Fact]
	public void ANamedSystem_TurnsTheLineFromNeedsIntoOk_AndSaysItWasNamed()
	{
		DataFileInfo f = ZKit.Facts(ZKit.Cloud("nocrs_las12_fmt1.laz"));
		Assert.Equal(DataLineStatus.NeedsCrs, DataLines.One(f, false).Status);
		DataFileInfo named = DataFileFacts.WithNamedCrs(f, "EPSG:2249");
		DataLine line = DataLines.One(named, false);
		Assert.Equal(DataLineStatus.Ok, line.Status);
		Assert.Contains("(named by you)", line.Text);
		Assert.Contains("NAD83 / Massachusetts Mainland (ftUS)", line.Text);
		Assert.True(line.CanSetCrs);
		Assert.Equal("usft", named.UnitId);
		// a file that states its own system keeps it: the named one is only for files that state none
		DataFileInfo own = ZKit.Facts(ZKit.Cloud("wkt2_26986_las14_fmt7.laz"));
		Assert.Equal("EPSG:26986", DataFileFacts.WithNamedCrs(own, "EPSG:2249").Crs.Substring(0, 10));
		Assert.Equal(f, DataFileFacts.WithNamedCrs(f, "EPSG:99999999"));
	}

	[Theory]
	[InlineData(0, "", "")]
	[InlineData(1, "m", "")]
	[InlineData(2, "usft", "")]
	[InlineData(3, "ft", "")]
	[InlineData(4, "m", "ellipsoidal")]
	public void TheHeightsChoices_MapToTheJobValues_AndBack(int index, string unit, string vertical)
	{
		HeightsChoice c = HeightsChoice.At(index);
		Assert.Equal((unit, vertical), (c.UnitId, c.Vertical));
		Assert.Equal(index, HeightsChoice.IndexOf(unit, vertical));
		Assert.Equal(HeightsChoice.All[0], HeightsChoice.At(99));
	}

	private static string Wizard => RepoFiles.Read("src/Terra.UI/Terra.UI/TerrainWizard.cs");

	[Fact]
	public void TheWizardShowsEveryFile_ThroughTheDataLines_OnBothPages()
	{
		string w = Wizard;
		Assert.Contains("DataLines.Build(list, Loc.French", w);
		Assert.Contains("DataLines.Summarise(lines, Loc.French)", w);
		Assert.Contains("_dataListQuick.Update(", w);
		Assert.Contains("_dataListData.Update(", w);
		Assert.Contains("(Control)_dataListQuick", w);
		Assert.Contains("(Control)_dataListData", w);
		// every kind of added file but the three that have their own list gets a line
		Assert.Contains("x.Kind != InputKind.Elevation && x.Kind != InputKind.PointCloud && x.Kind != InputKind.Photo", w);
		// the details of the check are never empty once files were added
		Assert.Contains("FillCheckFallback(lines)", w);
		Assert.Contains("DataLines.CheckLines(lines, Loc.French)", w);
	}

	[Fact]
	public void TheWizardNeverLeavesTheBusyFlagSet_AndStopsOnEscape()
	{
		string w = Wizard;
		Assert.Contains("_ingestQueue.Complete(", w);
		Assert.Contains("_ingestQueue.Release();", w);
		Assert.DoesNotMatch(@"_ingestBusy\s*=\s*(true|false)", w);
		Assert.Contains("(int)Keys.Escape && (_ingestBusy || _statusPending > 0 || AuditRunning)", w);
		Assert.Contains("CancelBackground();", w);
		Assert.Contains("FileCheck.Run(item, ct)", w);
	}

	[Fact]
	public void TheWizardGivesFeedbackAtOnce_AndAChooserForTheCoordinateSystem()
	{
		string w = Wizard;
		Assert.Contains("Loc.F(\"data.reading\", chosen.Length)", w);
		Assert.Contains("Loc.T(\"data.reading.one\")", w);
		Assert.Contains("new CrsChooserDialog(ctx).ShowModal(", w);
		Assert.Contains("CrsNaming.Merge(j, _naming);", w);
		Assert.Contains("view.SetAllRequested", w);
		Assert.Contains("view.KeepSystemRequested = KeepSystemOf;", w);
		Assert.Contains("view.FindDataRequested", w);
		string chooser = RepoFiles.Read("src/Terra.UI/Terra.UI/CrsChooserDialog.cs");
		Assert.Contains("CrsSuggest.Suggest(", chooser);
		Assert.Contains("CrsSearch.Find(", chooser);
		Assert.Contains("Task.Run", chooser);
		Assert.Contains("DialogNav.BackKey", chooser);
		Assert.Contains("DialogNav.ExitKey", chooser);
		Assert.Contains("crschooser.suggest.some", chooser);
		// a suggestion is never applied silently: the only way out with a system is the Use button
		Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(chooser, "new CrsChooserResult\\(_id").Count);
	}

	[Fact]
	public void AllTheNewStringsHaveEnglishAndFrench()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		string[] sources = { "src/Terra.UI/Terra.UI/CrsChooserDialog.cs", "src/Terra.UI/Terra.UI/DataListView.cs", "src/Terra.UI/Terra.UI/TerrainWizard.cs", "src/Terra.Core/Terra.Core/DataLines.cs" };
		foreach (string src in sources)
		{
			string text = RepoFiles.Read(src);
			foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "Loc\\.[TF]\\(\"((?:data\\.(?:lines|btn|reading|crs|setall|keep|intake)|crschooser|heights)[A-Za-z0-9_.-]*)\""))
			{
				Assert.True(en.ContainsKey(m.Groups[1].Value), "missing English: " + m.Groups[1].Value);
				Assert.True(fr.ContainsKey(m.Groups[1].Value) && fr[m.Groups[1].Value].Length > 0, "missing French: " + m.Groups[1].Value);
			}
		}
	}
}

/// <summary>FIXZ-35: a job that names no height unit is, byte for byte, the job of 1.0.0 (nothing is written for an empty unit); a named unit is written and read back.</summary>
[Xunit.Collection("Localization")]
public sealed class FixZJobFileTests
{
	[Fact]
	public void AJobThatNamesNoHeightUnit_WritesNoUnit_AndANamedOneIsKept()
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = "/d/a.laz" });
		Assert.DoesNotContain("VerticalUnit", job.ToJson());
		job.Sources[0].VerticalUnit = "usft";
		string json = job.ToJson();
		Assert.Contains("\"VerticalUnit\": \"usft\"", json);
		Assert.Equal("usft", Job.FromJson(json).Sources[0].VerticalUnit);
		Assert.Equal("", Job.FromJson(new Job { Sources = { new JobSource { Path = "/d/b.laz" } } }.ToJson()).Sources[0].VerticalUnit);
	}
}
