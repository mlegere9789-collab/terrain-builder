using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Style;

public static class RampTools
{
	public readonly record struct LegendEntry(double Elevation, Rgb Color, string Label);

	public static List<LegendEntry> Legend(ColorRamp ramp, int count, int decimals = 0)
	{
		if (count < 2)
		{
			throw new ArgumentOutOfRangeException("count");
		}
		double elevation = ramp.Stops[0].Elevation;
		IReadOnlyList<RampStop> stops = ramp.Stops;
		double elevation2 = stops[stops.Count - 1].Elevation;
		List<LegendEntry> list = new List<LegendEntry>(count);
		for (int i = 0; i < count; i++)
		{
			double num = elevation + (elevation2 - elevation) * (double)i / (double)(count - 1);
			list.Add(new LegendEntry(num, ramp.At(num), num.ToString("F" + decimals, CultureInfo.InvariantCulture)));
		}
		return list;
	}

	public static Rgb[] Sample(ColorRamp ramp, int n)
	{
		Rgb[] array = new Rgb[n];
		double elevation = ramp.Stops[0].Elevation;
		IReadOnlyList<RampStop> stops = ramp.Stops;
		double elevation2 = stops[stops.Count - 1].Elevation;
		for (int i = 0; i < n; i++)
		{
			array[i] = ramp.At((n == 1) ? elevation : (elevation + (elevation2 - elevation) * (double)i / (double)(n - 1)));
		}
		return array;
	}

	public static (double Elevation, double Distance) InverseLookup(ColorRamp ramp, Rgb c, double tolerance = 1E-06)
	{
		ColorRamp ramp2 = ramp;
		ColorSpaces.Lab target = ColorSpaces.ToLab(c);
		double item = ramp2.Stops[0].Elevation;
		double num = double.MaxValue;
		for (int i = 0; i + 1 < ramp2.Stops.Count; i++)
		{
			double elevation = ramp2.Stops[i].Elevation;
			double elevation2 = ramp2.Stops[i + 1].Elevation;
			if (elevation2 == elevation)
			{
				double num2 = Dist(elevation);
				if (num2 < num - 1E-12)
				{
					num = num2;
					item = elevation;
				}
				continue;
			}
			int num3 = 0;
			double num4 = double.MaxValue;
			for (int j = 0; j <= 256; j++)
			{
				double num5 = Dist(elevation + (elevation2 - elevation) * (double)j / 256.0);
				if (num5 < num4 - 1E-12)
				{
					num4 = num5;
					num3 = j;
				}
			}
			double num6 = elevation + (elevation2 - elevation) * (double)Math.Max(0, num3 - 1) / 256.0;
			double num7 = elevation + (elevation2 - elevation) * (double)Math.Min(256, num3 + 1) / 256.0;
			for (int k = 0; k < 60; k++)
			{
				if (!(num7 - num6 > tolerance * 0.001))
				{
					break;
				}
				double num8 = num6 + (num7 - num6) / 3.0;
				double num9 = num7 - (num7 - num6) / 3.0;
				if (Dist(num8) <= Dist(num9))
				{
					num7 = num9;
				}
				else
				{
					num6 = num8;
				}
			}
			double num10 = (num6 + num7) / 2.0;
			double num11 = Dist(num10);
			if (num11 > num4)
			{
				num10 = elevation + (elevation2 - elevation) * (double)num3 / 256.0;
				num11 = num4;
			}
			if (num11 < num - 1E-12)
			{
				num = num11;
				item = num10;
			}
		}
		return (Elevation: item, Distance: num);
		double Dist(double z)
		{
			ColorSpaces.Lab lab = ColorSpaces.ToLab(ramp2.At(z));
			double num12 = lab.L - target.L;
			double num13 = lab.A - target.A;
			double num14 = lab.B - target.B;
			return Math.Sqrt(num12 * num12 + num13 * num13 + num14 * num14);
		}
	}
}
