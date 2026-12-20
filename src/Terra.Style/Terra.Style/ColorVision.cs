using System;
using Terra.Core;

namespace Terra.Style;

public static class ColorVision
{
	public static string Effective(StyleOptions o)
	{
		if (!o.ColorVisionApplyToModel)
		{
			return "off";
		}
		return o.ColorVision;
	}

	public static int[]? Preview(int[] colors, StyleOptions o)
	{
		if (o.ColorVisionApplyToModel || !ColorVisionSim.TryParse(o.ColorVision, out var d) || d == Deficiency.None)
		{
			return null;
		}
		int[] array = new int[colors.Length];
		for (int i = 0; i < array.Length; i++)
		{
			int num = colors[i];
			Rgb rgb = ColorVisionSim.Simulate(new Rgb((byte)(num >> 16), (byte)(num >> 8), (byte)num), d);
			array[i] = (num & -16777216) | (rgb.R << 16) | (rgb.G << 8) | rgb.B;
		}
		return array;
	}

	public static Rgb Apply(Rgb c, string mode)
	{
		if (!ColorVisionSim.TryParse(mode, out var d))
		{
			return c;
		}
		return ColorVisionSim.Simulate(c, d);
	}

	public static double Contrast(Rgb a, Rgb b)
	{
		double val = L(a);
		double val2 = L(b);
		return (Math.Max(val, val2) + 0.05) / (Math.Min(val, val2) + 0.05);
		static double F(double u)
		{
			u /= 255.0;
			if (!(u <= 0.03928))
			{
				return Math.Pow((u + 0.055) / 1.055, 2.4);
			}
			return u / 12.92;
		}
		static double L(Rgb c)
		{
			return 0.2126 * F((int)c.R) + 0.7152 * F((int)c.G) + 0.0722 * F((int)c.B);
		}
	}
}
