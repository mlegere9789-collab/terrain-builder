using System;

namespace Terra.Geodesy;

public sealed class Ellipsoid
{
	public static readonly Ellipsoid Grs80 = new Ellipsoid("GRS 1980", 6378137.0, 298.257222101);

	public static readonly Ellipsoid Wgs84 = new Ellipsoid("WGS 84", 6378137.0, 298.257223563);

	public static readonly Ellipsoid Clarke1880Ign = new Ellipsoid("Clarke 1880 (IGN)", 6378249.2, 293.4660212936269);

	public static readonly Ellipsoid International1924 = new Ellipsoid("International 1924", 6378388.0, 297.0);

	public static readonly Ellipsoid Bessel1841 = new Ellipsoid("Bessel 1841", 6377397.155, 299.1528128);

	public static readonly Ellipsoid Airy1830 = new Ellipsoid("Airy 1830", 6377563.396, 299.3249646);

	public string Name { get; }

	public double A { get; }

	public double InvF { get; }

	public double F { get; }

	public double B { get; }

	public double E2 { get; }

	public double E { get; }

	public double OneEs => 1.0 - E2;

	public double Ep2 { get; }

	public bool IsSphere => E2 == 0.0;

	public Ellipsoid(string name, double a, double invF)
	{
		Name = name;
		A = a;
		InvF = invF;
		F = ((invF == 0.0) ? 0.0 : (1.0 / invF));
		B = a * (1.0 - F);
		E2 = F * (2.0 - F);
		E = Math.Sqrt(E2);
		Ep2 = E2 / (1.0 - E2);
	}

	public static Ellipsoid FromAB(string name, double a, double b)
	{
		return new Ellipsoid(name, a, (a == b) ? 0.0 : (a / (a - b)));
	}

	public static Ellipsoid Sphere(double r, string name = "Sphere")
	{
		return new Ellipsoid(name, r, 0.0);
	}

	public override string ToString()
	{
		return System.FormattableString.Invariant($"{Name} (a={A:R}, 1/f={InvF:R})");
	}

	public override bool Equals(object? obj)
	{
		if (obj is Ellipsoid ellipsoid && ellipsoid.A == A)
		{
			return ellipsoid.InvF == InvF;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(A, InvF);
	}

	public void ToCartesian(double lon, double lat, double h, out double x, out double y, out double z)
	{
		double num = Math.Sin(lat);
		double num2 = Math.Cos(lat);
		double num3 = A / Math.Sqrt(1.0 - E2 * num * num);
		x = (num3 + h) * num2 * Math.Cos(lon);
		y = (num3 + h) * num2 * Math.Sin(lon);
		z = (num3 * (1.0 - E2) + h) * num;
	}

	public void ToGeodetic(double x, double y, double z, out double lon, out double lat, out double h)
	{
		double num = Math.Sqrt(x * x + y * y);
		lon = ((num == 0.0) ? 0.0 : Math.Atan2(y, x));
		if (num < 1E-09)
		{
			lat = ((z >= 0.0) ? (Math.PI / 2.0) : (-Math.PI / 2.0));
			h = Math.Abs(z) - B;
			return;
		}
		double num2 = Math.Atan2(z, num * (1.0 - E2));
		for (int i = 0; i < 30; i++)
		{
			double num3 = Math.Sin(num2);
			double num4 = A / Math.Sqrt(1.0 - E2 * num3 * num3);
			double num5 = Math.Atan2(z + E2 * num4 * num3, num);
			bool num6 = Math.Abs(num5 - num2) < 1E-15;
			num2 = num5;
			if (num6)
			{
				break;
			}
		}
		lat = num2;
		double num7 = Math.Sin(num2);
		double num8 = Math.Cos(num2);
		double num9 = A / Math.Sqrt(1.0 - E2 * num7 * num7);
		h = ((Math.Abs(num8) > 0.7071) ? (num / num8 - num9) : (z / num7 - num9 * (1.0 - E2)));
	}
}
