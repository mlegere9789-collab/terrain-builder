using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

public static class WktCrs
{
	public static ICrs Parse(string wkt)
	{
		return Build(WktReader.Parse(wkt));
	}

	private static string Norm(string s)
	{
		return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "", RegexOptions.CultureInvariant);
	}

	public static ICrs Build(WktNode n)
	{
		switch (n.Name.ToUpperInvariant())
		{
		case "BOUNDCRS":
			return BuildBound(n);
		case "PROJCS":
		case "PROJCRS":
		case "PROJECTEDCRS":
			return BuildProjected(n);
		case "GEOGCS":
		case "GEODCRS":
		case "GEOGCRS":
		case "GEODETICCRS":
		case "GEOGRAPHICCRS":
			return BuildGeographic(n, baseOf: false);
		case "GEOCCS":
		{
			double angleUnitDeg;
			string authority;
			return new GeocentricCrs(n.AuthorityId() ?? "", n.Text(), BuildDatum(n, out angleUnitDeg, out authority));
		}
		case "VERT_CS":
		case "VERTCRS":
		case "VERTICALCRS":
			return BuildVertical(n);
		case "COMPD_CS":
		case "COMPOUNDCRS":
		{
			List<ICrs> source = n.Children.Where(delegate(WktNode c)
			{
				switch (c.Name.ToUpperInvariant())
				{
				case "GEOGCS":
				case "PROJCS":
				case "PROJCRS":
				case "VERT_CS":
				case "VERTCRS":
				case "GEODCRS":
				case "GEOGCRS":
				case "GEODETICCRS":
				case "BOUNDCRS":
					return true;
				default:
					return false;
				}
			}).Select(Build).ToList();
			ICrs crs = source.FirstOrDefault((ICrs p) => p.Kind != CrsKind.Vertical);
			VerticalCrs verticalCrs = source.OfType<VerticalCrs>().FirstOrDefault();
			if (crs == null || verticalCrs == null)
			{
				throw new CrsException("A compound CRS needs one horizontal and one vertical component.");
			}
			return new CompoundCrs(n.AuthorityId() ?? "", n.Text(), crs, verticalCrs);
		}
		case "LOCAL_CS":
		case "ENGCRS":
		case "ENGINEERINGCRS":
			throw new CrsException("A WKT engineering / local CRS has no link to a real-world CRS. Create a LocalCrs with LocalCrs.FromOrigin(name, parentCrs, originE, originN, rotation, scale) instead.");
		default:
			throw new CrsException("Unsupported WKT object '" + n.Name + "'.");
		}
	}

	private static ICrs BuildBound(WktNode n)
	{
		ICrs crs = Build(n.Child("SOURCECRS")?.Children.FirstOrDefault() ?? throw new CrsException("BOUNDCRS without SOURCECRS."));
		WktNode tr = n.Child("ABRIDGEDTRANSFORMATION");
		if (tr == null)
		{
			return crs;
		}
		string obj = tr.Child("METHOD")?.Text() ?? "";
		double num = 1.0;
		double num2 = Get("X-axis rotation");
		double num3 = Get("Y-axis rotation");
		double num4 = Get("Z-axis rotation");
		double num5 = ((!obj.Contains("Coordinate Frame", StringComparison.OrdinalIgnoreCase)) ? 1 : (-1));
		HelmertShift shift = new HelmertShift(Get("X-axis translation"), Get("Y-axis translation"), Get("Z-axis translation"), num5 * num2 * num, num5 * num3 * num, num5 * num4 * num, Get("Scale difference"), "from BOUNDCRS in the WKT");
		return WithShift(crs, shift);
		double Get(string key)
		{
			string key2 = key;
			return (from p in tr.ChildrenNamed("PARAMETER")
				where Norm(p.Text()).StartsWith(Norm(key2))
				select p.Number(1).GetValueOrDefault()).FirstOrDefault();
		}
	}

	internal static ICrs WithShift(ICrs crs, HelmertShift shift)
	{
		if (!(crs is GeographicCrs geographicCrs))
		{
			if (!(crs is ProjectedCrs projectedCrs))
			{
				if (crs is CompoundCrs compoundCrs)
				{
					return new CompoundCrs(compoundCrs.Id, compoundCrs.Name, WithShift(compoundCrs.Horizontal, shift), compoundCrs.Vertical);
				}
				return crs;
			}
			return new ProjectedCrs(projectedCrs.Id, projectedCrs.Name, (GeographicCrs)WithShift(projectedCrs.Base, shift), projectedCrs.Projection, projectedCrs.UnitToMetre, projectedCrs.AxisDirections, projectedCrs.AreaOfUse, projectedCrs.SphereRadius, null, projectedCrs.Notes);
		}
		return new GeographicCrs(geographicCrs.Id, geographicCrs.Name, geographicCrs.Datum with
		{
			ToWgs84 = shift,
			Operations = null
		}, geographicCrs.AxisDirections, geographicCrs.AngleUnitDeg, geographicCrs.Is3D, geographicCrs.AreaOfUse, geographicCrs.Notes);
	}

	private static double LinearUnit(WktNode n, double dflt = 1.0)
	{
		return n.Child("LENGTHUNIT", "UNIT")?.Number(1) ?? dflt;
	}

	private static double AngleUnitDeg(WktNode? n, double dflt = 1.0)
	{
		double? num = (n?.Child("ANGLEUNIT", "UNIT"))?.Number(1);
		if (num.HasValue)
		{
			return num.Value * 180.0 / Math.PI;
		}
		return dflt;
	}

	private static string Axes(WktNode n, string dflt)
	{
		List<char> list = new List<char>();
		foreach (WktNode item in n.ChildrenNamed("AXIS"))
		{
			foreach (object arg in item.Args)
			{
				char c2 = Norm((arg is WktNode wktNode) ? wktNode.Name : ((arg is string text && item.Args.IndexOf(arg) > 0) ? text : "")) switch
				{
					"east" => 'E', 
					"west" => 'W', 
					"north" => 'N', 
					"south" => 'S', 
					"up" => 'U', 
					"down" => 'D', 
					_ => '\0', 
				};
				if (c2 != 0)
				{
					list.Add(c2);
					break;
				}
			}
		}
		char[] array = list.Where(delegate(char c)
		{
			switch (c)
			{
			case 'E':
			case 'N':
			case 'S':
			case 'W':
				return true;
			default:
				return false;
			}
		}).Take(2).ToArray();
		if (array.Length < 2)
		{
			return dflt;
		}
		string text2 = new string(array);
		char c3 = text2[0];
		bool flag = ((c3 == 'E' || c3 == 'W') ? true : false);
		bool flag2 = flag;
		char c4 = text2[1];
		bool flag3 = ((c4 == 'E' || c4 == 'W') ? true : false);
		if (flag2 == flag3)
		{
			return "EN";
		}
		return text2;
	}

	private static GeodeticDatum BuildDatum(WktNode geo, out double angleUnitDeg, out string? authority)
	{
		authority = geo.AuthorityId();
		angleUnitDeg = AngleUnitDeg(geo);
		WktNode wktNode = geo.Child("DATUM", "TRF", "GEODETICDATUM") ?? geo.Child("ENSEMBLE");
		WktNode wktNode2 = wktNode?.Child("SPHEROID", "ELLIPSOID") ?? geo.Child("SPHEROID", "ELLIPSOID") ?? throw new CrsException("The WKT has no ellipsoid.");
		double num = wktNode2.Number(1) ?? throw new CrsException("Ellipsoid without semi-major axis.");
		num *= wktNode2.Child("LENGTHUNIT", "UNIT")?.Number(1) ?? 1.0;
		double valueOrDefault = wktNode2.Number(2).GetValueOrDefault();
		Ellipsoid ellipsoid = new Ellipsoid(wktNode2.Text(), num, valueOrDefault);
		double primeMeridianDeg = 0.0;
		WktNode wktNode3 = geo.Child("PRIMEM", "PRIMEMERIDIAN") ?? wktNode?.Child("PRIMEM", "PRIMEMERIDIAN");
		if (wktNode3 != null)
		{
			// WKT1 as GDAL, PROJ and ESRI write it states the prime meridian in DEGREES whatever the unit of the geographic system (a system in grads has PRIMEM[name,2.33722917]: degrees); WKT2 gives its own unit
			double pmDefault = geo.Name.Equals("GEOGCS", StringComparison.OrdinalIgnoreCase) ? 1.0 : angleUnitDeg;
			primeMeridianDeg = wktNode3.Number(1).GetValueOrDefault() * AngleUnitDeg(wktNode3, pmDefault);
		}
		string text = wktNode?.Text() ?? geo.Text();
		HelmertShift helmertShift = null;
		WktNode wktNode4 = wktNode?.Child("TOWGS84");
		if (wktNode4 != null)
		{
			double[] array = wktNode4.Args.OfType<double>().ToArray();
			if (array.Length >= 3)
			{
				helmertShift = HelmertShift.FromArray(array, "from TOWGS84 in the WKT");
			}
		}
		IReadOnlyList<DatumOperation> operations = null;
		if (helmertShift == null)
		{
			helmertShift = LookupShift(geo, wktNode, text, ellipsoid, authority, out operations);
		}
		return new GeodeticDatum(text, ellipsoid, primeMeridianDeg, helmertShift)
		{
			Operations = operations
		};
	}

	private static HelmertShift? LookupShift(WktNode geo, WktNode? datumNode, string datumName, Ellipsoid ell, string? authority, out IReadOnlyList<DatumOperation>? operations)
	{
		operations = null;
		string[] array = new string[2]
		{
			authority,
			datumNode?.AuthorityId()
		};
		foreach (string text in array)
		{
			if (text != null && text.StartsWith("EPSG:") && CrsRegistry.TryGet(text, out ICrs crs) && crs is GeographicCrs geographicCrs && Math.Abs(geographicCrs.Datum.Ellipsoid.A - ell.A) < 0.001)
			{
				operations = geographicCrs.Datum.Operations;
				return geographicCrs.Datum.ToWgs84;
			}
		}
		string text2 = Norm(datumName).Replace("^d", "");
		if (text2.StartsWith("d") && text2.Length > 4)
		{
			string text3 = text2;
			text2 = text3.Substring(1, text3.Length - 1);
		}
		if (!text2.Contains("wgs1984") && !text2.Contains("worldgeodeticsystem1984") && !text2.Contains("rgf93") && !text2.Contains("reseaugeodesiquefrancais1993") && !text2.Contains("etrs89") && !text2.Contains("europeanterrestrialreferencesystem1989") && !text2.Contains("etrf"))
		{
			if (text2.Contains("nad83"))
			{
			}
			if (text2.Contains("nouvelletriangulationfrancaise") || text2 == "ntf" || text2.Contains("ntf"))
			{
				return GeodeticDatum.Ntf.ToWgs84;
			}
			// no identifier in the definition: the datum NAME (EPSG or ESRI spelling) says which registry datum it is, and with it the shift to WGS 84 (QC-11 M-4)
			string datumCode = CrsNames.DatumCode(datumName);
			if (datumCode.Length > 0)
			{
				foreach (KeyValuePair<string, System.Text.Json.JsonElement> g in CrsRegistry.GeographicEntries())
				{
					if (g.Value.TryGetProperty("dc", out System.Text.Json.JsonElement dc) && dc.ValueKind == System.Text.Json.JsonValueKind.String && dc.GetString() == datumCode
						&& CrsRegistry.TryGet("EPSG:" + g.Key, out ICrs named) && named is GeographicCrs namedGeo && Math.Abs(namedGeo.Datum.Ellipsoid.A - ell.A) < 0.001 && (namedGeo.Datum.ToWgs84 != null || namedGeo.Datum.Operations != null))
					{
						operations = namedGeo.Datum.Operations;
						return namedGeo.Datum.ToWgs84;
					}
				}
			}
			if (ell.Equals(Ellipsoid.Grs80))
			{
				return HelmertShift.Identity with
				{
					Note = "GRS 80 datum assumed equal to WGS 84 (no Helmert shift in the definition)"
				};
			}
			return null;
		}
		return HelmertShift.Identity;
	}

	private static GeographicCrs BuildGeographic(WktNode n, bool baseOf)
	{
		double angleUnitDeg;
		string authority;
		GeodeticDatum geodeticDatum = BuildDatum(n, out angleUnitDeg, out authority);
		string axis = Axes(n, "EN");
		bool is3D = n.ChildrenNamed("AXIS").Count() >= 3 || (n.Child("CS")?.Number(1) ?? 2.0) >= 3.0 || (!(n.Name.ToUpperInvariant() == "GEOGRAPHICCRS") && false);
		double angleUnitDeg2 = AngleUnitDeg(n.ChildrenNamed("AXIS").FirstOrDefault(), angleUnitDeg);
		return new GeographicCrs(authority ?? "", n.Text(), geodeticDatum, axis, angleUnitDeg2, is3D, null, geodeticDatum.HasShift ? null : new string[1] { "No datum shift to WGS 84 is known for this WKT datum." });
	}

	private static VerticalCrs BuildVertical(WktNode n)
	{
		double num = LinearUnit(n);
		WktNode wktNode = n.Child("AXIS");
		if (wktNode != null)
		{
			num = wktNode.Child("LENGTHUNIT", "UNIT")?.Number(1) ?? num;
		}
		bool up = Axes(n, "EN") != null && !n.ChildrenNamed("AXIS").Any((WktNode a) => a.Args.OfType<WktNode>().Any((WktNode c) => Norm(c.Name) == "down") || a.Args.OfType<string>().Skip(1).Any((string s) => Norm(s) == "down"));
		WktNode vdatum = n.Child("VDATUM", "VERT_DATUM", "VERTICALDATUM", "VRF", "ENSEMBLE");
		string datumId = (vdatum == null) ? "" : ("n:" + vdatum.Text());
		return new VerticalCrs(n.AuthorityId() ?? "", n.Text(), num, up, null, null, datumId);
	}

	private static string MethodKey(string name)
	{
		return Norm(name);
	}

	private static string? Canon(string paramName)
	{
		switch (Norm(paramName))
		{
		case "latitudeoforigin":
		case "latitudeofcenter":
		case "latitudeofcentre":
		case "latitudeoffalseorigin":
		case "latitudeofprojectioncenter":
		case "latitudeofprojectioncentre":
		case "latitudeofnaturalorigin":
			return "lat_0";
		case "longitudeofnaturalorigin":
		case "longitudeofcentre":
		case "longitudeoforigin":
		case "longitudeofcenter":
		case "longitudeofprojectioncenter":
		case "longitudeofprojectioncentre":
		case "centralmeridian":
		case "longitudeoffalseorigin":
			return "lon_0";
		case "scalefactoronthe":
		case "scalefactoratnaturalorigin":
		case "scalefactoroninitialline":
		case "scalefactoratprojectioncentre":
		case "scalefactor":
		case "scalefactorataprojectioncentre":
			return "k_0";
		case "eastingatfalseorigin":
		case "eastingatprojectioncentre":
		case "eastingatprojectioncenter":
		case "falseeasting":
			return "x_0";
		case "northingatfalseorigin":
		case "northingatprojectioncenter":
		case "northingatprojectioncentre":
		case "falsenorthing":
			return "y_0";
		case "standardparallel1":
		case "latitudeof1ststandardparallel":
			return "lat_1";
		case "standardparallel2":
		case "latitudeof2ndstandardparallel":
			return "lat_2";
		case "standardparallel":
		case "latitudeofstandardparallel":
			return "lat_ts";
		case "initiallongitude":
			return "lon_0";
		case "zonewidth":
			return "width";
		case "azimuthofinitialline":
		case "azimuthatprojectioncentre":
		case "azimuthatprojectioncenter":
		case "azimuth":
			return "alpha";
		case "rectifiedgridangle":
		case "anglefromrectifiedtoskewgrid":
		case "xyplanerotation":
			return "gamma";
		default:
			return null;
		}
	}

	private static ProjectedCrs BuildProjected(WktNode n)
	{
		WktNode wktNode = n.Child("GEOGCS", "BASEGEOGCRS", "BASEGEODCRS") ?? throw new CrsException("The projected CRS has no geographic base.");
		GeographicCrs geographicCrs = BuildGeographic(wktNode, baseOf: true);
		double num = LinearUnit(n);
		WktNode wktNode2 = n.ChildrenNamed("AXIS").FirstOrDefault();
		if (wktNode2 != null)
		{
			num = wktNode2.Child("LENGTHUNIT", "UNIT")?.Number(1) ?? num;
		}
		WktNode wktNode3 = n.Child("CONVERSION");
		string text;
		IEnumerable<WktNode> enumerable;
		if (wktNode3 != null)
		{
			text = wktNode3.Child("METHOD")?.Text() ?? "";
			enumerable = wktNode3.ChildrenNamed("PARAMETER");
		}
		else
		{
			text = n.Child("PROJECTION")?.Text() ?? throw new CrsException("The projected CRS has no PROJECTION.");
			enumerable = n.ChildrenNamed("PARAMETER");
		}
		Dictionary<string, double> dictionary = new Dictionary<string, double>(StringComparer.Ordinal);
		double num2 = ((wktNode.Child("ANGLEUNIT", "UNIT") != null) ? AngleUnitDeg(wktNode) : 1.0);
		foreach (WktNode item in enumerable)
		{
			string text2 = Canon(item.Text());
			// Lambert conic conformal 1SP variant B has TWO latitudes: the natural origin (the standard parallel) and the false origin (where the grid starts); both used to read as the latitude of origin
			if (text2 == "lat_0" && Norm(item.Text()) == "latitudeofnaturalorigin" && (MethodKey(text) == "lambertconicconformal1spvariantb" || MethodKey(text) == "lambertconformalconic1spvariantb"))
			{
				text2 = "lat_1";
			}
			if (text2 == null)
			{
				if (!(Norm(item.Text()) == "auxiliaryspheretype"))
				{
				}
				continue;
			}
			double num3 = item.Number(1).GetValueOrDefault();
			if ((text2 == "x_0" || text2 == "y_0") ? true : false)
			{
				num3 *= item.Child("LENGTHUNIT", "UNIT")?.Number(1) ?? num;
			}
			else if (!(text2 == "k_0"))
			{
				num3 *= ((item.Child("ANGLEUNIT", "UNIT") != null) ? AngleUnitDeg(item) : ((wktNode3 != null) ? AngleUnitDeg(wktNode3, num2) : num2));
			}
			dictionary[text2] = num3;
		}
		string text3 = MethodKey(text);
		string text4 = "";
		string text5;
		switch (text3)
		{
		case "transversemercator":
		case "gausskruger":
		case "transversemercatorutm":
		case "gaussboaga":
			text5 = "tmerc";
			break;
		case "transversemercatorsouthorientated":
			text5 = "tmerc";
			text4 = "WS";
			break;
		case "lambertconformalconic":
		case "lambertconformalconic2sp":
		case "lambertconicconformal2sp":
		case "lambertconicconformal2spbelgium":
		case "lambertconformalconic2spbelgium":
			text5 = "lcc";
			break;
		case "lambertconformalconic1sp":
		case "lambertconicconformal1sp":
		{
			text5 = "lcc";
			if (dictionary.TryGetValue("lat_0", out var value3))
			{
				dictionary["lat_1"] = value3;
			}
			dictionary.Remove("lat_2");
			break;
		}
		case "lambertconicconformal1spvariantb":
		case "lambertconformalconic1spvariantb":
			// the standard parallel is the latitude of the natural origin (read above as lat_1), the grid starts at the false origin (lat_0)
			text5 = "lcc";
			dictionary.Remove("lat_2");
			break;
		case "lambertconicconformalwestorientated":
		{
			text5 = "lcc";
			text4 = "WN";
			if (dictionary.TryGetValue("lat_0", out var value6))
			{
				dictionary["lat_1"] = value6;
			}
			break;
		}
		case "mercator1sp":
		case "mercatorvarianta":
			text5 = "merc";
			dictionary.Remove("lat_ts");
			break;
		case "mercator2sp":
		case "mercatorvariantb":
		case "mercator":
		{
			text5 = "merc";
			if (dictionary.TryGetValue("lat_1", out var value4))
			{
				dictionary["lat_ts"] = value4;
			}
			break;
		}
		case "mercatorauxiliarysphere":
		case "popularvisualisationpseudomercator":
		case "popularvisualisationpseudomercatorprojection":
			text5 = "webmerc";
			break;
		case "lambertazimuthalequalareaspherical":
		case "lambertazimuthalequalarea":
			text5 = "laea";
			break;
		case "albersequalarea":
		case "albersconicequalarea":
		case "albers":
			text5 = "aea";
			break;
		case "polyconic":
		case "americanpolyconic":
			text5 = "poly";
			break;
		case "equalearth":
			text5 = "eqearth";
			break;
		case "behrmann":
			text5 = "cea";
			dictionary["lat_ts"] = 30.0;
			break;
		case "polarstereographicvarianta":
			text5 = "stere";
			if (!dictionary.ContainsKey("lat_0"))
			{
				dictionary["lat_0"] = 90.0;
			}
			break;
		case "polarstereographic":
		case "polarstereographicvariantb":
		{
			text5 = "stere";
			if (text3 == "polarstereographic" && dictionary.TryGetValue("lat_0", out var value8) && !dictionary.ContainsKey("lat_ts"))
			{
				dictionary["lat_ts"] = value8;
			}
			double value9;
			double num4 = (dictionary.TryGetValue("lat_ts", out value9) ? value9 : 90.0);
			dictionary["lat_0"] = ((num4 < 0.0) ? (-90) : 90);
			break;
		}
		case "stereographicnorthpole":
		{
			text5 = "stere";
			dictionary["lat_0"] = 90.0;
			if (dictionary.TryGetValue("lat_1", out var value7))
			{
				dictionary["lat_ts"] = value7;
			}
			break;
		}
		case "stereographicsouthpole":
		{
			text5 = "stere";
			dictionary["lat_0"] = -90.0;
			if (dictionary.TryGetValue("lat_1", out var value5))
			{
				dictionary["lat_ts"] = value5;
			}
			break;
		}
		case "obliquestereographic":
		case "doublestereographic":
		case "stereographic":
			text5 = "sterea";
			break;
		case "platecarree":
		case "equidistantcylindricalspherical":
		case "equirectangular":
		case "equidistantcylindrical":
			text5 = "eqc";
			if (!dictionary.ContainsKey("lat_ts"))
			{
				dictionary["lat_ts"] = (dictionary.TryGetValue("lat_1", out var value2) ? value2 : 0.0);
			}
			break;
		case "cassinisoldner":
		case "cassini":
			text5 = "cass";
			break;
		case "cylindricalequalarea":
		case "lambertcylindricalequalarea":
		case "lambertcylindricalequalareaspherical":
		{
			text5 = "cea";
			if (dictionary.TryGetValue("lat_1", out var value))
			{
				dictionary["lat_ts"] = value;
			}
			break;
		}
		case "hotineobliquemercator":
		case "hotineobliquemercatorvarianta":
		case "hotineobliquemercatorazimuthnaturalorigin":
		case "rectifiedskeworthomorphicnaturalorigin":
			text5 = "omerc";
			dictionary["no_uoff"] = 1.0;
			MoveLon(dictionary);
			break;
		case "hotineobliquemercatorazimuthcenter":
		case "rectifiedskeworthomorphiccenter":
		case "obliquemercator":
		case "hotineobliquemercatorvariantb":
			text5 = "omerc";
			MoveLon(dictionary);
			break;
		case "swissobliquecylindrical":
			text5 = "somerc";
			break;
		case "krovaknorthorientated":
		case "krovak":
			text5 = "krovak";
			break;
		case "krovakmodified":
		case "krovakmodifiednorthorientated":
			text5 = "mod_krovak";
			break;
		case "azimuthalequidistant":
		case "modifiedazimuthalequidistant":
		case "azimuthalequidistantspherical":
			text5 = "aeqd";
			break;
		case "guamprojection":
			text5 = "aeqd";
			dictionary["guam"] = 1.0;
			break;
		case "newzealandmapgrid":
			text5 = "nzmg";
			break;
		case "labordeobliquemercator":
			text5 = "labrd";
			break;
		case "hyperboliccassinisoldner":
			text5 = "cass";
			dictionary["hyperbolic"] = 1.0;
			break;
		case "localorthographic":
		case "orthographic":
			text5 = "ortho";
			break;
		case "bonne":
			text5 = "bonne";
			break;
		case "bonnesouthorientated":
			text5 = "bonne_south";
			break;
		case "polarstereographicvariantc":
			text5 = "stere_c";
			break;
		case "lambertconicnearconformal":
			text5 = "lcc_nearconformal";
			break;
		case "tunisiamininggrid":
			text5 = "tunisia_mining";
			break;
		case "transversemercatorzonedgridsystem":
			text5 = "tmerczoned";
			break;
		default:
			throw new CrsException("The projection method '" + text + "' is not implemented. Supported: transverse Mercator (incl. UTM, Gauss-Krueger), Lambert conformal conic 1SP/2SP, Mercator A/B, Web Mercator, Lambert azimuthal equal area, Albers, polar / oblique stereographic, equidistant cylindrical, Cassini-Soldner, Hotine oblique Mercator A/B, Swiss oblique cylindrical, Krovak and modified Krovak, azimuthal equidistant (also Guam and modified), New Zealand Map Grid, Laborde, hyperbolic Cassini-Soldner, orthographic (also local), Bonne (also south orientated), polar stereographic variant C, Lambert conic near-conformal, Tunisia mining grid, zoned transverse Mercator.");
		}
		if (text5 == "tmerc" && !dictionary.ContainsKey("k_0"))
		{
			dictionary["k_0"] = 1.0;
		}
		bool flag = text5 == "webmerc";
		string axis = ((text4.Length > 0) ? text4 : Axes(n, "EN"));
		Ellipsoid ellipsoid = geographicCrs.Datum.Ellipsoid;
		if (geographicCrs.Datum.PrimeMeridianDeg != 0.0)
		{
			if (text5 == "omerc")
			{
				dictionary["lonc"] = (dictionary.TryGetValue("lonc", out var value10) ? value10 : 0.0) + geographicCrs.Datum.PrimeMeridianDeg;
			}
			else
			{
				dictionary["lon_0"] = (dictionary.TryGetValue("lon_0", out var value11) ? value11 : 0.0) + geographicCrs.Datum.PrimeMeridianDeg;
			}
		}
		Projection projection = Projection.Create(text5, dictionary, flag ? Ellipsoid.Sphere(ellipsoid.A) : ellipsoid);
		List<string> list = new List<string>(geographicCrs.Notes);
		string text6 = n.AuthorityId();
		if (!geographicCrs.Datum.HasShift && text6 != null && CrsRegistry.TryGet(text6, out ICrs crs) && crs is ProjectedCrs projectedCrs && Math.Abs(projectedCrs.Datum.Ellipsoid.A - ellipsoid.A) < 0.001 && projectedCrs.Datum.HasShift)
		{
			geographicCrs = new GeographicCrs(geographicCrs.Id, geographicCrs.Name, geographicCrs.Datum with
			{
				ToWgs84 = projectedCrs.Datum.ToWgs84,
				Operations = projectedCrs.Datum.Operations
			}, geographicCrs.AxisDirections, geographicCrs.AngleUnitDeg, geographicCrs.Is3D, geographicCrs.AreaOfUse, geographicCrs.Notes);
			list.Add("Datum shift taken from the registry entry " + text6 + ": " + (projectedCrs.Datum.ToWgs84?.Note ?? (projectedCrs.Datum.Operations.Count + " operation(s) by area of use")));
		}
		return new ProjectedCrs(n.AuthorityId() ?? "", n.Text(), flag ? new GeographicCrs(geographicCrs.Id, geographicCrs.Name, GeodeticDatum.Wgs84, geographicCrs.AxisDirections, geographicCrs.AngleUnitDeg) : geographicCrs, projection, num, axis, null, flag ? new double?(ellipsoid.A) : null, null, list);
	}

	private static void MoveLon(Dictionary<string, double> p)
	{
		if (p.TryGetValue("lon_0", out var value))
		{
			p["lonc"] = value;
			p.Remove("lon_0");
		}
	}
}
