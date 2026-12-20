using System;

namespace Terra.Geodesy;

/// <summary>American polyconic (EPSG method 9818), ellipsoidal form of PROJ's `poly`: every parallel is an arc of the circle that touches the cone at that latitude.</summary>
public sealed class Polyconic : MapProjection
{
	private const double Tol = 1E-10;

	private const double ITol = 1E-12;

	private readonly double _a;

	private readonly double _es;

	private readonly double _oneEs;

	private readonly double[] _en;

	private readonly double _ml0;

	public override string Method => "poly";

	public Polyconic(Ellipsoid el, double lat0)
	{
		_a = el.A;
		_es = el.E2;
		_oneEs = el.OneEs;
		_en = MapProjection.EnFn(_es);
		_ml0 = MapProjection.MlFn(lat0, Math.Sin(lat0), Math.Cos(lat0), _en);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		if (Math.Abs(phi) <= Tol)
		{
			x = _a * lam;
			y = -_a * _ml0;
			return;
		}
		double sp = Math.Sin(phi);
		double cp = Math.Cos(phi);
		double ms = Math.Abs(cp) > Tol ? MapProjection.Msfn(sp, cp, _es) / sp : 0.0;
		double e = lam * sp;
		x = _a * ms * Math.Sin(e);
		y = _a * ((MapProjection.MlFn(phi, sp, cp, _en) - _ml0) + ms * (1.0 - Math.Cos(e)));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a;
		y = y / _a + _ml0;
		if (Math.Abs(y) <= Tol)
		{
			lam = x;
			phi = 0.0;
			return;
		}
		double r = y * y + x * x;
		phi = y;
		for (int i = 0; i < 20; i++)
		{
			double sp = Math.Sin(phi);
			double cp = Math.Cos(phi);
			double s2ph = sp * cp;
			if (Math.Abs(cp) < ITol)
			{
				throw new CrsException("The polyconic projection cannot be inverted at this point.");
			}
			double mlp = Math.Sqrt(1.0 - _es * sp * sp);
			double c = sp * mlp / cp;
			double ml = MapProjection.MlFn(phi, sp, cp, _en);
			double mlb = ml * ml + r;
			mlp = _oneEs / (mlp * mlp * mlp);
			double dPhi = (ml + ml + c * mlb - 2.0 * y * (c * ml + 1.0)) / (_es * s2ph * (mlb - 2.0 * y * ml) / c + 2.0 * (y - ml) * (c * mlp - 1.0 / s2ph) - mlp - mlp);
			phi += dPhi;
			if (Math.Abs(dPhi) <= ITol)
			{
				break;
			}
		}
		double s = Math.Sin(phi);
		lam = Math.Asin(x * Math.Tan(phi) * Math.Sqrt(1.0 - _es * s * s)) / s;
	}
}
