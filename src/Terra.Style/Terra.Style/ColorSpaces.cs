using System;
using Terra.Core;

namespace Terra.Style;

public static class ColorSpaces
{
	public readonly record struct Lab(double L, double A, double B);

	private const double Xn = 0.95047;

	private const double Yn = 1.0;

	private const double Zn = 1.08883;

	public static double SrgbToLinear(double u8)
	{
		double num = u8 / 255.0;
		if (!(num <= 0.04045))
		{
			return Math.Pow((num + 0.055) / 1.055, 2.4);
		}
		return num / 12.92;
	}

	public static double LinearToSrgb(double c)
	{
		return ((c <= 0.0031308) ? (12.92 * c) : (1.055 * Math.Pow(c, 5.0 / 12.0) - 0.055)) * 255.0;
	}

	public static byte ToByte(double v)
	{
		return (byte)Compat.Clamp(Math.Round(v), 0.0, 255.0);
	}

	public static (double r, double g, double b) ToLinear(Rgb c)
	{
		return (r: SrgbToLinear((int)c.R), g: SrgbToLinear((int)c.G), b: SrgbToLinear((int)c.B));
	}

	public static Rgb FromLinear(double r, double g, double b)
	{
		return new Rgb(ToByte(LinearToSrgb(Compat.Clamp(r, 0.0, 1.0))), ToByte(LinearToSrgb(Compat.Clamp(g, 0.0, 1.0))), ToByte(LinearToSrgb(Compat.Clamp(b, 0.0, 1.0))));
	}

	public static (double X, double Y, double Z) ToXyz(Rgb c)
	{
		var (num, num2, num3) = ToLinear(c);
		return (X: 0.4124564 * num + 0.3575761 * num2 + 0.1804375 * num3, Y: 0.2126729 * num + 0.7151522 * num2 + 0.072175 * num3, Z: 0.0193339 * num + 0.119192 * num2 + 0.9503041 * num3);
	}

	private static double F(double t)
	{
		if (!(t > 0.008856451679035631))
		{
			return (903.2962962962963 * t + 16.0) / 116.0;
		}
		return Compat.Cbrt(t);
	}

	private static double Finv(double f)
	{
		if (!(f * f * f > 0.008856451679035631))
		{
			return (116.0 * f - 16.0) / 903.2962962962963;
		}
		return f * f * f;
	}

	public static Lab ToLab(Rgb c)
	{
		(double X, double Y, double Z) tuple = ToXyz(c);
		double item = tuple.X;
		double item2 = tuple.Y;
		double item3 = tuple.Z;
		double num = F(item / 0.95047);
		double num2 = F(item2 / 1.0);
		double num3 = F(item3 / 1.08883);
		return new Lab(116.0 * num2 - 16.0, 500.0 * (num - num2), 200.0 * (num2 - num3));
	}

	public static Rgb FromLab(Lab l)
	{
		double num = (l.L + 16.0) / 116.0;
		double f = num + l.A / 500.0;
		double f2 = num - l.B / 200.0;
		double num2 = 0.95047 * Finv(f);
		double num3 = 1.0 * Finv(num);
		double num4 = 1.08883 * Finv(f2);
		double r = 3.2404542 * num2 - 1.5371385 * num3 - 0.4985314 * num4;
		double g = -0.969266 * num2 + 1.8760108 * num3 + 0.041556 * num4;
		double b = 0.0556434 * num2 - 0.2040259 * num3 + 1.0572252 * num4;
		return FromLinear(r, g, b);
	}

	public static Lab ToOklab(double r, double g, double b)
	{
		double num = Compat.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
		double num2 = Compat.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
		double num3 = Compat.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
		return new Lab(0.2104542553 * num + 0.793617785 * num2 - 0.0040720468 * num3, 1.9779984951 * num - 2.428592205 * num2 + 0.4505937099 * num3, 0.0259040371 * num + 0.7827717662 * num2 - 0.808675766 * num3);
	}

	public static (double r, double g, double b) OklabToLinear(Lab o)
	{
		double num = o.L + 0.3963377774 * o.A + 0.2158037573 * o.B;
		double num2 = o.L - 0.1055613458 * o.A - 0.0638541728 * o.B;
		double num3 = o.L - 0.0894841775 * o.A - 1.291485548 * o.B;
		num = num * num * num;
		num2 = num2 * num2 * num2;
		num3 = num3 * num3 * num3;
		return (r: 4.0767416621 * num - 3.3077115913 * num2 + 0.2309699292 * num3, g: -1.2684380046 * num + 2.6097574011 * num2 - 0.3413193965 * num3, b: -0.0041960863 * num - 0.7034186147 * num2 + 1.707614701 * num3);
	}

	public static Lab ToOklab(Rgb c)
	{
		var (r, g, b) = ToLinear(c);
		return ToOklab(r, g, b);
	}

	public static Rgb FromOklab(Lab o)
	{
		var (r, g, b) = OklabToLinear(o);
		return FromLinear(r, g, b);
	}

	public static double Lightness(Rgb c)
	{
		return ToLab(c).L;
	}

	public static double DeltaE2000(Lab a, Lab b)
	{
		double num = Math.Sqrt(a.A * a.A + a.B * a.B);
		double num2 = Math.Sqrt(b.A * b.A + b.B * b.B);
		double num3 = Math.Pow((num + num2) / 2.0, 7.0);
		double num4 = 0.5 * (1.0 - Math.Sqrt(num3 / (num3 + 6103515625.0)));
		double num5 = (1.0 + num4) * a.A;
		double num6 = (1.0 + num4) * b.A;
		double num7 = Math.Sqrt(num5 * num5 + a.B * a.B);
		double num8 = Math.Sqrt(num6 * num6 + b.B * b.B);
		double num9 = Hue(a.B, num5);
		double num10 = Hue(b.B, num6);
		double num11 = b.L - a.L;
		double num12 = num8 - num7;
		double num13;
		if (num7 * num8 == 0.0)
		{
			num13 = 0.0;
		}
		else
		{
			num13 = num10 - num9;
			if (num13 > 180.0)
			{
				num13 -= 360.0;
			}
			else if (num13 < -180.0)
			{
				num13 += 360.0;
			}
		}
		double num14 = 2.0 * Math.Sqrt(num7 * num8) * Math.Sin(num13 * Math.PI / 360.0);
		double num15 = (a.L + b.L) / 2.0;
		double num16 = (num7 + num8) / 2.0;
		double num17 = ((num7 * num8 == 0.0) ? (num9 + num10) : ((!(Math.Abs(num9 - num10) <= 180.0)) ? ((num9 + num10 < 360.0) ? ((num9 + num10 + 360.0) / 2.0) : ((num9 + num10 - 360.0) / 2.0)) : ((num9 + num10) / 2.0)));
		double num18 = Math.PI / 180.0;
		double num19 = 1.0 - 0.17 * Math.Cos((num17 - 30.0) * num18) + 0.24 * Math.Cos(2.0 * num17 * num18) + 0.32 * Math.Cos((3.0 * num17 + 6.0) * num18) - 0.2 * Math.Cos((4.0 * num17 - 63.0) * num18);
		double num20 = 30.0 * Math.Exp(0.0 - Math.Pow((num17 - 275.0) / 25.0, 2.0));
		double num21 = Math.Pow(num16, 7.0);
		double num22 = 2.0 * Math.Sqrt(num21 / (num21 + 6103515625.0));
		double num23 = 1.0 + 0.015 * Math.Pow(num15 - 50.0, 2.0) / Math.Sqrt(20.0 + Math.Pow(num15 - 50.0, 2.0));
		double num24 = 1.0 + 0.045 * num16;
		double num25 = 1.0 + 0.015 * num16 * num19;
		double num26 = (0.0 - Math.Sin(2.0 * num20 * num18)) * num22;
		double num27 = num11 / num23;
		double num28 = num12 / num24;
		double num29 = num14 / num25;
		return Math.Sqrt(num27 * num27 + num28 * num28 + num29 * num29 + num26 * num28 * num29);
		static double Hue(double bb, double aa)
		{
			if (bb == 0.0 && aa == 0.0)
			{
				return 0.0;
			}
			double num30 = Math.Atan2(bb, aa) * 180.0 / Math.PI;
			if (!(num30 < 0.0))
			{
				return num30;
			}
			return num30 + 360.0;
		}
	}

	public static double DeltaE2000(Rgb a, Rgb b)
	{
		return DeltaE2000(ToLab(a), ToLab(b));
	}
}
