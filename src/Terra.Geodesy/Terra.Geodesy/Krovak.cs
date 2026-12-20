using System;

namespace Terra.Geodesy;

public sealed class Krovak : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _alpha;

	private readonly double _k;

	private readonly double _n;

	private readonly double _ro0;

	private readonly double _ad;

	private readonly double _s0 = 1.37008346281555;

	public override string Method => "krovak";

	public Krovak(Ellipsoid el, double lat0, double k0)
	{
		_a = el.A;
		_e = el.E;
		double e = el.E2;
		_alpha = Math.Sqrt(1.0 + e * Math.Pow(Math.Cos(lat0), 4.0) / (1.0 - e));
		double num = Math.Asin(Math.Sin(lat0) / _alpha);
		double num2 = Math.Pow((1.0 + _e * Math.Sin(lat0)) / (1.0 - _e * Math.Sin(lat0)), _alpha * _e / 2.0);
		_k = Math.Tan(num / 2.0 + Math.PI / 4.0) / Math.Pow(Math.Tan(lat0 / 2.0 + Math.PI / 4.0), _alpha) * num2;
		double num3 = Math.Sqrt(1.0 - e) / (1.0 - e * Math.Pow(Math.Sin(lat0), 2.0));
		_n = Math.Sin(_s0);
		_ro0 = k0 * num3 / Math.Tan(_s0);
		_ad = 0.5286277629901566;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = Math.Pow((1.0 + _e * Math.Sin(phi)) / (1.0 - _e * Math.Sin(phi)), _alpha * _e / 2.0);
		double num2 = 2.0 * (Math.Atan(_k * Math.Pow(Math.Tan(phi / 2.0 + Math.PI / 4.0), _alpha) / num) - Math.PI / 4.0);
		double num3 = (0.0 - lam) * _alpha;
		double num4 = Math.Asin(Math.Cos(_ad) * Math.Sin(num2) + Math.Sin(_ad) * Math.Cos(num2) * Math.Cos(num3));
		double num5 = Math.Asin(Math.Cos(num2) * Math.Sin(num3) / Math.Cos(num4));
		double num6 = _n * num5;
		double num7 = _ro0 * Math.Pow(Math.Tan(_s0 / 2.0 + Math.PI / 4.0), _n) / Math.Pow(Math.Tan(num4 / 2.0 + Math.PI / 4.0), _n);
		y = (0.0 - _a) * num7 * Math.Cos(num6);
		x = (0.0 - _a) * num7 * Math.Sin(num6);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x = (0.0 - x) / _a;
		y = (0.0 - y) / _a;
		double num = Math.Sqrt(x * x + y * y);
		double num2 = Math.Atan2(x, y) / _n;
		double num3 = ((num == 0.0) ? (Math.PI / 2.0) : (2.0 * (Math.Atan(Math.Pow(_ro0 / num, 1.0 / _n) * Math.Tan(_s0 / 2.0 + Math.PI / 4.0)) - Math.PI / 4.0)));
		double num4 = Math.Asin(Math.Cos(_ad) * Math.Sin(num3) - Math.Sin(_ad) * Math.Cos(num3) * Math.Cos(num2));
		double num5 = Math.Asin(Math.Cos(num3) * Math.Sin(num2) / Math.Cos(num4));
		lam = (0.0 - num5) / _alpha;
		double num6 = num4;
		double num7 = num4;
		for (int i = 0; i < 100; i++)
		{
			num7 = 2.0 * (Math.Atan(Math.Pow(_k, -1.0 / _alpha) * Math.Pow(Math.Tan(num4 / 2.0 + Math.PI / 4.0), 1.0 / _alpha) * Math.Pow((1.0 + _e * Math.Sin(num6)) / (1.0 - _e * Math.Sin(num6)), _e / 2.0)) - Math.PI / 4.0);
			if (Math.Abs(num6 - num7) < 1E-15)
			{
				break;
			}
			num6 = num7;
		}
		phi = num7;
	}
}
