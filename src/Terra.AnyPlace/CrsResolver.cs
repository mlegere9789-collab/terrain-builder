using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>
/// Decides the model coordinate system. There is NO country default: unless a coordinate system is named, read from the data,
/// or the user explicitly asked for "automatic", the answer is error E201.
/// </summary>
public static class CrsResolver
{
	public const string UpsNorth = "EPSG:5041";

	public const string UpsSouth = "EPSG:5042";

	/// <summary>Scale variation above which a one-zone map is called wide (1000 ppm = 1 m per km).</summary>
	public const double WideZonePpm = 1000.0;

	/// <summary>Automatic zone for a position: UTM (Norway/Svalbard exceptions) or UPS near the poles.</summary>
	public static CrsChoice AutoUtm(double lat, double lon, string family = "WGS84")
	{
		return AutoUtm(new GeoBox(lon, lat, lon, lat), family);
	}

	/// <summary>Automatic zone for a box: the zone of its centre, with warnings when the box is wide, crosses zones or the antimeridian.</summary>
	public static CrsChoice AutoUtm(GeoBox box, string family = "WGS84")
	{
		double lat = box.CenterLat;
		double lon = box.CenterLon;
		List<Msg> warnings = new List<Msg>();
		int zone = UtmZones.ZoneFor(lat, lon);
		if (zone == 0)
		{
			bool north = lat > 0.0;
			string epsg = north ? UpsNorth : UpsSouth;
			string label = north ? "WGS 84 / UPS North (E,N)" : "WGS 84 / UPS South (E,N)";
			if (box.South <= UtmZones.UtmNorthLimit && box.North > UtmZones.UtmNorthLimit || box.South < UtmZones.UtmSouthLimit && box.North >= UtmZones.UtmSouthLimit)
			{
				warnings.Add(AnyPlaceMessages.W1046("the area reaches from the polar cap into the UTM zones"));
			}
			return new CrsChoice(epsg, label, CrsSource.AutoUtm, "Polar cap: UTM stops at 84 N and 80 S, the universal polar stereographic grid is used.", warnings, 0.0);
		}
		bool south = lat < 0.0;
		string code;
		string famUsed = family;
		try
		{
			code = CrsRegistry.UtmCode(zone, south, family);
		}
		catch (CrsException)
		{
			code = CrsRegistry.UtmCode(zone, south, "WGS84");
			famUsed = "WGS84";
		}
		double cm = UtmZones.CentralMeridian(zone);
		double maxDev = 0.0;
		double minK = double.MaxValue;
		double maxK = double.MinValue;
		double[] lons = { box.West, box.CenterLon, box.West + box.Width };
		double[] lats = { box.South, box.North, lat };
		foreach (double lo in lons)
		{
			foreach (double la in lats)
			{
				double k = UtmZones.ScaleFactor(Num.Clamp(la, -80.0, 84.0), Num.WrapLon(lo), zone);
				minK = Math.Min(minK, k);
				maxK = Math.Max(maxK, k);
				maxDev = Math.Max(maxDev, Math.Abs(Num.WrapLon(lo - cm)));
			}
		}
		double ppm = Math.Max(Math.Abs(maxK - 0.9996), Math.Abs(minK - 0.9996)) / 0.9996 * 1e6;
		if (box.CrossesAntimeridian)
		{
			warnings.Add(AnyPlaceMessages.W1046("the area crosses the 180 degree meridian; the zone of its centre was used"));
		}
		else if (maxDev > 3.0 + 1e-9)
		{
			warnings.Add(AnyPlaceMessages.W1046("the area reaches " + Num.F(maxDev, 1) + " degrees from the zone's central meridian (zone edge is 3 degrees)"));
		}
		else if (ppm > WideZonePpm)
		{
			warnings.Add(AnyPlaceMessages.W1046("the scale varies by " + Num.F(ppm, 0) + " ppm inside the area"));
		}
		string label2 = (famUsed.Equals("WGS84", StringComparison.OrdinalIgnoreCase) ? "WGS 84" : famUsed) + " / UTM zone " + zone.ToString(CultureInfo.InvariantCulture) + (south ? "S" : "N");
		string reason = "Zone " + zone.ToString(CultureInfo.InvariantCulture) + (south ? "S" : "N") + " (band " + UtmZones.BandFor(lat, lon) + ") contains the centre of the area" + ExceptionNote(lat, lon, zone) + ".";
		return new CrsChoice(code, label2, CrsSource.AutoUtm, reason, warnings, ppm);
	}

	private static string ExceptionNote(double lat, double lon, int zone)
	{
		int plain = Num.Clamp((int)Math.Floor((Num.WrapLon(lon) + 180.0) / 6.0) + 1, 1, 60);
		if (plain == zone)
		{
			return "";
		}
		return " (a Norway/Svalbard exception: the plain zone would be " + plain.ToString(CultureInfo.InvariantCulture) + ")";
	}

	/// <summary>
	/// The one entry point for "which coordinate system?". Order: a named system, the system found in the data, an explicit automatic request.
	/// Anything else is error E201 (no default country, no default projection).
	/// </summary>
	public static CrsChoice Resolve(string named, string fromData, bool autoRequested, GeoBox? box, string context)
	{
		if (!string.IsNullOrWhiteSpace(named))
		{
			return Check(named.Trim(), CrsSource.Named, "Named by the user.");
		}
		if (!string.IsNullOrWhiteSpace(fromData))
		{
			return Check(fromData.Trim(), CrsSource.FromData, "Read from the data.");
		}
		if (autoRequested && box.HasValue)
		{
			return AutoUtm(box.Value);
		}
		throw new TerraException(Messages.E201(string.IsNullOrWhiteSpace(context) ? "no coordinate system was named" : context + ": no coordinate system was named"));
	}

	private static CrsChoice Check(string text, CrsSource source, string reason)
	{
		ICrs crs;
		try
		{
			crs = CrsParser.Parse(text);
		}
		catch (CrsException ex)
		{
			throw new TerraException(GeodesyMessages.E341(text + " - " + ex.Message));
		}
		return new CrsChoice(crs.Id, crs.Name, source, reason, new Msg[0], 0.0);
	}
}
