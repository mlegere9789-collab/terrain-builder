using System;

namespace Terra.Geodesy;

public sealed class CylindricalEqualArea : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _oneEs;

	private readonly double _k0;

	private readonly double _qp;

	public override string Method => "cea";

	public CylindricalEqualArea(Ellipsoid el, double latTs, double k0, bool hasTs)
	{
		_a = el.A;
		_e = el.E;
		_oneEs = el.OneEs;
		if (hasTs)
		{
			double num = Math.Sin(latTs);
			k0 = Math.Cos(latTs) / Math.Sqrt(1.0 - el.E2 * num * num);
		}
		_k0 = k0;
		_qp = MapProjection.Qsfn(1.0, _e, _oneEs);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		x = _a * _k0 * lam;
		y = _a * 0.5 * MapProjection.Qsfn(Math.Sin(phi), _e, _oneEs) / _k0;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		lam = x / (_a * _k0);
		phi = MapProjection.InvQsfn(2.0 * y * _k0 / _a, _e, _oneEs);
	}
}
