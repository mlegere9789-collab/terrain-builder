using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Sun;

/// <summary>How the sky hemisphere is flattened onto a disc of radius 1 with north up and east to the right (as a map of the ground seen from above).</summary>
public enum SkyProjection
{
	/// <summary>Stereographic: radius = tan(zenith / 2); conformal, shapes are preserved, the horizon is at radius 1.</summary>
	Stereographic,
	/// <summary>Radius proportional to the zenith angle (equal spacing of elevations).</summary>
	Equidistant,
	/// <summary>Orthographic: radius = sin(zenith) = cos(elevation), as the sky looks from the side.</summary>
	Orthographic,
}

/// <summary>A line of the sun path chart.</summary>
public sealed class SunPathCurve
{
	/// <summary>True for the path of one day, false for the line the Sun follows at one clock hour across the year (analemma).</summary>
	public bool IsDay { get; }
	/// <summary>The date of a day curve (local civil date); for hour curves the date of the first sample.</summary>
	public DateTime Date { get; }
	/// <summary>Local clock hour of an hour curve, -1 for day curves.</summary>
	public int Hour { get; }
	/// <summary>True for the solstices and equinoxes of the study year.</summary>
	public bool IsSpecial { get; }
	/// <summary>Pieces of the curve above the horizon; each is (azimuth, elevation) pairs in degrees.</summary>
	public IReadOnlyList<double[]> Pieces { get; }

	internal SunPathCurve(bool isDay, DateTime date, int hour, bool special, List<double[]> pieces)
	{
		IsDay = isDay;
		Date = date;
		Hour = hour;
		IsSpecial = special;
		Pieces = pieces;
	}
}

/// <summary>A labelled point on a day curve: the Sun at a whole clock hour.</summary>
public sealed class SunPathMark
{
	public DateTime Date { get; }
	public int Hour { get; }
	public double Azimuth { get; }
	public double Elevation { get; }

	internal SunPathMark(DateTime date, int hour, double az, double el)
	{
		Date = date;
		Hour = hour;
		Azimuth = az;
		Elevation = el;
	}
}

/// <summary>The complete data of a sun path diagram.</summary>
public sealed class SunPathModel
{
	public Observer Observer { get; }
	public ZoneInfo Zone { get; }
	public int Year { get; }
	public IReadOnlyList<SunPathCurve> Days { get; }
	public IReadOnlyList<SunPathCurve> Hours { get; }
	public IReadOnlyList<SunPathMark> Marks { get; }

	internal SunPathModel(Observer o, ZoneInfo z, int year, List<SunPathCurve> days, List<SunPathCurve> hours, List<SunPathMark> marks)
	{
		Observer = o;
		Zone = z;
		Year = year;
		Days = days;
		Hours = hours;
		Marks = marks;
	}
}

/// <summary>Builds sun path diagrams for any place and year.</summary>
public static class SunPath
{
	/// <summary>Position on the unit disc for a sky position (north up, east right).</summary>
	public static void Project(SkyProjection proj, double azimuthDeg, double elevationDeg, out double x, out double y)
	{
		double az = azimuthDeg * Math.PI / 180.0;
		double zen = (90.0 - Math.Max(-90.0, Math.Min(90.0, elevationDeg))) * Math.PI / 180.0;
		double r;
		switch (proj)
		{
			case SkyProjection.Stereographic:
				r = Math.Tan(zen / 2.0);
				break;
			case SkyProjection.Orthographic:
				r = Math.Sin(zen);
				break;
			default:
				r = zen / (Math.PI / 2.0);
				break;
		}
		x = r * Math.Sin(az);
		y = r * Math.Cos(az);
	}

	/// <summary>Builds the model. Day curves are drawn for the given dates (default: the 21st of every month plus the exact solstices and equinoxes of the year); hour curves for every local clock hour at which the Sun is up at least once, sampled every <paramref name="hourCurveStrideDays"/> days.</summary>
	public static SunPathModel Build(Observer o, ZoneInfo zone, int year, IEnumerable<DateTime> days = null, int hourCurveStrideDays = 7, double sampleMinutes = 10.0)
	{
		var dayList = (days ?? DefaultDays(year, o.Latitude, zone)).Select(d => d.Date).Distinct().OrderBy(d => d).ToList();
		var special = new HashSet<DateTime>(Seasons.Year(year, o.Latitude).Select(e => zone.ToLocal((long)Math.Round(e.UnixSeconds)).Date));
		var dayCurves = new List<SunPathCurve>();
		var marks = new List<SunPathMark>();
		foreach (DateTime d in dayList)
		{
			dayCurves.Add(new SunPathCurve(true, d, -1, special.Contains(d), DayPieces(o, zone, d, sampleMinutes, marks)));
		}
		// hour curves
		var hourCurves = new List<SunPathCurve>();
		var byHour = new SortedDictionary<int, List<double>>();
		var firstDate = new Dictionary<int, DateTime>();
		for (DateTime d = new DateTime(year, 1, 1); d.Year == year; d = d.AddDays(hourCurveStrideDays))
		{
			for (int h = 0; h < 24; h++)
			{
				DateTime local = d.AddHours(h);
				if (zone.Classify(local, out _) == LocalTimeKind.Gap)
				{
					continue;
				}
				SunPosition p = Solar.AtLocal(o, zone, local);
				if (p.ElevationGeometric <= 0.0)
				{
					continue;
				}
				if (!byHour.TryGetValue(h, out List<double> l))
				{
					byHour[h] = l = new List<double>();
					firstDate[h] = d;
				}
				l.Add(p.Azimuth);
				l.Add(p.ElevationGeometric);
			}
		}
		foreach (var kv in byHour)
		{
			if (kv.Value.Count >= 4)
			{
				hourCurves.Add(new SunPathCurve(false, firstDate[kv.Key], kv.Key, false, new List<double[]> { kv.Value.ToArray() }));
			}
		}
		return new SunPathModel(o, zone, year, dayCurves, hourCurves, marks);
	}

	/// <summary>The 21st of each month and the days of the solstices and equinoxes.</summary>
	public static IEnumerable<DateTime> DefaultDays(int year, double latitude, ZoneInfo zone)
	{
		for (int m = 1; m <= 12; m++)
		{
			yield return new DateTime(year, m, 21);
		}
		foreach (SeasonEvent e in Seasons.Year(year, latitude))
		{
			yield return zone.ToLocal((long)Math.Round(e.UnixSeconds)).Date;
		}
	}

	private static List<double[]> DayPieces(Observer o, ZoneInfo zone, DateTime date, double sampleMinutes, List<SunPathMark> marks)
	{
		zone.DayRange(date, out long start, out long end);
		var pieces = new List<double[]>();
		if (end <= start)
		{
			return pieces;
		}
		double dt = DeltaT.ForDate(SunTime.FromUnix((start + end) / 2));
		var cr = SunEvents.Crossings(o, start, end, 0.0, dt);
		bool above = Solar.At(o, start, dt).ElevationGeometric > 0.0;
		double cursor = start;
		var intervals = new List<Tuple<double, double>>();
		foreach (var c in cr)
		{
			if (above)
			{
				intervals.Add(Tuple.Create(cursor, c.unix));
			}
			above = c.rising;
			cursor = c.unix;
		}
		if (above)
		{
			intervals.Add(Tuple.Create(cursor, (double)end));
		}
		foreach (var iv in intervals)
		{
			int n = Math.Max(2, (int)Math.Ceiling((iv.Item2 - iv.Item1) / (sampleMinutes * 60.0)));
			var pts = new double[2 * (n + 1)];
			for (int k = 0; k <= n; k++)
			{
				double t = iv.Item1 + (iv.Item2 - iv.Item1) * k / n;
				SunPosition p = Solar.At(o, t, dt);
				pts[2 * k] = p.Azimuth;
				pts[2 * k + 1] = Math.Max(0.0, p.ElevationGeometric);
			}
			pieces.Add(pts);
		}
		// whole-hour marks
		for (int h = 0; h < 24; h++)
		{
			DateTime local = date.AddHours(h);
			if (zone.Classify(local, out long[] inst) == LocalTimeKind.Gap || inst.Length == 0)
			{
				continue;
			}
			SunPosition p = Solar.At(o, inst[0], dt);
			if (p.ElevationGeometric > 0.0)
			{
				marks.Add(new SunPathMark(date, h, p.Azimuth, p.ElevationGeometric));
			}
		}
		return pieces;
	}
}
