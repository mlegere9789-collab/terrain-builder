using System;

namespace Terra.Sun;

/// <summary>A 3D vector of doubles (model units, Z up).</summary>
public readonly struct Vec3 : IEquatable<Vec3>
{
	public readonly double X, Y, Z;

	public Vec3(double x, double y, double z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

	public Vec3 Unit()
	{
		double l = Length;
		return l > 0.0 ? new Vec3(X / l, Y / l, Z / l) : new Vec3(0, 0, 0);
	}

	public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
	public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);

	public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

	public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

	public bool Equals(Vec3 o) => X == o.X && Y == o.Y && Z == o.Z;
	public override bool Equals(object obj) => obj is Vec3 v && Equals(v);
	public override int GetHashCode() => X.GetHashCode() ^ (Y.GetHashCode() * 31) ^ (Z.GetHashCode() * 17);
	public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "({0:R}, {1:R}, {2:R})", X, Y, Z);
}
