using System;
using System.Globalization;

namespace Terra.AnyPlace;

/// <summary>Small numeric helpers that exist on every target framework (no Math.Clamp, no double.IsFinite).</summary>
internal static class Num
{
	public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static double Clamp(double v, double lo, double hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static int Clamp(int v, int lo, int hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static bool Finite(double v)
	{
		return !double.IsNaN(v) && !double.IsInfinity(v);
	}

	public static string F(double v, int d)
	{
		return v.ToString("F" + d.ToString(Inv), Inv);
	}

	/// <summary>Longitude wrapped to [-180, 180).</summary>
	public static double WrapLon(double lon)
	{
		if (!Finite(lon))
		{
			return lon;
		}
		double r = (lon + 180.0) % 360.0;
		if (r < 0.0)
		{
			r += 360.0;
		}
		return r - 180.0;
	}

	public static double Rad(double deg)
	{
		return deg * Math.PI / 180.0;
	}
}
