using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-16: in the full parallel run the heavy synchronous tests (figures, rendering) keep every thread of the pool busy and trivial asynchronous tests wait behind them for minutes
/// (152 s for a test that takes under a millisecond alone). The pool is given enough threads to start at once when the process starts, so an asynchronous continuation never waits for the
/// pool to grow by one thread per half second.
/// </summary>
internal static class ThreadPoolSetup
{
	internal const int MinThreads = 64;

	[ModuleInitializer]
	internal static void Init()
	{
		ThreadPool.GetMinThreads(out int workers, out int io);
		ThreadPool.SetMinThreads(Math.Max(workers, MinThreads), Math.Max(io, MinThreads));
	}
}

public sealed class ThreadPoolSetupTests
{
	[Fact]
	public void TheTestProcessStartsWithEnoughPoolThreadsForAsynchronousTestsNextToHeavyOnes()
	{
		ThreadPool.GetMinThreads(out int workers, out int io);
		Assert.True(workers >= ThreadPoolSetup.MinThreads, "worker threads: " + workers);
		Assert.True(io >= ThreadPoolSetup.MinThreads, "io threads: " + io);
	}

	[Fact]
	public void TheTimingTestMeasuresTheEstimatorBeforeAndAfterTheRendersAndRetries()
	{
		string text = System.IO.File.ReadAllText(System.IO.Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "tests", "Terra.Tests.Unit", "Render", "RenderTimingTests.cs"));
		Assert.Contains("attempt < 3", text);
		Assert.Contains("Math.Max(best, Calibrate())", text);
		// the bounds themselves are not weakened: a factor of 3.5 on a quiet machine, 12 at most on a loaded one
		Assert.Contains("12.0 / 3.5", text);
		Assert.Contains("3.5 * wide", text);
	}
}
