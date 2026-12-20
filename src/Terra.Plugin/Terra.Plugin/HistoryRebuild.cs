using Terra.UI;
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
				RhinoApp.WriteLine(Loc.T("cmd.historyrebuild.01") + error);
				return null;
			}
			job.Aoi = aoi;
			job.AcknowledgeAllWarnings = true;
			BuildRunner.PinOrigin(job, modelTransform);
			using PipelineResult pipelineResult = PipelineRunner.Run(job, null, BuildRunner.AuditOptionsFor(doc));
			ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Name == partName2) ?? pipelineResult.Parts[0];
			RhinoApp.WriteLine(Loc.F("cmd.historyrebuild.02", partName2, (pipelineResult.Verified ? Loc.T("cmd.historyrebuild.v1") : Loc.F("cmd.historyrebuild.v2", modelPart.Verification?.StatusBadge ?? Loc.T("cmd.historyrebuild.v3")))));
			bool doublePrecision;
			return RhinoBuilders.ToMesh(modelPart, out doublePrecision);
		}
		catch (Exception ex) when (!(ex is OperationCanceledException))
		{
			RhinoApp.WriteLine(Loc.T("cmd.historyrebuild.03") + ex.Message);
			return null;
		}
	}
}
