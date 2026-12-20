using System;
using Terra.Core;

namespace Terra.Geodesy;

public abstract class MapProjection
{
	protected const double HalfPi = Math.PI / 2.0;

	protected const double QuarterPi = Math.PI / 4.0;

	protected const double Eps10 = 1E-10;

	public abstract string Method { get; }

	public abstract void Forward(double dLon, double phi, out double x, out double y);

	public abstract void Inverse(double x, double y, out double dLon, out double phi);

	protected static double Hypot(double a, double b)
	{
		return Math.Sqrt(a * a + b * b);
	}

	internal static double Tsfn(double phi, double sinphi, double e)
	{
		double num = e * sinphi;
		return Math.Tan(0.5 * (Math.PI / 2.0 - phi)) / Math.Pow((1.0 - num) / (1.0 + num), 0.5 * e);
	}

	internal static double Phi2(double ts, double e)
	{
		double y = 0.5 * e;
		double num = Math.PI / 2.0 - 2.0 * Math.Atan(ts);
		for (int i = 0; i < 40; i++)
		{
			double num2 = e * Math.Sin(num);
			double num3 = Math.PI / 2.0 - 2.0 * Math.Atan(ts * Math.Pow((1.0 - num2) / (1.0 + num2), y)) - num;
			num += num3;
			if (Math.Abs(num3) <= 1E-15)
			{
				break;
			}
		}
		return num;
	}

	internal static double Msfn(double sinphi, double cosphi, double es)
	{
		return cosphi / Math.Sqrt(1.0 - es * sinphi * sinphi);
	}

	internal static double Qsfn(double sinphi, double e, double oneEs)
	{
		if (e < 1E-07)
		{
			return sinphi + sinphi;
		}
		double num = e * sinphi;
		return oneEs * (sinphi / (1.0 - num * num) - 0.5 / e * Math.Log((1.0 - num) / (1.0 + num)));
	}

	internal static double InvQsfn(double q, double e, double oneEs)
	{
		if (e < 1E-07)
		{
			return Math.Asin(Compat.Clamp(q / 2.0, -1.0, 1.0));
		}
		double value = Qsfn(1.0, e, oneEs);
		if (Math.Abs(q) >= Math.Abs(value))
		{
			if (!(q < 0.0))
			{
				return Math.PI / 2.0;
			}
			return -Math.PI / 2.0;
		}
		double num = Math.Asin(Compat.Clamp(q / 2.0, -1.0, 1.0));
		double num2 = e * e;
		for (int i = 0; i < 30; i++)
		{
			double num3 = Math.Sin(num);
			double num4 = Math.Cos(num);
			double num5 = 1.0 - num2 * num3 * num3;
			double num6 = 0.5 * num5 * num5 / num4 * (q / oneEs - num3 / num5 + 0.5 / e * Math.Log((1.0 - e * num3) / (1.0 + e * num3)));
			num += num6;
			if (Math.Abs(num6) < 1E-15)
			{
				break;
			}
		}
		return num;
	}

	internal static double Wrap(double lam)
	{
		if (lam > Math.PI || lam < -Math.PI)
		{
			lam = Math.IEEERemainder(lam, Math.PI * 2.0);
		}
		return lam;
	}

	internal static double[] EnFn(double es)
	{
		double num = es * es;
		double num2 = num * es;
		double num3 = num * num;
		return new double[5]
		{
			1.0 - es / 4.0 - 3.0 * num / 64.0 - 5.0 * num2 / 256.0 - 175.0 * num3 / 16384.0,
			3.0 * es / 8.0 + 3.0 * num / 32.0 + 45.0 * num2 / 1024.0 + 105.0 * num3 / 4096.0,
			15.0 * num / 256.0 + 45.0 * num2 / 1024.0 + 525.0 * num3 / 16384.0,
			35.0 * num2 / 3072.0 + 175.0 * num3 / 12288.0,
			315.0 * num3 / 131072.0
		};
	}

	internal static double MlFn(double phi, double sphi, double cphi, double[] en)
	{
		return en[0] * phi - en[1] * Math.Sin(2.0 * phi) + en[2] * Math.Sin(4.0 * phi) - en[3] * Math.Sin(6.0 * phi) + en[4] * Math.Sin(8.0 * phi);
	}

	internal static double InvMlFn(double arg, double es, double[] en)
	{
		double num = arg / en[0];
		for (int i = 0; i < 30; i++)
		{
			double num2 = Math.Sin(num);
			double num3 = 1.0 - es * num2 * num2;
			double num4 = (1.0 - es) / (num3 * Math.Sqrt(num3));
			double num5 = (MlFn(num, num2, Math.Cos(num), en) - arg) / num4;
			num -= num5;
			if (Math.Abs(num5) < 1E-15)
			{
				break;
			}
		}
		return num;
	}
}
