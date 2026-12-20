using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Geodesy;

public static class ModelCrs
{
	private static readonly ConcurrentDictionary<string, CrsTransformer> Cache = new ConcurrentDictionary<string, CrsTransformer>(StringComparer.Ordinal);

	private static readonly ConcurrentDictionary<string, CrsTransformer> GeoCache = new ConcurrentDictionary<string, CrsTransformer>(StringComparer.Ordinal);

	public const double EarthAnchorLimitMetres = 1000.0;

	public static bool IsLambert93(string? id)
	{
		if (id != null && id.Length > 0)
		{
			if (!(id == "EPSG:2154"))
			{
				return CrsRegistry.NormalizeCode(id) == "2154";
			}
			return true;
		}
		return false;
	}

	/// <summary>No country default: a missing coordinate system is error E201, never silently Lambert-93.</summary>
	public static void RequireNamed(string? crsId)
	{
		if (string.IsNullOrWhiteSpace(crsId))
		{
			throw new TerraException(Messages.E201("no coordinate system was given for this position"));
		}
	}

	public static ICrs? TryResolve(string? id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		try
		{
			return CrsParser.Parse(id);
		}
		catch (CrsException)
		{
			return null;
		}
		catch (ArgumentException)
		{
			return null;
		}
		catch (FormatException)
		{
			return null;
		}
		catch (KeyNotFoundException)
		{
			return null;
		}
	}

	public static SourceCrsStatus Classify(string? id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return SourceCrsStatus.Missing;
		}
		if (IsLambert93(id))
		{
			return SourceCrsStatus.Lambert93;
		}
		ICrs crs = TryResolve(id);
		if (crs == null)
		{
			return SourceCrsStatus.Unknown;
		}
		if (!(((crs is CompoundCrs compoundCrs) ? compoundCrs.Horizontal : crs) is ProjectedCrs projectedCrs) || !(Math.Abs(projectedCrs.UnitToMetre - 1.0) < 1E-12))
		{
			return SourceCrsStatus.NotMetric;
		}
		return SourceCrsStatus.KnownOther;
	}

	public static string Describe(string? id)
	{
		ICrs crs = TryResolve(id);
		if (crs != null)
		{
			if (crs.Name.Length <= 0)
			{
				return id;
			}
			return id + " (" + crs.Name + ")";
		}
		return id ?? "";
	}

	public static CrsTransformer Transformer(string from, string to)
	{
		string from2 = from;
		string to2 = to;
		string key = from2 + "\n" + to2;
		return Cache.GetOrAdd(key, (string _) => CrsTransformer.Create(from2, to2));
	}

	/// <summary>
	/// Transformer used to GEOLOCATE a model position (sun, weather, Earth anchor, climate, probes): a position that is only needed to a
	/// few hundred metres.  A datum with no known shift to WGS 84 (EPSG gives only a ballpark) is accepted here with the latitude and longitude kept as they are (PROJ's ballpark offset), so a
	/// LiDAR set in such a national grid can still be placed on Earth; <see cref="GeolocationAccuracyM"/> says how good that is.
	/// Data conversions (<see cref="Convert"/>, <see cref="Transformer"/>) stay strict.
	/// </summary>
	private static CrsTransformer GeoTransformer(string from, string to)
	{
		string from2 = from;
		string to2 = to;
		string key = from2 + "\n" + to2;
		return GeoCache.GetOrAdd(key, (string _) => CrsTransformer.Create(from2, to2, new TransformOptions
		{
			AllowBallpark = true
		}));
	}

	/// <summary>
	/// Accuracy (metres) of the geographic position that <see cref="ToLonLat"/> returns for this point, from the datum operation that
	/// covers the point: 0 for WGS 84 itself and the exact frames, the operation's stated accuracy otherwise, NaN when no known
	/// operation covers the point or none states an accuracy (ballpark: the error can reach hundreds of metres).
	/// </summary>
	public static double GeolocationAccuracyM(string crsId, double x, double y)
	{
		RequireNamed(crsId);
		if (IsLambert93(crsId))
		{
			return 0.0;
		}
		CrsTransformer t = GeoTransformer(crsId, "EPSG:4326");
		ICrs src = t.Source;
		ICrs geo = (src is CompoundCrs cc) ? cc.Horizontal : src;
		if (geo is ProjectedCrs p)
		{
			geo = p.Base;
		}
		if (geo is GeographicCrs g && !(src is GeographicCrs))
		{
			(double X, double Y, double Z) own = CrsTransformer.Create(src, g).Transform(x, y);
			return t.AccuracyAt(own.X, own.Y);
		}
		return t.AccuracyAt(x, y);
	}

	/// <summary>
	/// True when the position lies outside the area of use that EPSG publishes for the CRS (a Lambert-93 coordinate in Chile, a UTM
	/// zone 20 degrees from its central meridian ...): the numbers are then extrapolated, not wrong by construction but not reliable.
	/// <paramref name="message"/> is an English description for logs; UI text goes through the message catalog.
	/// </summary>
	public static bool OutsideAreaOfUse(string crsId, double x, double y, out string message)
	{
		message = "";
		ICrs crs = TryResolve(crsId);
		double[] area = crs?.AreaOfUse;
		if (crs == null || area == null || area.Length < 4 || double.IsNaN(area[0]) || crs is GeographicCrs)
		{
			return false;
		}
		(double Lon, double Lat) ll = ToLonLat(crsId, x, y);
		if (DatumOperation.AreaContains(area, ll.Lon, ll.Lat))
		{
			return false;
		}
		message = crsId + " (" + crs.Name + ") is defined for lon " + Fmt(area[0]) + ".." + Fmt(area[2]) + ", lat " + Fmt(area[1]) + ".." + Fmt(area[3]) + "; the position " + Fmt(ll.Lon) + ", " + Fmt(ll.Lat) + " is outside it.";
		return true;
	}

	public static (double X, double Y) Convert(string from, string to, double x, double y)
	{
		if (string.Equals(from, to, StringComparison.Ordinal))
		{
			return (X: x, Y: y);
		}
		if (IsLambert93(from) && IsGeographicWgs84(to))
		{
			(double LatDeg, double LonDeg) tuple = Lambert93.Inverse(x, y);
			var (item, _) = tuple;
			return (X: tuple.LonDeg, Y: item);
		}
		if (IsGeographicWgs84(from) && IsLambert93(to))
		{
			return Lambert93.Forward(y, x);
		}
		(double, double, double) tuple3 = Transformer(from, to).Transform(x, y);
		return (X: tuple3.Item1, Y: tuple3.Item2);
	}

	public static (double Lon, double Lat) ToLonLat(string crsId, double x, double y)
	{
		RequireNamed(crsId);
		if (IsLambert93(crsId))
		{
			(double LatDeg, double LonDeg) tuple = Lambert93.Inverse(x, y);
			var (item, _) = tuple;
			return (Lon: tuple.LonDeg, Lat: item);
		}
		(double, double, double) tuple3 = GeoTransformer(crsId, "EPSG:4326").Transform(x, y);
		return (Lon: tuple3.Item1, Lat: tuple3.Item2);
	}

	public static (double X, double Y) FromLonLat(string crsId, double lon, double lat)
	{
		RequireNamed(crsId);
		if (IsLambert93(crsId))
		{
			return Lambert93.Forward(lat, lon);
		}
		(double, double, double) tuple = GeoTransformer("EPSG:4326", crsId).Transform(lon, lat);
		return (X: tuple.Item1, Y: tuple.Item2);
	}

	private static bool IsGeographicWgs84(string id)
	{
		switch (CrsRegistry.NormalizeCode(id))
		{
		case "4326":
		case "4258":
		case "4171":
		case "CRS84":
			return true;
		default:
			return false;
		}
	}

	public static double FarthestCornerKm(double xmin, double ymin, double xmax, double ymax, double originX, double originY)
	{
		double num = 0.0;
		(double, double)[] array = new(double, double)[4]
		{
			(xmin, ymin),
			(xmin, ymax),
			(xmax, ymin),
			(xmax, ymax)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(double, double) tuple = array[i];
			double item = tuple.Item1;
			double item2 = tuple.Item2;
			num = Math.Max(num, Math.Sqrt((item - originX) * (item - originX) + (item2 - originY) * (item2 - originY)));
		}
		return num / 1000.0;
	}

	public static string Fmt(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	public static double GridConvergenceDeg(string crsId, double x, double y)
	{
		(double Lon, double Lat) tuple = ToLonLat(crsId, x, y);
		double item = tuple.Lon;
		double item2 = tuple.Lat;
		(double Lon, double Lat) tuple2 = ToLonLat(crsId, x, y + 10.0);
		double item3 = tuple2.Lon;
		double item4 = tuple2.Lat;
		double num = item2 * Math.PI / 180.0;
		double num2 = Math.Sqrt(1.0 - 0.0066943800229 * Math.Sin(num) * Math.Sin(num));
		double num3 = 1.0 / num2;
		double num4 = 0.9933056199771 / (num2 * num2 * num2);
		double dLon = item3 - item;
		dLon -= Math.Floor((dLon + 180.0) / 360.0) * 360.0;
		if (dLon >= 180.0)
		{
			dLon -= 360.0;
		}
		double y2 = dLon * num3 * Math.Cos(num);
		double x2 = (item4 - item2) * num4;
		return Math.Atan2(y2, x2) * 180.0 / Math.PI;
	}

	public static EarthAnchorData EarthAnchor(string crsId, double originX, double originY, double elevation = 0.0)
	{
		(double Lon, double Lat) tuple = ToLonLat(crsId, originX, originY);
		var (longitudeDeg, _) = tuple;
		return new EarthAnchorData(tuple.Lat, longitudeDeg, elevation, GridConvergenceDeg(crsId, originX, originY), AnchorDatumNote(crsId));
	}

	/// <summary>What the anchor's latitude and longitude are relative to, written from the model's own coordinate system and the accuracy of its conversion to WGS 84.</summary>
	public static string AnchorDatumNote(string crsId)
	{
		string name = Describe(crsId);
		if (IsLambert93(crsId))
		{
			return name + ": RGF93 / ETRS89 / WGS 84 latitude and longitude (they agree to about a metre in France)";
		}
		try
		{
			CrsTransformer t = Transformer(crsId, "EPSG:4326");
			if (t.AccuracyM > 0.0)
			{
				return name + ": latitude and longitude converted to WGS 84 with a datum-shift accuracy of about " + t.AccuracyM.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " m";
			}
			return name + ": latitude and longitude on WGS 84 (no datum shift needed, or its accuracy is not recorded)";
		}
		catch (CrsException)
		{
			return name + ": latitude and longitude as converted by the plug-in; the accuracy of the datum conversion is not known";
		}
	}
}
