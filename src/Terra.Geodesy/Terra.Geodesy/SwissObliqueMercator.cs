using System;

namespace Terra.Geodesy;

public sealed class SwissObliqueMercator : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _hlfE;

	private readonly double _c;

	private readonly double _kR;

	private readonly double _cosp0;

	private readonly double _sinp0;

	private readonly double _kk;

	public override string Method => "somerc";

	public SwissObliqueMercator(Ellipsoid el, double lat0, double k0)
	{
		_a = el.A;
		_e = el.E;
		_hlfE = 0.5 * _e;
		double num = Math.Cos(lat0);
		num *= num;
		_c = Math.Sqrt(1.0 + el.E2 * num * num / el.OneEs);
		double num2 = Math.Sin(lat0);
		double num3 = Math.Asin(num2 / _c);
		_sinp0 = Math.Sin(num3);
		_cosp0 = Math.Cos(num3);
		num2 *= _e;
		_kk = Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * num3)) - _c * (Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * lat0)) - _hlfE * Math.Log((1.0 + num2) / (1.0 - num2)));
		_kR = k0 * Math.Sqrt(el.OneEs) / (1.0 - num2 * num2);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = _e * Math.Sin(phi);
		double num2 = 2.0 * Math.Atan(Math.Exp(_c * (Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * phi)) - _hlfE * Math.Log((1.0 + num) / (1.0 - num))) + _kk)) - Math.PI / 2.0;
		double num3 = _c * lam;
		double num4 = Math.Cos(num2);
		double num5 = Math.Asin(_cosp0 * Math.Sin(num2) - _sinp0 * num4 * Math.Cos(num3));
		double num6 = Math.Asin(num4 * Math.Sin(num3) / Math.Cos(num5));
		x = _a * _kR * num6;
		y = _a * _kR * Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * num5));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double num = 2.0 * (Math.Atan(Math.Exp(y / (_a * _kR))) - Math.PI / 4.0);
		double num2 = x / (_a * _kR);
		double num3 = Math.Cos(num);
		double num4 = Math.Asin(_cosp0 * Math.Sin(num) + _sinp0 * num3 * Math.Cos(num2));
		double num5 = Math.Asin(num3 * Math.Sin(num2) / Math.Cos(num4));
		double num6 = (_kk - Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * num4))) / _c;
		double num7 = num4;
		double num8 = 1.0 / (1.0 - _e * _e);
		for (int i = 0; i < 30; i++)
		{
			double num9 = _e * Math.Sin(num7);
			double num10 = (Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * num7)) - _hlfE * Math.Log((1.0 + num9) / (1.0 - num9)) + num6) * (1.0 - num9 * num9) * Math.Cos(num7) * num8;
			num7 -= num10;
			if (Math.Abs(num10) < 1E-15)
			{
				break;
			}
		}
		phi = num7;
		lam = num5 / _c;
	}
}
