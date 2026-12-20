using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using Terra.Core;
using Terra.IO;

namespace Terra.Pipeline;

public static class EstimateBench
{
	private static (double peak, double seconds, int faces) Measure(Job job)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();
		long peak;
		long num = (peak = GC.GetTotalMemory(forceFullCollection: true));
		bool run = true;
		Thread thread = new Thread((ThreadStart)delegate
		{
			while (run)
			{
				GC.Collect();
				peak = Math.Max(peak, GC.GetTotalMemory(forceFullCollection: false));
				Thread.Sleep(10);
			}
		});
		thread.Start();
		Stopwatch stopwatch = Stopwatch.StartNew();
		int item;
		using (PipelineResult pipelineResult = PipelineRunner.Run(job))
		{
			item = pipelineResult.Parts[0].Triangles.Length / 3;
		}
		double totalSeconds = stopwatch.Elapsed.TotalSeconds;
		run = false;
		thread.Join();
		return (peak: peak - num, seconds: totalSeconds, faces: item);
	}

	public static Job MakeJob(string tile, Aoi aoi, bool adaptive, double e)
	{
		Job job = new Job
		{
			Aoi = aoi,
			AcknowledgeAllWarnings = true
		};
		job.Sources.Add(new JobSource
		{
			Path = tile
		});
		job.Verify.AfterBuild = true;
		job.Verify.RebuildCheck = RebuildCheck.Off;
		job.Style.ContourInterval = 0.0;
		job.Surface.FaceBudget = 50000000L;
		if (adaptive)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
			job.Surface.MaxError = e;
		}
		return job;
	}

	public static EstimateBenchResult Run(string tile, Aoi aoi, bool adaptive, double e, Action<string>? log = null)
	{
		string tile2 = tile;
		Aoi aoi2 = aoi;
		Measure(MakeJob(tile2, aoi2, adaptive, e));
		(double, double, int) tuple = Measure(MakeJob(tile2, aoi2, adaptive, e));
		(double, double, int) tuple2 = Measure(MakeJob(tile2, aoi2, adaptive, e));
		double actualLiveBytes = Math.Max(tuple.Item1, tuple2.Item1);
		Stopwatch sw = Stopwatch.StartNew();
		List<IDisposable> item = PipelineRunner.Prepare(MakeJob(tile2, aoi2, adaptive, e)).handles;
		double tPrepare = sw.Elapsed.TotalSeconds;
		foreach (IDisposable item2 in item)
		{
			item2.Dispose();
		}
		double num = Math.Min(Time(), Time());
		long rebuildCheckMaxNodes = Estimates.RebuildCheckMaxNodes;
		Estimates.RebuildCheckMaxNodes = 0L;
		try
		{
			using GeoTiffSource src = new GeoTiffSource(tile2);
			Job job = MakeJob(tile2, aoi2, adaptive, e);
			BuildEstimate buildEstimate = Estimates.Quick(src, aoi2, job.Surface, job.Tin, solid: true, null, job.Solid);
			List<double> list = new List<double>();
			Estimates.CalibratedEstimate calibratedEstimate = null;
			for (int i = 0; i < 3; i++)
			{
				calibratedEstimate = Estimates.CalibratedDetail(src, aoi2, job.Surface, job.Tin, solid: true, 120000, null, job.Solid);
				list.Add(calibratedEstimate.Estimate.Seconds / num);
				if (log != null)
				{
					DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(39, 4);
					defaultInterpolatedStringHandler.AppendLiteral("attempt ");
					defaultInterpolatedStringHandler.AppendFormatted(i + 1);
					defaultInterpolatedStringHandler.AppendLiteral(": calibrated ");
					defaultInterpolatedStringHandler.AppendFormatted(calibratedEstimate.Estimate.Seconds, "F2");
					defaultInterpolatedStringHandler.AppendLiteral(" s vs actual ");
					defaultInterpolatedStringHandler.AppendFormatted(num, "F2");
					defaultInterpolatedStringHandler.AppendLiteral(" s (");
					defaultInterpolatedStringHandler.AppendFormatted(list[list.Count - 1], "F2");
					defaultInterpolatedStringHandler.AppendLiteral(")");
					log(defaultInterpolatedStringHandler.ToStringAndClear());
				}
				if (Math.Abs(list[list.Count - 1] - 1.0) <= 0.3)
				{
					break;
				}
				num = Math.Min(num, Time());
			}
			return new EstimateBenchResult(buildEstimate.Nodes, tuple.Item3, actualLiveBytes, num, buildEstimate.TotalFaces, buildEstimate.PeakMemoryBytes, buildEstimate.Seconds, calibratedEstimate.Estimate.TotalFaces, calibratedEstimate.Estimate.PeakMemoryBytes, calibratedEstimate.Estimate.Seconds, calibratedEstimate.SpeedFactor, list);
		}
		finally
		{
			Estimates.RebuildCheckMaxNodes = rebuildCheckMaxNodes;
		}
		double Time()
		{
			sw.Restart();
			using (PipelineRunner.Run(MakeJob(tile2, aoi2, adaptive, e)))
			{
			}
			return sw.Elapsed.TotalSeconds - tPrepare;
		}
	}
}
