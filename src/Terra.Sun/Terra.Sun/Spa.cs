using System;

namespace Terra.Sun;

/// <summary>Everything the NREL Solar Position Algorithm computes for one instant and one observer.
/// Angles are degrees; azimuth is measured clockwise from true north (0 = N, 90 = E).</summary>
public sealed class SpaResult
{
	/// <summary>Julian day (UT).</summary>
	public double JulianDay { get; internal set; }
	/// <summary>Earth-Sun distance in astronomical units.</summary>
	public double DistanceAu { get; internal set; }
	/// <summary>Apparent geocentric right ascension of the Sun.</summary>
	public double RightAscension { get; internal set; }
	/// <summary>Geocentric declination of the Sun.</summary>
	public double Declination { get; internal set; }
	/// <summary>Apparent sidereal time at Greenwich.</summary>
	public double ApparentSiderealTime { get; internal set; }
	/// <summary>Apparent ecliptic longitude of the Sun (lambda).</summary>
	public double ApparentLongitude { get; internal set; }
	/// <summary>Topocentric hour angle H', west positive from the meridian.</summary>
	public double TopocentricHourAngle { get; internal set; }
	/// <summary>Topocentric declination.</summary>
	public double TopocentricDeclination { get; internal set; }
	/// <summary>Topocentric elevation without atmospheric refraction.</summary>
	public double ElevationGeometric { get; internal set; }
	/// <summary>Topocentric elevation with atmospheric refraction.</summary>
	public double ElevationApparent { get; internal set; }
	/// <summary>Zenith angle without refraction.</summary>
	public double ZenithGeometric => 90.0 - ElevationGeometric;
	/// <summary>Zenith angle with refraction.</summary>
	public double ZenithApparent => 90.0 - ElevationApparent;
	/// <summary>Topocentric azimuth, clockwise from north.</summary>
	public double Azimuth { get; internal set; }
	/// <summary>Equation of time in minutes.</summary>
	public double EquationOfTimeMinutes { get; internal set; }
}

/// <summary>NREL SPA (Reda and Andreas, Solar Energy 76, 2004, with the 2007 corrigendum), valid for the years -2000 to 6000,
/// uncertainty +-0.0003 degrees. This is a clean C# implementation written for Terrain Builder; it is checked against pvlib's spa module to 1e-8 degrees.</summary>
public static class Spa
{
	public const double DefaultAtmosphericRefraction = 0.5667;

	private const double Deg2Rad = Math.PI / 180.0;
	private const double Rad2Deg = 180.0 / Math.PI;

	internal static double Mod(double x, double m)
	{
		double r = x % m;
		if (r != 0.0 && (r < 0.0) != (m < 0.0))
		{
			r += m;
		}
		return r;
	}

	private static double SumCos(double[] t, double x)
	{
		double s = 0.0;
		for (int i = 0; i < t.Length; i += 3)
		{
			s += t[i] * Math.Cos(t[i + 1] + t[i + 2] * x);
		}
		return s;
	}

	/// <summary>Julian day of a Unix time in seconds.</summary>
	public static double JulianDayOf(double unixSeconds)
	{
		return unixSeconds / 86400.0 + 2440587.5;
	}

	private static double Pow(double x, int n)
	{
		double r = 1.0;
		for (int i = 0; i < n; i++)
		{
			r *= x;
		}
		return r;
	}

	/// <summary>Heliocentric radius vector (Earth-Sun distance, AU) for a Julian ephemeris millennium.</summary>
	internal static double RadiusVector(double jme)
	{
		double r0 = SumCos(SpaTables.R0, jme), r1 = SumCos(SpaTables.R1, jme), r2 = SumCos(SpaTables.R2, jme);
		double r3 = SumCos(SpaTables.R3, jme), r4 = SumCos(SpaTables.R4, jme);
		return (r0 + r1 * jme + r2 * Pow(jme, 2) + r3 * Pow(jme, 3) + r4 * Pow(jme, 4)) / 1e8;
	}

	private static double HeliocentricLongitude(double jme)
	{
		double l0 = SumCos(SpaTables.L0, jme), l1 = SumCos(SpaTables.L1, jme), l2 = SumCos(SpaTables.L2, jme);
		double l3 = SumCos(SpaTables.L3, jme), l4 = SumCos(SpaTables.L4, jme), l5 = SumCos(SpaTables.L5, jme);
		double rad = (l0 + l1 * jme + l2 * Pow(jme, 2) + l3 * Pow(jme, 3) + l4 * Pow(jme, 4) + l5 * Pow(jme, 5)) / 1e8;
		return Mod(rad * Rad2Deg, 360.0);
	}

	private static double HeliocentricLatitude(double jme)
	{
		double b0 = SumCos(SpaTables.B0, jme), b1 = SumCos(SpaTables.B1, jme);
		return (b0 + b1 * jme) / 1e8 * Rad2Deg;
	}

	private static void Nutation(double jce, out double dPsi, out double dEps)
	{
		double x0 = 297.85036 + 445267.111480 * jce - 0.0019142 * jce * jce + jce * jce * jce / 189474.0;
		double x1 = 357.52772 + 35999.050340 * jce - 0.0001603 * jce * jce - jce * jce * jce / 300000.0;
		double x2 = 134.96298 + 477198.867398 * jce + 0.0086972 * jce * jce + jce * jce * jce / 56250.0;
		double x3 = 93.27191 + 483202.017538 * jce - 0.0036825 * jce * jce + jce * jce * jce / 327270.0;
		double x4 = 125.04452 - 1934.136261 * jce + 0.0020708 * jce * jce + jce * jce * jce / 450000.0;
		double sp = 0.0, se = 0.0;
		double[] y = SpaTables.NutationY, abcd = SpaTables.NutationAbcd;
		for (int row = 0; row < SpaTables.NutationRows; row++)
		{
			double arg = (y[5 * row] * x0 + y[5 * row + 1] * x1 + y[5 * row + 2] * x2 + y[5 * row + 3] * x3 + y[5 * row + 4] * x4) * Deg2Rad;
			sp += (abcd[4 * row] + abcd[4 * row + 1] * jce) * Math.Sin(arg);
			se += (abcd[4 * row + 2] + abcd[4 * row + 3] * jce) * Math.Cos(arg);
		}
		dPsi = sp / 36000000.0;
		dEps = se / 36000000.0;
	}

	/// <summary>Apparent sidereal time at Greenwich (v), apparent right ascension (alpha) and declination (delta) of the Sun, as the SPA sunrise/sunset step needs them.</summary>
	public static void Equatorial(double unixSeconds, double deltaT, out double siderealTime, out double rightAscension, out double declination)
	{
		Core(unixSeconds, deltaT, out _, out _, out _, out siderealTime, out rightAscension, out declination, out _, out _, out _);
	}

	private static void Core(double unix, double deltaT, out double jd, out double radius, out double lambda, out double v, out double alpha, out double delta, out double eps, out double dPsi, out double eot)
	{
		jd = JulianDayOf(unix);
		double jde = jd + deltaT / 86400.0;
		double jc = (jd - 2451545.0) / 36525.0;
		double jce = (jde - 2451545.0) / 36525.0;
		double jme = jce / 10.0;
		radius = RadiusVector(jme);
		double L = HeliocentricLongitude(jme);
		double B = HeliocentricLatitude(jme);
		double theta = Mod(L + 180.0, 360.0);
		double beta = -B;
		Nutation(jce, out dPsi, out double dEps);
		double u = jme / 10.0;
		double e0 = 84381.448 - 4680.93 * u - 1.55 * Pow(u, 2) + 1999.25 * Pow(u, 3) - 51.38 * Pow(u, 4) - 249.67 * Pow(u, 5)
			- 39.05 * Pow(u, 6) + 7.12 * Pow(u, 7) + 27.87 * Pow(u, 8) + 5.79 * Pow(u, 9) + 2.45 * Pow(u, 10);
		eps = e0 / 3600.0 + dEps;
		double tau = -20.4898 / (3600.0 * radius);
		lambda = theta + dPsi + tau;
		double v0 = Mod(280.46061837 + 360.98564736629 * (jd - 2451545.0) + 0.000387933 * jc * jc - jc * jc * jc / 38710000.0, 360.0);
		v = v0 + dPsi * Math.Cos(eps * Deg2Rad);
		double epsRad = eps * Deg2Rad, lamRad = lambda * Deg2Rad;
		double num = Math.Sin(lamRad) * Math.Cos(epsRad) - Math.Tan(beta * Deg2Rad) * Math.Sin(epsRad);
		alpha = Mod(Math.Atan2(num, Math.Cos(lamRad)) * Rad2Deg, 360.0);
		delta = Math.Asin(Math.Sin(beta * Deg2Rad) * Math.Cos(epsRad) + Math.Cos(beta * Deg2Rad) * Math.Sin(epsRad) * Math.Sin(lamRad)) * Rad2Deg;
		double m = 280.4664567 + 360007.6982779 * jme + 0.03032028 * jme * jme + Pow(jme, 3) / 49931.0 - Pow(jme, 4) / 15300.0 - Pow(jme, 5) / 2000000.0;
		double e = Mod(m - 0.0057183 - alpha + dPsi * Math.Cos(epsRad), 360.0) * 4.0;
		if (e > 20.0)
		{
			e -= 1440.0;
		}
		else if (e < -20.0)
		{
			e += 1440.0;
		}
		eot = e;
	}

	/// <summary>Earth-Sun distance in astronomical units.</summary>
	public static double EarthSunDistanceAu(double unixSeconds, double deltaT)
	{
		double jde = JulianDayOf(unixSeconds) + deltaT / 86400.0;
		return RadiusVector((jde - 2451545.0) / 36525.0 / 10.0);
	}

	/// <summary>Apparent ecliptic longitude of the Sun in degrees [0,360) (used to find solstices and equinoxes).</summary>
	public static double ApparentLongitude(double unixSeconds, double deltaT)
	{
		Core(unixSeconds, deltaT, out _, out _, out double lambda, out _, out _, out _, out _, out _, out _);
		return Mod(lambda, 360.0);
	}

	/// <summary>Full SPA for one instant.</summary>
	/// <param name="unixSeconds">Seconds since 1970-01-01T00:00:00Z (may be fractional).</param>
	/// <param name="latitude">Degrees north.</param>
	/// <param name="longitude">Degrees east.</param>
	/// <param name="elevationM">Observer height above sea level, metres.</param>
	/// <param name="pressureHPa">Local pressure, hectopascal (millibar).</param>
	/// <param name="temperatureC">Local temperature, degrees Celsius.</param>
	/// <param name="deltaT">TT minus UT in seconds.</param>
	/// <param name="atmosRefract">Refraction at sunrise and sunset in degrees (0.5667 in the SPA paper).</param>
	public static SpaResult Compute(double unixSeconds, double latitude, double longitude, double elevationM, double pressureHPa, double temperatureC, double deltaT, double atmosRefract = DefaultAtmosphericRefraction)
	{
		Core(unixSeconds, deltaT, out double jd, out double R, out double lambda, out double v, out double alpha, out double delta, out double eps, out double dPsi, out double eot);
		double H = Mod(v + longitude - alpha, 360.0);
		double xi = 8.794 / (3600.0 * R);
		double uu = Math.Atan(0.99664719 * Math.Tan(latitude * Deg2Rad));
		double x = Math.Cos(uu) + elevationM / 6378140.0 * Math.Cos(latitude * Deg2Rad);
		double y = 0.99664719 * Math.Sin(uu) + elevationM / 6378140.0 * Math.Sin(latitude * Deg2Rad);
		double xiRad = xi * Deg2Rad, hRad = H * Deg2Rad, deltaRad = delta * Deg2Rad;
		double dAlpha = Math.Atan2(-x * Math.Sin(xiRad) * Math.Sin(hRad), Math.Cos(deltaRad) - x * Math.Sin(xiRad) * Math.Cos(hRad)) * Rad2Deg;
		double deltaP = Math.Atan2((Math.Sin(deltaRad) - y * Math.Sin(xiRad)) * Math.Cos(dAlpha * Deg2Rad), Math.Cos(deltaRad) - x * Math.Sin(xiRad) * Math.Cos(hRad)) * Rad2Deg;
		double hP = H - dAlpha;
		double latRad = latitude * Deg2Rad;
		double e0 = Math.Asin(Math.Sin(latRad) * Math.Sin(deltaP * Deg2Rad) + Math.Cos(latRad) * Math.Cos(deltaP * Deg2Rad) * Math.Cos(hP * Deg2Rad)) * Rad2Deg;
		double refr = 0.0;
		if (e0 >= -(0.26667 + atmosRefract))
		{
			refr = pressureHPa / 1010.0 * (283.0 / (273.0 + temperatureC)) * 1.02 / (60.0 * Math.Tan((e0 + 10.3 / (e0 + 5.11)) * Deg2Rad));
		}
		double gamma = Mod(Math.Atan2(Math.Sin(hP * Deg2Rad), Math.Cos(hP * Deg2Rad) * Math.Sin(latRad) - Math.Tan(deltaP * Deg2Rad) * Math.Cos(latRad)) * Rad2Deg, 360.0);
		return new SpaResult
		{
			JulianDay = jd,
			DistanceAu = R,
			RightAscension = alpha,
			Declination = delta,
			ApparentSiderealTime = v,
			ApparentLongitude = Mod(lambda, 360.0),
			TopocentricHourAngle = hP,
			TopocentricDeclination = deltaP,
			ElevationGeometric = e0,
			ElevationApparent = e0 + refr,
			Azimuth = Mod(gamma + 180.0, 360.0),
			EquationOfTimeMinutes = eot,
		};
	}
}
