using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Core;

/// <summary>
/// Settles the "(s)" (or "(x)", as in "matériau(x)") of a sentence once its numbers are known: "3 file(s)" becomes "3 files", "1 file(s)" becomes "1 file".
/// Each "(s)" follows the nearest number before it in the same text (English: only 1 is singular; French: 0 and 1, and anything under 2, are singular).
/// A text with no number before the mark gets the plural. Nothing else in the text changes.
/// A verb or an adjective that changes with the count is written as <c>[[singular|plural]]</c> ("{0} bâtiment(s) [[n'a|n'ont]] pas pu ..."): the same rule picks the left or the right word.
/// </summary>
public static class Plurals
{
	private static readonly Regex Mark = new Regex("\\((s|x)\\)|\\[\\[([^\\]|]*)\\|([^\\]]*)\\]\\]", RegexOptions.CultureInvariant);

	private static readonly Regex Number = new Regex("\\d+(?:[.,]\\d+)*", RegexOptions.CultureInvariant);

	public static bool HasMark(string text)
	{
		return text != null && (text.IndexOf("(s)", System.StringComparison.Ordinal) >= 0 || text.IndexOf("(x)", System.StringComparison.Ordinal) >= 0 || text.IndexOf("[[", System.StringComparison.Ordinal) >= 0);
	}

	public static string Resolve(string text, bool french)
	{
		if (!HasMark(text))
		{
			return text;
		}
		StringBuilder sb = new StringBuilder();
		int last = 0;
		foreach (Match m in Mark.Matches(text))
		{
			sb.Append(text, last, m.Index - last);
			bool singular = IsSingular(text, m.Index, french);
			if (m.Groups[2].Success)
			{
				sb.Append(singular ? m.Groups[2].Value : m.Groups[3].Value);
			}
			else if (!singular)
			{
				sb.Append(m.Groups[1].Value);
			}
			last = m.Index + m.Length;
		}
		sb.Append(text, last, text.Length - last);
		return sb.ToString();
	}

	private static bool IsSingular(string text, int before, bool french)
	{
		Match found = null;
		foreach (Match n in Number.Matches(text.Substring(0, before)))
		{
			found = n;
		}
		if (found == null)
		{
			return false;
		}
		string token = found.Value;
		// "1,234" and "1.234" with three digits after the separator are thousands, never a fraction
		Match frac = Regex.Match(token, "^(\\d+)[.,](\\d{1,2})$", RegexOptions.CultureInvariant);
		if (frac.Success)
		{
			double v;
			if (double.TryParse(frac.Groups[1].Value + "." + frac.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
			{
				return french ? v < 2.0 : v == 1.0;
			}
		}
		if (token == "1")
		{
			return true;
		}
		return french && token == "0";
	}
}
