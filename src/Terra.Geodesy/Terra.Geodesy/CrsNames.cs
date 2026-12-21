using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

/// <summary>
/// Which registry system a NAME stands for: the EPSG name ("NZGD2000 / New Zealand Transverse Mercator 2000") and the ESRI alias that ArcGIS writes ("NZGD_2000_New_Zealand_Transverse_Mercator"), for projected
/// and geographic systems and for datums. A definition found in a file often carries nothing but a name (ESRI WKT has no identifiers; QGIS and liblas drop them): the name is exact evidence once the
/// projection method and parameters agree, and the datum name is the only thing that gives the datum shift of a system that is not in the registry (QC-11 M-4). The ESRI aliases come from
/// <c>esri_names.json.gz</c>, written from PROJ's alias table by tools/CrsRef/gen_fixs_esri_names.py; nothing here depends on a country.
/// </summary>
internal static class CrsNames
{
	private static readonly object Sync = new object();

	private static Dictionary<string, List<string>> _projected;

	private static Dictionary<string, List<string>> _geographic;

	private static Dictionary<string, List<string>> _datum;

	/// <summary>The name in lower case with nothing but letters and digits: "NZGD_2000 / New Zealand" and "nzgd2000 new zealand" are the same key.</summary>
	public static string Key(string name)
	{
		return Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]", "", RegexOptions.CultureInvariant);
	}

	private static void Add(Dictionary<string, List<string>> table, string key, string code)
	{
		if (key.Length == 0)
		{
			return;
		}
		if (!table.TryGetValue(key, out List<string> list))
		{
			table[key] = list = new List<string>();
		}
		if (!list.Contains(code))
		{
			list.Add(code);
		}
	}

	private static void Load()
	{
		if (_projected != null)
		{
			return;
		}
		lock (Sync)
		{
			if (_projected != null)
			{
				return;
			}
			var proj = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			var geog = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			var datum = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, JsonElement> e in CrsRegistry.ProjectedEntries())
			{
				Add(proj, Key(e.Value.GetProperty("n").GetString()), e.Key);
			}
			foreach (KeyValuePair<string, JsonElement> e in CrsRegistry.GeographicEntries())
			{
				Add(geog, Key(e.Value.GetProperty("n").GetString()), e.Key);
				if (e.Value.TryGetProperty("d", out JsonElement d) && d.ValueKind == JsonValueKind.String && e.Value.TryGetProperty("dc", out JsonElement dc) && dc.ValueKind == JsonValueKind.String)
				{
					Add(datum, Key(d.GetString()), dc.GetString());
				}
			}
			using (Stream s = typeof(CrsNames).Assembly.GetManifestResourceStream("esri_names.json.gz"))
			{
				if (s != null)
				{
					using GZipStream gz = new GZipStream(s, CompressionMode.Decompress);
					using JsonDocument doc = JsonDocument.Parse(gz);
					Merge(proj, doc.RootElement.GetProperty("p"));
					Merge(geog, doc.RootElement.GetProperty("g"));
					Merge(datum, doc.RootElement.GetProperty("d"));
				}
			}
			_geographic = geog;
			_datum = datum;
			_projected = proj;
		}
	}

	private static void Merge(Dictionary<string, List<string>> table, JsonElement section)
	{
		foreach (JsonProperty p in section.EnumerateObject())
		{
			foreach (JsonElement c in p.Value.EnumerateArray())
			{
				Add(table, p.Name, c.GetString());
			}
		}
	}

	/// <summary>The registry codes (without "EPSG:") of the projected systems that have this name, EPSG or ESRI spelling.</summary>
	public static IReadOnlyList<string> ProjectedCodes(string name)
	{
		Load();
		return _projected.TryGetValue(Key(name), out List<string> l) ? l : (IReadOnlyList<string>)Array.Empty<string>();
	}

	public static IReadOnlyList<string> GeographicCodes(string name)
	{
		Load();
		return _geographic.TryGetValue(Key(name), out List<string> l) ? l : (IReadOnlyList<string>)Array.Empty<string>();
	}

	/// <summary>The EPSG datum code that this datum name stands for (EPSG or ESRI spelling), or "" when the name is unknown or means several datums.</summary>
	public static string DatumCode(string datumName)
	{
		Load();
		return _datum.TryGetValue(Key(datumName), out List<string> l) && l.Count == 1 ? l[0] : "";
	}
}
