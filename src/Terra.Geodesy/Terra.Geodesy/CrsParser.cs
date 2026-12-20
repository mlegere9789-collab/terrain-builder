using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.Geodesy;

public static class CrsParser
{
	private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["LAMBERT93"] = "EPSG:2154",
		["LAMBERT-93"] = "EPSG:2154",
		["L93"] = "EPSG:2154",
		["RGF93"] = "EPSG:2154",
		["LAMBERT 93"] = "EPSG:2154",
		["WGS84"] = "EPSG:4326",
		["WGS 84"] = "EPSG:4326",
		["GPS"] = "EPSG:4326",
		["LATLON"] = "EPSG:4326",
		["LONLAT"] = "EPSG:4326",
		["WEBMERCATOR"] = "EPSG:3857",
		["WEB MERCATOR"] = "EPSG:3857",
		["PSEUDO-MERCATOR"] = "EPSG:3857",
		["IGN69"] = "EPSG:5720",
		["NGF-IGN69"] = "EPSG:5720",
		["LAMBERT93+IGN69"] = "EPSG:2154+5720",
		["L93+IGN69"] = "EPSG:2154+5720",
		["NTF-LAMBERT2"] = "EPSG:27572",
		["LAMBERT2E"] = "EPSG:27572",
		["LAMBERT-II"] = "EPSG:27572",
		["LAMBERT2"] = "EPSG:27572",
		["LAMBERT1"] = "EPSG:27571",
		["LAMBERT3"] = "EPSG:27573",
		["LAMBERT4"] = "EPSG:27574",
		["NTF"] = "EPSG:4275",
		["ETRS89"] = "EPSG:4258",
		["RGF93-GEO"] = "EPSG:4171",
		["RGF93G"] = "EPSG:4171"
	};

	public static ICrs Parse(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			throw new CrsException("Empty coordinate system definition.");
		}
		string text2 = text.Trim();
		if (text2.Length > LengthUnits.MetreSuffix.Length && text2.EndsWith(LengthUnits.MetreSuffix, StringComparison.OrdinalIgnoreCase))
		{
			// "EPSG:2994@m": that system, counted in metres (what a grid or point cloud in feet becomes when it is converted)
			return LengthUnits.InMetres(Parse(text2.Substring(0, text2.Length - LengthUnits.MetreSuffix.Length)));
		}
		if (Aliases.TryGetValue(text2, out string value))
		{
			return CrsRegistry.Get(value);
		}
		Match match = Regex.Match(text2, "^CC\\s*-?\\s*(4[2-9]|50)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return CrsRegistry.Get(3900 + int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
		}
		Match match2 = Regex.Match(text2, "^(?:(WGS ?84|ETRS89|RGF93)\\s*)?UTM\\s*:?\\s*(\\d{1,2})\\s*([NS])?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match2.Success)
		{
			return Utm(int.Parse(match2.Groups[2].Value, CultureInfo.InvariantCulture), match2.Groups[3].Value.Equals("S", StringComparison.OrdinalIgnoreCase), match2.Groups[1].Value.Replace(" ", ""));
		}
		if (text2.StartsWith("+") || text2.Contains("+proj=", StringComparison.Ordinal) || text2.Contains("+init=", StringComparison.Ordinal))
		{
			return ProjString.Parse(text2);
		}
		if (Regex.IsMatch(text2, "^[A-Za-z_0-9]+\\s*[\\[\\(]", RegexOptions.CultureInvariant))
		{
			return WktCrs.Parse(text2);
		}
		return CrsRegistry.Get(text2);
	}

	public static ICrs Utm(int zone, bool south, string family = "")
	{
		if (string.IsNullOrEmpty(family))
		{
			family = "WGS84";
		}
		return CrsRegistry.Get(CrsRegistry.UtmCode(zone, south, family));
	}
}
