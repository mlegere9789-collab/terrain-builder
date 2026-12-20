using System;

namespace Terra.Materials;

/// <summary>A small 3-D vector in model units.</summary>
public readonly struct Vec3
{
	public Vec3(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public double X { get; }

	public double Y { get; }

	public double Z { get; }

	public static Vec3 operator +(Vec3 a, Vec3 b)
	{
		return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	}

	public static Vec3 operator -(Vec3 a, Vec3 b)
	{
		return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	}

	public static Vec3 operator *(Vec3 a, double k)
	{
		return new Vec3(a.X * k, a.Y * k, a.Z * k);
	}

	public double Dot(Vec3 b)
	{
		return X * b.X + Y * b.Y + Z * b.Z;
	}

	public Vec3 Cross(Vec3 b)
	{
		return new Vec3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
	}

	public double Length
	{
		get
		{
			return Math.Sqrt(X * X + Y * Y + Z * Z);
		}
	}

	public Vec3 Unit()
	{
		double l = Length;
		return l > 1e-300 ? new Vec3(X / l, Y / l, Z / l) : new Vec3(0, 0, 0);
	}

	public static readonly Vec3 UnitX = new Vec3(1, 0, 0);

	public static readonly Vec3 UnitY = new Vec3(0, 1, 0);

	public static readonly Vec3 UnitZ = new Vec3(0, 0, 1);

	public override string ToString()
	{
		return "(" + Mx.Inv(X) + ", " + Mx.Inv(Y) + ", " + Mx.Inv(Z) + ")";
	}
}
