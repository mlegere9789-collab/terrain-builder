using System;

namespace Terra.Geodesy;

/// <summary>
/// New Zealand Map Grid (EPSG method 9811, PROJ <c>nzmg</c>): the conformal projection of the New Zealand Geodetic Datum 1949 given by complex polynomials of
/// Guidance Note 7-2 (the series of the EPSG method: a real series of degree 9 in the latitude difference, then a complex polynomial of degree 6). The grid is
/// defined on the International 1924 ellipsoid (a = 6 378 388 m); like PROJ, the semi-major axis is that of the definition, whatever ellipsoid is passed.
/// </summary>
public sealed class NewZealandMapGrid : MapProjection
{
	private const double A = 6378388.0;

	private const double Sec5ToRad = 0.4848136811095359935899141023;

	private const double RadToSec5 = 2.062648062470963551564733573;

	// the real series: the latitude difference (in 1e-5 arc-seconds) to the isometric part of the grid northing
	private static readonly double[] Tpsi = { 0.6399175073, -0.1358797613, 0.063294409, -0.02526853, 0.0117879, -0.0055161, 0.0026906, -0.001333, 0.00067, -0.00034 };

	// the complex polynomial, coefficients B1 to B6 as (real, imaginary)
	private static readonly double[] BfR = { 0.7557853228, 0.249204646, -0.001541739, -0.10162907, -0.26623489, -0.6870983 };

	private static readonly double[] BfI = { 0.0, 0.003371507, 0.041058560, 0.01727609, -0.36249218, -1.1651967 };

	// the inverse real series
	private static readonly double[] Tphi = { 1.5627014243, 0.5185406398, -0.03333098, -0.1052906, -0.0368594, 0.007317, 0.01220, 0.00394, -0.0013 };

	private readonly double _phi0;

	public override string Method => "nzmg";

	public NewZealandMapGrid(double lat0)
	{
		_phi0 = lat0;
	}

	/// <summary>z * (C1 + C2 z + ... + Cn z^(n-1)) and its derivative with respect to z (the polynomial of PROJ's pj_zpolyd1).</summary>
	private static void ZPoly(double zr, double zi, out double pr, out double pi, out double dr, out double di)
	{
		int n = BfR.Length - 1;
		double ar = BfR[n];
		double ai = BfI[n];
		double br = ar;
		double bi = ai;
		bool first = true;
		for (int i = n - 1; i >= 0; i--)
		{
			if (first)
			{
				first = false;
			}
			else
			{
				double t = br;
				br = ar + zr * t - zi * bi;
				bi = ai + zr * bi + zi * t;
			}
			double t2 = ar;
			ar = BfR[i] + zr * t2 - zi * ai;
			ai = BfI[i] + zr * ai + zi * t2;
		}
		double tb = br;
		br = ar + zr * tb - zi * bi;
		bi = ai + zr * bi + zi * tb;
		double ta = ar;
		ar = zr * ta - zi * ai;
		ai = zr * ai + zi * ta;
		pr = ar;
		pi = ai;
		dr = br;
		di = bi;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double d = (phi - _phi0) * RadToSec5;
		double real = Tpsi[Tpsi.Length - 1];
		for (int i = Tpsi.Length - 2; i >= 0; i--)
		{
			real = Tpsi[i] + d * real;
		}
		real *= d;
		ZPoly(real, lam, out double pr, out double pi, out _, out _);
		x = A * pi;
		y = A * pr;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double yr = y / A;
		double xr = x / A;
		double pr = yr;
		double pi = xr;
		bool converged = false;
		for (int nn = 0; nn < 20; nn++)
		{
			ZPoly(pr, pi, out double fr, out double fi, out double dr, out double di);
			fr -= yr;
			fi -= xr;
			double den = dr * dr + di * di;
			double dpr = -(fr * dr + fi * di) / den;
			double dpi = -(fi * dr - fr * di) / den;
			pr += dpr;
			pi += dpi;
			if (Math.Abs(dpr) + Math.Abs(dpi) <= 1E-10)
			{
				converged = true;
				break;
			}
		}
		if (!converged)
		{
			throw new CrsException("New Zealand Map Grid: the inverse did not converge (the point is far outside the grid).");
		}
		lam = pi;
		double p = Tphi[Tphi.Length - 1];
		for (int i = Tphi.Length - 2; i >= 0; i--)
		{
			p = Tphi[i] + pr * p;
		}
		phi = _phi0 + pr * p * Sec5ToRad;
	}
}
