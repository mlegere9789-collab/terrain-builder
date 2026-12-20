using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Terra.Geodesy;

namespace Terra.IO.Photos;

public static class PhotoCrs
{
	internal sealed class RegistryPhotoCrs : IPhotoCrs
	{
		private readonly string _photo;

		private readonly string _model;

		public string Id { get; }

		public bool IsGeographic { get; }

		private RegistryPhotoCrs(string photo, string model, bool geographic)
		{
			_photo = photo;
			_model = model;
			Id = photo;
			IsGeographic = geographic;
		}

		public static IPhotoCrs? TryCreate(string photo, string model)
		{
			SourceCrsStatus sourceCrsStatus = ModelCrs.Classify(photo);
			if ((uint)sourceCrsStatus <= 1u)
			{
				return null;
			}
			ICrs crs = ModelCrs.TryResolve(photo);
			bool geographic = ((crs is CompoundCrs compoundCrs) ? compoundCrs.Horizontal : crs) is Terra.Geodesy.GeographicCrs;
			return new RegistryPhotoCrs(photo, model, geographic);
		}

		public (double x, double y) ToLambert93(double x, double y)
		{
			return ModelCrs.Convert(_photo, _model, x, y);
		}

		public (double x, double y) FromLambert93(double x, double y)
		{
			return ModelCrs.Convert(_model, _photo, x, y);
		}
	}

	private sealed class Identity2 : IPhotoCrs
	{
		public string Id { get; }

		public bool IsGeographic => false;

		public Identity2(string id)
		{
			Id = id;
		}

		public (double x, double y) ToLambert93(double x, double y)
		{
			return (x: x, y: y);
		}

		public (double x, double y) FromLambert93(double x, double y)
		{
			return (x: x, y: y);
		}
	}

	private sealed class Geographic : IPhotoCrs
	{
		public string Id { get; }

		public bool IsGeographic => true;

		public Geographic(string id)
		{
			Id = id;
		}

		public (double x, double y) ToLambert93(double lon, double lat)
		{
			return Lambert93.Forward(lat, lon);
		}

		public (double x, double y) FromLambert93(double x, double y)
		{
			(double LatDeg, double LonDeg) tuple = Lambert93.Inverse(x, y);
			var (item, _) = tuple;
			return (x: tuple.LonDeg, y: item);
		}
	}

	private sealed class Identity : IPhotoCrs
	{
		public string Id => "EPSG:2154";

		public bool IsGeographic => false;

		public (double x, double y) ToLambert93(double x, double y)
		{
			return (x: x, y: y);
		}

		public (double x, double y) FromLambert93(double x, double y)
		{
			return (x: x, y: y);
		}
	}

	private sealed class Projected : IPhotoCrs
	{
		private readonly Func<double, double, (double, double)> _fwd;

		private readonly Func<double, double, (double, double)> _inv;

		public string Id { get; }

		public bool IsGeographic => false;

		public Projected(string id, Func<double, double, (double, double)> fwd, Func<double, double, (double, double)> inv)
		{
			Id = id;
			_fwd = fwd;
			_inv = inv;
		}

		public (double x, double y) ToLambert93(double x, double y)
		{
			(double, double) tuple = _inv(x, y);
			var (lonDeg, _) = tuple;
			return Lambert93.Forward(tuple.Item2, lonDeg);
		}

		public (double x, double y) FromLambert93(double x, double y)
		{
			var (arg, arg2) = Lambert93.Inverse(x, y);
			return _fwd(arg2, arg);
		}
	}

	public const string L93 = "EPSG:2154";

	private static readonly Dictionary<string, IPhotoCrs> ModelCache = new Dictionary<string, IPhotoCrs>();

	private static readonly Dictionary<string, IPhotoCrs> Cache = new Dictionary<string, IPhotoCrs>();

	private static readonly object Gate = new object();

	public const double WgsA = 6378137.0;

	public const double WgsF = 0.0033528106647474805;

	public const string DatumNote = "WGS84, ETRS89 and RGF93 are treated as the same datum (they differ by about a metre or less).";

	public static Func<string, IPhotoCrs?>? External { get; set; } = (string id) => RegistryPhotoCrs.TryCreate(id, "EPSG:2154");


	public static IPhotoCrs Lambert93Crs { get; } = new Identity();


	public static bool IsIdentity(IPhotoCrs crs)
	{
		if (crs is Identity || crs is Identity2)
		{
			return true;
		}
		return false;
	}

	public static IPhotoCrs? TryGet(string? crs, string modelCrs)
	{
		if (ModelCrs.IsLambert93(modelCrs))
		{
			return TryGet(crs);
		}
		string text = Canonical(crs) ?? (string.IsNullOrWhiteSpace(crs) ? null : crs);
		if (text == null)
		{
			return null;
		}
		if (CrsRegistry.NormalizeCode(text) == CrsRegistry.NormalizeCode(modelCrs))
		{
			return new Identity2(modelCrs);
		}
		lock (Gate)
		{
			string key = text + "->" + modelCrs;
			if (ModelCache.TryGetValue(key, out IPhotoCrs value))
			{
				return value;
			}
			value = RegistryPhotoCrs.TryCreate(text, modelCrs);
			if (value != null)
			{
				ModelCache[key] = value;
			}
			return value;
		}
	}

	public static string? Canonical(string? s)
	{
		if (string.IsNullOrWhiteSpace(s))
		{
			return null;
		}
		s = s.Trim();
		Match match = Regex.Match(s, "^(?:urn:ogc:def:crs:)?(?:EPSG)?[:/]*(?:\\d+(?:\\.\\d+)*:)?:?(\\d{4,6})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return "EPSG:" + match.Groups[1].Value;
		}
		match = Regex.Match(s, "EPSG[:/]+(?:\\d+(?:\\.\\d+)*[:/]+)?(\\d{4,6})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return "EPSG:" + match.Groups[1].Value;
		}
		switch (s.ToUpperInvariant())
		{
		case "CRS84":
		case "WGS84":
		case "OGC:CRS84":
		case "WGS 84":
			return "EPSG:4326";
		case "RGF93":
			// RGF93 is a datum (a frame), not one projection: latitude and longitude on it; the Lambert-93 grid has to be named
			return "EPSG:4171";
		case "LAMBERT93":
		case "LAMBERT-93":
			return "EPSG:2154";
		default:
			return null;
		}
	}

	public static IPhotoCrs? TryGet(string? crs)
	{
		string text = Canonical(crs);
		if (text == null)
		{
			return External?.Invoke(crs ?? "");
		}
		lock (Gate)
		{
			if (Cache.TryGetValue(text, out IPhotoCrs value))
			{
				return value;
			}
			value = Build(text) ?? External?.Invoke(text);
			if (value != null)
			{
				Cache[text] = value;
			}
			return value;
		}
	}

	private static IPhotoCrs? Build(string id)
	{
		int num = int.Parse(id.Substring(5, id.Length - 5), System.Globalization.CultureInfo.InvariantCulture);
		bool flag;
		switch (num)
		{
		case 2154:
			return Lambert93Crs;
		case 4171:
		case 4258:
		case 4326:
		case 4965:
		case 4979:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return new Geographic(id);
		}
		if (num == 3857 || num == 900913 || num == 102100 || num == 102113)
		{
			return new Projected(id, (double lon, double lat) => (6378137.0 * lon * Math.PI / 180.0, 6378137.0 * Math.Log(Math.Tan(Math.PI / 4.0 + lat * Math.PI / 360.0))), (double x, double y) => (x / 6378137.0 * 180.0 / Math.PI, (2.0 * Math.Atan(Math.Exp(y / 6378137.0)) - Math.PI / 2.0) * 180.0 / Math.PI));
		}
		int num2 = 0;
		bool flag2 = false;
		if (num >= 32601 && num <= 32660)
		{
			num2 = num - 32600;
		}
		else if (num >= 32701 && num <= 32760)
		{
			num2 = num - 32700;
			flag2 = true;
		}
		else if (num >= 25828 && num <= 25838)
		{
			num2 = num - 25800;
		}
		if (num2 > 0)
		{
			TransverseMercator @object = new TransverseMercator(6378137.0, 0.0033528106647474805, 0.9996, (double)(num2 * 6 - 183) * Math.PI / 180.0, 500000.0, flag2 ? 10000000 : 0);
			return new Projected(id, @object.Forward, @object.Inverse);
		}
		if (num >= 3942 && num <= 3950)
		{
			double num3 = (double)(42 + (num - 3942)) * Math.PI / 180.0;
			LambertConic object2 = new LambertConic(6378137.0, 0.003352810681182319, num3, Math.PI / 60.0, num3 - Math.PI / 240.0, num3 + Math.PI / 240.0, 1700000.0, 1200000.0 + (double)(num - 3942) * 1000000.0);
			return new Projected(id, object2.Forward, object2.Inverse);
		}
		return null;
	}

	public static string Describe(string id)
	{
		return id switch
		{
			"EPSG:2154" => "RGF93 / Lambert-93", 
			"EPSG:4326" => "WGS 84 (lon/lat)", 
			"EPSG:4258" => "ETRS89 (lon/lat)", 
			"EPSG:4171" => "RGF93 (lon/lat)", 
			"EPSG:3857" => "WGS 84 / Pseudo-Mercator", 
			_ => id, 
		};
	}
}
