using System;
using System.Globalization;

namespace Terra.City;

/// <summary>A plan-view point in metres (model coordinates of a city run).</summary>
public struct Pt : IEquatable<Pt>
{
	public double X;

	public double Y;

	public Pt(double x, double y)
	{
		X = x;
		Y = y;
	}

	public static Pt operator +(Pt a, Pt b)
	{
		return new Pt(a.X + b.X, a.Y + b.Y);
	}

	public static Pt operator -(Pt a, Pt b)
	{
		return new Pt(a.X - b.X, a.Y - b.Y);
	}

	public static Pt operator *(Pt a, double s)
	{
		return new Pt(a.X * s, a.Y * s);
	}

	public double Dot(Pt o)
	{
		return X * o.X + Y * o.Y;
	}

	public double Cross(Pt o)
	{
		return X * o.Y - Y * o.X;
	}

	public double Length => Math.Sqrt(X * X + Y * Y);

	public double Dist(Pt o)
	{
		double dx = X - o.X;
		double dy = Y - o.Y;
		return Math.Sqrt(dx * dx + dy * dy);
	}

	public bool Equals(Pt o)
	{
		return X == o.X && Y == o.Y;
	}

	public override bool Equals(object obj)
	{
		return obj is Pt p && Equals(p);
	}

	public override int GetHashCode()
	{
		unchecked
		{
			return X.GetHashCode() * 397 ^ Y.GetHashCode();
		}
	}

	public override string ToString()
	{
		return X.ToString("R", CultureInfo.InvariantCulture) + "," + Y.ToString("R", CultureInfo.InvariantCulture);
	}
}

/// <summary>A point in 3D (metres).</summary>
public struct P3
{
	public double X;

	public double Y;

	public double Z;

	public P3(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public static P3 operator -(P3 a, P3 b)
	{
		return new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	}

	public static P3 Cross(P3 a, P3 b)
	{
		return new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
	}

	public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
}
