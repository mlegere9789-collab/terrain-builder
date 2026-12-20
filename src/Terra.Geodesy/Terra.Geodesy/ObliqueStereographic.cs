using System;

namespace Terra.Geodesy;

public sealed class ObliqueStereographic : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _k0;

	private readonly double _c;

	private readonly double _k;

	private readonly double _ratexp;

	private readonly double _phic0;

	private readonly double _sinc0;

	private readonly double _cosc0;

	private readonly double _r2;

	public override string Method => "sterea";

	public ObliqueStereographic(Ellipsoid el, double lat0, double k0)
	{
		_a = el.A;
		_e = el.E;
		_k0 = k0;
		double e = el.E2;
		double num = Math.Sin(lat0);
		double num2 = Math.Cos(lat0);
		num2 *= num2;
		double num3 = Math.Sqrt(1.0 - e) / (1.0 - e * num * num);
		_c = Math.Sqrt(1.0 + e * num2 * num2 / (1.0 - e));
		double num4 = Math.Asin(num / _c);
		_ratexp = 0.5 * _c * _e;
		_k = Math.Tan(0.5 * num4 + Math.PI / 4.0) / (Math.Pow(Math.Tan(0.5 * lat0 + Math.PI / 4.0), _c) * Srat(_e * num, _ratexp));
		_phic0 = num4;
		_sinc0 = Math.Sin(num4);
		_cosc0 = Math.Cos(num4);
		_r2 = 2.0 * num3;
	}

	private static double Srat(double esinp, double exp)
	{
		return Math.Pow((1.0 - esinp) / (1.0 + esinp), exp);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = 2.0 * Math.Atan(_k * Math.Pow(Math.Tan(0.5 * phi + Math.PI / 4.0), _c) * Srat(_e * Math.Sin(phi), _ratexp)) - Math.PI / 2.0;
		double num2 = _c * lam;
		double num3 = Math.Sin(num);
		double num4 = Math.Cos(num);
		double num5 = Math.Cos(num2);
		double num6 = _k0 * _r2 / (1.0 + _sinc0 * num3 + _cosc0 * num4 * num5);
		x = _a * num6 * num4 * Math.Sin(num2);
		y = _a * num6 * (_cosc0 * num3 - _sinc0 * num4 * num5);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a * _k0;
		y /= _a * _k0;
		double num = MapProjection.Hypot(x, y);
		double num5;
		double num6;
		if (num != 0.0)
		{
			double num2 = 2.0 * Math.Atan2(num, _r2);
			double num3 = Math.Sin(num2);
			double num4 = Math.Cos(num2);
			num5 = Math.Asin(num4 * _sinc0 + y * num3 * _cosc0 / num);
			num6 = Math.Atan2(x * num3, num * _cosc0 * num4 - y * _sinc0 * num3);
		}
		else
		{
			num5 = _phic0;
			num6 = 0.0;
		}
		lam = num6 / _c;
		double num7 = Math.Pow(Math.Tan(0.5 * num5 + Math.PI / 4.0) / _k, 1.0 / _c);
		double num8 = num5;
		for (int i = 0; i < 30; i++)
		{
			double num9 = 2.0 * Math.Atan(num7 * Srat(_e * Math.Sin(num8), -0.5 * _e)) - Math.PI / 2.0;
			bool num10 = Math.Abs(num9 - num8) < 1E-15;
			num8 = num9;
			if (num10)
			{
				break;
			}
		}
		phi = num8;
	}
}
