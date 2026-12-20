using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.IO;

public sealed class FootprintPolygon
{
	public string Name { get; init; } = "";


	public (double x, double y)[] Outer { get; init; } = Array.Empty<(double, double)>();


	public List<(double x, double y)[]> Holes { get; init; } = new List<(double, double)[]>();


	public Dictionary<string, string> Properties { get; init; } = new Dictionary<string, string>();


	public double Area => Math.Abs(SignedArea(Outer)) - Holes.Sum(((double x, double y)[] h) => Math.Abs(SignedArea(h)));

	public static double SignedArea((double x, double y)[] r)
	{
		double num = 0.0;
		for (int i = 0; i < r.Length; i++)
		{
			(double, double) tuple = r[i];
			(double, double) tuple2 = r[(i + 1) % r.Length];
			num += tuple.Item1 * tuple2.Item2 - tuple2.Item1 * tuple.Item2;
		}
		return num / 2.0;
	}

	public bool Contains(double x, double y, double eps = 1E-09)
	{
		if (OnRing(Outer, x, y, eps))
		{
			return true;
		}
		if (!InRing(Outer, x, y))
		{
			return false;
		}
		foreach ((double, double)[] hole in Holes)
		{
			if (OnRing(hole, x, y, eps))
			{
				return true;
			}
			if (InRing(hole, x, y))
			{
				return false;
			}
		}
		return true;
	}

	internal static bool InRing((double x, double y)[] r, double x, double y)
	{
		bool flag = false;
		int num = 0;
		int num2 = r.Length - 1;
		while (num < r.Length)
		{
			if (r[num].y > y != r[num2].y > y && x < (r[num2].x - r[num].x) * (y - r[num].y) / (r[num2].y - r[num].y) + r[num].x)
			{
				flag = !flag;
			}
			num2 = num++;
		}
		return flag;
	}

	internal static bool OnRing((double x, double y)[] r, double x, double y, double eps)
	{
		int num = 0;
		int num2 = r.Length - 1;
		while (num < r.Length)
		{
			double num3 = r[num].x - r[num2].x;
			double num4 = r[num].y - r[num2].y;
			double num5 = num3 * num3 + num4 * num4;
			double num6 = ((num5 == 0.0) ? 0.0 : Compat.Clamp(((x - r[num2].x) * num3 + (y - r[num2].y) * num4) / num5, 0.0, 1.0));
			double num7 = r[num2].x + num6 * num3 - x;
			double num8 = r[num2].y + num6 * num4 - y;
			if (num7 * num7 + num8 * num8 <= eps * eps)
			{
				return true;
			}
			num2 = num++;
		}
		return false;
	}
}
