using System;

namespace Terra.Geodesy;

public sealed class Mercator : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _k0;

	public override string Method => "merc";

	public Mercator(Ellipsoid el, double latTs, double k0, bool useLatTs)
	{
		_a = el.A;
		_e = el.E;
		_k0 = (useLatTs ? MapProjection.Msfn(Math.Sin(latTs), Math.Cos(latTs), el.E2) : k0);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		x = _a * _k0 * lam;
		y = ((_e == 0.0) ? (_a * _k0 * Math.Log(Math.Tan(Math.PI / 4.0 + 0.5 * phi))) : ((0.0 - _a) * _k0 * Math.Log(MapProjection.Tsfn(phi, Math.Sin(phi), _e))));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		lam = x / (_a * _k0);
		phi = ((_e == 0.0) ? (Math.PI / 2.0 - 2.0 * Math.Atan(Math.Exp((0.0 - y) / (_a * _k0)))) : MapProjection.Phi2(Math.Exp((0.0 - y) / (_a * _k0)), _e));
	}
}
