using System;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Gh;

public sealed class AoiFromCurveComponent : TerraComponent
{
	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000009");

	public AoiFromCurveComponent()
		: base("Terrain Area from Curve", "AreaCrv", "Closed planar curve (model coordinates) as the area of interest")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job", (GH_ParamAccess)0);
		p.AddCurveParameter("Curve", "C", "Closed planar curve", (GH_ParamAccess)0);
		p.AddNumberParameter("Origin X", "X", "X of the model origin, in the coordinate system of the model", (GH_ParamAccess)0, 0.0);
		p.AddNumberParameter("Origin Y", "Y", "Y of the model origin, in the coordinate system of the model", (GH_ParamAccess)0, 0.0);
		p.AddNumberParameter("Scale", "S", "Model units per metre", (GH_ParamAccess)0, 1.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job with the area", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Expected O, but got Unknown
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		Curve val = null;
		double originX = 0.0;
		double originY = 0.0;
		double scale = 1.0;
		if (da.GetData<Curve>(1, ref val) && val != null)
		{
			da.GetData<double>(2, ref originX);
			da.GetData<double>(3, ref originY);
			da.GetData<double>(4, ref scale);
			if (!RhinoAoi.TryFromCurve(val, new ModelTransform(originX, originY, 0.0, 1.0, 0.0, scale), 0.001, out Aoi aoi, out string error))
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, error);
				return;
			}
			job.Aoi = aoi;
			da.SetData(0, (object)new GH_ObjectWrapper((object)job));
		}
	}
}
