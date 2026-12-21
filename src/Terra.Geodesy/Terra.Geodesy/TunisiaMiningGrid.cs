using System;

namespace Terra.Geodesy;

/// <summary>
/// Tunisia Mining Grid (EPSG method 9816): the grid of the Tunisian mining concessions, a plain rectangular grid on the longitude and latitude in grads,
/// 0.012185 grad of longitude per kilometre of easting and, per kilometre of northing, 0.010015 grad of latitude north of the false origin and 0.01002 grad
/// south of it (Guidance Note 7-2, method 9816, used with a prime meridian other than Greenwich by its EPSG definition). The projection is not conformal and has no ellipsoid
/// parameter; the coordinates are in metres here (the CRS counts kilometres).
/// </summary>
public sealed class TunisiaMiningGrid : MapProjection
{
	private const double GradPerRad = 200.0 / Math.PI;

	private const double LonGradPerKm = 0.012185;

	private const double LatGradPerKmNorth = 0.010015;

	private const double LatGradPerKmSouth = 0.01002;

	private readonly double _phi0Grad;

	public override string Method => "tunisia_mining";

	public TunisiaMiningGrid(double lat0)
	{
		_phi0Grad = lat0 * GradPerRad;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double phiGrad = phi * GradPerRad;
		x = 1000.0 * lam * GradPerRad / LonGradPerKm;
		y = 1000.0 * (phiGrad - _phi0Grad) / (phiGrad > _phi0Grad ? LatGradPerKmNorth : LatGradPerKmSouth);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double northKm = y / 1000.0;
		double phiGrad = _phi0Grad + northKm * (northKm > 0.0 ? LatGradPerKmNorth : LatGradPerKmSouth);
		phi = phiGrad / GradPerRad;
		lam = x / 1000.0 * LonGradPerKm / GradPerRad;
	}
}
