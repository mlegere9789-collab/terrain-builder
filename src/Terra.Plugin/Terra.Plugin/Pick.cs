using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Collections;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

internal static class Pick
{
	public static List<(string name, double[] xy, bool closed)> Curves(RhinoDoc doc, string prompt, ModelTransform xf, out bool cancelled)
	{
		//IL_0003: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Expected O, but got Unknown
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		cancelled = false;
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)4,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt(prompt);
		val.EnablePreSelect(true, true);
		val.GetMultiple(1, 0);
		if ((int)((GetBaseClass)val).CommandResult() != 0)
		{
			cancelled = true;
			return new List<(string, double[], bool)>();
		}
		List<(string, double[], bool)> list = new List<(string, double[], bool)>();
		Polyline val3 = default(Polyline);
		for (int i = 0; i < val.ObjectCount; i++)
		{
			Curve val2 = val.Object(i).Curve();
			if (val2 == null)
			{
				continue;
			}
			if (!val2.TryGetPolyline(ref val3))
			{
				PolylineCurve val4 = val2.ToPolyline(0, 0, RhinoMath.ToRadians(2.0), 0.0, 0.0, Math.Max(doc.ModelAbsoluteTolerance, 1E-06) * 0.25, 0.0, 0.0, true);
				if (val4 == null || !((Curve)val4).TryGetPolyline(ref val3))
				{
					continue;
				}
			}
			List<double> list2 = new List<double>();
			foreach (Point3d item4 in (RhinoList<Point3d>)(object)val3)
			{
				Point3d current = item4;
				var (item, item2, _) = xf.Invert(((Point3d)(ref current)).X, ((Point3d)(ref current)).Y, 0.0);
				list2.Add(item);
				list2.Add(item2);
			}
			RhinoObject obj = val.Object(i).Object();
			string item3 = (string.IsNullOrEmpty((obj != null) ? obj.Attributes.Name : null) ? $"curve {i + 1}" : val.Object(i).Object().Attributes.Name);
			list.Add((item3, list2.ToArray(), val2.IsClosed));
		}
		return list;
	}

	public static ModelTransform Transform(RhinoDoc doc)
	{
		ModelTransform modelTransform = Quick.StoredTransform(doc);
		if (modelTransform.OriginX != 0.0 || modelTransform.OriginY != 0.0)
		{
			return modelTransform;
		}
		RhinoApp.WriteLine("No terrain has been built in this document yet: curve coordinates are read as Lambert-93 metres (times the document unit scale). Build the terrain first, or draw the curve over it, to place the area where the terrain appears.");
		return BuildRunner.TransformFor(doc, TerraPlugin.Instance.LoadDefaults());
	}
}
