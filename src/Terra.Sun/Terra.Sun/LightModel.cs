using System;

namespace Terra.Sun;

/// <summary>Colour, relative intensity and photographic exposure of daylight as a function of the Sun's elevation. These are engineering approximations for choosing render settings (they are not measurements): each is documented, monotonic where the physics is, and bounded.</summary>
public static class LightModel
{
	// Correlated colour temperature of the light on a clear day, by elevation of the Sun's centre.
	// Direct sun above the horizon (photographic references: ~2000 K at the horizon, ~3500 K at 5 degrees, ~5500 K at 30 degrees, ~5700 K high),
	// blending into skylight below it (blue hour, 9000 K to 14000 K).
	private static readonly double[] ElevKnots = { -18.0, -12.0, -8.0, -4.0, -0.83, 0.0, 2.0, 5.0, 8.0, 12.0, 18.0, 30.0, 45.0, 60.0, 90.0 };
	private static readonly double[] CctKnots = { 16000, 14000, 12000, 9500, 2100, 2200, 2800, 3500, 4000, 4600, 5100, 5500, 5650, 5700, 5700 };

	// Exposure value at ISO 100 recommended for a sunlit scene (the "sunny 16" rule gives 15 at high sun) down to a moonless dark sky.
	private static readonly double[] EvKnots = { 0.0, 4.5, 6.5, 8.5, 11.0, 11.5, 12.5, 13.5, 14.2, 14.8, 15.0 };
	private static readonly double[] EvElev = { -18.0, -12.0, -8.0, -6.0, -0.83, 0.0, 5.0, 15.0, 30.0, 50.0, 90.0 };

	private static double Interp(double[] xs, double[] ys, double x, bool inMired)
	{
		if (x <= xs[0]) return ys[0];
		if (x >= xs[xs.Length - 1]) return ys[ys.Length - 1];
		int i = 1;
		while (xs[i] < x) i++;
		double t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
		if (inMired)
		{
			double m0 = 1e6 / ys[i - 1], m1 = 1e6 / ys[i];
			return 1e6 / (m0 + (m1 - m0) * t);
		}
		return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
	}

	/// <summary>Correlated colour temperature in kelvin of the dominant light (sun above the horizon, sky below it).</summary>
	public static double ColorTemperatureK(double elevationDeg)
	{
		return Interp(ElevKnots, CctKnots, elevationDeg, true);
	}

	/// <summary>Kasten and Young (1989) relative air mass for the apparent elevation in degrees; 1 at the zenith, about 38 at the horizon. Elevations below 0 are treated as 0.</summary>
	public static double AirMass(double elevationDeg)
	{
		double h = Math.Max(0.0, elevationDeg);
		return 1.0 / (Math.Sin(h * Math.PI / 180.0) + 0.50572 * Math.Pow(h + 6.07995, -1.6364));
	}

	/// <summary>Strength of the direct sunlight relative to the Sun at the zenith for a clear atmosphere (Meinel and Meinel: 0.7 ^ AM^0.678). 0 when the Sun's centre is below the horizon by more than its radius; at most 1.</summary>
	public static double DirectIntensity(double elevationDeg)
	{
		if (elevationDeg < -0.83)
		{
			return 0.0;
		}
		double am = AirMass(elevationDeg);
		return Math.Min(1.0, Math.Pow(0.7, Math.Pow(am, 0.678)) / 0.7);
	}

	/// <summary>Direct normal irradiance in W/m2 for a clear sky (1353 W/m2 extraterrestrial, Meinel), scaled by the Earth-Sun distance.</summary>
	public static double DirectNormalIrradiance(double elevationDeg, double distanceAu = 1.0)
	{
		if (elevationDeg < -0.83)
		{
			return 0.0;
		}
		double am = AirMass(elevationDeg);
		return 1353.0 / (distanceAu * distanceAu) * Math.Pow(0.7, Math.Pow(am, 0.678));
	}

	/// <summary>Suggested exposure value at ISO 100 for a sunlit scene at this elevation.</summary>
	public static double SuggestedEv100(double elevationDeg)
	{
		return Interp(EvElev, EvKnots, elevationDeg, false);
	}

	/// <summary>Converts a colour temperature to linear-light sRGB scaled so that the largest channel is 1 (Planckian locus approximation of Kim et al. 2002, valid 1667 K to 25000 K).</summary>
	public static void ColorTemperatureToLinearRgb(double kelvin, out double r, out double g, out double b)
	{
		double t = Math.Max(1667.0, Math.Min(25000.0, kelvin));
		double x = t <= 4000.0
			? -0.2661239e9 / (t * t * t) - 0.2343589e6 / (t * t) + 0.8776956e3 / t + 0.179910
			: -3.0258469e9 / (t * t * t) + 2.1070379e6 / (t * t) + 0.2226347e3 / t + 0.240390;
		double y;
		if (t <= 2222.0) y = -1.1063814 * x * x * x - 1.34811020 * x * x + 2.18555832 * x - 0.20219683;
		else if (t <= 4000.0) y = -0.9549476 * x * x * x - 1.37418593 * x * x + 2.09137015 * x - 0.16748867;
		else y = 3.0817580 * x * x * x - 5.87338670 * x * x + 3.75112997 * x - 0.37001483;
		double X = x / y, Y = 1.0, Z = (1.0 - x - y) / y;
		double lr = 3.2404542 * X - 1.5371385 * Y - 0.4985314 * Z;
		double lg = -0.9692660 * X + 1.8760108 * Y + 0.0415560 * Z;
		double lb = 0.0556434 * X - 0.2040259 * Y + 1.0572252 * Z;
		lr = Math.Max(0.0, lr);
		lg = Math.Max(0.0, lg);
		lb = Math.Max(0.0, lb);
		double m = Math.Max(lr, Math.Max(lg, lb));
		r = lr / m;
		g = lg / m;
		b = lb / m;
	}

	/// <summary>The colour of the light as 8-bit sRGB (gamma encoded).</summary>
	public static void ColorTemperatureToSrgb(double kelvin, out byte r, out byte g, out byte b)
	{
		ColorTemperatureToLinearRgb(kelvin, out double lr, out double lg, out double lb);
		r = Enc(lr);
		g = Enc(lg);
		b = Enc(lb);
	}

	private static byte Enc(double v)
	{
		double c = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1.0 / 2.4) - 0.055;
		return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c * 255.0)));
	}
}
