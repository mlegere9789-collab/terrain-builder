using System;

namespace Terra.Geodesy;

/// <summary>
/// Colombia Urban (EPSG method 1052, PROJ <c>col_urban</c>): the urban grids of Colombia, a Transverse-Mercator-like projection on an ellipsoid raised to the height of the projection plane (h_0).
/// Notation and formulas of IOGP Publication 373-7-2 (Geomatics Guidance Note 7, part 2, March 2020), as PROJ implements them.
/// </summary>
public sealed class ColombiaUrban : MapProjection
{
	private readonly double _a;
	private readonly double _es;
	private readonly double _phi0;
	private readonly double _h0;
	private readonly double _rho0;
	private readonly double _A;
	private readonly double _B;
	private readonly double _C;
	private readonly double _D;

	public override string Method => "col_urban";

	/// <param name="heightM">Height of the projection plane above the ellipsoid, in metres (the parameter h_0).</param>
	public ColombiaUrban(Ellipsoid el, double lat0, double heightM)
	{
		_a = el.A;
		_es = el.E2;
		_phi0 = lat0;
		_h0 = heightM / _a;
		double sin0 = Math.Sin(lat0);
		double nu0 = 1.0 / Math.Sqrt(1.0 - _es * sin0 * sin0);
		_A = 1.0 + _h0 / nu0;
		_rho0 = (1.0 - _es) / Math.Pow(1.0 - _es * sin0 * sin0, 1.5);
		_B = Math.Tan(lat0) / (2.0 * _rho0 * nu0);
		_C = 1.0 + _h0;
		_D = _rho0 * (1.0 + _h0 / (1.0 - _es));
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double cosphi = Math.Cos(phi);
		double sinphi = Math.Sin(phi);
		double nu = 1.0 / Math.Sqrt(1.0 - _es * sinphi * sinphi);
		double lamNuCosphi = lam * nu * cosphi;
		x = _a * _A * lamNuCosphi;
		double sinM = Math.Sin(0.5 * (phi + _phi0));
		double rhoM = (1.0 - _es) / Math.Pow(1.0 - _es * sinM * sinM, 1.5);
		double g = 1.0 + _h0 / rhoM;
		y = _a * g * _rho0 * ((phi - _phi0) + _B * lamNuCosphi * lamNuCosphi);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a;
		y /= _a;
		phi = _phi0 + y / _D - _B * (x / _C) * (x / _C);
		double sinphi = Math.Sin(phi);
		double nu = 1.0 / Math.Sqrt(1.0 - _es * sinphi * sinphi);
		lam = x / (_C * nu * Math.Cos(phi));
	}
}
