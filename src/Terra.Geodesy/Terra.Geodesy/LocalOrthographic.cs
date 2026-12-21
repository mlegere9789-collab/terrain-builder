using System;

namespace Terra.Geodesy;

/// <summary>
/// Orthographic and Local Orthographic (EPSG methods 9840 and 1130, PROJ <c>ortho</c> with <c>+alpha</c> and <c>+k</c>): the ellipsoidal orthographic projection of
/// Guidance Note 7-2 (section 3.3.5) turned by the azimuth of the grid axis at the centre and scaled by the scale factor at the projection centre. The forward
/// formulas are the closed ones of the Guidance Note; the inverse is the Newton iteration PROJ uses (closed forms at a pole and on the equator).
/// </summary>
public sealed class LocalOrthographic : MapProjection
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

	private readonly double _oneEs;

	private readonly double _phi0;

	private readonly double _sinPhi0;

	private readonly double _cosPhi0;

	private readonly double _nu0;

	private readonly double _yShift;

	private readonly double _yScale;

	private readonly double _sinAlpha;

	private readonly double _cosAlpha;

	private readonly double _k0;

	private readonly Mode _mode;

	public override string Method => "ortho";

	public LocalOrthographic(Ellipsoid el, double lat0, double alpha, double k0)
	{
		_a = el.A;
		_es = el.E2;
		_oneEs = 1.0 - el.E2;
		_phi0 = lat0;
		_k0 = k0;
		_sinPhi0 = Math.Sin(lat0);
		_cosPhi0 = Math.Cos(lat0);
		if (Math.Abs(Math.Abs(lat0) - Math.PI / 2.0) <= Eps10)
		{
			_mode = lat0 < 0.0 ? Mode.SouthPole : Mode.NorthPole;
		}
		else if (Math.Abs(lat0) > Eps10)
		{
			_mode = Mode.Oblique;
		}
		else
		{
			_mode = Mode.Equatorial;
		}
		_nu0 = 1.0 / Math.Sqrt(1.0 - _es * _sinPhi0 * _sinPhi0);
		_yShift = _es * _nu0 * _sinPhi0 * _cosPhi0;
		_yScale = 1.0 / Math.Sqrt(1.0 - _es * _cosPhi0 * _cosPhi0);
		_sinAlpha = Math.Sin(alpha);
		_cosAlpha = Math.Cos(alpha);
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double cosphi = Math.Cos(phi);
		double sinphi = Math.Sin(phi);
		double coslam = Math.Cos(lam);
		double sinlam = Math.Sin(lam);
		if (_sinPhi0 * sinphi + _cosPhi0 * cosphi * coslam < -Eps10)
		{
			throw new CrsException("Orthographic: the point is on the hemisphere that the projection does not show.");
		}
		double xp;
		double yp;
		if (_es == 0.0)
		{
			xp = cosphi * sinlam;
			yp = _cosPhi0 * sinphi - _sinPhi0 * cosphi * coslam;
		}
		else
		{
			double nu = 1.0 / Math.Sqrt(1.0 - _es * sinphi * sinphi);
			xp = nu * cosphi * sinlam;
			yp = nu * (sinphi * _cosPhi0 - cosphi * _sinPhi0 * coslam) + _es * (_nu0 * _sinPhi0 - nu * sinphi) * _cosPhi0;
		}
		x = _a * (_cosAlpha * xp - _sinAlpha * yp) * _k0;
		y = _a * (_sinAlpha * xp + _cosAlpha * yp) * _k0;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double xf = x / _a;
		double yf = y / _a;
		double xr = (_cosAlpha * xf + _sinAlpha * yf) / _k0;
		double yr = (-_sinAlpha * xf + _cosAlpha * yf) / _k0;
		if (_es == 0.0)
		{
			SphereInverse(xr, yr, out lam, out phi);
			return;
		}
		if (_mode == Mode.NorthPole || _mode == Mode.SouthPole)
		{
			double rh2 = xr * xr + yr * yr;
			if (rh2 >= 1.0 - 1E-15)
			{
				if (rh2 - 1.0 > Eps10)
				{
					throw new CrsException("Orthographic: the point is outside the disc of the projection.");
				}
				phi = 0.0;
			}
			else
			{
				phi = Math.Acos(Math.Sqrt(rh2 * _oneEs / (1.0 - _es * rh2))) * (_mode == Mode.NorthPole ? 1.0 : -1.0);
			}
			lam = Math.Atan2(xr, yr * (_mode == Mode.NorthPole ? -1.0 : 1.0));
			return;
		}
		if (_mode == Mode.Equatorial)
		{
			double b = Math.Sqrt(_oneEs);
			if (xr * xr + yr * yr / (b * b) > 1.0 + 1E-11)
			{
				throw new CrsException("Orthographic: the point is outside the disc of the projection.");
			}
			double sinphi2 = yr == 0.0 ? 0.0 : 1.0 / (Sq(_oneEs / yr) + _es);
			if (sinphi2 > 1.0 - 1E-11)
			{
				phi = Math.PI / 2.0 * (yr > 0.0 ? 1.0 : -1.0);
				lam = 0.0;
				return;
			}
			phi = Math.Asin(Math.Sqrt(sinphi2)) * (yr > 0.0 ? 1.0 : -1.0);
			double sinlam = xr * Math.Sqrt((1.0 - _es * sinphi2) / (1.0 - sinphi2));
			lam = Math.Abs(sinlam) - 1.0 > -1E-15 ? Math.PI / 2.0 * (xr > 0.0 ? 1.0 : -1.0) : Math.Asin(sinlam);
			return;
		}
		double yc = (yr - _yShift) / _yScale;
		if (xr * xr + yc * yc > 1.0 + 1E-11)
		{
			throw new CrsException("Orthographic: the point is outside the disc of the projection.");
		}
		SphereInverse(xr, yc, out lam, out phi);
		for (int i = 0; i < 20; i++)
		{
			double cosphi = Math.Cos(phi);
			double sinphi = Math.Sin(phi);
			double coslam = Math.Cos(lam);
			double sinlam = Math.Sin(lam);
			double omes = 1.0 - _es * sinphi * sinphi;
			double nu = 1.0 / Math.Sqrt(omes);
			double nx = nu * cosphi * sinlam;
			double ny = nu * (sinphi * _cosPhi0 - cosphi * _sinPhi0 * coslam) + _es * (_nu0 * _sinPhi0 - nu * sinphi) * _cosPhi0;
			double rho = _oneEs * nu / omes;
			double j11 = -rho * sinphi * sinlam;
			double j12 = nu * cosphi * coslam;
			double j21 = rho * (cosphi * _cosPhi0 + sinphi * _sinPhi0 * coslam);
			double j22 = nu * _sinPhi0 * cosphi * sinlam;
			double det = j11 * j22 - j12 * j21;
			double dx = xr - nx;
			double dy = yr - ny;
			double dphi = (j22 * dx - j12 * dy) / det;
			double dlam = (-j21 * dx + j11 * dy) / det;
			phi += dphi;
			if (phi > Math.PI / 2.0)
			{
				phi = Math.PI / 2.0 - (phi - Math.PI / 2.0);
				lam = Wrap(lam + Math.PI);
			}
			else if (phi < -Math.PI / 2.0)
			{
				phi = -Math.PI / 2.0 + (-Math.PI / 2.0 - phi);
				lam = Wrap(lam + Math.PI);
			}
			lam += dlam;
			if (Math.Abs(dphi) < 1E-12 && Math.Abs(dlam) < 1E-12)
			{
				return;
			}
		}
		throw new CrsException("Orthographic: the inverse did not converge (the point is at the limb of the projection).");
	}

	private static double Sq(double v)
	{
		return v * v;
	}

	/// <summary>The spherical orthographic inverse on the unit sphere (PROJ's ortho_s_inverse), also the starting point of the ellipsoidal Newton iteration.</summary>
	private void SphereInverse(double xr, double yr, out double lam, out double phi)
	{
		double rh = Hypot(xr, yr);
		double sinc = rh;
		if (sinc > 1.0)
		{
			if (sinc - 1.0 > Eps10)
			{
				throw new CrsException("Orthographic: the point is outside the disc of the projection.");
			}
			sinc = 1.0;
		}
		double cosc = Math.Sqrt(1.0 - sinc * sinc);
		if (Math.Abs(rh) <= Eps10)
		{
			phi = _phi0;
			lam = 0.0;
			return;
		}
		switch (_mode)
		{
		case Mode.NorthPole:
			yr = -yr;
			phi = Math.Acos(sinc);
			break;
		case Mode.SouthPole:
			phi = -Math.Acos(sinc);
			break;
		default:
		{
			double sp;
			if (_mode == Mode.Equatorial)
			{
				sp = yr * sinc / rh;
				xr *= sinc;
				yr = cosc * rh;
			}
			else
			{
				sp = cosc * _sinPhi0 + yr * sinc * _cosPhi0 / rh;
				yr = (cosc - _sinPhi0 * sp) * rh;
				xr *= sinc * _cosPhi0;
			}
			phi = Math.Abs(sp) >= 1.0 ? (sp < 0.0 ? -Math.PI / 2.0 : Math.PI / 2.0) : Math.Asin(sp);
			break;
		}
		}
		if (yr == 0.0 && (_mode == Mode.Oblique || _mode == Mode.Equatorial))
		{
			lam = xr == 0.0 ? 0.0 : (xr < 0.0 ? -Math.PI / 2.0 : Math.PI / 2.0);
		}
		else
		{
			lam = Math.Atan2(xr, yr);
		}
	}
}
