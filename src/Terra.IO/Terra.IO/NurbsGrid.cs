using System;

namespace Terra.IO;

public static class NurbsGrid
{
	public static NurbsSurfaceData Interpolate(double[] pts, int nu, int nv, int degree, string name = "surface")
	{
		if (nu < 2 || nv < 2)
		{
			throw new ArgumentException("at least 2 x 2 points are required");
		}
		int num = Math.Min(degree, nu - 1);
		int num2 = Math.Min(degree, nv - 1);
		double[] array = new double[nu];
		double[] array2 = new double[nv];
		int num3 = 0;
		for (int i = 0; i < nv; i++)
		{
			double[] array3 = new double[nu];
			double num4 = 0.0;
			for (int j = 1; j < nu; j++)
			{
				array3[j] = Dist(pts, j * nv + i, (j - 1) * nv + i);
				num4 += array3[j];
			}
			if (!(num4 <= 0.0))
			{
				num3++;
				double num5 = 0.0;
				for (int k = 1; k < nu; k++)
				{
					num5 += array3[k];
					array[k] += num5 / num4;
				}
			}
		}
		if (num3 == 0)
		{
			for (int l = 0; l < nu; l++)
			{
				array[l] = (double)l / (double)(nu - 1);
			}
		}
		else
		{
			for (int m = 0; m < nu; m++)
			{
				array[m] /= num3;
			}
		}
		num3 = 0;
		for (int n = 0; n < nu; n++)
		{
			double[] array4 = new double[nv];
			double num6 = 0.0;
			for (int num7 = 1; num7 < nv; num7++)
			{
				array4[num7] = Dist(pts, n * nv + num7, n * nv + num7 - 1);
				num6 += array4[num7];
			}
			if (!(num6 <= 0.0))
			{
				num3++;
				double num8 = 0.0;
				for (int num9 = 1; num9 < nv; num9++)
				{
					num8 += array4[num9];
					array2[num9] += num8 / num6;
				}
			}
		}
		if (num3 == 0)
		{
			for (int num10 = 0; num10 < nv; num10++)
			{
				array2[num10] = (double)num10 / (double)(nv - 1);
			}
		}
		else
		{
			for (int num11 = 0; num11 < nv; num11++)
			{
				array2[num11] /= num3;
			}
		}
		array[nu - 1] = 1.0;
		array2[nv - 1] = 1.0;
		double[] array5 = KnotsByAveraging(array, num);
		double[] array6 = KnotsByAveraging(array2, num2);
		double[] array7 = new double[nu * nv * 3];
		double[,] a = Matrix(array, array5, num, nu);
		for (int num12 = 0; num12 < nv; num12++)
		{
			for (int num13 = 0; num13 < 3; num13++)
			{
				double[] array8 = new double[nu];
				for (int num14 = 0; num14 < nu; num14++)
				{
					array8[num14] = pts[3 * (num14 * nv + num12) + num13];
				}
				double[] array9 = Solve(a, array8);
				for (int num15 = 0; num15 < nu; num15++)
				{
					array7[3 * (num15 * nv + num12) + num13] = array9[num15];
				}
			}
		}
		double[] array10 = new double[nu * nv * 3];
		double[,] a2 = Matrix(array2, array6, num2, nv);
		for (int num16 = 0; num16 < nu; num16++)
		{
			for (int num17 = 0; num17 < 3; num17++)
			{
				double[] array11 = new double[nv];
				for (int num18 = 0; num18 < nv; num18++)
				{
					array11[num18] = array7[3 * (num16 * nv + num18) + num17];
				}
				double[] array12 = Solve(a2, array11);
				for (int num19 = 0; num19 < nv; num19++)
				{
					array10[3 * (num16 * nv + num19) + num17] = array12[num19];
				}
			}
		}
		return new NurbsSurfaceData(num, num2, nu, nv, array5, array6, array10, null, name);
	}

	public static (double[] u, double[] v) NodeParameters(double[] pts, int nu, int nv)
	{
		Interpolate(pts, nu, nv, 1);
		double[] array = new double[nu];
		double[] array2 = new double[nv];
		int num = 0;
		for (int i = 0; i < nv; i++)
		{
			double[] array3 = new double[nu];
			double num2 = 0.0;
			for (int j = 1; j < nu; j++)
			{
				array3[j] = Dist(pts, j * nv + i, (j - 1) * nv + i);
				num2 += array3[j];
			}
			if (!(num2 <= 0.0))
			{
				num++;
				double num3 = 0.0;
				for (int k = 1; k < nu; k++)
				{
					num3 += array3[k];
					array[k] += num3 / num2;
				}
			}
		}
		for (int l = 0; l < nu; l++)
		{
			array[l] = ((num == 0) ? ((double)l / (double)(nu - 1)) : (array[l] / (double)num));
		}
		num = 0;
		for (int m = 0; m < nu; m++)
		{
			double[] array4 = new double[nv];
			double num4 = 0.0;
			for (int n = 1; n < nv; n++)
			{
				array4[n] = Dist(pts, m * nv + n, m * nv + n - 1);
				num4 += array4[n];
			}
			if (!(num4 <= 0.0))
			{
				num++;
				double num5 = 0.0;
				for (int num6 = 1; num6 < nv; num6++)
				{
					num5 += array4[num6];
					array2[num6] += num5 / num4;
				}
			}
		}
		for (int num7 = 0; num7 < nv; num7++)
		{
			array2[num7] = ((num == 0) ? ((double)num7 / (double)(nv - 1)) : (array2[num7] / (double)num));
		}
		array[nu - 1] = 1.0;
		array2[nv - 1] = 1.0;
		return (u: array, v: array2);
	}

	private static double Dist(double[] p, int a, int b)
	{
		double num = p[3 * a] - p[3 * b];
		double num2 = p[3 * a + 1] - p[3 * b + 1];
		double num3 = p[3 * a + 2] - p[3 * b + 2];
		return Math.Sqrt(num * num + num2 * num2 + num3 * num3);
	}

	private static double[] KnotsByAveraging(double[] ub, int p)
	{
		int num = ub.Length;
		double[] array = new double[num + p + 1];
		for (int i = num; i < num + p + 1; i++)
		{
			array[i] = 1.0;
		}
		for (int j = 1; j <= num - p - 1; j++)
		{
			double num2 = 0.0;
			for (int k = j; k <= j + p - 1; k++)
			{
				num2 += ub[k];
			}
			array[j + p] = num2 / (double)p;
		}
		return array;
	}

	private static double[,] Matrix(double[] ub, double[] knots, int p, int n)
	{
		double[,] array = new double[n, n];
		for (int i = 0; i < n; i++)
		{
			int num = FindSpan(n - 1, p, ub[i], knots);
			double[] array2 = Basis(num, ub[i], p, knots);
			for (int j = 0; j <= p; j++)
			{
				array[i, num - p + j] = array2[j];
			}
		}
		return array;
	}

	public static int FindSpan(int n, int p, double u, double[] knots)
	{
		if (u >= knots[n + 1])
		{
			return n;
		}
		if (u <= knots[p])
		{
			return p;
		}
		int num = p;
		int num2 = n + 1;
		int num3 = (num + num2) / 2;
		while (u < knots[num3] || u >= knots[num3 + 1])
		{
			if (u < knots[num3])
			{
				num2 = num3;
			}
			else
			{
				num = num3;
			}
			num3 = (num + num2) / 2;
		}
		return num3;
	}

	public static double[] Basis(int span, double u, int p, double[] knots)
	{
		double[] array = new double[p + 1];
		double[] array2 = new double[p + 1];
		double[] array3 = new double[p + 1];
		array[0] = 1.0;
		for (int i = 1; i <= p; i++)
		{
			array2[i] = u - knots[span + 1 - i];
			array3[i] = knots[span + i] - u;
			double num = 0.0;
			for (int j = 0; j < i; j++)
			{
				double num2 = array3[j + 1] + array2[i - j];
				double num3 = ((num2 == 0.0) ? 0.0 : (array[j] / num2));
				array[j] = num + array3[j + 1] * num3;
				num = array2[i - j] * num3;
			}
			array[i] = num;
		}
		return array;
	}

	private static double[] Solve(double[,] a0, double[] b0)
	{
		int num = b0.Length;
		double[,] array = (double[,])a0.Clone();
		double[] array2 = (double[])b0.Clone();
		for (int i = 0; i < num; i++)
		{
			int num2 = i;
			for (int j = i + 1; j < num; j++)
			{
				if (Math.Abs(array[j, i]) > Math.Abs(array[num2, i]))
				{
					num2 = j;
				}
			}
			if (Math.Abs(array[num2, i]) < 1E-14)
			{
				throw new InvalidOperationException("singular interpolation matrix");
			}
			if (num2 != i)
			{
				ref double reference;
				double num4;
				double num3;
				for (int k = 0; k < num; k++)
				{
					reference = ref array[i, k];
					ref double reference2 = ref array[num2, k];
					num3 = array[num2, k];
					num4 = array[i, k];
					reference = num3;
					reference2 = num4;
				}
				reference = ref array2[i];
				ref double reference3 = ref array2[num2];
				num4 = array2[num2];
				num3 = array2[i];
				reference = num4;
				reference3 = num3;
			}
			for (int l = i + 1; l < num; l++)
			{
				double num5 = array[l, i] / array[i, i];
				if (num5 != 0.0)
				{
					for (int m = i; m < num; m++)
					{
						array[l, m] -= num5 * array[i, m];
					}
					array2[l] -= num5 * array2[i];
				}
			}
		}
		double[] array3 = new double[num];
		for (int num6 = num - 1; num6 >= 0; num6--)
		{
			double num7 = array2[num6];
			for (int n = num6 + 1; n < num; n++)
			{
				num7 -= array[num6, n] * array3[n];
			}
			array3[num6] = num7 / array[num6, num6];
		}
		return array3;
	}

	public static (double x, double y, double z) Evaluate(NurbsSurfaceData s, double u, double v)
	{
		int num = FindSpan(s.CountU - 1, s.DegreeU, u, s.KnotsU);
		int num2 = FindSpan(s.CountV - 1, s.DegreeV, v, s.KnotsV);
		double[] array = Basis(num, u, s.DegreeU, s.KnotsU);
		double[] array2 = Basis(num2, v, s.DegreeV, s.KnotsV);
		double num3 = 0.0;
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		for (int i = 0; i <= s.DegreeU; i++)
		{
			for (int j = 0; j <= s.DegreeV; j++)
			{
				int num7 = num - s.DegreeU + i;
				int num8 = num2 - s.DegreeV + j;
				int num9 = num7 * s.CountV + num8;
				double[]? weights = s.Weights;
				double num10 = ((weights != null) ? weights[num9] : 1.0) * array[i] * array2[j];
				num3 += num10 * s.Points[3 * num9];
				num4 += num10 * s.Points[3 * num9 + 1];
				num5 += num10 * s.Points[3 * num9 + 2];
				num6 += num10;
			}
		}
		return (x: num3 / num6, y: num4 / num6, z: num5 / num6);
	}
}
