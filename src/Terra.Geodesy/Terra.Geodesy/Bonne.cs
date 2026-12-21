using System;

namespace Terra.Geodesy;

/// <summary>
/// Bonne (EPSG method 9827, PROJ <c>bonne</c>) and Bonne (South Orientated) (EPSG method 9828): the equal-area pseudoconical projection of Guidance Note 7-2.
/// <code>rho = a m1 / sin(phi1) + M1 - M;  theta = a m (lambda - lambda0) / rho;  E = FE + rho sin(theta);  N = FN + a m1 / sin(phi1) - rho cos(theta)</code>
/// with m = cos(phi) / sqrt(1 - e2 sin2 phi) and M the meridian arc. The south-orientated method gives the same figure with the coordinates counted southwards
/// and westwards: <c>W = FW - rho sin(theta)</c>, <c>S = FS - (a m1 / sin(phi1) - rho cos(theta))</c>. The core returns the easting and northing that,
/// with the false values added by the caller and the axis mapping "south, west" of the CRS, give those southing and westing (the false values are reflected as
/// in <see cref="ModifiedKrovak"/>).
/// </summary>
public sealed class Bonne : MapProjection
{
	private readonly double _a;

	private readonly double _es;

	private readonly double[] _en;

	private readonly double _apex;

	private readonly double _m1;

	private readonly bool _south;

	private readonly double _x0;

	private readonly double _y0;

	public override string Method => _south ? "bonne_south" : "bonne";

	public Bonne(Ellipsoid el, double lat1, bool southOrientated, double falseEasting, double falseNorthing)
	{
		if (Math.Abs(lat1) < 1E-10)
		{
			throw new CrsException("Bonne: the latitude of natural origin must not be zero.");
		}
		_a = el.A;
		_es = el.E2;
		_en = MapProjection.EnFn(_es);
		_south = southOrientated;
		_x0 = southOrientated ? falseEasting : 0.0;
		_y0 = southOrientated ? falseNorthing : 0.0;
		double sin1 = Math.Sin(lat1);
		_apex = _a * Math.Cos(lat1) / Math.Sqrt(1.0 - _es * sin1 * sin1) / sin1;
		_m1 = _a * MapProjection.MlFn(lat1, sin1, Math.Cos(lat1), _en);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double sinphi = Math.Sin(phi);
		double cosphi = Math.Cos(phi);
		double m = cosphi / Math.Sqrt(1.0 - _es * sinphi * sinphi);
		double rho = _apex + _m1 - _a * MapProjection.MlFn(phi, sinphi, cosphi, _en);
		double theta = Math.Abs(rho) < 1E-9 ? 0.0 : _a * m * lam / rho;
		x = rho * Math.Sin(theta) - 2.0 * _x0;
		y = _apex - rho * Math.Cos(theta) - 2.0 * _y0;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double dx = x + 2.0 * _x0;
		double dy = _apex - (y + 2.0 * _y0);
		double sign = _apex < 0.0 ? -1.0 : 1.0;
		double rho = sign * Hypot(dx, dy);
		phi = MapProjection.InvMlFn((_apex + _m1 - rho) / _a, _es, _en);
		double sinphi = Math.Sin(phi);
		double m = Math.Cos(phi) / Math.Sqrt(1.0 - _es * sinphi * sinphi);
		double theta = Math.Atan2(sign * dx, sign * dy);
		lam = Math.Abs(m) < 1E-15 ? 0.0 : theta * rho / (_a * m);
	}
}
