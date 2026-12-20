using System;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class CassiniSoldner : MapProjection
{
	private readonly double _a;

	private readonly double _b;

	private readonly double _f;

	private readonly double _es;

	private readonly double _ep2;

	private readonly double _m0;

	private readonly double[] _en;

	private static readonly double[] GlX;

	private static readonly double[] GlW;

	public override string Method => "cass";

	static CassiniSoldner()
	{
		GlX = new double[16];
		GlW = new double[16];
		int num = 16;
		for (int i = 0; i < num; i++)
		{
			double num2 = Math.Cos(Math.PI * ((double)i + 0.75) / ((double)num + 0.5));
			double num3 = 0.0;
			for (int j = 0; j < 100; j++)
			{
				double num4 = 1.0;
				double num5 = num2;
				for (int k = 2; k <= num; k++)
				{
					double num6 = ((double)(2 * k - 1) * num2 * num5 - (double)(k - 1) * num4) / (double)k;
					num4 = num5;
					num5 = num6;
				}
				num3 = (double)num * (num2 * num5 - num4) / (num2 * num2 - 1.0);
				double num7 = num5 / num3;
				num2 -= num7;
				if (Math.Abs(num7) < 1E-16)
				{
					break;
				}
			}
			GlX[i] = num2;
			GlW[i] = 2.0 / ((1.0 - num2 * num2) * num3 * num3);
		}
	}

	public CassiniSoldner(Ellipsoid el, double lat0)
	{
		_a = el.A;
		_b = el.B;
		_f = el.F;
		_es = el.E2;
		_ep2 = el.Ep2;
		_en = MapProjection.EnFn(_es);
		_m0 = MapProjection.MlFn(lat0, Math.Sin(lat0), Math.Cos(lat0), _en);
	}

	private static double Integrate(Func<double, double> g, double from, double to)
	{
		double num = 0.5 * (to - from);
		double num2 = 0.5 * (to + from);
		double num3 = 0.0;
		for (int i = 0; i < GlX.Length; i++)
		{
			num3 += GlW[i] * g(num2 + num * GlX[i]);
		}
		return num3 * num;
	}

	private double DistIntegral(double k2, double delta)
	{
		return Integrate((double t) => Math.Sqrt(1.0 + k2 * Math.Sin(t) * Math.Sin(t)), Math.PI / 2.0, Math.PI / 2.0 + delta);
	}

	private double LonIntegral(double k2, double delta)
	{
		return Integrate((double t) => (2.0 - _f) / (1.0 + (1.0 - _f) * Math.Sqrt(1.0 + k2 * Math.Sin(t) * Math.Sin(t))), Math.PI / 2.0, Math.PI / 2.0 + delta);
	}

	private double DeltaLon(double betaF, double delta)
	{
		double num = Math.Cos(betaF);
		double k = _ep2 * Math.Sin(betaF) * Math.Sin(betaF);
		return Math.Atan2(Math.Sin(delta), num * Math.Cos(delta)) - _f * num * LonIntegral(k, delta);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = Math.Atan((1.0 - _f) * Math.Tan(phi));
		double sinBp = Math.Sin(num);
		if (Math.Abs(sinBp) < 1E-14)
		{
			x = _a * lam;
			y = _a * (0.0 - _m0);
			return;
		}
		double num2 = Math.Atan(lam * Math.Cos(num));
		double num3 = Res(num2);
		for (int i = 0; i < 60; i++)
		{
			if (!(Math.Abs(num3) > 1E-15))
			{
				break;
			}
			double num4 = 1E-07;
			double num5 = (Res(num2 + num4) - Res(num2 - num4)) / (2.0 * num4);
			if (num5 == 0.0)
			{
				break;
			}
			double num6 = num2;
			num2 -= num3 / num5;
			num3 = Res(num2);
			if (Math.Abs(num2 - num6) < 1E-16)
			{
				break;
			}
		}
		double a = Math.Asin(Compat.Clamp(sinBp / Math.Cos(num2), -1.0, 1.0));
		double k = _ep2 * Math.Sin(a) * Math.Sin(a);
		x = _b * DistIntegral(k, num2);
		double num7 = Math.Atan(Math.Tan(a) / (1.0 - _f));
		y = _a * (MapProjection.MlFn(num7, Math.Sin(num7), Math.Cos(num7), _en) - _m0);
		double Res(double d)
		{
			double betaF = Math.Asin(Compat.Clamp(sinBp / Math.Cos(d), -1.0, 1.0));
			return DeltaLon(betaF, d) - lam;
		}
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double a = MapProjection.InvMlFn(y / _a + _m0, _es, _en);
		double num = Math.Atan((1.0 - _f) * Math.Tan(a));
		double num2 = _ep2 * Math.Sin(num) * Math.Sin(num);
		double num3 = x / _b / Math.Sqrt(1.0 + num2);
		for (int i = 0; i < 60; i++)
		{
			double num4 = _b * DistIntegral(num2, num3) - x;
			double num5 = _b * Math.Sqrt(1.0 + num2 * Math.Cos(num3) * Math.Cos(num3));
			double num6 = num3 - num4 / num5;
			bool num7 = Math.Abs(num6 - num3) < 1E-16;
			num3 = num6;
			if (num7 || Math.Abs(num4) < 1E-12)
			{
				break;
			}
		}
		double a2 = Math.Asin(Compat.Clamp(Math.Sin(num) * Math.Cos(num3), -1.0, 1.0));
		phi = Math.Atan(Math.Tan(a2) / (1.0 - _f));
		lam = DeltaLon(num, num3);
	}
}
