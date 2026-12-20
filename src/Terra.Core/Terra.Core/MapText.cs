using System;
using System.Globalization;

namespace Terra.Core;

public static class MapText
{
	private static string F(double v, int decimals)
	{
		double num = Math.Round(Compat.IsFinite(v) ? v : 0.0, decimals);
		if (num == 0.0)
		{
			num = 0.0;
		}
		return num.ToString("F" + decimals, CultureInfo.InvariantCulture);
	}

	public static string Cursor(double x, double y)
	{
		return F(x, 2) + " E, " + F(y, 2) + " N (Lambert-93)";
	}

	public static string Range(double x0, double x1, double y0, double y1)
	{
		return $"{F(x0, 0)} to {F(x1, 0)} E, {F(y0, 0)} to {F(y1, 0)} N (Lambert-93)";
	}

	public static string? OverlayKey(bool hasSources, bool hasTiles, bool hasArea)
	{
		if (!hasTiles)
		{
			if (!hasSources)
			{
				return "map.empty";
			}
			return "map.audit";
		}
		if (!hasArea)
		{
			return "map.noarea";
		}
		return null;
	}
}
