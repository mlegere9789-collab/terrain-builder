using System;
using System.Globalization;

namespace Terra.Sun;

/// <summary>A POSIX TZ string such as "CET-1CEST,M3.5.0,M10.5.0/3" (the footer of a TZif file), used for every instant after the last listed transition.</summary>
internal sealed class PosixRule
{
	private sealed class Change
	{
		public char Kind; // 'M' month.week.day, 'J' julian 1-365 without Feb 29, 'N' zero-based day of year
		public int Month, Week, Day, Julian;
		public int TimeSeconds = 7200;
	}

	private string _stdName = "", _dstName = "";
	private int _stdOffset, _dstOffset; // seconds EAST of UTC
	private bool _hasDst;
	private Change _start, _end;

	public static PosixRule Parse(string tz)
	{
		if (string.IsNullOrWhiteSpace(tz))
		{
			return null;
		}
		var r = new PosixRule();
		int i = 0;
		r._stdName = Name(tz, ref i);
		r._stdOffset = -Offset(tz, ref i);
		if (i >= tz.Length)
		{
			return r;
		}
		r._hasDst = true;
		r._dstName = Name(tz, ref i);
		r._dstOffset = r._stdOffset + 3600;
		if (i < tz.Length && tz[i] != ',')
		{
			r._dstOffset = -Offset(tz, ref i);
		}
		if (i < tz.Length && tz[i] == ',')
		{
			i++;
			r._start = Rule(tz, ref i);
			if (i < tz.Length && tz[i] == ',')
			{
				i++;
				r._end = Rule(tz, ref i);
			}
		}
		if (r._start == null || r._end == null)
		{
			// POSIX default (US rules) when the string names a DST zone without rules
			r._start = new Change { Kind = 'M', Month = 3, Week = 2, Day = 0 };
			r._end = new Change { Kind = 'M', Month = 11, Week = 1, Day = 0 };
		}
		return r;
	}

	private static string Name(string s, ref int i)
	{
		int st = i;
		if (i < s.Length && s[i] == '<')
		{
			int e = s.IndexOf('>', i);
			if (e < 0)
			{
				throw new FormatException("TZ name");
			}
			string n = s.Substring(i + 1, e - i - 1);
			i = e + 1;
			return n;
		}
		while (i < s.Length && char.IsLetter(s[i]))
		{
			i++;
		}
		return s.Substring(st, i - st);
	}

	/// <summary>Reads [+-]hh[:mm[:ss]] and returns seconds, sign applied.</summary>
	private static int Offset(string s, ref int i)
	{
		int sign = 1;
		if (i < s.Length && (s[i] == '+' || s[i] == '-'))
		{
			sign = s[i] == '-' ? -1 : 1;
			i++;
		}
		int h = Num(s, ref i), m = 0, sec = 0;
		if (i < s.Length && s[i] == ':')
		{
			i++;
			m = Num(s, ref i);
			if (i < s.Length && s[i] == ':')
			{
				i++;
				sec = Num(s, ref i);
			}
		}
		return sign * (h * 3600 + m * 60 + sec);
	}

	private static int Num(string s, ref int i)
	{
		int st = i;
		while (i < s.Length && s[i] >= '0' && s[i] <= '9')
		{
			i++;
		}
		if (st == i)
		{
			throw new FormatException("TZ number");
		}
		return int.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
	}

	private static Change Rule(string s, ref int i)
	{
		var c = new Change();
		if (s[i] == 'M')
		{
			c.Kind = 'M';
			i++;
			c.Month = Num(s, ref i);
			i++;
			c.Week = Num(s, ref i);
			i++;
			c.Day = Num(s, ref i);
		}
		else if (s[i] == 'J')
		{
			c.Kind = 'J';
			i++;
			c.Julian = Num(s, ref i);
		}
		else
		{
			c.Kind = 'N';
			c.Julian = Num(s, ref i);
		}
		if (i < s.Length && s[i] == '/')
		{
			i++;
			c.TimeSeconds = Offset(s, ref i);
		}
		return c;
	}

	/// <summary>Seconds since the Unix epoch, as local wall-clock "as UTC", of the change in the given year.</summary>
	private static long LocalSeconds(Change c, int year)
	{
		long dayOfEpoch;
		if (c.Kind == 'M')
		{
			DateTime first = new DateTime(year, c.Month, 1);
			int firstDow = (int)first.DayOfWeek;
			int day = 1 + ((c.Day - firstDow + 7) % 7) + (c.Week - 1) * 7;
			int dim = DateTime.DaysInMonth(year, c.Month);
			while (day > dim)
			{
				day -= 7;
			}
			dayOfEpoch = (new DateTime(year, c.Month, day) - new DateTime(1970, 1, 1)).Days;
		}
		else if (c.Kind == 'J')
		{
			int d = c.Julian;
			if (DateTime.IsLeapYear(year) && d >= 60)
			{
				d++;
			}
			dayOfEpoch = (new DateTime(year, 1, 1).AddDays(d - 1) - new DateTime(1970, 1, 1)).Days;
		}
		else
		{
			dayOfEpoch = (new DateTime(year, 1, 1).AddDays(c.Julian) - new DateTime(1970, 1, 1)).Days;
		}
		return dayOfEpoch * 86400L + c.TimeSeconds;
	}

	public int OffsetAt(long unix, out bool isDst, out string abbrev)
	{
		if (!_hasDst)
		{
			isDst = false;
			abbrev = _stdName;
			return _stdOffset;
		}
		int year = SunTime.FromUnix(unix + _stdOffset).Year;
		if (year < 1)
		{
			year = 1;
		}
		if (year > 9998)
		{
			year = 9998;
		}
		long start = LocalSeconds(_start, year) - _stdOffset;
		long end = LocalSeconds(_end, year) - _dstOffset;
		bool dst = start < end ? (unix >= start && unix < end) : (unix >= start || unix < end);
		isDst = dst;
		abbrev = dst ? _dstName : _stdName;
		return dst ? _dstOffset : _stdOffset;
	}
}
