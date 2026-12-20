using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.RhinoBuild;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>Adds the results of the sun tools to the document: curves, coloured meshes, text and legends, on the layers Terrain::Sun::*, all stamped like every other object of the plug-in (compile-only shell).</summary>
public static class RhinoSunResults
{
	public const string LayerRoot = "Terrain::Sun";
	public const string KindPath = "sun-path";
	public const string KindShadow = "sun-shadow";
	public const string KindHours = "sun-hours";
	public const string KindLegend = "sun-legend";

	public static StampInfo Stamp(RhinoDoc doc)
	{
		string job = null;
		try
		{
			job = doc.Strings.GetValue("Terra.LastJob");
		}
		catch (InvalidOperationException)
		{
			job = null;
		}
		return string.IsNullOrEmpty(job) ? StampInfo.Unlinked : RhinoStamp.FromDocument(doc, job);
	}

	/// <summary>Deletes the objects of an earlier run of the same kind so that re-running a study replaces its result instead of piling up. Returns how many were removed.</summary>
	public static int DeletePrevious(RhinoDoc doc, string kind)
	{
		var ids = RhinoBuilders.AllObjects(doc).Where(o => o.Attributes.GetUserString("Terra.Kind") == kind).Select(o => o.Id).ToList();
		int n = 0;
		foreach (Guid id in ids)
		{
			if (doc.Objects.Delete(id, true))
			{
				n++;
			}
		}
		return n;
	}

	private static ObjectAttributes Attr(RhinoDoc doc, string layer, Color color, string name, double plot)
	{
		var a = new ObjectAttributes
		{
			LayerIndex = RhinoBuilders.EnsureLayer(doc, LayerRoot + "::" + layer, color),
			Name = name,
			ObjectColor = color,
			ColorSource = ObjectColorSource.ColorFromObject,
			PlotWeight = plot,
			PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromObject,
		};
		return a;
	}

	public static Color DeclinationColor(double declination)
	{
		double t = Math.Max(-1.0, Math.Min(1.0, declination / 23.44));
		SunColors.Ramp(0.5 + 0.5 * t, out byte r, out byte g, out byte b);
		return Color.FromArgb(r, g, b);
	}

	/// <summary>Adds the polylines; the colour of a day curve follows the declination of the Sun that day.</summary>
	public static List<Guid> AddLines(RhinoDoc doc, IEnumerable<ResultLine> lines, string kind, string study)
	{
		var ids = new List<Guid>();
		StampInfo stamp = Stamp(doc);
		foreach (ResultLine l in lines)
		{
			Color c = l.Kind == "day" ? DeclinationColor(l.Declination) : (l.Kind == "hour" ? Color.FromArgb(150, 160, 175) : Color.FromArgb(70, 80, 100));
			ObjectAttributes a = Attr(doc, "Path", c, l.Label, l.Special ? 0.5 : 0.18);
			a.SetUserString("Terra.Sun.Study", study);
			var pts = new List<Point3d>(l.Points.Length / 3);
			for (int i = 0; i + 2 < l.Points.Length; i += 3)
			{
				pts.Add(new Point3d(l.Points[i], l.Points[i + 1], l.Points[i + 2]));
			}
			if (pts.Count >= 2)
			{
				ids.Add(RhinoStamp.AddPolyline(doc, pts, a, stamp, kind));
			}
		}
		return ids;
	}

	public static List<Guid> AddOutlines(RhinoDoc doc, IEnumerable<double[]> outlines, string study)
	{
		var ids = new List<Guid>();
		StampInfo stamp = Stamp(doc);
		int n = 1;
		foreach (double[] o in outlines)
		{
			ObjectAttributes a = Attr(doc, "Shadow", Color.FromArgb(40, 60, 140), "Shadow " + n.ToString(System.Globalization.CultureInfo.InvariantCulture), 0.35);
			a.SetUserString("Terra.Sun.Study", study);
			var pts = new List<Point3d>();
			for (int i = 0; i + 2 < o.Length; i += 3)
			{
				pts.Add(new Point3d(o[i], o[i + 1], o[i + 2]));
			}
			if (pts.Count >= 3)
			{
				ids.Add(RhinoStamp.AddPolyline(doc, pts, a, stamp, KindShadow));
			}
			n++;
		}
		return ids;
	}

	public static List<Guid> AddLabels(RhinoDoc doc, IEnumerable<ResultLabel> labels, double height, string layer, string kind, Color color)
	{
		var ids = new List<Guid>();
		StampInfo stamp = Stamp(doc);
		foreach (ResultLabel l in labels)
		{
			ObjectAttributes a = Attr(doc, layer, color, l.Text, 0.0);
			var plane = new Plane(new Point3d(l.X, l.Y, l.Z), Vector3d.ZAxis);
			ids.Add(RhinoStamp.AddText(doc, l.Text, plane, height, "Arial", TextJustification.MiddleCenter, a, stamp, kind));
		}
		return ids;
	}

	public static Guid AddColoredMesh(RhinoDoc doc, double[] vertices, int[] triangles, byte[] rgb, string layer, string name, string kind, string study, Color layerColor)
	{
		var m = new Mesh();
		for (int i = 0; i + 2 < vertices.Length; i += 3)
		{
			m.Vertices.Add(vertices[i], vertices[i + 1], vertices[i + 2]);
		}
		for (int i = 0; i + 2 < triangles.Length; i += 3)
		{
			m.Faces.AddFace(triangles[i], triangles[i + 1], triangles[i + 2]);
		}
		for (int i = 0; i + 2 < rgb.Length; i += 3)
		{
			m.VertexColors.Add(rgb[i], rgb[i + 1], rgb[i + 2]);
		}
		m.Normals.ComputeNormals();
		m.Compact();
		ObjectAttributes a = Attr(doc, layer, layerColor, name, 0.0);
		a.ColorSource = ObjectColorSource.ColorFromLayer;
		a.SetUserString("Terra.Sun.Study", study);
		return RhinoStamp.AddMesh(doc, m, a, Stamp(doc), kind);
	}

	/// <summary>A colour legend: one coloured square and one text per class, laid out downwards from the origin on the plane z = origin.Z, in model units.</summary>
	public static List<Guid> AddLegend(RhinoDoc doc, double[] classLimits, string unit, Point3d origin, double size, double maxValue, string title)
	{
		var ids = new List<Guid>();
		StampInfo stamp = Stamp(doc);
		ids.AddRange(AddLabels(doc, new[] { new ResultLabel(title, origin.X, origin.Y + size * 1.4, origin.Z) }, size * 0.7, "Legend", KindLegend, Color.Black));
		for (int c = 0; c + 1 < classLimits.Length; c++)
		{
			double mid = 0.5 * (classLimits[c] + classLimits[c + 1]);
			SunColors.Ramp(maxValue > 0 ? mid / maxValue : 0.0, out byte r, out byte g, out byte b);
			double y = origin.Y - c * size * 1.3;
			var v = new[] { origin.X, y, origin.Z, origin.X + size, y, origin.Z, origin.X + size, y + size, origin.Z, origin.X, y + size, origin.Z };
			var t = new[] { 0, 1, 2, 0, 2, 3 };
			var col = new[] { r, g, b, r, g, b, r, g, b, r, g, b };
			ids.Add(AddColoredMesh(doc, v, t, col, "Legend", "legend " + c, KindLegend, "", Color.Gray));
			ids.AddRange(AddLabels(doc, new[] { new ResultLabel(SunColors.ClassLabel(classLimits[c], classLimits[c + 1], unit), origin.X + size * 1.4, y + size * 0.5, origin.Z) }, size * 0.6, "Legend", KindLegend, Color.Black));
		}
		return ids;
	}
}
