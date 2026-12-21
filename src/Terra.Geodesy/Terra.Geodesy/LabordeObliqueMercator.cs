using System;

namespace Terra.Geodesy;

/// <summary>
/// Laborde Oblique Mercator (EPSG method 9813, PROJ <c>labrd</c>): the projection of the Madagascar grids (Tananarive / Laborde), an oblique conformal
/// cylindrical projection with Laborde's series in the grid coordinates (Guidance Note 7-2, method 9813; algorithm of PROJ's labrd). Only the ellipsoidal form
/// exists.
/// </summary>
public sealed class LabordeObliqueMercator : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _phi0;

	private readonly double _k0;

	private readonly double _kRg;

	private readonly double _p0s;

	private readonly double _bigA;

	private readonly double _c;

	private readonly double _ca;

	private readonly double _cb;

	private readonly double _cc;

	private readonly double _cd;

	public override string Method => "labrd";

	/// <param name="azimuth">Azimuth of the initial line at the projection centre, in radians.</param>
	public LabordeObliqueMercator(Ellipsoid el, double lat0, double azimuth, double k0)
	{
		if (lat0 == 0.0)
		{
			throw new CrsException("Laborde Oblique Mercator: the latitude of the projection centre must not be zero.");
		}
		_a = el.A;
		_e = el.E;
		_phi0 = lat0;
		_k0 = k0;
		double es = el.E2;
		double sinp = Math.Sin(lat0);
		double t = 1.0 - es * sinp * sinp;
		double n = 1.0 / Math.Sqrt(t);
		double r = (1.0 - es) * n / t;
		_kRg = k0 * Math.Sqrt(n * r);
		_p0s = Math.Atan(Math.Sqrt(r / n) * Math.Tan(lat0));
		_bigA = sinp / Math.Sin(_p0s);
		t = _e * sinp;
		_c = 0.5 * _e * _bigA * Math.Log((1.0 + t) / (1.0 - t)) - _bigA * Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * lat0)) + Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * _p0s));
		t = azimuth + azimuth;
		_cb = 1.0 / (12.0 * _kRg * _kRg);
		_ca = (1.0 - Math.Cos(t)) * _cb;
		_cb *= Math.Sin(t);
		_cc = 3.0 * (_ca * _ca - _cb * _cb);
		_cd = 6.0 * _ca * _cb;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double v1 = _bigA * Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * phi));
		double t = _e * Math.Sin(phi);
		double v2 = 0.5 * _e * _bigA * Math.Log((1.0 + t) / (1.0 - t));
		double ps = 2.0 * (Math.Atan(Math.Exp(v1 - v2 + _c)) - Math.PI / 4.0);
		double i1 = ps - _p0s;
		double cosps = Math.Cos(ps);
		double cosps2 = cosps * cosps;
		double sinps = Math.Sin(ps);
		double sinps2 = sinps * sinps;
		double i4 = _bigA * cosps;
		double i2 = 0.5 * _bigA * i4 * sinps;
		double i3 = i2 * _bigA * _bigA * (5.0 * cosps2 - sinps2) / 12.0;
		double i6 = i4 * _bigA * _bigA;
		double i5 = i6 * (cosps2 - sinps2) / 6.0;
		i6 *= _bigA * _bigA * (5.0 * cosps2 * cosps2 + sinps2 * (sinps2 - 18.0 * cosps2)) / 120.0;
		t = lam * lam;
		double px = _kRg * lam * (i4 + t * (i5 + t * i6));
		double py = _kRg * (i1 + t * (i2 + t * i3));
		double x2 = px * px;
		double y2 = py * py;
		double w1 = 3.0 * px * y2 - px * x2;
		double w2 = py * y2 - 3.0 * x2 * py;
		px += _ca * w1 + _cb * w2;
		py += _ca * w2 - _cb * w1;
		x = _a * px;
		y = _a * py;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double px = x / _a;
		double py = y / _a;
		double x2 = px * px;
		double y2 = py * py;
		double v1 = 3.0 * px * y2 - px * x2;
		double v2 = py * y2 - 3.0 * x2 * py;
		double v3 = px * (5.0 * y2 * y2 + x2 * (-10.0 * y2 + x2));
		double v4 = py * (5.0 * x2 * x2 + y2 * (-10.0 * x2 + y2));
		px += -_ca * v1 - _cb * v2 + _cc * v3 + _cd * v4;
		py += _cb * v1 - _ca * v2 - _cd * v3 + _cc * v4;
		double ps = _p0s + py / _kRg;
		double pe = ps + _phi0 - _p0s;
		double t = 0.0;
		for (int i = 0; i < 20; i++)
		{
			double w1 = _bigA * Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * pe));
			double tpe = _e * Math.Sin(pe);
			double w2 = 0.5 * _e * _bigA * Math.Log((1.0 + tpe) / (1.0 - tpe));
			t = ps - 2.0 * (Math.Atan(Math.Exp(w1 - w2 + _c)) - Math.PI / 4.0);
			pe += t;
			if (Math.Abs(t) < 1E-15)
			{
				break;
			}
		}
		t = _e * Math.Sin(pe);
		t = 1.0 - t * t;
		double re = (1.0 - _e * _e) / (t * Math.Sqrt(t));
		t = Math.Tan(ps);
		double t2 = t * t;
		double s = _kRg * _kRg;
		double d = re * _k0 * _kRg;
		double i7 = t / (2.0 * d);
		double i8 = t * (5.0 + 3.0 * t2) / (24.0 * d * s);
		d = Math.Cos(ps) * _kRg * _bigA;
		double i9 = 1.0 / d;
		d *= s;
		double i10 = (1.0 + 2.0 * t2) / (6.0 * d);
		double i11 = (5.0 + t2 * (28.0 + 24.0 * t2)) / (120.0 * d * s);
		x2 = px * px;
		phi = pe + x2 * (-i7 + i8 * x2);
		lam = px * (i9 + x2 * (-i10 + x2 * i11));
	}
}
