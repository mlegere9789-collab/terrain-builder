using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Collections;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.RhinoBuild;

public static class RhinoAoi
{
	public static bool TryFromCurve(Curve crv, ModelTransform xf, double tolerance, out Aoi? aoi, out string error)
	{
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01db: Unknown result type (might be due to invalid IL or missing references)
		aoi = null;
		error = "";
		if (!crv.IsClosed)
		{
			error = "The curve is not closed. Pick a closed curve (or close it first).";
			return false;
		}
		Plane val = default(Plane);
		if (!crv.TryGetPlane(out val, Math.Max(tolerance, 1E-06)))
		{
			error = "The curve is not planar. Pick a planar closed curve (it is used as seen from above).";
			return false;
		}
		Vector3d zAxis = val.ZAxis;
		if (Math.Abs(zAxis.Z) < 0.5)
		{
			error = "The curve stands on its side (its plane is nearly vertical). Pick a curve that lies roughly flat, as seen from above.";
			return false;
		}
		try
		{
			Circle val2 = default(Circle);
			if (crv.TryGetCircle(out val2, Math.Max(tolerance, 1E-06)))
			{
				Plane plane = val2.Plane;
				zAxis = plane.ZAxis;
				if (Math.Abs(Math.Abs(zAxis.Z) - 1.0) < 1E-06)
				{
					Point3d center = val2.Center;
					double x = center.X;
					center = val2.Center;
					(double X, double Y, double Z) tuple = xf.Invert(x, center.Y, 0.0);
					double item = tuple.X;
					double item2 = tuple.Y;
					double num = ((xf.Scale == 0.0) ? 1.0 : xf.Scale);
					aoi = Aoi.Circle(item, item2, val2.Radius / num, "Rhino circle");
					return true;
				}
			}
			Polyline val3 = default(Polyline);
			if (!crv.TryGetPolyline(out val3))
			{
				PolylineCurve val4 = crv.ToPolyline(0, 0, RhinoMath.ToRadians(2.0), 0.0, 0.0, Math.Max(tolerance, 1E-06) * 0.25, 0.0, 0.0, true);
				if (val4 == null || !((Curve)val4).TryGetPolyline(out val3))
				{
					error = "The curve could not be turned into a polygon.";
					return false;
				}
			}
			List<double> list = new List<double>();
			foreach (Point3d item5 in (RhinoList<Point3d>)(object)val3)
			{
				Point3d current = item5;
				var (item3, item4, _) = xf.Invert(current.X, current.Y, 0.0);
				list.Add(item3);
				list.Add(item4);
			}
			aoi = AoiFactory.FromRing(list.ToArray(), "Rhino curve");
			return true;
		}
		catch (TerraException ex)
		{
			error = ex.Msg.ToString();
			return false;
		}
	}

	public static bool TryFromBrep(Brep brep, ModelTransform xf, double tolerance, out Aoi? aoi, out string error)
	{
		aoi = null;
		error = "";
		// every curve made here is a native object: the naked edges, the joined loops and the projected outlines are disposed when the outline is read (AUD-2 m-9)
		Curve[] edges = brep.DuplicateNakedEdgeCurves(true, false);
		Curve[] array = Curve.JoinCurves((IEnumerable<Curve>)edges, Math.Max(tolerance, 1E-06) * 2.0);
		Curve val = null;
		double num = 0.0;
		try
		{
			foreach (Curve val2 in array)
			{
				if (!val2.IsClosed)
				{
					continue;
				}
				Curve val3 = Curve.ProjectToPlane(val2, Plane.WorldXY);
				if (val3 != null && val3.IsClosed)
				{
					AreaMassProperties val4 = AreaMassProperties.Compute(val3);
					if (val4 != null && val4.Area > num)
					{
						num = val4.Area;
						if (val != null)
						{
							val.Dispose();
						}
						val = val3;
						continue;
					}
				}
				val3?.Dispose();
			}
			if (val == null)
			{
				error = "The surface has no closed outline (all edges must join into a loop).";
				return false;
			}
			return TryFromCurve(val, xf, tolerance, out aoi, out error);
		}
		finally
		{
			val?.Dispose();
			if (array != null)
			{
				foreach (Curve c in array)
				{
					c?.Dispose();
				}
			}
			if (edges != null)
			{
				foreach (Curve c in edges)
				{
					c?.Dispose();
				}
			}
		}
	}

	public static bool TryFromObject(RhinoObject obj, ModelTransform xf, double tolerance, out Aoi? aoi, out string error)
	{
		GeometryBase geometry = obj.Geometry;
		Curve val = (Curve)(object)((geometry is Curve) ? geometry : null);
		if (val == null)
		{
			Brep val2 = (Brep)(object)((geometry is Brep) ? geometry : null);
			if (val2 == null)
			{
				Rhino.Geometry.Surface val3 = (Rhino.Geometry.Surface)(object)((geometry is Rhino.Geometry.Surface) ? geometry : null);
				if (val3 != null)
				{
					using (Brep made = val3.ToBrep())
					{
						return TryFromBrep(made, xf, tolerance, out aoi, out error);
					}
				}
				return Fail(out aoi, out error, "Pick a closed planar curve, a surface or a polysurface.");
			}
			return TryFromBrep(val2, xf, tolerance, out aoi, out error);
		}
		return TryFromCurve(val, xf, tolerance, out aoi, out error);
	}

	private static bool Fail(out Aoi? aoi, out string error, string msg)
	{
		aoi = null;
		error = msg;
		return false;
	}
}
