using System;

namespace Terra.Geodesy;

/// <summary>
/// Hyperbolic Cassini-Soldner (EPSG method 9833, PROJ <c>cass +hyperbolic</c>): the Cassini-Soldner series of Guidance Note 7-2 with the correction of the
/// northing by minus the cube of the unreduced northing divided by six rho nu (the Vanua Levu grid of Fiji). The forward series is that of PROJ; the inverse
/// starts from the series of the Guidance Note and is refined by Newton's method on the forward projection (the generic inversion of PROJ), so it is the exact
/// inverse of the forward formulas.
/// </summary>
public sealed class HyperbolicCassini : MapProjection
{
	private const double C1 = 1.0 / 6.0;

	private const double C2 = 1.0 / 120.0;

	private const double C3 = 1.0 / 24.0;

	private const double C4 = 1.0 / 3.0;

	private const double C5 = 1.0 / 15.0;

	private readonly double _a;

	private readonly double _es;

	private readonly double[] _en;

	private readonly double _m0;

	public override string Method => "cass (hyperbolic)";

	public HyperbolicCassini(Ellipsoid el, double lat0)
	{
		_a = el.A;
		_es = el.E2;
		_en = MapProjection.EnFn(_es);
		_m0 = MapProjection.MlFn(lat0, Math.Sin(lat0), Math.Cos(lat0), _en);
	}

	private void Unit(double lam, double phi, out double x, out double y)
	{
		double sinphi = Math.Sin(phi);
		double cosphi = Math.Cos(phi);
		double m = MapProjection.MlFn(phi, sinphi, cosphi, _en);
		double nuSquare = 1.0 / (1.0 - _es * sinphi * sinphi);
		double nu = Math.Sqrt(nuSquare);
		double tanphi = Math.Tan(phi);
		double t = tanphi * tanphi;
		double a = lam * cosphi;
		double c = _es * (cosphi * cosphi) / (1.0 - _es);
		double a2 = a * a;
		x = nu * a * (1.0 - a2 * t * (C1 + (8.0 - t + 8.0 * c) * a2 * C2));
		y = m - _m0 + nu * tanphi * a2 * (0.5 + (5.0 - t + 6.0 * c) * a2 * C3);
		double rho = nuSquare * (1.0 - _es) * nu;
		y -= y * y * y / (6.0 * rho * nu);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		Unit(lam, phi, out double ux, out double uy);
		x = _a * ux;
		y = _a * uy;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double xr = x / _a;
		double yr = y / _a;
		double phi1 = MapProjection.InvMlFn(_m0 + yr, _es, _en);
		double tanphi1 = Math.Tan(phi1);
		double t1 = tanphi1 * tanphi1;
		double sinphi1 = Math.Sin(phi1);
		double nu1Square = 1.0 / (1.0 - _es * sinphi1 * sinphi1);
		double nu1 = Math.Sqrt(nu1Square);
		double rho1 = nu1Square * (1.0 - _es) * nu1;
		double d = xr / nu1;
		double d2 = d * d;
		phi = phi1 - nu1 * tanphi1 / rho1 * d2 * (0.5 - (1.0 + 3.0 * t1) * d2 * C3);
		lam = d * (1.0 + t1 * d2 * (-C4 + (1.0 + 3.0 * t1) * d2 * C5)) / Math.Cos(phi1);
		for (int i = 0; i < 25; i++)
		{
			Unit(lam, phi, out double fx, out double fy);
			double dx = fx - xr;
			double dy = fy - yr;
			if (Math.Abs(dx) < 1E-13 && Math.Abs(dy) < 1E-13)
			{
				return;
			}
			const double h = 1E-6;
			Unit(lam + h, phi, out double lx, out double ly);
			Unit(lam, phi + h, out double px, out double py);
			double xl = (lx - fx) / h;
			double yl = (ly - fy) / h;
			double xp = (px - fx) / h;
			double yp = (py - fy) / h;
			double det = xl * yp - xp * yl;
			if (det == 0.0)
			{
				break;
			}
			lam -= (dx * yp - dy * xp) / det;
			phi -= (dy * xl - dx * yl) / det;
		}
	}
}
