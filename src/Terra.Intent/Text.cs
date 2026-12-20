using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Intent;

/// <summary>The two languages of the natural-language layer.</summary>
public enum Lang
{
	En,
	Fr
}

public enum TokKind
{
	Word,
	Number,
	Symbol,
	/// <summary>A clock reading written with a separator or an h: 17:30, 17h30, 9 h.</summary>
	Clock,
	/// <summary>A calendar date written as digits: 2026-07-04, 21/06/2026.</summary>
	Date
}

/// <summary>The value of a written number, with a second reading when the separator can mean two things.</summary>
public sealed class NumberValue
{
	public double Value;

	/// <summary>The other possible value when the notation is ambiguous (1.500 is 1.5 or 1500), else NaN.</summary>
	public double Alternative = double.NaN;

	public bool Ambiguous => !double.IsNaN(Alternative);

	/// <summary>True when the text had a decimal separator.</summary>
	public bool HasDecimals;

	/// <summary>True when the text used grouping separators (1,000 or 1 000).</summary>
	public bool Grouped;

	/// <summary>Digits after the point or comma (0 when none).</summary>
	public int DecimalDigits;
}

/// <summary>One piece of the text: a word, a number, a clock reading, a date or a symbol.</summary>
public sealed class Tok
{
	public TokKind Kind;

	public string Raw = "";

	/// <summary>Lower case, accents kept.</summary>
	public string Low = "";

	/// <summary>Lower case, accents removed: what the lexicon matches.</summary>
	public string Fold = "";

	public int Start;

	public int End;

	public int Index;

	public NumberValue Num;

	/// <summary>Hour and minute of a Clock token (minute -1 when none was written).</summary>
	public int ClockHour = -1;

	public int ClockMinute = -1;

	public bool DateMonthFirstAmbiguous;

	public DateTime DateValue;

	/// <summary>The date could be read day-first or month-first and the two readings differ.</summary>
	public DateTime DateAlternative;

	/// <summary>True when this word followed a hyphen with no space (rends-le, vingt-cinq).</summary>
	public bool Joined;

	/// <summary>True when the word was cut off by an apostrophe (l'arbre gives "l" then "arbre").</summary>
	public bool Elided;

	public bool IsWord(string fold) => Kind == TokKind.Word && Fold == fold;

	public bool IsSym(string s) => Kind == TokKind.Symbol && Raw == s;

	public override string ToString() => Raw;
}

public static class TextTools
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>Lower case without accents (a few ligatures expanded).</summary>
	public static string Fold(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		string d = s.ToLowerInvariant().Replace("œ", "oe").Replace("æ", "ae").Replace("ß", "ss").Normalize(NormalizationForm.FormD);
		StringBuilder sb = new StringBuilder(d.Length);
		foreach (char c in d)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
			{
				sb.Append(c);
			}
		}
		return sb.ToString().Normalize(NormalizationForm.FormC);
	}

	/// <summary>Straight apostrophes and quotes, ordinary spaces except between digits, trimmed.</summary>
	public static string Prepare(string s)
	{
		if (s == null)
		{
			return "";
		}
		StringBuilder sb = new StringBuilder(s.Length);
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			switch (c)
			{
			case '\u2019':
			case '\u2018':
			case '\u02BC':
			case '`':
			case '\u00B4':
				sb.Append('\'');
				break;
			case '\u201C':
			case '\u201D':
			case '\u00AB':
			case '\u00BB':
			case '\u2033':
				sb.Append('"');
				break;
			case '\u2032':
				sb.Append('\'');
				break;
			case '\u2013':
			case '\u2014':
			case '\u2212':
				sb.Append('-');
				break;
			case '\u00A0':
			case '\u202F':
			case '\u2009':
			case '\u2007':
				{
					bool between = i > 0 && i + 1 < s.Length && char.IsDigit(s[i - 1]) && char.IsDigit(s[i + 1]);
					sb.Append(between ? '\u00A0' : ' ');
					break;
				}
			case '\t':
			case '\r':
			case '\n':
				sb.Append(' ');
				break;
			case '\u00BD':
				sb.Append("1/2");
				break;
			case '\u00BC':
				sb.Append("1/4");
				break;
			case '\u00BE':
				sb.Append("3/4");
				break;
			default:
				sb.Append(c);
				break;
			}
		}
		return sb.ToString().Trim();
	}

	private static readonly string[] FrenchWords =
	{
		"le", "la", "les", "un", "une", "des", "du", "de", "d", "l", "et", "ou", "avec", "sans", "pas", "ne", "n", "plus", "moins", "fois", "mets", "mettre", "ajoute", "rends", "fais", "donne", "enleve", "supprime", "tourne", "deplace",
		"plante", "tonds", "arrose", "montre", "va", "vers", "dans", "sur", "sous", "pour", "par", "est", "sont", "mon", "ma", "mes", "ce", "cette", "ces", "qui", "que", "qu", "quel", "quelle", "quels", "quand", "combien", "ou", "aujourd", "demain",
		"hier", "heures", "heure", "ans", "an", "mois", "jour", "jours", "pieds", "pouces", "batiment", "mur", "toit", "arbre", "arbres", "pelouse", "soleil", "ciel", "ville", "rapport", "piece", "cloture", "autres", "autre", "selectionne", "selectionnee",
		"lui", "elle", "il", "je", "tu", "nous", "vous", "s", "si", "au", "aux", "en", "donc", "mais", "puis", "ensuite", "annule", "aide", "bonjour", "merci", "personne", "personnes", "homme", "femme", "enfant", "enfants", "chien", "chat", "foule", "grand", "grande", "petit", "petite", "haut", "haute"
	};

	private static readonly string[] EnglishWords =
	{
		"the", "a", "an", "of", "to", "and", "or", "with", "without", "not", "no", "do", "dont", "don", "add", "make", "set", "put", "place", "plant", "rotate", "move", "show", "go", "give", "remove", "delete", "change", "turn", "scale", "is", "are", "it", "him", "her", "them",
		"this", "that", "these", "those", "other", "others", "selected", "years", "year", "old", "older", "younger", "taller", "shorter", "percent", "tall", "high", "in", "on", "at", "for", "from", "by", "then", "please", "undo", "help", "what", "when", "where", "how", "which",
		"person", "people", "man", "woman", "child", "children", "dog", "cat", "crowd", "tree", "trees", "lawn", "sun", "sky", "city", "report", "part", "parts", "fence", "wall", "roof", "building", "morning", "evening", "afternoon", "noon", "midnight", "hello", "thanks"
	};

	/// <summary>Guesses the language of a request. A request with accents and French function words is French; the hint breaks ties.</summary>
	public static Lang Detect(string text, Lang hint)
	{
		string f = Fold(text);
		int fr = 0, en = 0;
		foreach (string w in Regex.Split(f, "[^a-z0-9]+", RegexOptions.CultureInvariant))
		{
			if (w.Length == 0)
			{
				continue;
			}
			if (Array.IndexOf(FrenchWords, w) >= 0)
			{
				fr++;
			}
			if (Array.IndexOf(EnglishWords, w) >= 0)
			{
				en++;
			}
		}
		foreach (char c in text ?? "")
		{
			if ("éèêëàâùûçôîï".IndexOf(char.ToLowerInvariant(c)) >= 0)
			{
				fr += 2;
			}
		}
		if (fr > en)
		{
			return Lang.Fr;
		}
		if (en > fr)
		{
			return Lang.En;
		}
		return hint;
	}

	public static string Num(double v)
	{
		if (Math.Abs(v) < 1e-12)
		{
			return "0";
		}
		return Math.Round(v, 9).ToString("R", Inv);
	}
}

/// <summary>Cuts a request into tokens. Numbers are read with the separators of both languages; the language only decides how an ambiguous notation is read first.</summary>
public static class Tokenizer
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly string[] Elisions = { "l", "d", "n", "j", "m", "t", "s", "c", "qu", "jusqu", "lorsqu", "puisqu" };

	public static List<Tok> Tokenize(string text, Lang lang)
	{
		string s = TextTools.Prepare(text);
		List<Tok> list = new List<Tok>();
		int i = 0;
		while (i < s.Length)
		{
			char c = s[i];
			if (c == ' ')
			{
				i++;
				continue;
			}
			if (char.IsDigit(c))
			{
				Tok t = ReadNumberLike(s, i, lang);
				t.Index = list.Count;
				list.Add(t);
				i = t.End;
				continue;
			}
			if (char.IsLetter(c))
			{
				int j = i;
				while (j < s.Length && (char.IsLetter(s[j]) || char.IsDigit(s[j]) || (s[j] == '\'' && j + 1 < s.Length && char.IsLetter(s[j + 1]) && j > i)))
				{
					j++;
				}
				string w = s.Substring(i, j - i);
				// "1m80", "2m10": metres and centimetres written together (F-07): the word "m80" after a glued number is "m" then 80; "1m8" and "2m1" are "m" then 8 / 1 (tenths of a metre, QC-1 N-11; only after 1 or 2, so "50m2" and "5m2" stay areas)
				if ((w.Length == 3 && char.IsDigit(w[2]) || w.Length == 2) && (w[0] == 'm' || w[0] == 'M') && char.IsDigit(w[1]) && list.Count > 0 && list[list.Count - 1].Kind == TokKind.Number && list[list.Count - 1].End == i && list[list.Count - 1].Num.Value < 100.0 && !list[list.Count - 1].Num.HasDecimals
					&& (w.Length == 3 || list[list.Count - 1].Num.Value >= 1.0 && list[list.Count - 1].Num.Value <= 2.0))
				{
					AddWord(list, s, i, i + 1, false, false);
					Tok cm = Plain(s, i + 1, j);
					cm.Index = list.Count;
					list.Add(cm);
					i = j;
					continue;
				}
				int apos = w.IndexOf('\'');
				if (apos > 0 && Array.IndexOf(Elisions, TextTools.Fold(w.Substring(0, apos))) >= 0)
				{
					AddWord(list, s, i, i + apos, false, true);
					AddWord(list, s, i + apos + 1, j, false, false);
				}
				else
				{
					AddWord(list, s, i, j, false, false);
				}
				i = j;
				// words glued by hyphens: rends-le, vingt-cinq
				while (i + 1 < s.Length && s[i] == '-' && char.IsLetter(s[i + 1]) && i > 0 && char.IsLetter(s[i - 1]))
				{
					int k = i + 1;
					while (k < s.Length && (char.IsLetter(s[k]) || char.IsDigit(s[k])))
					{
						k++;
					}
					AddWord(list, s, i + 1, k, true, false);
					i = k;
				}
				continue;
			}
			Tok sym = new Tok { Kind = TokKind.Symbol, Raw = c.ToString(), Low = c.ToString(), Fold = c.ToString(), Start = i, End = i + 1, Index = list.Count };
			list.Add(sym);
			i++;
		}
		return list;
	}

	private static void AddWord(List<Tok> list, string s, int start, int end, bool joined, bool elided)
	{
		string raw = s.Substring(start, end - start);
		list.Add(new Tok { Kind = TokKind.Word, Raw = raw, Low = raw.ToLowerInvariant(), Fold = TextTools.Fold(raw), Start = start, End = end, Index = list.Count, Joined = joined, Elided = elided });
	}

	private static readonly Regex IsoDate = new Regex(@"\G(\d{4})-(\d{1,2})-(\d{1,2})(?!\d)", RegexOptions.CultureInvariant);

	private static readonly Regex SlashDate = new Regex(@"\G(\d{1,2})[/.](\d{1,2})[/.](\d{4}|\d{2})(?![\d])", RegexOptions.CultureInvariant);

	private static readonly Regex ClockColon = new Regex(@"\G(\d{1,2}):(\d{2})(?::\d{2})?(?![\d])", RegexOptions.CultureInvariant);

	private static readonly Regex ClockH = new Regex(@"\G(\d{1,2})\s?[hH]\s?(\d{2})?(?![A-Za-z0-9])", RegexOptions.CultureInvariant);

	private static Tok ReadNumberLike(string s, int i, Lang lang)
	{
		Match m = IsoDate.Match(s, i);
		if (m.Success)
		{
			int y = int.Parse(m.Groups[1].Value, Inv), mo = int.Parse(m.Groups[2].Value, Inv), d = int.Parse(m.Groups[3].Value, Inv);
			Tok t = new Tok { Kind = TokKind.Date, Raw = m.Value, Low = m.Value, Fold = m.Value, Start = i, End = i + m.Length };
			if (!Valid(y, mo, d))
			{
				t.Kind = TokKind.Number;
				t.Num = new NumberValue { Value = y };
				t.End = i + m.Groups[1].Length;
				t.Raw = m.Groups[1].Value;
				t.Low = t.Fold = t.Raw;
				return t;
			}
			t.DateValue = new DateTime(y, mo, d);
			return t;
		}
		m = SlashDate.Match(s, i);
		if (m.Success)
		{
			int a = int.Parse(m.Groups[1].Value, Inv), b = int.Parse(m.Groups[2].Value, Inv), y = int.Parse(m.Groups[3].Value, Inv);
			if (y < 100)
			{
				y += 2000;
			}
			Tok t = new Tok { Kind = TokKind.Date, Raw = m.Value, Low = m.Value, Fold = m.Value, Start = i, End = i + m.Length };
			bool dayFirstOk = Valid(y, b, a);
			bool monthFirstOk = Valid(y, a, b);
			if (dayFirstOk && monthFirstOk && a != b)
			{
				t.DateValue = lang == Lang.Fr ? new DateTime(y, b, a) : new DateTime(y, a, b);
				t.DateAlternative = lang == Lang.Fr ? new DateTime(y, a, b) : new DateTime(y, b, a);
				t.DateMonthFirstAmbiguous = lang == Lang.En;
				if (lang == Lang.Fr)
				{
					// the day-first order is the written habit of French; no question
					t.DateAlternative = default(DateTime);
				}
			}
			else if (dayFirstOk)
			{
				t.DateValue = new DateTime(y, b, a);
			}
			else if (monthFirstOk)
			{
				t.DateValue = new DateTime(y, a, b);
			}
			else
			{
				return ReadPlainNumber(s, i, lang);
			}
			return t;
		}
		m = ClockColon.Match(s, i);
		if (m.Success)
		{
			int h = int.Parse(m.Groups[1].Value, Inv), mi = int.Parse(m.Groups[2].Value, Inv);
			return new Tok { Kind = TokKind.Clock, Raw = m.Value, Low = m.Value, Fold = m.Value, Start = i, End = i + m.Length, ClockHour = h, ClockMinute = mi };
		}
		m = ClockH.Match(s, i);
		if (m.Success)
		{
			int h = int.Parse(m.Groups[1].Value, Inv);
			int mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, Inv) : -1;
			return new Tok { Kind = TokKind.Clock, Raw = m.Value, Low = m.Value.ToLowerInvariant(), Fold = m.Value.ToLowerInvariant(), Start = i, End = i + m.Length, ClockHour = h, ClockMinute = mi };
		}
		return ReadPlainNumber(s, i, lang);
	}

	private static bool Valid(int y, int mo, int d)
	{
		if (y < 1 || y > 9999 || mo < 1 || mo > 12 || d < 1)
		{
			return false;
		}
		return d <= DateTime.DaysInMonth(y, mo);
	}

	private static bool IsGroupSep(char c) => c == ',' || c == '.' || c == '\u00A0' || c == '\'' || c == ' ';

	private static bool ThreeDigitsAt(string s, int p)
	{
		return p + 3 <= s.Length && char.IsDigit(s[p]) && char.IsDigit(s[p + 1]) && char.IsDigit(s[p + 2]) && !(p + 3 < s.Length && char.IsDigit(s[p + 3]));
	}

	/// <summary>Reads 1,000 / 1 000 / 1.000 / 1,234,567.89 / 1.234,56 / 12,5 / 12.5 / 7. Ambiguity (1.500, and 1,500 in French) is reported, never guessed silently.</summary>
	public static Tok ReadPlainNumber(string s, int i, Lang lang)
	{
		int p = i;
		while (p < s.Length && char.IsDigit(s[p]))
		{
			p++;
		}
		int intDigits = p - i;
		NumberValue nv = new NumberValue();
		string firstGroup = s.Substring(i, intDigits);
		// grouped: 1-3 digits then (sep 3 digits)+
		if (intDigits <= 3 && p < s.Length && IsGroupSep(s[p]) && ThreeDigitsAtLoose(s, p + 1) && firstGroup[0] != '0')
		{
			char sep = s[p];
			int q = p;
			List<string> groups = new List<string> { firstGroup };
			while (q < s.Length && s[q] == sep && ThreeDigitsAtLoose(s, q + 1))
			{
				groups.Add(s.Substring(q + 1, 3));
				q += 4;
			}
			bool single = groups.Count == 2;
			// a decimal part after the groups: 1,234.56 or 1.234,56 or 1 234,56
			char dec = (sep == ',' || sep == '\'') ? '.' : ',';
			if (sep == '.')
			{
				dec = ',';
			}
			int endGroups = q;
			string decimals = "";
			if (q + 1 < s.Length && s[q] == dec && char.IsDigit(s[q + 1]))
			{
				int r = q + 1;
				while (r < s.Length && char.IsDigit(s[r]))
				{
					r++;
				}
				decimals = s.Substring(q + 1, r - q - 1);
				endGroups = r;
			}
			string intPart = string.Concat(groups);
			if (sep == ' ' && decimals.Length == 0 && !single && false)
			{
				return Plain(s, i, p);
			}
			// the two-group single-separator case with no decimals can mean a decimal fraction: 1,500 / 1.500
			if (single && decimals.Length == 0 && (sep == ',' || sep == '.'))
			{
				double thousands = double.Parse(intPart, Inv);
				double decimalReading = double.Parse(groups[0] + "." + groups[1], Inv);
				bool thousandsFirst = (sep == ',' && lang == Lang.En) || (sep == '.' && lang == Lang.Fr);
				nv.Value = thousandsFirst ? thousands : decimalReading;
				nv.Alternative = thousandsFirst ? double.NaN : double.NaN;
				if (!(sep == ',' && lang == Lang.En))
				{
					// 1.500 (either language) and 1,500 in French really can be read both ways
					nv.Alternative = thousandsFirst ? decimalReading : thousands;
				}
				nv.Grouped = thousandsFirst;
				nv.HasDecimals = !thousandsFirst;
				nv.DecimalDigits = thousandsFirst ? 0 : 3;
				return Make(s, i, endGroups, nv);
			}
			nv.Value = double.Parse(intPart + (decimals.Length > 0 ? "." + decimals : ""), Inv);
			nv.Grouped = true;
			nv.HasDecimals = decimals.Length > 0;
			nv.DecimalDigits = decimals.Length;
			return Make(s, i, endGroups, nv);
		}
		// plain decimal 12,5 / 12.5 / 0.500
		if (p + 1 < s.Length && (s[p] == '.' || s[p] == ',') && char.IsDigit(s[p + 1]))
		{
			int r = p + 1;
			while (r < s.Length && char.IsDigit(s[r]))
			{
				r++;
			}
			string dec = s.Substring(p + 1, r - p - 1);
			// "5.30" followed by more number-ish characters is left to the decimal reading; the time reader looks at Raw
			nv.Value = double.Parse(firstGroup + "." + dec, Inv);
			nv.HasDecimals = true;
			nv.DecimalDigits = dec.Length;
			return Make(s, i, r, nv);
		}
		return Plain(s, i, p);
	}

	private static bool ThreeDigitsAtLoose(string s, int p)
	{
		return ThreeDigitsAt(s, p);
	}

	private static Tok Plain(string s, int i, int p)
	{
		NumberValue nv = new NumberValue { Value = double.Parse(s.Substring(i, p - i), Inv) };
		return Make(s, i, p, nv);
	}

	private static Tok Make(string s, int i, int end, NumberValue nv)
	{
		string raw = s.Substring(i, end - i);
		return new Tok { Kind = TokKind.Number, Raw = raw, Low = raw, Fold = raw, Start = i, End = end, Num = nv };
	}
}
