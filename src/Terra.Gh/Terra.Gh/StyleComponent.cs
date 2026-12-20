using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Terra.Core;

namespace Terra.Gh;

public sealed class StyleComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	private static readonly string[] Handled = new string[2] { "Style.Ramp", "Style.ContourInterval" };

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000006");

	public StyleComponent()
		: base("Terrain Style", "Style", "Colour ramp and contour interval; colour mode, hillshade, slope, water, masks, materials, layers, photo texture and the derived products (labels, spot heights, grid, curvature, footprints) are optional inputs")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddTextParameter("Ramp", "R", "hypsometric-soft, classic-atlas, gray, high-contrast, colorblind-safe", (GH_ParamAccess)0, "hypsometric-soft");
		p.AddNumberParameter("Contours", "C", "interval m, 0 = none", (GH_ParamAccess)0, 1.0);
		_first = 3;
		_opts = GhSettings.Pending("Style", Handled);
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Expected O, but got Unknown
		if (TerraComponent.GetJob(da, 0, out Job job))
		{
			string ramp = "hypsometric-soft";
			double contourInterval = 1.0;
			da.GetData<string>(1, ref ramp);
			da.GetData<double>(2, ref contourInterval);
			job.Style.Ramp = ramp;
			job.Style.ContourInterval = contourInterval;
			GhSettings.Apply(da, _first, _opts, job, delegate(string msg)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, msg);
			});
			da.SetData(0, (object)new GH_ObjectWrapper((object)job));
		}
	}
}
