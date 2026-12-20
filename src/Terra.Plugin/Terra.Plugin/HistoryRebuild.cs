using System;
using System.Linq;
using Rhino;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

internal static class HistoryRebuild
{
	public static Mesh? Run(RhinoDoc doc, string jobId, string jobJson, Curve curve, string partName)
	{
		string partName2 = partName;
		try
		{
			Job job = Job.FromJson(jobJson);
			ModelTransform modelTransform = Quick.StoredTransform(doc, jobId);
			if (!RhinoAoi.TryFromCurve(curve, modelTransform, doc.ModelAbsoluteTolerance, out Aoi aoi, out string error))
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.HistoryRebuild.1", error));
				return null;
			}
			job.Aoi = aoi;
			job.AcknowledgeAllWarnings = true;
			BuildRunner.PinOrigin(job, modelTransform);
			using PipelineResult pipelineResult = PipelineRunner.Run(job, null, BuildRunner.AuditOptionsFor(doc));
			ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Name == partName2) ?? pipelineResult.Parts[0];
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.HistoryRebuild.2", partName2, (pipelineResult.Verified ? Terra.Core.Localization.T("cmd.hist.verified") : Terra.Core.Localization.F("cmd.hist.notverified", (modelPart.Verification?.StatusBadge ?? Terra.Core.Localization.T("cmd.hist.noverification"))))));
			bool doublePrecision;
			return RhinoBuilders.ToMesh(modelPart, out doublePrecision);
		}
		catch (Exception ex) when (!(ex is OperationCanceledException))
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.HistoryRebuild.3", ex.Message));
			return null;
		}
	}
}
