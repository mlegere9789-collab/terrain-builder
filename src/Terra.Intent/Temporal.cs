using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Sun;

namespace Terra.Intent;

/// <summary>A time of day found in a request. Minutes is -1 when the reading is not usable yet.</summary>
public sealed class ClockReading
{
	public int Minutes = -1;

	/// <summary>The hour is 1 to 12 and nothing says morning or evening: ask.</summary>
	public bool NeedsMeridiem;

	/// <summary>The clock text was impossible (25:70).</summary>
	public bool Impossible;

	/// <summary>"24:00" is the end of the day: 00:00 of the NEXT day (F-15).</summary>
	public bool NextDay;

	public int First;

	public int Last;

	/// <summary>For a request that needs the meridiem: the hour on the 12 hour clock and the minute.</summary>
	public int Hour12;

	public int Minute;

	public string Text => Minutes < 0 ? "" : (Minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (Minutes % 60).ToString("00", CultureInfo.InvariantCulture);
}

/// <summary>A calendar date or a solar event named in a request.</summary>
public sealed class DateReading
{
	public DateTime Date;

	public bool HasDate;

	public bool YearGiven;

	/// <summary>Written 03/04/2026 in English: the day and month cannot be told apart.</summary>
	public bool Ambiguous;

	public DateTime Alternative;

	public int First;

	public int Last;

	/// <summary>Set for "the summer solstice": needs the hemisphere to become a date.</summary>
	public bool SeasonalEvent;

	public bool Solstice;

	/// <summary>"summer", "winter", "spring", "autumn", or "" when the month named the event (March equinox).</summary>
	public string Season = "";

	public SolarTerm? Term;

	public bool Relative;
}

public static class Temporal
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly Dictionary<string, int> Months = new Dictionary<string, int>(StringComparer.Ordinal)
	{
		{ "january", 1 }, { "february", 2 }, { "march", 3 }, { "april", 4 }, { "may", 5 }, { "june", 6 }, { "july", 7 }, { "august", 8 }, { "september", 9 }, { "october", 10 }, { "november", 11 }, { "december", 12 },
		{ "janvier", 1 }, { "fevrier", 2 }, { "mars", 3 }, { "avril", 4 }, { "mai", 5 }, { "juin", 6 }, { "juillet", 7 }, { "aout", 8 }, { "septembre", 9 }, { "octobre", 10 }, { "novembre", 11 }, { "decembre", 12 }
	};

	private static readonly Dictionary<string, int> MonthAbbreviations = new Dictionary<string, int>(StringComparer.Ordinal)
	{
		{ "jan", 1 }, { "janv", 1 }, { "feb", 2 }, { "fev", 2 }, { "fevr", 2 }, { "mar", 3 }, { "apr", 4 }, { "avr", 4 }, { "jun", 6 }, { "jul", 7 }, { "juil", 7 }, { "aug", 8 }, { "sep", 9 }, { "sept", 9 }, { "oct", 10 }, { "nov", 11 }, { "dec", 12 }
	};

	public static bool IsMonthWord(string fold) => Months.ContainsKey(fold) || MonthAbbreviations.ContainsKey(fold);

	public static int MonthOf(string fold)
	{
		if (Months.TryGetValue(fold, out int m))
		{
			return m;
		}
		return MonthAbbreviations.TryGetValue(fold, out m) ? m : 0;
	}

	private static string F(IList<Tok> t, int i) => i >= 0 && i < t.Count ? t[i].Fold : "";

	private static bool IsInt(Tok t, int lo, int hi) => t.Kind == TokKind.Number && !t.Num.HasDecimals && !t.Num.Ambiguous && t.Num.Value >= lo && t.Num.Value <= hi;

	private static readonly HashSet<string> Morning = new HashSet<string>(StringComparer.Ordinal) { "morning", "matin" };

	private static readonly HashSet<string> Afternoon = new HashSet<string>(StringComparer.Ordinal) { "afternoon", "apres" };

	private static readonly HashSet<string> Evening = new HashSet<string>(StringComparer.Ordinal) { "evening", "soir", "soiree" };

	private static readonly HashSet<string> Night = new HashSet<string>(StringComparer.Ordinal) { "night", "nuit" };

	/// <summary>0 none, 1 am, 2 pm, 3 night (decided by the hour). Reads the words after the time and returns how many tokens they use.</summary>
	private static int Meridiem(IList<Tok> toks, int at, out int used)
	{
		used = 0;
		if (at >= toks.Count)
		{
			return 0;
		}
		string w = F(toks, at);
		if (w == "am" || w == "a" && F(toks, at + 1) == "m")
		{
			used = w == "am" ? 1 : 2;
			return 1;
		}
		if (w == "pm" || w == "p" && F(toks, at + 1) == "m")
		{
			used = w == "pm" ? 1 : 2;
			return 2;
		}
		int k = at;
		if (w == "in" || w == "du" || w == "de" || w == "au" || w == "le" || w == "dans" || w == "this" || w == "ce")
		{
			k++;
			if (F(toks, k) == "the" || F(toks, k) == "la" || F(toks, k) == "l" || F(toks, k) == "le")
			{
				k++;
			}
			string m = F(toks, k);
			if (Morning.Contains(m))
			{
				used = k + 1 - at;
				return 1;
			}
			if (Afternoon.Contains(m))
			{
				used = k + 1 - at;
				if (m == "apres" && F(toks, k + 1) == "midi")
				{
					used++;
				}
				return 2;
			}
			if (Evening.Contains(m))
			{
				used = k + 1 - at;
				return 2;
			}
			if (Night.Contains(m))
			{
				used = k + 1 - at;
				return 3;
			}
		}
		if (w == "at" && Night.Contains(F(toks, at + 1)))
		{
			used = 2;
			return 3;
		}
		return 0;
	}

	private static int To24(int hour12, int mer)
	{
		if (mer == 1)
		{
			return hour12 == 12 ? 0 : hour12;
		}
		if (mer == 2)
		{
			return hour12 < 12 ? hour12 + 12 : hour12;
		}
		if (mer == 3)
		{
			return hour12 >= 6 && hour12 < 12 ? hour12 + 12 : (hour12 == 12 ? 0 : hour12);
		}
		return hour12;
	}

	private static ClockReading Make(int hour, int minute, int mer, int first, int last)
	{
		ClockReading c = new ClockReading { First = first, Last = last, Minute = minute, Hour12 = hour };
		if (hour < 0 || hour > 24 || minute < 0 || minute > 59 || (hour == 24 && minute != 0))
		{
			c.Impossible = true;
			return c;
		}
		if (mer != 0)
		{
			if (hour < 1 || hour > 12)
			{
				if (hour == 0 || hour > 12)
				{
					// 17 pm: the 24 hour reading wins when it is not contradicted
					c.Minutes = (hour % 24) * 60 + minute;
					return c;
				}
			}
			c.Minutes = To24(hour, mer) * 60 + minute;
			return c;
		}
		if (hour == 0 || hour >= 13)
		{
			c.Minutes = (hour % 24) * 60 + minute;
			c.NextDay = hour == 24;
			return c;
		}
		c.NeedsMeridiem = true;
		return c;
	}

	/// <summary>All the times of day in the request, left to right.</summary>
	public static List<ClockReading> FindClocks(IList<Tok> toks, Lang lang)
	{
		List<ClockReading> list = new List<ClockReading>();
		bool[] used = new bool[toks.Count];
		for (int i = 0; i < toks.Count; i++)
		{
			if (used[i])
			{
				continue;
			}
			Tok t = toks[i];
			string w = t.Fold;
			// noon, midnight, and "midi et demi"
			if (t.Kind == TokKind.Word && (w == "noon" || w == "midi" || w == "midnight" || w == "minuit"))
			{
				int baseMin = (w == "noon" || w == "midi") ? 720 : 0;
				int last = i;
				int add = 0;
				if (F(toks, i + 1) == "et" && (F(toks, i + 2) == "demi" || F(toks, i + 2) == "demie"))
				{
					add = 30;
					last = i + 2;
				}
				else if (F(toks, i + 1) == "et" && F(toks, i + 2) == "quart")
				{
					add = 15;
					last = i + 2;
				}
				else if (F(toks, i + 1) == "et" && (F(toks, i + 2) == "demi" || F(toks, i + 2) == "demie"))
				{
					add = 30;
				}
				list.Add(new ClockReading { Minutes = baseMin + add, First = i, Last = last, Hour12 = 12, Minute = add });
				for (int k = i; k <= last; k++)
				{
					used[k] = true;
				}
				continue;
			}
			// half past 4 / quarter to 6 / quarter past 5 (English)
			if (t.Kind == TokKind.Word && (w == "half" || w == "quarter") && (F(toks, i + 1) == "past" || F(toks, i + 1) == "to") && IsInt(toks.Count > i + 2 ? toks[i + 2] : t, 1, 12))
			{
				int h = (int)toks[i + 2].Num.Value;
				int min = w == "half" ? 30 : (F(toks, i + 1) == "past" ? 15 : 45);
				if (F(toks, i + 1) == "to")
				{
					h = h - 1;
				}
				int mer = Meridiem(toks, i + 3, out int u);
				int hh = h == 0 ? 12 : h;
				ClockReading c = Make(hh, min, mer, i, i + 2 + u);
				list.Add(c);
				for (int k = i; k <= i + 2 + u && k < used.Length; k++)
				{
					used[k] = true;
				}
				continue;
			}
			// clock tokens: 17:30, 17h30, 9 h
			if (t.Kind == TokKind.Clock)
			{
				int mer = Meridiem(toks, i + 1, out int u);
				int minute = t.ClockMinute < 0 ? 0 : t.ClockMinute;
				ClockReading c = Make(t.ClockHour, minute, mer, i, i + u);
				if (mer == 0 && c.NeedsMeridiem && WrittenOn24HourClock(t))
				{
					// "12:00", "10:30", "10h30", "02:00": written the way the 24 hour clock is written, so read that way (nothing to ask)
					c.NeedsMeridiem = false;
					c.Minutes = t.ClockHour * 60 + minute;
				}
				list.Add(c);
				for (int k = i; k <= i + u; k++)
				{
					used[k] = true;
				}
				continue;
			}
			if (t.Kind == TokKind.Number && !t.Num.Ambiguous)
			{
				int next = i + 1;
				// 5.30 pm, 17.30
				if (t.Num.HasDecimals && System.Text.RegularExpressions.Regex.IsMatch(t.Raw, @"^\d{1,2}[.,]\d{2}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
				{
					int h = int.Parse(t.Raw.Substring(0, t.Raw.Length - 3), Inv);
					int m = int.Parse(t.Raw.Substring(t.Raw.Length - 2), Inv);
					int mer = Meridiem(toks, next, out int u);
					bool plausible = m < 60 && (mer != 0 || h >= 13 || h == 0) && PrecededByTimePreposition(toks, i);
					if (mer != 0 || plausible || (m < 60 && h <= 24 && PrecededByTimePreposition(toks, i) && F(toks, i + 1) != "m" && !NextIsLengthUnit(toks, i + 1)))
					{
						ClockReading c = Make(h, m, mer, i, i + u);
						list.Add(c);
						for (int k = i; k <= i + u; k++)
						{
							used[k] = true;
						}
						continue;
					}
				}
				if (!t.Num.HasDecimals && t.Num.Value >= 0 && t.Num.Value <= 24)
				{
					int h = (int)t.Num.Value;
					string nx = F(toks, next);
					// 5 pm
					int mer = Meridiem(toks, next, out int u);
					if (mer != 0)
					{
						list.Add(Make(h, 0, mer, i, i + u));
						for (int k = i; k <= i + u; k++)
						{
							used[k] = true;
						}
						continue;
					}
					// 5 o'clock, 5 heures (et demie / et quart / moins le quart / moins N)
					if (nx == "o'clock" || nx == "oclock" || nx == "heure" || nx == "heures" || nx == "h")
					{
						int minute = 0;
						int last = next;
						if (nx == "heure" || nx == "heures")
						{
							if (F(toks, next + 1) == "et" && (F(toks, next + 2) == "demie" || F(toks, next + 2) == "demi"))
							{
								minute = 30;
								last = next + 2;
							}
							else if (F(toks, next + 1) == "et" && F(toks, next + 2) == "quart")
							{
								minute = 15;
								last = next + 2;
							}
							else if (F(toks, next + 1) == "moins" && F(toks, next + 2) == "le" && F(toks, next + 3) == "quart")
							{
								minute = 45;
								h = h - 1;
								last = next + 3;
							}
							else if (F(toks, next + 1) == "moins" && IsInt(toks.Count > next + 2 ? toks[next + 2] : t, 1, 59))
							{
								minute = 60 - (int)toks[next + 2].Num.Value;
								h = h - 1;
								last = next + 2;
							}
							else if (F(toks, next + 1) == "et" && IsInt(toks.Count > next + 2 ? toks[next + 2] : t, 1, 59))
							{
								minute = (int)toks[next + 2].Num.Value;
								last = next + 2;
							}
						}
						int mer2 = Meridiem(toks, last + 1, out int u2);
						if (h == 0 && minute > 0)
						{
							h = 12;
						}
						ClockReading c = Make(h, minute, mer2, i, last + u2);
						list.Add(c);
						for (int k = i; k <= last + u2; k++)
						{
							used[k] = true;
						}
						continue;
					}
				}
			}
		}
		return list;
	}

	/// <summary>
	/// A clock token whose hour is 1 to 12 and that is written like a 24 hour time: a leading zero ("02:00", "07:30") or an hour of 10 to 12 ("10:30", "12:00", "11h15", "10 h").
	/// "7:30" or "9h30" without a leading zero stay ambiguous: they ask morning or evening.
	/// </summary>
	private static bool WrittenOn24HourClock(Tok t)
	{
		if (t.ClockHour < 1 || t.ClockHour > 12)
		{
			return false;
		}
		bool leadingZero = t.Raw.Length > 1 && t.Raw[0] == '0' && char.IsDigit(t.Raw[1]);
		return leadingZero || t.ClockHour >= 10;
	}

	private static bool NextIsLengthUnit(IList<Tok> toks, int at)
	{
		return at < toks.Count && toks[at].Kind == TokKind.Word && UnitTable.TryUnit(toks[at].Fold, out UnitKind k, out double f, out string n) && k != UnitKind.None;
	}

	private static bool PrecededByTimePreposition(IList<Tok> toks, int i)
	{
		if (i == 0)
		{
			return false;
		}
		string p = F(toks, i - 1);
		return p == "at" || p == "to" || p == "a" || p == "vers" || p == "for" || p == "pour" || p == "around" || p == "sun" || p == "soleil" || p == "light";
	}

	private static bool IsOrdinalSuffix(string f) => f == "st" || f == "nd" || f == "rd" || f == "th" || f == "er" || f == "ere" || f == "eme" || f == "e";

	/// <summary>Dates written as words or digits, relative days, and solstices or equinoxes. "today" is the reference day.</summary>
	public static List<DateReading> FindDates(IList<Tok> toks, DateTime today, Lang lang)
	{
		List<DateReading> list = new List<DateReading>();
		bool[] used = new bool[toks.Count];
		for (int i = 0; i < toks.Count; i++)
		{
			if (used[i])
			{
				continue;
			}
			Tok t = toks[i];
			string w = t.Fold;
			if (t.Kind == TokKind.Date)
			{
				list.Add(new DateReading { Date = t.DateValue, HasDate = true, YearGiven = true, Ambiguous = t.DateMonthFirstAmbiguous, Alternative = t.DateAlternative, First = i, Last = i });
				used[i] = true;
				continue;
			}
			if (t.Kind == TokKind.Word && (w == "today" || w == "tomorrow" || w == "yesterday" || w == "aujourd" || w == "aujourd'hui" || w == "demain" || w == "hier" || w == "apres" && F(toks, i + 1) == "demain"))
			{
				DateTime d = today;
				int last = i;
				if (w == "tomorrow" || w == "demain")
				{
					d = today.AddDays(1);
				}
				else if (w == "yesterday" || w == "hier")
				{
					d = today.AddDays(-1);
				}
				else if (w == "apres")
				{
					d = today.AddDays(2);
					last = i + 1;
				}
				else if (w == "aujourd")
				{
					last = F(toks, i + 1) == "hui" ? i + 1 : i;
				}
				list.Add(new DateReading { Date = d.Date, HasDate = true, YearGiven = true, Relative = true, First = i, Last = last });
				for (int k = i; k <= last; k++)
				{
					used[k] = true;
				}
				continue;
			}
			// solstice / equinox
			if (t.Kind == TokKind.Word && (w == "solstice" || w == "equinox" || w == "equinoxe"))
			{
				bool sol = w == "solstice";
				string season = "";
				SolarTerm? term = null;
				int first = i, last = i;
				// "summer solstice", "winter solstice", "spring equinox", "march equinox", "vernal equinox"
				string prev = F(toks, i - 1);
				string prev2 = F(toks, i - 2);
				string nextw = F(toks, i + 1);
				string next2 = F(toks, i + 2);
				string cand = "";
				if (i > 0 && SeasonOf(prev) != "")
				{
					cand = prev;
					first = i - 1;
				}
				else if (i > 0 && Months.ContainsKey(prev))
				{
					cand = prev;
					first = i - 1;
				}
				else if ((nextw == "d" || nextw == "de" || nextw == "du" || nextw == "des" || nextw == "of") && (SeasonOf(next2) != "" || Months.ContainsKey(next2) || SeasonOf(F(toks, i + 3)) != "" && next2 == "l"))
				{
					int at = (SeasonOf(next2) != "" || Months.ContainsKey(next2)) ? i + 2 : i + 3;
					cand = F(toks, at);
					last = at;
				}
				else if (nextw == "d" && F(toks, i + 2) == "ete")
				{
					cand = "ete";
					last = i + 2;
				}
				if (Months.TryGetValue(cand, out int mo))
				{
					int idx = mo == 3 ? 0 : mo == 6 ? 1 : mo == 9 ? 2 : mo == 12 ? 3 : -1;
					if (idx >= 0 && (sol == (idx == 1 || idx == 3)))
					{
						term = (SolarTerm)idx;
					}
				}
				else
				{
					season = SeasonOf(cand);
				}
				DateReading r = new DateReading { SeasonalEvent = true, Solstice = sol, Season = season, Term = term, YearGiven = false, First = first, Last = last };
				if (term == null && season == "")
				{
					// "the solstice" alone: not enough
					r.Season = "?";
				}
				// a year after: "summer solstice 2027"
				if (last + 1 < toks.Count && IsInt(toks[last + 1], 1900, 2200))
				{
					r.Date = new DateTime((int)toks[last + 1].Num.Value, 1, 1);
					r.YearGiven = true;
					last++;
					r.Last = last;
				}
				list.Add(r);
				for (int k = first; k <= last && k < used.Length; k++)
				{
					used[k] = true;
				}
				continue;
			}
			// day then month: 21 June, 21st of June, le 21 juin, 1er mars, the 3rd of April
			if (IsInt(t, 1, 31) && !used[i])
			{
				int k = i + 1;
				if (IsOrdinalSuffix(F(toks, k)) && toks[k].Kind == TokKind.Word)
				{
					k++;
				}
				if (F(toks, k) == "of" || F(toks, k) == "de" || F(toks, k) == "d")
				{
					int probe = k + 1;
					if (probe < toks.Count && IsMonthWord(F(toks, probe)))
					{
						k = probe;
					}
				}
				if (k < toks.Count && toks[k].Kind == TokKind.Word && IsMonthWord(F(toks, k)) && (Months.ContainsKey(F(toks, k)) || true))
				{
					int month = MonthOf(F(toks, k));
					int last = k;
					int year = today.Year;
					bool yearGiven = false;
					if (last + 1 < toks.Count && IsInt(toks[last + 1], 1900, 2200) && toks[last + 1].Raw.Length == 4)
					{
						year = (int)toks[last + 1].Num.Value;
						yearGiven = true;
						last++;
					}
					int day = (int)t.Num.Value;
					DateReading r = new DateReading { First = i, Last = last, YearGiven = yearGiven };
					if (day <= DateTime.DaysInMonth(year, month))
					{
						r.Date = new DateTime(year, month, day);
						r.HasDate = true;
					}
					list.Add(r);
					for (int q = i; q <= last; q++)
					{
						used[q] = true;
					}
					continue;
				}
			}
			// month then day: June 21, June 21st, June 21, 2026
			if (t.Kind == TokKind.Word && IsMonthWord(w) && (Months.ContainsKey(w) || (i + 1 < toks.Count && toks[i + 1].Kind == TokKind.Number)))
			{
				int month = MonthOf(w);
				int k = i + 1;
				if (k < toks.Count && IsInt(toks[k], 1, 31))
				{
					int day = (int)toks[k].Num.Value;
					int last = k;
					if (IsOrdinalSuffix(F(toks, last + 1)) && toks[last + 1].Kind == TokKind.Word)
					{
						last++;
					}
					int year = today.Year;
					bool yearGiven = false;
					int yk = last + 1;
					if (yk < toks.Count && toks[yk].IsSym(","))
					{
						yk++;
					}
					if (yk < toks.Count && IsInt(toks[yk], 1900, 2200) && toks[yk].Raw.Length == 4)
					{
						year = (int)toks[yk].Num.Value;
						yearGiven = true;
						last = yk;
					}
					DateReading r = new DateReading { First = i, Last = last, YearGiven = yearGiven };
					if (day <= DateTime.DaysInMonth(year, month))
					{
						r.Date = new DateTime(year, month, day);
						r.HasDate = true;
					}
					list.Add(r);
					for (int q = i; q <= last; q++)
					{
						used[q] = true;
					}
					continue;
				}
			}
		}
		return list;
	}

	public static string SeasonOf(string fold)
	{
		switch (fold)
		{
		case "summer":
		case "ete":
			return "summer";
		case "winter":
		case "hiver":
			return "winter";
		case "spring":
		case "printemps":
		case "vernal":
		case "vernale":
			return "spring";
		case "autumn":
		case "automne":
		case "fall":
		case "autumnal":
		case "automnal":
		case "automnale":
			return "autumn";
		}
		return "";
	}

	/// <summary>The solar term for a named season in the hemisphere of the latitude.</summary>
	public static SolarTerm TermFor(string season, bool solstice, bool northern)
	{
		// northern: spring = March equinox, summer = June solstice, autumn = September equinox, winter = December solstice
		int north = season == "spring" ? 0 : season == "summer" ? 1 : season == "autumn" ? 2 : 3;
		int idx = northern ? north : (north + 2) % 4;
		return (SolarTerm)idx;
	}

	/// <summary>The local calendar date of a solar term at a place (UTC date when the longitude is unknown).</summary>
	public static DateTime TermDate(int year, SolarTerm term, double latitude, double longitude)
	{
		double unix = Seasons.TermInstant(year, term);
		if (double.IsNaN(longitude))
		{
			return SunTime.FromUnix((long)Math.Round(unix)).Date;
		}
		ZoneChoice zc = TimeZoneDb.Choose(latitude, longitude);
		DateTime utc = SunTime.FromUnix((long)Math.Round(unix));
		return zc.Zone.ToLocal((long)Math.Round(unix)).Date;
	}
}
