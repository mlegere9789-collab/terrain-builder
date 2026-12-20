using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Terra.Materials;

/// <summary>Text helpers for searching in English and French: lower case, accents removed, punctuation turned into spaces.</summary>
public static class TextNorm
{
	public static string Normalize(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		string d = s.Normalize(NormalizationForm.FormD);
		StringBuilder sb = new StringBuilder(d.Length);
		bool space = true;
		foreach (char ch in d)
		{
			UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
			if (cat == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}
			char c = char.ToLowerInvariant(ch);
			if (c == '\u0153')
			{
				sb.Append("oe");
				space = false;
				continue;
			}
			if (char.IsLetterOrDigit(c) || c == '%' || c == '.' && sb.Length > 0 && char.IsDigit(sb[sb.Length - 1]))
			{
				sb.Append(c);
				space = false;
			}
			else if (!space)
			{
				sb.Append(' ');
				space = true;
			}
		}
		return sb.ToString().Trim();
	}

	public static List<string> Tokens(string s)
	{
		List<string> t = new List<string>();
		foreach (string w in Normalize(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
		{
			if (w.Length > 1 || char.IsDigit(w[0]))
			{
				t.Add(w);
			}
		}
		return t;
	}

	/// <summary>Light stemming that makes plural and gender forms match (walls/wall, briques/brique, vertes/vert).</summary>
	public static string Stem(string w)
	{
		if (w.Length > 4 && w.EndsWith("es", StringComparison.Ordinal))
		{
			return w.Substring(0, w.Length - 2);
		}
		if (w.Length > 3 && (w.EndsWith("s", StringComparison.Ordinal) || w.EndsWith("x", StringComparison.Ordinal) || w.EndsWith("e", StringComparison.Ordinal)))
		{
			return w.Substring(0, w.Length - 1);
		}
		return w;
	}
}
