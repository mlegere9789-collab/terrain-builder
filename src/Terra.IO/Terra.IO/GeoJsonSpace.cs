using System;
using System.Globalization;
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
