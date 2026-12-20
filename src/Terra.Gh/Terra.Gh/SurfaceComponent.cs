using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Gh;

public sealed class SurfaceComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	private static readonly string[] Handled = new string[5] { "Surface.Mode", "Surface.MaxError", "Surface.Diagonal", "Surface.Nodata", "Surface.FaceBudget" };

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000004");

	public SurfaceComponent()
		: base("Terrain Surface", "Surface", "0 exact grid, 1 adaptive TIN (max error e), 2 NURBS patches, 3 point-cloud TIN; break lines, detail zones, local re-detail and every surface setting are optional inputs")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
		p.AddIntegerParameter("Mode", "M", "0 exact grid, 1 adaptive TIN, 2 NURBS patches, 3 point-cloud TIN", (GH_ParamAccess)0, 0);
		p.AddNumberParameter("MaxError", "E", "metres", (GH_ParamAccess)0, 0.02);
		p.AddIntegerParameter("Diagonal", "D", "0 best fit, 1 NE, 2 NW, 3 alternating, 4 shortest", (GH_ParamAccess)0, 0);
		p.AddIntegerParameter("Nodata", "N", "0 void, 1 constant, 2 interpolate, 3 TIN, 4 IDW, 5 minimum curvature, 6 other source", (GH_ParamAccess)0, 0);
		p.AddNumberParameter("FaceBudget", "F", "", (GH_ParamAccess)0, 2000000.0);
		p.AddCurveParameter("BreakLines", "BL", "Curves (roads, walls, ridges) the adaptive TIN keeps as edges; map metres (the coordinate system of the data) in plan view", (GH_ParamAccess)1);
		p.AddCurveParameter("Zones", "Z", "Closed curves outlining detail zones with their own, finer error bound (map metres (the coordinate system of the data))", (GH_ParamAccess)1);
		p.AddNumberParameter("ZoneError", "ZE", "Error bound e inside the zones, metres: one number for all, or one per curve (default 0.005)", (GH_ParamAccess)1);
		p.AddCurveParameter("Redetail", "RD", "Closed curves outlining regions to re-detail locally (F-04); the seam to the rest stays exact", (GH_ParamAccess)1);
		p.AddNumberParameter("RedetailError", "RE", "Finer error bound e inside the re-detail regions, metres: one number for all, or one per curve (default a quarter of the model's e)", (GH_ParamAccess)1);
		p.AddCurveParameter("Sections", "SC", "Curves that give vertical sections of the finished terrain (DG-03): a straight line is a plane through its two ends, any other curve is followed in plan view (map metres (the coordinate system of the data)). Any number; each is exported as CSV, DXF and SVG by terra section", (GH_ParamAccess)1);
		for (int i = 6; i <= 11; i++)
		{
			((GH_ParamManager)p)[i].Optional = true;
		}
		_first = 12;
		_opts = GhSettings.Pending("Surface", Handled);
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "", (GH_ParamAccess)0);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_069a: Unknown result type (might be due to invalid IL or missing references)
		//IL_06a4: Expected O, but got Unknown
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		int num = 0;
		int value = 0;
		int value2 = 0;
		double num2 = 0.02;
		double num3 = 2000000.0;
		da.GetData<int>(1, ref num);
		da.GetData<double>(2, ref num2);
		da.GetData<int>(3, ref value);
		da.GetData<int>(4, ref value2);
		da.GetData<double>(5, ref num3);
		job.Surface.Mode = num switch
		{
			3 => SurfaceMode.PointCloudTin, 
			2 => SurfaceMode.NurbsPatches, 
			1 => SurfaceMode.AdaptiveTin, 
			_ => SurfaceMode.ExactGrid, 
		};
		job.Surface.MaxError = ((num == 1 || num == 3) ? num2 : 0.0);
		job.Surface.Diagonal = (new DiagonalRule[5]
		{
			DiagonalRule.BestFit,
			DiagonalRule.FixedNE,
			DiagonalRule.FixedNW,
			DiagonalRule.Alternating,
			DiagonalRule.Shortest
		})[Compat.Clamp(value, 0, 4)];
		job.Surface.Nodata = (NodataPolicy)Compat.Clamp(value2, 0, Compat.EnumGetValues<NodataPolicy>().Length - 1);
		job.Surface.FaceBudget = (long)num3;
		List<Curve> list = new List<Curve>();
		List<Curve> list2 = new List<Curve>();
		List<double> list3 = new List<double>();
		List<Curve> list4 = new List<Curve>();
		List<double> list5 = new List<double>();
		da.GetDataList<Curve>(6, list);
		da.GetDataList<Curve>(7, list2);
		da.GetDataList<double>(8, list3);
		da.GetDataList<Curve>(9, list4);
		da.GetDataList<double>(10, list5);
		bool flag = false;
		int num4 = 0;
		foreach (Curve item in list)
		{
			num4++;
			(double[], bool)? tuple = GhSettings.Polyline(item, 0.001);
			if (!tuple.HasValue)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, $"Break line {num4} could not be turned into a polyline.");
				continue;
			}
			BreakLine breakLine = new BreakLine
			{
				Name = "break " + num4,
				XY = tuple.Value.Item1,
				Closed = tuple.Value.Item2
			};
			try
			{
				breakLine.Validate();
				job.Tin.BreakLines.Add(breakLine);
				flag = true;
			}
			catch (TerraException ex)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, ex.Msg.ToString());
			}
		}
		num4 = 0;
		foreach (Curve item2 in list2)
		{
			num4++;
			double e = ((list3.Count == 0) ? 0.005 : list3[Math.Min(num4 - 1, list3.Count - 1)]);
			(double[], bool)? tuple2 = GhSettings.Polyline(item2, 0.001);
			if (!tuple2.HasValue || !tuple2.Value.Item2)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, $"Zone {num4} is not a closed curve and was skipped.");
				continue;
			}
			try
			{
				Aoi aoi = AoiFactory.FromRing(tuple2.Value.Item1, "zone " + num4);
				DetailZone detailZone = ((aoi.Shape == AoiShape.Rectangle) ? DetailZone.Rect("zone " + num4, aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax, e) : DetailZone.Polygon("zone " + num4, aoi.PolygonXY, e));
				detailZone.Validate();
				job.Tin.Zones.Add(detailZone);
				flag = true;
			}
			catch (TerraException ex2)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, ex2.Msg.ToString());
			}
		}
		num4 = 0;
		foreach (Curve item3 in list4)
		{
			num4++;
			double e2 = ((list5.Count == 0) ? Math.Max(0.001, ((job.Surface.MaxError > 0.0) ? job.Surface.MaxError : 0.02) / 4.0) : list5[Math.Min(num4 - 1, list5.Count - 1)]);
			(double[], bool)? tuple3 = GhSettings.Polyline(item3, 0.001);
			if (!tuple3.HasValue || !tuple3.Value.Item2)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, $"Re-detail region {num4} is not a closed curve and was skipped.");
				continue;
			}
			try
			{
				Aoi shape = AoiFactory.FromRing(tuple3.Value.Item1, "Redetail " + num4);
				job.Tin.Redetails.Add(RedetailRegion.From(shape, "Redetail " + num4, e2));
				flag = true;
			}
			catch (TerraException ex3)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, ex3.Msg.ToString());
			}
		}
		List<Curve> list6 = new List<Curve>();
		da.GetDataList<Curve>(11, list6);
		foreach (Curve item4 in list6)
		{
			(double[], bool)? tuple4 = GhSettings.Polyline(item4, 0.001);
			if (!tuple4.HasValue || tuple4.Value.Item1.Length < 4)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, "A section curve could not be turned into a polyline and was skipped.");
				continue;
			}
			try
			{
				job.Derived.Sections.Add(SectionAuthoring.FromSourceXY(SectionAuthoring.NextName(job.Derived.Sections), tuple4.Value.Item1));
			}
			catch (TerraException ex4)
			{
				((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)10, ex4.Msg.ToString());
			}
		}
		if (flag && job.Surface.Mode == SurfaceMode.ExactGrid)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
			if (job.Surface.MaxError <= 0.0)
			{
				job.Surface.MaxError = ((num2 > 0.0) ? num2 : 0.02);
			}
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)255, "Surface mode set to adaptive TIN: break lines, zones and re-detail regions apply to the adaptive TIN.");
		}
		GhSettings.Apply(da, _first, _opts, job, delegate(string msg)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, msg);
		});
		da.SetData(0, (object)new GH_ObjectWrapper((object)job));
	}
}
