using System;

namespace Terra.Geodesy;

public sealed class LambertAzimuthalEqualArea : MapProjection
{
	private enum Mode
	{
		NPole,
		SPole,
		Equit,
		Obliq
	}

	private readonly Mode _mode;

	private readonly double _a;

	private readonly double _e;

	private readonly double _es;

	private readonly double _oneEs;

	private readonly double _qp;

	private readonly double _rq;

	private readonly double _sinb1;

	private readonly double _cosb1;

	private readonly double _dd;

	private readonly double _xmf;

	private readonly double _ymf;

	private readonly double _phi0;

	public override string Method => "laea";

	public LambertAzimuthalEqualArea(Ellipsoid el, double lat0)
	{
		_a = el.A;
		_e = el.E;
		_es = el.E2;
		_oneEs = el.OneEs;
		_phi0 = lat0;
		double num = Math.Abs(lat0);
		_mode = ((!(Math.Abs(num - Math.PI / 2.0) < 1E-10)) ? ((Math.Abs(num) < 1E-10) ? Mode.Equit : Mode.Obliq) : ((lat0 < 0.0) ? Mode.SPole : Mode.NPole));
		_qp = MapProjection.Qsfn(1.0, _e, _oneEs);
		switch (_mode)
		{
		case Mode.NPole:
		case Mode.SPole:
			_dd = 1.0;
			break;
		case Mode.Equit:
			_rq = Math.Sqrt(0.5 * _qp);
			_dd = 1.0 / _rq;
			_xmf = 1.0;
			_ymf = 0.5 * _qp;
			break;
		default:
		{
			_rq = Math.Sqrt(0.5 * _qp);
			double num2 = Math.Sin(lat0);
			_sinb1 = MapProjection.Qsfn(num2, _e, _oneEs) / _qp;
			_cosb1 = Math.Sqrt(1.0 - _sinb1 * _sinb1);
			_dd = Math.Cos(lat0) / (Math.Sqrt(1.0 - _es * num2 * num2) * _rq * _cosb1);
			_xmf = _rq;
			_ymf = _rq / _dd;
			_xmf *= _dd;
			break;
		}
		}
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = Math.Cos(lam);
		double num2 = Math.Sin(lam);
		double num3 = MapProjection.Qsfn(Math.Sin(phi), _e, _oneEs);
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		if (_mode == Mode.Obliq || _mode == Mode.Equit)
		{
			num4 = num3 / _qp;
			num5 = Math.Sqrt(Math.Max(0.0, 1.0 - num4 * num4));
		}
		switch (_mode)
		{
		case Mode.Obliq:
			num6 = 1.0 + _sinb1 * num4 + _cosb1 * num5 * num;
			break;
		case Mode.Equit:
			num6 = 1.0 + num5 * num;
			break;
		case Mode.NPole:
			num6 = Math.PI / 2.0 + phi;
			num3 = _qp - num3;
			break;
		case Mode.SPole:
			num6 = phi - Math.PI / 2.0;
			num3 = _qp + num3;
			break;
		}
		if (Math.Abs(num6) < 1E-10)
		{
			throw new CrsException("Lambert azimuthal equal area: point is the antipode of the projection centre.");
		}
		x = (y = 0.0);
		switch (_mode)
		{
		case Mode.Obliq:
			num6 = Math.Sqrt(2.0 / num6);
			y = _ymf * num6 * (_cosb1 * num4 - _sinb1 * num5 * num);
			x = _xmf * num6 * num5 * num2;
			break;
		case Mode.Equit:
			num6 = Math.Sqrt(2.0 / (1.0 + num5 * num));
			y = num6 * num4 * _ymf;
			x = _xmf * num6 * num5 * num2;
			break;
		default:
			if (num3 >= 0.0)
			{
				num6 = Math.Sqrt(num3);
				x = num6 * num2;
				y = num * ((_mode == Mode.SPole) ? num6 : (0.0 - num6));
			}
			break;
		}
		x *= _a;
		y *= _a;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a;
		y /= _a;
		Mode mode = _mode;
		double num4;
		if ((uint)(mode - 2) <= 1u)
		{
			x /= _dd;
			y *= _dd;
			double num = MapProjection.Hypot(x, y);
			if (num < 1E-10)
			{
				lam = 0.0;
				phi = _phi0;
				return;
			}
			double num2 = 2.0 * Math.Asin(0.5 * num / _rq);
			double num3 = Math.Cos(num2);
			num2 = Math.Sin(num2);
			x *= num2;
			if (_mode == Mode.Obliq)
			{
				num4 = num3 * _sinb1 + y * num2 * _cosb1 / num;
				y = num * _cosb1 * num3 - y * _sinb1 * num2;
			}
			else
			{
				num4 = y * num2 / num;
				y = num * num3;
			}
		}
		else
		{
			if (_mode == Mode.NPole)
			{
				y = 0.0 - y;
			}
			double num5 = x * x + y * y;
			if (num5 == 0.0)
			{
				lam = 0.0;
				phi = _phi0;
				return;
			}
			num4 = 1.0 - num5 / _qp;
			if (_mode == Mode.SPole)
			{
				num4 = 0.0 - num4;
			}
		}
		lam = Math.Atan2(x, y);
		phi = MapProjection.InvQsfn(num4 * _qp, _e, _oneEs);
	}
}
