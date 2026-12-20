using System;

namespace Terra.Verify;

public static class FaceOrientation
{
	public static double ProjectedArea2(double[] v, int a, int b, int c)
	{
		double num = v[3 * a];
		double num2 = v[3 * a + 1];
		double num3 = v[3 * b] - num;
		double num4 = v[3 * b + 1] - num2;
		double num5 = v[3 * c] - num;
		double num6 = v[3 * c + 1] - num2;
		double num7 = num3 * num6 - num4 * num5;
		if (num7 == 0.0)
		{
			return 0.0;
		}
		double num8 = Math.Max(Math.Max(Math.Abs(num), Math.Abs(num2)), Math.Max(Math.Max(Math.Abs(v[3 * b]), Math.Abs(v[3 * b + 1])), Math.Max(Math.Abs(v[3 * c]), Math.Abs(v[3 * c + 1]))));
		double num9 = Math.Sqrt(num3 * num3 + num4 * num4) + Math.Sqrt(num5 * num5 + num6 * num6);
		if (!(Math.Abs(num7) <= 2E-15 * num8 * num9))
		{
			return num7;
		}
		return 0.0;
	}
}
