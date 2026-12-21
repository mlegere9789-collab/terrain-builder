using System;

namespace Terra.Geodesy;

/// <summary>
/// Polar Stereographic (variant C) (EPSG method 9830): the polar stereographic projection that is true at the standard parallel, with the false origin not at
/// the pole but at the intersection of the standard parallel and the longitude of origin (the Terre Adelie grids). It is the polar stereographic of
/// <see cref="PolarStereographic"/> (variant B) with the northing counted from the standard parallel: <c>N = NF + rho cos(lambda - lambda0) - rhoF</c> south of
/// the equator and <c>N = NF - rho cos(lambda - lambda0) + rhoF</c> north of it, with rhoF = a m_F the radius of the standard parallel and E = EF + rho sin(...).
/// </summary>
public sealed class PolarStereographicVariantC : MapProjection
{
	private readonly PolarStereographic _core;

	private readonly double _shift;

	public override string Method => "stere_c";

	public PolarStereographicVariantC(Ellipsoid el, double standardParallel)
	{
		if (Math.Abs(standardParallel) < 1E-10)
		{
			throw new CrsException("Polar stereographic (variant C): the standard parallel must not be on the equator.");
		}
		bool north = standardParallel > 0.0;
		_core = new PolarStereographic(el, north ? Math.PI / 2.0 : -Math.PI / 2.0, standardParallel, 1.0, hasLatTs: true);
		double sinf = Math.Sin(standardParallel);
		double rhoF = el.A * Math.Cos(standardParallel) / Math.Sqrt(1.0 - el.E2 * sinf * sinf);
		_shift = north ? rhoF : -rhoF;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		_core.Forward(lam, phi, out x, out y);
		y += _shift;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		_core.Inverse(x, y - _shift, out lam, out phi);
	}
}
