using System;

namespace Terra.Style;

public readonly record struct Rgb(byte R, byte G, byte B)
{
	public string Hex => $"#{R:X2}{G:X2}{B:X2}";

	public static Rgb Lerp(Rgb a, Rgb b, double t)
	{
		return new Rgb((byte)Math.Round((double)(int)a.R + (double)(b.R - a.R) * t), (byte)Math.Round((double)(int)a.G + (double)(b.G - a.G) * t), (byte)Math.Round((double)(int)a.B + (double)(b.B - a.B) * t));
	}

	public int ToArgb()
	{
		return -16777216 | (R << 16) | (G << 8) | B;
	}
}
