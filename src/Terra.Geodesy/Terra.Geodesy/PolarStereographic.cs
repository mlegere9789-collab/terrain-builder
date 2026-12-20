using System;

namespace Terra.Geodesy;

public sealed class PolarStereographic : MapProjection
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _akm1;

	private readonly bool _north;

	public override string Method => "stere";

	public PolarStereographic(Ellipsoid el, double lat0, double latTs, double k0, bool hasLatTs)
	{
		_a = el.A;
		_e = el.E;
		_north = lat0 > 0.0;
		double num = (hasLatTs ? Math.Abs(latTs) : (Math.PI / 2.0));
		if (Math.Abs(num - Math.PI / 2.0) < 1E-10)
		{
			_akm1 = ((_e == 0.0) ? (2.0 * k0) : (2.0 * k0 / Math.Sqrt(Math.Pow(1.0 + _e, 1.0 + _e) * Math.Pow(1.0 - _e, 1.0 - _e))));
			return;
		}
		if (_e == 0.0)
		{
			_akm1 = 1.0 + Math.Sin(num);
			return;
		}
		double num2 = Math.Sin(num);
		_akm1 = Math.Cos(num) / MapProjection.Tsfn(num, num2, _e) / Math.Sqrt(1.0 - _e * _e * num2 * num2);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = (_north ? phi : (0.0 - phi));
		double num2 = ((_e == 0.0) ? Math.Tan(Math.PI / 4.0 - num / 2.0) : MapProjection.Tsfn(num, Math.Sin(num), _e));
		double num3 = _a * _akm1 * num2;
		x = num3 * Math.Sin(lam);
		y = (_north ? ((0.0 - num3) * Math.Cos(lam)) : (num3 * Math.Cos(lam)));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double num = MapProjection.Hypot(x, y) / (_a * _akm1);
		double num2 = ((_e == 0.0) ? (Math.PI / 2.0 - 2.0 * Math.Atan(num)) : MapProjection.Phi2(num, _e));
		if (num == 0.0)
		{
			lam = 0.0;
			phi = (_north ? (Math.PI / 2.0) : (-Math.PI / 2.0));
		}
		else
		{
			phi = (_north ? num2 : (0.0 - num2));
			lam = (_north ? Math.Atan2(x, 0.0 - y) : Math.Atan2(x, y));
		}
	}
}
