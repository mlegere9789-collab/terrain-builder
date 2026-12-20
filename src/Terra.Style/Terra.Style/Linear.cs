using System;
using System.Linq;

namespace Terra.Style;

internal static class Linear
{
	public static double[,] Identity3()
	{
		return new double[3, 3]
		{
			{ 1.0, 0.0, 0.0 },
			{ 0.0, 1.0, 0.0 },
			{ 0.0, 0.0, 1.0 }
		};
	}

	public static double[,] Mul3(double[,] a, double[,] b)
	{
		double[,] array = new double[3, 3];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					array[i, j] += a[i, k] * b[k, j];
				}
			}
		}
		return array;
	}

	public static double[,] Transpose3(double[,] a)
	{
		double[,] array = new double[3, 3];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				array[i, j] = a[j, i];
			}
		}
		return array;
	}

	public static double Det3(double[,] m)
	{
		return m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
	}

	public static double[,] Inv3(double[,] m)
	{
		double num = Det3(m);
		return new double[3, 3]
		{
			{
				(m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) / num,
				(m[0, 2] * m[2, 1] - m[0, 1] * m[2, 2]) / num,
				(m[0, 1] * m[1, 2] - m[0, 2] * m[1, 1]) / num
			},
			{
				(m[1, 2] * m[2, 0] - m[1, 0] * m[2, 2]) / num,
				(m[0, 0] * m[2, 2] - m[0, 2] * m[2, 0]) / num,
				(m[0, 2] * m[1, 0] - m[0, 0] * m[1, 2]) / num
			},
			{
				(m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]) / num,
				(m[0, 1] * m[2, 0] - m[0, 0] * m[2, 1]) / num,
				(m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]) / num
			}
		};
	}

	public static double[,] From9(double[] a)
	{
		return new double[3, 3]
		{
			{
				a[0],
				a[1],
				a[2]
			},
			{
				a[3],
				a[4],
				a[5]
			},
			{
				a[6],
				a[7],
				a[8]
			}
		};
	}

	public static double[] To9(double[,] m)
	{
		return new double[9]
		{
			m[0, 0],
			m[0, 1],
			m[0, 2],
			m[1, 0],
			m[1, 1],
			m[1, 2],
			m[2, 0],
			m[2, 1],
			m[2, 2]
		};
	}

	public static double[,] Rodrigues(double x, double y, double z)
	{
		double num = Math.Sqrt(x * x + y * y + z * z);
		if (num < 1E-300)
		{
			return Identity3();
		}
		double num2 = x / num;
		double num3 = y / num;
		double num4 = z / num;
		double num5 = Math.Cos(num);
		double num6 = Math.Sin(num);
		double num7 = 1.0 - num5;
		return new double[3, 3]
		{
			{
				num5 + num2 * num2 * num7,
				num2 * num3 * num7 - num4 * num6,
				num2 * num4 * num7 + num3 * num6
			},
			{
				num3 * num2 * num7 + num4 * num6,
				num5 + num3 * num3 * num7,
				num3 * num4 * num7 - num2 * num6
			},
			{
				num4 * num2 * num7 - num3 * num6,
				num4 * num3 * num7 + num2 * num6,
				num5 + num4 * num4 * num7
			}
		};
	}

	public static double[,] NearestRotation(double[,] m)
	{
		double[,] array = (double[,])m.Clone();
		for (int i = 0; i < 60; i++)
		{
			double[,] array2 = Inv3(Transpose3(array));
			double[,] array3 = new double[3, 3];
			for (int j = 0; j < 3; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					array3[j, k] = 0.5 * (array[j, k] + array2[j, k]);
				}
			}
			array = array3;
		}
		if (Det3(array) < 0.0)
		{
			for (int l = 0; l < 3; l++)
			{
				for (int n = 0; n < 3; n++)
				{
					array[l, n] = 0.0 - array[l, n];
				}
			}
		}
		return array;
	}

	public static (double[] values, double[,] vectors) JacobiEigen(double[,] a0, int n)
	{
		double[,] a = (double[,])a0.Clone();
		double[,] array = new double[n, n];
		for (int j = 0; j < n; j++)
		{
			array[j, j] = 1.0;
		}
		for (int k = 0; k < 100; k++)
		{
			double num = 0.0;
			for (int l = 0; l < n; l++)
			{
				for (int m = l + 1; m < n; m++)
				{
					num += a[l, m] * a[l, m];
				}
			}
			if (num < 1E-30)
			{
				break;
			}
			for (int num2 = 0; num2 < n - 1; num2++)
			{
				for (int num3 = num2 + 1; num3 < n; num3++)
				{
					if (!(Math.Abs(a[num2, num3]) < 1E-300))
					{
						double num4 = (a[num3, num3] - a[num2, num2]) / (2.0 * a[num2, num3]);
						double num5 = (double)Math.Sign((num4 == 0.0) ? 1.0 : num4) / (Math.Abs(num4) + Math.Sqrt(num4 * num4 + 1.0));
						double num6 = 1.0 / Math.Sqrt(num5 * num5 + 1.0);
						double num7 = num5 * num6;
						for (int num8 = 0; num8 < n; num8++)
						{
							double num9 = a[num8, num2];
							double num10 = a[num8, num3];
							a[num8, num2] = num6 * num9 - num7 * num10;
							a[num8, num3] = num7 * num9 + num6 * num10;
						}
						for (int num11 = 0; num11 < n; num11++)
						{
							double num12 = a[num2, num11];
							double num13 = a[num3, num11];
							a[num2, num11] = num6 * num12 - num7 * num13;
							a[num3, num11] = num7 * num12 + num6 * num13;
						}
						for (int num14 = 0; num14 < n; num14++)
						{
							double num15 = array[num14, num2];
							double num16 = array[num14, num3];
							array[num14, num2] = num6 * num15 - num7 * num16;
							array[num14, num3] = num7 * num15 + num6 * num16;
						}
					}
				}
			}
		}
		int[] array2 = (from i in Enumerable.Range(0, n)
			orderby a[i, i]
			select i).ToArray();
		double[] item = array2.Select((int i) => a[i, i]).ToArray();
		double[,] array3 = new double[n, n];
		for (int num17 = 0; num17 < n; num17++)
		{
			for (int num18 = 0; num18 < n; num18++)
			{
				array3[num18, num17] = array[num18, array2[num17]];
			}
		}
		return (values: item, vectors: array3);
	}

	public static double[]? SolveSym(double[,] m, double[] b)
	{
		int num = b.Length;
		double[,] array = new double[num, num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j <= i; j++)
			{
				double num2 = m[i, j];
				for (int k = 0; k < j; k++)
				{
					num2 -= array[i, k] * array[j, k];
				}
				if (i == j)
				{
					if (num2 <= 1E-300)
					{
						return null;
					}
					array[i, i] = Math.Sqrt(num2);
				}
				else
				{
					array[i, j] = num2 / array[j, j];
				}
			}
		}
		double[] array2 = new double[num];
		for (int l = 0; l < num; l++)
		{
			double num3 = b[l];
			for (int n = 0; n < l; n++)
			{
				num3 -= array[l, n] * array2[n];
			}
			array2[l] = num3 / array[l, l];
		}
		double[] array3 = new double[num];
		for (int num4 = num - 1; num4 >= 0; num4--)
		{
			double num5 = array2[num4];
			for (int num6 = num4 + 1; num6 < num; num6++)
			{
				num5 -= array[num6, num4] * array3[num6];
			}
			array3[num4] = num5 / array[num4, num4];
		}
		return array3;
	}
}
