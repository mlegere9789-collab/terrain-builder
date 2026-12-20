using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Terra.Core;

namespace Terra.Gh;

public sealed class SettingsComponent : TerraComponent
{
	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000008");

	public SettingsComponent()
		: base("Terrain Settings", "Set", "Set any job setting by name: Group.Setting=value (see the manual's settings reference)")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job", (GH_ParamAccess)0);
		p.AddTextParameter("Settings", "S", "Assignments such as Surface.MaxError=0.02", (GH_ParamAccess)1);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job with the settings applied", (GH_ParamAccess)0);
		p.AddTextParameter("Message", "M", "Empty, or why a setting was refused", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Expected O, but got Unknown
		if (TerraComponent.GetJob(da, 0, out Job job))
		{
			List<string> list = new List<string>();
			da.GetDataList<string>(1, list);
			if (!JobOptions.TryApply(job, list, out string error))
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, error);
			}
			da.SetData(0, (object)new GH_ObjectWrapper((object)job));
			da.SetData(1, (object)error);
		}
	}
}
