using System;

namespace Terra.Sun;

/// <summary>Conversions between DateTime (proleptic Gregorian, UTC) and Unix seconds, kept in one place so that every module agrees on the epoch.</summary>
public static class SunTime
{
	private static readonly long EpochTicks = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

	public const double SecondsPerDay = 86400.0;

	/// <summary>Unix seconds (whole seconds, floor) of a UTC DateTime; the wall-clock fields are used whatever the Kind.</summary>
	public static long ToUnix(DateTime utc)
	{
		long ticks = utc.Ticks - EpochTicks;
		long s = ticks / TimeSpan.TicksPerSecond;
		if (ticks % TimeSpan.TicksPerSecond < 0)
		{
			s--;
		}
		return s;
	}

	/// <summary>Unix seconds including the fraction of a second.</summary>
	public static double ToUnixExact(DateTime utc)
	{
		return (utc.Ticks - EpochTicks) / (double)TimeSpan.TicksPerSecond;
	}

	/// <summary>The DateTime (Kind = Unspecified; callers decide whether it is UTC or wall-clock time) of Unix seconds.</summary>
	public static DateTime FromUnix(long unix)
	{
		return new DateTime(EpochTicks + unix * TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
	}

	/// <summary>The DateTime of fractional Unix seconds, rounded to the nearest millisecond.</summary>
	public static DateTime FromUnixExact(double unix)
	{
		long ms = (long)Math.Round(unix * 1000.0);
		return new DateTime(EpochTicks + ms * TimeSpan.TicksPerMillisecond, DateTimeKind.Unspecified);
	}

	/// <summary>True when the year is inside the validity range of the SPA, -2000 to 6000, and of DateTime (1 to 9999).</summary>
	public static bool InSpaRange(DateTime d)
	{
		return d.Year >= 1 && d.Year <= 6000;
	}
}
