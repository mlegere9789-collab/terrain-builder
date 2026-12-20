using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Sun;

/// <summary>What to do with a local wall-clock time that does not exist (spring forward) or occurs twice (fall back).</summary>
public enum LocalTimePolicy
{
	/// <summary>Ambiguous: the first (daylight) occurrence. Gap: the instant after the jump, i.e. the wall clock is read with the offset in force before the gap.</summary>
	EarlierThenForward,
	/// <summary>Ambiguous: the second (standard) occurrence. Gap: as above.</summary>
	LaterThenForward,
}

/// <summary>The kind of a local wall-clock time.</summary>
public enum LocalTimeKind
{
	Normal,
	Ambiguous,
	Gap,
}

/// <summary>One local time zone: a list of UTC transitions (from the IANA tz database, TZif) and, past the last one, a POSIX TZ rule.</summary>
public sealed class ZoneInfo
{
	internal sealed class LocalType
	{
		public int Offset;
		public bool IsDst;
		public string Abbrev = "";
	}

	private readonly long[] _times;
	private readonly byte[] _kinds;
	private readonly LocalType[] _types;
	private readonly PosixRule _rule;
	private readonly int _firstType;

	/// <summary>IANA name such as Europe/Zurich or Pacific/Auckland.</summary>
	public string Id { get; }

	internal ZoneInfo(string id, long[] times, byte[] kinds, LocalType[] types, PosixRule rule)
	{
		Id = id;
		_times = times;
		_kinds = kinds;
		_types = types;
		_rule = rule;
		int first = 0;
		for (int i = 0; i < types.Length; i++)
		{
			if (!types[i].IsDst)
			{
				first = i;
				break;
			}
		}
		_firstType = first;
	}

	/// <summary>A zone with a fixed offset (for the "nautical" fallback and for tests).</summary>
	public static ZoneInfo Fixed(string id, int offsetSeconds)
	{
		return new ZoneInfo(id, new long[0], new byte[0], new LocalType[] { new LocalType { Offset = offsetSeconds, Abbrev = FixedName(offsetSeconds) } }, null);
	}

	internal static string FixedName(int offsetSeconds)
	{
		int a = Math.Abs(offsetSeconds);
		string s = (offsetSeconds < 0 ? "-" : "+") + (a / 3600).ToString("00", CultureInfo.InvariantCulture);
		if (a % 3600 != 0)
		{
			s += ((a % 3600) / 60).ToString("00", CultureInfo.InvariantCulture);
		}
		return s;
	}

	/// <summary>Offset from UTC in seconds, DST flag and abbreviation at a UTC instant (Unix seconds).</summary>
	public int OffsetAt(long unix, out bool isDst, out string abbrev)
	{
		if (_times.Length == 0 || unix < _times[0])
		{
			if (_times.Length == 0 && _rule != null)
			{
				return _rule.OffsetAt(unix, out isDst, out abbrev);
			}
			LocalType t0 = _types[_firstType];
			isDst = t0.IsDst;
			abbrev = t0.Abbrev;
			return t0.Offset;
		}
		if (unix >= _times[_times.Length - 1] && _rule != null)
		{
			return _rule.OffsetAt(unix, out isDst, out abbrev);
		}
		int lo = 0, hi = _times.Length - 1;
		while (lo < hi)
		{
			int mid = (lo + hi + 1) >> 1;
			if (_times[mid] <= unix)
			{
				lo = mid;
			}
			else
			{
				hi = mid - 1;
			}
		}
		LocalType t = _types[_kinds[lo]];
		isDst = t.IsDst;
		abbrev = t.Abbrev;
		return t.Offset;
	}

	/// <summary>Offset from UTC in seconds at a UTC instant.</summary>
	public int OffsetAt(long unix)
	{
		return OffsetAt(unix, out _, out _);
	}

	/// <summary>Offset from UTC in seconds at a UTC date and time.</summary>
	public int OffsetAt(DateTime utc)
	{
		return OffsetAt(SunTime.ToUnix(utc));
	}

	/// <summary>The standard (non-daylight-saving) offset in force around an instant: the offset of the nearest period without daylight saving within a year either side. Equals OffsetAt when no daylight saving is in force.</summary>
	public int StandardOffsetAt(long unix)
	{
		int off = OffsetAt(unix, out bool dst, out _);
		if (!dst)
		{
			return off;
		}
		for (int d = 15; d <= 400; d += 15)
		{
			int before = OffsetAt(unix - d * 86400L, out bool db, out _);
			if (!db)
			{
				return before;
			}
			int after = OffsetAt(unix + d * 86400L, out bool da, out _);
			if (!da)
			{
				return after;
			}
		}
		return off;
	}

	/// <summary>True when daylight saving time is in force at the instant.</summary>
	public bool IsDaylightSaving(long unix)
	{
		OffsetAt(unix, out bool d, out _);
		return d;
	}

	/// <summary>The wall-clock time (Kind = Unspecified) at a UTC instant.</summary>
	public DateTime ToLocal(long unix)
	{
		return SunTime.FromUnix(unix + OffsetAt(unix));
	}

	/// <summary>The wall-clock time (Kind = Unspecified) at a UTC date and time.</summary>
	public DateTime ToLocal(DateTime utc)
	{
		return ToLocal(SunTime.ToUnix(utc));
	}

	/// <summary>Classifies a wall-clock time and returns every UTC instant it can denote (0 for a gap, 2 for an ambiguous time).</summary>
	public LocalTimeKind Classify(DateTime local, out long[] instants)
	{
		long l = SunTime.ToUnix(DateTime.SpecifyKind(local, DateTimeKind.Utc));
		var offsets = new SortedSet<int> { OffsetAt(l - 172800), OffsetAt(l + 172800), OffsetAt(l - 43200), OffsetAt(l + 43200), OffsetAt(l) };
		var found = new List<long>();
		foreach (int o in offsets)
		{
			long t = l - o;
			if (OffsetAt(t) == o)
			{
				found.Add(t);
			}
		}
		found.Sort();
		instants = found.ToArray();
		if (found.Count == 0)
		{
			return LocalTimeKind.Gap;
		}
		return found.Count > 1 ? LocalTimeKind.Ambiguous : LocalTimeKind.Normal;
	}

	/// <summary>Converts a wall-clock time to a UTC instant (Unix seconds).</summary>
	public long ToUnix(DateTime local, LocalTimePolicy policy = LocalTimePolicy.EarlierThenForward)
	{
		LocalTimeKind k = Classify(local, out long[] inst);
		if (k == LocalTimeKind.Normal)
		{
			return inst[0];
		}
		if (k == LocalTimeKind.Ambiguous)
		{
			return policy == LocalTimePolicy.EarlierThenForward ? inst[0] : inst[inst.Length - 1];
		}
		// gap: read the wall clock with the offset in force just before the jump, which lands after the jump
		long l = SunTime.ToUnix(DateTime.SpecifyKind(local, DateTimeKind.Utc));
		int before = OffsetAt(l - 86400);
		return l - before;
	}

	/// <summary>Converts a wall-clock time to a UTC DateTime.</summary>
	public DateTime ToUtc(DateTime local, LocalTimePolicy policy = LocalTimePolicy.EarlierThenForward)
	{
		return SunTime.FromUnix(ToUnix(local, policy));
	}

	/// <summary>The UTC instants [start, end) of one civil day of this zone (23, 24 or 25 hours at a DST change, other lengths for calendar reforms).</summary>
	public void DayRange(DateTime localDate, out long startUnix, out long endUnix)
	{
		DateTime d0 = localDate.Date;
		startUnix = FirstInstantOfLocalDay(d0);
		endUnix = FirstInstantOfLocalDay(d0.AddDays(1));
	}

	private long FirstInstantOfLocalDay(DateTime d0)
	{
		LocalTimeKind k = Classify(d0, out long[] inst);
		if (k == LocalTimeKind.Gap)
		{
			// the day starts in a gap (e.g. 00:00 does not exist): the first instant is the end of the gap
			return ToUnix(d0, LocalTimePolicy.EarlierThenForward);
		}
		return inst[0];
	}
}
