using System;

namespace Terra.Geodesy;

public sealed class LambertConformalConic : MapProjection
{
	private readonly double _n;

	private readonly double _c;

	private readonly double _rho0;

	private readonly double _k0;

	private readonly double _e;

	private readonly double _a;

	public override string Method => "lcc";

	public LambertConformalConic(Ellipsoid el, double lat0, double lat1, double lat2, double k0)
	{
		_e = el.E;
		_a = el.A;
		_k0 = k0;
		double num = Math.Sin(lat1);
		double cosphi = Math.Cos(lat1);
		bool num2 = Math.Abs(lat1 - lat2) >= 1E-10;
		double num3 = MapProjection.Msfn(num, cosphi, el.E2);
		double num4 = MapProjection.Tsfn(lat1, num, el.E);
		_n = num;
		if (num2)
		{
			double sinphi = Math.Sin(lat2);
			double num5 = MapProjection.Msfn(sinphi, Math.Cos(lat2), el.E2);
			double num6 = MapProjection.Tsfn(lat2, sinphi, el.E);
			_n = Math.Log(num3 / num5) / Math.Log(num4 / num6);
		}
		_c = num3 * Math.Pow(num4, 0.0 - _n) / _n;
		_rho0 = ((Math.Abs(Math.Abs(lat0) - Math.PI / 2.0) < 1E-10) ? 0.0 : (_c * Math.Pow(MapProjection.Tsfn(lat0, Math.Sin(lat0), el.E), _n)));
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = ((Math.Abs(Math.Abs(phi) - Math.PI / 2.0) < 1E-10) ? 0.0 : (_c * Math.Pow(MapProjection.Tsfn(phi, Math.Sin(phi), _e), _n)));
		double num2 = lam * _n;
		x = _a * _k0 * num * Math.Sin(num2);
		y = _a * _k0 * (_rho0 - num * Math.Cos(num2));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a * _k0;
		y = _rho0 - y / (_a * _k0);
		double num = MapProjection.Hypot(x, y);
		if (num != 0.0)
		{
			if (_n < 0.0)
			{
				num = 0.0 - num;
				x = 0.0 - x;
				y = 0.0 - y;
			}
			phi = MapProjection.Phi2(Math.Pow(num / _c, 1.0 / _n), _e);
			lam = Math.Atan2(x, y) / _n;
		}
		else
		{
			lam = 0.0;
			phi = ((_n > 0.0) ? (Math.PI / 2.0) : (-Math.PI / 2.0));
		}
	}
}
