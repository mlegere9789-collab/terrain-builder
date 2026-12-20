using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.Gh;

public sealed class AoiComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000003");

	public AoiComponent()
		: base("Terrain Area", "AOI", "Area of interest in map metres (the coordinate system of the data): a rectangle, a circle or a polygon (snapped to the node grid at build)")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddNumberParameter("XMin", "X0", "Rectangle: west edge", (GH_ParamAccess)0);
		p.AddNumberParameter("YMin", "Y0", "Rectangle: south edge", (GH_ParamAccess)0);
		p.AddNumberParameter("XMax", "X1", "Rectangle: east edge", (GH_ParamAccess)0);
		p.AddNumberParameter("YMax", "Y1", "Rectangle: north edge", (GH_ParamAccess)0);
		for (int i = 1; i <= 4; i++)
		{
			((GH_ParamManager)p)[i].Optional = true;
		}
		p.AddNumberParameter("CenterX", "CX", "Circle: centre X", (GH_ParamAccess)0);
		p.AddNumberParameter("CenterY", "CY", "Circle: centre Y", (GH_ParamAccess)0);
		p.AddNumberParameter("Radius", "R", "Circle: radius in metres", (GH_ParamAccess)0);
		p.AddPointParameter("Polygon", "PG", "Polygon: the corners in order (x, y; at least three), map metres (the coordinate system of the data)", (GH_ParamAccess)1);
		p.AddTextParameter("Name", "N", "Name of the area (saved with the job)", (GH_ParamAccess)0);
		for (int j = 5; j <= 9; j++)
		{
			((GH_ParamManager)p)[j].Optional = true;
		}
		_first = 10;
		_opts = GhSettings.Pending("Area");
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddTextParameter("Area", "A", "The area as given: shape and extent", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_01b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bb: Expected O, but got Unknown
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		double xmin = 0.0;
		double ymin = 0.0;
		double xmax = 0.0;
		double ymax = 0.0;
		double cx = 0.0;
		double cy = 0.0;
		double r = 0.0;
		string text = "";
		List<Point3d> list = new List<Point3d>();
		bool flag = da.GetData<double>(1, ref xmin) & da.GetData<double>(2, ref ymin) & da.GetData<double>(3, ref xmax) & da.GetData<double>(4, ref ymax);
		bool flag2 = da.GetData<double>(5, ref cx) & da.GetData<double>(6, ref cy) & da.GetData<double>(7, ref r);
		da.GetDataList<Point3d>(8, list);
		da.GetData<string>(9, ref text);
		text = (string.IsNullOrWhiteSpace(text) ? "AOI" : text.Trim());
		try
		{
			if (list.Count >= 3)
			{
				job.Aoi = AoiFactory.FromRing(list.SelectMany((Point3d q) => new double[2]
				{
					q.X,
					q.Y
				}).ToArray(), text);
			}
			else if (flag2)
			{
				job.Aoi = Aoi.Circle(cx, cy, r, text);
			}
			else if (flag)
			{
				job.Aoi = Aoi.Rect(xmin, ymin, xmax, ymax, text);
			}
			else if (job.Aoi == null)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, "Give the area as a rectangle (XMin, YMin, XMax, YMax), a circle (CenterX, CenterY, Radius) or a polygon (three or more points).");
				return;
			}
		}
		catch (TerraException ex)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, ex.Msg.ToString());
			return;
		}
		GhSettings.Apply(da, _first, _opts, job, delegate(string e)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, e);
		});
		Aoi aoi = job.Aoi;
		da.SetData(0, (object)new GH_ObjectWrapper((object)job));
		da.SetData(1, (object)System.FormattableString.Invariant($"{aoi.Shape} ({aoi.XMin:0.###}, {aoi.YMin:0.###}) - ({aoi.XMax:0.###}, {aoi.YMax:0.###})"));
	}
}
