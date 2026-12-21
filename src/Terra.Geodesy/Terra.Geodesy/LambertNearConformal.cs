using System;

namespace Terra.Geodesy;

/// <summary>
/// Lambert Conic Near-Conformal (EPSG method 9817): the Lambert conic with the cone made near-conformal by a cubic term in the meridian distance
/// (Guidance Note 7-2, method 9817; the projection of the Levant zones, EPSG:22700 Deir ez Zor / Levant Zone).
/// <code>m = S - S0;  M = k0 (m + A m3);  r = r0 - M;  theta = (lambda - lambda0) sin(phi0);  E = FE + r sin(theta);  N = FN + M + r sin(theta) tan(theta / 2)</code>
/// with S(phi) the meridian distance in the series of the third flattening n, r0 = k0 nu0 / tan(phi0) and A = 1 / (6 rho0 nu0).
/// </summary>
public sealed class LambertNearConformal : MapProjection
{
	private readonly double _phi0;

	private readonly double _sinPhi0;

	private readonly double _k0;

	private readonly double _bigA;

	private readonly double _r0;

	private readonly double _s0;

	private readonly double[] _c = new double[5];

	public override string Method => "lcc_nearconformal";

	public LambertNearConformal(Ellipsoid el, double lat0, double k0)
	{
		if (Math.Abs(lat0) < 1E-10 || Math.Abs(Math.Abs(lat0) - Math.PI / 2.0) < 1E-10)
		{
			throw new CrsException("Lambert conic near-conformal: the latitude of natural origin must not be on the equator or at a pole.");
		}
		double a = el.A;
		double es = el.E2;
		double f = el.F;
		double n = f / (2.0 - f);
		double n2 = n * n;
		double n3 = n2 * n;
		double n4 = n3 * n;
		double n5 = n4 * n;
		_c[0] = a * (1.0 - n + 5.0 * (n2 - n3) / 4.0 + 81.0 * (n4 - n5) / 64.0);
		_c[1] = 3.0 * a * (n - n2 + 7.0 * (n3 - n4) / 8.0 + 55.0 * n5 / 64.0) / 2.0;
		_c[2] = 15.0 * a * (n2 - n3 + 3.0 * (n4 - n5) / 4.0) / 16.0;
		_c[3] = 35.0 * a * (n3 - n4 + 11.0 * n5 / 16.0) / 48.0;
		_c[4] = 315.0 * a * (n4 - n5) / 512.0;
		_phi0 = lat0;
		_sinPhi0 = Math.Sin(lat0);
		_k0 = k0;
		double w = 1.0 - es * _sinPhi0 * _sinPhi0;
		double nu0 = a / Math.Sqrt(w);
		double rho0 = a * (1.0 - es) / (w * Math.Sqrt(w));
		_bigA = 1.0 / (6.0 * rho0 * nu0);
		_r0 = k0 * nu0 / Math.Tan(lat0);
		_s0 = S(lat0);
	}

	private double S(double phi)
	{
		return _c[0] * phi - _c[1] * Math.Sin(2.0 * phi) + _c[2] * Math.Sin(4.0 * phi) - _c[3] * Math.Sin(6.0 * phi) + _c[4] * Math.Sin(8.0 * phi);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double m = S(phi) - _s0;
		double bigM = _k0 * (m + _bigA * m * m * m);
		double r = _r0 - bigM;
		double theta = lam * _sinPhi0;
		x = r * Math.Sin(theta);
		y = bigM + r * Math.Sin(theta) * Math.Tan(theta / 2.0);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double sign = _phi0 < 0.0 ? -1.0 : 1.0;
		double u = _r0 - y;
		double theta = Math.Atan2(sign * x, sign * u);
		double bigM = _r0 - sign * Hypot(x, u);
		double m = bigM / _k0;
		for (int i = 0; i < 20; i++)
		{
			double step = (bigM - _k0 * (m + _bigA * m * m * m)) / (_k0 * (1.0 + 3.0 * _bigA * m * m));
			m += step;
			if (Math.Abs(step) < 1E-12)
			{
				break;
			}
		}
		phi = _phi0 + m / _c[0];
		for (int i = 0; i < 20; i++)
		{
			double ds = _c[0] - 2.0 * _c[1] * Math.Cos(2.0 * phi) + 4.0 * _c[2] * Math.Cos(4.0 * phi) - 6.0 * _c[3] * Math.Cos(6.0 * phi) + 8.0 * _c[4] * Math.Cos(8.0 * phi);
			double step = (m + _s0 - S(phi)) / ds;
			phi += step;
			if (Math.Abs(step) < 1E-15)
			{
				break;
			}
		}
		lam = theta / _sinPhi0;
	}
}
