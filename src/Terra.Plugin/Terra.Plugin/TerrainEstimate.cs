using System;
using Rhino;
using Rhino.Commands;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;

namespace Terra.Plugin;

public sealed class TerrainEstimate : TerraCommand
{
	public override string EnglishName => "TerrainEstimate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId) ?? TerraPlugin.Instance.LoadDefaults();
		if (job.Sources.Count == 0)
		{
			job.Sources = Ui.PickSources();
		}
		if (job.Sources.Count == 0 || job.Aoi == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainEstimate.1"));
			return (Result)3;
		}
		var (src, _, list) = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
		try
		{
			BuildEstimate buildEstimate = Estimates.Quick(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainEstimate.2", buildEstimate));
			foreach (Msg item in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin))
			{
				RhinoApp.WriteLine(item.ToString());
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainEstimate.3", SensitivityMath.Compute(src, job.Aoi)?.ToString()));
		}
		finally
		{
			foreach (IDisposable item2 in list)
			{
				item2.Dispose();
			}
		}
		return (Result)0;
	}
}
