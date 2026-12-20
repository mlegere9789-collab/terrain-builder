using System;

namespace Terra.Sun;

/// <summary>Delta T = TT - UT1 in seconds, from the Espenak and Meeus polynomials of NASA's "Polynomial Expressions for Delta T"
/// (the same expressions pvlib uses). Past the last observed year the value is a prediction; the error grows with distance from 2025
/// (a few tenths of a second per decade) and moves the Sun by under 0.001 degrees, which is below the accuracy of the SPA.</summary>
public static class DeltaT
{
	/// <summary>Delta T in seconds for a year and a (1-based) month.</summary>
	public static double ForYearMonth(int year, int month)
	{
		double y = year + (month - 0.5) / 12.0;
		return Evaluate(year, y);
	}

	/// <summary>Delta T in seconds for an instant.</summary>
	public static double ForDate(DateTime utc)
	{
		return ForYearMonth(utc.Year, utc.Month);
	}

	private static double P2(double x) => x * x;
	private static double P3(double x) => x * x * x;
	private static double P4(double x) => x * x * x * x;
	private static double P5(double x) => x * x * x * x * x;
	private static double P6(double x) => x * x * x * x * x * x;

	private static double Evaluate(int year, double y)
	{
		if (year < -500)
		{
			return -20.0 + 32.0 * P2((y - 1820.0) / 100.0);
		}
		if (year < 500)
		{
			double u = y / 100.0;
			return 10583.6 - 1014.41 * u + 33.78311 * P2(u) - 5.952053 * P3(u) - 0.1798452 * P4(u) + 0.022174192 * P5(u) + 0.0090316521 * P6(u);
		}
		if (year < 1600)
		{
			double u = (y - 1000.0) / 100.0;
			return 1574.2 - 556.01 * u + 71.23472 * P2(u) + 0.319781 * P3(u) - 0.8503463 * P4(u) - 0.005050998 * P5(u) + 0.0083572073 * P6(u);
		}
		if (year < 1700)
		{
			double t = y - 1600.0;
			return 120.0 - 0.9808 * t - 0.01532 * P2(t) + P3(t) / 7129.0;
		}
		if (year < 1800)
		{
			double t = y - 1700.0;
			return 8.83 + 0.1603 * t - 0.0059285 * P2(t) + 0.00013336 * P3(t) - P4(t) / 1174000.0;
		}
		if (year < 1860)
		{
			double t = y - 1800.0;
			return 13.72 - 0.332447 * t + 0.0068612 * P2(t) + 0.0041116 * P3(t) - 0.00037436 * P4(t) + 0.0000121272 * P5(t) - 0.0000001699 * P6(t) + 0.000000000875 * P6(t) * t;
		}
		if (year < 1900)
		{
			double t = y - 1860.0;
			return 7.62 + 0.5737 * t - 0.251754 * P2(t) + 0.01680668 * P3(t) - 0.0004473624 * P4(t) + P5(t) / 233174.0;
		}
		if (year < 1920)
		{
			double t = y - 1900.0;
			return -2.79 + 1.494119 * t - 0.0598939 * P2(t) + 0.0061966 * P3(t) - 0.000197 * P4(t);
		}
		if (year < 1941)
		{
			double t = y - 1920.0;
			return 21.20 + 0.84493 * t - 0.076100 * P2(t) + 0.0020936 * P3(t);
		}
		if (year < 1961)
		{
			double t = y - 1950.0;
			return 29.07 + 0.407 * t - P2(t) / 233.0 + P3(t) / 2547.0;
		}
		if (year < 1986)
		{
			double t = y - 1975.0;
			return 45.45 + 1.067 * t - P2(t) / 260.0 - P3(t) / 718.0;
		}
		if (year < 2005)
		{
			double t = y - 2000.0;
			return 63.86 + 0.3345 * t - 0.060374 * P2(t) + 0.0017275 * P3(t) + 0.000651814 * P4(t) + 0.00002373599 * P5(t);
		}
		if (year < 2050)
		{
			double t = y - 2000.0;
			return 62.92 + 0.32217 * t + 0.005589 * P2(t);
		}
		if (year < 2150)
		{
			return -20.0 + 32.0 * P2((y - 1820.0) / 100.0) - 0.5628 * (2150.0 - y);
		}
		return -20.0 + 32.0 * P2((y - 1820.0) / 100.0);
	}
}
