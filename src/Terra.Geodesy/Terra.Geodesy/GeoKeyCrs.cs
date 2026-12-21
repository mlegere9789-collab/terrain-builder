using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Geodesy;

/// <summary>
/// The GeoKey directory of a GeoTIFF (tags 34735, 34736, 34737) or of a LAS file (the LASF_Projection records 34735, 34736, 34737), read into its keys:
/// each entry of the directory is (key id, where the value is, count, value or offset).
/// </summary>
public sealed class GeoKeyDirectory
{
	public Dictionary<int, int> Shorts { get; } = new Dictionary<int, int>();

	public Dictionary<int, double> Doubles { get; } = new Dictionary<int, double>();

	public Dictionary<int, string> Texts { get; } = new Dictionary<int, string>();

	/// <summary>Reads the directory. <paramref name="directory"/> is the array of 16-bit values of tag 34735, <paramref name="doubles"/> tag 34736, <paramref name="ascii"/> tag 34737 (each text ends with '|').</summary>
	public static GeoKeyDirectory Parse(IReadOnlyList<long> directory, IReadOnlyList<double> doubles, string ascii)
	{
		GeoKeyDirectory d = new GeoKeyDirectory();
		if (directory == null || directory.Count < 4)
		{
			return d;
		}
		long n = directory[3];
		for (int i = 0; i < n && 4 + 4 * i + 3 < directory.Count; i++)
		{
			int id = (int)directory[4 + 4 * i];
			long location = directory[5 + 4 * i];
			long count = directory[6 + 4 * i];
			long value = directory[7 + 4 * i];
			if (location == 0)
			{
				d.Shorts[id] = (int)value;
			}
			else if (location == 34736 && doubles != null && value >= 0 && value < doubles.Count)
			{
				d.Doubles[id] = doubles[(int)value];
			}
			else if (location == 34737 && ascii != null && value >= 0 && value <= ascii.Length)
			{
				int len = (int)Math.Min(count, ascii.Length - value);
				d.Texts[id] = ascii.Substring((int)value, Math.Max(0, len)).TrimEnd('|', '\0');
			}
		}
		return d;
	}

	public int Short(int key, int fallback = 0) => Shorts.TryGetValue(key, out int v) ? v : fallback;

	public bool TryDouble(int key, out double value) => Doubles.TryGetValue(key, out value);

	public string Text(int key) => Texts.TryGetValue(key, out string t) ? t : "";
}

/// <summary>
/// A coordinate system written as USER-DEFINED GeoKeys (ProjectedCSTypeGeoKey 32767: the projection method, its parameters, the linear unit and the ellipsoid are given one by one),
/// turned into a CRS and recognised in the registry by its definition (<see cref="CrsIdentify"/>); a definition that has no registry entry is kept as a PROJ text and used as it is.
/// </summary>
public static class GeoKeyCrs
{
	public const int UserDefined = 32767;

	/// <summary>True when the directory names a projected CRS by its parameters (user-defined projection) and not by an EPSG code.</summary>
	public static bool IsUserDefinedProjected(GeoKeyDirectory k)
	{
		int model = k.Short(1024, 1);
		int projected = k.Short(3072, 0);
		return model == 1 && (projected == UserDefined || projected == 0) && k.Shorts.ContainsKey(3075);
	}

	/// <summary>The linear unit in metres of a GeoTIFF linear-unit code (EPSG unit codes), or null when this library does not know it.</summary>
	public static double? LinearUnitMetres(int code, GeoKeyDirectory k)
	{
		switch (code)
		{
		case 9001:
			return 1.0;
		case 9002:
			return 0.3048;
		case 9003:
			return 1200.0 / 3937.0;
		case 9005:
			return 0.3047972654;
		case 9036:
			return 1000.0;
		case 9094:
			return 0.3047997101815088;
		case 9014:
			return 1.8288;
		case 9030:
			return 1852.0;
		case 9031:
			return 1.0000135965;
		case 9035:
			return 0.3048007491;
		default:
			return k.TryDouble(3077, out double size) && size > 0 ? size : (double?)null;
		}
	}

	/// <summary>
	/// The CRS of a user-defined projected GeoKey set, or null when this library cannot build it (a projection method it does not implement, a unit or ellipsoid that is not given).
	/// <paramref name="why"/> then says what was missing.
	/// </summary>
	public static CrsIdentification? Identify(GeoKeyDirectory k, string citation, out string why)
	{
		why = "";
		ProjectedCrs? crs = Build(k, citation, out why, out string datumCode);
		if (crs == null)
		{
			return null;
		}
		string? found = CrsIdentify.FindProjected(crs, datumCode, citation, out string basis);
		if (found != null)
		{
			return new CrsIdentification(found, "GeoKeys with a user-defined projection, " + basis.Replace(" by its ", " by their ").Replace("(the definition names", "(the keys name"), true);
		}
		return new CrsIdentification(CrsFormats.ToProjString(crs), "GeoKeys with a user-defined projection (" + crs.Projection.Method + "), used as they are: no registry entry has the same definition", false);
	}

	/// <summary>True when the projection stored in the keys is a definition of <paramref name="citedCode"/> ("EPSG:n"): that registry entry has the same method, parameters, ellipsoid and unit.</summary>
	public static bool StoredDefinitionIs(GeoKeyDirectory k, string citedCode, string citation)
	{
		ProjectedCrs? crs = Build(k, citation, out _, out _);
		return crs != null && CrsIdentify.ProjectedCandidates(crs).Contains(citedCode, StringComparer.Ordinal);
	}

	/// <summary>The GeoKey directory of a GeoTIFF for a coordinate system that has no EPSG code of its own.</summary>
	/// <param name="Directory">The 16-bit values of tag 34735.</param>
	/// <param name="Doubles">Tag 34736.</param>
	/// <param name="Ascii">Tag 34737 (each text ends with '|').</param>
	public sealed record GeoKeyBlock(IReadOnlyList<int> Directory, IReadOnlyList<double> Doubles, string Ascii);

	/// <summary>
	/// The EPSG code for the VerticalCSTypeGeoKey (4096) of a file whose heights are in the unit the grid states: the vertical system itself when the heights are in its own unit; for the metre equivalent that a
	/// converted foot system carries ("EPSG:6360@m") the metre system of the same height datum (NAVD88 in metres), because the file's heights are metres. 0 when no height system is stated or none is known in that
	/// unit: nothing is written then (QC-11 m-3: the stated vertical datum used to be dropped from every GeoTIFF).
	/// </summary>
	public static int VerticalCode(string? verticalCrs)
	{
		if (string.IsNullOrWhiteSpace(verticalCrs))
		{
			return 0;
		}
		string text = verticalCrs.Trim();
		bool metres = text.EndsWith(LengthUnits.MetreSuffix, StringComparison.OrdinalIgnoreCase);
		string id = metres ? text.Substring(0, text.Length - LengthUnits.MetreSuffix.Length) : text;
		string? digits = CrsRegistry.NormalizeCode(id);
		if (digits == null || digits.IndexOf('+') >= 0 || !int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int own))
		{
			return 0;
		}
		string epsg = "EPSG:" + digits;
		if (!(ModelCrs.TryResolve(epsg) is VerticalCrs v))
		{
			return 0;
		}
		if (!metres || Math.Abs(v.UnitToMetre - 1.0) < 1E-12)
		{
			return own;
		}
		// the same height datum counted in metres
		foreach (string other in HeightMethods.SameDatumIds(epsg).OrderBy(x => x, StringComparer.Ordinal))
		{
			if (other != epsg && CrsRegistry.TryGet(other, out ICrs c) && c is VerticalCrs vc && Math.Abs(vc.UnitToMetre - 1.0) < 1E-12 && vc.Up == v.Up && int.TryParse(other.Replace("EPSG:", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
			{
				return code;
			}
		}
		return 0;
	}

	/// <summary>
	/// The user-defined GeoKeys that describe <paramref name="crsId"/> (a WKT or PROJ text, or any CRS that is not a plain EPSG code), so that a file written in a custom coordinate system carries it and not a
	/// "no coordinate system" mark. Null when the system is an EPSG code (written as such by the caller), is not a projected one, or uses a projection method GeoTIFF keys cannot express here.
	/// </summary>
	public static GeoKeyBlock? Encode(string crsId, int rasterType)
	{
		if (CrsRegistry.NormalizeCode(crsId) != null || !(ModelCrs.TryResolve(crsId) is ProjectedCrs crs))
		{
			return null;
		}
		Projection pr = crs.Projection;
		double V(string k, double d = 0.0) => pr.Parameters.TryGetValue(k, out double v) ? v : (k == "k_0" && pr.Parameters.TryGetValue("k", out double kk) ? kk : d);
		List<(int Key, int Location, double Value)> entries = new List<(int, int, double)>();
		int ct;
		double x0 = pr.X0 / crs.UnitToMetre;
		double y0 = pr.Y0 / crs.UnitToMetre;
		void D(int key, double value) => entries.Add((key, 34736, value));
		switch (pr.Method)
		{
		case "tmerc":
			ct = 1;
			D(3080, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
			D(3081, V("lat_0"));
			D(3082, x0);
			D(3083, y0);
			D(3092, V("k_0", 1.0));
			break;
		case "lcc":
			if (pr.Parameters.ContainsKey("lat_2") && Math.Abs(V("lat_2") - V("lat_1")) > 1E-12)
			{
				ct = 8;
				D(3078, V("lat_1"));
				D(3079, V("lat_2"));
				D(3084, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
				D(3085, V("lat_0"));
				D(3086, x0);
				D(3087, y0);
			}
			else
			{
				ct = 9;
				D(3080, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
				D(3081, V("lat_1"));
				D(3082, x0);
				D(3083, y0);
				D(3092, V("k_0", 1.0));
			}
			break;
		case "laea":
			ct = 10;
			D(3088, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
			D(3089, V("lat_0"));
			D(3082, x0);
			D(3083, y0);
			break;
		case "aea":
			ct = 11;
			D(3078, V("lat_1"));
			D(3079, pr.Parameters.ContainsKey("lat_2") ? V("lat_2") : V("lat_1"));
			D(3084, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
			D(3085, V("lat_0"));
			D(3086, x0);
			D(3087, y0);
			break;
		case "sterea":
			ct = 14;
			D(3080, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
			D(3081, V("lat_0"));
			D(3082, x0);
			D(3083, y0);
			D(3092, V("k_0", 1.0));
			break;
		case "cass":
			ct = 18;
			D(3080, V("lon_0") - crs.Base.Datum.PrimeMeridianDeg);
			D(3081, V("lat_0"));
			D(3082, x0);
			D(3083, y0);
			break;
		default:
			return null;
		}
		Ellipsoid e = pr.Ellipsoid;
		entries.Add((2057, 34736, e.A));
		if (e.IsSphere)
		{
			entries.Add((2058, 34736, e.A));
		}
		else
		{
			entries.Add((2059, 34736, e.InvF));
		}
		string citation = "PROJ|" + CrsFormats.ToProjString(crs);
		List<double> doubles = new List<double>();
		List<(int Key, int Tag, int Count, int Value)> dir = new List<(int, int, int, int)>
		{
			(1024, 0, 1, 1),
			(1025, 0, 1, rasterType),
			(2048, 0, 1, GeographicCode(crs)),
			(3072, 0, 1, UserDefined),
			(3074, 0, 1, UserDefined),
			(3075, 0, 1, ct),
			(3076, 0, 1, UnitCode(crs.UnitToMetre))
		};
		foreach ((int key, int _, double value) in entries)
		{
			dir.Add((key, 34736, 1, doubles.Count));
			doubles.Add(value);
		}
		dir.Add((1026, 34737, citation.Length + 1, 0));
		dir.Sort((a, b) => a.Key.CompareTo(b.Key));
		List<int> flat = new List<int> { 1, 1, 0, dir.Count };
		foreach ((int key, int tag, int count, int value) in dir)
		{
			flat.Add(key);
			flat.Add(tag);
			flat.Add(count);
			flat.Add(value);
		}
		return new GeoKeyBlock(flat, doubles, citation + "|");
	}

	/// <summary>The EPSG code of the geographic CRS the projection stands on (so that a reader gets its datum and its datum shifts), or 32767 (user-defined).</summary>
	private static int GeographicCode(ProjectedCrs crs)
	{
		string id = crs.Base.Id ?? "";
		return id.StartsWith("EPSG:", StringComparison.Ordinal) && int.TryParse(id.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int code) ? code : UserDefined;
	}

	private static int UnitCode(double metres)
	{
		if (Math.Abs(metres - 0.3048) < 1E-9)
		{
			return 9002;
		}
		if (Math.Abs(metres - 1200.0 / 3937.0) < 1E-9)
		{
			return 9003;
		}
		return 9001;
	}

	private static ProjectedCrs? Build(GeoKeyDirectory k, string citation, out string why, out string datumCode)
	{
		why = "";
		datumCode = k.Short(2050, 0) is int dc && dc > 0 && dc != UserDefined ? dc.ToString(CultureInfo.InvariantCulture) : "";
		if (datumCode.Length == 0 && k.Short(2048, 0) is int gt && gt > 0 && gt != UserDefined)
		{
			datumCode = CrsIdentify.DatumCodeOfGeographic(gt.ToString(CultureInfo.InvariantCulture));
		}
		int ct = k.Short(3075, 0);
		double D(int key, double fallback = 0.0) => k.TryDouble(key, out double v) ? v : fallback;
		bool Has(int key) => k.Doubles.ContainsKey(key);
		double First(double fallback, params int[] keys)
		{
			foreach (int key in keys)
			{
				if (Has(key))
				{
					return D(key);
				}
			}
			return fallback;
		}
		double? unit = LinearUnitMetres(k.Short(3076, 9001), k);
		if (unit == null)
		{
			why = "the linear unit (ProjLinearUnitsGeoKey " + k.Short(3076, 0).ToString(CultureInfo.InvariantCulture) + ") is not known";
			return null;
		}
		GeographicCrs? geographic = BaseGeographic(k, out why);
		if (geographic == null)
		{
			return null;
		}
		Dictionary<string, double> p = new Dictionary<string, double>(StringComparer.Ordinal);
		string method;
		switch (ct)
		{
		case 1:
			method = "tmerc";
			p["lat_0"] = First(0.0, 3081, 3085, 3089);
			p["lon_0"] = First(0.0, 3080, 3084, 3088);
			p["k_0"] = First(1.0, 3092, 3093);
			p["x_0"] = First(0.0, 3082, 3086, 3090);
			p["y_0"] = First(0.0, 3083, 3087, 3091);
			break;
		case 7:
			method = "merc";
			p["lon_0"] = First(0.0, 3080, 3084, 3088);
			p["k_0"] = First(1.0, 3092, 3093);
			if (Has(3078) || Has(3081))
			{
				p["lat_ts"] = First(0.0, 3078, 3081);
			}
			p["x_0"] = First(0.0, 3082, 3086);
			p["y_0"] = First(0.0, 3083, 3087);
			break;
		case 8:
		case 9:
			method = "lcc";
			p["lat_0"] = First(0.0, 3085, 3081, 3089);
			p["lon_0"] = First(0.0, 3084, 3080, 3088);
			p["x_0"] = First(0.0, 3086, 3082, 3090);
			p["y_0"] = First(0.0, 3087, 3083, 3091);
			if (ct == 8)
			{
				p["lat_1"] = D(3078);
				p["lat_2"] = Has(3079) ? D(3079) : D(3078);
			}
			else
			{
				p["lat_1"] = p["lat_0"];
				p["k_0"] = First(1.0, 3092, 3093);
			}
			break;
		case 10:
			method = "laea";
			p["lat_0"] = First(0.0, 3089, 3081, 3085);
			p["lon_0"] = First(0.0, 3088, 3080, 3084);
			p["x_0"] = First(0.0, 3082, 3090, 3086);
			p["y_0"] = First(0.0, 3083, 3091, 3087);
			break;
		case 11:
			method = "aea";
			p["lat_1"] = D(3078);
			p["lat_2"] = Has(3079) ? D(3079) : D(3078);
			p["lat_0"] = First(0.0, 3085, 3081, 3089);
			p["lon_0"] = First(0.0, 3084, 3080, 3088);
			p["x_0"] = First(0.0, 3086, 3082, 3090);
			p["y_0"] = First(0.0, 3087, 3083, 3091);
			break;
		case 14:
		case 16:
			method = "sterea";
			p["lat_0"] = First(0.0, 3081, 3089, 3085);
			p["lon_0"] = First(0.0, 3080, 3088, 3084);
			p["k_0"] = First(1.0, 3092, 3093);
			p["x_0"] = First(0.0, 3082, 3090, 3086);
			p["y_0"] = First(0.0, 3083, 3091, 3087);
			break;
		case 15:
			method = "stere";
			p["lat_ts"] = First(90.0, 3081);
			p["lat_0"] = p["lat_ts"] < 0 ? -90.0 : 90.0;
			p["lon_0"] = First(0.0, 3095, 3080, 3088);
			p["k_0"] = First(1.0, 3092);
			p["x_0"] = First(0.0, 3082, 3090);
			p["y_0"] = First(0.0, 3083, 3091);
			break;
		case 17:
			method = "eqc";
			p["lat_ts"] = First(0.0, 3081, 3078);
			p["lat_0"] = 0.0;
			p["lon_0"] = First(0.0, 3088, 3080, 3084);
			p["x_0"] = First(0.0, 3082, 3090);
			p["y_0"] = First(0.0, 3083, 3091);
			break;
		case 18:
			method = "cass";
			p["lat_0"] = First(0.0, 3081, 3089);
			p["lon_0"] = First(0.0, 3080, 3088);
			p["x_0"] = First(0.0, 3082, 3090);
			p["y_0"] = First(0.0, 3083, 3091);
			break;
		default:
			why = "the projection method (ProjCoordTransGeoKey " + ct.ToString(CultureInfo.InvariantCulture) + ") is not implemented";
			return null;
		}
		// the false easting and northing of GeoKeys are in the linear unit of the projection; the projection stores metres
		p["x_0"] *= unit.Value;
		p["y_0"] *= unit.Value;
		if (geographic.Datum.PrimeMeridianDeg != 0.0)
		{
			p["lon_0"] += geographic.Datum.PrimeMeridianDeg;
		}
		Projection projection = Projection.Create(method, p, geographic.Datum.Ellipsoid);
		return new ProjectedCrs("", string.IsNullOrWhiteSpace(citation) ? "GeoTIFF user-defined projection" : citation, geographic, projection, unit.Value);
	}

	private static GeographicCrs? BaseGeographic(GeoKeyDirectory k, out string why)
	{
		why = "";
		int geog = k.Short(2048, 0);
		if (geog > 0 && geog != UserDefined && CrsRegistry.TryGet("EPSG:" + geog.ToString(CultureInfo.InvariantCulture), out ICrs known) && known is GeographicCrs g)
		{
			return g;
		}
		int datum = k.Short(2050, 0);
		if (datum > 0 && datum != UserDefined && CrsRegistry.GeographicCodeOfDatum(datum.ToString(CultureInfo.InvariantCulture)) is { } code && CrsRegistry.TryGet("EPSG:" + code, out ICrs byDatum) && byDatum is GeographicCrs gd)
		{
			return gd;
		}
		Ellipsoid? ellipsoid = null;
		int ellCode = k.Short(2056, 0);
		if (ellCode > 0 && ellCode != UserDefined && CrsRegistry.TryGetEllipsoid(ellCode.ToString(CultureInfo.InvariantCulture), out Ellipsoid e))
		{
			ellipsoid = e;
		}
		else if (k.TryDouble(2057, out double a) && a > 0)
		{
			if (k.TryDouble(2059, out double invF) && invF > 0)
			{
				ellipsoid = new Ellipsoid("user-defined ellipsoid", a, invF);
			}
			else if (k.TryDouble(2058, out double b) && b > 0 && b < a)
			{
				ellipsoid = new Ellipsoid("user-defined ellipsoid", a, a / (a - b));
			}
			else if (k.TryDouble(2058, out double b2) && Math.Abs(b2 - a) < 1E-9)
			{
				ellipsoid = Ellipsoid.Sphere(a);
			}
		}
		if (ellipsoid == null)
		{
			why = "the ellipsoid is not given (no GeographicType, datum, ellipsoid code or axes in the GeoKeys)";
			return null;
		}
		HelmertShift? shift = ellipsoid.Equals(Ellipsoid.Grs80) || Math.Abs(ellipsoid.A - 6378137.0) < 1E-6 && Math.Abs(ellipsoid.InvF - 298.257223563) < 1E-3
			? HelmertShift.Identity with { Note = "datum assumed equal to WGS 84 (the GeoKeys give an ellipsoid only)" }
			: null;
		GeodeticDatum datumObj = new GeodeticDatum("user-defined datum", ellipsoid, 0.0, shift);
		return new GeographicCrs("", "user-defined geographic CRS", datumObj, "NE", 1.0, false, null, shift == null ? new[] { "No datum shift to WGS 84 is known for this ellipsoid." } : null);
	}
}
