using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.Sun;

/// <summary>Plain-language text for the command line, dialogs and files, in English or French. Pure functions of their inputs.</summary>
public static class SunReport
{
	private static string D1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
	private static string Clock(DateTime t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

	/// <summary>"North-east" style compass name of an azimuth (16 points), localised.</summary>
	public static string Compass(double azimuth, bool french)
	{
		string[] keys = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };
		double a = azimuth - 360.0 * Math.Floor(azimuth / 360.0);
		int i = (int)Math.Floor((a + 11.25) / 22.5) % 16;
		return SunText.T("sun.compass." + keys[i], french);
	}

	/// <summary>"Sun at 2026-06-21 15:30 (Europe/Zurich, UTC+02:00): 247.3 deg west-south-west, 41.2 deg above the horizon."</summary>
	public static string Position(SunSite site, DateTime local, SunPosition p, bool french)
	{
		long unix = (long)Math.Round(p.UnixSeconds);
		int off = site.Zone.OffsetAt(unix);
		string sign = off < 0 ? "-" : "+";
		string utc = "UTC" + sign + (Math.Abs(off) / 3600).ToString("00", CultureInfo.InvariantCulture) + ":" + ((Math.Abs(off) % 3600) / 60).ToString("00", CultureInfo.InvariantCulture);
		string where = p.ElevationGeometric > 0.0
			? SunText.F("sun.report.up", french, D1(p.Azimuth), Compass(p.Azimuth, french), D1(p.Elevation))
			: SunText.F("sun.report.down", french, D1(-p.ElevationGeometric));
		return SunText.F("sun.report.position", french, local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), site.Zone.Id, utc, where);
	}

	/// <summary>One line with sunrise, noon, sunset and day length, or the polar state.</summary>
	public static string Day(SunDay d, bool french)
	{
		if (d.State == SunDayState.PolarDay)
		{
			return SunText.F("sun.report.polarday", french, D1(d.MaxElevationDeg), D1(d.MinElevationDeg));
		}
		if (d.State == SunDayState.PolarNight)
		{
			return SunText.F("sun.report.polarnight", french, D1(d.MaxElevationDeg));
		}
		string rise = d.Sunrise != null ? Clock(d.Sunrise.Local) : "-";
		string set = d.Sunset != null ? Clock(d.Sunset.Local) : "-";
		string noon = d.SolarNoon != null ? Clock(d.SolarNoon.Local) : "-";
		int minutes = (int)Math.Round(d.DaylightHours * 60.0);
		return SunText.F("sun.report.day", french, rise, noon, set, (minutes / 60).ToString(CultureInfo.InvariantCulture), (minutes % 60).ToString("00", CultureInfo.InvariantCulture), D1(d.MaxElevationDeg));
	}

	/// <summary>The twilight and golden-hour times of a day, one per line, localised.</summary>
	public static IReadOnlyList<string> Twilight(SunDay d, bool french)
	{
		var res = new List<string>();
		foreach (SunEvent e in d.Events)
		{
			if (e.Kind == SunEventKind.SolarMidnight)
			{
				continue;
			}
			res.Add(Clock(e.Local) + "  " + SunText.T("sun.event." + e.Kind.ToString().ToLowerInvariant(), french));
		}
		return res;
	}

	/// <summary>Summary of a shadow map: how much of the studied ground is in shadow.</summary>
	public static string Shadow(ShadowMap m, double metresPerUnit, bool french)
	{
		double area = m.ShadowedArea * metresPerUnit * metresPerUnit;
		return SunText.F("sun.report.shadow", french, (m.ShadowedFraction * 100.0).ToString("0.0", CultureInfo.InvariantCulture), area.ToString("N0", CultureInfo.InvariantCulture));
	}

	/// <summary>Summary of a sun-hours study.</summary>
	public static string Hours(SunHoursResult r, IReadOnlyList<SamplePoint> samples, bool french)
	{
		r.Summary(samples, out double min, out double mean, out double max);
		int days = r.Days.Count;
		return SunText.F("sun.report.hours", french, D1(min), D1(mean), D1(max), D1(r.PossibleHours), days.ToString(CultureInfo.InvariantCulture), (r.Rays / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture));
	}

	/// <summary>Per-class area shares of a sun-hours result: which part of the surface gets how many hours (the classes of the legend).</summary>
	public static IReadOnlyList<string> HoursClasses(SunHoursResult r, IReadOnlyList<SamplePoint> samples, double metresPerUnit, bool french, int classes = 6)
	{
		r.Summary(samples, out _, out _, out double max);
		double[] lim = SunColors.Classes(max, classes);
		var area = new double[classes];
		double total = 0;
		for (int i = 0; i < r.Hours.Length; i++)
		{
			int c = Math.Min(classes - 1, (int)Math.Floor(r.Hours[i] / lim[classes] * classes + 1e-9));
			area[c] += samples[i].Area;
			total += samples[i].Area;
		}
		var res = new List<string>();
		string unit = SunText.T("sun.unit.hours", french);
		for (int c = 0; c < classes; c++)
		{
			double share = total > 0 ? area[c] / total * 100.0 : 0.0;
			res.Add(SunColors.ClassLabel(lim[c], lim[c + 1], unit) + ": " + share.ToString("0.0", CultureInfo.InvariantCulture) + " %  (" + (area[c] * metresPerUnit * metresPerUnit).ToString("N0", CultureInfo.InvariantCulture) + " m2)");
		}
		return res;
	}

	/// <summary>The study as CSV: the daily mean sunny hours of the measured surfaces and the hours the sun was up.</summary>
	public static string DailyCsv(SunHoursResult r, SunSchedule schedule, bool french)
	{
		var sb = new StringBuilder();
		sb.Append(SunText.T("sun.csv.daily", french) + "\n");
		for (int i = 0; i < r.Days.Count; i++)
		{
			sb.Append(r.Days[i].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "," + schedule.SunnyHoursPerDay[i].ToString("0.####", CultureInfo.InvariantCulture) + "," + r.DailyMeanHours[i].ToString("0.####", CultureInfo.InvariantCulture) + "\n");
		}
		return sb.ToString();
	}
}
