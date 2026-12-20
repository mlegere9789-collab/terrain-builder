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
				RhinoApp.WriteLine("Terrain history: " + error);
				return null;
			}
			job.Aoi = aoi;
			job.AcknowledgeAllWarnings = true;
			BuildRunner.PinOrigin(job, modelTransform);
			using PipelineResult pipelineResult = PipelineRunner.Run(job, null, BuildRunner.AuditOptionsFor(doc));
			ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Name == partName2) ?? pipelineResult.Parts[0];
			RhinoApp.WriteLine($"Terrain history: {partName2} rebuilt for the moved area curve - {(pipelineResult.Verified ? "verified in the headless check" : ("NOT verified, " + (modelPart.Verification?.StatusBadge ?? "no verification")))}. The stamps on the object are from the original build; run TerrainVerify to refresh them.");
			bool doublePrecision;
			return RhinoBuilders.ToMesh(modelPart, out doublePrecision);
		}
		catch (Exception ex) when (!(ex is OperationCanceledException))
		{
			RhinoApp.WriteLine("Terrain history could not rebuild: " + ex.Message);
			return null;
		}
	}
}
