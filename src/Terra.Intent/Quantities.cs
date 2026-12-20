using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Intent;

public enum UnitKind
{
	None,
	Length,
	Angle,
	Percent,
	/// <summary>A span of time that can be an age (years, months, days).</summary>
	Duration,
	/// <summary>Hours and minutes of a clock or a span (kept apart from ages).</summary>
	ShortTime,
	/// <summary>A plain count: 20 trees, a dozen people.</summary>
	Count,
	/// <summary>A surface: 300 m2, 300 square metres, 2 hectares (Si is square metres).</summary>
	Area
}

/// <summary>A number with its unit, converted to SI: metres, degrees, percent as written, years, seconds.</summary>
public sealed class Quantity
{
	public double Value;

	/// <summary>The number as written.</summary>
	public string Text = "";

	/// <summary>Value in metres, degrees, percent, years or seconds depending on Kind.</summary>
	public double Si;

	public UnitKind Kind;

	public string UnitText = "";

	/// <summary>Index of the first and last token of the number and its unit.</summary>
	public int First;

	public int Last;

	public NumberValue Num;

	/// <summary>The number was spelled out (twenty, vingt-cinq).</summary>
	public bool Spelled;

	/// <summary>Set when the notation could be read two ways (1.500).</summary>
	public bool Ambiguous;

	public double AlternativeSi = double.NaN;

	/// <summary>Feet and inches (or metres and centimetres) written together.</summary>
	public bool Compound;

	/// <summary>The inch or foot sign was used (5'10").</summary>
	public bool PrimeUnits;

	/// <summary>A minus sign, "minus", "moins" or "negative" stood in front of the number: Value and Si carry the sign (F-04).</summary>
	public bool Negative;

	/// <summary>"20-30": the quantity is the middle of a range; the two ends are kept (F-15).</summary>
	public bool IsRange;

	public double RangeLow = double.NaN;

	public double RangeHigh = double.NaN;

	/// <summary>"half a dozen", "une demi-douzaine": spelled out as a phrase, value 6.</summary>
	public bool IsHalfDozen;

	/// <summary>"une vingtaine", "a couple dozen": a round figure for "about this many", read as that number with an assumption that says so (QC-1 N-10).</summary>
	public bool Approximate;

	/// <summary>"dozens of", "des centaines de": no number at all; the layer asks how many (QC-1 N-10).</summary>
	public bool Vague;

	public bool IsInteger => Math.Abs(Value - Math.Round(Value)) < 1e-9;

	public override string ToString() => Value.ToString("R", CultureInfo.InvariantCulture) + " " + UnitText;
}

/// <summary>Numbers written as words in English and French (up to 999 999).</summary>
public static class NumberWords
{
	private static readonly Dictionary<string, int> Small = new Dictionary<string, int>
	{
		{ "zero", 0 }, { "one", 1 }, { "two", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 }, { "six", 6 }, { "seven", 7 }, { "eight", 8 }, { "nine", 9 }, { "ten", 10 }, { "eleven", 11 }, { "twelve", 12 }, { "thirteen", 13 },
		{ "fourteen", 14 }, { "fifteen", 15 }, { "sixteen", 16 }, { "seventeen", 17 }, { "eighteen", 18 }, { "nineteen", 19 },
		{ "un", 1 }, { "une", 1 }, { "deux", 2 }, { "trois", 3 }, { "quatre", 4 }, { "cinq", 5 }, { "sept", 7 }, { "huit", 8 }, { "neuf", 9 }, { "dix", 10 }, { "onze", 11 }, { "douze", 12 }, { "treize", 13 }, { "quatorze", 14 },
		{ "quinze", 15 }, { "seize", 16 }
	};

	private static readonly Dictionary<string, int> Tens = new Dictionary<string, int>
	{
		{ "twenty", 20 }, { "thirty", 30 }, { "forty", 40 }, { "fifty", 50 }, { "sixty", 60 }, { "seventy", 70 }, { "eighty", 80 }, { "ninety", 90 },
		{ "vingt", 20 }, { "vingts", 20 }, { "trente", 30 }, { "quarante", 40 }, { "cinquante", 50 }, { "soixante", 60 }
	};

	public static bool IsNumberWord(string fold)
	{
		return Small.ContainsKey(fold) || Tens.ContainsKey(fold) || fold == "hundred" || fold == "thousand" || fold == "cent" || fold == "cents" || fold == "mille" || fold == "dozen" || fold == "douzaine" || fold == "dizaine"
			|| Plural.ContainsKey(fold) || Aine.ContainsKey(fold);
	}

	/// <summary>"dozens", "douzaines", "centaines": the plural collectives. After a number they multiply ("deux douzaines" = 24); alone they name no number.</summary>
	private static readonly Dictionary<string, int> Plural = new Dictionary<string, int>
	{
		{ "dozens", 12 }, { "douzaines", 12 }, { "dizaines", 10 }, { "hundreds", 100 }, { "centaines", 100 }, { "thousands", 1000 }, { "milliers", 1000 }
	};

	/// <summary>"une vingtaine": a round figure meaning "about so many".</summary>
	private static readonly Dictionary<string, int> Aine = new Dictionary<string, int>
	{
		{ "huitaine", 8 }, { "quinzaine", 15 }, { "vingtaine", 20 }, { "trentaine", 30 }, { "quarantaine", 40 }, { "cinquantaine", 50 }, { "soixantaine", 60 }, { "centaine", 100 }
	};

	/// <summary>12 for dozen(s) / douzaine(s), 10 for dizaine(s); 0 otherwise.</summary>
	public static int GroupSize(string fold)
	{
		switch (fold)
		{
		case "dozen":
		case "dozens":
		case "douzaine":
		case "douzaines":
			return 12;
		case "dizaine":
		case "dizaines":
			return 10;
		default:
			return 0;
		}
	}

	private static bool IsCollective(string f)
	{
		return f == "dozen" || f == "dozens" || f == "hundred" || f == "hundreds" || f == "douzaine" || f == "douzaines" || f == "centaine" || f == "centaines";
	}

	private static int CollectiveBase(string f)
	{
		return (f == "dozen" || f == "dozens" || f == "douzaine" || f == "douzaines") ? 12 : 100;
	}

	/// <summary>Does a number (or a number-like phrase) start at this token? Used by the quantity finder.</summary>
	public static bool StartsNumber(IList<Tok> toks, int at)
	{
		if (at >= toks.Count || toks[at].Kind != TokKind.Word)
		{
			return false;
		}
		string f = toks[at].Fold;
		if (IsNumberWord(f) || (f == "a" && at + 1 < toks.Count && (toks[at + 1].Fold == "dozen" || toks[at + 1].Fold == "hundred")))
		{
			return true;
		}
		return (f == "couple" || f == "few" || f == "several" || f == "quelques" || f == "plusieurs") && CollectiveAfter(toks, at) > 0 || f == "tens" && at + 1 < toks.Count && toks[at + 1].Fold == "of";
	}

	/// <summary>Index of the collective word after "couple (of)", "few", "several", "des" ..., or -1.</summary>
	private static int CollectiveAfter(IList<Tok> toks, int at)
	{
		int j = at + 1;
		if (j < toks.Count && (toks[j].Fold == "of" || toks[j].Fold == "de") && toks[at].Fold == "couple")
		{
			j++;
		}
		return j < toks.Count && toks[j].Kind == TokKind.Word && IsCollective(toks[j].Fold) ? j : -1;
	}

	/// <summary>Reads a spelled number at the token, returning its value and the number of tokens used. "un/une/one" count only when allowArticle is set (they are also the article).</summary>
	public static bool TryRead(IList<Tok> toks, int at, bool allowArticle, out double value, out int length)
	{
		return TryReadEx(toks, at, allowArticle, out value, out length, out bool _, out bool _);
	}

	/// <summary>As <see cref="TryRead"/>; also says whether the number is a round figure ("une vingtaine": approximate) or no number at all ("dozens of": vague, the value is only the size of one group).</summary>
	public static bool TryReadEx(IList<Tok> toks, int at, bool allowArticle, out double value, out int length, out bool approximate, out bool vague)
	{
		value = 0;
		length = 0;
		approximate = false;
		vague = false;
		if (at >= toks.Count || toks[at].Kind != TokKind.Word)
		{
			return false;
		}
		int i = at;
		string first = toks[at].Fold;
		if (Plural.TryGetValue(first, out int groupSize) || (first == "tens" && at + 1 < toks.Count && toks[at + 1].Fold == "of"))
		{
			// "dozens of people", "des centaines de": no number was given
			value = first == "tens" ? 10 : groupSize;
			length = 1;
			vague = true;
			return true;
		}
		if (first == "few" || first == "several" || first == "quelques" || first == "plusieurs")
		{
			int k = CollectiveAfter(toks, at);
			if (k < 0)
			{
				return false;
			}
			value = 3 * CollectiveBase(toks[k].Fold);
			length = k - at + 1;
			vague = true;
			return true;
		}
		if (first == "couple")
		{
			int k = CollectiveAfter(toks, at);
			if (k < 0)
			{
				return false;
			}
			value = 2 * CollectiveBase(toks[k].Fold);
			length = k - at + 1;
			approximate = true;
			return true;
		}
		if (first == "a" && at + 1 < toks.Count && (toks[at + 1].Fold == "dozen" || toks[at + 1].Fold == "hundred" || toks[at + 1].Fold == "thousand"))
		{
			i = at + 1;
		}
		else if (!IsNumberWord(first))
		{
			return false;
		}
		if ((first == "un" || first == "une" || first == "one") && !allowArticle)
		{
			bool bigNext = at + 1 < toks.Count && (toks[at + 1].Fold == "cent" || toks[at + 1].Fold == "mille" || toks[at + 1].Fold == "douzaine" || toks[at + 1].Fold == "dizaine" || toks[at + 1].Fold == "hundred" || toks[at + 1].Fold == "thousand" || toks[at + 1].Fold == "dozen" || Aine.ContainsKey(toks[at + 1].Fold));
			if (!bigNext)
			{
				return false;
			}
		}
		long total = 0, cur = 0;
		int lastUsed = at - 1;
		bool any = false;
		for (; i < toks.Count; i++)
		{
			Tok t = toks[i];
			if (t.Kind != TokKind.Word)
			{
				break;
			}
			string w = t.Fold;
			if ((w == "and" || w == "et") && any && i + 1 < toks.Count && toks[i + 1].Kind == TokKind.Word && IsNumberWord(toks[i + 1].Fold) && toks[i + 1].Fold != "dozen")
			{
				continue;
			}
			long low = cur % 100;
			if (Small.TryGetValue(w, out int sv))
			{
				if (w == "zero" && any)
				{
					break;
				}
				bool ok = low == 0 || (low >= 20 && low % 10 == 0 && sv < 10) || ((low == 60 || low == 80) && sv >= 10 && sv < 20);
				if (!ok)
				{
					break;
				}
				if ((w == "quatre") && i + 1 < toks.Count && (toks[i + 1].Fold == "vingt" || toks[i + 1].Fold == "vingts") && low == 0)
				{
					cur += 80;
					i++;
					lastUsed = i;
					any = true;
					continue;
				}
				cur += sv;
				lastUsed = i;
				any = true;
				continue;
			}
			if (Tens.TryGetValue(w, out int tv))
			{
				if (low != 0)
				{
					break;
				}
				cur += tv;
				lastUsed = i;
				any = true;
				continue;
			}
			if (w == "hundred" || w == "cent" || w == "cents")
			{
				long hundreds = cur % 1000;
				if (hundreds >= 10)
				{
					break;
				}
				cur = cur - hundreds + (hundreds == 0 ? 1 : hundreds) * 100;
				lastUsed = i;
				any = true;
				continue;
			}
			if (w == "thousand" || w == "mille")
			{
				if (total != 0)
				{
					break;
				}
				total = (cur == 0 ? 1 : cur) * 1000;
				cur = 0;
				lastUsed = i;
				any = true;
				continue;
			}
			if (w == "dozen" || w == "douzaine")
			{
				cur = (cur == 0 ? 1 : cur) * 12;
				lastUsed = i;
				any = true;
				continue;
			}
			if (w == "dizaine" || w == "dizaines")
			{
				cur = (cur == 0 ? 1 : cur) * 10;
				lastUsed = i;
				any = true;
				continue;
			}
			if ((w == "dozens" || w == "douzaines") && any)
			{
				cur *= 12;
				lastUsed = i;
				continue;
			}
			if ((w == "hundreds" || w == "centaines") && any && cur > 0 && cur < 10)
			{
				cur *= 100;
				lastUsed = i;
				continue;
			}
			if (Aine.TryGetValue(w, out int av))
			{
				cur = (cur == 0 ? 1 : cur) * av;
				approximate = true;
				lastUsed = i;
				any = true;
				continue;
			}
			break;
		}
		if (!any)
		{
			return false;
		}
		value = total + cur;
		length = lastUsed - at + 1;
		return length > 0;
	}
}

/// <summary>Units of length, angle, percent and time in English and French, with exact factors.</summary>
public static class UnitTable
{
	public const double MetresPerFoot = 0.3048;

	public const double MetresPerInch = 0.0254;

	public const double MetresPerYard = 0.9144;

	private sealed class U
	{
		public UnitKind Kind;

		public double Factor;

		public string Name;
	}

	private static readonly Dictionary<string, U> Units = Build();

	private static Dictionary<string, U> Build()
	{
		Dictionary<string, U> d = new Dictionary<string, U>(StringComparer.Ordinal);
		void Add(UnitKind k, double f, string name, params string[] words)
		{
			foreach (string w in words)
			{
				d[w] = new U { Kind = k, Factor = f, Name = name };
			}
		}
		Add(UnitKind.Length, 1.0, "m", "m", "metre", "metres", "meter", "meters", "metrique");
		Add(UnitKind.Length, 0.01, "cm", "cm", "centimetre", "centimetres", "centimeter", "centimeters");
		Add(UnitKind.Length, 0.001, "mm", "mm", "millimetre", "millimetres", "millimeter", "millimeters");
		Add(UnitKind.Length, 1000.0, "km", "km", "kilometre", "kilometres", "kilometer", "kilometers");
		Add(UnitKind.Length, MetresPerFoot, "ft", "ft", "foot", "feet", "pied", "pieds");
		Add(UnitKind.Length, MetresPerInch, "in", "in", "inch", "inches", "pouce", "pouces");
		Add(UnitKind.Length, MetresPerYard, "yd", "yd", "yds", "yard", "yards");
		Add(UnitKind.Angle, 1.0, "deg", "deg", "degs", "degree", "degrees", "degre", "degres");
		Add(UnitKind.Angle, 180.0 / Math.PI, "rad", "rad", "radian", "radians");
		Add(UnitKind.Percent, 1.0, "%", "percent", "pourcent", "pourcents", "pct");
		Add(UnitKind.Duration, 1.0, "years", "year", "years", "yr", "yrs", "an", "ans", "annee", "annees", "yo");
		Add(UnitKind.Duration, 1.0 / 12.0, "months", "month", "months", "mois");
		Add(UnitKind.Duration, 1.0 / 52.1775, "weeks", "week", "weeks", "semaine", "semaines");
		Add(UnitKind.Duration, 1.0 / 365.25, "days", "day", "days", "jour", "jours");
		Add(UnitKind.ShortTime, 3600.0, "hours", "hour", "hours", "heure", "heures", "hr", "hrs");
		Add(UnitKind.ShortTime, 60.0, "min", "minute", "minutes", "min", "mn");
		return d;
	}

	public static bool IsUnitWord(string fold) => Units.ContainsKey(fold);

	/// <summary>The French word for a unit name the finder uses (years, months, deg ...); the symbols (m, cm, %) are the same in both languages.</summary>
	public static string LocalName(string name)
	{
		switch (name)
		{
		case "years":
			return "ans";
		case "months":
			return "mois";
		case "weeks":
			return "semaines";
		case "days":
			return "jours";
		case "hours":
			return "heures";
		case "deg":
			return "degrés";
		case "ft":
			return "pieds";
		case "in":
			return "pouces";
		case "yd":
			return "yards";
		default:
			return name;
		}
	}

	public static bool TryUnit(string fold, out UnitKind kind, out double factor, out string name)
	{
		if (Units.TryGetValue(fold, out U u))
		{
			kind = u.Kind;
			factor = u.Factor;
			name = u.Name;
			return true;
		}
		kind = UnitKind.None;
		factor = 1;
		name = "";
		return false;
	}
}

/// <summary>Finds every quantity in the tokens: digits or spelled numbers, with units, compound lengths (5 ft 10 in, 6'2", 1 m 80) and percentages.</summary>
public static class QuantityFinder
{
	private static readonly string[] NegativeWords = { "minus", "negative", "negatif", "negative", "moins" };

	/// <summary>
	/// Is the number that starts at token <paramref name="i"/> written with a sign?  Returns the index of the first token of the sign
	/// (the hyphen or the word) or -1.  A hyphen glued to the number and NOT glued to a number or a word before it is a minus sign
	/// ("rotate it -30 degrees", "(-5 m)"); "20-30" and "30-degree" are not.
	/// </summary>
	private static int SignAt(IList<Tok> toks, int i)
	{
		if (i < 1)
		{
			return -1;
		}
		Tok sign = toks[i - 1];
		if (sign.Kind == TokKind.Symbol && sign.Raw == "-" && sign.End == toks[i].Start)
		{
			if (i - 2 >= 0 && toks[i - 2].End == sign.Start && (toks[i - 2].Kind == TokKind.Number || toks[i - 2].Kind == TokKind.Word || toks[i - 2].Kind == TokKind.Clock))
			{
				return -1;
			}
			return i - 1;
		}
		if (sign.Kind == TokKind.Word && Array.IndexOf(NegativeWords, sign.Fold) >= 0)
		{
			if (sign.Fold == "moins")
			{
				// "au moins 3 arbres" (at least), "deux fois moins", "pas moins de", "de moins": comparatives, not a sign
				string before = i - 2 >= 0 ? toks[i - 2].Fold : "";
				if (before == "au" || before == "fois" || before == "pas" || before == "plus" || before == "ou" || before == "tout" || before == "le" || before == "la")
				{
					return -1;
				}
				if (i + 1 < toks.Count && (toks[i + 1].Fold == "de" || toks[i + 1].Fold == "d"))
				{
					return -1;
				}
			}
			return i - 1;
		}
		return -1;
	}

	public static List<Quantity> Find(IList<Tok> toks)
	{
		List<Quantity> result = new List<Quantity>();
		int i = 0;
		while (i < toks.Count)
		{
			Tok t = toks[i];
			Quantity q = null;
			int next = i + 1;
			if (t.Kind == TokKind.Number)
			{
				q = new Quantity { Value = t.Num.Value, Si = t.Num.Value, Num = t.Num, First = i, Last = i, Ambiguous = t.Num.Ambiguous, Text = t.Raw };
				if (t.Num.Ambiguous)
				{
					q.AlternativeSi = t.Num.Alternative;
				}
				else if (i + 1 < toks.Count && toks[i + 1].Kind == TokKind.Word && NumberWords.GroupSize(toks[i + 1].Fold) is int group && group > 1 && group <= 12)
				{
					// "2 dozen", "1.5 dozen", "3 dizaines": a number in front of a group of 12 or 10
					q.Value *= group;
					q.Si = q.Value;
					q.Num = new NumberValue { Value = q.Value, HasDecimals = false };
					q.Last = i + 1;
					q.Spelled = true;
					q.Text += " " + toks[i + 1].Raw;
					next = i + 2;
				}
			}
			else if (t.Kind == TokKind.Word && (t.Fold == "half" && i + 2 < toks.Count && toks[i + 1].Fold == "a" && toks[i + 2].Fold == "dozen" || t.Fold == "half" && i + 1 < toks.Count && toks[i + 1].Fold == "dozen" || t.Fold == "demi" && i + 1 < toks.Count && toks[i + 1].Fold == "douzaine"))
			{
				// "half a dozen" is 6, not 12 (F-14); "une demi-douzaine" too
				int len = (t.Fold == "half" && toks[i + 1].Fold == "a") ? 3 : 2;
				int first = i;
				if (t.Fold == "demi" && i > 0 && (toks[i - 1].Fold == "une" || toks[i - 1].Fold == "un"))
				{
					first = i - 1;
				}
				q = new Quantity { Value = 6, Si = 6, First = first, Last = i + len - 1, Spelled = true, IsHalfDozen = true, Num = new NumberValue { Value = 6 }, Text = string.Join(" ", toks.Skip(first).Take(i + len - first).Select(x => x.Raw)) };
				next = i + len;
			}
			else if (NumberWords.StartsNumber(toks, i))
			{
				bool unitNext = false;
				if (NumberWords.TryRead(toks, i, true, out double v0, out int len0))
				{
					unitNext = i + len0 < toks.Count && toks[i + len0].Kind == TokKind.Word && UnitTable.IsUnitWord(toks[i + len0].Fold);
				}
				if (NumberWords.TryReadEx(toks, i, unitNext, out double v, out int len, out bool approx, out bool vague))
				{
					q = new Quantity { Value = v, Si = v, First = i, Last = i + len - 1, Spelled = true, Approximate = approx, Vague = vague, Num = new NumberValue { Value = v }, Text = string.Join(" ", toks.Skip(i).Take(len).Select(x => x.Raw)) };
					next = i + len;
				}
			}
			if (q == null)
			{
				i++;
				continue;
			}
			int signAt = SignAt(toks, q.First);
			if (signAt >= 0 && !q.IsHalfDozen)
			{
				q.Negative = true;
				q.Value = -q.Value;
				q.Si = -q.Si;
				if (!double.IsNaN(q.AlternativeSi))
				{
					q.AlternativeSi = -q.AlternativeSi;
				}
				if (q.Num != null)
				{
					q.Num = new NumberValue { Value = -q.Num.Value, Alternative = double.IsNaN(q.Num.Alternative) ? double.NaN : -q.Num.Alternative, HasDecimals = q.Num.HasDecimals, Grouped = q.Num.Grouped, DecimalDigits = q.Num.DecimalDigits };
				}
				q.Text = "-" + q.Text;
				q.First = signAt;
			}
			Attach(toks, q, ref next, result);
			// a range: "20-30 people", "2-3 m", "20 to 30 trees": the quantity is the middle, both ends are kept
			if (!q.Negative && q.Kind == UnitKind.None && !q.Ambiguous && next < toks.Count && IsRangeJoin(toks, next) && next + 1 < toks.Count && toks[next + 1].Kind == TokKind.Number && !toks[next + 1].Num.Ambiguous && q.First == q.Last)
			{
				int hiIdx = next + 1;
				double lo = q.Value;
				double hi = toks[hiIdx].Num.Value;
				Quantity high = new Quantity { Value = hi, Si = hi, Num = toks[hiIdx].Num, First = hiIdx, Last = hiIdx, Text = toks[hiIdx].Raw };
				int after = hiIdx + 1;
				Attach(toks, high, ref after, result);
				if (hi > lo)
				{
					double f = high.Value == 0 ? 1.0 : high.Si / high.Value;
					q = new Quantity
					{
						Value = (lo + hi) / 2.0,
						Si = (lo + hi) / 2.0 * f,
						First = q.First,
						Last = high.Last,
						Kind = high.Kind,
						UnitText = high.UnitText,
						IsRange = true,
						RangeLow = lo * f,
						RangeHigh = hi * f,
						Num = new NumberValue { Value = (lo + hi) / 2.0 },
						Text = q.Text + "-" + high.Text
					};
					next = after;
				}
			}
			result.Add(q);
			i = Math.Max(next, i + 1);
		}
		return result;
	}

	private static bool IsRangeJoin(IList<Tok> toks, int k)
	{
		Tok t = toks[k];
		if (t.Kind == TokKind.Symbol && t.Raw == "-" && k > 0 && k + 1 < toks.Count && toks[k - 1].End == t.Start && toks[k + 1].Start == t.End)
		{
			return true;
		}
		return false;
	}

	private static void Attach(IList<Tok> toks, Quantity q, ref int next, List<Quantity> result)
	{
		int k = q.Last + 1;
		if (k >= toks.Count)
		{
			q.Kind = UnitKind.None;
			next = k;
			return;
		}
		Tok u = toks[k];
		// "30-year-old", "3-metre": a hyphen glued to the number and to a unit word stands for a space
		if (u.IsSym("-") && k + 1 < toks.Count && u.Start == toks[k - 1].End && toks[k + 1].Start == u.End && toks[k + 1].Kind == TokKind.Word
			&& UnitTable.TryUnit(toks[k + 1].Fold, out UnitKind hk, out double hf, out string hn) && (hk == UnitKind.Duration || hk == UnitKind.Length))
		{
			k++;
			u = toks[k];
		}
		if (TryArea(toks, q, k, out int areaLast))
		{
			next = areaLast + 1;
			return;
		}
		if (u.Kind == TokKind.Symbol)
		{
			if (u.Raw == "%")
			{
				Set(q, UnitKind.Percent, 1.0, "%", k);
				next = k + 1;
				return;
			}
			if (u.Raw == "\u00B0")
			{
				Set(q, UnitKind.Angle, 1.0, "deg", k);
				next = k + 1;
				return;
			}
			if (u.Raw == "'")
			{
				Set(q, UnitKind.Length, UnitTable.MetresPerFoot, "ft", k);
				q.PrimeUnits = true;
				next = k + 1;
				// 6'2" or 6'2
				if (next < toks.Count && toks[next].Kind == TokKind.Number && toks[next].Num.Value < 12 && !toks[next].Num.Ambiguous)
				{
					q.Si += toks[next].Num.Value * UnitTable.MetresPerInch;
					q.Last = next;
					q.Compound = true;
					next++;
					if (next < toks.Count && toks[next].IsSym("\""))
					{
						q.Last = next;
						next++;
					}
				}
				return;
			}
			if (u.Raw == "\"")
			{
				Set(q, UnitKind.Length, UnitTable.MetresPerInch, "in", k);
				q.PrimeUnits = true;
				next = k + 1;
				return;
			}
			q.Kind = UnitKind.None;
			next = k;
			return;
		}
		if (u.Kind == TokKind.Word)
		{
			// two-word units: per cent / pour cent
			if ((u.Fold == "per" || u.Fold == "pour") && k + 1 < toks.Count && toks[k + 1].Fold == "cent")
			{
				Set(q, UnitKind.Percent, 1.0, "%", k + 1);
				next = k + 2;
				return;
			}
			if (u.Fold == "x" && false)
			{
				return;
			}
			if (UnitTable.TryUnit(u.Fold, out UnitKind kind, out double f, out string name))
			{
				// "in" before a number or a word is the preposition: only "5 in" followed by nothing numeric is the unit
				Set(q, kind, f, name, k);
				next = k + 1;
				// "years old", "ans"
				if (kind == UnitKind.Duration && next < toks.Count && (toks[next].Fold == "old" || toks[next].Fold == "of" && false))
				{
					q.Last = next;
					next++;
				}
				// compound lengths: 5 ft 10 in, 5 feet 10, 5 pieds 10 pouces, 1 m 80
				if (kind == UnitKind.Length && (name == "ft" || name == "m") && next < toks.Count && toks[next].Kind == TokKind.Number && !toks[next].Num.Ambiguous && toks[next].Num.Value >= 0 && toks[next].Num.Value < (name == "ft" ? 12 : 100) && !toks[next].Num.HasDecimals)
				{
					double add = toks[next].Num.Value;
					int after = next + 1;
					double smaller = name == "ft" ? UnitTable.MetresPerInch : 0.01;
					if (name == "m" && toks[next].Raw.Length == 1 && toks[next].Start == toks[next - 1].End)
					{
						// "1m8" is 1.80 m: one digit glued to the m is tenths of a metre
						smaller = 0.1;
					}
					bool ok = true;
					if (after < toks.Count && toks[after].Kind == TokKind.Word && UnitTable.TryUnit(toks[after].Fold, out UnitKind k2, out double f2, out string n2))
					{
						ok = k2 == UnitKind.Length && f2 < f && !(n2 == "m");
						if (ok)
						{
							smaller = f2;
							after++;
						}
					}
					else if (after < toks.Count && toks[after].IsSym("\""))
					{
						after++;
					}
					if (ok)
					{
						q.Si += add * smaller;
						q.Last = after - 1;
						q.Compound = true;
						next = after;
					}
				}
				return;
			}
		}
		q.Kind = UnitKind.None;
		next = k;
	}

	/// <summary>Surfaces: "300 m2", "300 m²", "300 sqm", "300 square metres", "300 sq ft", "300 mètres carrés", "2 hectares", "1 acre".</summary>
	private static bool TryArea(IList<Tok> toks, Quantity q, int k, out int last)
	{
		last = k;
		Tok u = toks[k];
		if (u.Kind == TokKind.Word)
		{
			string f = u.Fold;
			double factor = 0;
			switch (f)
			{
			case "m2":
			case "sqm":
			case "m2.":
				factor = 1.0;
				break;
			case "ft2":
			case "sqft":
				factor = UnitTable.MetresPerFoot * UnitTable.MetresPerFoot;
				break;
			case "ha":
			case "hectare":
			case "hectares":
				factor = 10000.0;
				break;
			case "acre":
			case "acres":
				factor = 4046.8564224;
				break;
			}
			if (factor > 0)
			{
				SetArea(q, factor, f, k);
				last = k;
				return true;
			}
			// "square metres", "sq m", "sq ft"
			if ((f == "square" || f == "sq") && k + 1 < toks.Count && toks[k + 1].Kind == TokKind.Word && UnitTable.TryUnit(toks[k + 1].Fold, out UnitKind sk, out double sf, out string sn) && sk == UnitKind.Length)
			{
				SetArea(q, sf * sf, "m2", k + 1);
				last = k + 1;
				return true;
			}
			// "mètres carrés", "m carrés", "pieds carrés"
			if (k + 1 < toks.Count && toks[k + 1].Kind == TokKind.Word && (toks[k + 1].Fold == "carre" || toks[k + 1].Fold == "carres" || toks[k + 1].Fold == "carree" || toks[k + 1].Fold == "carrees") && UnitTable.TryUnit(f, out UnitKind ck, out double cf, out string cn) && ck == UnitKind.Length)
			{
				SetArea(q, cf * cf, "m2", k + 1);
				last = k + 1;
				return true;
			}
			// "m²" and "m^2": the unit followed by the exponent
			if (UnitTable.TryUnit(f, out UnitKind uk, out double uf, out string un) && uk == UnitKind.Length && k + 1 < toks.Count && toks[k + 1].Start == u.End)
			{
				Tok e = toks[k + 1];
				if (e.Kind == TokKind.Symbol && e.Raw == "\u00B2")
				{
					SetArea(q, uf * uf, "m2", k + 1);
					last = k + 1;
					return true;
				}
				if (e.IsSym("^") && k + 2 < toks.Count && toks[k + 2].Kind == TokKind.Number && toks[k + 2].Num.Value == 2.0)
				{
					SetArea(q, uf * uf, "m2", k + 2);
					last = k + 2;
					return true;
				}
			}
		}
		return false;
	}

	private static void SetArea(Quantity q, double factor, string name, int lastTok)
	{
		q.Kind = UnitKind.Area;
		q.UnitText = name;
		q.Si = q.Value * factor;
		q.Last = lastTok;
	}

	private static void Set(Quantity q, UnitKind kind, double factor, string name, int lastTok)
	{
		q.Kind = kind;
		q.UnitText = name;
		q.Si = q.Value * factor;
		if (!double.IsNaN(q.AlternativeSi))
		{
			q.AlternativeSi *= factor;
		}
		q.Last = lastTok;
	}
}
