using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Terra.Core;

namespace Terra.Gh;

public sealed class SolidComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	private static readonly string[] Handled = new string[2] { "Solid.Enabled", "Solid.BaseElevation" };

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000005");

	public SolidComponent()
		: base("Terrain Solid", "Solid", "Closed solid with flat base (blank elevation = automatic); base type, shell, plinth, stepped base, clean walls, output type, split, keys and labels are optional inputs")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddBooleanParameter("Enable", "E", "", (GH_ParamAccess)0, true);
		p.AddNumberParameter("BaseElevation", "Z", "optional", (GH_ParamAccess)0);
		((GH_ParamManager)p)[2].Optional = true;
		_first = 3;
		_opts = GhSettings.Pending("Solid", Handled);
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Expected O, but got Unknown
		if (TerraComponent.GetJob(da, 0, out Job job))
		{
			bool enabled = true;
			double value = 0.0;
			da.GetData<bool>(1, ref enabled);
			job.Solid.Enabled = enabled;
			if (da.GetData<double>(2, ref value))
			{
				job.Solid.BaseElevation = value;
			}
			GhSettings.Apply(da, _first, _opts, job, delegate(string msg)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, msg);
			});
			da.SetData(0, (object)new GH_ObjectWrapper((object)job));
		}
	}
}
