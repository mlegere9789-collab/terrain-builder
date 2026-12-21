using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

public static class ProjString
{
	private static readonly Dictionary<string, double> PrimeMeridians = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
	{
		["greenwich"] = 0.0,
		["lisbon"] = -9.131906111111,
		["paris"] = 2.337229166667,
		["bogota"] = -74.080916666667,
		["madrid"] = -3.687938888889,
		["rome"] = 12.452333333333,
		["bern"] = 7.439583333333,
		["jakarta"] = 106.807719444444,
		["ferro"] = -17.666666666667,
		["brussels"] = 4.367975,
		["stockholm"] = 18.058277777778,
		["athens"] = 23.7163375,
		["oslo"] = 10.722916666667
	};

	private static readonly Dictionary<string, double> LinearUnits = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
	{
		["m"] = 1.0,
		["km"] = 1000.0,
		["dm"] = 0.1,
		["cm"] = 0.01,
		["mm"] = 0.001,
		["ft"] = 0.3048,
		["us-ft"] = 0.3048006096012192,
		["in"] = 0.0254,
		["yd"] = 0.9144,
		["mi"] = 1609.344,
		["link"] = 0.201168,
		["ch"] = 20.1168,
		["fath"] = 1.8288,
		["kmi"] = 1852.0,
		["ind-ft"] = 0.30479841,
		["ind-yd"] = 0.91439523,
		["us-yd"] = 0.9144018288036576,
		["us-in"] = 0.025400050800101603,
		["us-mi"] = 1609.3472186944373
	};

	public static double ParseAngle(string s)
	{
		s = s.Trim();
		if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return result;
		}
		Match match = Regex.Match(s, "^([+-]?\\d+(?:\\.\\d+)?)[d°]\\s*(?:(\\d+(?:\\.\\d+)?)')?\\s*(?:(\\d+(?:\\.\\d+)?)(?:\"|''))?\\s*([NSEWnsew])?$", RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			throw new CrsException("Cannot read the angle '" + s + "'.");
		}
		double num = Math.Abs(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
		if (match.Groups[2].Success)
		{
			num += double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) / 60.0;
		}
		if (match.Groups[3].Success)
		{
			num += double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) / 3600.0;
		}
		if (!match.Groups[1].Value.StartsWith("-") && (!match.Groups[4].Success || !"SsWw".Contains(match.Groups[4].Value)))
		{
			return num;
		}
		return -num;
	}

	public static ICrs Parse(string text)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match item in Regex.Matches(text, "\\+(\\w+)(?:=(\"[^\"]*\"|\\S*))?", RegexOptions.CultureInvariant))
		{
			dictionary[item.Groups[1].Value] = (item.Groups[2].Success ? item.Groups[2].Value.Trim('"') : null);
		}
		if (dictionary.TryGetValue("init", out var value) && value != null)
		{
			if (!value.StartsWith("epsg:", StringComparison.OrdinalIgnoreCase))
			{
				throw new CrsException("+init=" + value + " is not supported (only +init=epsg:code).");
			}
			return CrsRegistry.Get(value);
		}
		if (!dictionary.TryGetValue("proj", out var value2) || value2 == null)
		{
			throw new CrsException("The PROJ string has no +proj=.");
		}
		value2 = value2.ToLowerInvariant();
		List<string> list = new List<string>();
		Ellipsoid el = Ellipsoid.Wgs84;
		HelmertShift helmertShift = null;
		string text2 = "unknown datum";
		bool flag = true;
		string valueOrDefault = dictionary.GetValueOrDefault("datum");
		if (valueOrDefault != null)
		{
			switch (valueOrDefault.ToLowerInvariant())
			{
			case "wgs84":
				el = Ellipsoid.Wgs84;
				helmertShift = HelmertShift.Identity;
				text2 = "WGS 84";
				break;
			case "nad83":
				el = Ellipsoid.Grs80;
				helmertShift = HelmertShift.Identity;
				text2 = "NAD83";
				break;
			case "nad27":
				el = new Ellipsoid("Clarke 1866", 6378206.4, 294.978698213898);
				helmertShift = null;
				text2 = "NAD27";
				break;
			case "osgb36":
				el = Ellipsoid.Airy1830;
				helmertShift = new HelmertShift(446.448, -125.157, 542.06, 0.15, 0.247, 0.842, -20.489, "OSGB36 to WGS 84 (EPSG:1314), accuracy about 2 m", 2.0);
				text2 = "OSGB36";
				break;
			case "potsdam":
				el = Ellipsoid.Bessel1841;
				helmertShift = new HelmertShift(598.1, 73.7, 418.2, 0.202, 0.045, -2.455, 6.7, "Potsdam to WGS 84 (PROJ datum list)", 3.0);
				text2 = "Potsdam";
				break;
			case "carthage":
				el = new Ellipsoid("Clarke 1880 (IGN)", 6378249.2, 293.4660212936269);
				helmertShift = new HelmertShift(-263.0, 6.0, 431.0, 0.0, 0.0, 0.0, 0.0, "Carthage to WGS 84", 5.0);
				text2 = "Carthage";
				break;
			case "hermannskogel":
				el = Ellipsoid.Bessel1841;
				helmertShift = new HelmertShift(577.326, 90.129, 463.919, 5.137, 1.474, 5.297, 2.4232, "Hermannskogel (MGI) to WGS 84", 3.0);
				text2 = "Hermannskogel";
				break;
			case "ire65":
				el = new Ellipsoid("Airy Modified 1849", 6377340.189, 299.3249646);
				helmertShift = new HelmertShift(482.5, -130.6, 564.6, -1.042, -0.214, -0.631, 8.15, "Ireland 1965 to WGS 84", 3.0);
				text2 = "Ireland 1965";
				break;
			case "nzgd49":
				el = Ellipsoid.International1924;
				helmertShift = new HelmertShift(59.47, -5.04, 187.44, 0.47, -0.1, 1.024, -4.5993, "NZGD49 to WGS 84", 4.0);
				text2 = "NZGD49";
				break;
			default:
				throw new CrsException("Unknown +datum=" + valueOrDefault + ". Give +ellps and +towgs84 instead.");
			}
			flag = helmertShift == null;
		}
		if (dictionary.TryGetValue("ellps", out var value3) && value3 != null)
		{
			if (!CrsRegistry.TryGetNamedEllipsoid(value3, out el))
			{
				throw new CrsException("Unknown ellipsoid '+ellps=" + value3 + "'.");
			}
			if (valueOrDefault == null)
			{
				text2 = value3;
			}
		}
		if (dictionary.ContainsKey("a") || dictionary.ContainsKey("R"))
		{
			double num = (dictionary.ContainsKey("R") ? Num(dictionary, "R") : Num(dictionary, "a"));
			if (dictionary.ContainsKey("R"))
			{
				el = Ellipsoid.Sphere(num);
			}
			else if (dictionary.ContainsKey("b"))
			{
				el = Ellipsoid.FromAB("custom", num, Num(dictionary, "b"));
			}
			else if (dictionary.ContainsKey("rf"))
			{
				el = new Ellipsoid("custom", num, Num(dictionary, "rf"));
			}
			else if (dictionary.ContainsKey("f"))
			{
				el = new Ellipsoid("custom", num, (Num(dictionary, "f") == 0.0) ? 0.0 : (1.0 / Num(dictionary, "f")));
			}
			else if (dictionary.ContainsKey("e"))
			{
				double num2 = Num(dictionary, "e");
				el = new Ellipsoid("custom", num, 1.0 / (1.0 - Math.Sqrt(1.0 - num2 * num2)));
			}
			else if (dictionary.ContainsKey("es"))
			{
				double num3 = Num(dictionary, "es");
				el = new Ellipsoid("custom", num, 1.0 / (1.0 - Math.Sqrt(1.0 - num3)));
			}
			else
			{
				el = Ellipsoid.Sphere(num);
			}
			if (valueOrDefault == null)
			{
				text2 = "custom ellipsoid";
			}
		}
		if (dictionary.TryGetValue("towgs84", out var value4) && value4 != null)
		{
			double[] array = (from x in value4.Split(',')
				select double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
			if (array.Length != 3 && array.Length != 7)
			{
				throw new CrsException("+towgs84 needs 3 or 7 values.");
			}
			helmertShift = HelmertShift.FromArray(array, "from +towgs84");
			flag = false;
		}
		string value5;
		bool flag2 = dictionary.TryGetValue("nadgrids", out value5) && value5 == "@null";
		if (dictionary.ContainsKey("nadgrids") && !flag2)
		{
			throw new CrsException("+nadgrids=" + value5 + " needs a datum-shift grid file, which this engine does not read. Use +towgs84 (a Helmert approximation) or the EPSG code.");
		}
		if (flag2)
		{
			helmertShift = HelmertShift.Identity;
			flag = false;
			list.Add("+nadgrids=@null: no datum shift.");
		}
		if (helmertShift == null && valueOrDefault == null && (el.Equals(Ellipsoid.Grs80) || el.Equals(Ellipsoid.Wgs84)))
		{
			helmertShift = HelmertShift.Identity;
			list.Add("No datum given with a GRS 80 / WGS 84 ellipsoid: assumed equal to WGS 84.");
			flag = false;
		}
		double num4 = 0.0;
		if (dictionary.TryGetValue("pm", out var value6) && value6 != null)
		{
			num4 = (PrimeMeridians.TryGetValue(value6, out var value7) ? value7 : ParseAngle(value6));
		}
		GeodeticDatum geodeticDatum = new GeodeticDatum(text2, el, num4, (flag && helmertShift == null) ? null : helmertShift);
		string text3 = "EN";
		if (dictionary.TryGetValue("axis", out var value8) && value8 != null)
		{
			if (value8.Length < 2)
			{
				throw new CrsException("+axis needs at least two letters.");
			}
			text3 = new string((from c in value8.Take(2)
				select char.ToUpperInvariant(c)).ToArray());
			if (text3.Any((char c) => "ENWS".IndexOf(c) < 0))
			{
				throw new CrsException("Unsupported +axis=" + value8 + ".");
			}
		}
		bool flag3;
		switch (value2)
		{
		case "longlat":
		case "latlong":
		case "lonlat":
		case "latlon":
			flag3 = true;
			break;
		default:
			flag3 = false;
			break;
		}
		ICrs crs;
		if (flag3)
		{
			crs = new GeographicCrs("", "PROJ geographic (" + text2 + ")", geodeticDatum, value2.StartsWith("lat") ? "NE" : "EN", 1.0, is3D: false, null, list);
		}
		else if (value2 == "geocent")
		{
			crs = new GeocentricCrs("", "PROJ geocentric (" + text2 + ")", geodeticDatum);
		}
		else
		{
			double unitToMetre = 1.0;
			string value10;
			if (dictionary.TryGetValue("to_meter", out var value9) && value9 != null)
			{
				unitToMetre = (value9.Contains('/') ? (double.Parse(value9.Split('/')[0], CultureInfo.InvariantCulture) / double.Parse(value9.Split('/')[1], CultureInfo.InvariantCulture)) : double.Parse(value9, CultureInfo.InvariantCulture));
			}
			else if (dictionary.TryGetValue("units", out value10) && value10 != null)
			{
				if (!LinearUnits.TryGetValue(value10, out var value11))
				{
					throw new CrsException("Unknown +units=" + value10 + ".");
				}
				unitToMetre = value11;
			}
			Dictionary<string, double> dictionary2 = new Dictionary<string, double>(StringComparer.Ordinal);
			string[] array2 = new string[10] { "lat_0", "lon_0", "lat_1", "lat_2", "lat_ts", "lonc", "alpha", "gamma", "azi", "width" };
			foreach (string key in array2)
			{
				if (dictionary.TryGetValue(key, out var value12) && value12 != null)
				{
					dictionary2[key] = ParseAngle(value12);
				}
			}
			array2 = new string[5] { "k_0", "k", "x_0", "y_0", "zone" };
			foreach (string key2 in array2)
			{
				if (dictionary.TryGetValue(key2, out var value13) && value13 != null)
				{
					dictionary2[key2] = double.Parse(value13, CultureInfo.InvariantCulture);
				}
			}
			if (dictionary.ContainsKey("south"))
			{
				dictionary2["south"] = 1.0;
			}
			if (dictionary.ContainsKey("no_uoff") || dictionary.ContainsKey("no_off"))
			{
				dictionary2["no_uoff"] = 1.0;
			}
			if (dictionary.ContainsKey("guam"))
			{
				dictionary2["guam"] = 1.0;
			}
			if (dictionary.ContainsKey("hyperbolic"))
			{
				dictionary2["hyperbolic"] = 1.0;
			}
			if (dictionary2.TryGetValue("lon_0", out var value14) && num4 != 0.0)
			{
				dictionary2["lon_0"] = value14 + num4;
			}
			else if (num4 != 0.0)
			{
				dictionary2["lon_0"] = num4;
			}
			if (dictionary2.TryGetValue("lonc", out var value15) && num4 != 0.0)
			{
				dictionary2["lonc"] = value15 + num4;
			}
			string text4 = value2;
			double? sphereRadius = null;
			if (text4 == "webmerc")
			{
				sphereRadius = el.A;
				text4 = "merc";
				dictionary2.Remove("lat_ts");
			}
			else if (text4 == "merc" && !el.IsSphere && dictionary.ContainsKey("a") && dictionary.ContainsKey("b"))
			{
				Num(dictionary, "a");
				Num(dictionary, "b");
			}
			if (text4 == "merc" && el.IsSphere && flag2)
			{
				sphereRadius = el.A;
			}
			if ((text4 == "krovak" || text4 == "mod_krovak") && !dictionary.ContainsKey("axis"))
			{
				text3 = "EN";
			}
			Projection projection = Projection.Create(text4, dictionary2, el);
			GeographicCrs @base = new GeographicCrs("", "PROJ base geographic (" + text2 + ")", sphereRadius.HasValue ? GeodeticDatum.Wgs84 : geodeticDatum, "NE", 1.0, is3D: false, null, list);
			crs = new ProjectedCrs("", $"PROJ {value2} ({text2})", @base, projection, unitToMetre, text3, null, sphereRadius, null, list);
		}
		if (dictionary.ContainsKey("vunits") || dictionary.ContainsKey("vto_meter"))
		{
			double num5;
			if (!dictionary.TryGetValue("vto_meter", out var value16) || value16 == null)
			{
				if (!LinearUnits.TryGetValue(dictionary["vunits"] ?? "m", out var value17))
				{
					throw new CrsException("Unknown +vunits=" + dictionary["vunits"] + ".");
				}
				num5 = value17;
			}
			else
			{
				num5 = double.Parse(value16, CultureInfo.InvariantCulture);
			}
			double unitToMetre2 = num5;
			return new CompoundCrs("", crs.Name + " + height", crs, new VerticalCrs("", "height (PROJ +vunits)", unitToMetre2));
		}
		if (dictionary.TryGetValue("geoidgrids", out var value18) && value18 != null)
		{
			throw new CrsException("+geoidgrids=" + value18 + " is not read from PROJ strings; use a compound CRS (a horizontal CRS plus a vertical CRS, for example EPSG:6339+5703) and register the grid for that height system with HeightModels.Register (see docs/HEIGHT_GRIDS.md).");
		}
		return crs;
	}

	private static double Num(Dictionary<string, string?> kv, string k)
	{
		return double.Parse(kv[k] ?? throw new CrsException("+" + k + " needs a value."), CultureInfo.InvariantCulture);
	}
}
