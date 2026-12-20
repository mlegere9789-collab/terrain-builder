using System;
using System.Globalization;

namespace Terra.Figures;

/// <summary>Right-handed world: X = figure's right, Y = forward, Z = up. All lengths are metres.</summary>
public readonly struct V3
{
	public readonly double X;
	public readonly double Y;
	public readonly double Z;

	public V3(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public static readonly V3 Zero = new V3(0, 0, 0);
	public static readonly V3 UnitX = new V3(1, 0, 0);
	public static readonly V3 UnitY = new V3(0, 1, 0);
	public static readonly V3 UnitZ = new V3(0, 0, 1);

	public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
	public double LengthSquared => X * X + Y * Y + Z * Z;

	public V3 Normalized()
	{
		double l = Length;
		return l < 1e-300 ? Zero : new V3(X / l, Y / l, Z / l);
	}

	public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
	public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);
	public static V3 operator *(double s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);
	public static V3 operator /(V3 a, double s) => new V3(a.X / s, a.Y / s, a.Z / s);

	public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

	public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

	public static V3 Lerp(V3 a, V3 b, double t) => new V3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

	public static double Distance(V3 a, V3 b) => (a - b).Length;

	public bool IsFinite => !(double.IsNaN(X) || double.IsInfinity(X) || double.IsNaN(Y) || double.IsInfinity(Y) || double.IsNaN(Z) || double.IsInfinity(Z));

	public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.####}, {1:0.####}, {2:0.####})", X, Y, Z);
}

/// <summary>Unit quaternion (rotation).</summary>
public readonly struct Q
{
	public readonly double W;
	public readonly double X;
	public readonly double Y;
	public readonly double Z;

	public Q(double w, double x, double y, double z)
	{
		W = w;
		X = x;
		Y = y;
		Z = z;
	}

	public static readonly Q Identity = new Q(1, 0, 0, 0);

	public static Q FromAxisAngle(V3 axis, double radians)
	{
		V3 a = axis.Normalized();
		double h = radians * 0.5;
		double s = Math.Sin(h);
		return new Q(Math.Cos(h), a.X * s, a.Y * s, a.Z * s);
	}

	public static Q RotX(double radians) => FromAxisAngle(V3.UnitX, radians);
	public static Q RotY(double radians) => FromAxisAngle(V3.UnitY, radians);
	public static Q RotZ(double radians) => FromAxisAngle(V3.UnitZ, radians);

	public static Q operator *(Q a, Q b) => new Q(
		a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
		a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
		a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
		a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);

	public Q Conjugate() => new Q(W, -X, -Y, -Z);

	public Q Normalized()
	{
		double l = Math.Sqrt(W * W + X * X + Y * Y + Z * Z);
		return l < 1e-300 ? Identity : new Q(W / l, X / l, Y / l, Z / l);
	}

	public V3 Rotate(V3 v)
	{
		// v' = q v q^-1 using the optimised form
		double tx = 2 * (Y * v.Z - Z * v.Y);
		double ty = 2 * (Z * v.X - X * v.Z);
		double tz = 2 * (X * v.Y - Y * v.X);
		return new V3(v.X + W * tx + (Y * tz - Z * ty), v.Y + W * ty + (Z * tx - X * tz), v.Z + W * tz + (X * ty - Y * tx));
	}

	public static double Dot(Q a, Q b) => a.W * b.W + a.X * b.X + a.Y * b.Y + a.Z * b.Z;

	public static Q Slerp(Q a, Q b, double t)
	{
		double d = Dot(a, b);
		if (d < 0)
		{
			b = new Q(-b.W, -b.X, -b.Y, -b.Z);
			d = -d;
		}
		if (d > 0.9995)
		{
			return new Q(a.W + (b.W - a.W) * t, a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t).Normalized();
		}
		double th = Math.Acos(d);
		double s = Math.Sin(th);
		double wa = Math.Sin((1 - t) * th) / s;
		double wb = Math.Sin(t * th) / s;
		return new Q(a.W * wa + b.W * wb, a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb).Normalized();
	}

	/// <summary>Shortest rotation taking direction <paramref name="from"/> to <paramref name="to"/>.</summary>
	public static Q FromTo(V3 from, V3 to)
	{
		V3 a = from.Normalized();
		V3 b = to.Normalized();
		double d = V3.Dot(a, b);
		if (d > 0.999999999)
		{
			return Identity;
		}
		if (d < -0.999999999)
		{
			V3 axis = V3.Cross(V3.UnitX, a);
			if (axis.LengthSquared < 1e-12)
			{
				axis = V3.Cross(V3.UnitY, a);
			}
			return FromAxisAngle(axis, Math.PI);
		}
		V3 c = V3.Cross(a, b);
		return new Q(1 + d, c.X, c.Y, c.Z).Normalized();
	}

	/// <summary>Rotation whose columns are the given orthonormal axes (X, Y, Z).</summary>
	public static Q FromAxes(V3 ax, V3 ay, V3 az)
	{
		double m00 = ax.X, m01 = ay.X, m02 = az.X;
		double m10 = ax.Y, m11 = ay.Y, m12 = az.Y;
		double m20 = ax.Z, m21 = ay.Z, m22 = az.Z;
		double tr = m00 + m11 + m22;
		double w, x, y, z;
		if (tr > 0)
		{
			double s = Math.Sqrt(tr + 1.0) * 2;
			w = 0.25 * s;
			x = (m21 - m12) / s;
			y = (m02 - m20) / s;
			z = (m10 - m01) / s;
		}
		else if (m00 > m11 && m00 > m22)
		{
			double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2;
			w = (m21 - m12) / s;
			x = 0.25 * s;
			y = (m01 + m10) / s;
			z = (m02 + m20) / s;
		}
		else if (m11 > m22)
		{
			double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2;
			w = (m02 - m20) / s;
			x = (m01 + m10) / s;
			y = 0.25 * s;
			z = (m12 + m21) / s;
		}
		else
		{
			double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2;
			w = (m10 - m01) / s;
			x = (m02 + m20) / s;
			y = (m12 + m21) / s;
			z = 0.25 * s;
		}
		return new Q(w, x, y, z).Normalized();
	}

	/// <summary>Anatomical Euler composition used by the rig: flexion about X, then abduction about Y, then axial twist about Z.</summary>
	public static Q FromAnatomical(double flexRad, double abdRad, double twistRad) => RotX(flexRad) * RotY(abdRad) * RotZ(twistRad);

	public override string ToString() => string.Format(CultureInfo.InvariantCulture, "q({0:0.####}, {1:0.####}, {2:0.####}, {3:0.####})", W, X, Y, Z);
}

internal static class M
{
	public const double Deg = Math.PI / 180.0;

	public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

	public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);

	public static double Lerp(double a, double b, double t) => a + (b - a) * t;

	public static double Smooth(double t)
	{
		t = Clamp(t, 0, 1);
		return t * t * (3 - 2 * t);
	}

	public static bool Finite(double v) => !(double.IsNaN(v) || double.IsInfinity(v));

	/// <summary>Piecewise-linear interpolation over a sorted table (clamped at both ends).</summary>
	public static double Table(double[] xs, double[] ys, double x)
	{
		if (x <= xs[0])
		{
			return ys[0];
		}
		for (int i = 1; i < xs.Length; i++)
		{
			if (x <= xs[i])
			{
				double t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
				return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
			}
		}
		return ys[ys.Length - 1];
	}

	public static double WrapPi(double a)
	{
		a %= 2 * Math.PI;
		if (a > Math.PI)
		{
			a -= 2 * Math.PI;
		}
		else if (a < -Math.PI)
		{
			a += 2 * Math.PI;
		}
		return a;
	}

	public static string R(double v) => v.ToString("R", CultureInfo.InvariantCulture);

	public static string F(double v, int d = 3) => v.ToString("F" + d.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}

/// <summary>Deterministic generator (xoshiro256** seeded through SplitMix64): the same seed gives the same figures on every machine and framework.</summary>
public sealed class Rng
{
	private ulong _s0, _s1, _s2, _s3;

	public Rng(long seed)
	{
		ulong x = unchecked((ulong)seed) + 0x9E3779B97F4A7C15UL;
		_s0 = Mix(ref x);
		_s1 = Mix(ref x);
		_s2 = Mix(ref x);
		_s3 = Mix(ref x);
	}

	private static ulong Mix(ref ulong x)
	{
		unchecked
		{
			x += 0x9E3779B97F4A7C15UL;
			ulong z = x;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			return z ^ (z >> 31);
		}
	}

	private static ulong Rotl(ulong v, int k) => (v << k) | (v >> (64 - k));

	public ulong NextU64()
	{
		unchecked
		{
			ulong result = Rotl(_s1 * 5, 7) * 9;
			ulong t = _s1 << 17;
			_s2 ^= _s0;
			_s3 ^= _s1;
			_s1 ^= _s2;
			_s0 ^= _s3;
			_s2 ^= t;
			_s3 = Rotl(_s3, 45);
			return result;
		}
	}

	/// <summary>Uniform in [0,1).</summary>
	public double NextDouble() => (NextU64() >> 11) * (1.0 / 9007199254740992.0);

	public double Range(double lo, double hi) => lo + (hi - lo) * NextDouble();

	public int Int(int loInclusive, int hiExclusive) => hiExclusive <= loInclusive ? loInclusive : loInclusive + (int)(NextDouble() * (hiExclusive - loInclusive));

	/// <summary>Standard normal by the inverse CDF (no trigonometric calls, so identical everywhere).</summary>
	public double Normal() => Stats.InverseNormalCdf(M.Clamp(NextDouble(), 1e-12, 1 - 1e-12));

	public bool Chance(double p) => NextDouble() < p;

	public int Weighted(double[] w)
	{
		double sum = 0;
		for (int i = 0; i < w.Length; i++)
		{
			sum += w[i];
		}
		double r = NextDouble() * sum;
		for (int i = 0; i < w.Length; i++)
		{
			r -= w[i];
			if (r < 0)
			{
				return i;
			}
		}
		return w.Length - 1;
	}
}

public static class Stats
{
	/// <summary>Standard normal CDF (series and continued-fraction erfc; absolute error below 1e-13).</summary>
	public static double NormalCdf(double z)
	{
		return 0.5 * Erfc(-z / Math.Sqrt(2.0));
	}

	/// <summary>Complementary error function: Taylor series for |x| &lt; 2.5, Lentz continued fraction beyond (relative error about 1e-14).</summary>
	private static double Erfc(double x)
	{
		double z = Math.Abs(x);
		double r;
		if (z < 2.5)
		{
			double term = z;
			double sum = z;
			for (int n = 1; n < 200; n++)
			{
				term *= -z * z / n;
				double add = term / (2 * n + 1);
				sum += add;
				if (Math.Abs(add) < 1e-17 * Math.Abs(sum))
				{
					break;
				}
			}
			r = 1.0 - 2.0 / Math.Sqrt(Math.PI) * sum;
		}
		else
		{
			// erfc(z) = exp(-z^2)/(z sqrt(pi)) * 1/(1+ 1/(2z^2)/(1+2/(2z^2)/(1+...)))  (evaluated bottom-up)
			double f = 0;
			for (int k = 60; k >= 1; k--)
			{
				f = (k / 2.0) / (z + f);
			}
			r = Math.Exp(-z * z) / Math.Sqrt(Math.PI) / (z + f);
		}
		return x >= 0 ? r : 2.0 - r;
	}

	/// <summary>Inverse standard normal CDF (Acklam's rational approximation with one Halley step; |error| &lt; 1e-9).</summary>
	public static double InverseNormalCdf(double p)
	{
		if (p <= 0)
		{
			return -8.5;
		}
		if (p >= 1)
		{
			return 8.5;
		}
		double[] a = { -3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02, 1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00 };
		double[] b = { -5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02, 6.680131188771972e+01, -1.328068155288572e+01 };
		double[] c = { -7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00, -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00 };
		double[] d = { 7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00, 3.754408661907416e+00 };
		double plow = 0.02425;
		double x;
		if (p < plow)
		{
			double q = Math.Sqrt(-2 * Math.Log(p));
			x = (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
		}
		else if (p <= 1 - plow)
		{
			double q = p - 0.5;
			double r = q * q;
			x = (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
		}
		else
		{
			double q = Math.Sqrt(-2 * Math.Log(1 - p));
			x = -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
		}
		// one Halley refinement against the CDF
		double e = NormalCdf(x) - p;
		double u = e * Math.Sqrt(2 * Math.PI) * Math.Exp(x * x / 2);
		x -= u / (1 + x * u / 2);
		return x;
	}
}
