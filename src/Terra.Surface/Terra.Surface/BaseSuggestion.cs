using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.Surface;

public static class BaseSuggestion
{
	private static string F(double v, int d = 2)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	public static IReadOnlyList<(double Elevation, double Depth)> Elevations(double lowest)
	{
		List<(double, double)> list = new List<(double, double)>();
		double[] array = new double[4] { 1.0, 5.0, 10.0, 50.0 };
		foreach (double num in array)
		{
			double e = Math.Floor(lowest / num) * num;
			if (e >= lowest)
			{
				e -= num;
			}
			if (!list.Any(((double, double) x) => x.Item1 == e))
			{
				list.Add((e, lowest - e));
			}
		}
		return list;
	}

	public static string Line(double lowest, double baseZ)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		stringBuilder2.Append($"base at {F(baseZ)} m is {F(lowest - baseZ)} m below the lowest terrain point ({F(lowest)} m). Round numbers: elevation ");
		stringBuilder.Append(string.Join(", ", from e in Elevations(lowest)
			select F(e.Elevation, 0) + " m (" + F(e.Depth) + " m deep)"));
		stringBuilder.Append("; depth ");
		stringBuilder.Append(string.Join(", ", new double[4] { 1.0, 5.0, 10.0, 20.0 }.Select((double d) => F(d, 0) + " m gives " + F(lowest - d) + " m")));
		return stringBuilder.ToString();
	}
}
