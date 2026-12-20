using System;

namespace Terra.Geodesy;

/// <summary>Equal Earth (Savric, Patterson, Jenny 2018; EPSG method 1078): an equal-area pseudo-cylindrical projection, on the authalic sphere of the ellipsoid.</summary>
public sealed class EqualEarth : MapProjection
{
	private const double A1 = 1.340264;

	private const double A2 = -0.081106;

	private const double A3 = 0.000893;

	private const double A4 = 0.003796;

	private static readonly double M = Math.Sqrt(3.0) / 2.0;

	private readonly double _a;

	private readonly double _e;

	private readonly double _oneEs;

	private readonly double _qp;

	private readonly double _rqda;

	public override string Method => "eqearth";

	public EqualEarth(Ellipsoid el)
	{
		_a = el.A;
		_e = el.E;
		_oneEs = el.OneEs;
		_qp = MapProjection.Qsfn(1.0, _e, _oneEs);
		_rqda = Math.Sqrt(0.5 * _qp);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double sbeta = MapProjection.Qsfn(Math.Sin(phi), _e, _oneEs) / _qp;
		sbeta = Math.Max(-1.0, Math.Min(1.0, sbeta));
		double psi = Math.Asin(M * sbeta);
		double psi2 = psi * psi;
		double psi6 = psi2 * psi2 * psi2;
		x = _a * _rqda * lam * Math.Cos(psi) / (M * (A1 + 3.0 * A2 * psi2 + psi6 * (7.0 * A3 + 9.0 * A4 * psi2)));
		y = _a * _rqda * psi * (A1 + A2 * psi2 + psi6 * (A3 + A4 * psi2));
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		x /= _a * _rqda;
		y /= _a * _rqda;
		double yc = y;
		double y2 = 0.0;
		double y6 = 0.0;
		for (int i = 0; i < 12; i++)
		{
			y2 = yc * yc;
			y6 = y2 * y2 * y2;
			double f = yc * (A1 + A2 * y2 + y6 * (A3 + A4 * y2)) - y;
			double fder = A1 + 3.0 * A2 * y2 + y6 * (7.0 * A3 + 9.0 * A4 * y2);
			yc -= f / fder;
			if (Math.Abs(f) < 1E-14)
			{
				break;
			}
		}
		y2 = yc * yc;
		y6 = y2 * y2 * y2;
		lam = M * x * (A1 + 3.0 * A2 * y2 + y6 * (7.0 * A3 + 9.0 * A4 * y2)) / Math.Cos(yc);
		double sbeta = Math.Max(-1.0, Math.Min(1.0, Math.Sin(yc) / M));
		phi = MapProjection.InvQsfn(_qp * sbeta, _e, _oneEs);
	}
}
