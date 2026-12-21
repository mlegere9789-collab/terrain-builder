using System;

namespace Terra.Geodesy;

/// <summary>
/// Azimuthal Equidistant (EPSG method 1125, PROJ <c>aeqd</c>), the Guam Projection (EPSG 9831, <c>aeqd +guam</c>) and the Modified Azimuthal Equidistant
/// (EPSG 9832, which PROJ also computes as the geodesic azimuthal equidistant).
/// On the ellipsoid the distance and the azimuth from the centre are those of the geodesic (<see cref="GeodesicSolver"/>), as PROJ does it; at a pole the
/// distance is the meridian arc. The Guam formulas are the closed form of EPSG Guidance Note 7-2 (method 9831).
/// </summary>
public sealed class AzimuthalEquidistant : MapProjection
{
	private enum Mode
	{
		NorthPole,
		SouthPole,
		Equatorial,
		Oblique
	}

	private readonly double _a;

	private readonly double _es;

	private readonly double _e;

	private readonly double _phi0;

	private readonly double _sinPhi0;

	private readonly double _cosPhi0;

	private readonly Mode _mode;

	private readonly bool _guam;

	private readonly bool _sphere;

	private readonly double[] _en;

	private readonly double _m1;

	private readonly double _mp;

	private readonly GeodesicSolver? _geodesic;

	public override string Method => _guam ? "aeqd (guam)" : "aeqd";

	public AzimuthalEquidistant(Ellipsoid el, double lat0, bool guam)
	{
		_a = el.A;
		_es = el.E2;
		_e = el.E;
		_phi0 = lat0;
		_guam = guam;
		_sphere = el.E2 == 0.0;
		_en = MapProjection.EnFn(_es);
		if (Math.Abs(Math.Abs(lat0) - Math.PI / 2.0) < 1E-10)
		{
			_mode = lat0 < 0.0 ? Mode.SouthPole : Mode.NorthPole;
			_sinPhi0 = lat0 < 0.0 ? -1.0 : 1.0;
			_cosPhi0 = 0.0;
		}
		else if (Math.Abs(lat0) < 1E-10)
		{
			_mode = Mode.Equatorial;
			_sinPhi0 = 0.0;
			_cosPhi0 = 1.0;
		}
		else
		{
			_mode = Mode.Oblique;
			_sinPhi0 = Math.Sin(lat0);
			_cosPhi0 = Math.Cos(lat0);
		}
		if (!_sphere)
		{
			if (guam)
			{
				_m1 = MapProjection.MlFn(lat0, _sinPhi0, _cosPhi0, _en);
			}
			else if (_mode == Mode.NorthPole)
			{
				_mp = MapProjection.MlFn(Math.PI / 2.0, 1.0, 0.0, _en);
			}
			else if (_mode == Mode.SouthPole)
			{
				_mp = MapProjection.MlFn(-Math.PI / 2.0, -1.0, 0.0, _en);
			}
			else
			{
				_geodesic = new GeodesicSolver(el);
			}
		}
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		if (_sphere)
		{
			SphereForward(lam, phi, out x, out y);
			return;
		}
		double cosphi = Math.Cos(phi);
		double sinphi = Math.Sin(phi);
		if (_guam)
		{
			double t = 1.0 / Math.Sqrt(1.0 - _es * sinphi * sinphi);
			x = _a * lam * cosphi * t;
			y = _a * (MapProjection.MlFn(phi, sinphi, cosphi, _en) - _m1 + 0.5 * lam * lam * cosphi * sinphi * t);
			return;
		}
		if (_mode == Mode.NorthPole || _mode == Mode.SouthPole)
		{
			double coslam = _mode == Mode.NorthPole ? -Math.Cos(lam) : Math.Cos(lam);
			double rho = Math.Abs(_mp - MapProjection.MlFn(phi, sinphi, cosphi, _en));
			x = _a * rho * Math.Sin(lam);
			y = _a * rho * coslam;
			return;
		}
		if (Math.Abs(lam) < Eps10 && Math.Abs(phi - _phi0) < Eps10)
		{
			x = 0.0;
			y = 0.0;
			return;
		}
		_geodesic!.Inverse(_phi0, phi, lam, out double s12, out double azi1);
		x = s12 * Math.Sin(azi1);
		y = s12 * Math.Cos(azi1);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		if (_sphere)
		{
			SphereInverse(x, y, out lam, out phi);
			return;
		}
		if (_guam)
		{
			double xr = x / _a;
			double yr = y / _a;
			double x2 = 0.5 * xr * xr;
			double t = 0.0;
			phi = _phi0;
			for (int i = 0; i < 3; i++)
			{
				t = _e * Math.Sin(phi);
				t = Math.Sqrt(1.0 - t * t);
				phi = MapProjection.InvMlFn(_m1 + yr - x2 * Math.Tan(phi) * t, _es, _en);
			}
			lam = xr * t / Math.Cos(phi);
			return;
		}
		double s12 = Hypot(x, y);
		if (s12 < Eps10)
		{
			phi = _phi0;
			lam = 0.0;
			return;
		}
		if (_mode == Mode.Equatorial || _mode == Mode.Oblique)
		{
			double azi1 = Math.Atan2(x, y);
			_geodesic!.Direct(_phi0, azi1, s12, out phi, out lam, out _);
			return;
		}
		double rr = s12 / _a;
		phi = MapProjection.InvMlFn(_mode == Mode.NorthPole ? _mp - rr : _mp + rr, _es, _en);
		lam = Math.Atan2(x, _mode == Mode.NorthPole ? -y : y);
	}

	private void SphereForward(double lam, double phi, out double x, out double y)
	{
		double cosphi = Math.Cos(phi);
		double sinphi = Math.Sin(phi);
		double coslam = Math.Cos(lam);
		double sinlam = Math.Sin(lam);
		double rx;
		double ry;
		if (_mode == Mode.Equatorial || _mode == Mode.Oblique)
		{
			double cosc = _mode == Mode.Equatorial ? cosphi * coslam : _sinPhi0 * sinphi + _cosPhi0 * cosphi * coslam;
			if (Math.Abs(Math.Abs(cosc) - 1.0) < 1E-14)
			{
				if (cosc < 0.0)
				{
					throw new CrsException("Azimuthal equidistant: the point is the antipode of the projection centre.");
				}
				x = 0.0;
				y = 0.0;
				return;
			}
			double c = Math.Acos(cosc);
			double k = c / Math.Sin(c);
			rx = k * cosphi * sinlam;
			ry = _mode == Mode.Equatorial ? k * sinphi : k * (_cosPhi0 * sinphi - _sinPhi0 * cosphi * coslam);
		}
		else
		{
			double p = _mode == Mode.NorthPole ? -phi : phi;
			double cl = _mode == Mode.NorthPole ? -coslam : coslam;
			if (Math.Abs(p - Math.PI / 2.0) < Eps10)
			{
				throw new CrsException("Azimuthal equidistant: the point is the antipode of the projection centre.");
			}
			double r = Math.PI / 2.0 + p;
			rx = r * sinlam;
			ry = r * cl;
		}
		x = _a * rx;
		y = _a * ry;
	}

	private void SphereInverse(double x, double y, out double lam, out double phi)
	{
		double xr = x / _a;
		double yr = y / _a;
		double c = Hypot(xr, yr);
		if (c > Math.PI)
		{
			if (c - Eps10 > Math.PI)
			{
				throw new CrsException("Azimuthal equidistant: the point lies beyond the antipode of the projection centre.");
			}
			c = Math.PI;
		}
		else if (c < Eps10)
		{
			phi = _phi0;
			lam = 0.0;
			return;
		}
		if (_mode == Mode.Equatorial || _mode == Mode.Oblique)
		{
			double sinc = Math.Sin(c);
			double cosc = Math.Cos(c);
			double sp;
			if (_mode == Mode.Equatorial)
			{
				sp = yr * sinc / c;
				xr *= sinc;
				yr = cosc * c;
			}
			else
			{
				sp = cosc * _sinPhi0 + yr * sinc * _cosPhi0 / c;
				yr = (cosc - _sinPhi0 * sp) * c;
				xr *= sinc * _cosPhi0;
			}
			phi = Math.Abs(sp) >= 1.0 ? (sp < 0.0 ? -Math.PI / 2.0 : Math.PI / 2.0) : Math.Asin(sp);
			lam = yr == 0.0 ? 0.0 : Math.Atan2(xr, yr);
		}
		else if (_mode == Mode.NorthPole)
		{
			phi = Math.PI / 2.0 - c;
			lam = Math.Atan2(xr, -yr);
		}
		else
		{
			phi = c - Math.PI / 2.0;
			lam = Math.Atan2(xr, yr);
		}
	}
}
