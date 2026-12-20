using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Terra.Render;

/// <summary>Small numeric helpers that behave the same on every .NET target.</summary>
public static class Rm
{
	public const double Pi = 3.14159265358979323846;

	public const double TwoPi = 6.28318530717958647692;

	public const double InvPi = 0.31830988618379067154;

	public const double DegToRad = Pi / 180.0;

	public static double Clamp(double v, double lo, double hi)
	{
		if (double.IsNaN(v))
		{
			return lo;
		}
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static int Clamp(int v, int lo, int hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static double Sat(double v)
	{
		return Clamp(v, 0.0, 1.0);
	}

	public static double Lerp(double a, double b, double t)
	{
		return a + (b - a) * t;
	}

	public static double Smooth(double e0, double e1, double x)
	{
		if (e1 <= e0)
		{
			return x < e0 ? 0.0 : 1.0;
		}
		double t = Sat((x - e0) / (e1 - e0));
		return t * t * (3.0 - 2.0 * t);
	}

	public static bool Finite(double v)
	{
		return !double.IsNaN(v) && !double.IsInfinity(v);
	}

	public static string Inv(double v, string format = "0.######")
	{
		return v.ToString(format, CultureInfo.InvariantCulture);
	}

	public static string Inv(int v)
	{
		return v.ToString(CultureInfo.InvariantCulture);
	}

	public static string Inv(long v)
	{
		return v.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>sRGB transfer function, linear to encoded (both 0..1).</summary>
	public static double LinearToSrgb(double c)
	{
		if (!(c > 0.0))
		{
			return 0.0;
		}
		if (c >= 1.0)
		{
			return 1.0;
		}
		return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055;
	}

	public static double SrgbToLinear(double c)
	{
		if (!(c > 0.0))
		{
			return 0.0;
		}
		if (c >= 1.0)
		{
			return 1.0;
		}
		return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
	}
}

/// <summary>A 3D vector of doubles. The scene uses metres, X east-ish, Y north-ish, Z up.</summary>
public readonly struct V3 : IEquatable<V3>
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

	public static readonly V3 UnitZ = new V3(0, 0, 1);

	public double Length
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get { return Math.Sqrt(X * X + Y * Y + Z * Z); }
	}

	public double LengthSquared => X * X + Y * Y + Z * Z;

	public V3 Unit()
	{
		double l = Length;
		return l > 0.0 ? new V3(X / l, Y / l, Z / l) : new V3(0, 0, 0);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 operator *(double s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 operator /(V3 a, double s) => new V3(a.X / s, a.Y / s, a.Z / s);

	public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

	public bool Equals(V3 o) => X == o.X && Y == o.Y && Z == o.Z;

	public override bool Equals(object obj) => obj is V3 v && Equals(v);

	public override int GetHashCode() => X.GetHashCode() ^ (Y.GetHashCode() * 31) ^ (Z.GetHashCode() * 17);

	public override string ToString() => "(" + Rm.Inv(X, "R") + ", " + Rm.Inv(Y, "R") + ", " + Rm.Inv(Z, "R") + ")";

	/// <summary>Two unit vectors that with this (unit) vector form a right-handed orthonormal basis (Duff et al.).</summary>
	public void Basis(out V3 t, out V3 b)
	{
		double sign = Z >= 0.0 ? 1.0 : -1.0;
		double a = -1.0 / (sign + Z);
		double c = X * Y * a;
		t = new V3(1.0 + sign * X * X * a, sign * c, -sign * X);
		b = new V3(c, sign + Y * Y * a, -Y);
	}

	public bool IsFinite => Rm.Finite(X) && Rm.Finite(Y) && Rm.Finite(Z);
}

/// <summary>A linear RGB colour or radiance (not gamma encoded).</summary>
public readonly struct Col
{
	public readonly double R;

	public readonly double G;

	public readonly double B;

	public Col(double r, double g, double b)
	{
		R = r;
		G = g;
		B = b;
	}

	public Col(double v)
	{
		R = v;
		G = v;
		B = v;
	}

	public static readonly Col Black = new Col(0, 0, 0);

	public static readonly Col White = new Col(1, 1, 1);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Col operator +(Col a, Col b) => new Col(a.R + b.R, a.G + b.G, a.B + b.B);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Col operator *(Col a, Col b) => new Col(a.R * b.R, a.G * b.G, a.B * b.B);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Col operator *(Col a, double s) => new Col(a.R * s, a.G * s, a.B * s);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Col operator *(double s, Col a) => new Col(a.R * s, a.G * s, a.B * s);

	public static Col operator /(Col a, double s) => new Col(a.R / s, a.G / s, a.B / s);

	public static Col Lerp(Col a, Col b, double t) => new Col(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

	/// <summary>Rec. 709 luminance.</summary>
	public double Luma => 0.2126 * R + 0.7152 * G + 0.0722 * B;

	public double Max => Math.Max(R, Math.Max(G, B));

	public bool IsFinite => Rm.Finite(R) && Rm.Finite(G) && Rm.Finite(B);

	public bool IsBlack => R <= 0.0 && G <= 0.0 && B <= 0.0;

	/// <summary>From 8-bit sRGB bytes.</summary>
	public static Col FromSrgbBytes(int r, int g, int b)
	{
		return new Col(Rm.SrgbToLinear(r / 255.0), Rm.SrgbToLinear(g / 255.0), Rm.SrgbToLinear(b / 255.0));
	}

	/// <summary>From a packed 0xRRGGBB value of sRGB bytes.</summary>
	public static Col FromSrgbPacked(int rgb)
	{
		return FromSrgbBytes((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
	}

	public override string ToString() => "(" + Rm.Inv(R, "0.####") + ", " + Rm.Inv(G, "0.####") + ", " + Rm.Inv(B, "0.####") + ")";
}

/// <summary>A 4x4 affine matrix, row-major, acting on column vectors: p' = M p. Only the top three rows are used.</summary>
public sealed class Mat4
{
	public readonly double[] M = new double[16];

	public Mat4()
	{
		M[0] = M[5] = M[10] = M[15] = 1.0;
	}

	public static Mat4 Identity => new Mat4();

	public static Mat4 Translation(double x, double y, double z)
	{
		Mat4 m = new Mat4();
		m.M[3] = x;
		m.M[7] = y;
		m.M[11] = z;
		return m;
	}

	public static Mat4 Scale(double sx, double sy, double sz)
	{
		Mat4 m = new Mat4();
		m.M[0] = sx;
		m.M[5] = sy;
		m.M[10] = sz;
		return m;
	}

	/// <summary>Rotation about the +Z axis, counter-clockwise seen from above.</summary>
	public static Mat4 RotationZ(double radians)
	{
		Mat4 m = new Mat4();
		double c = Math.Cos(radians);
		double s = Math.Sin(radians);
		m.M[0] = c;
		m.M[1] = -s;
		m.M[4] = s;
		m.M[5] = c;
		return m;
	}

	public static Mat4 operator *(Mat4 a, Mat4 b)
	{
		Mat4 r = new Mat4();
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				double s = 0;
				for (int k = 0; k < 4; k++)
				{
					s += a.M[i * 4 + k] * b.M[k * 4 + j];
				}
				r.M[i * 4 + j] = s;
			}
		}
		return r;
	}

	public V3 Point(V3 p)
	{
		return new V3(M[0] * p.X + M[1] * p.Y + M[2] * p.Z + M[3], M[4] * p.X + M[5] * p.Y + M[6] * p.Z + M[7], M[8] * p.X + M[9] * p.Y + M[10] * p.Z + M[11]);
	}

	public V3 Dir(V3 p)
	{
		return new V3(M[0] * p.X + M[1] * p.Y + M[2] * p.Z, M[4] * p.X + M[5] * p.Y + M[6] * p.Z, M[8] * p.X + M[9] * p.Y + M[10] * p.Z);
	}

	/// <summary>Normal transform (inverse transpose of the upper 3x3), not normalised.</summary>
	public V3 Normal(V3 n)
	{
		double a = M[0], b = M[1], c = M[2], d = M[4], e = M[5], f = M[6], g = M[8], h = M[9], i = M[10];
		double c00 = e * i - f * h, c01 = -(d * i - f * g), c02 = d * h - e * g;
		double c10 = -(b * i - c * h), c11 = a * i - c * g, c12 = -(a * h - b * g);
		double c20 = b * f - c * e, c21 = -(a * f - c * d), c22 = a * e - b * d;
		return new V3(c00 * n.X + c01 * n.Y + c02 * n.Z, c10 * n.X + c11 * n.Y + c12 * n.Z, c20 * n.X + c21 * n.Y + c22 * n.Z);
	}

	/// <summary>Determinant of the upper 3x3; negative when the matrix mirrors (triangle winding must then be flipped).</summary>
	public double Determinant3
	{
		get
		{
			return M[0] * (M[5] * M[10] - M[6] * M[9]) - M[1] * (M[4] * M[10] - M[6] * M[8]) + M[2] * (M[4] * M[9] - M[5] * M[8]);
		}
	}

	public bool IsIdentity
	{
		get
		{
			for (int i = 0; i < 16; i++)
			{
				double want = (i % 5 == 0) ? 1.0 : 0.0;
				if (M[i] != want)
				{
					return false;
				}
			}
			return true;
		}
	}
}

/// <summary>A small deterministic random generator (PCG32), seeded from any pair of integers. One generator per pixel makes an image independent of the number of threads.</summary>
public struct Rng
{
	private ulong _state;

	private ulong _inc;

	public Rng(ulong seed, ulong sequence)
	{
		_state = 0;
		_inc = (sequence << 1) | 1UL;
		Next();
		_state += seed;
		Next();
	}

	public static Rng ForPixel(int seed, int pixel)
	{
		ulong s = Hash((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)pixel);
		return new Rng(s, Hash(s ^ 0xDA3E39CB94B95BDBUL));
	}

	public static ulong Hash(ulong x)
	{
		x ^= x >> 30;
		x *= 0xBF58476D1CE4E5B9UL;
		x ^= x >> 27;
		x *= 0x94D049BB133111EBUL;
		x ^= x >> 31;
		return x;
	}

	public uint Next()
	{
		ulong old = _state;
		_state = unchecked(old * 6364136223846793005UL + _inc);
		uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
		int rot = (int)(old >> 59);
		return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
	}

	/// <summary>Uniform in [0, 1).</summary>
	public double NextDouble()
	{
		return ((((ulong)Next() << 21) ^ (ulong)Next()) & ((1UL << 53) - 1)) / 9007199254740992.0;
	}
}
