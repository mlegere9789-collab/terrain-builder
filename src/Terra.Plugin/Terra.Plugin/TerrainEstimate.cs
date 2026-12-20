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
			RhinoApp.WriteLine("Choose sources and an area first (Terrain or TerrainBuild).");
			return (Result)3;
		}
		var (src, _, list) = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
		try
		{
			BuildEstimate buildEstimate = Estimates.Quick(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
			RhinoApp.WriteLine($"Estimate: {buildEstimate}");
			foreach (Msg item in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin))
			{
				RhinoApp.WriteLine(item.ToString());
			}
			RhinoApp.WriteLine(SensitivityMath.Compute(src, job.Aoi)?.ToString() + ". At a cell centre the two possible triangulations of a grid cell differ by |z00 + z11 - z10 - z01| / 2. A source model built from selected points (a TIN) rather than from the grid nodes cannot be recovered by any diagonal rule; the rule only decides which of the two grid surfaces is built.");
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
