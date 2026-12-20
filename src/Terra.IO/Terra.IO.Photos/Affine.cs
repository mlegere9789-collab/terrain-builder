using System;
using Terra.Core;

namespace Terra.IO.Photos;

public readonly record struct Affine(double A, double B, double C, double D, double E, double F) : IPixelMap
{
	public string Kind => "affine";

	public double Determinant => A * E - B * D;

	public bool IsInvertible
	{
		get
		{
			if (Math.Abs(Determinant) > 1E-300)
			{
				return Compat.IsFinite(Determinant);
			}
			return false;
		}
	}

	public bool IsNorthUp
	{
		get
		{
			if (B == 0.0 && D == 0.0 && A > 0.0)
			{
				return E < 0.0;
			}
			return false;
		}
	}

	public double PixelWidth => Math.Sqrt(A * A + D * D);

	public double PixelHeight => Math.Sqrt(B * B + E * E);

	public double RotationDegrees => Math.Atan2(-D, A) * 180.0 / Math.PI;

	public (double x, double y) ToGround(double col, double row)
	{
		return (x: A * col + B * row + C, y: D * col + E * row + F);
	}

	public (double col, double row) ToPixel(double x, double y)
	{
		double determinant = Determinant;
		double num = x - C;
		double num2 = y - F;
		return (col: (E * num - B * num2) / determinant, row: ((-D) * num + A * num2) / determinant);
	}

	public Affine Inverse()
	{
		double determinant = Determinant;
		return new Affine(E / determinant, (-B) / determinant, (B * F - E * C) / determinant, (-D) / determinant, A / determinant, (D * C - A * F) / determinant);
	}

	public static Affine FromCornerOrigin(double xTopLeftCorner, double yTopLeftCorner, double a, double b, double d, double e)
	{
		return new Affine(a, b, xTopLeftCorner + a * 0.5 + b * 0.5, d, e, yTopLeftCorner + d * 0.5 + e * 0.5);
	}

	public static Affine FromBounds(double xmin, double ymin, double xmax, double ymax, int width, int height)
	{
		double num = (xmax - xmin) / (double)width;
		double num2 = (-(ymax - ymin)) / (double)height;
		return new Affine(num, 0.0, xmin + num / 2.0, 0.0, num2, ymax + num2 / 2.0);
	}

	public override string ToString()
	{
		return System.FormattableString.Invariant($"affine A={A:R} B={B:R} C={C:R} D={D:R} E={E:R} F={F:R}");
	}
}
