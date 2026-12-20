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

	private static string Label(string crs)
	{
		return string.IsNullOrWhiteSpace(crs) ? "" : " (" + crs.Trim() + ")";
	}

	/// <summary>The cursor position; <paramref name="crs"/> is the coordinate system the numbers are in (shown as its id), empty when it is not known.</summary>
	public static string Cursor(double x, double y, string crs = "")
	{
		return F(x, 2) + " E, " + F(y, 2) + " N" + Label(crs);
	}

	public static string Range(double x0, double x1, double y0, double y1, string crs = "")
	{
		return $"{F(x0, 0)} to {F(x1, 0)} E, {F(y0, 0)} to {F(y1, 0)} N" + Label(crs);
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
