using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino.Collections;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Terra.Core;

namespace Terra.RhinoBuild;

public static class SectionProbe
{
	public static Mesh TopSurface(Mesh mesh)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		Mesh val = mesh.DuplicateMesh();
		val.FaceNormals.ComputeFaceNormals();
		List<int> list = new List<int>();
		for (int i = 0; i < val.Faces.Count; i++)
		{
			Vector3f val2 = val.FaceNormals[i];
			if ((double)((Vector3f)(ref val2)).Z <= 1E-09)
			{
				list.Add(i);
			}
		}
		if (list.Count > 0)
		{
			val.Faces.DeleteFaces((IEnumerable<int>)list);
			val.Compact();
		}
		return val;
	}

	public static List<(double d, double z)> Profile(Mesh mesh, Point3d a, Point3d b)
	{
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		//IL_0157: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		List<(double, double)> list = new List<(double, double)>();
		Vector3d val = default(Vector3d);
		((Vector3d)(ref val))._002Ector(((Point3d)(ref b)).X - ((Point3d)(ref a)).X, ((Point3d)(ref b)).Y - ((Point3d)(ref a)).Y, 0.0);
		double length = ((Vector3d)(ref val)).Length;
		if (length < 1E-12)
		{
			return list;
		}
		((Vector3d)(ref val)).Unitize();
		Plane val2 = default(Plane);
		((Plane)(ref val2))._002Ector(new Point3d(((Point3d)(ref a)).X, ((Point3d)(ref a)).Y, 0.0), val, Vector3d.ZAxis);
		Polyline[] array = Intersection.MeshPlane(mesh, val2);
		if (array == null)
		{
			return list;
		}
		Polyline[] array2 = array;
		foreach (Polyline val3 in array2)
		{
			for (int j = 0; j < ((RhinoList<Point3d>)(object)val3).Count; j++)
			{
				Point3d val4 = ((RhinoList<Point3d>)(object)val3)[j];
				double num = (((Point3d)(ref val4)).X - ((Point3d)(ref a)).X) * ((Vector3d)(ref val)).X;
				val4 = ((RhinoList<Point3d>)(object)val3)[j];
				double num2 = num + (((Point3d)(ref val4)).Y - ((Point3d)(ref a)).Y) * ((Vector3d)(ref val)).Y;
				if (num2 >= 0.0 && num2 <= length)
				{
					val4 = ((RhinoList<Point3d>)(object)val3)[j];
					list.Add((num2, ((Point3d)(ref val4)).Z));
				}
				if (j + 1 >= ((RhinoList<Point3d>)(object)val3).Count)
				{
					continue;
				}
				val4 = ((RhinoList<Point3d>)(object)val3)[j + 1];
				double num3 = (((Point3d)(ref val4)).X - ((Point3d)(ref a)).X) * ((Vector3d)(ref val)).X;
				val4 = ((RhinoList<Point3d>)(object)val3)[j + 1];
				double num4 = num3 + (((Point3d)(ref val4)).Y - ((Point3d)(ref a)).Y) * ((Vector3d)(ref val)).Y;
				double[] array3 = new double[2] { 0.0, length };
				foreach (double num5 in array3)
				{
					if ((num2 < num5 && num4 > num5) || (num2 > num5 && num4 < num5))
					{
						double num6 = (num5 - num2) / (num4 - num2);
						val4 = ((RhinoList<Point3d>)(object)val3)[j];
						double z = ((Point3d)(ref val4)).Z;
						val4 = ((RhinoList<Point3d>)(object)val3)[j + 1];
						double z2 = ((Point3d)(ref val4)).Z;
						val4 = ((RhinoList<Point3d>)(object)val3)[j];
						list.Add((num5, z + num6 * (z2 - ((Point3d)(ref val4)).Z)));
					}
				}
			}
		}
		list.Sort(((double d, double z) p, (double d, double z) q) => p.d.CompareTo(q.d));
		List<(double, double)> list2 = new List<(double, double)>();
		foreach (var item in list)
		{
			if (list2.Count != 0)
			{
				if (!(Math.Abs(item.Item1 - list2[list2.Count - 1].Item1) > 1E-09))
				{
					if (!(Math.Abs(item.Item2 - list2[list2.Count - 1].Item2) > 1E-09))
					{
						continue;
					}
				}
			}
			list2.Add(item);
		}
		return list2;
	}

	public static (double length, double ascent, double descent, double maxSlopePct) Stats(List<(double d, double z)> p, double exaggeration = 1.0)
	{
		double num = ((exaggeration > 0.0 && Compat.IsFinite(exaggeration)) ? exaggeration : 1.0);
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 1; i < p.Count; i++)
		{
			double num5 = p[i].z - p[i - 1].z;
			double num6 = p[i].d - p[i - 1].d;
			if (num5 > 0.0)
			{
				num2 += num5;
			}
			else
			{
				num3 -= num5;
			}
			if (num6 > 1E-09)
			{
				num4 = Math.Max(num4, Math.Abs(num5 / num6) * 100.0);
			}
		}
		double item;
		if (p.Count != 0)
		{
			item = p[p.Count - 1].d - p[0].d;
		}
		else
		{
			item = 0.0;
		}
		return (length: item, ascent: num2 / num, descent: num3 / num, maxSlopePct: num4 / num);
	}

	public static void DrawGraph(DisplayPipeline display, Rectangle vp, List<(double d, double z)> profile, string text)
	{
		//IL_01d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_021d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0249: Unknown result type (might be due to invalid IL or missing references)
		int w;
		int h;
		int x0;
		int y0;
		double dmax;
		double zmin;
		double zmax;
		if (profile.Count >= 2)
		{
			w = Math.Min(360, vp.Width / 2);
			h = 120;
			x0 = 20;
			y0 = vp.Height - 30;
			dmax = profile[profile.Count - 1].d;
			zmin = profile.Min(((double d, double z) p) => p.z);
			zmax = profile.Max(((double d, double z) p) => p.z);
			if (zmax - zmin < 1E-09)
			{
				zmax = zmin + 1.0;
			}
			display.Draw2dRectangle(new Rectangle(x0, y0 - h, w, h), Color.Black, 1, Color.FromArgb(200, 255, 255, 255));
			for (int i = 1; i < profile.Count; i++)
			{
				display.Draw2dLine(P(profile[i - 1].d, profile[i - 1].z), P(profile[i].d, profile[i].z), Color.DarkRed, 2f);
			}
			display.Draw2dText($"{zmax:0.0}", Color.Black, new Point2d((double)(x0 + 2), (double)(y0 - h + 2)), false, 12);
			display.Draw2dText($"{zmin:0.0}", Color.Black, new Point2d((double)(x0 + 2), (double)(y0 - 14)), false, 12);
			display.Draw2dText(text, Color.Black, new Point2d((double)x0, (double)(y0 - h - 16)), false, 12);
		}
		Point P(double d, double z)
		{
			return new Point((int)((double)x0 + d / Math.Max(1E-09, dmax) * (double)w), (int)((double)y0 - (z - zmin) / (zmax - zmin) * (double)h));
		}
	}
}
