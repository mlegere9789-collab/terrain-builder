using System;
using System.Globalization;

namespace Terra.Flora;

/// <summary>Small deterministic math helpers (no Math.Clamp / double.IsFinite so the library also builds for net48).</summary>
public static class FM
{
	public const double Deg = Math.PI / 180.0;

	public static double Clamp(double v, double lo, double hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static int Clamp(int v, int lo, int hi)
	{
		return v < lo ? lo : (v > hi ? hi : v);
	}

	public static double Clamp01(double v)
	{
		return Clamp(v, 0.0, 1.0);
	}

	public static double Lerp(double a, double b, double t)
	{
		return a + (b - a) * t;
	}

	public static double Smooth(double t)
	{
		t = Clamp01(t);
		return t * t * (3.0 - 2.0 * t);
	}

	public static bool Finite(double v)
	{
		return !double.IsNaN(v) && !double.IsInfinity(v);
	}

	public static string Inv(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	public static string Inv(double v, string fmt)
	{
		return v.ToString(fmt, CultureInfo.InvariantCulture);
	}

	public static double ParseInv(string s)
	{
		return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
	}

	public static bool TryParseInv(string s, out double v)
	{
		return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
	}

	/// <summary>Stable 64-bit hash of a string (FNV-1a), identical on every runtime.</summary>
	public static ulong Hash(string s)
	{
		ulong h = 14695981039346656037UL;
		for (int i = 0; i < s.Length; i++)
		{
			h ^= s[i];
			h *= 1099511628211UL;
		}
		return h;
	}
}

/// <summary>SplitMix64 generator: identical sequence on every runtime and platform.</summary>
public sealed class Rng
{
	private ulong _s;

	public Rng(ulong seed)
	{
		_s = seed;
	}

	public Rng(long seed)
		: this((ulong)seed)
	{
	}

	public Rng Fork(string tag)
	{
		return new Rng(NextU64() ^ FM.Hash(tag));
	}

	public ulong NextU64()
	{
		_s += 0x9E3779B97F4A7C15UL;
		ulong z = _s;
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		return z ^ (z >> 31);
	}

	/// <summary>Uniform in [0,1).</summary>
	public double Next()
	{
		return (NextU64() >> 11) * (1.0 / 9007199254740992.0);
	}

	public double Range(double lo, double hi)
	{
		return lo + (hi - lo) * Next();
	}

	public int Int(int lo, int hiExclusive)
	{
		if (hiExclusive <= lo)
		{
			return lo;
		}
		return lo + (int)(NextU64() % (ulong)(hiExclusive - lo));
	}

	public double Gauss()
	{
		double u = Math.Max(Next(), 1e-300);
		double v = Next();
		return Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * v);
	}

	/// <summary>Uniform point in the unit sphere.</summary>
	public Vec3 InSphere()
	{
		while (true)
		{
			Vec3 p = new Vec3(Range(-1, 1), Range(-1, 1), Range(-1, 1));
			if (p.LengthSq <= 1.0)
			{
				return p;
			}
		}
	}

	public bool Chance(double p)
	{
		return Next() < p;
	}
}

public readonly struct Vec3
{
	public readonly double X;

	public readonly double Y;

	public readonly double Z;

	public Vec3(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public static readonly Vec3 Zero = new Vec3(0, 0, 0);

	public static readonly Vec3 UnitZ = new Vec3(0, 0, 1);

	public double LengthSq => X * X + Y * Y + Z * Z;

	public double Length => Math.Sqrt(LengthSq);

	public static Vec3 operator +(Vec3 a, Vec3 b)
	{
		return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	}

	public static Vec3 operator -(Vec3 a, Vec3 b)
	{
		return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	}

	public static Vec3 operator *(Vec3 a, double s)
	{
		return new Vec3(a.X * s, a.Y * s, a.Z * s);
	}

	public static Vec3 operator *(double s, Vec3 a)
	{
		return new Vec3(a.X * s, a.Y * s, a.Z * s);
	}

	public static Vec3 operator -(Vec3 a)
	{
		return new Vec3(-a.X, -a.Y, -a.Z);
	}

	public static double Dot(Vec3 a, Vec3 b)
	{
		return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
	}

	public static Vec3 Cross(Vec3 a, Vec3 b)
	{
		return new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
	}

	public Vec3 Unit()
	{
		double l = Length;
		return (l < 1e-12) ? UnitZ : new Vec3(X / l, Y / l, Z / l);
	}

	public static double Distance(Vec3 a, Vec3 b)
	{
		return (a - b).Length;
	}

	public static Vec3 Lerp(Vec3 a, Vec3 b, double t)
	{
		return a + (b - a) * t;
	}

	/// <summary>Rotates v around the (unit) axis by angle radians (Rodrigues).</summary>
	public static Vec3 Rotate(Vec3 v, Vec3 axis, double angle)
	{
		Vec3 k = axis.Unit();
		double c = Math.Cos(angle);
		double s = Math.Sin(angle);
		return v * c + Cross(k, v) * s + k * (Dot(k, v) * (1.0 - c));
	}

	/// <summary>Any unit vector perpendicular to this one (deterministic).</summary>
	public Vec3 Perpendicular()
	{
		Vec3 u = Unit();
		Vec3 helper = (Math.Abs(u.Z) < 0.9) ? UnitZ : new Vec3(1, 0, 0);
		return Cross(u, helper).Unit();
	}

	public bool IsFinite => FM.Finite(X) && FM.Finite(Y) && FM.Finite(Z);

	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "({0:R}, {1:R}, {2:R})", X, Y, Z);
	}
}

public readonly struct Vec2
{
	public readonly double X;

	public readonly double Y;

	public Vec2(double x, double y)
	{
		X = x;
		Y = y;
	}

	public static Vec2 operator +(Vec2 a, Vec2 b)
	{
		return new Vec2(a.X + b.X, a.Y + b.Y);
	}

	public static Vec2 operator -(Vec2 a, Vec2 b)
	{
		return new Vec2(a.X - b.X, a.Y - b.Y);
	}

	public static Vec2 operator *(Vec2 a, double s)
	{
		return new Vec2(a.X * s, a.Y * s);
	}

	public double Length => Math.Sqrt(X * X + Y * Y);

	public static double Distance(Vec2 a, Vec2 b)
	{
		return (a - b).Length;
	}
}
