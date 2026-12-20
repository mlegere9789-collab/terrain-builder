using System;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.Commands;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Plugin;

public sealed class TerrainAudit : TerraCommand
{
	public override string EnglishName => "TerrainAudit";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0158: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0144: Unknown result type (might be due to invalid IL or missing references)
		Job job = new Job
		{
			Sources = Ui.PickSources()
		};
		if (job.Sources.Count == 0)
		{
			return (Result)1;
		}
		try
		{
			(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc, job));
			AuditReport item = tuple.audit;
			foreach (IDisposable item2 in tuple.handles)
			{
				item2.Dispose();
			}
			foreach (AuditItem item3 in item.Items)
			{
				RhinoApp.WriteLine($"{item3.Id,-6} {item3.Status,-6} {item3.Name}: {item3.Evidence}");
			}
			string path = Path.Combine(Path.GetTempPath(), "terrain-audit.html");
			File.WriteAllText(path, AuditReportWriter.ToHtml(item));
			Ui.Open(path);
			return (Result)(item.HasBlock ? 3 : 0);
		}
		catch (TerraException ex)
		{
			RhinoApp.WriteLine(ex.Msg.ToString());
			return (Result)3;
		}
	}
}
