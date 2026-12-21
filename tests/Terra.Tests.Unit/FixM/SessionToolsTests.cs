using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Tests of the recent-items store, the batch runner and the fuzzer (the readers' own fault finder), each against behaviour that can be worked out by hand.</summary>
public class SessionToolsTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixm-tools-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public SessionToolsTests() { Directory.CreateDirectory(_dir); }

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	private string P(string name) => Path.Combine(_dir, name);

	// ---- RecentStore ---------------------------------------------------------------------------------------------------------------------

	private sealed class Clock
	{
		public DateTime Now = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
		public DateTime Tick() { Now = Now.AddMinutes(1); return Now; }
	}

	[Fact]
	public void Recent_TouchingAnItem_RecordsItsTitleUseCountAndTime_AndListsTheNewestFirst()
	{
		Clock c = new Clock();
		RecentStore s = new RecentStore(P("recent.json"), c.Tick);
		RecentEntry a = s.Touch(P("site-a.terrajob"), RecentKind.Job);
		s.Touch(P("site-b.terrajob"), RecentKind.Job);
		RecentEntry a2 = s.Touch(P("site-a.terrajob"), RecentKind.Job);
		Assert.Equal("site-a.terrajob", a.Title);   // the file name is the default title
		Assert.Equal(2, a2.UseCount);
		Assert.Equal(new DateTime(2025, 6, 1, 12, 3, 0, DateTimeKind.Utc), a2.LastUsedUtc);   // third tick of the injected clock
		Assert.Equal(new[] { "site-a.terrajob", "site-b.terrajob" }, s.List().Select(e => e.Title).ToArray());
		Assert.Equal(Path.GetFullPath(P("site-a.terrajob")), s.List()[0].Path);
		s.Touch(P("site-a.terrajob"), RecentKind.Job, "My title");
		Assert.Equal("My title", s.List()[0].Title);
		s.Touch(P("site-a.terrajob"), RecentKind.Job);
		Assert.Equal("My title", s.List()[0].Title);   // a later touch without a title keeps it
	}

	[Fact]
	public void Recent_TheSamePathOfADifferentKindIsAnotherItem_AndTheListCanBeFilteredByKind()
	{
		RecentStore s = new RecentStore(P("recent.json"), new Clock().Tick);
		s.Touch(P("x"), RecentKind.Folder);
		s.Touch(P("x"), RecentKind.File);
		s.Touch(P("y.zip"), RecentKind.Zip);
		Assert.Equal(3, s.List().Count);
		Assert.Single(s.List(RecentKind.Folder));
		Assert.Single(s.List(RecentKind.Zip));
		Assert.Empty(s.List(RecentKind.Job));
	}

	[Fact]
	public void Recent_OnlyTheNewestMaxRecentUnpinnedItemsAreKept_AndPinnedOnesNeverFallOut()
	{
		RecentStore s = new RecentStore(P("recent.json"), new Clock().Tick, maxRecent: 3);
		s.Pin(P("keep.terrajob"), RecentKind.Job);
		for (int i = 1; i <= 6; i++) s.Touch(P("job" + i + ".terrajob"), RecentKind.Job);
		List<RecentEntry> all = s.List().ToList();
		Assert.Equal(4, all.Count);   // 3 unpinned + the pinned one
		Assert.Equal("keep.terrajob", all[0].Title);   // pinned items come first
		Assert.True(all[0].Pinned);
		Assert.Equal(new[] { "job6.terrajob", "job5.terrajob", "job4.terrajob" }, all.Skip(1).Select(e => e.Title).ToArray());
		Assert.Equal(1, new RecentStore(P("tiny.json"), null, maxRecent: 0).MaxRecent);   // never fewer than one
	}

	[Fact]
	public void Recent_PinUnpinRemoveAndClear_DoWhatTheyAreCalled()
	{
		RecentStore s = new RecentStore(P("recent.json"), new Clock().Tick, maxRecent: 2);
		s.Touch(P("a"), RecentKind.Folder);
		s.Touch(P("b"), RecentKind.Folder);
		Assert.True(s.SetPinned(P("a"), RecentKind.Folder, true));
		Assert.False(s.SetPinned(P("nothing"), RecentKind.Folder, true));
		Assert.False(s.SetPinned(P("a"), RecentKind.Job, true));   // wrong kind
		s.Touch(P("c"), RecentKind.Folder);
		s.Touch(P("d"), RecentKind.Folder);   // a is pinned; b falls out; c, d stay
		Assert.Equal(new[] { "a", "d", "c" }, s.List().Select(e => e.Title).ToArray());
		s.Clear(keepPinned: true);
		Assert.Equal(new[] { "a" }, s.List().Select(e => e.Title).ToArray());
		Assert.True(s.SetPinned(P("a"), RecentKind.Folder, false));
		Assert.False(s.Remove(P("a"), RecentKind.Job));
		Assert.True(s.Remove(P("a"), RecentKind.Folder));
		Assert.False(s.Remove(P("a")));
		s.Pin(P("p"), RecentKind.Job);
		s.Clear(keepPinned: false);
		Assert.Empty(s.List());
	}

	[Fact]
	public void Recent_SurvivesARestart_SavesAtomically_AndReturnsCopies()
	{
		string file = P("sub/dir/recent.json");   // the folder is created on the first save
		RecentStore s = new RecentStore(file, new Clock().Tick);
		s.Pin(P("one.terrajob"), RecentKind.Job, "Valparaiso hillside");
		s.Touch(P("two"), RecentKind.Folder);
		Assert.True(File.Exists(file));
		Assert.False(File.Exists(file + ".tmp"));
		RecentStore again = new RecentStore(file);
		Assert.Equal(s.List().Select(e => (e.Path, e.Title, e.Kind, e.Pinned, e.UseCount, e.LastUsedUtc)).ToArray(), again.List().Select(e => (e.Path, e.Title, e.Kind, e.Pinned, e.UseCount, e.LastUsedUtc)).ToArray());
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
		Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
		Assert.Equal("Job", doc.RootElement[0].GetProperty("Kind").GetString() == "Job" ? "Job" : doc.RootElement[1].GetProperty("Kind").GetString());
		RecentEntry copy = again.List()[0];
		copy.Title = "changed outside";
		Assert.NotEqual("changed outside", again.List()[0].Title);
	}

	[Fact]
	public void Recent_ACorruptFile_IsSetAsideAsBad_AndTheStoreStartsEmptyWithoutThrowing()
	{
		string file = P("recent.json");
		File.WriteAllText(file, "{ this is not json");
		RecentStore s = new RecentStore(file);
		Assert.Empty(s.List());
		Assert.True(File.Exists(file + ".bad"));
		Assert.Equal("{ this is not json", File.ReadAllText(file + ".bad"));
		s.Touch(P("fresh"), RecentKind.Folder);
		Assert.Single(new RecentStore(file).List());
	}

	[Fact]
	public void Recent_ExistsChecksFilesAndFoldersByKind_AndTheDefaultPathIsPerUser()
	{
		Directory.CreateDirectory(P("folder"));
		File.WriteAllText(P("file.txt"), "x");
		Assert.True(RecentStore.Exists(new RecentEntry { Kind = RecentKind.Folder, Path = P("folder") }));
		Assert.False(RecentStore.Exists(new RecentEntry { Kind = RecentKind.Folder, Path = P("file.txt") }));
		Assert.True(RecentStore.Exists(new RecentEntry { Kind = RecentKind.File, Path = P("file.txt") }));
		Assert.False(RecentStore.Exists(new RecentEntry { Kind = RecentKind.Job, Path = P("folder") }));
		string d = RecentStore.DefaultPath;
		Assert.EndsWith(Path.Combine("TerrainBuilder", "recent.json"), d);
		Assert.True(Path.IsPathRooted(d));
	}

	[Fact]
	public void Recent_RelativePathsAreStoredAsFullPaths_SoTheSameFileIsOneItem()
	{
		RecentStore s = new RecentStore(P("recent.json"), new Clock().Tick);
		string rel = Path.Combine(".", "some", "..", "thing.terrajob");
		s.Touch(rel, RecentKind.Job);
		s.Touch(Path.GetFullPath(rel), RecentKind.Job);
		Assert.Single(s.List());
		Assert.Equal(2, s.List()[0].UseCount);
	}

	// ---- BatchRunner --------------------------------------------------------------------------------------------------------------------

	/// <summary>Writes a small GeoTIFF of the tilted plane z = 100 + 0.125 p (metres, 21 x 21 nodes of 0.5 m) and a job for it.</summary>
	private string MakeJob(string name, bool broken = false)
	{
		string tif = P(name + ".tif");
		if (!broken && !File.Exists(tif))
		{
			ArraySource src = MKit.Plane(21, 21, 0.5, 0.125, 0.0, 100);
			GeoTiffWriter.Write(tif, src, src.Info.Full);
		}
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, tif);
		GridInfo g = new GridInfo(MKit.X0, MKit.YTop, 0.5, -0.5, 21, 21, MKit.NoData, MKit.Crs, "");
		TerraApi.SetRectangle(job, g.X0 + 1, g.Y(20) + 1, g.X(20) - 1, g.Y0 - 1);
		string err = TerraApi.Set(job, "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0");
		Assert.True(string.IsNullOrEmpty(err), err);
		string path = P(name + ".terrajob");
		TerraApi.SaveJob(job, path);
		return path;
	}

	[Fact]
	public void BatchExpand_TakesFoldersJobFilesAndListFiles_InOrder_WithoutDuplicates_AndRefusesWhatIsMissing()
	{
		Directory.CreateDirectory(P("jobs/nested"));
		File.WriteAllText(P("jobs/b.terrajob"), "{}");
		File.WriteAllText(P("jobs/a.terrajob"), "{}");
		File.WriteAllText(P("jobs/nested/c.terrajob"), "{}");
		File.WriteAllText(P("jobs/readme.txt"), "not a job");
		File.WriteAllText(P("list.txt"), "# a list of jobs\n\njobs/a.terrajob\n" + P("jobs/b.terrajob") + "\njobs\n");
		Assert.Equal(new[] { P("jobs/a.terrajob"), P("jobs/b.terrajob") }, BatchRunner.Expand(new[] { P("jobs") }));   // sorted by name, not recursive
		Assert.Equal(new[] { P("jobs/a.terrajob"), P("jobs/b.terrajob"), P("jobs/nested/c.terrajob") }, BatchRunner.Expand(new[] { P("jobs") }, recursive: true).OrderBy(x => x, StringComparer.Ordinal).ToArray());
		Assert.Equal(new[] { P("jobs/b.terrajob") }, BatchRunner.Expand(new[] { P("jobs/b.terrajob") }));
		Assert.Equal(new[] { P("jobs/a.terrajob"), P("jobs/b.terrajob") }, BatchRunner.Expand(new[] { P("list.txt") }));   // relative lines are relative to the list; the folder line repeats a and b: no duplicates
		Assert.Equal(new[] { P("jobs/a.terrajob") }, BatchRunner.Expand(new[] { "@" + P("jobs/a.terrajob") }));
		Assert.Equal("E100", Assert.Throws<TerraException>(() => BatchRunner.Expand(new[] { P("nothing.terrajob") })).Msg.Code);
		Assert.Empty(BatchRunner.Expand(new string[0]));
	}

	[Fact]
	public void BatchRun_BuildsEveryJob_WritesALogAResultAndASummary_AndExitsZero()
	{
		string a = MakeJob("alpha"), b = MakeJob("beta");
		List<string> progress = new List<string>();
		BatchSummary s = BatchRunner.Run(new[] { a, b }, new BatchOptions { OutDir = P("out") }, progress.Add);
		Assert.Equal(2, s.Total);
		Assert.Equal(2, s.Succeeded);
		Assert.Equal(0, s.Failed);
		Assert.Equal(BatchRunner.AllOk, s.ExitCode);
		Assert.Equal(new[] { "001_alpha", "002_beta" }, s.Jobs.Select(j => j.Name).ToArray());
		Assert.All(s.Jobs, j =>
		{
			Assert.Equal(0, j.ExitCode);
			Assert.True(j.Verified, j.Status + " " + j.Error);
			Assert.Equal(64, j.Hash.Length);
			Assert.True(File.Exists(Path.Combine(j.OutDir, "job.log")));
			Assert.True(File.Exists(Path.Combine(j.OutDir, "result.json")));
		});
		Assert.Equal(s.Jobs[0].Hash, s.Jobs[1].Hash);   // the same data and settings give the same geometry: AC-8 across jobs
		Assert.Equal(2, progress.Count);
		Assert.StartsWith("[1/2] alpha.terrajob", progress[0]);
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(P("out"), "batch-summary.json")));
		Assert.Equal(2, doc.RootElement.GetProperty("Total").GetInt32());
		Assert.Equal(P("out/batch-summary.json"), s.SummaryPath);
	}

	[Fact]
	public void BatchRun_AFailingJobIsReported_AndTheOthersStillRun_ExitSix()
	{
		string good = MakeJob("good"), bad = MakeJob("bad", broken: true);
		BatchSummary s = BatchRunner.Run(new[] { bad, good }, new BatchOptions { OutDir = P("out2"), SummaryPath = P("my-summary.json") });
		Assert.Equal(BatchRunner.SomeFailed, s.ExitCode);
		Assert.Equal(1, s.Succeeded);
		Assert.Equal(1, s.Failed);
		BatchJobEntry failed = s.Jobs.Single(j => j.ExitCode != 0);
		Assert.Equal("001_bad", failed.Name);
		Assert.NotNull(failed.Error);
		Assert.NotEmpty(failed.ErrorCode ?? "");
		Assert.Contains("error", File.ReadAllText(failed.LogFile));
		Assert.Equal(0, s.Jobs.Single(j => j.Name == "002_good").ExitCode);
		Assert.True(File.Exists(P("my-summary.json")));
	}

	[Fact]
	public void BatchRun_StopOnErrorSkipsTheJobsAfterTheFailure_AndNothingToRunExitsSeven()
	{
		string good = MakeJob("g1"), bad = MakeJob("b1", broken: true), good2 = MakeJob("g2");
		BatchSummary s = BatchRunner.Run(new[] { good, bad, good2 }, new BatchOptions { OutDir = P("out3"), StopOnError = true });
		Assert.Equal(3, s.Total);
		Assert.Equal(2, s.Jobs.Count);   // g1 and b1 ran; g2 was skipped
		Assert.Equal(1, s.Succeeded);
		Assert.Equal(2, s.Failed);       // the failed job and the skipped one both count against the batch
		Assert.Equal(BatchRunner.SomeFailed, s.ExitCode);
		Directory.CreateDirectory(P("empty"));
		BatchSummary none = BatchRunner.Run(new[] { P("empty") }, new BatchOptions { OutDir = P("out4") });
		Assert.Equal(BatchRunner.NothingToRun, none.ExitCode);
		Assert.Equal(0, none.Total);
	}

	[Fact]
	public void BatchRun_ParallelJobsGiveTheSameResultsAsOneAtATime()
	{
		string[] jobs = { MakeJob("p1"), MakeJob("p2"), MakeJob("p3") };
		BatchSummary one = BatchRunner.Run(jobs, new BatchOptions { OutDir = P("seq"), Jobs = 1 });
		BatchSummary two = BatchRunner.Run(jobs, new BatchOptions { OutDir = P("par"), Jobs = 2 });
		Assert.Equal(one.Jobs.Select(j => (j.Name, j.Hash, j.ExitCode)).ToArray(), two.Jobs.Select(j => (j.Name, j.Hash, j.ExitCode)).ToArray());
	}

	[Fact]
	public void BatchRun_ACancelledBatchRunsNothingFurther()
	{
		string a = MakeJob("c1");
		using CancellationTokenSource cts = new CancellationTokenSource();
		cts.Cancel();
		BatchSummary s = BatchRunner.Run(new[] { a }, new BatchOptions { OutDir = P("out5"), Token = cts.Token });
		Assert.Empty(s.Jobs);
		Assert.Equal(1, s.Failed);   // not run counts as not succeeded
		Assert.Equal(BatchRunner.SomeFailed, s.ExitCode);
	}

	// ---- Fuzzer -------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void FuzzerRng_IsSplitMix64_TheKnownOutputsOfSeedZero()
	{
		Fuzzer.Rng r = new Fuzzer.Rng(0);
		Assert.Equal(0xE220A8397B1DCDAFUL, r.Next());
		Assert.Equal(0x6E789E6AA1B965F4UL, r.Next());
		Assert.Equal(0x06C45D188009454FUL, r.Next());
		Fuzzer.Rng a = new Fuzzer.Rng(42), b = new Fuzzer.Rng(42);
		for (int i = 0; i < 100; i++) Assert.Equal(a.Next(), b.Next());
		Assert.Equal(0, new Fuzzer.Rng(1).Int(1));
		Assert.Equal(0, new Fuzzer.Rng(1).Int(0));
		Fuzzer.Rng c = new Fuzzer.Rng(7);
		for (int i = 0; i < 1000; i++) Assert.InRange(c.Int(10), 0, 9);
	}

	[Fact]
	public void FuzzerMutate_NeverChangesItsInput_IsDeterministic_AndReallyChangesTheBytes()
	{
		byte[] seed = Enumerable.Range(0, 200).Select(i => (byte)(i * 7)).ToArray();
		byte[] keep = (byte[])seed.Clone();
		int changed = 0;
		for (ulong s = 0; s < 60; s++)
		{
			byte[] m1 = Fuzzer.Mutate(seed, new Fuzzer.Rng(s));
			byte[] m2 = Fuzzer.Mutate(seed, new Fuzzer.Rng(s));
			Assert.Equal(m1, m2);
			Assert.Equal(keep, seed);
			if (!m1.SequenceEqual(seed)) changed++;
		}
		Assert.True(changed >= 55, "most mutations alter the bytes: " + changed + " of 60");
		Assert.Empty(Fuzzer.Mutate(new byte[0], new Fuzzer.Rng(1)));
	}

	private static readonly (string, byte[])[] Seeds = { ("good", new byte[] { (byte)'T', (byte)'E', (byte)'R', (byte)'R', (byte)'A', 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }) };

	[Fact]
	public void Fuzzer_AReaderThatRefusesBadInputCleanly_IsFine_AndEveryFileIsCounted()
	{
		Action<string> reader = p =>
		{
			byte[] b = File.ReadAllBytes(p);
			if (b.Length < 5 || b[0] != 'T' || b[1] != 'E' || b[2] != 'R' || b[3] != 'R' || b[4] != 'A') throw new TerraException(new Msg("E999", Severity.Block, "not mine", "", ""));
		};
		FuzzReport r = Fuzzer.Run("toy", Seeds, ".bin", reader, 200);
		Assert.True(r.Ok, r.ToString());
		Assert.Equal(200, r.Iterations);
		Assert.Equal(200, r.Accepted + r.CleanErrors);
		Assert.True(r.CleanErrors > 0 && r.Accepted > 0, "a mix of accepted and refused mutations: " + r);
		FuzzReport again = Fuzzer.Run("toy", Seeds, ".bin", reader, 200);
		Assert.Equal((r.Accepted, r.CleanErrors), (again.Accepted, again.CleanErrors));   // the same seed gives the same run
		Assert.Contains("toy", r.ToString());
		Assert.Contains("200 mutated files", r.ToString());
	}

	[Fact]
	public void Fuzzer_FindsAnUncaughtExceptionTheAllocationBlowUpAndARefusedSeed_AndSavesTheFailingFile()
	{
		Action<string> crashing = p =>
		{
			byte[] b = File.ReadAllBytes(p);
			if (b.Length > 5 && b[5] != 1) throw new IndexOutOfRangeException("boom at byte 5");
		};
		string saved = P("saved");
		FuzzReport crash = Fuzzer.Run("crashy", Seeds, ".bin", crashing, 300, saveFailuresTo: saved);
		Assert.False(crash.Ok);
		FuzzFailure f = crash.Failures.First(x => x.Kind == "UNCAUGHT IndexOutOfRangeException");
		Assert.Contains("boom at byte 5", f.Detail);
		Assert.True(File.Exists(f.SavedAs), "the failing input is kept for the developer");
		Assert.Equal("crashy", f.Reader);
		Action<string> hungry = p => GC.KeepAlive(new byte[8 * 1024 * 1024]);
		FuzzReport alloc = Fuzzer.Run("hungry", Seeds, ".bin", hungry, 5, fixedLimit: 1024 * 1024, perInputByte: 0);
		Assert.Contains(alloc.Failures, x => x.Kind == "UNBOUNDED ALLOCATION");
		Assert.True(alloc.MaxAllocatedBytes >= 8 * 1024 * 1024);
		FuzzReport refused = Fuzzer.Run("picky", Seeds, ".bin", p => throw new TerraException(new Msg("E998", Severity.Block, "never", "", "")), 3);
		Assert.Contains(refused.Failures, x => x.Kind == "VALID SEED REFUSED");
	}

	[Fact]
	public void Fuzzer_AReaderThatNeverReturns_IsReportedAsAHang_AndTheRunStopsAfterThree()
	{
		int calls = 0;
		Action<string> hang = p => { Interlocked.Increment(ref calls); Thread.Sleep(3000); };
		FuzzReport r = Fuzzer.Run("sleepy", Seeds, ".bin", hang, 50, timeout: TimeSpan.FromMilliseconds(150));
		Assert.Equal(3, r.Failures.Count(x => x.Kind == "HANG"));
		Assert.Equal(3, r.Iterations);   // stopped after the third hang
		Assert.True(r.TotalSeconds < 2.5, "each hang costs about the timeout, not the sleep: " + r.TotalSeconds);
	}

	[Fact]
	public void Fuzzer_NeedsSeedFiles_AndEveryTargetNamesItsReaderAndItsExtension()
	{
		Assert.Throws<ArgumentException>(() => Fuzzer.Run("none", new (string, byte[])[0], ".x", p => { }, 1));
		Assert.Equal(40, FuzzTargets.All.Count);
		Assert.Equal(FuzzTargets.All.Count, FuzzTargets.All.Select(t => t.Name).Distinct().Count());
		Assert.All(FuzzTargets.All, t => { Assert.StartsWith(".", t.Extension); Assert.NotEmpty(t.SeedExtensions); Assert.NotNull(t.Read); });
		Assert.Equal("las", FuzzTargets.Get("las").Name);
		Assert.Throws<ArgumentException>(() => FuzzTargets.Get("no such reader"));
	}
}
