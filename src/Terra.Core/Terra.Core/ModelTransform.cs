using System;

namespace Terra.Core;

public sealed record ModelTransform([property: JobCoordinate(JobCoordinateKind.Horizontal)] double OriginX = 0.0, [property: JobCoordinate(JobCoordinateKind.Horizontal)] double OriginY = 0.0, double ZOffset = 0.0, double Exaggeration = 1.0, double RotationDeg = 0.0, double Scale = 1.0)
{
	public bool IsTranslationOnly
	{
		get
		{
			if (RotationDeg == 0.0)
			{
				return Scale == 1.0;
			}
			return false;
		}
	}

	public bool IsIdentityZ
	{
		get
		{
			if (Exaggeration == 1.0)
			{
				return ZOffset == 0.0;
			}
			return false;
		}
	}

	public (double X, double Y, double Z) Apply(double x, double y, double z)
	{
		double num = x - OriginX;
		double num2 = y - OriginY;
		if (RotationDeg != 0.0)
		{
			double num3 = RotationDeg * Math.PI / 180.0;
			double num4 = Math.Cos(num3);
			double num5 = Math.Sin(num3);
			double num6 = num * num4 - num2 * num5;
			num2 = num * num5 + num2 * num4;
			num = num6;
		}
		return (X: num * Scale, Y: num2 * Scale, Z: (z + ZOffset) * Exaggeration * Scale);
	}
}
