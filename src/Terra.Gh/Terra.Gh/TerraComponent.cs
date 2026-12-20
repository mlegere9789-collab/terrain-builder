using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Terra.Core;

namespace Terra.Gh;

public abstract class TerraComponent : GH_Component
{
	protected TerraComponent(string name, string nick, string desc)
		: base(name, nick, desc, "Terrain", "Builder")
	{
	}

	protected static Job Copy(Job j)
	{
		return Job.FromJson(j.ToJson());
	}

	protected static void AddSettingInputs(GH_InputParamManager p, IReadOnlyList<JobOption> opts)
	{
		foreach (var item in GhSettings.Plan(opts))
		{
			var (jobOption, text, text2, _) = item;
			((GH_ParamManager)p)[item.kind switch
			{
				GhSettings.Kind.Bool => p.AddBooleanParameter(jobOption.Path, text, text2, (GH_ParamAccess)0), 
				GhSettings.Kind.Int => p.AddIntegerParameter(jobOption.Path, text, text2, (GH_ParamAccess)0), 
				GhSettings.Kind.Number => p.AddNumberParameter(jobOption.Path, text, text2, (GH_ParamAccess)0), 
				_ => p.AddTextParameter(jobOption.Path, text, text2, (GH_ParamAccess)0), 
			}].Optional = true;
		}
	}

	protected static bool GetJob(IGH_DataAccess da, int i, out Job job)
	{
		job = null;
		GH_ObjectWrapper val = null;
		if (!da.GetData<GH_ObjectWrapper>(i, ref val) || !(((GH_Goo<object>)(object)val).Value is Job j))
		{
			return false;
		}
		job = Copy(j);
		return true;
	}
}
