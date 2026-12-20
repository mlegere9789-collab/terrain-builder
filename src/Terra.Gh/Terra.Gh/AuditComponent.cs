using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Gh;

public sealed class AuditComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000002");

	public AuditComponent()
		: base("Terrain Audit", "Audit", "Pre-flight audit A-01..A-24; the audit settings (accepted products, treat warnings as, tolerances) are optional inputs")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job", (GH_ParamAccess)0);
		_first = 1;
		_opts = GhSettings.Pending("Audit");
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddTextParameter("Items", "I", "Audit items", (GH_ParamAccess)1);
		p.AddBooleanParameter("Blocked", "B", "True when any BLOCK exists", (GH_ParamAccess)0);
		p.AddTextParameter("Warnings", "W", "Warnings needing acknowledgement", (GH_ParamAccess)1);
		p.AddTextParameter("Report", "R", "The audit report as HTML (the wizard's Export audit report)", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		GhSettings.Apply(da, _first, _opts, job, delegate(string e)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, e);
		});
		try
		{
			(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job);
			AuditReport item = tuple.audit;
			foreach (IDisposable item2 in tuple.handles)
			{
				item2.Dispose();
			}
			da.SetDataList(0, (IEnumerable)item.Items.Select((AuditItem i) => $"{i.Id} {i.Status} {i.Name}: {i.Evidence}"));
			da.SetData(1, (object)item.HasBlock);
			da.SetDataList(2, (IEnumerable)item.Warnings.Select((AuditItem w) => w.Id + " " + w.Name));
			da.SetData(3, (object)AuditReportWriter.ToHtml(item));
		}
		catch (TerraException ex)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, ex.Msg.ToString());
		}
	}
}
