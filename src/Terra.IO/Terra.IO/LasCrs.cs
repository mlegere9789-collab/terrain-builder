using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.IO;

public static class LasCrs
{
	public static (string Horizontal, string Vertical, string Basis) Parse(IReadOnlyList<LasVlr> vlrs)
	{
		string text = "";
		string text2 = "";
		string item = "";
		LasVlr lasVlr = vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 2112);
		if (lasVlr != null)
		{
			string text3 = Encoding.UTF8.GetString(lasVlr.Data).TrimEnd('\0');
			string text4 = Segment(text3, new string[2] { "PROJCRS[", "PROJCS[" });
			string text5 = Segment(text3, new string[3] { "VERTCRS[", "VERT_CS[", "VERTICALCRS[" });
			if (text4 != null)
			{
				string text6 = LastId(text4);
				if (text6 != null)
				{
					text = "EPSG:" + text6;
					item = "WKT record";
				}
				else if (Regex.IsMatch(text4, "Lambert-93|RGF93", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) && text4.Contains("Lambert"))
				{
					text = "EPSG:2154";
					item = "WKT record (name)";
				}
			}
			if (text5 != null)
			{
				string text7 = LastId(text5);
				if (text7 != null)
				{
					text2 = "EPSG:" + text7;
				}
				else if (Regex.IsMatch(text5, "IGN69|NGF", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
				{
					text2 = "EPSG:5720";
				}
			}
			else if (Regex.IsMatch(text3, "IGN69|NGF-IGN69", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				text2 = "EPSG:5720";
			}
		}
		LasVlr lasVlr2 = vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 34735);
		if (lasVlr2 != null && lasVlr2.Data.Length >= 8)
		{
			int num = BitConverter.ToUInt16(lasVlr2.Data, 6);
			for (int i = 0; i < num && 8 + 8 * i + 8 <= lasVlr2.Data.Length; i++)
			{
				int num2 = BitConverter.ToUInt16(lasVlr2.Data, 8 + 8 * i);
				ushort num3 = BitConverter.ToUInt16(lasVlr2.Data, 10 + 8 * i);
				int num4 = BitConverter.ToUInt16(lasVlr2.Data, 14 + 8 * i);
				if (num3 == 0)
				{
					if (num2 == 3072 && num4 != 32767 && text.Length == 0)
					{
						text = "EPSG:" + num4;
						item = "GeoKeyDirectory";
					}
					if (num2 == 4096 && num4 != 32767 && text2.Length == 0)
					{
						text2 = "EPSG:" + num4;
					}
				}
			}
		}
		return (Horizontal: text, Vertical: text2, Basis: item);
	}

	private static string? LastId(string seg)
	{
		// only an identifier that belongs to the segment itself counts: the AUTHORITY of a UNIT (9001 metre, 9002 foot) or of a
		// datum inside the segment is not the code of the coordinate system
		string result = null;
		foreach (Match item in Regex.Matches(seg, "(?:ID|AUTHORITY)\\[\\s*\"EPSG\"\\s*,\\s*\"?(\\d+)\"?\\s*\\]", RegexOptions.CultureInvariant))
		{
			int depth = 0;
			bool inString = false;
			for (int k = 0; k < item.Index; k++)
			{
				char ch = seg[k];
				if (ch == '"')
				{
					inString = !inString;
				}
				else if (!inString && ch == '[')
				{
					depth++;
				}
				else if (!inString && ch == ']')
				{
					depth--;
				}
			}
			if (depth == 1)
			{
				result = item.Groups[1].Value;
			}
		}
		return result;
	}

	private static string? Segment(string w, string[] keys)
	{
		foreach (string text in keys)
		{
			int num = w.IndexOf(text, StringComparison.OrdinalIgnoreCase);
			if (num < 0)
			{
				continue;
			}
			int num2 = 0;
			for (int j = num + text.Length - 1; j < w.Length; j++)
			{
				if (w[j] == '[')
				{
					num2++;
				}
				else if (w[j] == ']' && --num2 == 0)
				{
					return w.Substring(num, j - num + 1);
				}
			}
		}
		return null;
	}
}
