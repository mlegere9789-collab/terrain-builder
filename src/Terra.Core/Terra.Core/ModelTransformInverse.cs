using System;

namespace Terra.Core;

public static class ModelTransformInverse
{
	public static (double X, double Y, double Z) Invert(this ModelTransform t, double mx, double my, double mz)
	{
		double num = ((t.Scale == 0.0) ? 1.0 : t.Scale);
		double num2 = mx / num;
		double num3 = my / num;
		if (t.RotationDeg != 0.0)
		{
			double num4 = (0.0 - t.RotationDeg) * Math.PI / 180.0;
			double num5 = Math.Cos(num4);
			double num6 = Math.Sin(num4);
			double num7 = num2 * num5 - num3 * num6;
			num3 = num2 * num6 + num3 * num5;
			num2 = num7;
		}
		double num8 = ((t.Exaggeration == 0.0) ? 1.0 : t.Exaggeration);
		return (X: num2 + t.OriginX, Y: num3 + t.OriginY, Z: mz / (num * num8) - t.ZOffset);
	}
}
