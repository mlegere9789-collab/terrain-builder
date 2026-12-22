using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;

namespace Terra.Bench;

/// <summary>
/// The acceptance thresholds of plan section 10.3 (the performance rows) and the code that measures them. One file, used twice: by the benchmark project (<c>dotnet run --project tests/Terra.Bench</c>,
/// with the large sizes) and, linked into the unit-test project, by the automated tests that keep the CI-size cases under three minutes in total.
/// The measuring code calls the product (EstimateBench, PipelineRunner, ScalingBench); the budgets below are the plan's numbers and nothing else.
/// </summary>
public static class AcceptanceBudgets
{
	/// <summary>Plan 10.3 "Peak memory vs estimate": within +/-20 %.</summary>
	public const double MemoryTolerance = 0.20;

	/// <summary>
	/// The live-heap sampler reads what is alive at its samples; in a test host that has run thousands of tests the garbage and the heap budget left by them move the actual
	/// figure (the tutorial's 601 x 601 grid: 120.9 MB in a fresh process, ratio 1.05; 104.9 MB late in the net48 suite, ratio 1.21). The suite therefore allows 30 % in its
	/// long process, and the plan's 20 % is judged in a fresh process (the benchmark program, run by CalibratedTimeEstimatesHoldInAFreshProcess).
	/// </summary>
	public const double LongProcessMemoryTolerance = 0.30;

	/// <summary>Plan 10.3 "Time vs estimate": within +/-30 % on a calibrated machine.</summary>
	public const double TimeTolerance = 0.30;

	/// <summary>The face count of an adaptive mesh is estimated from a pilot TIN: within +/-15 % (docs/recovered_1.0.0/ESTIMATE_ACCURACY.md). An exact grid's face count is exact.</summary>
	public const double AdaptiveFaceTolerance = 0.15;

	/// <summary>Plan 10.3 "Cancellation latency": at most 1 s.</summary>
	public const double CancelSeconds = 1.0;

	/// <summary>Plan 10.3 "Scalability": no stage worse than linear-times-log; the fitted exponent of time over nodes may not exceed this (n log n is about 1.08 locally).</summary>
	public const double MaxExponent = ScalingBench.MaxExponent;

	/// <summary>Plan 3.1 / 9.1: the 14-tile mosaic of the first data set has 55.9 million nodes; scalability is judged at ten times that.</summary>
	public const long LargestExpectedNodes = 55_900_000L;

	/// <summary>Below this live heap (bytes) the sampler noise (+/-3 MB) is larger than 15 % of the number, so a memory ratio says nothing.</summary>
	public const double SmallLiveHeapBytes = 20_000_000.0;

	/// <summary>
	/// True when other work is keeping the machine busy enough to make times meaningless (the 1-minute load average is above 1.5 runnable tasks per logical processor; read from /proc/loadavg, so on other
	/// systems it is always false). A ratio of two times measured then says what the other programs did, not what the code did: the callers still print it, but do not judge it.
	/// </summary>
	public static bool MachineIsBusy(out string note)
	{
		note = "";
		try
		{
			const string path = "/proc/loadavg";
			if (File.Exists(path))
			{
				double l1 = double.Parse(File.ReadAllText(path).Split(' ')[0], CultureInfo.InvariantCulture);
				if (l1 > 1.5 * Environment.ProcessorCount)
				{
					note = "load average " + l1.ToString("0.0", CultureInfo.InvariantCulture) + " on " + Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture) + " logical processors";
					return true;
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is FormatException || ex is IndexOutOfRangeException || ex is UnauthorizedAccessException)
		{
		}
		return false;
	}

	/// <summary>
	/// Detects, from the inside, that other work disturbed the measurements of a test: a fixed single-threaded computation is timed before, between and after the measured runs; when the slowest sample
	/// is more than 1.4 times the fastest, the processor was shared during the test (the load average of <see cref="MachineIsBusy"/> lags by a minute and misses short bursts). Times measured then are
	/// printed and not judged.
	/// </summary>
	public sealed class LoadProbe
	{
		private readonly List<double> _t = new List<double>();

		public void Sample()
		{
			Stopwatch sw = Stopwatch.StartNew();
			double x = 0.0;
			for (int i = 1; i < 30_000_000; i++)
			{
				x += Math.Sqrt(i);
			}
			if (x < 0.0)
			{
				throw new InvalidOperationException();
			}
			_t.Add(sw.Elapsed.TotalSeconds);
		}

		public bool Noisy(out string note)
		{
			note = "";
			if (MachineIsBusy(out string busy))
			{
				note = busy;
				return true;
			}
			if (_t.Count >= 2 && _t.Max() > 1.4 * _t.Min())
			{
				note = "a fixed computation took between " + _t.Min().ToString("0.000", CultureInfo.InvariantCulture) + " s and " + _t.Max().ToString("0.000", CultureInfo.InvariantCulture) + " s during the test (" + _t.Count.ToString(CultureInfo.InvariantCulture) + " samples)";
				return true;
			}
			return false;
		}
	}

	public static bool Within(double ratio, double tolerance)
	{
		return !double.IsNaN(ratio) && Math.Abs(ratio - 1.0) <= tolerance;
	}

	/// <summary>
	/// A terrain-like analytic surface: seven octaves of rolling hills from 400 m down to 6 m wavelength with amplitudes that halve at each octave (20 m to 0.3 m), so that the detail of a mesh grows
	/// smoothly with the error bound, as it does on real ground. (The plain test surface of <see cref="ScalingBench.Surface"/> carries a 5 cm ripple that sits exactly at a typical error bound: a knife-edge
	/// for any adaptive-mesh estimate, not a terrain.)
	/// </summary>
	public static double Terrain(double x, double y)
	{
		double z = 100.0;
		double amp = 20.0;
		double wave = 400.0;
		double phase = 0.0;
		for (int octave = 0; octave < 7; octave++)
		{
			double k = 2.0 * Math.PI / wave;
			double a = 0.7071 * k;
			z += amp * Math.Sin(k * x * 0.8660 + a * y + phase) * Math.Cos(k * y * 0.9 - a * x * 0.6 + 1.7 * phase);
			amp *= 0.5;
			wave /= 1.9;
			phase += 0.77;
		}
		return z;
	}

	/// <summary>An analytic terrain with detail at several scales, written as a GeoTIFF of <paramref name="cols"/> x <paramref name="rows"/> nodes of 0.5 m (a labelled synthetic fixture, in a WGS 84 / UTM zone 31N frame).</summary>
	public static string WriteTile(string folder, string name, int cols, int rows)
	{
		Directory.CreateDirectory(folder);
		GridInfo info = SyntheticInfo(cols, rows);
		AnalyticSource src = new AnalyticSource(info, Terrain, null, name);
		string path = Path.Combine(folder, name + ".tif");
		GeoTiffWriter.Write(path, src, new GridWindow(0, 0, cols, rows));
		return path;
	}

	/// <summary>A rectangular area of interest of <paramref name="side"/> nodes in the middle of a grid.</summary>
	public static Aoi CentreArea(GridInfo g, int side)
	{
		side = Math.Min(side, Math.Min(g.Cols, g.Rows));
		int c0 = (g.Cols - side) / 2;
		int r0 = (g.Rows - side) / 2;
		return Aoi.Rect(g.X(c0), g.Y(r0 + side - 1), g.X(c0 + side - 1), g.Y(r0));
	}

	/// <summary>The frame of the tiles written by <see cref="WriteTile"/>.</summary>
	public static GridInfo SyntheticInfo(int cols, int rows) => new GridInfo(500000.0, 4500000.0, 0.5, -0.5, cols, rows, -9999f, "EPSG:32631", "");

	public static Aoi CentreArea(int tileCols, int tileRows, int side) => CentreArea(SyntheticInfo(tileCols, tileRows), side);

	/// <summary>One estimate case: the area, the surface mode and its error bound.</summary>
	public sealed record EstimateCase(string Name, int Side, bool Adaptive, double MaxError);

	/// <summary>The cases of the CI-size run (each takes a few seconds): two exact grids and two adaptive meshes.</summary>
	public static readonly EstimateCase[] CiEstimateCases =
	{
		new EstimateCase("exact 401 x 401", 401, false, 0.0),
		new EstimateCase("exact 601 x 601", 601, false, 0.0),
		new EstimateCase("adaptive 501 x 501 e=0.05", 501, true, 0.05),
		new EstimateCase("adaptive 601 x 601 e=0.10", 601, true, 0.10),
	};

	/// <summary>
	/// Cases on REAL terrain: the 300 m test tile of the repository (601 x 601 nodes of 0.5 m, a hillside with a building; tests/data/e1027). They are the same kind of area as the held-out areas
	/// of docs/recovered_1.0.0/ESTIMATE_ACCURACY.md, on data every checkout has.
	/// </summary>
	public static readonly EstimateCase[] TutorialEstimateCases =
	{
		new EstimateCase("tutorial exact 601 x 601", 601, false, 0.0),
		new EstimateCase("tutorial exact 451 x 451", 451, false, 0.0),
		new EstimateCase("tutorial adaptive 601 x 601 e=0.03", 601, true, 0.03),
		new EstimateCase("tutorial adaptive 501 x 501 e=0.05", 501, true, 0.05),
		new EstimateCase("tutorial adaptive 551 x 551 e=0.10", 551, true, 0.10),
	};

	/// <summary>The cases the unit tests run (five measurements, about a minute on a quiet machine); the benchmark program runs all of the cases above.</summary>
	public static IEnumerable<EstimateCase> CiCases(bool synthetic)
	{
		string[] names = synthetic
			? new[] { "exact 401 x 401", "adaptive 501 x 501 e=0.05" }
			: new[] { "tutorial exact 601 x 601", "tutorial adaptive 501 x 501 e=0.05", "tutorial adaptive 551 x 551 e=0.10" };
		return (synthetic ? CiEstimateCases : TutorialEstimateCases).Where(c => names.Contains(c.Name));
	}

	/// <summary>The path of the tutorial tile when this program or test runs inside a checkout of the repository; null elsewhere.</summary>
	public static string TutorialTile()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		if (d == null)
		{
			return null;
		}
		string p = Path.Combine(d, "tests", "data", "e1027", "E-1027_MNT_300m.tif");
		return File.Exists(p) ? p : null;
	}

	/// <summary>The larger cases of the benchmark project.</summary>
	public static readonly EstimateCase[] FullEstimateCases =
	{
		new EstimateCase("exact 801 x 801", 801, false, 0.0),
		new EstimateCase("exact 1201 x 1201", 1201, false, 0.0),
		new EstimateCase("adaptive 801 x 801 e=0.03", 801, true, 0.03),
		new EstimateCase("adaptive 1201 x 1201 e=0.08", 1201, true, 0.08),
	};

	/// <summary>The estimate of one case against what the build really did (faces, live heap, seconds), through the product's own benchmark.</summary>
	public sealed class EstimateRow
	{
		public EstimateCase Case;

		public long ActualFaces;

		public double ActualLiveBytes;

		public double ActualSeconds;

		public long QuickFaces;

		public double QuickMemoryRatio;

		public double QuickTimeRatio;

		public long CalibratedFaces;

		public double CalibratedMemoryRatio;

		public double CalibratedTimeRatio;

		public double FaceRatio(long estimated) => ActualFaces == 0 ? double.NaN : (double)estimated / ActualFaces;

		public bool FacesInBudget(long estimated)
		{
			return Case.Adaptive ? Within(FaceRatio(estimated), AdaptiveFaceTolerance) : estimated == ActualFaces;
		}

		/// <summary>Memory is judged only above <see cref="SmallLiveHeapBytes"/> (below it the live-heap sampler's noise dominates).</summary>
		public bool MemoryInBudget(double ratio) => ActualLiveBytes < SmallLiveHeapBytes || Within(ratio, MemoryTolerance);

		/// <summary>The same judgement inside the long test process: <see cref="LongProcessMemoryTolerance"/>. The plan's tolerance is judged in a fresh process.</summary>
		public bool MemoryInBudgetInLongProcess(double ratio) => ActualLiveBytes < SmallLiveHeapBytes || Within(ratio, LongProcessMemoryTolerance);

		public bool TimeInBudget(double ratio) => Within(ratio, TimeTolerance);

		public override string ToString()
		{
			return string.Format(CultureInfo.InvariantCulture, "{0,-30} faces actual {1,9:N0} quick {2,9:N0} calibrated {3,9:N0} | memory actual {4,6:F1} MB ratio quick {5:F2} calibrated {6:F2} | time actual {7,6:F2} s ratio quick {8:F2} calibrated {9:F2}",
				Case.Name, ActualFaces, QuickFaces, CalibratedFaces, ActualLiveBytes / 1048576.0, QuickMemoryRatio, CalibratedMemoryRatio, ActualSeconds, QuickTimeRatio, CalibratedTimeRatio);
		}
	}

	public static EstimateRow MeasureEstimate(string tile, int tileCols, int tileRows, EstimateCase c, Action<string> log = null)
	{
		return MeasureEstimate(tile, CentreArea(tileCols, tileRows, c.Side), c, log);
	}

	public static EstimateRow MeasureEstimate(string tile, Aoi aoi, EstimateCase c, Action<string> log = null)
	{
		EstimateBenchResult r = EstimateBench.Run(tile, aoi, c.Adaptive, c.MaxError, log);
		return new EstimateRow
		{
			Case = c,
			ActualFaces = r.ActualFaces,
			ActualLiveBytes = r.ActualLiveBytes,
			ActualSeconds = r.ActualSeconds,
			QuickFaces = r.QuickFaces,
			QuickMemoryRatio = r.QuickMemoryRatio,
			QuickTimeRatio = r.QuickSeconds / r.ActualSeconds,
			CalibratedFaces = r.CalibratedFaces,
			CalibratedMemoryRatio = r.CalibratedMemoryRatio,
			CalibratedTimeRatio = r.BestTimeRatio,
		};
	}

	/// <summary>The time from the cancel request to the end of a build, for one cancel delay.</summary>
	public sealed record CancelRow(int DelayMilliseconds, double LatencySeconds, bool Cancelled, double BuildSecondsWhenNotCancelled);

	/// <summary>
	/// Starts a verified build of <paramref name="aoi"/>, requests cancellation <paramref name="delayMs"/> after the start and measures how long the build takes to stop.
	/// A build that ends before the request (too small an area for the delay) is reported as not cancelled and says how long it took.
	/// </summary>
	public static CancelRow MeasureCancel(string tile, Aoi aoi, bool adaptive, double maxError, int delayMs)
	{
		Job job = EstimateBench.MakeJob(tile, aoi, adaptive, maxError);
		using (CancellationTokenSource cts = new CancellationTokenSource())
		{
			Stopwatch build = Stopwatch.StartNew();
			Task<bool> task = Task.Run(() =>
			{
				using (Cancel.Scope(cts.Token))
				{
					try
					{
						using (PipelineRunner.Run(job))
						{
						}
						return false;
					}
					catch (OperationCanceledException)
					{
						return true;
					}
				}
			});
			if (task.Wait(delayMs))
			{
				return new CancelRow(delayMs, 0.0, false, build.Elapsed.TotalSeconds);
			}
			Stopwatch since = Stopwatch.StartNew();
			cts.Cancel();
			bool cancelled = task.GetAwaiter().GetResult();
			return new CancelRow(delayMs, since.Elapsed.TotalSeconds, cancelled, cancelled ? 0.0 : build.Elapsed.TotalSeconds);
		}
	}

	/// <summary>The fitted exponents of the stage times at the given sizes (nodes per side); <see cref="ScalingBench"/> does the work.</summary>
	public static List<ScaleStage> MeasureStages(int[] sides, int adaptiveMaxSide, Action<string> log = null)
	{
		return ScalingBench.RunStages(sides, adaptiveMaxSide, log);
	}

	/// <summary>A streamed synthetic mosaic of <paramref name="across"/> x <paramref name="down"/> tiles of 2,000 x 2,000 nodes: its census must equal the direct evaluation of the analytic surface at every node.</summary>
	public static (MosaicScaleResult result, bool censusEqualsDirect) MeasureMosaic(int across, int down, bool sensitivity, Action<string> log = null)
	{
		MosaicScaleResult r = ScalingBench.RunMosaic(across, down, sensitivity, log);
		var d = ScalingBench.DirectCensus(across, down);
		bool equal = r.Valid == d.valid && r.NoData == d.nodata && r.Min == d.min && r.Max == d.max && r.BitChecksum == d.bits;
		return (r, equal);
	}
}
