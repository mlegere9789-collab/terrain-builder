using System;

namespace Terra.Geodesy;

public sealed class EquidistantCylindrical : MapProjection
{
	private readonly double _a;

	private readonly double _es;

	private readonly double _rc;

	private readonly double _m0;

	private readonly double[] _en;

	public override string Method => "eqc";

	public EquidistantCylindrical(Ellipsoid el, double latTs, double lat0)
	{
		_a = el.A;
		_es = el.E2;
		_en = MapProjection.EnFn(_es);
		double num = Math.Sin(latTs);
		_rc = Math.Cos(latTs) / Math.Sqrt(1.0 - _es * num * num);
		_m0 = MapProjection.MlFn(lat0, Math.Sin(lat0), Math.Cos(lat0), _en);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		x = _a * _rc * lam;
		y = _a * (MapProjection.MlFn(phi, Math.Sin(phi), Math.Cos(phi), _en) - _m0);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		lam = x / (_a * _rc);
		phi = MapProjection.InvMlFn(y / _a + _m0, _es, _en);
	}
}
