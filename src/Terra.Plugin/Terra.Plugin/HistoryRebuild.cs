using System;
using System.Linq;
using Rhino;
using Rhino.Geometry;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

internal static class HistoryRebuild
{
	private static readonly HistoryReplayPolicy Policy = new HistoryReplayPolicy();

	/// <summary>
	/// Rebuilds the terrain for a moved area curve. It runs on a worker thread with progress and Esc (NativeStage), never starts a second build while one runs, and builds a coarse
	/// preview instead of the full terrain once a full build has been too slow for a drag (AUD-2 m-8); TerrainUpdate gives the full build back.
	/// </summary>
	public static Mesh? Run(RhinoDoc doc, string jobId, string jobJson, Curve curve, string partName)
	{
		if (!Policy.TryBegin())
		{
			TerrainHistoryCommand.LastReplaySkipped = true; // Rhino called again from the message loop while the previous update runs: this one is skipped, the next position updates the terrain
			return null;
		}
		try
		{
			return Rebuild(doc, jobId, jobJson, curve.DuplicateCurve(), partName);
		}
		finally
		{
			Policy.End();
		}
	}

	private static Mesh? Rebuild(RhinoDoc doc, string jobId, string jobJson, Curve curve, string partName)
	{
		string partName2 = partName;
		try
		{
			Job job = Job.FromJson(jobJson);
			bool preview = Policy.UsePreview(jobId);
			ModelTransform modelTransform = Quick.StoredTransform(doc, jobId);
			if (!RhinoAoi.TryFromCurve(curve, modelTransform, doc.ModelAbsoluteTolerance, out Aoi aoi, out string error))
			{
				RhinoApp.WriteLine(Loc.F("history.areaError", error));
				return null;
			}
			job.Aoi = aoi;
			job.AcknowledgeAllWarnings = true;
			BuildRunner.PinOrigin(job, modelTransform);
			Job run = preview ? HistoryReplayPolicy.ToPreview(job) : job;
			AuditOptions audit = BuildRunner.AuditOptionsFor(doc);
			System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
			Mesh? mesh = NativeStage.Run(Loc.T("history.rebuilding"), delegate(WorkContext ctx)
			{
				using PipelineResult pipelineResult = PipelineRunner.Run(run, new Progress { Token = ctx.Token, Report = (stage, f) => ctx.Step(stage, (int)(f * 100.0), 100) }, audit);
				ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Name == partName2) ?? pipelineResult.Parts[0];
				RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate
				{
					RhinoApp.WriteLine(preview
						? Loc.F("history.previewDone", partName2)
						: Loc.F(pipelineResult.Verified ? "history.done.verified" : "history.done.unverified", partName2, modelPart.Verification?.StatusBadge ?? ""));
				}, Array.Empty<object>());
				return RhinoBuilders.ToMesh(modelPart, out bool _);
			}, discarded => discarded?.Dispose());
			if (!preview)
			{
				Policy.RecordFull(jobId, clock.Elapsed.TotalSeconds);
			}
			return mesh;
		}
		catch (OperationCanceledException)
		{
			RhinoApp.WriteLine(Loc.T("history.cancelled"));
			return null;
		}
		catch (Exception ex)
		{
			RhinoApp.WriteLine(Loc.F("history.failed", ex.Message));
			return null;
		}
		finally
		{
			curve.Dispose();
		}
	}
}
