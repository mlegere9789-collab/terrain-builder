using System;

namespace Terra.Geodesy;

/// <summary>
/// Krovak Modified and Krovak Modified (North Orientated) (EPSG methods 1042 and 1043, PROJ <c>mod_krovak</c>): the Krovak oblique conic conformal projection of
/// <see cref="Krovak"/> followed by the polynomial correction of the S-JTSK/05 realisation (the coefficients C1 to C10 and the reduction point X0, Y0 of EPSG
/// Guidance Note 7-2, method 1042, as published by the Czech office ZU). The result is the easting and northing of the CRS orientation of PROJ:
/// <c>E = -(westing)</c> and <c>N = -(southing)</c>, the false values being added on the negative side as PROJ does; the axis mapping of the CRS ("south, west" for
/// EPSG:5515, "east, north" for EPSG:5516) turns them into the CRS's own order.
/// </summary>
public sealed class ModifiedKrovak : MapProjection
{
	private const double X0 = 1089000.0;

	private const double Y0 = 654000.0;

	private const double C1 = 2.946529277E-02;

	private const double C2 = 2.515965696E-02;

	private const double C3 = 1.193845912E-07;

	private const double C4 = -4.668270147E-07;

	private const double C5 = 9.233980362E-12;

	private const double C6 = 1.523735715E-12;

	private const double C7 = 1.696780024E-18;

	private const double C8 = 4.408314235E-18;

	private const double C9 = -8.331083518E-24;

	private const double C10 = -3.689471323E-24;

	private const double S0 = 1.37008346281555;

	private const double Uq = 1.04216856380474;

	private readonly double _a;

	private readonly double _e;

	private readonly double _alpha;

	private readonly double _k;

	private readonly double _n;

	private readonly double _ro0;

	private readonly double _ad;

	private readonly double _falseEasting;

	private readonly double _falseNorthing;

	public override string Method => "mod_krovak";

	/// <param name="falseEasting">The false easting (metres): PROJ reflects the coordinates about it, see the class remarks.</param>
	public ModifiedKrovak(Ellipsoid el, double lat0, double k0, double falseEasting, double falseNorthing)
	{
		_a = el.A;
		_e = el.E;
		_falseEasting = falseEasting;
		_falseNorthing = falseNorthing;
		double es = el.E2;
		_alpha = Math.Sqrt(1.0 + es * Math.Pow(Math.Cos(lat0), 4.0) / (1.0 - es));
		double u0 = Math.Asin(Math.Sin(lat0) / _alpha);
		double g = Math.Pow((1.0 + _e * Math.Sin(lat0)) / (1.0 - _e * Math.Sin(lat0)), _alpha * _e / 2.0);
		_k = Math.Tan(u0 / 2.0 + Math.PI / 4.0) / Math.Pow(Math.Tan(lat0 / 2.0 + Math.PI / 4.0), _alpha) * g;
		double n0 = Math.Sqrt(1.0 - es) / (1.0 - es * Math.Pow(Math.Sin(lat0), 2.0));
		_n = Math.Sin(S0);
		_ro0 = k0 * n0 / Math.Tan(S0);
		_ad = Math.PI / 2.0 - Uq;
	}

	private static void Correction(double xr, double yr, out double dX, out double dY)
	{
		double xr2 = xr * xr;
		double yr2 = yr * yr;
		double xr4 = xr2 * xr2;
		double yr4 = yr2 * yr2;
		dX = C1 + C3 * xr - C4 * yr - 2.0 * C6 * xr * yr + C5 * (xr2 - yr2) + C7 * xr * (xr2 - 3.0 * yr2) - C8 * yr * (3.0 * xr2 - yr2) + 4.0 * C9 * xr * yr * (xr2 - yr2) + C10 * (xr4 + yr4 - 6.0 * xr2 * yr2);
		dY = C2 + C3 * yr + C4 * xr + 2.0 * C5 * xr * yr + C6 * (xr2 - yr2) + C8 * xr * (xr2 - 3.0 * yr2) + C7 * yr * (3.0 * xr2 - yr2) - 4.0 * C10 * xr * yr * (xr2 - yr2) + C9 * (xr4 + yr4 - 6.0 * xr2 * yr2);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double gfi = Math.Pow((1.0 + _e * Math.Sin(phi)) / (1.0 - _e * Math.Sin(phi)), _alpha * _e / 2.0);
		double u = 2.0 * (Math.Atan(_k * Math.Pow(Math.Tan(phi / 2.0 + Math.PI / 4.0), _alpha) / gfi) - Math.PI / 4.0);
		double deltav = -lam * _alpha;
		double s = Math.Asin(Math.Cos(_ad) * Math.Sin(u) + Math.Sin(_ad) * Math.Cos(u) * Math.Cos(deltav));
		double cosS = Math.Cos(s);
		if (cosS < 1E-12)
		{
			x = 0.0;
			y = 0.0;
			return;
		}
		double d = Math.Asin(Math.Cos(u) * Math.Sin(deltav) / cosS);
		double eps = _n * d;
		double rho = _ro0 * Math.Pow(Math.Tan(S0 / 2.0 + Math.PI / 4.0), _n) / Math.Pow(Math.Tan(s / 2.0 + Math.PI / 4.0), _n);
		// southing and westing, in units of a
		double south = rho * Math.Cos(eps);
		double west = rho * Math.Sin(eps);
		double dX;
		double dY;
		Correction(south * _a - X0, west * _a - Y0, out dX, out dY);
		south -= dX / _a;
		west -= dY / _a;
		x = -west * _a - 2.0 * _falseEasting;
		y = -south * _a - 2.0 * _falseNorthing;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double west = -(x + 2.0 * _falseEasting) / _a;
		double south = -(y + 2.0 * _falseNorthing) / _a;
		double dX;
		double dY;
		Correction(south * _a - X0, west * _a - Y0, out dX, out dY);
		south += dX / _a;
		west += dY / _a;
		double rho = Math.Sqrt(south * south + west * west);
		double eps = Math.Atan2(west, south);
		double d = eps / Math.Sin(S0);
		double s = rho == 0.0 ? Math.PI / 2.0 : 2.0 * (Math.Atan(Math.Pow(_ro0 / rho, 1.0 / _n) * Math.Tan(S0 / 2.0 + Math.PI / 4.0)) - Math.PI / 4.0);
		double u = Math.Asin(Math.Cos(_ad) * Math.Sin(s) - Math.Sin(_ad) * Math.Cos(s) * Math.Cos(d));
		double deltav = Math.Asin(Math.Cos(s) * Math.Sin(d) / Math.Cos(u));
		lam = -deltav / _alpha;
		double fi1 = u;
		double fi = u;
		for (int i = 0; i < 100; i++)
		{
			fi = 2.0 * (Math.Atan(Math.Pow(_k, -1.0 / _alpha) * Math.Pow(Math.Tan(u / 2.0 + Math.PI / 4.0), 1.0 / _alpha) * Math.Pow((1.0 + _e * Math.Sin(fi1)) / (1.0 - _e * Math.Sin(fi1)), _e / 2.0)) - Math.PI / 4.0);
			if (Math.Abs(fi1 - fi) < 1E-15)
			{
				break;
			}
			fi1 = fi;
		}
		phi = fi;
	}
}
