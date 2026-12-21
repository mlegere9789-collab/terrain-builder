using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Pipeline;

namespace Terra.Bench;

/// <summary>
/// Performance and memory benchmarks with the fixed budgets of plan section 10.3.
///
///   dotnet run --project tests/Terra.Bench -c Release -- [--ci | --standard | --full] [--only estimate,cancel,scale,mosaic] [--json result.json]
///
///   --ci        the five estimate cases and the sizes the unit tests use (a few minutes in all)
///   --standard  (default) the CI sizes plus the 1 to 4 million node stages
///   --full      adds the larger estimate cases, the stages up to 4 million nodes with the adaptive TIN, and the streamed mosaics of plan GD8 (5 x 5 tiles = 100 million nodes and
///               12 x 12 tiles = 576 million nodes, 10.3 times the 55.9 million of the first data set): about ten minutes
///
/// The exit code is 0 when every budget holds, 3 when one is breached (the same code as `terra scale --gate`), 2 for a wrong command line.
/// AcceptanceBudgets: memory within +/-20 % and time within +/-30 % of the estimate (one time miss per mode is reported but tolerated on a machine that is shared with other work, as the
/// automated test does; this program prints it), faces exact for a grid and +/-15 % for an adaptive mesh, cancellation within 1 s, stage exponent at most 1.25.
/// </summary>
public static class Program
{
	// what the estimate part measured, written to the JSON file for the unit test that judges the times in this fresh process
	private static readonly List<double> TimeRatios = new List<double>();

	private static bool _noisy;

	private static string _noisyNote = "";

	private static int _timeMisses;

	public static int Main(string[] args)
	{
		string mode = args.Contains("--full") ? "full" : args.Contains("--ci") ? "ci" : "standard";
		string only = ArgValue(args, "--only");
		string json = ArgValue(args, "--json");
		foreach (string a in args)
		{
			if (a.StartsWith("--", StringComparison.Ordinal) && !new[] { "--ci", "--standard", "--full", "--only", "--json" }.Contains(a))
			{
				Console.Error.WriteLine("unknown option " + a + "; usage: dotnet run --project tests/Terra.Bench -c Release -- [--ci | --standard | --full] [--only estimate,cancel,scale,mosaic] [--json file]");
				return 2;
			}
		}
		HashSet<string> parts = new HashSet<string>((only ?? "estimate,cancel,scale,mosaic").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.Ordinal);
		List<string> breaches = new List<string>();
		StringBuilder report = new StringBuilder();
		void Say(string s)
		{
			Console.WriteLine(s);
			report.AppendLine(s);
		}
		Say("Terra.Bench " + mode + "; budgets: memory +/-" + (AcceptanceBudgets.MemoryTolerance * 100).ToString("0", CultureInfo.InvariantCulture) + " %, time +/-" + (AcceptanceBudgets.TimeTolerance * 100).ToString("0", CultureInfo.InvariantCulture) + " %, adaptive faces +/-" + (AcceptanceBudgets.AdaptiveFaceTolerance * 100).ToString("0", CultureInfo.InvariantCulture) + " %, cancel " + AcceptanceBudgets.CancelSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, stage exponent " + AcceptanceBudgets.MaxExponent.ToString("0.00", CultureInfo.InvariantCulture));
		if (AcceptanceBudgets.MachineIsBusy(out string busy))
		{
			Say("NOTE: the machine is busy with other work (" + busy + "): the time ratios below are inflated by that work; run this program on a quiet machine for the figures that count.");
		}
		Say(Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture) + " logical processors, " + System.Runtime.InteropServices.RuntimeInformation.OSDescription + ", " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
		string work = Path.Combine(Path.GetTempPath(), "terra-bench-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			Directory.CreateDirectory(work);
			if (parts.Contains("estimate"))
			{
				RunEstimates(work, mode, Say, breaches);
			}
			if (parts.Contains("cancel"))
			{
				RunCancel(work, mode, Say, breaches);
			}
			if (parts.Contains("scale"))
			{
				RunScale(mode, Say, breaches);
			}
			if (parts.Contains("mosaic") && mode != "ci")
			{
				RunMosaics(mode, Say, breaches);
			}
		}
		finally
		{
			try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
		}
		Say(breaches.Count == 0 ? "ALL BUDGETS HOLD" : breaches.Count.ToString(CultureInfo.InvariantCulture) + " BUDGET(S) BREACHED:");
		foreach (string b in breaches)
		{
			Say("  - " + b);
		}
		if (json != null)
		{
			File.WriteAllText(json, "{\n  \"mode\": \"" + mode + "\",\n  \"timeMisses\": " + _timeMisses.ToString(CultureInfo.InvariantCulture) + ",\n  \"noisy\": " + (_noisy ? "true" : "false") + ",\n  \"noisyNote\": \"" + _noisyNote.Replace("\"", "'") + "\",\n  \"timeRatios\": [" + string.Join(", ", TimeRatios.Select(x => x.ToString("0.000", CultureInfo.InvariantCulture))) + "],\n  \"breaches\": [" + string.Join(", ", breaches.Select(b => "\"" + b.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")) + "],\n  \"ok\": " + (breaches.Count == 0 ? "true" : "false") + "\n}\n", new UTF8Encoding(false));
		}
		return breaches.Count == 0 ? 0 : 3;
	}

	private static string ArgValue(string[] a, string name)
	{
		int i = Array.IndexOf(a, name);
		return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
	}

	private static void RunEstimates(string work, string mode, Action<string> say, List<string> breaches)
	{
		say("");
		say("== Estimate against the build (plan 10.3: memory +/-20 %, time +/-30 %; faces)");
		int timeMisses = 0;
		int rows = 0;
		var probe = new AcceptanceBudgets.LoadProbe();
		void One(string tile, Terra.Core.Aoi aoi, AcceptanceBudgets.EstimateCase c)
		{
			probe.Sample();
			AcceptanceBudgets.EstimateRow r = AcceptanceBudgets.MeasureEstimate(tile, aoi, c, s => say("    " + s));
			probe.Sample();
			TimeRatios.Add(r.CalibratedTimeRatio);
			rows++;
			say("  " + r);
			if (!r.FacesInBudget(r.CalibratedFaces)) breaches.Add(c.Name + ": calibrated faces " + r.CalibratedFaces.ToString(CultureInfo.InvariantCulture) + " against " + r.ActualFaces.ToString(CultureInfo.InvariantCulture));
			if (!r.FacesInBudget(r.QuickFaces)) breaches.Add(c.Name + ": live (quick) faces " + r.QuickFaces.ToString(CultureInfo.InvariantCulture) + " against " + r.ActualFaces.ToString(CultureInfo.InvariantCulture));
			if (!r.MemoryInBudget(r.CalibratedMemoryRatio)) breaches.Add(c.Name + ": calibrated memory ratio " + r.CalibratedMemoryRatio.ToString("0.00", CultureInfo.InvariantCulture));
			if (!r.TimeInBudget(r.CalibratedTimeRatio)) { timeMisses++; say("  time miss: " + c.Name + " ratio " + r.CalibratedTimeRatio.ToString("0.00", CultureInfo.InvariantCulture)); }
		}
		string tutorial = AcceptanceBudgets.TutorialTile();
		bool ci = mode == "ci";
		if (tutorial != null)
		{
			using (Terra.IO.GeoTiffSource src = new Terra.IO.GeoTiffSource(tutorial))
			{
				foreach (AcceptanceBudgets.EstimateCase c in ci ? AcceptanceBudgets.CiCases(false) : AcceptanceBudgets.TutorialEstimateCases)
				{
					One(tutorial, AcceptanceBudgets.CentreArea(src.Info, c.Side), c);
				}
			}
		}
		else
		{
			say("  (the tutorial tile is not here: run this program inside a checkout of the repository to include the real-terrain cases)");
		}
		List<AcceptanceBudgets.EstimateCase> cases = new List<AcceptanceBudgets.EstimateCase>(ci ? AcceptanceBudgets.CiCases(true) : AcceptanceBudgets.CiEstimateCases);
		if (mode == "full")
		{
			cases.AddRange(AcceptanceBudgets.FullEstimateCases);
		}
		int side = cases.Max(c => c.Side) + 100;
		string synthetic = AcceptanceBudgets.WriteTile(work, "estimate-tile", side, side);
		foreach (AcceptanceBudgets.EstimateCase c in cases)
		{
			One(synthetic, AcceptanceBudgets.CentreArea(side, side, c.Side), c);
		}
		_timeMisses = timeMisses;
		_noisy = probe.Noisy(out _noisyNote);
		if (_noisy) say("  NOTE: other work disturbed the measurement (" + _noisyNote + "): the time ratios above are inflated by it.");
		if (timeMisses > 1) breaches.Add(timeMisses.ToString(CultureInfo.InvariantCulture) + " of " + rows.ToString(CultureInfo.InvariantCulture) + " calibrated time estimates are outside +/-30 % (one miss is tolerated on a machine shared with other work)");
	}

	private static void RunCancel(string work, string mode, Action<string> say, List<string> breaches)
	{
		say("");
		say("== Cancellation latency (plan 10.3: at most 1 s)");
		int side = mode == "full" ? 3000 : 1800;
		string tile = AcceptanceBudgets.WriteTile(work, "cancel-tile", side, side);
		var aoi = AcceptanceBudgets.CentreArea(side, side, side - 100);
		foreach (int delay in new[] { 100, 400, 900, 1500 })
		{
			AcceptanceBudgets.CancelRow r = AcceptanceBudgets.MeasureCancel(tile, aoi, false, 0.0, delay);
			say("  cancel requested after " + delay.ToString(CultureInfo.InvariantCulture) + " ms: " + (r.Cancelled ? "stopped " + r.LatencySeconds.ToString("0.000", CultureInfo.InvariantCulture) + " s later" : "the build had ended after " + r.BuildSecondsWhenNotCancelled.ToString("0.00", CultureInfo.InvariantCulture) + " s (area too small for this delay)"));
			if (r.Cancelled && r.LatencySeconds > AcceptanceBudgets.CancelSeconds) breaches.Add("cancel after " + delay.ToString(CultureInfo.InvariantCulture) + " ms took " + r.LatencySeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s to stop");
		}
	}

	private static void RunScale(string mode, Action<string> say, List<string> breaches)
	{
		say("");
		say("== Scalability of the stages (plan 10.3: no stage worse than n log n; exponent <= " + AcceptanceBudgets.MaxExponent.ToString("0.00", CultureInfo.InvariantCulture) + ")");
		int[] sides = mode == "ci" ? new[] { 250, 500, 1000 } : mode == "full" ? new[] { 250, 500, 1000, 2000 } : new[] { 250, 500, 1000, 1500 };
		foreach (ScaleStage s in AcceptanceBudgets.MeasureStages(sides, mode == "full" ? 1500 : 1000, x => say("    " + x)))
		{
			say("  " + s);
			if (!s.PassesAt(AcceptanceBudgets.MaxExponent)) breaches.Add("stage '" + s.Name + "' scales with exponent " + s.Exponent.ToString("0.00", CultureInfo.InvariantCulture));
		}
	}

	private static void RunMosaics(string mode, Action<string> say, List<string> breaches)
	{
		say("");
		say("== Streamed mosaics (plan GD8; the first data set has " + AcceptanceBudgets.LargestExpectedNodes.ToString("N0", CultureInfo.InvariantCulture) + " nodes, scalability is judged at ten times that)");
		List<(int a, int d)> sizes = new List<(int, int)> { (3, 3) };
		if (mode == "full")
		{
			sizes.Add((5, 5));
			sizes.Add((12, 12));
		}
		foreach ((int a, int d) in sizes)
		{
			var (r, equal) = AcceptanceBudgets.MeasureMosaic(a, d, sensitivity: mode == "full", x => say("    " + x));
			say("  " + a.ToString(CultureInfo.InvariantCulture) + " x " + d.ToString(CultureInfo.InvariantCulture) + " tiles: " + r.Nodes.ToString("N0", CultureInfo.InvariantCulture) + " nodes, census " + r.CensusSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, window build " + r.WindowBuildSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, peak working set " + (r.PeakWorkingSetBytes / 1048576).ToString(CultureInfo.InvariantCulture) + " MB, census equals the direct evaluation: " + (equal ? "yes" : "NO"));
			if (!equal) breaches.Add(a.ToString(CultureInfo.InvariantCulture) + " x " + d.ToString(CultureInfo.InvariantCulture) + " mosaic: the census differs from the direct evaluation of the surface");
			if (!r.WindowVerified) breaches.Add(a.ToString(CultureInfo.InvariantCulture) + " x " + d.ToString(CultureInfo.InvariantCulture) + " mosaic: the window build was not verified");
		}
	}
}
