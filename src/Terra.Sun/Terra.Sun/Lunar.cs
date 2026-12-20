using System;

namespace Terra.Sun;

/// <summary>The Moon in the sky at one instant, with its phase.</summary>
public sealed class MoonPosition
{
	/// <summary>Azimuth in degrees clockwise from true north (topocentric: seen from the observer, parallax included).</summary>
	public double Azimuth { get; internal set; }

	/// <summary>Elevation above the horizon in degrees without refraction (topocentric).</summary>
	public double ElevationGeometric { get; internal set; }

	/// <summary>Elevation with atmospheric refraction.</summary>
	public double Elevation { get; internal set; }

	/// <summary>Distance from the centre of the Earth in kilometres.</summary>
	public double DistanceKm { get; internal set; }

	/// <summary>Share of the disc that is lit, 0 (new) to 1 (full).</summary>
	public double IlluminatedFraction { get; internal set; }

	/// <summary>The angle Sun-Moon-Earth in degrees: 0 at full moon, 180 at new moon.</summary>
	public double PhaseAngleDeg { get; internal set; }

	/// <summary>Angle between the Moon and the Sun as seen from the Earth, 0 to 180 degrees.</summary>
	public double ElongationDeg { get; internal set; }

	/// <summary>Geocentric ecliptic longitude and latitude (degrees, mean equinox of the date), right ascension and declination (degrees).</summary>
	public double EclipticLongitude { get; internal set; }

	public double EclipticLatitude { get; internal set; }

	public double RightAscension { get; internal set; }

	public double Declination { get; internal set; }

	/// <summary>True while the Moon's centre is above the horizon.</summary>
	public bool IsUp => ElevationGeometric > 0.0;
}

/// <summary>
/// The Moon's position and phase for any place and time: the main terms of Meeus' lunar theory (Astronomical Algorithms, chapter 47: 60 terms of longitude, 30 of latitude, 18 of distance and
/// the additive terms), the parallax of chapter 40 and the phase of chapter 48. The position is good to about 0.1 degree and the phase to a few hundredths of the lit fraction, which is all a
/// picture needs; it is not a replacement for an ephemeris. The Sun used for the phase comes from the low-precision formulae of chapter 25.
/// </summary>
public static class Lunar
{
	private const double Rad = Math.PI / 180.0;

	// D, M, M', F multipliers and the longitude coefficient (1e-6 degree) and the distance coefficient (1e-3 km, cosine); the first 60 terms of Meeus table 47.A
	private static readonly double[] LonTerms =
	{
		0, 0, 1, 0, 6288774, -20905355,
		2, 0, -1, 0, 1274027, -3699111,
		2, 0, 0, 0, 658314, -2955968,
		0, 0, 2, 0, 213618, -569925,
		0, 1, 0, 0, -185116, 48888,
		0, 0, 0, 2, -114332, -3149,
		2, 0, -2, 0, 58793, 246158,
		2, -1, -1, 0, 57066, -152138,
		2, 0, 1, 0, 53322, -170733,
		2, -1, 0, 0, 45758, -204586,
		0, 1, -1, 0, -40923, -129620,
		1, 0, 0, 0, -34720, 108743,
		0, 1, 1, 0, -30383, 104755,
		2, 0, 0, -2, 15327, 10321,
		0, 0, 1, 2, -12528, 0,
		0, 0, 1, -2, 10980, 79661,
		4, 0, -1, 0, 10675, -34782,
		0, 0, 3, 0, 10034, -23210,
		4, 0, -2, 0, 8548, -21636,
		2, 1, -1, 0, -7888, 24208,
		2, 1, 0, 0, -6766, 30824,
		1, 0, -1, 0, -5163, -8379,
		1, 1, 0, 0, 4987, -16675,
		2, -1, 1, 0, 4036, -12831,
		2, 0, 2, 0, 3994, -10445,
		4, 0, 0, 0, 3861, -11650,
		2, 0, -3, 0, 3665, 14403,
		0, 1, -2, 0, -2689, -7003,
		2, 0, -1, 2, -2602, 0,
		2, -1, -2, 0, 2390, 10056,
		1, 0, 1, 0, -2348, 6322,
		2, -2, 0, 0, 2236, -9884,
		0, 1, 2, 0, -2120, 5751,
		0, 2, 0, 0, -2069, 0,
		2, -2, -1, 0, 2048, -4950,
		2, 0, 1, -2, -1773, 4130,
		2, 0, 0, 2, -1595, 0,
		4, -1, -1, 0, 1215, -3958,
		0, 0, 2, 2, -1110, 0,
		3, 0, -1, 0, -892, 3258,
		2, 1, 1, 0, -810, 2616,
		4, -1, -2, 0, 759, -1897,
		0, 2, -1, 0, -713, -2117,
		2, 2, -1, 0, -700, 2354,
		2, 1, -2, 0, 691, 0,
		2, -1, 0, -2, 596, 0,
		4, 0, 1, 0, 549, -1423,
		0, 0, 4, 0, 537, -1117,
		4, -1, 0, 0, 520, -1571,
		1, 0, -2, 0, -487, -1739,
		2, 1, 0, -2, -399, 0,
		0, 0, 2, -2, -381, -4421,
		1, 1, 1, 0, 351, 0,
		3, 0, -2, 0, -340, 0,
		4, 0, -3, 0, 330, 0,
		2, -1, 2, 0, 327, 0,
		0, 2, 1, 0, -323, 1165,
		1, 1, -1, 0, 299, 0,
		2, 0, 3, 0, 294, 0,
		2, 0, -1, -2, 0, 8752,
	};

	// D, M, M', F multipliers and the latitude coefficient (1e-6 degree): the first 30 terms of Meeus table 47.B
	private static readonly double[] LatTerms =
	{
		0, 0, 0, 1, 5128122,
		0, 0, 1, 1, 280602,
		0, 0, 1, -1, 277693,
		2, 0, 0, -1, 173237,
		2, 0, -1, 1, 55413,
		2, 0, -1, -1, 46271,
		2, 0, 0, 1, 32573,
		0, 0, 2, 1, 17198,
		2, 0, 1, -1, 9266,
		0, 0, 2, -1, 8822,
		2, -1, 0, -1, 8216,
		2, 0, -2, -1, 4324,
		2, 0, 1, 1, 4200,
		2, 1, 0, -1, -3359,
		2, -1, -1, 1, 2463,
		2, -1, 0, 1, 2211,
		2, -1, -1, -1, 2065,
		0, 1, -1, -1, -1870,
		4, 0, -1, -1, 1828,
		0, 1, 0, 1, -1794,
		0, 0, 0, 3, -1749,
		0, 1, -1, 1, -1565,
		1, 0, 0, 1, -1491,
		0, 1, 1, 1, -1475,
		0, 1, 1, -1, -1410,
		0, 1, 0, -1, -1344,
		1, 0, 0, -1, -1335,
		0, 0, 3, 1, 1107,
		4, 0, 0, -1, 1021,
		4, 0, -1, 1, 833,
	};

	private static double Norm360(double d)
	{
		d %= 360.0;
		return d < 0.0 ? d + 360.0 : d;
	}

	/// <summary>The Moon's place and phase seen from an observer at a UTC instant (Unix seconds).</summary>
	public static MoonPosition At(Observer o, double unixSeconds, double? deltaT = null)
	{
		double dt = deltaT ?? DeltaT.ForDate(SunTime.FromUnixExact(unixSeconds));
		double jd = Spa.JulianDayOf(unixSeconds);
		double jde = jd + dt / 86400.0;
		double T = (jde - 2451545.0) / 36525.0;
		double T2 = T * T, T3 = T2 * T, T4 = T3 * T;
		double Lp = Norm360(218.3164477 + 481267.88123421 * T - 0.0015786 * T2 + T3 / 538841.0 - T4 / 65194000.0);
		double D = Norm360(297.8501921 + 445267.1114034 * T - 0.0018819 * T2 + T3 / 545868.0 - T4 / 113065000.0) * Rad;
		double M = Norm360(357.5291092 + 35999.0502909 * T - 0.0001536 * T2 + T3 / 24490000.0) * Rad;
		double Mp = Norm360(134.9633964 + 477198.8675055 * T + 0.0087414 * T2 + T3 / 69699.0 - T4 / 14712000.0) * Rad;
		double F = Norm360(93.2720950 + 483202.0175233 * T - 0.0036539 * T2 - T3 / 3526000.0 + T4 / 863310000.0) * Rad;
		double A1 = Norm360(119.75 + 131.849 * T) * Rad;
		double A2 = Norm360(53.09 + 479264.290 * T) * Rad;
		double A3 = Norm360(313.45 + 481266.484 * T) * Rad;
		double E = 1.0 - 0.002516 * T - 0.0000074 * T2;
		double sl = 0.0, sr = 0.0, sb = 0.0;
		for (int i = 0; i < LonTerms.Length; i += 6)
		{
			double arg = LonTerms[i] * D + LonTerms[i + 1] * M + LonTerms[i + 2] * Mp + LonTerms[i + 3] * F;
			double ef = Math.Abs(LonTerms[i + 1]) == 1.0 ? E : (Math.Abs(LonTerms[i + 1]) == 2.0 ? E * E : 1.0);
			sl += LonTerms[i + 4] * ef * Math.Sin(arg);
			sr += LonTerms[i + 5] * ef * Math.Cos(arg);
		}
		for (int i = 0; i < LatTerms.Length; i += 5)
		{
			double arg = LatTerms[i] * D + LatTerms[i + 1] * M + LatTerms[i + 2] * Mp + LatTerms[i + 3] * F;
			double ef = Math.Abs(LatTerms[i + 1]) == 1.0 ? E : (Math.Abs(LatTerms[i + 1]) == 2.0 ? E * E : 1.0);
			sb += LatTerms[i + 4] * ef * Math.Sin(arg);
		}
		sl += 3958.0 * Math.Sin(A1) + 1962.0 * Math.Sin(Lp * Rad - F) + 318.0 * Math.Sin(A2);
		sb += -2235.0 * Math.Sin(Lp * Rad) + 382.0 * Math.Sin(A3) + 175.0 * Math.Sin(A1 - F) + 175.0 * Math.Sin(A1 + F) + 127.0 * Math.Sin(Lp * Rad - Mp) - 115.0 * Math.Sin(Lp * Rad + Mp);
		double lambda = Norm360(Lp + sl / 1e6);
		double beta = sb / 1e6;
		double delta = 385000.56 + sr / 1000.0;
		double eps = (23.439291 - 0.0130042 * T) * Rad;
		double lr = lambda * Rad, br = beta * Rad;
		double ra = Math.Atan2(Math.Sin(lr) * Math.Cos(eps) - Math.Tan(br) * Math.Sin(eps), Math.Cos(lr));
		double dec = Math.Asin(Math.Sin(br) * Math.Cos(eps) + Math.Cos(br) * Math.Sin(eps) * Math.Sin(lr));
		// the Sun (Meeus chapter 25, low precision): ecliptic longitude and distance
		double L0 = Norm360(280.46646 + 36000.76983 * T + 0.0003032 * T2);
		double Ms = Norm360(357.52911 + 35999.05029 * T - 0.0001537 * T2) * Rad;
		double C = (1.914602 - 0.004817 * T - 0.000014 * T2) * Math.Sin(Ms) + (0.019993 - 0.000101 * T) * Math.Sin(2 * Ms) + 0.000289 * Math.Sin(3 * Ms);
		double ls = Norm360(L0 + C);
		double ecc = 0.016708634 - 0.000042037 * T - 0.0000001267 * T2;
		double nu = Ms + C * Rad;
		double rAu = 1.000001018 * (1.0 - ecc * ecc) / (1.0 + ecc * Math.Cos(nu));
		double rKm = rAu * 149597870.7;
		double cosPsi = Math.Cos(br) * Math.Cos(lr - ls * Rad);
		double psi = Math.Acos(Math.Max(-1.0, Math.Min(1.0, cosPsi)));
		double phase = Math.Atan2(rKm * Math.Sin(psi), delta - rKm * Math.Cos(psi));
		MoonPosition p = new MoonPosition();
		p.EclipticLongitude = lambda;
		p.EclipticLatitude = beta;
		p.RightAscension = Norm360(ra / Rad);
		p.Declination = dec / Rad;
		p.DistanceKm = delta;
		p.ElongationDeg = psi / Rad;
		p.PhaseAngleDeg = phase / Rad;
		p.IlluminatedFraction = (1.0 + Math.Cos(phase)) / 2.0;
		// local hour angle: Greenwich mean sidereal time (Meeus 12.4) plus the longitude east
		double tdays = jd - 2451545.0;
		double tj = tdays / 36525.0;
		double gmst = Norm360(280.46061837 + 360.98564736629 * tdays + 0.000387933 * tj * tj - tj * tj * tj / 38710000.0);
		double H = (gmst + o.Longitude) * Rad - ra;
		// topocentric correction for the parallax (Meeus chapter 40)
		double phi = o.Latitude * Rad;
		double u = Math.Atan(0.99664719 * Math.Tan(phi));
		double hm = o.ElevationM / 6378140.0;
		double rhoSin = 0.99664719 * Math.Sin(u) + hm * Math.Sin(phi);
		double rhoCos = Math.Cos(u) + hm * Math.Cos(phi);
		double sinPi = 6378.14 / delta;
		double dAlpha = Math.Atan2(-rhoCos * sinPi * Math.Sin(H), Math.Cos(dec) - rhoCos * sinPi * Math.Cos(H));
		double decT = Math.Atan2((Math.Sin(dec) - rhoSin * sinPi) * Math.Cos(dAlpha), Math.Cos(dec) - rhoCos * sinPi * Math.Cos(H));
		double Ht = H - dAlpha;
		double sinAlt = Math.Sin(phi) * Math.Sin(decT) + Math.Cos(phi) * Math.Cos(decT) * Math.Cos(Ht);
		double alt = Math.Asin(Math.Max(-1.0, Math.Min(1.0, sinAlt)));
		double az = Math.Atan2(Math.Sin(Ht), Math.Cos(Ht) * Math.Sin(phi) - Math.Tan(decT) * Math.Cos(phi)) / Rad + 180.0;
		p.Azimuth = Norm360(az);
		p.ElevationGeometric = alt / Rad;
		p.Elevation = p.ElevationGeometric + Refraction(p.ElevationGeometric, o);
		return p;
	}

	/// <summary>The Moon at a UTC DateTime.</summary>
	public static MoonPosition At(Observer o, DateTime utc, double? deltaT = null)
	{
		return At(o, SunTime.ToUnixExact(utc), deltaT);
	}

	/// <summary>Atmospheric refraction in degrees for a geometric elevation (Saemundsson's formula with the pressure and temperature of the observer); 0 well below the horizon.</summary>
	private static double Refraction(double h, Observer o)
	{
		if (h < -1.0)
		{
			return 0.0;
		}
		double r = 1.02 / Math.Tan((h + 10.3 / (h + 5.11)) * Rad) / 60.0;
		return r * (o.PressureHPa / 1010.0) * (283.0 / (273.0 + o.TemperatureC));
	}
}
