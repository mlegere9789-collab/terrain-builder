using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;

namespace Terra.RhinoBuild;

public static class RhinoExtrasObjects
{
	[ThreadStatic]
	private static double _exag;

	[ThreadStatic]
	private static StampInfo? _stamp;

	private static StampInfo Stamp0 => _stamp ?? throw new InvalidOperationException("F-02: an entry point added objects without setting the stamp of its build");

	public static Mesh MeshFrom(double[] v, int[] t, int[]? argb = null)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		Mesh val = new Mesh();
		try
		{
			val.Vertices.UseDoublePrecisionVertices = true;
		}
		catch
		{
		}
		for (int i = 0; i + 2 < v.Length; i += 3)
		{
			val.Vertices.Add(v[i], v[i + 1], v[i + 2]);
		}
		for (int j = 0; j + 2 < t.Length; j += 3)
		{
			val.Faces.AddFace(t[j], t[j + 1], t[j + 2]);
		}
		if (argb != null && argb.Length == v.Length / 3)
		{
			foreach (int argb2 in argb)
			{
				val.VertexColors.Add(Color.FromArgb(argb2));
			}
		}
		val.Normals.ComputeNormals();
		val.Compact();
		return val;
	}

	private static Guid AddMesh(RhinoDoc doc, Mesh m, ObjectAttributes a, StampInfo? s = null)
	{
		return RhinoStamp.AddMesh(doc, m, a, s ?? Stamp0, "");
	}

	private static Guid AddPolyline(RhinoDoc doc, IEnumerable<Point3d> pts, ObjectAttributes a)
	{
		return RhinoStamp.AddPolyline(doc, pts, a, Stamp0, "");
	}

	private static Guid AddBrep(RhinoDoc doc, Brep b, ObjectAttributes a)
	{
		return RhinoStamp.AddBrep(doc, b, a, Stamp0, "");
	}

	private static ObjectAttributes Attr(RhinoDoc doc, string layer, Color color, string jobId, string kind, string? name = null, int material = -1)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		ObjectAttributes val = new ObjectAttributes
		{
			LayerIndex = RhinoBuilders.EnsureLayer(doc, RhinoBuilders.ExagLayer(layer, (_exag == 0.0) ? 1.0 : _exag), color)
		};
		if (name != null)
		{
			val.Name = ObjectNames.For(name, (_exag == 0.0) ? 1.0 : _exag);
		}
		if (material >= 0)
		{
			val.MaterialIndex = material;
			val.MaterialSource = (ObjectMaterialSource)1;
		}
		val.SetUserString("Terra.JobId", jobId);
		val.SetUserString("Terra.Kind", kind);
		if (_exag != 0.0 && _exag != 1.0)
		{
			val.SetUserString("Terra.Exaggeration", _exag.ToString("R", CultureInfo.InvariantCulture));
		}
		return val;
	}

	private static Color Html(string s, Color fallback)
	{
		try
		{
			return ColorTranslator.FromHtml(s);
		}
		catch (Exception)
		{
			return fallback;
		}
	}

	public static Mesh? FacesOnly(ModelPart part, bool[] face)
	{
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		List<double> list = new List<double>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		for (int i = 0; i < face.Length && 3 * i + 2 < part.Triangles.Length; i++)
		{
			if (!face[i])
			{
				continue;
			}
			for (int j = 0; j < 3; j++)
			{
				int num = part.Triangles[3 * i + j];
				if (!dictionary.TryGetValue(num, out var value))
				{
					value = (dictionary[num] = dictionary.Count);
					list.Add(part.Vertices[3 * num]);
					list.Add(part.Vertices[3 * num + 1]);
					list.Add(part.Vertices[3 * num + 2]);
					list3.Add((part.Colors.Length > num) ? part.Colors[num] : (-1));
				}
				list2.Add(value);
			}
		}
		if (list2.Count != 0)
		{
			return MeshFrom(list.ToArray(), list2.ToArray(), list3.ToArray());
		}
		return null;
	}

	public static List<Guid> Add(RhinoDoc doc, PipelineResult res, string jobId)
	{
		//IL_088e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0895: Expected O, but got Unknown
		//IL_0a0b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a12: Expected O, but got Unknown
		//IL_0494: Unknown result type (might be due to invalid IL or missing references)
		//IL_072b: Unknown result type (might be due to invalid IL or missing references)
		_exag = res.Transform.Exaggeration;
		_stamp = RhinoStamp.From(res, jobId);
		List<Guid> ids = new List<Guid>();
		Job job = res.Job;
		ModelTransform transform = res.Transform;
		foreach (ModelPart part in res.Parts)
		{
			PartDataOps dataOps = part.DataOps;
			if (dataOps == null)
			{
				continue;
			}
			if (dataOps.FilledFace != null && dataOps.FilledFace.Any((bool b) => b))
			{
				Mesh val = FacesOnly(part, dataOps.FilledFace);
				if (val != null)
				{
					Color color = Html(job.Style.Masks.FilledColor, Color.Magenta);
					int material = RhinoBuilders.EnsureMaterial(doc, job.Style.Masks.FilledMaterial, color);
					Keep(AddMesh(doc, val, Attr(doc, dataOps.FilledLayer, color, jobId, "filled-data", part.Name + " " + Terra.Core.Localization.T("obj.filled"), material), RhinoStamp.ForPart(res, part, jobId)));
				}
			}
			if (dataOps.WaterFace != null && dataOps.WaterFace.Any((bool b) => b))
			{
				Mesh val2 = FacesOnly(part, dataOps.WaterFace);
				if (val2 != null)
				{
					int material2 = RhinoDerived.WaterMaterial(doc, job.Style.Water);
					Keep(AddMesh(doc, val2, Attr(doc, dataOps.WaterLayer, Html(job.Style.Masks.WaterColor, Color.SteelBlue), jobId, "water", part.Name + " WATER", material2), RhinoStamp.ForPart(res, part, jobId)));
				}
			}
		}
		ExtrasResult extras = res.Extras;
		string key;
		foreach (KeyValuePair<string, LabelSet> label in extras.Labels)
		{
			label.Deconstruct(out key, out var value);
			string value2 = key;
			foreach (LabelItem item in value.Items)
			{
				foreach (IReadOnlyList<(double, double, double)> polyline in item.Polylines)
				{
					if (polyline.Count >= 2)
					{
						Keep(AddPolyline(doc, polyline.Select<(double, double, double), Point3d>(((double x, double y, double z) p) => new Point3d(p.x, p.y, p.z)).ToList(), Attr(doc, "Terrain::Labels", Color.DimGray, jobId, "label", $"{value2} label {item.Kind} {item.Text}")));
					}
				}
			}
		}
		foreach (KeyValuePair<string, StackResult> stack in extras.Stacks)
		{
			stack.Deconstruct(out key, out var value3);
			string value4 = key;
			foreach (StackLayer layer in value3.Layers)
			{
				string layer2 = System.FormattableString.Invariant($"Terrain::Stack::Sheet {layer.Index + 1:00} ({layer.Thickness:0.###} thick)");
				foreach (Outline2D outline in layer.Outlines)
				{
					List<Point3d> list = ((IEnumerable<(double, double)>)outline.Points).Select((Func<(double, double), Point3d>)(((double x, double y) p) => new Point3d(p.x, p.y, layer.Z0))).ToList();
					if (list.Count > 2)
					{
						list.Add(list[0]);
					}
					Keep(AddPolyline(doc, list, Attr(doc, layer2, Color.Peru, jobId, "stack-outline", Terra.Core.Localization.F("obj.sheet", value4, (layer.Index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), Terra.Core.Localization.T(outline.IsHole ? "obj.hole" : "obj.outline")))));
				}
				if (layer.Triangles.Length != 0)
				{
					Keep(AddMesh(doc, MeshFrom(layer.Vertices, layer.Triangles), Attr(doc, layer2, Color.Peru, jobId, "stack-sheet", $"{value4} sheet {layer.Index + 1}")));
				}
			}
		}
		foreach (ContextModelPart item2 in extras.Context)
		{
			Keep(AddMesh(doc, MeshFrom(item2.Vertices, item2.Triangles), Attr(doc, "Terrain::CONTEXT (not terrain)", Color.Gray, jobId, "context", (item2.Label.Length > 0) ? item2.Label : item2.Name)));
		}
		foreach (KeyValuePair<string, ControlSurface> controlSurface2 in extras.ControlSurfaces)
		{
			controlSurface2.Deconstruct(out key, out var value5);
			string value6 = key;
			ControlSurface controlSurface = value5;
			NurbsSurface val3 = NurbsSurface.Create(3, false, controlSurface.DegreeU + 1, controlSurface.DegreeV + 1, controlSurface.CountU, controlSurface.CountV);
			if (val3 == null)
			{
				continue;
			}
			for (int i = 0; i < controlSurface.CountU; i++)
			{
				for (int j = 0; j < controlSurface.CountV; j++)
				{
					val3.Points.SetControlPoint(i, j, new Point3d(controlSurface.ControlPoints[i, j, 0], controlSurface.ControlPoints[i, j, 1], controlSurface.ControlPoints[i, j, 2]));
				}
			}
			for (int k = 1; k < controlSurface.KnotsU.Length - 1; k++)
			{
				val3.KnotsU[k - 1] = controlSurface.KnotsU[k];
			}
			for (int l = 1; l < controlSurface.KnotsV.Length - 1; l++)
			{
				val3.KnotsV[l - 1] = controlSurface.KnotsV[l];
			}
			Brep val4 = ((Rhino.Geometry.Surface)val3).ToBrep();
			if (val4 != null)
			{
				Keep(AddBrep(doc, val4, Attr(doc, "Terrain::Control surface (APPROXIMATING)", Color.Orange, jobId, "control-surface", Terra.Core.Localization.F("obj.control", value6, controlSurface.MaxDeviation.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))));
			}
		}
		foreach (KeyValuePair<string, QuadMesh> quad in extras.Quads)
		{
			quad.Deconstruct(out key, out var value7);
			string text = key;
			QuadMesh quadMesh = value7;
			Mesh val5 = new Mesh();
			try
			{
				val5.Vertices.UseDoublePrecisionVertices = true;
			}
			catch
			{
			}
			for (int m = 0; m + 2 < quadMesh.Vertices.Length; m += 3)
			{
				val5.Vertices.Add(quadMesh.Vertices[m], quadMesh.Vertices[m + 1], quadMesh.Vertices[m + 2]);
			}
			for (int n = 0; n + 3 < quadMesh.Quads.Length; n += 4)
			{
				val5.Faces.AddFace(quadMesh.Quads[n], quadMesh.Quads[n + 1], quadMesh.Quads[n + 2], quadMesh.Quads[n + 3]);
			}
			val5.Normals.ComputeNormals();
			val5.Compact();
			Keep(AddMesh(doc, val5, Attr(doc, "Terrain::Quad mesh", Color.CadetBlue, jobId, "quad-mesh", Terra.Core.Localization.F("obj.quad", text))));
		}
		if (extras.CutFillTotal != null)
		{
			foreach (KeyValuePair<string, CutFillResult> item3 in extras.CutFill)
			{
				item3.Deconstruct(out key, out var value8);
				string value9 = key;
				CutFillResult cutFillResult = value8;
				if (cutFillResult.CutMap.Length == 0)
				{
					continue;
				}
				GridInfo info = res.Source.Info;
				GridWindow window = cutFillResult.Window;
				Mesh val6 = new Mesh();
				double num = Math.Max(1E-12, Math.Max(cutFillResult.CutMap.Max(), cutFillResult.FillMap.Max()));
				for (int num2 = 0; num2 < window.Rows - 1; num2++)
				{
					for (int num3 = 0; num3 < window.Cols - 1; num3++)
					{
						int num4 = num2 * (window.Cols - 1) + num3;
						if (num4 >= cutFillResult.CutMap.Length)
						{
							continue;
						}
						double num5 = cutFillResult.CutMap[num4];
						double num6 = ((num4 < cutFillResult.FillMap.Length) ? cutFillResult.FillMap[num4] : 0.0);
						if (num5 != 0.0 || num6 != 0.0)
						{
							Color color2 = ((num5 > num6) ? Color.FromArgb(255, (int)(255.0 - 120.0 * Math.Min(1.0, num5 / num)), (int)(255.0 - 190.0 * Math.Min(1.0, num5 / num)), (int)(255.0 - 190.0 * Math.Min(1.0, num5 / num))) : Color.FromArgb(255, (int)(255.0 - 190.0 * Math.Min(1.0, num6 / num)), (int)(255.0 - 190.0 * Math.Min(1.0, num6 / num)), 255));
							double x = info.X(window.Col0 + num3);
							double x2 = info.X(window.Col0 + num3 + 1);
							double y = info.Y(window.Row0 + num2);
							double y2 = info.Y(window.Row0 + num2 + 1);
							(double, double, double) tuple = transform.Apply(x, y, 0.0);
							(double, double, double) tuple2 = transform.Apply(x2, y, 0.0);
							(double, double, double) tuple3 = transform.Apply(x2, y2, 0.0);
							(double, double, double) tuple4 = transform.Apply(x, y2, 0.0);
							int num7 = val6.Vertices.Add(tuple.Item1, tuple.Item2, tuple.Item3);
							int num8 = val6.Vertices.Add(tuple2.Item1, tuple2.Item2, tuple2.Item3);
							int num9 = val6.Vertices.Add(tuple3.Item1, tuple3.Item2, tuple3.Item3);
							int num10 = val6.Vertices.Add(tuple4.Item1, tuple4.Item2, tuple4.Item3);
							val6.Faces.AddFace(num7, num8, num9, num10);
							for (int num11 = 0; num11 < 4; num11++)
							{
								val6.VertexColors.Add(color2);
							}
						}
					}
				}
				if (val6.Faces.Count > 0)
				{
					Keep(AddMesh(doc, val6, Attr(doc, "Terrain::Cut and fill", Color.Red, jobId, "cut-fill", Terra.Core.Localization.F("obj.cutfill", value9, cutFillResult.Cut.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), cutFillResult.Fill.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), cutFillResult.Design.ToString()))));
				}
			}
		}
		if (extras.Snapshot != null || res.Parts.Any((ModelPart mp) => mp.Atlas != null))
		{
			// the snapshot and the embedded texture are document text: an Undo of this build takes them back out (a FRESH build too, not only a rebuild; QC-1 N-6)
			DocStateUndo.RememberPrefixed(doc, "Terrain Builder snapshot", DocTextState.JobPrefixes(jobId));
		}
		if (extras.Snapshot != null)
		{
			foreach (KeyValuePair<string, string> item4 in extras.Snapshot.UserText)
			{
				item4.Deconstruct(out key, out var value10);
				string text2 = key;
				string text3 = value10;
				doc.Strings.SetString("Terra.Snapshot." + jobId + "." + text2, text3);
			}
		}
		foreach (ModelPart part2 in res.Parts)
		{
			if (part2.Atlas != null)
			{
				string text4 = part2.Atlas.EncodeBase64();
				doc.Strings.SetString("Terra.Texture." + jobId + "." + part2.Name, text4);
				if (text4.Length > 20000000)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.RhinoExtrasObjects.1", part2.Name, (double)text4.Length / 1000000.0));
				}
			}
		}
		return ids;
		void Keep(Guid g)
		{
			if (g != Guid.Empty)
			{
				ids.Add(g);
			}
		}
	}
}
