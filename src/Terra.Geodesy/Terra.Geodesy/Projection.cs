using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class Projection
{
	private readonly MapProjection _core;

	public static readonly string[] SupportedMethods = new string[29]
	{
		"utm", "tmerc", "lcc", "merc", "webmerc", "laea", "aea", "stere", "sterea", "somerc",
		"eqc", "cea", "cass", "omerc", "krovak", "poly", "eqearth", "col_urban", "aeqd", "mod_krovak",
		"nzmg", "labrd", "ortho", "bonne", "bonne_south", "stere_c", "lcc_nearconformal", "tunisia_mining", "tmerczoned"
	};

	public string Method { get; }

	public IReadOnlyDictionary<string, double> Parameters { get; }

	public Ellipsoid Ellipsoid { get; }

	public double Lon0 { get; }

	public double X0 { get; }

	public double Y0 { get; }

	private Projection(string method, IReadOnlyDictionary<string, double> p, Ellipsoid el, MapProjection core, double lon0, double x0, double y0)
	{
		Method = method;
		Parameters = p;
		Ellipsoid = el;
		_core = core;
		Lon0 = lon0;
		X0 = x0;
		Y0 = y0;
	}

	private static double D(IReadOnlyDictionary<string, double> p, string k, double dflt = 0.0)
	{
		if (!p.TryGetValue(k, out var value))
		{
			return dflt;
		}
		return value;
	}

	private static double Rad(IReadOnlyDictionary<string, double> p, string k, double dflt = 0.0)
	{
		return D(p, k, dflt) * Math.PI / 180.0;
	}

	private static bool Has(IReadOnlyDictionary<string, double> p, string k)
	{
		return p.ContainsKey(k);
	}

	private static double K0(IReadOnlyDictionary<string, double> p)
	{
		if (!Has(p, "k_0"))
		{
			return D(p, "k", 1.0);
		}
		return D(p, "k_0");
	}

	public static Projection Create(string method, IReadOnlyDictionary<string, double> p, Ellipsoid el)
	{
		method = method.ToLowerInvariant();
		if (p.ContainsKey("R_A") && !el.IsSphere)
		{
			el = Terra.Geodesy.Ellipsoid.Sphere(el.A * Math.Sqrt(MapProjection.Qsfn(1.0, el.E, el.OneEs) / 2.0), "Authalic sphere");
		}
		double x = D(p, "x_0");
		double y = D(p, "y_0");
		double lon = Rad(p, "lon_0");
		double num = Rad(p, "lat_0");
		MapProjection core;
		switch (method)
		{
		case "utm":
		{
			int num3 = (int)D(p, "zone");
			if (num3 < 1 || num3 > 60)
			{
				throw new CrsException($"UTM zone must be 1..60 (got {num3}).");
			}
			Dictionary<string, double> dictionary = new Dictionary<string, double>(Compat.Copy(p))
			{
				["lon_0"] = (num3 - 1) * 6 - 180 + 3,
				["lat_0"] = 0.0,
				["k_0"] = 0.9996,
				["x_0"] = 500000.0,
				["y_0"] = (Has(p, "south") ? 10000000 : 0)
			};
			dictionary.Remove("k");
			return Create("tmerc", dictionary, el);
		}
		case "tmerc":
			core = new TransverseMercator(el, num, K0(p));
			break;
		case "lcc":
		{
			double num4 = Rad(p, "lat_1");
			double lat2;
			if (Has(p, "lat_2"))
			{
				lat2 = Rad(p, "lat_2");
			}
			else
			{
				lat2 = num4;
				if (!Has(p, "lat_0"))
				{
					num = num4;
				}
			}
			core = new LambertConformalConic(el, num, num4, lat2, K0(p));
			break;
		}
		case "merc":
			core = new Mercator(el, Rad(p, "lat_ts"), K0(p), Has(p, "lat_ts"));
			break;
		case "webmerc":
			return Create("merc", new Dictionary<string, double>(Compat.Copy(p)), Terra.Geodesy.Ellipsoid.Sphere(el.A));
		case "laea":
			core = new LambertAzimuthalEqualArea(el, num);
			break;
		case "aea":
		{
			double num2 = Rad(p, "lat_1");
			double lat = (Has(p, "lat_2") ? Rad(p, "lat_2") : num2);
			core = new AlbersEqualArea(el, num, num2, lat);
			break;
		}
		case "stere":
			core = ((!(Math.Abs(Math.Abs(num) - Math.PI / 2.0) < 1E-10)) ? ((MapProjection)new ObliqueStereographic(el, num, K0(p))) : ((MapProjection)new PolarStereographic(el, num, Rad(p, "lat_ts"), K0(p), Has(p, "lat_ts"))));
			break;
		case "sterea":
			core = new ObliqueStereographic(el, num, K0(p));
			break;
		case "somerc":
			core = new SwissObliqueMercator(el, num, K0(p));
			break;
		case "eqc":
			core = new EquidistantCylindrical(el, Rad(p, "lat_ts"), num);
			break;
		case "cea":
			core = new CylindricalEqualArea(el, Rad(p, "lat_ts"), K0(p), Has(p, "lat_ts"));
			break;
		case "cass":
			core = Has(p, "hyperbolic") ? new HyperbolicCassini(el, num) : new CassiniSoldner(el, num);
			break;
		case "aeqd":
			core = new AzimuthalEquidistant(el, num, Has(p, "guam"));
			break;
		case "mod_krovak":
			core = new ModifiedKrovak(el, Has(p, "lat_0") ? num : 0.8639379797371932, (Has(p, "k") || Has(p, "k_0")) ? K0(p) : 0.9999, x, y);
			if (!Has(p, "lon_0"))
			{
				lon = 0.43342343091192514;
			}
			break;
		case "nzmg":
			core = new NewZealandMapGrid(Has(p, "lat_0") ? num : -41.0 * Math.PI / 180.0);
			if (!Has(p, "lon_0"))
			{
				lon = 173.0 * Math.PI / 180.0;
			}
			break;
		case "labrd":
			if (!Has(p, "azi") && !Has(p, "alpha"))
			{
				throw new CrsException("Laborde Oblique Mercator needs the azimuth of the initial line (azi).");
			}
			core = new LabordeObliqueMercator(el, num, Rad(p, Has(p, "azi") ? "azi" : "alpha"), K0(p));
			break;
		case "ortho":
			core = new LocalOrthographic(el, num, Rad(p, "alpha"), K0(p));
			break;
		case "bonne":
		case "bonne_south":
			core = new Bonne(el, Has(p, "lat_1") ? Rad(p, "lat_1") : num, method == "bonne_south", x, y);
			break;
		case "stere_c":
			core = new PolarStereographicVariantC(el, Rad(p, "lat_ts"));
			break;
		case "lcc_nearconformal":
			core = new LambertNearConformal(el, num, K0(p));
			break;
		case "tunisia_mining":
			core = new TunisiaMiningGrid(num);
			break;
		case "tmerczoned":
			core = new TransverseMercatorZoned(el, num, K0(p), D(p, "width", 6.0));
			break;
		case "poly":
			core = new Polyconic(el, num);
			break;
		case "eqearth":
			core = new EqualEarth(el);
			break;
		case "col_urban":
			core = new ColombiaUrban(el, num, Has(p, "h_0") ? p["h_0"] : 0.0);
			break;
		case "omerc":
		{
			if (!Has(p, "lonc") || !Has(p, "alpha"))
			{
				throw new CrsException("Oblique Mercator needs lonc and alpha.");
			}
			ObliqueMercator obliqueMercator = new ObliqueMercator(el, num, Rad(p, "alpha"), Rad(p, "gamma"), Has(p, "gamma"), K0(p), Has(p, "no_uoff") || Has(p, "no_off"));
			lon = Rad(p, "lonc") + obliqueMercator.CentralOffset;
			core = obliqueMercator;
			break;
		}
		case "krovak":
			core = new Krovak(el, Has(p, "lat_0") ? num : 0.8639379797371932, (Has(p, "k") || Has(p, "k_0")) ? K0(p) : 0.9999);
			if (!Has(p, "lon_0"))
			{
				lon = 0.43342343091192514;
			}
			break;
		default:
			throw new CrsException($"Projection method '{method}' is not implemented. Supported: {string.Join(", ", SupportedMethods)}.");
		}
		return new Projection(method, new Dictionary<string, double>(Compat.Copy(p)), el, core, lon, x, y);
	}

	public void Forward(double lon, double lat, out double x, out double y)
	{
		_core.Forward(MapProjection.Wrap(lon - Lon0), lat, out x, out y);
		x += X0;
		y += Y0;
	}

	public void Inverse(double x, double y, out double lon, out double lat)
	{
		_core.Inverse(x - X0, y - Y0, out var dLon, out lat);
		lon = MapProjection.Wrap(dLon + Lon0);
	}

	public override string ToString()
	{
		return Method + "(" + string.Join(", ", from k in Parameters.OrderBy<KeyValuePair<string, double>, string>((KeyValuePair<string, double> k) => k.Key, StringComparer.Ordinal)
			select k.Key + "=" + k.Value.ToString("R", CultureInfo.InvariantCulture)) + ")";
	}
}
