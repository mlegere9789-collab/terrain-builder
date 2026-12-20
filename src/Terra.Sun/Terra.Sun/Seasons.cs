using System;
using System.Collections.Generic;

namespace Terra.Sun;

/// <summary>The four moments of the year defined by the Sun's apparent ecliptic longitude.</summary>
public enum SolarTerm
{
	/// <summary>Longitude 0: the March equinox.</summary>
	MarchEquinox,
	/// <summary>Longitude 90: the June solstice.</summary>
	JuneSolstice,
	/// <summary>Longitude 180: the September equinox.</summary>
	SeptemberEquinox,
	/// <summary>Longitude 270: the December solstice.</summary>
	DecemberSolstice,
}

/// <summary>The season that starts at a solar term, named for the hemisphere of the observer.</summary>
public enum Season
{
	Spring,
	Summer,
	Autumn,
	Winter,
}

/// <summary>One solstice or equinox.</summary>
public sealed class SeasonEvent
{
	public SolarTerm Term { get; }
	/// <summary>UTC instant, Unix seconds.</summary>
	public double UnixSeconds { get; }
	public DateTime Utc { get; }
	/// <summary>The season that begins here for the hemisphere asked for (March equinox = spring in the north, autumn in the south).</summary>
	public Season BeginsSeason { get; }

	internal SeasonEvent(SolarTerm term, double unix, Season s)
	{
		Term = term;
		UnixSeconds = unix;
		Utc = SunTime.FromUnix((long)Math.Round(unix));
		BeginsSeason = s;
	}

	/// <summary>True for the two solstices.</summary>
	public bool IsSolstice => Term == SolarTerm.JuneSolstice || Term == SolarTerm.DecemberSolstice;
}

/// <summary>Astronomical seasons for any latitude. The southern hemisphere has the opposite seasons: the December solstice is its summer solstice.</summary>
public static class Seasons
{
	/// <summary>The season that begins at a term in the northern (true) or southern (false) hemisphere.</summary>
	public static Season BeginsAt(SolarTerm term, bool northern)
	{
		int i = (int)term; // 0 = March
		int north = i; // Spring, Summer, Autumn, Winter
		return (Season)(northern ? north : (north + 2) % 4);
	}

	/// <summary>The hemisphere used for a latitude: the equator counts as northern, as is customary.</summary>
	public static bool IsNorthern(double latitude)
	{
		return latitude >= 0.0;
	}

	private static double TargetLongitude(SolarTerm t) => 90.0 * (int)t;

	/// <summary>The UTC instant (Unix seconds) at which the apparent longitude of the Sun reaches the term, in the given year. Solved to a few milliseconds from the SPA longitude (accuracy of the SPA: 0.0003 degrees, about 30 seconds).</summary>
	public static double TermInstant(int year, SolarTerm term)
	{
		// the approximate date of each term, then a bracketed secant search on the signed longitude difference
		int[] month = { 3, 6, 9, 12 };
		double guess = SunTime.ToUnixExact(new DateTime(year, month[(int)term], 20, 12, 0, 0));
		double target = TargetLongitude(term);
		double dt = DeltaT.ForYearMonth(year, month[(int)term]);
		Func<double, double> f = t =>
		{
			double d = Spa.ApparentLongitude(t, dt) - target;
			d = d - 360.0 * Math.Floor((d + 180.0) / 360.0);
			return d;
		};
		double a = guess - 4 * 86400.0, b = guess + 4 * 86400.0;
		double fa = f(a), fb = f(b);
		for (int i = 0; i < 60; i++)
		{
			double m = 0.5 * (a + b);
			double fm = f(m);
			if ((fm > 0) == (fa > 0))
			{
				a = m;
				fa = fm;
			}
			else
			{
				b = m;
				fb = fm;
			}
		}
		return 0.5 * (a + b);
	}

	/// <summary>The four solar terms of a year in time order, with the season each begins for the hemisphere of the latitude.</summary>
	public static IReadOnlyList<SeasonEvent> Year(int year, double latitude)
	{
		bool north = IsNorthern(latitude);
		var list = new List<SeasonEvent>();
		for (int i = 0; i < 4; i++)
		{
			var term = (SolarTerm)i;
			list.Add(new SeasonEvent(term, TermInstant(year, term), BeginsAt(term, north)));
		}
		return list;
	}

	/// <summary>The astronomical season at an instant for the hemisphere of the latitude.</summary>
	public static Season At(DateTime utc, double latitude)
	{
		double t = SunTime.ToUnixExact(utc);
		bool north = IsNorthern(latitude);
		// the last term before t is among the terms of this year and the previous year's December solstice
		SeasonEvent last = null;
		foreach (int y in new[] { utc.Year - 1, utc.Year })
		{
			foreach (SeasonEvent e in Year(y, latitude))
			{
				if (e.UnixSeconds <= t && (last == null || e.UnixSeconds > last.UnixSeconds))
				{
					last = e;
				}
			}
		}
		return last == null ? BeginsAt(SolarTerm.DecemberSolstice, north) : last.BeginsSeason;
	}

	/// <summary>The two dates (UTC instants) in a year on which the Sun is at the zenith at noon for a place in the tropics, or an empty list outside the tropics. The declination is solved to equal the latitude.</summary>
	public static IReadOnlyList<double> ZenithPassages(int year, double latitude)
	{
		var res = new List<double>();
		if (Math.Abs(latitude) > 23.5)
		{
			return res;
		}
		double start = SunTime.ToUnixExact(new DateTime(year, 1, 1));
		double end = SunTime.ToUnixExact(new DateTime(year + 1, 1, 1));
		double dt = DeltaT.ForYearMonth(year, 6);
		Func<double, double> f = t => Spa.Compute(t, 0, 0, 0, 0, 0, dt).Declination - latitude;
		double prevT = start, prevF = f(start);
		for (double t = start + 86400.0; t <= end; t += 86400.0)
		{
			double v = f(t);
			if ((prevF > 0) != (v > 0))
			{
				double a = prevT, b = t, fa = prevF;
				for (int i = 0; i < 50; i++)
				{
					double m = 0.5 * (a + b), fm = f(m);
					if ((fm > 0) == (fa > 0))
					{
						a = m;
						fa = fm;
					}
					else
					{
						b = m;
					}
				}
				res.Add(0.5 * (a + b));
			}
			prevT = t;
			prevF = v;
		}
		return res;
	}
}
