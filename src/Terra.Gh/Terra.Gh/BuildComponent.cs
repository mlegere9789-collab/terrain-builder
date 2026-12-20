using System;
using System.Collections;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Rhino;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Gh;

public sealed class BuildComponent : TerraBackgroundComponent<BuildOutputs>
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	private static readonly string[] Handled = new string[1] { "AcknowledgeAllWarnings" };

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000007");

	public BuildComponent()
		: base("Terrain Build and Verify", "Build", "Builds the terrain and re-measures it against the source (AC-1..AC-10); limits, document actions, print scale and the other build settings are optional inputs")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddBooleanParameter("Run", "R", "Build when true", (GH_ParamAccess)0, false);
		p.AddBooleanParameter("AckWarnings", "A", "Acknowledge audit warnings (recorded)", (GH_ParamAccess)0, false);
		_first = 3;
		_opts = GhSettings.Pending("Build", Handled);
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddMeshParameter("Mesh", "M", "Terrain (solid when enabled)", (GH_ParamAccess)1);
		p.AddBooleanParameter("Verified", "V", "", (GH_ParamAccess)0);
		p.AddNumberParameter("MaxError", "E", "max |dz| at source nodes (m)", (GH_ParamAccess)0);
		p.AddTextParameter("Guarantees", "G", "AC-1..AC-10", (GH_ParamAccess)1);
		p.AddCurveParameter("Contours", "C", "", (GH_ParamAccess)1);
		p.AddTextParameter("Hash", "H", "geometry hash", (GH_ParamAccess)0);
		p.AddTextParameter("Messages", "T", "", (GH_ParamAccess)1);
		p.AddTextParameter("Transform", "X", "model transform of this build (JSON), for the Terrain Verify component", (GH_ParamAccess)0);
		p.AddBrepParameter("Patches", "P", "NURBS patches (surface mode 2)", (GH_ParamAccess)1);
		p.AddNumberParameter("EffectiveError", "B", "error bound e that was used (m); give it to the Verify component", (GH_ParamAccess)0);
		p.AddTextParameter("Report", "RP", "The verification report of each part as HTML (what the wizard writes next to the model)", (GH_ParamAccess)1);
		p.AddTextParameter("Provenance", "PV", "JSON: the job, the transform, the SHA-256 of every source, the geometry hash and the verification status of every part", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0202: Unknown result type (might be due to invalid IL or missing references)
		//IL_0207: Unknown result type (might be due to invalid IL or missing references)
		//IL_0211: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		bool flag2 = false;
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		da.GetData<bool>(1, ref flag);
		da.GetData<bool>(2, ref flag2);
		GhSettings.Apply(da, _first, _opts, job, delegate(string msg)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, msg);
		});
		if (!flag)
		{
			StopWork();
			return;
		}
		job.AcknowledgeAllWarnings = flag2 || job.AcknowledgeAllWarnings;
		RhinoDoc activeDoc = RhinoDoc.ActiveDoc;
		UnitSystem val = (UnitSystem)((activeDoc == null) ? 4 : ((int)activeDoc.ModelUnitSystem));
		job.Origin = job.Origin with
		{
			Scale = RhinoUnits.Scale((UnitSystem)4, val) / ((job.PrintScale >= 1.0 && Compat.IsFinite(job.PrintScale)) ? job.PrintScale : 1.0)
		};
		Job work = TerraComponent.Copy(job);
		if (!TryGetResult(job.ToJson(), (WorkContext ctx) => BuildOutputs.Compute(work, ctx), delegate(BuildOutputs o)
		{
			o.Dispose();
		}, out BuildOutputs result))
		{
			return;
		}
		BuildOutputs buildOutputs = result;
		da.SetDataList(0, (IEnumerable)buildOutputs.Meshes);
		da.SetData(1, (object)buildOutputs.Verified);
		da.SetData(2, (object)buildOutputs.MaxError);
		da.SetData(9, (object)buildOutputs.EffectiveError);
		da.SetDataList(3, (IEnumerable)buildOutputs.Guarantees);
		da.SetDataList(4, (IEnumerable)buildOutputs.Contours);
		da.SetData(5, (object)buildOutputs.Hash);
		da.SetDataList(6, (IEnumerable)buildOutputs.Messages);
		da.SetData(7, (object)buildOutputs.Transform);
		da.SetDataList(10, (IEnumerable)buildOutputs.Reports);
		da.SetData(11, (object)buildOutputs.Provenance);
		if (buildOutputs.Patches != null)
		{
			da.SetDataList(8, (IEnumerable)buildOutputs.Patches);
		}
		foreach (var (val2, text) in buildOutputs.Notes)
		{
			((GH_ActiveObject)this).AddRuntimeMessage(val2, text);
		}
	}
}
