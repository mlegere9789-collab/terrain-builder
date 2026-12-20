using System;

namespace Terra.Geodesy;

public static class Lambert93
{
	private const double A = 6378137.0;

	private const double F = 0.003352810681182319;

	private static readonly double E = Math.Sqrt(0.006694380022900787);

	private const double Lat0 = Math.PI * 31.0 / 120.0;

	private const double Lat1 = Math.PI * 11.0 / 45.0;

	private const double Lat2 = Math.PI * 49.0 / 180.0;

	private const double Lon0 = Math.PI / 60.0;

	private const double X0 = 700000.0;

	private const double Y0 = 6600000.0;

	private static readonly double N = (Math.Log(M(Math.PI * 11.0 / 45.0)) - Math.Log(M(Math.PI * 49.0 / 180.0))) / (Math.Log(T(Math.PI * 11.0 / 45.0)) - Math.Log(T(Math.PI * 49.0 / 180.0)));

	private static readonly double Gf = M(Math.PI * 11.0 / 45.0) / (N * Math.Pow(T(Math.PI * 11.0 / 45.0), N));

	private static readonly double R0 = 6378137.0 * Gf * Math.Pow(T(Math.PI * 31.0 / 120.0), N);

	private static double M(double phi)
	{
		return Math.Cos(phi) / Math.Sqrt(1.0 - E * E * Math.Sin(phi) * Math.Sin(phi));
	}

	private static double T(double phi)
	{
		double num = E * Math.Sin(phi);
		return Math.Tan(Math.PI / 4.0 - phi / 2.0) / Math.Pow((1.0 - num) / (1.0 + num), E / 2.0);
	}

	public static (double X, double Y) Forward(double latDeg, double lonDeg)
	{
		double phi = latDeg * Math.PI / 180.0;
		double num = lonDeg * Math.PI / 180.0;
		double num2 = 6378137.0 * Gf * Math.Pow(T(phi), N);
		double num3 = N * (num - Math.PI / 60.0);
		return (X: 700000.0 + num2 * Math.Sin(num3), Y: 6600000.0 + R0 - num2 * Math.Cos(num3));
	}

	public static (double LatDeg, double LonDeg) Inverse(double x, double y)
	{
		double num = x - 700000.0;
		double num2 = R0 - (y - 6600000.0);
		double num3 = (double)Math.Sign(N) * Math.Sqrt(num * num + num2 * num2);
		double num4 = Math.Atan2((double)Math.Sign(N) * num, (double)Math.Sign(N) * num2);
		double num5 = Math.Pow(num3 / (6378137.0 * Gf), 1.0 / N);
		double num6 = Math.PI / 2.0 - 2.0 * Math.Atan(num5);
		for (int i = 0; i < 20; i++)
		{
			double num7 = E * Math.Sin(num6);
			double num8 = Math.PI / 2.0 - 2.0 * Math.Atan(num5 * Math.Pow((1.0 - num7) / (1.0 + num7), E / 2.0));
			if (Math.Abs(num8 - num6) < 1E-15)
			{
				num6 = num8;
				break;
			}
			num6 = num8;
		}
		double num9 = num4 / N + Math.PI / 60.0;
		return (LatDeg: num6 * 180.0 / Math.PI, LonDeg: num9 * 180.0 / Math.PI);
	}
}
