using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

/// <summary>What a coordinate-system definition found in a file turned out to be.</summary>
/// <param name="Crs">"EPSG:n" when the definition equals a registry entry, otherwise the definition itself (WKT or PROJ text), which <see cref="CrsParser"/> reads.</param>
/// <param name="Basis">How it was recognised, for the audit ("matched to EPSG:2994 by its definition").</param>
/// <param name="Matched">True when <paramref name="Crs"/> is a registry code.</param>
public sealed record CrsIdentification(string Crs, string Basis, bool Matched);

/// <summary>
/// Recognises a coordinate system by what it IS, not by an identifier or a country name: the WKT of a LAS file or the user-defined keys of a GeoTIFF often carry no EPSG code (ESRI dialect, liblas, QGIS exports ...).
/// The projection method, its parameters, the ellipsoid, the unit and the axis order are compared with every registry entry; several entries that differ only by their geodetic datum (NAD83, NAD83(HARN) ...)
/// are told apart by the datum code and the datum name of the definition. When no entry, or more than one, fits, the definition is kept as a CUSTOM coordinate system and used as it is.
/// </summary>
public static class CrsIdentify
{
	private const double AngleTol = 1E-6;

	private const double LengthTol = 1E-3;

	private const double ScaleTol = 1E-9;

	private static readonly string[] AngleKeys = { "lat_0", "lon_0", "lat_1", "lat_2", "lat_ts", "lonc", "alpha", "gamma" };

	private static readonly string[] LengthKeys = { "x_0", "y_0" };

	/// <summary>The identification of a WKT text (WKT 1, ESRI WKT or WKT 2: projected, geographic, vertical or compound), or null when the text is not a coordinate-system definition this library reads.</summary>
	public static CrsIdentification? FromWkt(string wkt)
	{
		if (string.IsNullOrWhiteSpace(wkt))
		{
			return null;
		}
		WktNode node;
		ICrs crs;
		try
		{
			node = WktReader.Parse(wkt.Trim());
			crs = WktCrs.Build(node);
		}
		catch (CrsException)
		{
			return null;
		}
		string text = Regex.Replace(wkt.Trim(), @"\s+", " ", RegexOptions.CultureInvariant);
		if (crs is CompoundCrs compound)
		{
			WktNode hNode = node.Children.FirstOrDefault(c => !IsVerticalNode(c.Name));
			WktNode vNode = node.Children.FirstOrDefault(c => IsVerticalNode(c.Name));
			string? h = hNode == null ? null : MatchHorizontal(hNode, compound.Horizontal, out _);
			string? v = vNode == null ? null : MatchVertical(vNode, compound.Vertical, out _);
			if (h != null && v != null)
			{
				return new CrsIdentification(h + "+" + v.Substring("EPSG:".Length), "matched to " + h + " + " + v + " by its definition", true);
			}
			return new CrsIdentification(text, "compound definition used as it is", false);
		}
		string? code;
		string how;
		if (crs is VerticalCrs vertical)
		{
			code = MatchVertical(node, vertical, out how);
		}
		else
		{
			code = MatchHorizontal(node, crs, out how);
		}
		return code != null ? new CrsIdentification(code, how, true) : new CrsIdentification(text, "definition used as it is (no registry entry has the same definition)", false);
	}

	/// <summary>The identification of a vertical-CRS WKT (VERT_CS / VERTCRS / VERTICALCRS) alone, or null when the text is not one.</summary>
	public static CrsIdentification? VerticalFromWkt(string wkt)
	{
		try
		{
			WktNode node = WktReader.Parse(wkt.Trim());
			if (!IsVerticalNode(node.Name) || !(WktCrs.Build(node) is VerticalCrs vertical))
			{
				return null;
			}
			string? code = MatchVertical(node, vertical, out string how);
			return code != null ? new CrsIdentification(code, how, true) : new CrsIdentification(Regex.Replace(wkt.Trim(), @"\s+", " ", RegexOptions.CultureInvariant), "vertical definition used as it is (no registry entry has the same datum and unit)", false);
		}
		catch (CrsException)
		{
			return null;
		}
	}

	private static bool IsVerticalNode(string n)
	{
		string u = n.ToUpperInvariant();
		return u == "VERT_CS" || u == "VERTCRS" || u == "VERTICALCRS";
	}

	/// <summary>"EPSG:n" for a registry entry of the same definition, or null.</summary>
	private static string? MatchHorizontal(WktNode node, ICrs crs, out string how)
	{
		how = "";
		string? id = node.AuthorityId();
		if (id != null && id.StartsWith("EPSG:", StringComparison.Ordinal) && CrsRegistry.TryGet(id, out _))
		{
			how = "its own identifier " + id;
			return id;
		}
		if (crs is ProjectedCrs projected)
		{
			WktNode? baseNode = node.Child("GEOGCS", "BASEGEOGCRS", "BASEGEODCRS");
			WktNode? datumNode = baseNode?.Child("DATUM", "TRF", "GEODETICDATUM");
			string datumCode = CodeOf(datumNode?.AuthorityId());
			string names = (baseNode?.Text() ?? "") + " " + (datumNode?.Text() ?? "");
			string? found = FindProjected(projected, datumCode, names, out string basis);
			if (found != null)
			{
				how = basis;
			}
			return found;
		}
		if (crs is GeographicCrs geographic)
		{
			WktNode? datumNode = node.Child("DATUM", "TRF", "GEODETICDATUM");
			string datumCode = CodeOf(datumNode?.AuthorityId());
			string? found = FindGeographic(geographic, datumCode, node.Text() + " " + (datumNode?.Text() ?? ""));
			if (found != null)
			{
				how = "matched to " + found + " by its datum";
			}
			return found;
		}
		return null;
	}

	private static string? MatchVertical(WktNode node, VerticalCrs vertical, out string how)
	{
		how = "";
		string? id = node.AuthorityId();
		if (id != null && id.StartsWith("EPSG:", StringComparison.Ordinal) && CrsRegistry.TryGet(id, out _))
		{
			how = "its own identifier " + id;
			return id;
		}
		WktNode? datumNode = node.Child("VDATUM", "VERT_DATUM", "VERTICALDATUM", "VRF");
		string datumCode = CodeOf(datumNode?.AuthorityId());
		string names = node.Text() + " " + (datumNode?.Text() ?? "");
		List<(string Code, string Name)> hits = new List<(string, string)>();
		foreach (KeyValuePair<string, JsonElement> e in CrsRegistry.VerticalEntries())
		{
			double unit = e.Value.TryGetProperty("u", out JsonElement u) ? u.GetDouble() : 1.0;
			bool up = !e.Value.TryGetProperty("ax", out JsonElement ax) || !string.Equals(ax.GetString(), "down", StringComparison.OrdinalIgnoreCase);
			if (Math.Abs(unit - vertical.UnitToMetre) > ScaleTol || up != vertical.Up)
			{
				continue;
			}
			string dt = e.Value.TryGetProperty("dt", out JsonElement d) && d.ValueKind == JsonValueKind.String ? d.GetString() : "";
			if (datumCode.Length > 0 ? dt == datumCode : false)
			{
				hits.Add((e.Key, e.Value.GetProperty("n").GetString()));
			}
		}
		if (hits.Count == 0 && datumCode.Length == 0)
		{
			// no datum code in the definition: the names must agree clearly with exactly one entry of the same unit and direction
			List<(string Code, double Score)> scored = new List<(string, double)>();
			foreach (KeyValuePair<string, JsonElement> e in CrsRegistry.VerticalEntries())
			{
				double unit = e.Value.TryGetProperty("u", out JsonElement u) ? u.GetDouble() : 1.0;
				bool up = !e.Value.TryGetProperty("ax", out JsonElement ax) || !string.Equals(ax.GetString(), "down", StringComparison.OrdinalIgnoreCase);
				if (Math.Abs(unit - vertical.UnitToMetre) <= ScaleTol && up == vertical.Up)
				{
					scored.Add((e.Key, NameScore(names, e.Value.GetProperty("n").GetString())));
				}
			}
			var best = scored.OrderByDescending(s => s.Score).ThenBy(s => s.Code, StringComparer.Ordinal).Take(2).ToList();
			if (best.Count > 0 && best[0].Score >= 0.5 && (best.Count == 1 || best[0].Score - best[1].Score >= 0.2))
			{
				how = "matched to EPSG:" + best[0].Code + " by its datum name and unit";
				return "EPSG:" + best[0].Code;
			}
			return null;
		}
		if (hits.Count == 1)
		{
			how = "matched to EPSG:" + hits[0].Code + " by its datum and unit";
			return "EPSG:" + hits[0].Code;
		}
		if (hits.Count > 1)
		{
			// several heights of the same datum, unit and direction (a national realisation and a generic one): the name decides
			var ranked = hits.Select(h => (h.Code, Score: NameScore(names, h.Name))).OrderByDescending(s => s.Score).ThenBy(s => s.Code, StringComparer.Ordinal).ToList();
			if (ranked[0].Score - ranked[1].Score >= 0.2)
			{
				how = "matched to EPSG:" + ranked[0].Code + " by its datum, unit and name";
				return "EPSG:" + ranked[0].Code;
			}
		}
		return null;
	}

	private static string CodeOf(string? authorityId)
	{
		return authorityId != null && authorityId.StartsWith("EPSG:", StringComparison.Ordinal) ? authorityId.Substring("EPSG:".Length) : "";
	}

	// ---- horizontal -------------------------------------------------------------------------------------------------------------------------------------

	/// <summary>The registry code ("EPSG:n") of the projected CRS that has the same definition as <paramref name="wanted"/>; null when none, or when several do and nothing tells them apart.</summary>
	public static string? FindProjected(ProjectedCrs wanted, string datumCode, string nameText)
	{
		return FindProjected(wanted, datumCode, nameText, out _);
	}

	/// <summary>As <see cref="FindProjected(ProjectedCrs,string,string)"/>, and <paramref name="basis"/> says how the entry was chosen, so that the audit's label is true (empty when nothing was found).</summary>
	public static string? FindProjected(ProjectedCrs wanted, string datumCode, string nameText, out string basis)
	{
		List<(string Code, string Geog)> hits = Candidates(wanted);
		string? code = Choose(hits, wanted, datumCode, nameText, out string how);
		basis = code == null ? "" : "matched to " + code + " " + how;
		return code;
	}

	/// <summary>Every registry code ("EPSG:n") whose definition (method, parameters, ellipsoid, unit, axes) equals that of <paramref name="wanted"/>; they differ at most by their geodetic datum.</summary>
	public static IReadOnlyList<string> ProjectedCandidates(ProjectedCrs wanted)
	{
		return Candidates(wanted).Select(h => "EPSG:" + h.Code).ToList();
	}

	private static List<(string Code, string Geog)> Candidates(ProjectedCrs wanted)
	{
		string method = wanted.Projection.Method;
		Dictionary<string, double> wantedParams = Normalise(method, wanted.Projection.Parameters.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal), out string wantedMethod);
		List<(string Code, string Geog)> found = new List<(string, string)>();
		foreach (KeyValuePair<string, JsonElement> entry in CrsRegistry.ProjectedEntries())
		{
			JsonElement e = entry.Value;
			JsonElement p = e.GetProperty("p");
			string m = p.GetProperty("proj").GetString();
			Dictionary<string, double> have = new Dictionary<string, double>(StringComparer.Ordinal);
			foreach (JsonProperty item in p.EnumerateObject())
			{
				if (item.Value.ValueKind == JsonValueKind.Number)
				{
					have[item.Name] = item.Value.GetDouble();
				}
				else if (item.Value.ValueKind == JsonValueKind.Null)
				{
					have[item.Name] = 1.0;
				}
			}
			have = Normalise(m, have, out string haveMethod);
			if (haveMethod != wantedMethod)
			{
				continue;
			}
			double unit = e.TryGetProperty("u", out JsonElement u) ? u.GetDouble() : 1.0;
			if (Math.Abs(unit - wanted.UnitToMetre) > ScaleTol)
			{
				continue;
			}
			string axis = e.GetProperty("ax").GetString();
			if (axis.Length == 2 && axis[0] != axis[1] && !SameAxis(axis, wanted.AxisDirections))
			{
				continue;
			}
			if (!SameParameters(wantedParams, have))
			{
				continue;
			}
			string geogCode = e.GetProperty("g").GetString();
			if (!SameEllipsoid(e, geogCode, wanted))
			{
				continue;
			}
			found.Add((entry.Key, geogCode));
		}
		return found;
	}

	private static string? Choose(List<(string Code, string Geog)> hits, ProjectedCrs wanted, string datumCode, string nameText, out string how)
	{
		how = "by its definition";
		if (hits.Count == 0)
		{
			return null;
		}
		if (hits.Count == 1)
		{
			return "EPSG:" + hits[0].Code;
		}
		// several registry entries with this definition: they differ by their datum (NAD83, NAD83(HARN), NAD83(2011) ...): the datum code of the definition, then the names
		if (datumCode.Length > 0)
		{
			List<(string Code, string Geog)> same = hits.Where(h => GeographicDatumCode(h.Geog) == datumCode).ToList();
			if (same.Count == 1)
			{
				return "EPSG:" + same[0].Code;
			}
			if (same.Count > 1)
			{
				hits = same;
			}
			else
			{
				return null;
			}
		}
		// no datum code: the words of the datum names decide, but only the words that tell the candidates apart ("HARN", "2011", "WGS84"); the zone and projection words are the same for all of them
		List<(string Code, string Geog, HashSet<string> Words)> words = hits.Select(h => (h.Code, h.Geog, Words: Tokens(GeographicText(h.Geog) + " " + ProjectedName(h.Code)))).ToList();
		HashSet<string> wantedWords = Tokens(nameText);
		HashSet<string> distinguishing = new HashSet<string>(words.SelectMany(w => w.Words).Where(t => words.Any(o => !o.Words.Contains(t))), StringComparer.Ordinal);
		if (distinguishing.Any(t => wantedWords.Contains(t)))
		{
			// the definition uses a word that tells candidates apart: a candidate gains for each such word it has and loses for each such word the definition does not use
			var byName = words.Select(w => (w.Code, Score: 3 * w.Words.Count(t => distinguishing.Contains(t) && wantedWords.Contains(t)) - w.Words.Count(t => distinguishing.Contains(t) && !wantedWords.Contains(t)))).OrderByDescending(x => x.Score).ThenBy(x => Numeric(x.Code)).ToList();
			if (byName[0].Score - byName[1].Score >= 1)
			{
				return "EPSG:" + byName[0].Code;
			}
		}
		// nothing tells the candidates apart, so a name may only be given that is true of every one of them:
		// (a) the candidates are one datum (successive realisations or the two spellings of one system): any of them names the same ground, the first is used;
		// (b) one candidate is the generic WGS 84 system (EPSG:4326 as its geographic system: UTM zone n on WGS 84, EPSG:326xx / 327xx) and the definition names no datum: the ellipsoid and the projection are WGS 84's
		//     and that system is the one that claims nothing more than that (a datum's country is never guessed);
		// (c) otherwise the definition is kept as it is (the caller uses it as a custom system): the lowest code of some country's datum would carry a wrong label, area of use and source system
		// the definition names a datum that every candidate also names (an ESRI spelling against the registry's names of two realisations of one datum): any of them is a faithful name when they all give the
		// same coordinates on the ground (every datum shift to WGS 84 is the identity); an anonymous datum ("Unknown") shares no word with any of them and does not take this road
		HashSet<string> named = Tokens(nameText);
		if (named.Count > 0 && hits.All(x => Tokens(GeographicText(x.Geog)).Overlaps(named)) && hits.All(x => CrsRegistry.TryGet("EPSG:" + x.Geog, out ICrs g) && g is GeographicCrs gc && gc.Datum.IsWgs84Compatible))
		{
			return "EPSG:" + hits.OrderBy(x => Numeric(x.Code)).First().Code;
		}
		string firstDatum = GeographicDatumCode(hits[0].Geog);
		if (firstDatum.Length > 0 && hits.All(x => GeographicDatumCode(x.Geog) == firstDatum))
		{
			return "EPSG:" + hits.OrderBy(x => Numeric(x.Code)).First().Code;
		}
		// the WGS 84 ellipsoid itself (not the GRS 80 one that merely agrees with it within 0.1 mm: that one belongs to many national datums, none of which is WGS 84)
		bool wgs84Ellipsoid = wanted.Projection.Ellipsoid.IsSphere == false && Math.Abs(wanted.Projection.Ellipsoid.A - Ellipsoid.Wgs84.A) < 1E-3 && Math.Abs(wanted.Projection.Ellipsoid.InvF - Ellipsoid.Wgs84.InvF) < 5E-7;
		List<(string Code, string Geog)> generic = hits.Where(x => x.Geog == "4326").ToList();
		if (datumCode.Length == 0 && wgs84Ellipsoid && generic.Count == 1)
		{
			how = "by its projection, parameters and the WGS 84 ellipsoid (the definition names no datum, so the generic WGS 84 system is used)";
			return "EPSG:" + generic[0].Code;
		}
		return null;
	}

	private static int Numeric(string code)
	{
		return int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : int.MaxValue;
	}

	/// <summary>The geographic CRS of the registry that this definition describes (by datum code, then datum name), or null.</summary>
	private static string? FindGeographic(GeographicCrs wanted, string datumCode, string nameText)
	{
		List<string> hits = new List<string>();
		foreach (KeyValuePair<string, JsonElement> g in CrsRegistry.GeographicEntries())
		{
			JsonElement e = g.Value;
			if (e.TryGetProperty("dim", out JsonElement dim) && dim.GetInt32() != 2)
			{
				continue;
			}
			if (e.TryGetProperty("pm", out JsonElement pm) && Math.Abs(pm.GetDouble() - wanted.Datum.PrimeMeridianDeg) > AngleTol)
			{
				continue;
			}
			if (datumCode.Length > 0)
			{
				if (e.TryGetProperty("dc", out JsonElement dc) && dc.ValueKind == JsonValueKind.String && dc.GetString() == datumCode)
				{
					hits.Add(g.Key);
				}
			}
		}
		if (hits.Count == 1)
		{
			return "EPSG:" + hits[0];
		}
		if (hits.Count > 1)
		{
			// the same datum has the registry's latitude-longitude and longitude-latitude entries; the axis order of the definition decides
			List<string> byAxis = hits.Where(h => CrsRegistry.TryGet("EPSG:" + h, out ICrs c) && c.AxisDirections == wanted.AxisDirections).ToList();
			if (byAxis.Count == 1)
			{
				return "EPSG:" + byAxis[0];
			}
		}
		return null;
	}

	private static Dictionary<string, double> Normalise(string method, Dictionary<string, double> p, out string normalisedMethod)
	{
		Dictionary<string, double> n = new Dictionary<string, double>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, double> kv in p)
		{
			n[kv.Key == "k" ? "k_0" : kv.Key] = kv.Value;
		}
		normalisedMethod = method.ToLowerInvariant();
		if (normalisedMethod == "utm")
		{
			// UTM zone n = transverse Mercator with its fixed parameters
			int zone = (int)(n.TryGetValue("zone", out double z) ? z : 0);
			bool south = n.ContainsKey("south");
			n.Remove("zone");
			n.Remove("south");
			n["lon_0"] = (zone - 1) * 6 - 180 + 3;
			n["lat_0"] = 0.0;
			n["k_0"] = 0.9996;
			n["x_0"] = 500000.0;
			n["y_0"] = south ? 10000000.0 : 0.0;
			normalisedMethod = "tmerc";
		}
		if (normalisedMethod == "lcc" && !n.ContainsKey("lat_2") && n.TryGetValue("lat_1", out double l1))
		{
			n["lat_2"] = l1;
		}
		return n;
	}

	private static bool SameParameters(Dictionary<string, double> a, Dictionary<string, double> b)
	{
		foreach (string key in a.Keys.Concat(b.Keys).Distinct(StringComparer.Ordinal))
		{
			double x = Value(a, key);
			double y = Value(b, key);
			if (Array.IndexOf(AngleKeys, key) >= 0)
			{
				double d = Math.Abs(x - y) % 360.0;
				if (Math.Min(d, 360.0 - d) > AngleTol)
				{
					return false;
				}
			}
			else if (Array.IndexOf(LengthKeys, key) >= 0)
			{
				if (Math.Abs(x - y) > LengthTol)
				{
					return false;
				}
			}
			else if (key == "k_0")
			{
				if (Math.Abs(x - y) > ScaleTol)
				{
					return false;
				}
			}
			else if (Math.Abs(x - y) > 1E-9 * Math.Max(1.0, Math.Abs(x)))
			{
				return false;
			}
		}
		return true;
	}

	private static double Value(Dictionary<string, double> d, string key)
	{
		return d.TryGetValue(key, out double v) ? v : (key == "k_0" ? 1.0 : 0.0);
	}

	private static bool SameAxis(string registryAxis, string wantedAxis)
	{
		return string.Equals(registryAxis, wantedAxis, StringComparison.OrdinalIgnoreCase);
	}

	private static bool SameEllipsoid(JsonElement projEntry, string geogCode, ProjectedCrs wanted)
	{
		Ellipsoid have;
		if (projEntry.TryGetProperty("sphere", out JsonElement sphere))
		{
			have = Ellipsoid.Sphere(sphere.GetDouble());
		}
		else if (projEntry.TryGetProperty("ell", out JsonElement ell))
		{
			have = new Ellipsoid("projection ellipsoid", ell[0].GetDouble(), ell[1].GetDouble());
		}
		else if (CrsRegistry.TryGetGeographicEntry(geogCode, out JsonElement g) && CrsRegistry.TryGetEllipsoid(g.GetProperty("e").GetString(), out Ellipsoid found))
		{
			have = found;
		}
		else
		{
			return false;
		}
		Ellipsoid want = wanted.Projection.Ellipsoid;
		// GRS 80 and WGS 84 differ by 0.1 mm in their semi-minor axis: the same ellipsoid for a map projection; the datum name tells them apart
		return Math.Abs(have.A - want.A) < 1E-3 && (have.IsSphere && want.IsSphere || Math.Abs(have.InvF - want.InvF) < 2E-5);
	}

	private static string GeographicDatumCode(string geogCode)
	{
		return CrsRegistry.TryGetGeographicEntry(geogCode, out JsonElement g) && g.TryGetProperty("dc", out JsonElement dc) && dc.ValueKind == JsonValueKind.String ? dc.GetString() : "";
	}

	private static string GeographicText(string geogCode)
	{
		return CrsRegistry.TryGetGeographicEntry(geogCode, out JsonElement g) ? g.GetProperty("n").GetString() + " " + (g.TryGetProperty("d", out JsonElement d) ? d.GetString() : "") : "";
	}

	private static string ProjectedName(string code)
	{
		foreach (KeyValuePair<string, JsonElement> e in CrsRegistry.ProjectedEntries())
		{
			if (e.Key == code)
			{
				return e.Value.GetProperty("n").GetString();
			}
		}
		return "";
	}

	// ---- names --------------------------------------------------------------------------------------------------------------------------------------------

	private static readonly HashSet<string> Filler = new HashSet<string>(StringComparer.Ordinal) { "gcs", "d", "datum", "the", "of", "system", "geodetic", "coordinate", "reference", "frame", "ensemble", "and", "geographic", "projected", "geocs" };

	private static HashSet<string> Tokens(string text)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		string t = Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9]+", " ", RegexOptions.CultureInvariant);
		// the same datum is written in many ways (ESRI "D_North_American_1983_HARN", EPSG "NAD83(HARN)", "NAD83 (High Accuracy Reference Network)"): the common spellings become one word
		t = Regex.Replace(t, @"\b(?:nad|north american(?: datum)?) ?1983\b", "nad83", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\b(?:nad|north american(?: datum)?) ?1927\b", "nad27", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\bwgs ?(?:19)?84\b", "wgs84", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\betrs ?(?:19)?89\b", "etrs89", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\bhigh accuracy (?:reference|regional) network\b", "harn", RegexOptions.CultureInvariant);
		foreach (string w in t.Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			if (!Filler.Contains(w))
			{
				set.Add(w);
			}
		}
		return set;
	}

	/// <summary>How well two texts agree: the Dice coefficient of their words (0 to 1; 1 when they have the same words), after the spellings of one datum are made the same.</summary>
	public static double NameScore(string a, string b)
	{
		HashSet<string> ta = Tokens(a);
		HashSet<string> tb = Tokens(b);
		if (ta.Count == 0 || tb.Count == 0)
		{
			return 0.0;
		}
		int common = ta.Count(w => tb.Contains(w));
		return 2.0 * common / (ta.Count + tb.Count);
	}

	/// <summary>The EPSG datum code of the geographic CRS with this registry code, or "".</summary>
	public static string DatumCodeOfGeographic(string geogCode) => GeographicDatumCode(geogCode);
}
