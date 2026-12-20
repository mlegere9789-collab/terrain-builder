using System;
using System.Collections.Generic;
using System.Linq;
using Terra.IO;
using Terra.Style;

namespace Terra.Pipeline;

public static class ContourExport
{
	public static List<GisLine> ToGis(IEnumerable<Polyline> lines)
	{
		return lines.Select((Polyline l) => new GisLine(l.Level, l.IsIndex, l.Points, l.Closed)).ToList();
	}

	public static List<string> WriteShapefile(string path, IEnumerable<Polyline> lines, string crs = "", string? credit = null, Action<string>? note = null)
	{
		return GisExport.WriteShapefile(path, ToGis(lines), crs, credit, note);
	}

	public static void WriteGeoJson(string path, IEnumerable<Polyline> lines, string attribution = "", string crs = "", GeoJsonCoordinates coordinates = GeoJsonCoordinates.Wgs84)
	{
		GisExport.WriteGeoJson(path, ToGis(lines), attribution, urnName: true, crs, coordinates);
	}

	public static Drawing2D ToDrawing(IEnumerable<Polyline> lines, IEnumerable<ContourLabel>? labels = null, string? credit = null)
	{
		Drawing2D drawing2D = new Drawing2D().Layer("CONTOUR", 8, "#8B5A2B").Layer("CONTOUR_INDEX", 30, "#5C3A1A").Layer("CONTOUR_LABELS");
		foreach (Polyline line in lines)
		{
			List<(double, double)> list = line.Points.Select(((double x, double y, double z) p) => (x: p.x, y: p.y)).ToList();
			List<double> list2 = line.Points.Select(((double x, double y, double z) p) => p.z).ToList();
			if (line.Closed && list.Count > 2)
			{
				(double, double) tuple = list[0];
				(double, double) tuple2 = list[list.Count - 1];
				if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2)
				{
					list.RemoveAt(list.Count - 1);
					list2.RemoveAt(list2.Count - 1);
				}
			}
			drawing2D.Add(new DrawPolyline(line.IsIndex ? "CONTOUR_INDEX" : "CONTOUR", list, line.Closed, line.Level, list2));
		}
		if (labels != null)
		{
			foreach (ContourLabel label in labels)
			{
				drawing2D.Text("CONTOUR_LABELS", label.X, label.Y, label.TextHeight, label.AngleDeg, label.Text, centered: true);
			}
		}
		drawing2D.Credit = credit;
		return drawing2D;
	}

	public static void WriteDxf(string path, IEnumerable<Polyline> lines, IEnumerable<ContourLabel>? labels = null, DxfVersion version = DxfVersion.R2000, string? credit = null)
	{
		ToDrawing(lines, labels, credit).WriteDxf(path, version);
	}

	public static Drawing2D SpotsToDrawing(IEnumerable<SpotHeight> spots, double textHeight = 1.5, string? credit = null)
	{
		Drawing2D drawing2D = new Drawing2D().Layer("SPOT_PEAK", 1, "#B22222").Layer("SPOT_PIT", 5, "#1F4FBF").Layer("SPOT_USER", 3, "#2E8B57");
		foreach (SpotHeight spot in spots)
		{
			string layer = spot.Kind switch
			{
				SpotKind.Peak => "SPOT_PEAK", 
				SpotKind.Pit => "SPOT_PIT", 
				_ => "SPOT_USER", 
			};
			double num = textHeight * 0.4;
			drawing2D.Line(layer, spot.X - num, spot.Y, spot.X + num, spot.Y);
			drawing2D.Line(layer, spot.X, spot.Y - num, spot.X, spot.Y + num);
			drawing2D.Text(layer, spot.X + num * 1.5, spot.Y - textHeight / 2.0, textHeight, 0.0, spot.Text);
		}
		drawing2D.Credit = credit;
		return drawing2D;
	}
}
