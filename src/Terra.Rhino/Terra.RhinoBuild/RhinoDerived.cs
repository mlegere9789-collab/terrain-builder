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
using Terra.Style;
using Terra.Surface;

namespace Terra.RhinoBuild;

public static class RhinoDerived
{
	[ThreadStatic]
	private static double _exag;

	[ThreadStatic]
	private static StampInfo? _stamp;

	private static StampInfo Stamp0 => _stamp ?? throw new InvalidOperationException("F-02: an entry point added objects without setting the stamp of its build");

	private static ObjectAttributes Attr(RhinoDoc doc, string layer, Color color, string jobId, string kind, string? name = null)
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
		val.SetUserString("Terra.JobId", jobId);
		val.SetUserString("Terra.Kind", kind);
		if (_exag != 0.0 && _exag != 1.0)
		{
			val.SetUserString("Terra.Exaggeration", _exag.ToString("R", CultureInfo.InvariantCulture));
		}
		return val;
	}

	private static Guid Text(RhinoDoc doc, string text, Point3d at, double angleDeg, double height, ObjectAttributes a, TextJustification j = 131074)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		double num = angleDeg * Math.PI / 180.0;
		Plane plane = default(Plane);
		((Plane)(ref plane))._002Ector(at, new Vector3d(Math.Cos(num), Math.Sin(num), 0.0), new Vector3d(0.0 - Math.Sin(num), Math.Cos(num), 0.0));
		return RhinoStamp.AddText(doc, text, plane, height, "Arial", j, a, Stamp0, "");
	}

	public static List<Guid> Add(RhinoDoc doc, PipelineResult res, string jobId)
	{
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Unknown result type (might be due to invalid IL or missing references)
		//IL_025d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_0379: Unknown result type (might be due to invalid IL or missing references)
		//IL_0390: Unknown result type (might be due to invalid IL or missing references)
		//IL_0405: Unknown result type (might be due to invalid IL or missing references)
		//IL_040a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0423: Unknown result type (might be due to invalid IL or missing references)
		//IL_0439: Unknown result type (might be due to invalid IL or missing references)
		//IL_043e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0443: Unknown result type (might be due to invalid IL or missing references)
		//IL_0459: Unknown result type (might be due to invalid IL or missing references)
		//IL_045e: Unknown result type (might be due to invalid IL or missing references)
		//IL_047b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0491: Unknown result type (might be due to invalid IL or missing references)
		//IL_0496: Unknown result type (might be due to invalid IL or missing references)
		//IL_049b: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_071f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0748: Unknown result type (might be due to invalid IL or missing references)
		//IL_0527: Unknown result type (might be due to invalid IL or missing references)
		//IL_0548: Unknown result type (might be due to invalid IL or missing references)
		//IL_0588: Unknown result type (might be due to invalid IL or missing references)
		List<Guid> list = new List<Guid>();
		DerivedProducts derived = res.Derived;
		if (derived == null)
		{
			return list;
		}
		ModelTransform xf = res.Transform;
		double num = ((xf.Scale == 0.0) ? 1.0 : xf.Scale);
		_exag = xf.Exaggeration;
		_stamp = RhinoStamp.From(res, jobId);
		_ = CultureInfo.InvariantCulture;
		foreach (ContourLabel label in derived.Labels)
		{
			ObjectAttributes a = Attr(doc, "Terrain::Contours::Labels", Color.FromArgb(120, 80, 40), jobId, "contour-label", "Contour label " + label.Text);
			list.Add(Text(doc, label.Text, P(label.X, label.Y, label.Z), label.AngleDeg + xf.RotationDeg, label.TextHeight * num, a, (TextJustification)131074));
		}
		foreach (SpotHeight spot in derived.Spots)
		{
			Color color = ((spot.Kind == SpotKind.Peak) ? Color.FromArgb(170, 30, 30) : ((spot.Kind == SpotKind.Pit) ? Color.FromArgb(30, 60, 170) : Color.FromArgb(60, 60, 60)));
			ObjectAttributes a2 = Attr(doc, "Terrain::Spot heights", color, jobId, "spot-height", $"Spot {spot.Kind} {spot.Text}");
			Point3d val = P(spot.X, spot.Y, spot.Z);
			Guid guid = RhinoStamp.AddPoint(doc, val, a2, Stamp0, "");
			if (guid != Guid.Empty)
			{
				list.Add(guid);
			}
			double num2 = 1.5 * num;
			list.Add(Text(doc, spot.Text, val + new Vector3d(num2 * 0.6, num2 * 0.6, 0.0), xf.RotationDeg, num2, a2, (TextJustification)65537));
		}
		if (derived.Grid != null)
		{
			GridOverlayResult grid = derived.Grid;
			ObjectAttributes a3 = Attr(doc, "Terrain::Grid", Color.FromArgb(90, 90, 90), jobId, "grid");
			double z2 = ((res.Parts.Count > 0) ? res.Parts[0].Surface.Vertices.Where((double _, int i) => i % 3 == 2).DefaultIfEmpty(0.0).Min() : 0.0);
			foreach (GridLine line in grid.Lines)
			{
				((double x, double y) a, (double x, double y) b) ends = line.Ends;
				(double, double) item = ends.a;
				(double, double) item2 = ends.b;
				Guid guid2 = RhinoStamp.AddLine(doc, P(item.Item1, item.Item2, z2), P(item2.Item1, item2.Item2, z2), a3, Stamp0, "");
				if (guid2 != Guid.Empty)
				{
					list.Add(guid2);
				}
			}
			foreach (var intersection in grid.Intersections)
			{
				Point3d val2 = P(intersection.x, intersection.y, z2);
				double num3 = grid.TickLength * num * 0.25;
				list.Add(RhinoStamp.AddLine(doc, val2 - new Vector3d(num3, 0.0, 0.0), val2 + new Vector3d(num3, 0.0, 0.0), a3, Stamp0, ""));
				list.Add(RhinoStamp.AddLine(doc, val2 - new Vector3d(0.0, num3, 0.0), val2 + new Vector3d(0.0, num3, 0.0), a3, Stamp0, ""));
			}
			foreach (GridTick tick in grid.Ticks)
			{
				list.Add(RhinoStamp.AddLine(doc, P(tick.Start.x, tick.Start.y, z2), P(tick.End.x, tick.End.y, z2), a3, Stamp0, ""));
				list.Add(Text(doc, tick.Label, P(tick.TextPoint.x, tick.TextPoint.y, z2), tick.TextRotationDeg + xf.RotationDeg, grid.TextHeight * num, a3, (TextJustification)131074));
			}
			list.RemoveAll((Guid i) => i == Guid.Empty);
		}
		list.AddRange(AddFootprints(doc, res, jobId));
		list.AddRange(AddSections(doc, res, jobId));
		UnderBuildingResult underBuilding = derived.UnderBuilding;
		if (underBuilding != null)
		{
			foreach (UnderBuildingRegion region in underBuilding.Regions)
			{
				ObjectAttributes val3 = Attr(doc, "Terrain::No ground points", Color.FromArgb(192, 112, 0), jobId, "no-support", $"No ground points #{region.Id} ({region.Kind})");
				val3.SetUserString("Terra.Region", region.ToText());
				double z3 = (region.HasElevation ? region.ZMean : 0.0);
				foreach (double[] ring in region.Rings)
				{
					List<Point3d> list2 = new List<Point3d>();
					for (int j = 0; j + 1 < ring.Length; j += 2)
					{
						list2.Add(P(ring[j], ring[j + 1], z3));
					}
					if (list2.Count >= 3)
					{
						list2.Add(list2[0]);
						Guid guid3 = RhinoStamp.AddPolyline(doc, list2, val3, Stamp0, "");
						if (guid3 != Guid.Empty)
						{
							list.Add(guid3);
						}
					}
				}
			}
		}
		list.RemoveAll((Guid i) => i == Guid.Empty);
		return list;
		Point3d P(double x, double y, double z)
		{
			//IL_0025: Unknown result type (might be due to invalid IL or missing references)
			var (num4, num5, num6) = xf.Apply(x, y, z);
			return new Point3d(num4, num5, num6);
		}
	}

	public static List<Guid> AddSections(RhinoDoc doc, PipelineResult res, string jobId)
	{
		List<Guid> list = new List<Guid>();
		DerivedProducts derived = res.Derived;
		if (derived == null || derived.Sections.Count == 0)
		{
			return list;
		}
		ModelTransform xf = res.Transform;
		_exag = xf.Exaggeration;
		_stamp = RhinoStamp.From(res, jobId);
		List<Point3d> list2 = res.Parts.SelectMany((ModelPart p) => from i in Enumerable.Range(0, p.Surface.Vertices.Length / 3)
			select P(p.Surface.Vertices[3 * i], p.Surface.Vertices[3 * i + 1], p.Surface.Vertices[3 * i + 2])).ToList();
		if (list2.Count == 0)
		{
			return list;
		}
		double x2 = list2.Min((Point3d q) => ((Point3d)(ref q)).X);
		double y2 = list2.Min((Point3d q) => ((Point3d)(ref q)).Y);
		double y3 = list2.Max((Point3d q) => ((Point3d)(ref q)).Y);
		double num = list2.Min((Point3d q) => ((Point3d)(ref q)).Z);
		double z2 = list2.Max((Point3d q) => ((Point3d)(ref q)).Z);
		int num2 = 0;
		foreach (SectionProduct section in derived.Sections)
		{
			ObjectAttributes a = Attr(doc, "Terrain::Sections", Color.DarkRed, jobId, "section-job", "Terrain section " + section.Name);
			foreach (Polyline line in section.Result.Lines)
			{
				List<Point3d> list3 = line.Points.Select(((double x, double y, double z) q) => P(q.x, q.y, q.z)).ToList();
				if (list3.Count > 1)
				{
					Guid guid = RhinoStamp.AddPolyline(doc, list3, a, Stamp0, "");
					if (guid != Guid.Empty)
					{
						list.Add(guid);
					}
				}
			}
			double drop = (double)num2++ * (z2 - num + 0.05 * (y3 - y2));
			foreach (List<ProfilePoint> run in section.Result.Runs)
			{
				List<Point3d> list4 = ((IEnumerable<ProfilePoint>)run).Select((Func<ProfilePoint, Point3d>)delegate(ProfilePoint q)
				{
					//IL_0077: Unknown result type (might be due to invalid IL or missing references)
					//IL_007c: Unknown result type (might be due to invalid IL or missing references)
					//IL_0096: Unknown result type (might be due to invalid IL or missing references)
					double num6 = x2 + q.Distance * xf.Scale;
					double num7 = y2 - 0.1 * (y3 - y2);
					double num8 = z2;
					Point3d val = P(q.X, q.Y, q.Z);
					return new Point3d(num6, num7 - (num8 - ((Point3d)(ref val)).Z) - drop, 0.0);
				}).ToList();
				if (list4.Count > 1)
				{
					ObjectAttributes a2 = Attr(doc, "Terrain::Sections", Color.DarkRed, jobId, "section-job", "Terrain profile " + section.Name + " (2D: distance, height)");
					Guid guid2 = RhinoStamp.AddPolyline(doc, list4, a2, Stamp0, "");
					if (guid2 != Guid.Empty)
					{
						list.Add(guid2);
					}
				}
			}
		}
		return list;
		Point3d P(double x, double y, double z)
		{
			//IL_0025: Unknown result type (might be due to invalid IL or missing references)
			var (num3, num4, num5) = xf.Apply(x, y, z);
			return new Point3d(num3, num4, num5);
		}
	}

	public static List<Guid> AddFootprints(RhinoDoc doc, PipelineResult res, string jobId)
	{
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0206: Unknown result type (might be due to invalid IL or missing references)
		//IL_020b: Unknown result type (might be due to invalid IL or missing references)
		List<Guid> list = new List<Guid>();
		DerivedProducts derived = res.Derived;
		if (derived == null)
		{
			return list;
		}
		ModelTransform xf = res.Transform;
		double num = ((xf.Scale == 0.0) ? 1.0 : xf.Scale);
		_exag = xf.Exaggeration;
		_stamp = RhinoStamp.From(res, jobId);
		Point3d val = default(Point3d);
		foreach (FootprintResult footprint in derived.Footprints)
		{
			if (footprint.Report.Corners.Count == 0)
			{
				continue;
			}
			ObjectAttributes a = Attr(doc, "Terrain::Footprints", Color.FromArgb(150, 40, 150), jobId, "footprint", "Footprint " + footprint.Report.Name);
			List<Point3d> list2 = ((IEnumerable<CornerElevation>)footprint.Report.Corners).Select((Func<CornerElevation, Point3d>)delegate(CornerElevation c)
			{
				//IL_0034: Unknown result type (might be due to invalid IL or missing references)
				var (num2, num3, num4) = xf.Apply(c.X, c.Y, c.Z);
				return new Point3d(num2, num3, num4);
			}).ToList();
			if (list2.Count > 2)
			{
				list2.Add(list2[0]);
			}
			if (list2.Count > 2)
			{
				Guid guid = RhinoStamp.AddPolyline(doc, list2, a, Stamp0, "");
				if (guid != Guid.Empty)
				{
					list.Add(guid);
				}
			}
			((Point3d)(ref val))._002Ector(list2.Average((Point3d q) => ((Point3d)(ref q)).X), list2.Average((Point3d q) => ((Point3d)(ref q)).Y), list2.Max((Point3d q) => ((Point3d)(ref q)).Z));
			list.Add(Text(doc, footprint.Report.ToText(), val + new Vector3d(0.0, 0.0, 2.0 * num), xf.RotationDeg, 1.2 * num, a, (TextJustification)65538));
		}
		list.RemoveAll((Guid i) => i == Guid.Empty);
		return list;
	}

	public static int WaterMaterial(RhinoDoc doc, WaterStyleOptions w)
	{
		Color diffuse = Color.FromArgb(79, 134, 181);
		try
		{
			diffuse = ColorTranslator.FromHtml(w.Color);
		}
		catch (Exception)
		{
		}
		return RhinoBuilders.EnsureMaterial(doc, w.MaterialName, diffuse, w.Shine, w.Transparency);
	}
}
