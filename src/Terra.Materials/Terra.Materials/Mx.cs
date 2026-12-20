using System;
using System.Globalization;

namespace Terra.Materials;

/// <summary>Small numeric helpers that behave the same on every .NET target (no Math.Clamp, no IsFinite).</summary>
internal static class Mx
{
	public static double Clamp(double v, double lo, double hi)
	{
		if (double.IsNaN(v))
		{
			return lo;
		}
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static int Clamp(int v, int lo, int hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static double Sat(double v)
	{
		return Clamp(v, 0.0, 1.0);
	}

	public static double Lerp(double a, double b, double t)
	{
		return a + (b - a) * t;
	}

	public static double Smooth(double e0, double e1, double x)
	{
		if (e1 <= e0)
		{
			return x < e0 ? 0.0 : 1.0;
		}
		double t = Sat((x - e0) / (e1 - e0));
		return t * t * (3.0 - 2.0 * t);
	}

	public static double Quintic(double t)
	{
		return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
	}

	public static bool Finite(double v)
	{
		return !double.IsNaN(v) && !double.IsInfinity(v);
	}

	public static double Wrap01(double v)
	{
		double r = v - Math.Floor(v);
		return r >= 1.0 ? 0.0 : r;
	}

	public static int Mod(int a, int n)
	{
		int r = a % n;
		return r < 0 ? r + n : r;
	}

	public static string Inv(double v, string format = "0.######")
	{
		return v.ToString(format, CultureInfo.InvariantCulture);
	}

	public static byte ToByte(double v01)
	{
		return (byte)(int)Math.Round(Sat(v01) * 255.0, MidpointRounding.AwayFromZero);
	}

	public static double SrgbToLinear(double c)
	{
		return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
	}

	public static double LinearToSrgb(double c)
	{
		c = Sat(c);
		return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055;
	}
}
