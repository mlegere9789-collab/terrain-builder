using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Terra.AnyPlace;

/// <summary>Polygon / box intersection on GeoJSON Polygon and MultiPolygon geometries (planar, in degrees).</summary>
internal static class GeoJsonGeometry
{
	/// <summary>True when the geometry's polygons touch the area; also returns the geometry's bounding box.</summary>
	public static bool Intersects(JsonElement geometry, GeoBox area, out GeoBox? bounds)
	{
		bounds = null;
		string type = geometry.TryGetProperty("type", out JsonElement t) && t.ValueKind == JsonValueKind.String ? t.GetString() : "";
		JsonElement coords;
		if (!geometry.TryGetProperty("coordinates", out coords) || coords.ValueKind != JsonValueKind.Array)
		{
			return false;
		}
		List<List<(double X, double Y)>> rings = new List<List<(double, double)>>();
		if (type == "Polygon")
		{
			ReadPolygon(coords, rings);
		}
		else if (type == "MultiPolygon")
		{
			foreach (JsonElement poly in coords.EnumerateArray())
			{
				ReadPolygon(poly, rings);
			}
		}
		else
		{
			return false;
		}
		if (rings.Count == 0)
		{
			return false;
		}
		double w = double.MaxValue;
		double s = double.MaxValue;
		double e = double.MinValue;
		double n = double.MinValue;
		foreach (List<(double X, double Y)> ring in rings)
		{
			foreach ((double x, double y) in ring)
			{
				w = Math.Min(w, x);
				e = Math.Max(e, x);
				s = Math.Min(s, y);
				n = Math.Max(n, y);
			}
		}
		try
		{
			bounds = new GeoBox(w, s, e, n);
		}
		catch (ArgumentException)
		{
			return false;
		}
		foreach (GeoBox part in area.Parts())
		{
			if (e < part.West || w > part.East || n < part.South || s > part.North)
			{
				continue;
			}
			foreach (List<(double X, double Y)> ring in rings)
			{
				if (RingTouchesBox(ring, part))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static void ReadPolygon(JsonElement poly, List<List<(double X, double Y)>> rings)
	{
		// only the outer ring decides whether a project touches the area (holes are ignored on purpose: a hole is still inside the outline)
		foreach (JsonElement ringEl in poly.EnumerateArray())
		{
			List<(double, double)> ring = new List<(double, double)>();
			foreach (JsonElement pt in ringEl.EnumerateArray())
			{
				if (pt.ValueKind == JsonValueKind.Array && pt.GetArrayLength() >= 2)
				{
					ring.Add((pt[0].GetDouble(), pt[1].GetDouble()));
				}
			}
			if (ring.Count >= 3)
			{
				rings.Add(ring);
			}
			break;
		}
	}

	internal static bool RingTouchesBox(List<(double X, double Y)> ring, GeoBox b)
	{
		// a vertex inside the box
		foreach ((double x, double y) in ring)
		{
			if (x >= b.West && x <= b.East && y >= b.South && y <= b.North)
			{
				return true;
			}
		}
		// a box corner inside the polygon
		(double, double)[] corners = { (b.West, b.South), (b.East, b.South), (b.East, b.North), (b.West, b.North) };
		foreach ((double cx, double cy) in corners)
		{
			if (PointInRing(ring, cx, cy))
			{
				return true;
			}
		}
		// an edge crossing an edge
		for (int i = 0; i < ring.Count; i++)
		{
			(double ax, double ay) = ring[i];
			(double bx, double by) = ring[(i + 1) % ring.Count];
			for (int k = 0; k < 4; k++)
			{
				(double px, double py) = corners[k];
				(double qx, double qy) = corners[(k + 1) % 4];
				if (SegmentsCross(ax, ay, bx, by, px, py, qx, qy))
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static bool PointInRing(List<(double X, double Y)> ring, double px, double py)
	{
		bool inside = false;
		for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
		{
			(double xi, double yi) = ring[i];
			(double xj, double yj) = ring[j];
			if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi)
			{
				inside = !inside;
			}
		}
		return inside;
	}

	private static bool SegmentsCross(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
	{
		double d1 = Cross(cx, cy, dx, dy, ax, ay);
		double d2 = Cross(cx, cy, dx, dy, bx, by);
		double d3 = Cross(ax, ay, bx, by, cx, cy);
		double d4 = Cross(ax, ay, bx, by, dx, dy);
		return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
	}

	private static double Cross(double ox, double oy, double ax, double ay, double bx, double by)
	{
		return (ax - ox) * (by - oy) - (ay - oy) * (bx - ox);
	}
}
