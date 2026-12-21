using System;

namespace Terra.Geodesy;

/// <summary>
/// The two geodesic problems on an ellipsoid of revolution (direct: point, azimuth and distance to the other end; inverse: two points to the
/// distance and the azimuth at the first), solved on Bessel's auxiliary sphere with the integrals of C. F. F. Karney, "Algorithms for geodesics",
/// J. Geodesy 87 (2013) 43-55, equations 7 and 8:
/// <code>s / b = integral of sqrt(1 + k2 sin2 t) dt</code> and
/// <code>lambda = omega - f sin(alpha0) * integral of (2 - f) / (1 + (1 - f) sqrt(1 + k2 sin2 t)) dt</code>, with <c>k2 = e'2 cos2(alpha0)</c>.
/// The integrals are evaluated by composite Gauss-Legendre quadrature (the integrands are analytic and almost constant, so twelve nodes on a panel of a
/// quarter turn give the full precision of a double), not by the truncated series, so the answer does not depend on the order of a series.
/// The inverse problem is the canonical case of the paper (first point in the southern hemisphere and the farther from the equator, longitude difference in
/// [0, pi]) solved for the azimuth by a bracketed root finder (Brent), which cannot fail to converge, also near the antipode.
/// Used by the ellipsoidal Azimuthal Equidistant projection, which PROJ also computes from the geodesic (EPSG method 1125 / 9832).
/// </summary>
public sealed class GeodesicSolver
{
	private const int Nodes = 12;

	private static readonly double[] GlX = new double[Nodes];

	private static readonly double[] GlW = new double[Nodes];

	private readonly double _a;

	private readonly double _b;

	private readonly double _f;

	private readonly double _f1;

	private readonly double _ep2;

	static GeodesicSolver()
	{
		for (int i = 0; i < Nodes; i++)
		{
			double x = Math.Cos(Math.PI * (i + 0.75) / (Nodes + 0.5));
			double dp = 0.0;
			for (int it = 0; it < 100; it++)
			{
				double p0 = 1.0;
				double p1 = x;
				for (int k = 2; k <= Nodes; k++)
				{
					double p2 = ((2 * k - 1) * x * p1 - (k - 1) * p0) / k;
					p0 = p1;
					p1 = p2;
				}
				dp = Nodes * (x * p1 - p0) / (x * x - 1.0);
				double dx = p1 / dp;
				x -= dx;
				if (Math.Abs(dx) < 1E-16)
				{
					break;
				}
			}
			GlX[i] = x;
			GlW[i] = 2.0 / ((1.0 - x * x) * dp * dp);
		}
	}

	public GeodesicSolver(Ellipsoid el)
	{
		_a = el.A;
		_b = el.B;
		_f = el.F;
		_f1 = 1.0 - _f;
		_ep2 = el.Ep2;
	}

	/// <summary>The two integrals over [s1, s2] of the auxiliary-sphere arc: the length integral (in units of b) and the longitude integral.</summary>
	private void Integrate(double k2, double s1, double s2, out double length, out double lon)
	{
		length = 0.0;
		lon = 0.0;
		double span = s2 - s1;
		if (span == 0.0)
		{
			return;
		}
		int panels = Math.Max(1, (int)Math.Ceiling(Math.Abs(span) / (Math.PI / 2.0)));
		double h = span / panels;
		double half = 0.5 * h;
		for (int p = 0; p < panels; p++)
		{
			double mid = s1 + (p + 0.5) * h;
			for (int j = 0; j < Nodes; j++)
			{
				double sn = Math.Sin(mid + half * GlX[j]);
				double r = Math.Sqrt(1.0 + k2 * sn * sn);
				length += GlW[j] * r * half;
				lon += GlW[j] * (2.0 - _f) / (1.0 + _f1 * r) * half;
			}
		}
	}

	/// <summary>The longitude on the auxiliary sphere of the arc length sigma from the node, continued past plus and minus 90 degrees.</summary>
	private static double Omega(double salp0, double sigma)
	{
		double n = Math.Round(sigma / Math.PI);
		double sr = sigma - n * Math.PI;
		return Math.Atan2(salp0 * Math.Sin(sr), Math.Cos(sr)) + n * Math.PI;
	}

	private void Reduced(double phi, out double sbet, out double cbet)
	{
		sbet = _f1 * Math.Sin(phi);
		cbet = Math.Cos(phi);
		double n = Math.Sqrt(sbet * sbet + cbet * cbet);
		sbet /= n;
		cbet /= n;
		if (cbet < 1E-300)
		{
			cbet = 1E-300;
		}
	}

	/// <summary>The direct problem. Angles in radians, azimuth clockwise from north, distance in metres. Returns latitude, longitude difference and the azimuth at the end.</summary>
	public void Direct(double phi1, double azi1, double s12, out double phi2, out double dLon, out double azi2)
	{
		Reduced(phi1, out double sbet1, out double cbet1);
		double salp1 = Math.Sin(azi1);
		double calp1 = Math.Cos(azi1);
		double salp0 = salp1 * cbet1;
		double calp0 = Math.Sqrt(calp1 * calp1 + salp1 * salp1 * sbet1 * sbet1);
		double sig1 = Math.Atan2(sbet1, calp1 * cbet1);
		double k2 = _ep2 * calp0 * calp0;
		double target = s12 / _b;
		double sig2 = sig1 + target / Math.Sqrt(1.0 + 0.5 * k2);
		double lenInt = 0.0;
		double lonInt = 0.0;
		for (int i = 0; i < 40; i++)
		{
			Integrate(k2, sig1, sig2, out lenInt, out lonInt);
			double err = lenInt - target;
			double deriv = Math.Sqrt(1.0 + k2 * Math.Sin(sig2) * Math.Sin(sig2));
			double step = err / deriv;
			sig2 -= step;
			if (Math.Abs(step) < 1E-15 * Math.Max(1.0, Math.Abs(sig2)))
			{
				Integrate(k2, sig1, sig2, out lenInt, out lonInt);
				break;
			}
		}
		double sbet2 = calp0 * Math.Sin(sig2);
		double cbet2 = Math.Sqrt(salp0 * salp0 + calp0 * calp0 * Math.Cos(sig2) * Math.Cos(sig2));
		azi2 = Math.Atan2(salp0, calp0 * Math.Cos(sig2));
		phi2 = Math.Atan2(sbet2, _f1 * cbet2);
		dLon = Omega(salp0, sig2) - Omega(salp0, sig1) - _f * salp0 * lonInt;
	}

	/// <summary>The inverse problem. Latitudes and the longitude difference in radians. Returns the distance in metres and the azimuth at the first point (clockwise from north, radians).</summary>
	public void Inverse(double phi1, double phi2, double dLon, out double s12, out double azi1)
	{
		double lon12 = Math.IEEERemainder(dLon, 2.0 * Math.PI);
		double lonsign = lon12 >= 0.0 ? 1.0 : -1.0;
		lon12 = Math.Abs(lon12);
		if (phi1 == 0.0 && phi2 == 0.0 && lon12 <= Math.PI * _f1)
		{
			// along the equator, which is a geodesic as long as the points are not nearly antipodal
			s12 = _a * lon12;
			azi1 = lon12 == 0.0 ? 0.0 : lonsign * (Math.PI / 2.0);
			return;
		}
		double swapp = Math.Abs(phi1) < Math.Abs(phi2) ? -1.0 : 1.0;
		if (swapp < 0.0)
		{
			lonsign = -lonsign;
			double t = phi1;
			phi1 = phi2;
			phi2 = t;
		}
		double latsign = phi1 < 0.0 ? 1.0 : -1.0;
		phi1 *= latsign;
		phi2 *= latsign;
		if (phi1 == 0.0 && phi2 == 0.0)
		{
			phi1 = -1E-13;
		}
		// the canonical configuration: phi1 <= 0 and phi1 <= phi2 <= -phi1, 0 <= lon12 <= pi
		Reduced(phi1, out double sbet1, out double cbet1);
		Reduced(phi2, out double sbet2, out double cbet2);
		if (lon12 == 0.0 && phi1 == phi2)
		{
			s12 = 0.0;
			azi1 = 0.0;
			return;
		}
		double salp1;
		double calp1;
		double sigma12Length;
		if (lon12 == 0.0)
		{
			salp1 = 0.0;
			calp1 = 1.0;
		}
		else
		{
			Solve(sbet1, cbet1, sbet2, cbet2, lon12, out salp1, out calp1);
		}
		Lambda12(sbet1, cbet1, sbet2, cbet2, salp1, calp1, out sigma12Length);
		s12 = _b * sigma12Length;
		// undo the transformations (the azimuth of the swapped problem is that of the arrival, turned by half a circle)
		double sx = salp1 * swapp * lonsign;
		double cx = calp1 * swapp * latsign;
		if (swapp < 0.0)
		{
			Arrival(sbet1, cbet1, sbet2, cbet2, salp1, calp1, out double sa2, out double ca2);
			sx = sa2 * swapp * lonsign;
			cx = ca2 * swapp * latsign;
		}
		azi1 = Math.Atan2(sx, cx);
	}

	/// <summary>
	/// The azimuth of the canonical problem, as its sine and cosine (the longitude difference rises with the azimuth from 0 to pi, so the root is bracketed). The azimuth is
	/// carried in the variable that keeps its full relative precision where it lies: itself near 0, its complement to a right angle near 90 degrees (a line along the
	/// equator needs the cosine of its azimuth to a relative precision that an angle near 90 degrees cannot give), its complement to 180 degrees near 180 degrees.
	/// </summary>
	private void Solve(double sbet1, double cbet1, double sbet2, double cbet2, double lon12, out double salp1, out double calp1)
	{
		const double quarter = Math.PI / 4.0;
		double fa = Lambda12(sbet1, cbet1, sbet2, cbet2, Math.Sin(quarter), Math.Cos(quarter), out _) - lon12;
		double fb = Lambda12(sbet1, cbet1, sbet2, cbet2, Math.Sin(3.0 * quarter), Math.Cos(3.0 * quarter), out _) - lon12;
		int branch;
		double lo;
		double hi;
		double flo;
		double fhi;
		if (fa >= 0.0)
		{
			branch = 0;
			lo = 0.0;
			hi = quarter;
			flo = Lambda12(sbet1, cbet1, sbet2, cbet2, 0.0, 1.0, out _) - lon12;
			fhi = fa;
		}
		else if (fb >= 0.0)
		{
			branch = 1;
			lo = -quarter;
			hi = quarter;
			flo = fb;
			fhi = fa;
		}
		else
		{
			branch = 2;
			lo = 0.0;
			hi = quarter;
			flo = Lambda12(sbet1, cbet1, sbet2, cbet2, 0.0, -1.0, out _) - lon12;
			fhi = fb;
		}
		if (branch == 0 && flo >= 0.0)
		{
			salp1 = 0.0;
			calp1 = 1.0;
			return;
		}
		if (branch == 2 && flo <= 0.0)
		{
			salp1 = 0.0;
			calp1 = -1.0;
			return;
		}
		double v = Brent(sbet1, cbet1, sbet2, cbet2, lon12, branch, lo, hi, flo, fhi);
		Direction(branch, v, out salp1, out calp1);
	}

	private static void Direction(int branch, double v, out double salp1, out double calp1)
	{
		switch (branch)
		{
		case 0:
			salp1 = Math.Sin(v);
			calp1 = Math.Cos(v);
			break;
		case 1:
			salp1 = Math.Cos(v);
			calp1 = Math.Sin(v);
			break;
		default:
			salp1 = Math.Sin(v);
			calp1 = -Math.Cos(v);
			break;
		}
	}

	/// <summary>The azimuth at the second point of the canonical problem.</summary>
	private static void Arrival(double sbet1, double cbet1, double sbet2, double cbet2, double salp1, double calp1, out double salp2, out double calp2)
	{
		double salp0 = salp1 * cbet1;
		salp2 = cbet2 != cbet1 ? salp0 / cbet2 : salp1;
		double inner = calp1 * cbet1;
		double diff = cbet1 < -sbet1 ? (cbet2 - cbet1) * (cbet1 + cbet2) : (sbet1 - sbet2) * (sbet1 + sbet2);
		calp2 = (cbet2 != cbet1 || Math.Abs(sbet2) != -sbet1) ? Math.Sqrt(Math.Max(0.0, inner * inner + diff)) / cbet2 : Math.Abs(calp1);
	}

	/// <summary>The longitude difference that the canonical geodesic with the azimuth alp1 at the first point has when it reaches the parallel of the second; sigma12 is the length integral in units of b.</summary>
	private double Lambda12(double sbet1, double cbet1, double sbet2, double cbet2, double salp1, double calp1, out double sigma12Length)
	{
		double salp0 = salp1 * cbet1;
		double calp0 = Math.Sqrt(calp1 * calp1 + salp1 * salp1 * sbet1 * sbet1);
		Arrival(sbet1, cbet1, sbet2, cbet2, salp1, calp1, out _, out double calp2);
		double sig1 = Math.Atan2(sbet1, calp1 * cbet1);
		double sig2 = Math.Atan2(sbet2, calp2 * cbet2);
		double k2 = _ep2 * calp0 * calp0;
		Integrate(k2, sig1, sig2, out sigma12Length, out double lonInt);
		return Omega(salp0, sig2) - Omega(salp0, sig1) - _f * salp0 * lonInt;
	}

	private double Brent(double sbet1, double cbet1, double sbet2, double cbet2, double lon12, int branch, double lo, double hi, double flo, double fhi)
	{
		double a = lo;
		double b = hi;
		double fa = flo;
		double fb = fhi;
		double c = a;
		double fc = fa;
		double d = b - a;
		double e = d;
		for (int i = 0; i < 200; i++)
		{
			if ((fb > 0.0 && fc > 0.0) || (fb < 0.0 && fc < 0.0))
			{
				c = a;
				fc = fa;
				d = b - a;
				e = d;
			}
			if (Math.Abs(fc) < Math.Abs(fb))
			{
				a = b;
				b = c;
				c = a;
				fa = fb;
				fb = fc;
				fc = fa;
			}
			double tol = 2.0 * 2.2E-16 * Math.Abs(b) + 1E-30;
			double m = 0.5 * (c - b);
			if (Math.Abs(m) <= tol || fb == 0.0 || Math.Abs(fb) < 1E-16)
			{
				return b;
			}
			if (Math.Abs(e) >= tol && Math.Abs(fa) > Math.Abs(fb))
			{
				double s = fb / fa;
				double p;
				double q;
				if (a == c)
				{
					p = 2.0 * m * s;
					q = 1.0 - s;
				}
				else
				{
					double qq = fa / fc;
					double r = fb / fc;
					p = s * (2.0 * m * qq * (qq - r) - (b - a) * (r - 1.0));
					q = (qq - 1.0) * (r - 1.0) * (s - 1.0);
				}
				if (p > 0.0)
				{
					q = -q;
				}
				p = Math.Abs(p);
				if (2.0 * p < Math.Min(3.0 * m * q - Math.Abs(tol * q), Math.Abs(e * q)))
				{
					e = d;
					d = p / q;
				}
				else
				{
					d = m;
					e = m;
				}
			}
			else
			{
				d = m;
				e = m;
			}
			a = b;
			fa = fb;
			b += Math.Abs(d) > tol ? d : (m > 0.0 ? tol : -tol);
			Direction(branch, b, out double sb, out double cb);
			fb = Lambda12(sbet1, cbet1, sbet2, cbet2, sb, cb, out _) - lon12;
		}
		return b;
	}
}
