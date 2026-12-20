using System;
using System.Collections.Generic;

namespace Terra.City;

/// <summary>A small deterministic random number generator (xorshift64*): the same seed always gives the same sequence on every runtime.</summary>
public sealed class CityRng
{
	private ulong _s;

	public CityRng(int seed)
	{
		_s = 0x9E3779B97F4A7C15UL ^ ((ulong)(uint)seed * 0xBF58476D1CE4E5B9UL);
		if (_s == 0UL)
		{
			_s = 88172645463325252UL;
		}
		for (int i = 0; i < 4; i++)
		{
			Next();
		}
	}

	public ulong Next()
	{
		ulong x = _s;
		x ^= x >> 12;
		x ^= x << 25;
		x ^= x >> 27;
		_s = x;
		return x * 2685821657736338717UL;
	}

	/// <summary>A uniform integer in [0, n).</summary>
	public int Int(int n)
	{
		return (int)(Next() % (ulong)Math.Max(1, n));
	}

	/// <summary>A uniform double in [0, 1).</summary>
	public double Double()
	{
		return (double)(Next() >> 11) / 9007199254740992.0;
	}

	/// <summary>A normally distributed value (Box-Muller).</summary>
	public double Gauss()
	{
		double u1 = Math.Max(1E-300, Double());
		double u2 = Double();
		return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
	}
}

/// <summary>A plane z = A*x + B*y + C.</summary>
public struct Plane3
{
	public double A;

	public double B;

	public double C;

	public Plane3(double a, double b, double c)
	{
		A = a;
		B = b;
		C = c;
	}

	public double ZAt(double x, double y)
	{
		return A * x + B * y + C;
	}

	/// <summary>Slope from the horizontal in degrees.</summary>
	public double SlopeDeg => Math.Atan(Math.Sqrt(A * A + B * B)) * 180.0 / Math.PI;

	/// <summary>Direction the plane descends towards (the aspect), degrees clockwise from north (0..360); NaN for a flat plane.</summary>
	public double AspectDeg
	{
		get
		{
			if (A * A + B * B < 1E-12)
			{
				return double.NaN;
			}
			double az = Math.Atan2(-A, -B) * 180.0 / Math.PI;
			return (az + 360.0) % 360.0;
		}
	}

	/// <summary>Unit normal pointing up.</summary>
	public P3 Normal
	{
		get
		{
			double l = Math.Sqrt(A * A + B * B + 1.0);
			return new P3(-A / l, -B / l, 1.0 / l);
		}
	}

	/// <summary>Vertical distance from the plane.</summary>
	public double Residual(double x, double y, double z)
	{
		return z - ZAt(x, y);
	}

	/// <summary>Perpendicular distance from the plane.</summary>
	public double Distance(double x, double y, double z)
	{
		return Math.Abs(z - ZAt(x, y)) / Math.Sqrt(A * A + B * B + 1.0);
	}

	/// <summary>The plane raised by dz.</summary>
	public Plane3 Raised(double dz)
	{
		return new Plane3(A, B, C + dz);
	}

	/// <summary>The plane moved by (dx, dy).</summary>
	public Plane3 Moved(double dx, double dy)
	{
		return new Plane3(A, B, C - A * dx - B * dy);
	}
}

/// <summary>Least-squares and eigen helpers.</summary>
public static class CityMath
{
	/// <summary>Eigen-decomposition of a symmetric 3x3 matrix (Jacobi). Eigenvalues descending; v[k] is the unit eigenvector of value k.</summary>
	public static void Eigen3(double a00, double a01, double a02, double a11, double a12, double a22, out double[] val, out double[][] vec)
	{
		double[,] a = new double[3, 3]
		{
			{ a00, a01, a02 },
			{ a01, a11, a12 },
			{ a02, a12, a22 }
		};
		double[,] v = new double[3, 3]
		{
			{ 1.0, 0.0, 0.0 },
			{ 0.0, 1.0, 0.0 },
			{ 0.0, 0.0, 1.0 }
		};
		for (int sweep = 0; sweep < 32; sweep++)
		{
			double off = Math.Abs(a[0, 1]) + Math.Abs(a[0, 2]) + Math.Abs(a[1, 2]);
			if (off < 1E-18)
			{
				break;
			}
			for (int p = 0; p < 2; p++)
			{
				for (int q = p + 1; q < 3; q++)
				{
					if (Math.Abs(a[p, q]) < 1E-300)
					{
						continue;
					}
					double theta = (a[q, q] - a[p, p]) / (2.0 * a[p, q]);
					double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
					if (theta == 0.0)
					{
						t = 1.0;
					}
					double c = 1.0 / Math.Sqrt(t * t + 1.0);
					double s = t * c;
					for (int k = 0; k < 3; k++)
					{
						double akp = a[k, p];
						double akq = a[k, q];
						a[k, p] = c * akp - s * akq;
						a[k, q] = s * akp + c * akq;
					}
					for (int k = 0; k < 3; k++)
					{
						double apk = a[p, k];
						double aqk = a[q, k];
						a[p, k] = c * apk - s * aqk;
						a[q, k] = s * apk + c * aqk;
					}
					for (int k = 0; k < 3; k++)
					{
						double vkp = v[k, p];
						double vkq = v[k, q];
						v[k, p] = c * vkp - s * vkq;
						v[k, q] = s * vkp + c * vkq;
					}
				}
			}
		}
		int[] order = new int[3] { 0, 1, 2 };
		double[] ev = new double[3] { a[0, 0], a[1, 1], a[2, 2] };
		Array.Sort(order, (int i, int j) => ev[j].CompareTo(ev[i]));
		val = new double[3] { ev[order[0]], ev[order[1]], ev[order[2]] };
		vec = new double[3][];
		for (int k = 0; k < 3; k++)
		{
			vec[k] = new double[3] { v[0, order[k]], v[1, order[k]], v[2, order[k]] };
		}
	}

	/// <summary>Solves the 3x3 normal equations of the plane z = Ax + By + C by least squares; false when the points are collinear.</summary>
	public static bool FitPlane(IList<double> xs, IList<double> ys, IList<double> zs, IList<int> idx, out Plane3 plane, out double rms)
	{
		plane = default(Plane3);
		rms = 0.0;
		int n = idx.Count;
		if (n < 3)
		{
			return false;
		}
		double mx = 0.0;
		double my = 0.0;
		double mz = 0.0;
		for (int k = 0; k < n; k++)
		{
			mx += xs[idx[k]];
			my += ys[idx[k]];
			mz += zs[idx[k]];
		}
		mx /= n;
		my /= n;
		mz /= n;
		double sxx = 0.0;
		double sxy = 0.0;
		double syy = 0.0;
		double sxz = 0.0;
		double syz = 0.0;
		for (int k = 0; k < n; k++)
		{
			double dx = xs[idx[k]] - mx;
			double dy = ys[idx[k]] - my;
			double dz = zs[idx[k]] - mz;
			sxx += dx * dx;
			sxy += dx * dy;
			syy += dy * dy;
			sxz += dx * dz;
			syz += dy * dz;
		}
		double det = sxx * syy - sxy * sxy;
		if (Math.Abs(det) < 1E-12 * Math.Max(1.0, sxx * syy))
		{
			return false;
		}
		double a = (sxz * syy - syz * sxy) / det;
		double b = (syz * sxx - sxz * sxy) / det;
		plane = new Plane3(a, b, mz - a * mx - b * my);
		double ss = 0.0;
		for (int k = 0; k < n; k++)
		{
			double r = plane.Residual(xs[idx[k]], ys[idx[k]], zs[idx[k]]);
			ss += r * r;
		}
		rms = Math.Sqrt(ss / n);
		return true;
	}

	/// <summary>Plane through three points; false when they are collinear in plan view.</summary>
	public static bool PlaneFrom3(double x1, double y1, double z1, double x2, double y2, double z2, double x3, double y3, double z3, out Plane3 p)
	{
		double d = (x2 - x1) * (y3 - y1) - (x3 - x1) * (y2 - y1);
		if (Math.Abs(d) < 1E-9)
		{
			p = default(Plane3);
			return false;
		}
		double a = ((z2 - z1) * (y3 - y1) - (z3 - z1) * (y2 - y1)) / d;
		double b = ((x2 - x1) * (z3 - z1) - (x3 - x1) * (z2 - z1)) / d;
		p = new Plane3(a, b, z1 - a * x1 - b * y1);
		return true;
	}

	public static double Percentile(List<double> v, double q)
	{
		if (v.Count == 0)
		{
			return 0.0;
		}
		double[] a = v.ToArray();
		Array.Sort(a);
		double pos = q * (a.Length - 1);
		int i = (int)Math.Floor(pos);
		int j = Math.Min(a.Length - 1, i + 1);
		double t = pos - i;
		return a[i] * (1.0 - t) + a[j] * t;
	}

	public static double Median(List<double> v)
	{
		return Percentile(v, 0.5);
	}

	public static double Deg(double rad)
	{
		return rad * 180.0 / Math.PI;
	}

	public static double Rad(double deg)
	{
		return deg * Math.PI / 180.0;
	}

	/// <summary>Smallest absolute difference between two directions in degrees (modulo 360).</summary>
	public static double AngleDiff(double a, double b)
	{
		double d = Math.Abs(a - b) % 360.0;
		return d > 180.0 ? 360.0 - d : d;
	}
}
