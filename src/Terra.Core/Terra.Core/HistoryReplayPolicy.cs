using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>
/// How a terrain that is tied to its area curve by Rhino's history is rebuilt when the curve is moved. Rhino calls the replay on the UI thread for every position of the curve, so a full
/// rebuild of a big terrain on each call freezes Rhino. The first replay of a job is a full build and its duration is remembered; when a full build took longer than the budget
/// the next replays build a coarse preview (error-bounded TIN with ten times the error, no solid, no verification, no contours) that is fast, and the person refines it with TerrainUpdate.
/// (The decision and the preview settings have no Rhino in them; the Rhino shell does the work on a worker thread with Esc, through NativeStage.)
/// </summary>
public sealed class HistoryReplayPolicy
{
	/// <summary>A full build that takes longer than this many seconds makes the following replays previews.</summary>
	public const double BudgetSeconds = 1.5;

	private readonly Dictionary<string, double> _lastFull = new Dictionary<string, double>(StringComparer.Ordinal);

	private readonly object _lock = new object();

	/// <summary>True when the next replay of the job should be a preview.</summary>
	public bool UsePreview(string jobId)
	{
		lock (_lock)
		{
			return _lastFull.TryGetValue(jobId ?? "", out double s) && s > BudgetSeconds;
		}
	}

	/// <summary>Remembers how long a full build took.</summary>
	public void RecordFull(string jobId, double seconds)
	{
		lock (_lock)
		{
			_lastFull[jobId ?? ""] = seconds;
		}
	}

	/// <summary>Forgets the job (a new full build is wanted again).</summary>
	public void Forget(string jobId)
	{
		lock (_lock)
		{
			_lastFull.Remove(jobId ?? "");
		}
	}

	/// <summary>A copy of the job with the settings of a fast preview. The original is not changed.</summary>
	public static Job ToPreview(Job full)
	{
		Job j = Job.FromJson(full.ToJson());
		j.AcknowledgeAllWarnings = true;
		j.Solid.Enabled = false;
		j.Verify.AfterBuild = false;
		j.Style.ContourInterval = 0.0;
		j.Surface.Mode = SurfaceMode.AdaptiveTin;
		j.Surface.MaxError = Math.Max(0.5, full.Surface.MaxError * 10.0);
		j.Tin.ErrorMode = TinErrorMode.Absolute;
		j.Tin.Lod = new LodOptions { Enabled = false };
		return j;
	}

	/// <summary>True while a replay is running: Rhino may call again from the message loop and the second call must wait for the next update instead of starting a second build.</summary>
	public bool Running { get; private set; }

	/// <summary>Takes the "running" flag. Returns false when a replay is already running.</summary>
	public bool TryBegin()
	{
		lock (_lock)
		{
			if (Running)
			{
				return false;
			}
			Running = true;
			return true;
		}
	}

	public void End()
	{
		lock (_lock)
		{
			Running = false;
		}
	}
}
