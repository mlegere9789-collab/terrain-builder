using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-5: the wizard's elevation source is read by one thread at a time, and its handles close only when nobody is reading.</summary>
public class SourceGateTests
{
	[Fact]
	public void ManyReadersNeverRunTogether()
	{
		var gate = new SourceGate();
		int inside = 0, most = 0, done = 0;
		Parallel.For(0, 60, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
		{
			Assert.True(gate.Run(() =>
			{
				int now = Interlocked.Increment(ref inside);
				int seen;
				while ((seen = Volatile.Read(ref most)) < now && Interlocked.CompareExchange(ref most, now, seen) != seen) { }
				Thread.Sleep(1);
				Interlocked.Decrement(ref inside);
				Interlocked.Increment(ref done);
			}, Timeout.Infinite));
		});
		Assert.Equal(60, done);
		Assert.Equal(1, most);
		Assert.Equal(1, gate.MostInside);
	}

	[Fact]
	public void ACallerThatCannotGetTheGateInTimeIsToldAndDoesNotRead()
	{
		var gate = new SourceGate();
		var started = new ManualResetEventSlim();
		var release = new ManualResetEventSlim();
		Task preview = Task.Run(() => gate.Run(() => { started.Set(); release.Wait(); }, Timeout.Infinite));
		Assert.True(started.Wait(5000));
		bool read = false;
		bool ran = gate.Run(() => read = true, 50); // the UI thread's estimate while the preview still holds the source
		Assert.False(ran);
		Assert.False(read);
		Assert.True(gate.Busy);
		release.Set();
		preview.Wait();
		Assert.False(gate.Busy);
		Assert.True(gate.Run(() => read = true, 50));
		Assert.True(read);
	}

	[Fact]
	public void RetiredCleanupRunsNowWhenIdle_andAfterTheLastReaderWhenBusy()
	{
		var gate = new SourceGate();
		var log = new List<string>();
		gate.Retire(() => log.Add("idle"));
		Assert.Equal(new[] { "idle" }, log);
		var started = new ManualResetEventSlim();
		var release = new ManualResetEventSlim();
		Task preview = Task.Run(() => gate.Run(() => { started.Set(); release.Wait(); log.Add("reader done"); }, Timeout.Infinite));
		Assert.True(started.Wait(5000));
		gate.Retire(() => log.Add("handles closed"));
		Assert.DoesNotContain("handles closed", log); // a preview is still reading: the handles stay open
		release.Set();
		preview.Wait();
		Assert.Equal(new[] { "idle", "reader done", "handles closed" }, log);
	}

	[Fact]
	public void ACleanupThatIsRetiredTwiceRunsEachOnce_andAThrowingReaderStillReleasesTheGate()
	{
		var gate = new SourceGate();
		int closed = 0;
		Assert.Throws<InvalidOperationException>(() => gate.Run(() => throw new InvalidOperationException("boom"), 100));
		Assert.False(gate.Busy);
		Assert.True(gate.Run(() => { }, 100));
		gate.Retire(() => closed++);
		gate.Retire(() => closed++);
		Assert.Equal(2, closed);
		gate.Run(() => { }, 100);
		Assert.Equal(2, closed);
	}

	[Fact]
	public void TheWizardSessionReadsThePreparedSourceOnlyThroughTheGate()
	{
		string t = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/WizardSession.cs"));
		Assert.DoesNotContain("_readLock", t);
		Assert.DoesNotContain("lock (_readLock)", t);
		foreach (string read in new[] { "Estimates.Quick(", "Estimates.Calibrated(", "QuickPlanner.Plan(", "AoiStatistics.Compute(", "PipelineRunner.RunPrepared(" })
		{
			int at = t.IndexOf(read, StringComparison.Ordinal);
			Assert.True(at > 0, read);
			int gate = Math.Max(t.LastIndexOf("Read(()", at, StringComparison.Ordinal), t.LastIndexOf("_gate.Run(", at, StringComparison.Ordinal));
			Assert.True(gate > 0 && at - gate < 400, read + " must run inside Read(...) or _gate.Run(...)");
		}
		// the handles of the source are closed through the gate, never directly while a preview may still be reading
		Assert.Contains("_gate.Retire(Free)", t);
		int dispose = t.IndexOf("public void Dispose()", StringComparison.Ordinal);
		Assert.Contains("_gate.Retire(", t.Substring(dispose));
		Assert.DoesNotMatch(@"_disposed = true;\s*DisposePrepared\(\);", t);
		foreach (string lang in new[] { "en", "fr" })
		{
			Assert.False(string.IsNullOrWhiteSpace(Localization.Table(lang)["wizard.session.busy"]));
		}
	}
}
