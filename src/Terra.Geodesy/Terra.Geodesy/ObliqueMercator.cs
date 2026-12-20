using System;

namespace Terra.Geodesy;

public sealed class ObliqueMercator : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _A;

	private readonly double _B;

	private readonly double _E;

	private readonly double _arB;

	private readonly double _brA;

	private readonly double _singam;

	private readonly double _cosgam;

	private readonly double _sinrot;

	private readonly double _cosrot;

	private readonly double _u0;

	private readonly double _vPoleN;

	private readonly double _vPoleS;

	public override string Method => "omerc";

	public double CentralOffset { get; }

	public ObliqueMercator(Ellipsoid el, double lat0, double alpha, double gamma, bool hasGamma, double k0, bool noUoff)
	{
		_a = el.A;
		_e = el.E;
		double e = el.E2;
		double num = Math.Sqrt(el.OneEs);
		double num5;
		double num6;
		double num7;
		if (Math.Abs(lat0) > 1E-10)
		{
			double num2 = Math.Sin(lat0);
			double num3 = Math.Cos(lat0);
			double num4 = 1.0 - e * num2 * num2;
			_B = num3 * num3;
			_B = Math.Sqrt(1.0 + e * _B * _B / el.OneEs);
			_A = _B * k0 * num / num4;
			num5 = _B * num / (num3 * Math.Sqrt(num4));
			num6 = num5 * num5 - 1.0;
			if (num6 <= 0.0)
			{
				num6 = 0.0;
			}
			else
			{
				num6 = Math.Sqrt(num6);
				if (lat0 < 0.0)
				{
					num6 = 0.0 - num6;
				}
			}
			num6 += num5;
			num7 = num6;
			num7 = num6 * Math.Pow(MapProjection.Tsfn(lat0, num2, _e), _B);
		}
		else
		{
			_B = 1.0 / num;
			_A = k0;
			num7 = (num6 = (num5 = 1.0));
		}
		_E = num7;
		double num8 = Math.Asin(Math.Sin(alpha) / num5);
		double num9 = (hasGamma ? gamma : alpha);
		CentralOffset = (0.0 - Math.Asin(0.5 * (num6 - 1.0 / num6) * Math.Tan(num8))) / _B;
		_singam = Math.Sin(num8);
		_cosgam = Math.Cos(num8);
		_sinrot = Math.Sin(num9);
		_cosrot = Math.Cos(num9);
		_arB = _A / _B;
		_brA = 1.0 / _arB;
		if (noUoff)
		{
			_u0 = 0.0;
		}
		else
		{
			_u0 = Math.Abs(_arB * Math.Atan(Math.Sqrt(num5 * num5 - 1.0) / Math.Cos(alpha)));
			if (lat0 < 0.0)
			{
				_u0 = 0.0 - _u0;
			}
		}
		double num10 = 0.5 * num8;
		_vPoleN = _arB * Math.Log(Math.Tan(Math.PI / 4.0 - num10));
		_vPoleS = _arB * Math.Log(Math.Tan(Math.PI / 4.0 + num10));
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num7;
		double num8;
		if (Math.Abs(Math.Abs(phi) - Math.PI / 2.0) > 1E-10)
		{
			double num = _E / Math.Pow(MapProjection.Tsfn(phi, Math.Sin(phi), _e), _B);
			double num2 = 1.0 / num;
			double num3 = 0.5 * (num - num2);
			double num4 = 0.5 * (num + num2);
			double num5 = Math.Sin(_B * lam);
			double num6 = (num3 * _singam - num5 * _cosgam) / num4;
			if (Math.Abs(Math.Abs(num6) - 1.0) < 1E-10)
			{
				throw new CrsException("Oblique Mercator: point at infinity.");
			}
			num7 = 0.5 * _arB * Math.Log((1.0 - num6) / (1.0 + num6));
			num2 = Math.Cos(_B * lam);
			num8 = ((Math.Abs(num2) < 1E-07) ? (_A * lam) : (_arB * Math.Atan2(num3 * _cosgam + num5 * _singam, num2)));
		}
		else
		{
			num7 = ((phi > 0.0) ? _vPoleN : _vPoleS);
			num8 = _arB * phi;
		}
		num8 -= _u0;
		x = _a * (num7 * _cosrot + num8 * _sinrot);
		y = _a * (num8 * _cosrot - num7 * _sinrot);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a;
		y /= _a;
		double num = x * _cosrot - y * _sinrot;
		double num2 = y * _cosrot + x * _sinrot + _u0;
		double num3 = Math.Exp((0.0 - _brA) * num);
		double num4 = 1.0 / num3;
		double num5 = 0.5 * (num3 - num4);
		double num6 = 0.5 * (num3 + num4);
		double num7 = Math.Sin(_brA * num2);
		double num8 = (num7 * _cosgam + num5 * _singam) / num6;
		if (Math.Abs(Math.Abs(num8) - 1.0) < 1E-10)
		{
			lam = 0.0;
			phi = ((num8 < 0.0) ? (-Math.PI / 2.0) : (Math.PI / 2.0));
		}
		else
		{
			double x2 = _E / Math.Sqrt((1.0 + num8) / (1.0 - num8));
			phi = MapProjection.Phi2(Math.Pow(x2, 1.0 / _B), _e);
			lam = (0.0 - 1.0 / _B) * Math.Atan2(num5 * _cosgam - num7 * _singam, Math.Cos(_brA * num2));
		}
	}
}
