using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.IO;
using Terra.IO.Jp2;
using Terra.Tests.Fix;
using Terra.Tests.FixAA;
using Xunit;

namespace Terra.Tests.FixAC;

/// <summary>
/// Fix round AC-2: the first reading of a very large JPEG 2000 raster shows "Reading the JPEG 2000 index: N %" in the wizard and on the command line, and Esc or Cancel stops it within about a second.
/// The reading is tested here with a synthetic file; the wizard windows are Rhino code that compiles but never ran here, so their wiring is checked by reading their source.
/// </summary>
[Collection("WorkingFolder")]
public sealed class Jp2ProgressTests
{
	private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

	private static string Make(string dir, int side, int layers = 3, double density = 0.02)
	{
		SynthSpec s = new SynthSpec { Width = side, Height = side, Levels = 5, Xcb = 2, Ycb = 2, Layers = layers, Density = density };
		string f = Path.Combine(dir, "big" + side + ".j2k");
		SynthJ2k.Write(s, f);
		return f;
	}

	[Fact]
	public void TheWalkOfThePacketHeadersReportsProgressThatNeverGoesBackAndEndsAtTheEnd()
	{
		string dir = Jp2Fixtures.NewTemp("prog1");
		try
		{
			string f = Make(dir, 8192);
			List<double> seen = new List<double>();
			using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "", Progress = v => { lock (seen) seen.Add(v); } }))
			{
				seen.Clear();
				int[] w = img.ReadWindow(0, 4000, 4000, 300, 200);
				Assert.Equal(300 * 200, w.Length);
			}
			Assert.True(seen.Count >= 3, "the walk of 3 million code-blocks reported " + seen.Count + " times");
			for (int i = 1; i < seen.Count; i++) Assert.True(seen[i] >= seen[i - 1] - 1e-9, "progress went back from " + seen[i - 1] + " to " + seen[i]);
			Assert.All(seen, v => Assert.InRange(v, 0.0, 1.0));
			Assert.True(seen.Last() >= 0.5, "the last report was " + seen.Last());
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void CancellingTheReadingStopsTheWalkWithinTwoSecondsOfTheRequest()
	{
		string dir = Jp2Fixtures.NewTemp("prog2");
		try
		{
			string f = Make(dir, 16384);
			using (CancellationTokenSource cts = new CancellationTokenSource())
			{
				Stopwatch sinceCancel = new Stopwatch();
				int calls = 0;
				J2kOptions o = new J2kOptions
				{
					IndexCacheFolder = "",
					Progress = v =>
					{
						// the first report after the walk has started: the person presses Esc
						if (Interlocked.Increment(ref calls) == 2 && !sinceCancel.IsRunning)
						{
							sinceCancel.Start();
							cts.Cancel();
						}
					}
				};
				using (Jp2Image img = Jp2Image.Open(f, o))
				{
					Exception caught = null;
					Stopwatch total = Stopwatch.StartNew();
					Task t = Task.Run(() =>
					{
						using (Cancel.Scope(cts.Token))
						{
							try { img.ReadWindow(0, 8000, 8000, 300, 200); }
							catch (Exception ex) { caught = ex; }
						}
					});
					Assert.True(t.Wait(60000), "the read ended");
					Assert.IsAssignableFrom<OperationCanceledException>(caught);
					Assert.True(sinceCancel.IsRunning, "the walk reported progress before it ended");
					double stopped = sinceCancel.Elapsed.TotalSeconds;
					Console.WriteLine("AC-2 cancel: stopped " + F(stopped) + " s after the request, " + F(total.Elapsed.TotalSeconds) + " s after the start of the read");
					Assert.True(stopped < 2.0, "the walk stopped " + F(stopped) + " s after Esc");
				}
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void AfterEscTheNextReadingGoesOnFromWhereTheWalkStopped()
	{
		string dir = Jp2Fixtures.NewTemp("prog6");
		try
		{
			SynthSpec sp = new SynthSpec { Width = 8192, Height = 8192, Levels = 5, Xcb = 3, Ycb = 3, Layers = 3, Density = 0.02, PrecinctExp = new[] { 9, 9, 9, 9, 9, 9 } };
			string f = Path.Combine(dir, "prec.j2k");
			SynthJ2k.Write(sp, f);
			string cache1 = Path.Combine(dir, "c1"), cache2 = Path.Combine(dir, "c2");
			bool armed = false;
			using (CancellationTokenSource cts = new CancellationTokenSource())
			{
				using (Jp2Image a = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = cache1, IndexCacheMinBytes = 0, Progress = v => { if (armed && v >= 0.5 && !cts.IsCancellationRequested) cts.Cancel(); } }))
				{
					armed = true;
					Exception caught = null;
					using (Cancel.Scope(cts.Token))
					{
						try { a.ReadWindow(0, 6000, 6100, 300, 200); }
						catch (Exception ex) { caught = ex; }
					}
					Assert.IsAssignableFrom<OperationCanceledException>(caught);
				}
			}
			Assert.NotEmpty(Directory.GetFiles(cache1, "*.tjc"));
			long resumed, full;
			int[] w1, w2;
			using (Jp2Image b = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = cache1, IndexCacheMinBytes = 0 }))
			{
				w1 = b.ReadWindow(0, 6000, 6100, 300, 200);
				resumed = b.Codestream.PacketsParsed;
			}
			J2kCodestream.ClearSharedCaches();
			using (Jp2Image c = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = cache2, IndexCacheMinBytes = 0 }))
			{
				w2 = c.ReadWindow(0, 6000, 6100, 300, 200);
				full = c.Codestream.PacketsParsed;
			}
			Assert.True(w1.SequenceEqual(w2), "the same samples");
			Assert.True(full > 100, "the walk of a fresh reading parsed " + full + " packets");
			Assert.True(resumed < full * 0.8, "the reading after Esc parsed " + resumed + " packets, a fresh one " + full);
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void AWindowInsideAnEarlierWindowOfTheSameTileIsServedWithoutAnotherWalk()
	{
		string dir = Jp2Fixtures.NewTemp("prog3");
		try
		{
			string f = Make(dir, 8192);
			using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				Stopwatch sw = Stopwatch.StartNew();
				int[] big = img.ReadWindow(0, 3900, 3900, 400, 300);
				double first = sw.Elapsed.TotalSeconds;
				Assert.Equal(0, img.Codestream.LargeTileCacheHits);
				sw.Restart();
				int[] inner = img.ReadWindow(0, 4000, 4000, 100, 80);
				double second = sw.Elapsed.TotalSeconds;
				Assert.Equal(1, img.Codestream.LargeTileCacheHits);
				for (int y = 0; y < 80; y++) for (int x = 0; x < 100; x++) Assert.Equal(big[(100 + y) * 400 + 100 + x], inner[y * 100 + x]);
				Assert.True(second < first / 2 + 0.05, "the window inside took " + F(second) + " s, the first " + F(first) + " s");
				// a window elsewhere needs its own walk, and gives the same samples as a read made on a fresh file
				int[] other = img.ReadWindow(0, 3000, 3100, 200, 100);
				Assert.Equal(1, img.Codestream.LargeTileCacheHits);
				J2kCodestream.ClearSharedCaches();
				using (Jp2Image fresh = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
				{
					Assert.True(other.SequenceEqual(fresh.ReadWindow(0, 3000, 3100, 200, 100)));
					Assert.True(inner.SequenceEqual(fresh.ReadWindow(0, 4000, 4000, 100, 80)));
				}
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void AnotherReaderOfTheSameFileReusesWhatTheFirstOneKeptSoTheAuditTheEstimateAndTheBuildWalkOnce()
	{
		string dir = Jp2Fixtures.NewTemp("prog5");
		try
		{
			string f = Make(dir, 8192);
			int[] a;
			using (Jp2Image first = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				a = first.ReadWindow(0, 3900, 3900, 400, 300);
				Assert.Equal(0, first.Codestream.LargeTileCacheHits);
			}
			Stopwatch sw = Stopwatch.StartNew();
			using (Jp2Image second = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				int[] b = second.ReadWindow(0, 3900, 3900, 400, 300);
				Assert.Equal(1, second.Codestream.LargeTileCacheHits);
				Assert.True(a.SequenceEqual(b));
			}
			J2kCodestream.ClearSharedCaches();
			using (Jp2Image third = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				Assert.True(a.SequenceEqual(third.ReadWindow(0, 3900, 3900, 400, 300)));
				Assert.Equal(0, third.Codestream.LargeTileCacheHits);
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void TheElevationSourceReportsOneProgressLineInThreePartsThatNeverGoBack()
	{
		string dir = Jp2Fixtures.NewTemp("prog4");
		try
		{
			string f = Make(dir, 8192);
			File.WriteAllText(Path.ChangeExtension(f, ".j2w"), "0.5\n0.0\n0.0\n-0.5\n350000.25\n6300000.25\n");
			File.Copy(Path.Combine(Jp2Fixtures.Dir, "formats", "worldfile.prj"), Path.ChangeExtension(f, ".prj"));
			List<double> seen = new List<double>();
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(f, new Jp2OpenOptions { IndexCacheFolder = "", Progress = v => { lock (seen) seen.Add(v); } }))
			{
				s.Sample();
			}
			Assert.True(seen.Count >= 2, "reports: " + seen.Count);
			for (int i = 1; i < seen.Count; i++) Assert.True(seen[i] >= seen[i - 1] - 1e-9, "the line went back from " + seen[i - 1] + " to " + seen[i]);
			Assert.All(seen, v => Assert.InRange(v, 0.0, 1.0));
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	// ---- the wiring of the Rhino windows and of the command line (compile-only code: its source is read) ----

	private static string Src(string rel) => File.ReadAllText(SourceTree.Path_(rel));

	[Fact]
	public void ThePipelinePassesTheIndexProgressFromTheRasterReaderToTheProgressOfTheBuildAndToTheWizardAudit()
	{
		string runner = Src("src/Terra.Pipeline/Terra.Pipeline/PipelineRunner.cs");
		Assert.Contains("Action<double>? onIndex = null", runner);
		Assert.Matches(@"fileKind == FileKind\.Jp2\) \? onIndex : null\)", runner);
		Assert.Contains("progress2.Step(\"jp2index\", f)", runner);
		string opener = Src("src/Terra.IO/Terra.IO/RasterOpener.cs");
		Assert.Contains("Progress = progress", opener);
		string source = Src("src/Terra.IO/Terra.IO/Jp2ElevationSource.cs");
		Assert.Contains("double[] phase = { 0.0, 0.04 }", source);
		Assert.Contains("Progress = mapped", source);
		string terrain = Src("src/Terra.Plugin/Terra.Plugin/Terrain.cs");
		Assert.Contains("Action<double> onIndex, CancellationToken ct", terrain);
		Assert.Contains("PipelineRunner.Prepare(i, ao, ct, onSource, onIndex)", terrain);
		string wizard = Src("src/Terra.UI/Terra.UI/TerrainWizard.cs");
		Assert.Contains("Func<Action<int, int>, Action<double>, CancellationToken, AuditReport?> work", wizard);
		Assert.Contains("Loc.F(\"work.jp2index\"", wizard);
		Assert.Contains("_auditOp.Report(t2, indexText, indexFraction)", wizard);
	}

	[Fact]
	public void TheWizardSessionShowsThePercentOfTheReadingAndCancelsItWhenTheWizardCloses()
	{
		string s = Src("src/Terra.Plugin/Terra.Plugin/WizardSession.cs");
		Assert.Contains("private int _indexPercent = -1;", s);
		Assert.Contains("Loc.F(\"wizard.session.p.jp2index\"", s);
		Assert.Contains("PipelineRunner.Prepare(snapshot, _audit, prepareCts.Token, null, delegate(double f)", s);
		Assert.Contains("Volatile.Write(ref _indexPercent, (int)(f * 100.0))", s);
		Assert.Matches(@"public void CancelReading\(\)\s*\{\s*_prepareCts\?\.Cancel\(\);", s);
		Assert.Matches(@"public void Dispose\(\)\s*\{\s*_prepareCts\?\.Cancel\(\);", s);
	}

	[Fact]
	public void TheCommandLineSaysWhatItIsReadingInsteadOfTheStageId()
	{
		string cli = Src("src/Terra.Cli/Cli.cs");
		Assert.Equal(3, Regex.Matches(cli, @"CliStage\.Word\(s\)", RegexOptions.CultureInvariant).Count);
		Assert.Contains("CliStage.Word(st)", Src("src/Terra.Cli/Terra.Cli/DataOpsCommands.cs"));
		string w = Src("src/Terra.Cli/CliStage.cs");
		Assert.Contains("Reading the JPEG 2000 index:", w);
		Assert.Contains("Lecture de l'index JPEG 2000 :", w);
	}

	[Fact]
	public void TheThreeNewTextsExistInEnglishAndFrenchAndTheStageWordMakesTheLineOfTheWizard()
	{
		foreach (string key in new[] { "stage.jp2index", "wizard.session.p.jp2index", "work.jp2index" })
		{
			Assert.Contains("\"" + key + "\"", Src("src/Terra.Core/Terra.Strings.Strings.en.json"));
			Assert.Contains("\"" + key + "\"", Src("src/Terra.Core/Terra.Strings.Strings.fr.json"));
		}
		bool french = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Equal("Reading the JPEG 2000 index:", StageText.Label("jp2index"));
			Assert.Equal("Reading the JPEG 2000 index: 37%, about 12 s left (Esc cancels)", StageText.Line("jp2index", 0.37, 7.0));
			Assert.Equal("Reading the JPEG 2000 index: 12 %", Localization.F("work.jp2index", "12"));
			Localization.French = true;
			Assert.Equal("Lecture de l'index JPEG 2000 : 12 %", Localization.F("work.jp2index", "12"));
		}
		finally { Localization.French = french; }
	}
}
