using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Sun;

/// <summary>Moments of a day defined by the Sun crossing a fixed elevation (geometric centre of the disc) or by its meridian passage.</summary>
public enum SunEventKind
{
	AstronomicalDawn,
	NauticalDawn,
	BlueHourDawnStart,
	CivilDawn,
	BlueHourDawnEnd,
	Sunrise,
	GoldenHourDawnEnd,
	SolarNoon,
	GoldenHourDuskStart,
	Sunset,
	BlueHourDuskStart,
	CivilDusk,
	BlueHourDuskEnd,
	NauticalDusk,
	AstronomicalDusk,
	SolarMidnight,
}

/// <summary>What the Sun does over a civil day at a place.</summary>
public enum SunDayState
{
	/// <summary>The Sun rises and sets (possibly twice, or once, within the 24 civil hours).</summary>
	Normal,
	/// <summary>The Sun stays above the sunrise elevation (-0.833 degrees) all day: polar day, midnight sun.</summary>
	PolarDay,
	/// <summary>The Sun stays below the sunrise elevation all day: polar night.</summary>
	PolarNight,
}

/// <summary>One event of a day.</summary>
public sealed class SunEvent
{
	public SunEventKind Kind { get; }
	/// <summary>UTC instant, Unix seconds (fractional).</summary>
	public double UnixSeconds { get; }
	/// <summary>Wall-clock time in the zone of the day, Kind = Unspecified, rounded to the second.</summary>
	public DateTime Local { get; }
	/// <summary>UTC time, Kind = Unspecified, rounded to the second.</summary>
	public DateTime Utc { get; }
	/// <summary>Geometric elevation at the event in degrees.</summary>
	public double ElevationDeg { get; }
	/// <summary>Azimuth at the event in degrees clockwise from north.</summary>
	public double AzimuthDeg { get; }

	internal SunEvent(SunEventKind kind, double unix, ZoneInfo zone, double elevation, double azimuth)
	{
		Kind = kind;
		UnixSeconds = unix;
		long s = (long)Math.Round(unix);
		Utc = SunTime.FromUnix(s);
		Local = zone.ToLocal(s);
		ElevationDeg = elevation;
		AzimuthDeg = azimuth;
	}
}

/// <summary>The events of one civil day at a place.</summary>
public sealed class SunDay
{
	public Observer Observer { get; }
	public ZoneInfo Zone { get; }
	/// <summary>The civil date in the zone.</summary>
	public DateTime Date { get; }
	/// <summary>Start of the civil day, UTC Unix seconds.</summary>
	public long StartUnix { get; }
	/// <summary>End (exclusive) of the civil day, UTC Unix seconds.</summary>
	public long EndUnix { get; }
	public IReadOnlyList<SunEvent> Events { get; }
	public SunDayState State { get; }
	/// <summary>Hours of the civil day during which the Sun's centre is above -0.833 degrees (daylight in the sunrise-sunset sense).</summary>
	public double DaylightHours { get; }
	/// <summary>Highest geometric elevation of the day in degrees.</summary>
	public double MaxElevationDeg { get; }
	/// <summary>Lowest geometric elevation of the day in degrees.</summary>
	public double MinElevationDeg { get; }

	internal SunDay(Observer o, ZoneInfo z, DateTime date, long start, long end, List<SunEvent> events, SunDayState state, double daylight, double max, double min)
	{
		Observer = o;
		Zone = z;
		Date = date;
		StartUnix = start;
		EndUnix = end;
		Events = events;
		State = state;
		DaylightHours = daylight;
		MaxElevationDeg = max;
		MinElevationDeg = min;
	}

	/// <summary>The first event of a kind, or null when the Sun does not do it that day.</summary>
	public SunEvent First(SunEventKind kind)
	{
		return Events.FirstOrDefault(e => e.Kind == kind);
	}

	public SunEvent Sunrise => First(SunEventKind.Sunrise);
	public SunEvent Sunset => First(SunEventKind.Sunset);
	public SunEvent SolarNoon => First(SunEventKind.SolarNoon);
}

/// <summary>Sunrise, sunset, twilight and meridian passage computed with the SPA. Times are roots of the SPA elevation (not an approximation of it): at the returned instant the geometric elevation equals the threshold to better than 1e-6 degrees.</summary>
public static class SunEvents
{
	/// <summary>Elevation of the Sun's centre at sunrise and sunset: 34' refraction + 16' semi-diameter, the SPA value.</summary>
	public const double SunriseElevationDeg = -0.8333;

	private struct Threshold
	{
		public SunEventKind Morning, Evening;
		public double Deg;

		public Threshold(SunEventKind m, SunEventKind e, double deg)
		{
			Morning = m;
			Evening = e;
			Deg = deg;
		}
	}

	private static readonly Threshold[] Thresholds =
	{
		new Threshold(SunEventKind.AstronomicalDawn, SunEventKind.AstronomicalDusk, -18.0),
		new Threshold(SunEventKind.NauticalDawn, SunEventKind.NauticalDusk, -12.0),
		new Threshold(SunEventKind.BlueHourDawnStart, SunEventKind.BlueHourDuskEnd, -8.0),
		new Threshold(SunEventKind.CivilDawn, SunEventKind.CivilDusk, -6.0),
		new Threshold(SunEventKind.BlueHourDawnEnd, SunEventKind.BlueHourDuskStart, -4.0),
		new Threshold(SunEventKind.Sunrise, SunEventKind.Sunset, SunriseElevationDeg),
		new Threshold(SunEventKind.GoldenHourDawnEnd, SunEventKind.GoldenHourDuskStart, 6.0),
	};

	/// <summary>The sampling step used to bracket events, in seconds.</summary>
	private const double Step = 600.0;

	private static double Elev(Observer o, double unix, double dt)
	{
		SpaResult r = Spa.Compute(unix, o.Latitude, o.Longitude, o.ElevationM, o.PressureHPa, o.TemperatureC, dt, o.RefractionAtHorizon);
		return r.ElevationGeometric;
	}

	/// <summary>Delta T for the instant (constant across a day).</summary>
	private static double DtFor(double unix)
	{
		return DeltaT.ForDate(SunTime.FromUnixExact(unix));
	}

	private static double Bisect(Func<double, double> f, double a, double b, double fa)
	{
		double lo = a, hi = b, flo = fa;
		for (int i = 0; i < 48; i++)
		{
			double mid = 0.5 * (lo + hi);
			double fm = f(mid);
			if ((fm > 0.0) == (flo > 0.0))
			{
				lo = mid;
				flo = fm;
			}
			else
			{
				hi = mid;
			}
		}
		return 0.5 * (lo + hi);
	}

	/// <summary>Every UTC instant in [startUnix, endUnix) at which the geometric elevation crosses the threshold, with the direction of the crossing. Grazing days (the Sun only just touching the threshold) are found too.</summary>
	public static IReadOnlyList<(double unix, bool rising)> Crossings(Observer o, double startUnix, double endUnix, double thresholdDeg, double? deltaT = null)
	{
		double dt = deltaT ?? DtFor(startUnix);
		int n = (int)Math.Ceiling((endUnix - startUnix) / Step);
		var times = new double[n + 1];
		var f = new double[n + 1];
		for (int i = 0; i <= n; i++)
		{
			times[i] = Math.Min(endUnix, startUnix + i * Step);
			f[i] = Elev(o, times[i], dt) - thresholdDeg;
		}
		return CrossingsFromSamples(o, times, f, thresholdDeg, dt, endUnix);
	}

	private static List<(double unix, bool rising)> CrossingsFromSamples(Observer o, double[] times, double[] f, double thr, double dt, double endUnix)
	{
		var res = new List<(double, bool)>();
		Func<double, double> fn = t => Elev(o, t, dt) - thr;
		for (int i = 0; i < f.Length - 1; i++)
		{
			double a = times[i], b = times[i + 1];
			if (b <= a)
			{
				continue;
			}
			bool sa = f[i] > 0.0, sb = f[i + 1] > 0.0;
			if (sa != sb)
			{
				double t = Bisect(fn, a, b, f[i]);
				if (t < endUnix)
				{
					res.Add((t, sb));
				}
			}
			else if (i + 2 < f.Length && times[i + 2] > times[i + 1])
			{
				// a grazing pass: an extremum between three samples of the same sign that crosses the threshold in between
				bool isMax = f[i + 1] > f[i] && f[i + 1] > f[i + 2];
				bool isMin = f[i + 1] < f[i] && f[i + 1] < f[i + 2];
				if ((isMax && f[i + 1] <= 0.0) || (isMin && f[i + 1] > 0.0))
				{
					double lo = times[i], hi = times[i + 2];
					double sign = isMax ? 1.0 : -1.0;
					for (int k = 0; k < 60; k++)
					{
						double m1 = lo + (hi - lo) / 3.0, m2 = hi - (hi - lo) / 3.0;
						if (sign * fn(m1) < sign * fn(m2))
						{
							lo = m1;
						}
						else
						{
							hi = m2;
						}
					}
					double tx = 0.5 * (lo + hi);
					double fx = fn(tx);
					if ((isMax && fx > 0.0) || (isMin && fx <= 0.0))
					{
						double t1 = Bisect(fn, times[i], tx, f[i]);
						double t2 = Bisect(fn, tx, times[i + 2], fx);
						// the pair is counted once, when the extremum sits in the middle sample's neighbourhood
						if (tx >= times[i + 1] - Step / 2 && tx < times[i + 1] + Step / 2)
						{
							if (t1 < endUnix) res.Add((t1, isMax));
							if (t2 < endUnix) res.Add((t2, !isMax));
						}
					}
				}
			}
		}
		res.Sort((x, y) => x.Item1.CompareTo(y.Item1));
		return res;
	}

	/// <summary>The upper meridian passages ("solar noon") and lower ones ("solar midnight") in the window, from the sign changes of the topocentric hour angle.</summary>
	public static IReadOnlyList<(double unix, bool upper)> Transits(Observer o, double startUnix, double endUnix, double? deltaT = null)
	{
		double dt = deltaT ?? DtFor(startUnix);
		Func<double, double> g = t =>
		{
			SpaResult r = Spa.Compute(t, o.Latitude, o.Longitude, o.ElevationM, o.PressureHPa, o.TemperatureC, dt, o.RefractionAtHorizon);
			double h = Spa.Mod(r.TopocentricHourAngle, 360.0); // [0,360)
			return h > 180.0 ? h - 360.0 : h; // (-180,180]
		};
		var res = new List<(double, bool)>();
		double step = 1800.0;
		int n = (int)Math.Ceiling((endUnix - startUnix) / step);
		double prevT = startUnix, prevG = g(prevT);
		for (int i = 1; i <= n; i++)
		{
			double t = Math.Min(endUnix, startUnix + i * step);
			double gv = g(t);
			if (t > prevT)
			{
				// upper transit: g goes from negative to positive through 0 (not through the +-180 wrap)
				if (prevG < 0.0 && gv >= 0.0 && gv - prevG < 90.0)
				{
					double r = Bisect(g, prevT, t, prevG);
					if (r < endUnix) res.Add((r, true));
				}
				else if (prevG > 90.0 && gv < -90.0)
				{
					// lower transit: g jumps from +180 to -180; find the wrap time by bisecting the unwrapped value
					Func<double, double> u = tt => { double v = g(tt); return v < 0.0 ? v + 360.0 - 180.0 : v - 180.0; };
					double ua = u(prevT);
					double r = Bisect(u, prevT, t, ua);
					if (r < endUnix) res.Add((r, false));
				}
			}
			prevT = t;
			prevG = gv;
		}
		return res;
	}

	/// <summary>All events of one civil day at a place.</summary>
	public static SunDay ForDay(Observer o, ZoneInfo zone, DateTime localDate, double? deltaT = null)
	{
		DateTime date = localDate.Date;
		zone.DayRange(date, out long start, out long end);
		return ForRange(o, zone, date, start, end, deltaT);
	}

	/// <summary>All events in a UTC window, labelled with the civil date given.</summary>
	public static SunDay ForRange(Observer o, ZoneInfo zone, DateTime date, long start, long end, double? deltaT = null)
	{
		double dt = deltaT ?? DtFor(0.5 * (start + end));
		int n = (int)Math.Ceiling((end - start) / Step);
		var times = new double[n + 1];
		var elev = new double[n + 1];
		for (int i = 0; i <= n; i++)
		{
			times[i] = Math.Min(end, start + i * Step);
			elev[i] = Elev(o, times[i], dt);
		}
		var events = new List<SunEvent>();
		Func<double, SunPosition> pos = t => Solar.At(o, t, dt);
		foreach (Threshold th in Thresholds)
		{
			var f = new double[n + 1];
			for (int i = 0; i <= n; i++)
			{
				f[i] = elev[i] - th.Deg;
			}
			foreach (var c in CrossingsFromSamples(o, times, f, th.Deg, dt, end))
			{
				SunPosition p = pos(c.unix);
				events.Add(new SunEvent(c.rising ? th.Morning : th.Evening, c.unix, zone, p.ElevationGeometric, p.Azimuth));
			}
		}
		foreach (var t in Transits(o, start, end, dt))
		{
			SunPosition p = pos(t.unix);
			events.Add(new SunEvent(t.upper ? SunEventKind.SolarNoon : SunEventKind.SolarMidnight, t.unix, zone, p.ElevationGeometric, p.Azimuth));
		}
		events.Sort((a, b) =>
		{
			int r = a.UnixSeconds.CompareTo(b.UnixSeconds);
			return r != 0 ? r : a.Kind.CompareTo(b.Kind);
		});
		// daylight: the time with elevation above the sunrise threshold
		double daylight = 0.0;
		var sun = events.Where(e => e.Kind == SunEventKind.Sunrise || e.Kind == SunEventKind.Sunset).ToList();
		bool above = elev[0] - SunriseElevationDeg > 0.0;
		double cursor = start;
		foreach (SunEvent e in sun)
		{
			if (above)
			{
				daylight += e.UnixSeconds - cursor;
			}
			above = e.Kind == SunEventKind.Sunrise;
			cursor = e.UnixSeconds;
		}
		if (above)
		{
			daylight += end - cursor;
		}
		SunDayState state = sun.Count > 0 ? SunDayState.Normal : (elev[0] - SunriseElevationDeg > 0.0 ? SunDayState.PolarDay : SunDayState.PolarNight);
		double max = elev.Max(), min = elev.Min();
		foreach (SunEvent e in events.Where(e => e.Kind == SunEventKind.SolarNoon))
		{
			max = Math.Max(max, e.ElevationDeg);
		}
		foreach (SunEvent e in events.Where(e => e.Kind == SunEventKind.SolarMidnight))
		{
			min = Math.Min(min, e.ElevationDeg);
		}
		return new SunDay(o, zone, date, start, end, events, state, daylight / 3600.0, max, min);
	}
}
