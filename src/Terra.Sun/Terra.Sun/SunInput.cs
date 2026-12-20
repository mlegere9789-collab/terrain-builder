using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Sun;

/// <summary>Reads the dates and times typed in the settings, tolerantly and without depending on the culture of the computer.</summary>
public static class SunInput
{
	/// <summary>Accepts "2026-06-21", "2026/06/21", "21.06.2026", "21/06/2026" (day first), "21 June 2026" and "21 juin 2026" (English and French month names, any case, "1er" allowed), and "today"/"aujourd'hui". The year must be 1 to 6000.</summary>
	public static bool TryParseDate(string text, DateTime today, out DateTime date)
	{
		date = default(DateTime);
		if (text == null)
		{
			return false;
		}
		string t = text.Trim();
		if (t.Length == 0 || t.Equals("today", StringComparison.OrdinalIgnoreCase) || t.Equals("aujourd'hui", StringComparison.OrdinalIgnoreCase) || t.Equals("aujourd\u2019hui", StringComparison.OrdinalIgnoreCase))
		{
			date = today.Date;
			return true;
		}
		string[] iso = t.Split(new[] { '-', '/' }, StringSplitOptions.RemoveEmptyEntries);
		if (iso.Length == 3 && iso[0].Length == 4 && Ints(iso, out int[] a))
		{
			return Make(a[0], a[1], a[2], out date);
		}
		string[] dmy = t.Split(new[] { '.', '/', '-' }, StringSplitOptions.RemoveEmptyEntries);
		if (dmy.Length == 3 && dmy[2].Length == 4 && Ints(dmy, out int[] b))
		{
			return Make(b[2], b[1], b[0], out date);
		}
		string[] w = t.Replace(",", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (w.Length == 3)
		{
			string day = w[0].ToLowerInvariant().Replace("st", "").Replace("nd", "").Replace("rd", "").Replace("th", "").Replace("er", "");
			int month = MonthOf(w[1]);
			if (month > 0 && int.TryParse(day, NumberStyles.None, CultureInfo.InvariantCulture, out int d) && int.TryParse(w[2], NumberStyles.None, CultureInfo.InvariantCulture, out int y))
			{
				return Make(y, month, d, out date);
			}
		}
		return false;
	}

	private static bool Ints(string[] parts, out int[] v)
	{
		v = new int[parts.Length];
		for (int i = 0; i < parts.Length; i++)
		{
			if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out v[i]))
			{
				return false;
			}
		}
		return true;
	}

	private static bool Make(int y, int m, int d, out DateTime date)
	{
		date = default(DateTime);
		if (y < 1 || y > 6000 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m))
		{
			return false;
		}
		date = new DateTime(y, m, d);
		return true;
	}

	/// <summary>Month number 1 to 12 for an English or French month name or its first three letters, else 0.</summary>
	public static int MonthOf(string name)
	{
		string n = name.Trim().Trim('.').ToLowerInvariant();
		if (n.Length < 3)
		{
			return 0;
		}
		for (int m = 1; m <= 12; m++)
		{
			foreach (bool fr in new[] { false, true })
			{
				string full = SunText.Month(m, fr).ToLowerInvariant();
				if (full == n || (n.Length == 3 && full.StartsWith(n, StringComparison.Ordinal)) || (m == 6 && n == "juin") || (m == 7 && n == "juil"))
				{
					return m;
				}
			}
		}
		return 0;
	}

	/// <summary>Reads "HH:mm" clock times separated by commas, semicolons or spaces.</summary>
	public static bool TryParseTimes(string text, out List<string> times, out string bad)
	{
		times = new List<string>();
		bad = "";
		foreach (string p in (text ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
		{
			if (!LightSeries.TryParseClock(p, out int minutes))
			{
				bad = p;
				return false;
			}
			times.Add((minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture));
		}
		return true;
	}

	/// <summary>The typed settings, read and checked.</summary>
	public sealed class Parsed
	{
		public DateTime Date { get; internal set; }
		public int TimeMinutes { get; internal set; }
		public DateTime FirstDate { get; internal set; }
		public DateTime LastDate { get; internal set; }
		public bool IsPeriod { get; internal set; }
		public List<string> SeriesTimes { get; internal set; } = new List<string>();
		public Msg Error { get; internal set; }
		public bool Ok => (object)Error == null;
	}

	/// <summary>Reads Sun.Date, Sun.Time, Sun.FirstDate, Sun.LastDate and Sun.SeriesTimes. The first problem found is returned as an E1105 or E1108 message.</summary>
	public static Parsed Read(SunOptions o, DateTime today)
	{
		var r = new Parsed();
		if (!TryParseDate(o.Date, today, out DateTime date))
		{
			r.Error = YearOrInvalid(o.Date, "Sun.Date");
			return r;
		}
		r.Date = date;
		if (!LightSeries.TryParseClock(o.Time, out int tm))
		{
			r.Error = SunMessages.E1105("Sun.Time", o.Time ?? "");
			return r;
		}
		r.TimeMinutes = tm;
		r.FirstDate = date;
		r.LastDate = date;
		bool hasFirst = !string.IsNullOrWhiteSpace(o.FirstDate), hasLast = !string.IsNullOrWhiteSpace(o.LastDate);
		if (hasFirst)
		{
			if (!TryParseDate(o.FirstDate, today, out DateTime f))
			{
				r.Error = YearOrInvalid(o.FirstDate, "Sun.FirstDate");
				return r;
			}
			r.FirstDate = f;
			r.LastDate = f;
			r.IsPeriod = true;
		}
		if (hasLast)
		{
			if (!TryParseDate(o.LastDate, today, out DateTime l))
			{
				r.Error = YearOrInvalid(o.LastDate, "Sun.LastDate");
				return r;
			}
			r.LastDate = l;
			if (!hasFirst)
			{
				r.FirstDate = date;
			}
			r.IsPeriod = true;
		}
		if (r.LastDate < r.FirstDate)
		{
			r.Error = SunMessages.E1105("Sun.LastDate", o.LastDate ?? "");
			return r;
		}
		if (!TryParseTimes(o.SeriesTimes, out List<string> times, out string bad))
		{
			r.Error = SunMessages.E1105("Sun.SeriesTimes", bad);
			return r;
		}
		r.SeriesTimes = times;
		return r;
	}

	private static Msg YearOrInvalid(string text, string what)
	{
		// a date with a year outside the supported range is reported as such, any other failure as invalid
		string[] p = (text ?? "").Split(new[] { '-', '/', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string s in p)
		{
			if (s.Length >= 4 && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int y) && (y < 1 || y > 6000))
			{
				return SunMessages.E1108(y);
			}
		}
		return SunMessages.E1105(what, text ?? "");
	}
}
