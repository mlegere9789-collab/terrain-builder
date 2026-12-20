using System;

namespace Terra.Geodesy;

public sealed class AlbersEqualArea : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _oneEs;

	private readonly double _n;

	private readonly double _c;

	private readonly double _dd;

	private readonly double _rho0;

	public override string Method => "aea";

	public AlbersEqualArea(Ellipsoid el, double lat0, double lat1, double lat2)
	{
		_a = el.A;
		_e = el.E;
		_oneEs = el.OneEs;
		double num = Math.Sin(lat1);
		double cosphi = Math.Cos(lat1);
		double num2 = MapProjection.Msfn(num, cosphi, el.E2);
		double num3 = MapProjection.Qsfn(num, _e, _oneEs);
		_n = num;
		if (Math.Abs(lat1 - lat2) >= 1E-10)
		{
			double sinphi = Math.Sin(lat2);
			double num4 = MapProjection.Msfn(sinphi, Math.Cos(lat2), el.E2);
			double num5 = MapProjection.Qsfn(sinphi, _e, _oneEs);
			_n = (num2 * num2 - num4 * num4) / (num5 - num3);
		}
		_c = num2 * num2 + _n * num3;
		_dd = 1.0 / _n;
		_rho0 = _dd * Math.Sqrt(_c - _n * MapProjection.Qsfn(Math.Sin(lat0), _e, _oneEs));
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = _c - _n * MapProjection.Qsfn(Math.Sin(phi), _e, _oneEs);
		if (num < 0.0)
		{
			throw new CrsException("Albers: latitude outside the projection domain.");
		}
		num = _dd * Math.Sqrt(num);
		double num2 = lam * _n;
		x = _a * num * Math.Sin(num2);
		y = _a * (_rho0 - num * Math.Cos(num2));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a;
		y = _rho0 - y / _a;
		double num = MapProjection.Hypot(x, y);
		if (num != 0.0)
		{
			if (_n < 0.0)
			{
				num = 0.0 - num;
				x = 0.0 - x;
				y = 0.0 - y;
			}
			double q = (_c - num / _dd * (num / _dd)) / _n;
			phi = MapProjection.InvQsfn(q, _e, _oneEs);
			lam = Math.Atan2(x, y) / _n;
		}
		else
		{
			lam = 0.0;
			phi = ((_n > 0.0) ? (Math.PI / 2.0) : (-Math.PI / 2.0));
		}
	}
}
