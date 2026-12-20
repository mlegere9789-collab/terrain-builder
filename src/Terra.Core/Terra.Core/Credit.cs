using System;
using System.Text;

namespace Terra.Core;

public static class Credit
{
	public const string License = "Licence Ouverte / Etalab 2.0";

	public const string DefaultAttribution = "IGN - Programme LiDAR HD";

	public static string Line(string? attribution)
	{
		return $"Source credit: {(string.IsNullOrWhiteSpace(attribution) ? "IGN - Programme LiDAR HD" : attribution.Trim())} ({"Licence Ouverte / Etalab 2.0"})";
	}

	public static string Ascii(string? attribution)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string text = Line(attribution);
		foreach (char c in text)
		{
			stringBuilder.Append((c >= ' ' && c < '\u007f') ? c : ' ');
		}
		return stringBuilder.ToString();
	}

	public static string DxfComment(string dxf, string? attribution)
	{
		return "999\n" + Ascii(attribution) + "\n" + dxf;
	}

	public static string CsvComment(string csv, string? attribution)
	{
		return "# " + Line(attribution) + "\n" + csv;
	}

	public static string SvgDesc(string svg, string? attribution)
	{
		int num = svg.IndexOf("<svg", StringComparison.Ordinal);
		if (num < 0)
		{
			return svg;
		}
		int num2 = svg.IndexOf('>', num);
		if (num2 < 0)
		{
			return svg;
		}
		string text = Line(attribution).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
		return svg.Substring(0, num2 + 1) + "<desc>" + text + "</desc>" + svg.Substring(num2 + 1);
	}
}
