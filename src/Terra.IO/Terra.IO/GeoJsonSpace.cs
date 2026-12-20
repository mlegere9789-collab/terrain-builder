using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

/// <summary>Which coordinates a GeoJSON file holds.</summary>
public enum GeoJsonCoordinates
{
	/// <summary>RFC 7946: longitude and latitude in WGS 84 (degrees), no <c>crs</c> member. The default: every web map and every strict reader places such a file correctly.</summary>
	Wgs84,

	/// <summary>The coordinates of the model's own system with the old <c>crs</c> member (GeoJSON 2008 style). Not RFC 7946: written only on request, and named so in the file.</summary>
	Native,
}

/// <summary>The coordinates and header members of the GeoJSON files of the program, in one place so that every writer follows RFC 7946 the same way.</summary>
public static class GeoJsonSpace
{
	/// <summary>The text of the member that says a native-coordinates file is not RFC 7946.</summary>
	public const string NativeNote = "Not RFC 7946: the coordinates are in the coordinate system named by the crs member (not longitude and latitude); web maps and strict readers place such a file wrongly. Write the default variant for those.";

	/// <summary>The horizontal part of a model coordinate system text ("EPSG:2263+EPSG:6360" gives "EPSG:2263").</summary>
	public static string Horizontal(string crs)
	{
		string text = (crs ?? "").Trim();
		int plus = text.IndexOf('+');
		return plus > 0 ? text.Substring(0, plus).Trim() : text;
	}

	/// <summary>"[lon,lat,z]" (or "[x,y,z]" for the native variant) of a point of the model, with nine decimals for degrees (0.1 mm).</summary>
	public static string Position(string crs, GeoJsonCoordinates mode, double x, double y, double z)
	{
		if (mode == GeoJsonCoordinates.Native)
		{
			return "[" + R(x) + "," + R(y) + "," + R(z) + "]";
		}
		(double Lon, double Lat) ll = ModelCrs.ToLonLat(Horizontal(crs), x, y);
		return "[" + Deg(ll.Lon) + "," + Deg(ll.Lat) + "," + R(z) + "]";
	}

	/// <summary>"[lon,lat]" (or "[x,y]") of a point without height.</summary>
	public static string Position2(string crs, GeoJsonCoordinates mode, double x, double y)
	{
		if (mode == GeoJsonCoordinates.Native)
		{
			return "[" + R(x) + "," + R(y) + "]";
		}
		(double Lon, double Lat) ll = ModelCrs.ToLonLat(Horizontal(crs), x, y);
		return "[" + Deg(ll.Lon) + "," + Deg(ll.Lat) + "]";
	}

	/// <summary>
	/// The geometry of a line: a <c>LineString</c>; when the line crosses the antimeridian (180 degrees of longitude) and the positions are longitude and latitude, a <c>MultiLineString</c> cut at 180 and -180 with the
	/// crossing latitude and height interpolated (RFC 7946 section 3.1.9: a reader would otherwise draw the line across the whole map).
	/// </summary>
	public static string LineGeometry(string crs, GeoJsonCoordinates mode, IReadOnlyList<(double x, double y, double z)> points)
	{
		if (mode == GeoJsonCoordinates.Native)
		{
			return "{\"type\":\"LineString\",\"coordinates\":[" + string.Join(",", points.Select(p => Position(crs, mode, p.x, p.y, p.z))) + "]}";
		}
		string h = Horizontal(crs);
		var ll = new List<(double lon, double lat, double z)>(points.Count);
		foreach (var p in points)
		{
			(double Lon, double Lat) g = ModelCrs.ToLonLat(h, p.x, p.y);
			ll.Add((g.Lon, g.Lat, p.z));
		}
		List<List<(double lon, double lat, double z)>> parts = CutLine(ll);
		string Part(List<(double lon, double lat, double z)> part) => "[" + string.Join(",", part.Select(q => "[" + Deg(q.lon) + "," + Deg(q.lat) + "," + R(q.z) + "]")) + "]";
		if (parts.Count == 1)
		{
			return "{\"type\":\"LineString\",\"coordinates\":" + Part(parts[0]) + "}";
		}
		return "{\"type\":\"MultiLineString\",\"coordinates\":[" + string.Join(",", parts.Select(Part)) + "]}";
	}

	/// <summary>The parts of a line of longitudes and latitudes cut wherever it crosses the antimeridian (a jump of more than 180 degrees of longitude between two positions); one part when it does not.</summary>
	internal static List<List<(double lon, double lat, double z)>> CutLine(IReadOnlyList<(double lon, double lat, double z)> pts)
	{
		var parts = new List<List<(double lon, double lat, double z)>>();
		if (pts.Count == 0)
		{
			parts.Add(new List<(double lon, double lat, double z)>());
			return parts;
		}
		var cur = new List<(double lon, double lat, double z)> { pts[0] };
		for (int i = 1; i < pts.Count; i++)
		{
			var a = pts[i - 1];
			var b = pts[i];
			double dl = b.lon - a.lon;
			if (Math.Abs(dl) > 180.0)
			{
				// b seen from a, one turn of the globe away; the line meets the meridian of 180 (or -180) on the side where a is
				double bl = b.lon + (dl > 0 ? -360.0 : 360.0);
				double edge = dl < 0 ? 180.0 : -180.0;
				double t = (edge - a.lon) / (bl - a.lon);
				double lat = a.lat + t * (b.lat - a.lat);
				double z = a.z + t * (b.z - a.z);
				cur.Add((edge, lat, z));
				AddPart(parts, cur);
				cur = new List<(double lon, double lat, double z)> { (-edge, lat, z) };
			}
			cur.Add(b);
		}
		AddPart(parts, cur);
		if (parts.Count == 0)
		{
			parts.Add(new List<(double lon, double lat, double z)>(pts));
		}
		return parts;
	}

	private static void AddPart(List<List<(double lon, double lat, double z)>> parts, List<(double lon, double lat, double z)> part)
	{
		// a part that is a single position (the line only touches the meridian) draws nothing
		if (part.Count >= 2 && part.Any(q => q.lon != part[0].lon || q.lat != part[0].lat))
		{
			parts.Add(part);
		}
	}

	/// <summary>
	/// The polygons of a ring (x,y pairs of the model) and its holes, each as the text of its coordinate arrays <c>[ring,hole...]</c>. Longitude and latitude positions of a ring that crosses the antimeridian are cut at 180
	/// into one polygon on each side (RFC 7946 section 3.1.9), with the holes that lie on each side; otherwise one polygon. The rings are closed (the first position is repeated).
	/// </summary>
	public static List<string> PolygonParts(string crs, GeoJsonCoordinates mode, double[] outerXY, IReadOnlyList<double[]> holesXY)
	{
		string Native(double[] xy) => ClosedRing(xy.Length / 2, i => Position2(crs, mode, xy[2 * i], xy[2 * i + 1]));
		if (mode == GeoJsonCoordinates.Native)
		{
			return new List<string> { "[" + string.Join(",", new[] { Native(outerXY) }.Concat(holesXY.Select(Native))) + "]" };
		}
		string h = Horizontal(crs);
		List<(double lon, double lat)> ToLl(double[] xy)
		{
			var l = new List<(double lon, double lat)>(xy.Length / 2);
			for (int i = 0; i + 1 < xy.Length; i += 2)
			{
				(double Lon, double Lat) g = ModelCrs.ToLonLat(h, xy[i], xy[i + 1]);
				l.Add((g.Lon, g.Lat));
			}
			return l;
		}
		string Ring(List<(double lon, double lat)> r) => ClosedRing(r.Count, i => "[" + Deg(r[i].lon) + "," + Deg(r[i].lat) + "]");
		var outer = ToLl(outerXY);
		var holes = holesXY.Select(ToLl).ToList();
		if (!CrossesAntimeridian(outer) && !holes.Any(CrossesAntimeridian))
		{
			return new List<string> { "[" + string.Join(",", new[] { Ring(outer) }.Concat(holes.Select(Ring))) + "]" };
		}
		var pieces = CutRing(outer);
		if (pieces == null)
		{
			// a ring that winds round a pole cannot be cut like this: written as it is
			return new List<string> { "[" + string.Join(",", new[] { Ring(outer) }.Concat(holes.Select(Ring))) + "]" };
		}
		var holePieces = holes.SelectMany(x => CutRing(x) ?? new List<List<(double lon, double lat)>> { x }).ToList();
		var result = new List<string>();
		foreach (var piece in pieces)
		{
			var inside = holePieces.Where(hp => hp.Count >= 3 && RingContains(piece, hp[0].lon, hp[0].lat)).ToList();
			result.Add("[" + string.Join(",", new[] { Ring(piece) }.Concat(inside.Select(Ring))) + "]");
		}
		return result;
	}

	private static string ClosedRing(int count, Func<int, string> position)
	{
		var sb = new System.Text.StringBuilder("[");
		for (int i = 0; i <= count; i++)
		{
			if (i > 0)
			{
				sb.Append(',');
			}
			sb.Append(position(i % count));
		}
		return sb.Append(']').ToString();
	}

	private static bool CrossesAntimeridian(List<(double lon, double lat)> ring)
	{
		for (int i = 0; i < ring.Count; i++)
		{
			if (Math.Abs(ring[(i + 1) % ring.Count].lon - ring[i].lon) > 180.0)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// A ring that crosses the antimeridian as the rings (one on each side) that result from cutting it at 180: its longitudes are made continuous, the part west of 180 and the part east of it (moved back by 360) are clipped
	/// from it. Null when the ring does not close after the unwrap (it winds round a pole).
	/// </summary>
	internal static List<List<(double lon, double lat)>> CutRing(List<(double lon, double lat)> ring)
	{
		int n = ring.Count;
		var u = new List<(double lon, double lat)>(n) { ring[0] };
		for (int i = 1; i < n; i++)
		{
			double lon = ring[i].lon;
			double prev = u[i - 1].lon;
			while (lon - prev > 180.0)
			{
				lon -= 360.0;
			}
			while (prev - lon > 180.0)
			{
				lon += 360.0;
			}
			u.Add((lon, ring[i].lat));
		}
		// the closing edge is a short one too, or the ring winds round a pole
		if (Math.Abs(u[0].lon - u[n - 1].lon) > 180.0)
		{
			return null;
		}
		double min = u.Min(p => p.lon);
		double max = u.Max(p => p.lon);
		double edge = max > 180.0 ? 180.0 : (min < -180.0 ? -180.0 : (Math.Abs(max - 180.0) <= Math.Abs(min + 180.0) ? 180.0 : -180.0));
		var low = ClipHalf(u, edge, keepLow: true);
		var high = ClipHalf(u, edge, keepLow: false);
		// the side beyond the meridian comes back to the usual range of longitudes
		double shift = edge > 0 ? -360.0 : 360.0;
		var pieces = new List<List<(double lon, double lat)>>();
		if (low.Count >= 3)
		{
			pieces.Add(edge > 0 ? low : low.Select(p => (p.lon + shift, p.lat)).ToList());
		}
		if (high.Count >= 3)
		{
			pieces.Add(edge > 0 ? high.Select(p => (p.lon + shift, p.lat)).ToList() : high);
		}
		return pieces;
	}

	/// <summary>Sutherland-Hodgman clip of a ring against the half plane of longitudes at most (<paramref name="keepLow"/>) or at least <paramref name="edge"/>.</summary>
	private static List<(double lon, double lat)> ClipHalf(List<(double lon, double lat)> ring, double edge, bool keepLow)
	{
		bool Inside((double lon, double lat) p) => keepLow ? p.lon <= edge : p.lon >= edge;
		var output = new List<(double lon, double lat)>();
		for (int i = 0; i < ring.Count; i++)
		{
			var a = ring[i];
			var b = ring[(i + 1) % ring.Count];
			bool ina = Inside(a);
			bool inb = Inside(b);
			if (ina)
			{
				output.Add(a);
			}
			if (ina != inb)
			{
				double t = (edge - a.lon) / (b.lon - a.lon);
				output.Add((edge, a.lat + t * (b.lat - a.lat)));
			}
		}
		// drop repeated positions
		var clean = new List<(double lon, double lat)>();
		foreach (var p in output)
		{
			if (clean.Count == 0 || clean[clean.Count - 1] != p)
			{
				clean.Add(p);
			}
		}
		if (clean.Count > 1 && clean[0] == clean[clean.Count - 1])
		{
			clean.RemoveAt(clean.Count - 1);
		}
		return clean;
	}

	private static bool RingContains(List<(double lon, double lat)> ring, double x, double y)
	{
		bool inside = false;
		for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
		{
			if ((ring[i].lat > y) != (ring[j].lat > y) && x < (ring[j].lon - ring[i].lon) * (y - ring[i].lat) / (ring[j].lat - ring[i].lat) + ring[i].lon)
			{
				inside = !inside;
			}
		}
		return inside;
	}

	/// <summary>
	/// The members that follow the collection type: for RFC 7946 the name of the system the data came from as a foreign member (never a <c>crs</c> member); for the native variant the old
	/// <c>crs</c> member and the note that the file is not RFC 7946. Both start with a comma; empty when the system is not known and nothing has to be said.
	/// </summary>
	public static string Members(string crs, GeoJsonCoordinates mode, bool urnName = true)
	{
		string h = Horizontal(crs);
		if (mode == GeoJsonCoordinates.Wgs84)
		{
			return h.Length == 0 ? "" : ",\"sourceCrs\":\"" + Esc(h) + "\"";
		}
		string code = System.Text.RegularExpressions.Regex.Match(h, "(\\d{4,6})\\s*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant).Value;
		string note = ",\"terraNote\":\"" + Esc(NativeNote) + "\"";
		if (code.Length == 0)
		{
			return note + ",\"crs_not_recorded\":true";
		}
		return ",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"" + (urnName ? "urn:ogc:def:crs:EPSG::" + code : "EPSG:" + code) + "\"}}" + note;
	}

	/// <summary>Refuses a model without a coordinate system when longitude and latitude are wanted (E201): they cannot be found without it.</summary>
	public static void Require(string crs, GeoJsonCoordinates mode)
	{
		if (mode == GeoJsonCoordinates.Wgs84)
		{
			ModelCrs.RequireNamed(Horizontal(crs));
		}
	}

	private static string R(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static string Deg(double v)
	{
		return v.ToString("0.#########", CultureInfo.InvariantCulture);
	}

	private static string Esc(string s)
	{
		return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
	}
}
