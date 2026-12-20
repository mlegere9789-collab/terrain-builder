using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Terra.IO;

public static class CrsText
{
	public static string ToEpsg(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return "";
		}
		string text2 = text.Trim();
		Match match = Regex.Match(text2, "^\\s*(?:urn:ogc:def:crs:)?EPSG:{1,2}(?:\\d+(?:\\.\\d+)?:)?(\\d{4,6})\\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return "EPSG:" + match.Groups[1].Value;
		}
		match = Regex.Match(text2, "\\+init=epsg:(\\d{4,6})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return "EPSG:" + match.Groups[1].Value;
		}
		string text3 = null;
		foreach (Match item in Regex.Matches(text2, "(?:ID|AUTHORITY)\\[\\s*\"EPSG\"\\s*,\\s*\"?(\\d{4,6})\"?\\s*\\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			text3 = item.Groups[1].Value;
		}
		string text4 = ((text2.Length > 0 && (text2.StartsWith("PROJCS", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("PROJCRS", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("GEOGCS", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("GEOGCRS", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("COMPD_CS", StringComparison.OrdinalIgnoreCase))) ? text2 : "");
		if (text4.Length > 0 && text2.StartsWith("COMPD_CS", StringComparison.OrdinalIgnoreCase))
		{
			int num = text2.IndexOf("PROJCS[", StringComparison.OrdinalIgnoreCase);
			if (num >= 0)
			{
				string text5 = Segment(text2, num + 6);
				if (text5 != null)
				{
					return ToEpsg(text5);
				}
			}
		}
		if (text3 != null && text4.Length > 0)
		{
			return "EPSG:" + text3;
		}
		if (Regex.IsMatch(text2, "RGF[_ ]?(19)?93.*Lambert|Lambert[-_ ]?93", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			return "EPSG:2154";
		}
		if (IsLambert93Parameters(text2))
		{
			return "EPSG:2154";
		}
		match = Regex.Match(text2, "(WGS[ _]?84|ETRS89)\\s*/?\\s*UTM[ _]zone[ _](\\d{1,2})([NS]?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			int value = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
			bool flag = match.Groups[3].Value.Equals("S", StringComparison.OrdinalIgnoreCase);
			if (match.Groups[1].Value.StartsWith("ETRS", StringComparison.OrdinalIgnoreCase))
			{
				return System.FormattableString.Invariant($"EPSG:258{value:00}");
			}
			return (flag ? "EPSG:327" : "EPSG:326") + value.ToString("00", CultureInfo.InvariantCulture);
		}
		match = Regex.Match(text2, "\\+proj=utm\\s+\\+zone=(\\d{1,2})(\\s+\\+south)?[^\\n]*\\+(?:datum=WGS84|ellps=WGS84)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return (match.Groups[2].Success ? "EPSG:327" : "EPSG:326") + int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture).ToString("00", CultureInfo.InvariantCulture);
		}
		if (Regex.IsMatch(text2, "^\\s*GEOGCS\\[\"(GCS_)?WGS[ _]?(19)?84\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			return "EPSG:4326";
		}
		return "";
	}

	private static bool IsLambert93Parameters(string t)
	{
		string t2 = t;
		if (!Regex.IsMatch(t2, "Lambert_Conformal_Conic|Lambert Conformal Conic", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			return false;
		}
		double? num = P("Standard_Parallel_1");
		double? num2 = P("Standard_Parallel_2");
		double? num3 = P("Central_Meridian");
		double? num4 = P("Latitude_Of_Origin");
		double? num5 = P("False_Easting");
		double? num6 = P("False_Northing");
		if (!num.HasValue || !num2.HasValue || !num3.HasValue || !num4.HasValue || !num5.HasValue || !num6.HasValue)
		{
			return false;
		}
		double num7 = Math.Max(num.Value, num2.Value);
		double num8 = Math.Min(num.Value, num2.Value);
		if (Math.Abs(num7 - 49.0) < 1E-09 && Math.Abs(num8 - 44.0) < 1E-09 && Math.Abs(num3.Value - 3.0) < 1E-09 && Math.Abs(num4.Value - 46.5) < 1E-09 && Math.Abs(num5.Value - 700000.0) < 1E-06)
		{
			return Math.Abs(num6.Value - 6600000.0) < 1E-06;
		}
		return false;
		double? P(string name)
		{
			Match match = Regex.Match(t2, "PARAMETER\\[\"" + name + "\"\\s*,\\s*([-0-9.eE+]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
			if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return null;
			}
			return result;
		}
	}

	private static string? Segment(string w, int openBracket)
	{
		int num = 0;
		for (int i = openBracket; i < w.Length; i++)
		{
			if (w[i] == '[')
			{
				num++;
			}
			else if (w[i] == ']' && --num == 0)
			{
				return w.Substring(openBracket - 6, i - openBracket + 7);
			}
		}
		return null;
	}
}
