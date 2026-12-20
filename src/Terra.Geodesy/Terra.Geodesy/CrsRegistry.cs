using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Terra.Geodesy;

public static class CrsRegistry
{
	private static readonly object Lock = new object();

	private static JsonDocument? _doc;

	private static JsonElement _proj;

	private static JsonElement _geog;

	private static JsonElement _vert;

	private static JsonElement _comp;

	private static JsonElement _ops;

	private static JsonElement _unsupported;

	private static readonly Dictionary<string, IReadOnlyList<DatumOperation>> OpsCache = new Dictionary<string, IReadOnlyList<DatumOperation>>(StringComparer.Ordinal);

	private static JsonElement _ell;

	private static JsonElement _ellps;

	private static readonly Dictionary<string, ICrs> Cache = new Dictionary<string, ICrs>();

	private static void Load()
	{
		if (_doc != null)
		{
			return;
		}
		lock (Lock)
		{
			if (_doc != null)
			{
				return;
			}
			using Stream stream = typeof(CrsRegistry).Assembly.GetManifestResourceStream("epsg_registry.json.gz") ?? throw new CrsException("The embedded EPSG registry is missing from Terra.Geodesy.");
			using GZipStream utf8Json = new GZipStream(stream, CompressionMode.Decompress);
			JsonDocument jsonDocument = JsonDocument.Parse(utf8Json);
			JsonElement rootElement = jsonDocument.RootElement;
			_proj = rootElement.GetProperty("proj");
			_geog = rootElement.GetProperty("geog");
			_vert = rootElement.GetProperty("vert");
			_comp = rootElement.GetProperty("comp");
			_ops = rootElement.GetProperty("ops");
			_unsupported = rootElement.TryGetProperty("unsupported", out var unsup) ? unsup : default;
			_ell = rootElement.GetProperty("ellipsoids");
			_ellps = rootElement.GetProperty("ellps");
			_doc = jsonDocument;
		}
	}

	public static string? NormalizeCode(string s)
	{
		s = s.Trim();
		if (s.Length == 0)
		{
			return null;
		}
		string text = s.ToUpperInvariant();
		bool flag;
		switch (text)
		{
		case "CRS:84":
		case "OGC:CRS84":
		case "WGS84":
		case "URN:OGC:DEF:CRS:OGC:1.3:CRS84":
		case "HTTP://WWW.OPENGIS.NET/DEF/CRS/OGC/1.3/CRS84":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return "CRS84";
		}
		string[] array = new string[7] { "URN:OGC:DEF:CRS:EPSG::", "URN:OGC:DEF:CRS:EPSG:", "HTTP://WWW.OPENGIS.NET/DEF/CRS/EPSG/0/", "HTTPS://WWW.OPENGIS.NET/DEF/CRS/EPSG/0/", "EPSG:", "EPSG/0/", "EPSG::" };
		foreach (string text2 in array)
		{
			if (text.StartsWith(text2, StringComparison.Ordinal))
			{
				string text3 = text;
				int length = text2.Length;
				text = text3.Substring(length, text3.Length - length);
				break;
			}
		}
		int num = text.LastIndexOf(':');
		if (num >= 0 && !text.Contains('+'))
		{
			string text3 = text;
			int i = num + 1;
			text = text3.Substring(i, text3.Length - i);
		}
		if (text.Length <= 0 || !text.All((char c) => char.IsDigit(c) || c == '+'))
		{
			return null;
		}
		return text;
	}

	public static bool TryGet(string code, out ICrs crs)
	{
		crs = null;
		string text = NormalizeCode(code);
		if (text == null)
		{
			return false;
		}
		Load();
		lock (Lock)
		{
			if (Cache.TryGetValue(text, out ICrs value))
			{
				crs = value;
				return true;
			}
			ICrs crs2 = Build(text);
			if (crs2 == null)
			{
				return false;
			}
			Cache[text] = crs2;
			crs = crs2;
			return true;
		}
	}

	public static ICrs Get(string code)
	{
		if (!TryGet(code, out ICrs crs))
		{
			if (TryGetNotImplemented(code, out string name, out string method))
			{
				throw new CrsException("The coordinate system '" + code + "' (" + name + ") is a valid EPSG definition, but it uses the projection method '" + method + "', which Terra has not implemented yet. Use another coordinate system for the model (for example the UTM zone of the place), or give the definition as a WKT / PROJ string that uses a supported method.");
			}
			throw new CrsException("Unknown coordinate system '" + code + "'. Use terra crs find <text> to search the registry, or give a WKT / PROJ definition.");
		}
		return crs;
	}

	/// <summary>
	/// True when the code is a valid EPSG projected CRS whose projection method Terra does not implement (for example American Polyconic, EPSG:5880): the name and the EPSG method name are returned.
	/// Such a code is "not implemented yet", not "unknown".
	/// </summary>
	public static bool TryGetNotImplemented(string code, out string name, out string method)
	{
		name = "";
		method = "";
		string key = NormalizeCode(code ?? "");
		if (key == null)
		{
			return false;
		}
		Load();
		if (_unsupported.ValueKind != JsonValueKind.Object || !_unsupported.TryGetProperty(key, out var e) || e.ValueKind != JsonValueKind.Array || e.GetArrayLength() < 2)
		{
			return false;
		}
		name = e[0].GetString() ?? "";
		method = e[1].GetString() ?? "";
		return true;
	}

	/// <summary>The EPSG codes of the projected CRS that are valid but use a projection method Terra has not implemented yet.</summary>
	public static IReadOnlyList<string> NotImplementedCodes()
	{
		Load();
		return _unsupported.ValueKind != JsonValueKind.Object ? new List<string>() : _unsupported.EnumerateObject().Select((JsonProperty x) => x.Name).ToList();
	}

	public static ICrs Get(int epsg)
	{
		return Get("EPSG:" + epsg.ToString(CultureInfo.InvariantCulture));
	}

	private static ICrs? Build(string key)
	{
		if (key == "CRS84")
		{
			return new GeographicCrs("OGC:CRS84", "WGS 84 (longitude, latitude)", GeodeticDatum.Wgs84, "EN", 1.0, is3D: false, new double[4] { -180.0, -90.0, 180.0, 90.0 });
		}
		if (key.Contains('+'))
		{
			string[] array = key.Split('+');
			if (array.Length == 2 && TryGet(array[0], out ICrs crs) && TryGet(array[1], out ICrs crs2) && crs2 is VerticalCrs verticalCrs)
			{
				return new CompoundCrs("EPSG:" + array[0] + "+" + array[1], crs.Name + " + " + verticalCrs.Name, crs, verticalCrs);
			}
			return null;
		}
		if (key == "4978")
		{
			return new GeocentricCrs("EPSG:4978", "WGS 84 (geocentric)", GeodeticDatum.Wgs84);
		}
		if (_proj.TryGetProperty(key, out var value))
		{
			return BuildProjected(key, value);
		}
		if (_geog.TryGetProperty(key, out var value2))
		{
			return BuildGeographic(key, value2);
		}
		if (_vert.TryGetProperty(key, out var value3))
		{
			return BuildVertical(key, value3);
		}
		if (_comp.TryGetProperty(key, out var value4))
		{
			string? @string = value4[0].GetString();
			string string2 = value4[1].GetString();
			if (TryGet(@string, out ICrs crs3) && TryGet(string2, out ICrs crs4) && crs4 is VerticalCrs vertical)
			{
				return new CompoundCrs("EPSG:" + key, value4[2].GetString(), crs3, vertical);
			}
		}
		return null;
	}

	private static double[]? Area(JsonElement e)
	{
		if (!e.TryGetProperty("b", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return null;
		}
		return (from x in value.EnumerateArray()
			select (x.ValueKind != JsonValueKind.Number) ? double.NaN : x.GetDouble()).ToArray();
	}

	private static Ellipsoid Ell(string code)
	{
		JsonElement property = _ell.GetProperty(code);
		return new Ellipsoid(property[0].GetString(), property[1].GetDouble(), property[2].GetDouble());
	}

	private static string FixAxis(string ax)
	{
		bool flag = ax.Length != 2 || ax[0] == ax[1];
		if (!flag)
		{
			char c = ax[0];
			bool flag2 = ((c == 'E' || c == 'W') ? true : false);
			bool flag3 = flag2;
			char c2 = ax[1];
			bool flag4 = ((c2 == 'E' || c2 == 'W') ? true : false);
			flag = flag3 == flag4;
		}
		if (!flag)
		{
			return ax;
		}
		return "EN";
	}

	/// <summary>The area-aware datum shifts of the datum with this key (generated per datum by tools/CrsRef/gen_registry.py).</summary>
	private static IReadOnlyList<DatumOperation>? OperationsFor(JsonElement geog)
	{
		if (!geog.TryGetProperty("o", out var key) || key.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		string k = key.GetString();
		if (OpsCache.TryGetValue(k, out var cached))
		{
			return cached;
		}
		if (!_ops.TryGetProperty(k, out var list))
		{
			return null;
		}
		List<DatumOperation> result = new List<DatumOperation>();
		foreach (JsonElement item in list.EnumerateArray())
		{
			double[] p = item[0].EnumerateArray().Select((JsonElement x) => x.GetDouble()).ToArray();
			double acc = item[1].GetDouble();
			double[] area = item[2].EnumerateArray().Select((JsonElement x) => x.GetDouble()).ToArray();
			result.Add(new DatumOperation(HelmertShift.FromArray(p), acc, area, item[3].GetString(), item[4].GetString(), item[5].GetInt32()));
		}
		OpsCache[k] = result;
		return result;
	}

	/// <summary>
	/// The operations in the order PROJ lists them for THIS CRS ("oi" = indices into the datum's list; PROJ restricts and sorts the operations of a CRS by its own area of use).
	/// The others follow as a second tier that only applies where no operation of the CRS's own list covers a point.  Without "oi" the datum's list is used as it is.
	/// </summary>
	private static (IReadOnlyList<DatumOperation>? Ops, int Primary) OrderFor(IReadOnlyList<DatumOperation>? ops, JsonElement e)
	{
		if (ops == null || !e.TryGetProperty("oi", out var oi) || oi.ValueKind != JsonValueKind.Array)
		{
			return (ops, -1);
		}
		List<DatumOperation> ordered = new List<DatumOperation>();
		HashSet<int> used = new HashSet<int>();
		foreach (JsonElement item in oi.EnumerateArray())
		{
			int i = item.GetInt32();
			if (i >= 0 && i < ops.Count && used.Add(i))
			{
				ordered.Add(ops[i]);
			}
		}
		int primary = ordered.Count;
		for (int j = 0; j < ops.Count; j++)
		{
			if (!used.Contains(j))
			{
				ordered.Add(ops[j]);
			}
		}
		return (ordered, primary);
	}

	/// <summary>The one shift that is valid at the centre of the CRS's area of use, or null when no operation covers that point.</summary>
	private static HelmertShift? ShiftAtCentre(IReadOnlyList<DatumOperation>? ops, double[]? area, int primary = -1)
	{
		if (ops == null || ops.Count == 0)
		{
			return null;
		}
		if (area == null || area.Length < 4 || double.IsNaN(area[0]))
		{
			return ops.Count == 1 ? ops[0].Shift : null;
		}
		double[] c = DatumOperation.Centre(area);
		DatumOperation op = DatumOperation.Select(ops, c[0], c[1], primary);
		return op?.Shift;
	}

	private static string ShiftNote(IReadOnlyList<DatumOperation> ops, HelmertShift? centre)
	{
		if (centre == null)
		{
			return "Datum shift to WGS 84: " + ops.Count.ToString(CultureInfo.InvariantCulture) + " operation(s), each valid only inside its own area of use; where none covers a point a ballpark (zero) shift applies and the accuracy is not stated.";
		}
		return "Datum shift to WGS 84: " + ops.Count.ToString(CultureInfo.InvariantCulture) + " operation(s) by area of use; at the centre of this CRS: " + centre.Note + (double.IsNaN(centre.AccuracyM) ? "" : (" (accuracy about " + centre.AccuracyM.ToString("0.##", CultureInfo.InvariantCulture) + " m)"));
	}

	private static GeographicCrs BuildGeographic(string key, JsonElement e)
	{
		var (ops, primary) = OrderFor(OperationsFor(e), e);
		double[] area = Area(e);
		HelmertShift centre = ShiftAtCentre(ops, area, primary);
		GeodeticDatum datum = new GeodeticDatum(e.GetProperty("d").GetString(), Ell(e.GetProperty("e").GetString()), e.GetProperty("pm").GetDouble(), centre)
		{
			Operations = ops,
			PrimaryOperationCount = primary
		};
		List<string> list = new List<string>();
		if (ops == null)
		{
			list.Add("No Helmert shift to WGS 84 is known for this datum: transformations to other datums need AllowBallpark.");
		}
		else if (!datum.IsWgs84Compatible)
		{
			list.Add(ShiftNote(ops, centre));
		}
		return new GeographicCrs("EPSG:" + key, e.GetProperty("n").GetString(), datum, e.GetProperty("ax").GetString(), e.GetProperty("u").GetDouble(), e.GetProperty("dim").GetInt32() == 3, area, list);
	}

	private static VerticalCrs BuildVertical(string key, JsonElement e)
	{
		bool up = !string.Equals(e.GetProperty("ax").GetString(), "down", StringComparison.OrdinalIgnoreCase);
		return new VerticalCrs("EPSG:" + key, e.GetProperty("n").GetString(), e.GetProperty("u").GetDouble(), up, Area(e), null, e.TryGetProperty("dt", out var dt) ? dt.GetString() : "");
	}

	private static ICrs BuildProjected(string key, JsonElement e)
	{
		GeographicCrs geographicCrs = (GeographicCrs)Get(e.GetProperty("g").GetString());
		if (geographicCrs.Datum.Operations != null && e.TryGetProperty("oi", out var _))
		{
			// this projected CRS has its own list of datum operations (PROJ sorts them by the CRS's area of use)
			var (pops, pprimary) = OrderFor(OperationsFor(_geog.GetProperty(e.GetProperty("g").GetString())), e);
			GeodeticDatum d0 = geographicCrs.Datum;
			GeodeticDatum d1 = d0 with
			{
				Operations = pops,
				PrimaryOperationCount = pprimary,
				ToWgs84 = ShiftAtCentre(pops, Area(e), pprimary)
			};
			geographicCrs = new GeographicCrs(geographicCrs.Id, geographicCrs.Name, d1, geographicCrs.AxisDirections, geographicCrs.AngleUnitDeg, geographicCrs.Is3D, geographicCrs.AreaOfUse, geographicCrs.Notes);
		}
		JsonElement property = e.GetProperty("p");
		string @string = property.GetProperty("proj").GetString();
		Dictionary<string, double> dictionary = new Dictionary<string, double>(StringComparer.Ordinal);
		foreach (JsonProperty item in property.EnumerateObject())
		{
			if (item.Value.ValueKind == JsonValueKind.Number)
			{
				dictionary[item.Name] = item.Value.GetDouble();
			}
			else if (item.Value.ValueKind == JsonValueKind.Null)
			{
				dictionary[item.Name] = 1.0;
			}
		}
		JsonElement value;
		double? sphereRadius = (e.TryGetProperty("sphere", out value) ? new double?(value.GetDouble()) : null);
		JsonElement value2;
		Ellipsoid el = (sphereRadius.HasValue ? Ellipsoid.Sphere(sphereRadius.Value) : (e.TryGetProperty("ell", out value2) ? new Ellipsoid("projection ellipsoid", value2[0].GetDouble(), value2[1].GetDouble()) : null)) ?? geographicCrs.Datum.Ellipsoid;
		if (geographicCrs.Datum.PrimeMeridianDeg != 0.0)
		{
			dictionary["lon_0"] = (dictionary.TryGetValue("lon_0", out var value3) ? value3 : 0.0) + geographicCrs.Datum.PrimeMeridianDeg;
		}
		if (geographicCrs.Datum.PrimeMeridianDeg != 0.0 && dictionary.TryGetValue("lonc", out var value4))
		{
			dictionary["lonc"] = value4 + geographicCrs.Datum.PrimeMeridianDeg;
		}
		Projection projection = Projection.Create(@string, dictionary, el);
		List<string> list = new List<string>(geographicCrs.Notes);
		if (sphereRadius.HasValue)
		{
			list.Add("The projection is defined on a sphere: geodetic latitudes are used directly on it, as EPSG defines it.");
		}
		JsonElement value5;
		return new ProjectedCrs("EPSG:" + key, e.GetProperty("n").GetString(), geographicCrs, projection, e.TryGetProperty("u", out value5) ? value5.GetDouble() : 1.0, FixAxis(e.GetProperty("ax").GetString()), Area(e), sphereRadius, null, list);
	}

	/// <summary>The raw registry entries of the projected CRS (code without prefix, entry): for the matching of a CRS DEFINITION to its registry code (<see cref="CrsIdentify"/>). The entries stay valid for the life of the process.</summary>
	internal static IEnumerable<KeyValuePair<string, JsonElement>> ProjectedEntries()
	{
		Load();
		foreach (JsonProperty item in _proj.EnumerateObject())
		{
			yield return new KeyValuePair<string, JsonElement>(item.Name, item.Value);
		}
	}

	internal static IEnumerable<KeyValuePair<string, JsonElement>> VerticalEntries()
	{
		Load();
		foreach (JsonProperty item in _vert.EnumerateObject())
		{
			yield return new KeyValuePair<string, JsonElement>(item.Name, item.Value);
		}
	}

	internal static IEnumerable<KeyValuePair<string, JsonElement>> GeographicEntries()
	{
		Load();
		foreach (JsonProperty item in _geog.EnumerateObject())
		{
			yield return new KeyValuePair<string, JsonElement>(item.Name, item.Value);
		}
	}

	internal static bool TryGetGeographicEntry(string code, out JsonElement entry)
	{
		Load();
		return _geog.TryGetProperty(code, out entry);
	}

	/// <summary>The ellipsoid with this EPSG ellipsoid code (7019 GRS 1980 ...), or false.</summary>
	public static bool TryGetEllipsoid(string code, out Ellipsoid ellipsoid)
	{
		Load();
		ellipsoid = null;
		if (_ell.TryGetProperty(code, out JsonElement e))
		{
			ellipsoid = new Ellipsoid(e[0].GetString(), e[1].GetDouble(), e[2].GetDouble());
			return true;
		}
		return false;
	}

	/// <summary>The geographic CRS whose datum has this EPSG datum code (6152 gives EPSG:4152, the CRS the registry keeps for that datum), or null.</summary>
	public static string? GeographicCodeOfDatum(string datumCode)
	{
		foreach (KeyValuePair<string, JsonElement> g in GeographicEntries())
		{
			if (g.Value.TryGetProperty("dc", out JsonElement dc) && dc.ValueKind == JsonValueKind.String && dc.GetString() == datumCode && (!g.Value.TryGetProperty("dim", out JsonElement dim) || dim.GetInt32() == 2))
			{
				return g.Key;
			}
		}
		return null;
	}

	public static IEnumerable<CrsInfo> All()
	{
		Load();
		foreach (JsonProperty item in _proj.EnumerateObject())
		{
			yield return new CrsInfo("EPSG:" + item.Name, item.Value.GetProperty("n").GetString(), CrsKind.Projected, item.Value.GetProperty("p").GetProperty("proj").GetString(), Area(item.Value));
		}
		foreach (JsonProperty item2 in _geog.EnumerateObject())
		{
			yield return new CrsInfo("EPSG:" + item2.Name, item2.Value.GetProperty("n").GetString(), CrsKind.Geographic, "longlat", Area(item2.Value));
		}
		foreach (JsonProperty item3 in _vert.EnumerateObject())
		{
			yield return new CrsInfo("EPSG:" + item3.Name, item3.Value.GetProperty("n").GetString(), CrsKind.Vertical, "vertical", Area(item3.Value));
		}
		foreach (JsonProperty item4 in _comp.EnumerateObject())
		{
			yield return new CrsInfo("EPSG:" + item4.Name, item4.Value[2].GetString(), CrsKind.Compound, "compound", null);
		}
	}

	public static IReadOnlyList<CrsInfo> Search(string text, int max = 50)
	{
		string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return (from i in All()
			where words.All((string w) => i.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || i.Id.Contains(w, StringComparison.OrdinalIgnoreCase))
			orderby i.Id.Length
			select i).ThenBy<CrsInfo, string>((CrsInfo i) => i.Id, StringComparer.Ordinal).Take(max).ToList();
	}

	public static bool TryGetNamedEllipsoid(string name, out Ellipsoid el)
	{
		Load();
		foreach (JsonProperty item in _ellps.EnumerateObject())
		{
			if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
			{
				el = new Ellipsoid(item.Value[2].GetString(), item.Value[0].GetDouble(), item.Value[1].GetDouble());
				return true;
			}
		}
		el = null;
		return false;
	}

	public static string UtmCode(int zone, bool south, string family = "WGS84")
	{
		if (zone < 1 || zone > 60)
		{
			throw new CrsException("UTM zone must be 1..60.");
		}
		switch (family.ToUpperInvariant())
		{
		case "WGS84":
			return "EPSG:" + ((south ? 32700 : 32600) + zone);
		case "ETRS89":
			if (!south && zone >= 28 && zone <= 38)
			{
				return "EPSG:" + (25800 + zone);
			}
			break;
		case "RGF93":
			if (!south && zone >= 30 && zone <= 32)
			{
				return "EPSG:" + (25800 + zone);
			}
			break;
		}
		throw new CrsException($"No registered UTM CRS for {family} zone {zone}{(south ? "S" : "N")}.");
	}
}
