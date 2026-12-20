using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Style;

public static class Derivatives
{
	public static double[] VertexNormals(double[] v, int[] t)
	{
		int[] t2 = t;
		double[] v2 = v;
		int num = v2.Length / 3;
		double[] j = new double[num * 3];
		int num2 = t2.Length / 3;
		double[] fn = new double[(long)num2 * 3L];
		Par.ForBlocks(num2, 8192, delegate(long f0, long f1)
		{
			for (long num9 = f0; num9 < f1; num9++)
			{
				int num10 = t2[3 * num9];
				int num11 = t2[3 * num9 + 1];
				int num12 = t2[3 * num9 + 2];
				double num13 = v2[3 * num11] - v2[3 * num10];
				double num14 = v2[3 * num11 + 1] - v2[3 * num10 + 1];
				double num15 = v2[3 * num11 + 2] - v2[3 * num10 + 2];
				double num16 = v2[3 * num12] - v2[3 * num10];
				double num17 = v2[3 * num12 + 1] - v2[3 * num10 + 1];
				double num18 = v2[3 * num12 + 2] - v2[3 * num10 + 2];
				fn[3 * num9] = num14 * num18 - num15 * num17;
				fn[3 * num9 + 1] = num15 * num16 - num13 * num18;
				fn[3 * num9 + 2] = num13 * num17 - num14 * num16;
			}
		});
		for (int k = 0; k < num2; k++)
		{
			if ((k & 0x3FFF) == 0)
			{
				Cancel.Poll();
			}
			double num3 = fn[3 * k];
			double num4 = fn[3 * k + 1];
			double num5 = fn[3 * k + 2];
			if (!(num5 <= 0.0))
			{
				int[] array = new int[3]
				{
					t2[3 * k],
					t2[3 * k + 1],
					t2[3 * k + 2]
				};
				foreach (int num6 in array)
				{
					j[3 * num6] += num3;
					j[3 * num6 + 1] += num4;
					j[3 * num6 + 2] += num5;
				}
			}
		}
		Par.ForBlocks(num, 8192, delegate(long i0, long i1)
		{
			for (long num7 = i0; num7 < i1; num7++)
			{
				double num8 = Math.Sqrt(j[3 * num7] * j[3 * num7] + j[3 * num7 + 1] * j[3 * num7 + 1] + j[3 * num7 + 2] * j[3 * num7 + 2]);
				if (num8 > 0.0)
				{
					j[3 * num7] /= num8;
					j[3 * num7 + 1] /= num8;
					j[3 * num7 + 2] /= num8;
				}
			}
		});
		return j;
	}

	public static double SlopeDegrees(double nz)
	{
		return Math.Acos(Compat.Clamp(nz, -1.0, 1.0)) * 180.0 / Math.PI;
	}

	public static double AspectDegrees(double nx, double ny, double nz)
	{
		if (nx * nx + ny * ny < 1E-18)
		{
			return double.NaN;
		}
		return (Math.Atan2(nx, ny) * 180.0 / Math.PI % 360.0 + 360.0) % 360.0;
	}

	public static double Hillshade(double nx, double ny, double nz, double azimuthDeg, double altitudeDeg, bool multi = false)
	{
		if (!multi)
		{
			return Single(azimuthDeg);
		}
		return Single(225.0) * 0.2 + Single(270.0) * 0.3 + Single(315.0) * 0.3 + Single(360.0) * 0.2;
		double Single(double az)
		{
			double num = az * Math.PI / 180.0;
			double num2 = altitudeDeg * Math.PI / 180.0;
			double num3 = Math.Sin(num) * Math.Cos(num2);
			double num4 = Math.Cos(num) * Math.Cos(num2);
			double num5 = Math.Sin(num2);
			return Math.Max(0.0, nx * num3 + ny * num4 + nz * num5);
		}
	}

	public static double[] LaplacianCurvature(double[] v, int[] t)
	{
		double[] v2 = v;
		int num = v2.Length / 3;
		double[] sum = new double[num];
		int[] cnt = new int[num];
		HashSet<long> seen = new HashSet<long>(MixedLongComparer.Instance);
		for (int i = 0; i < t.Length; i += 3)
		{
			if ((i & 0xFFFF) == 0)
			{
				Cancel.Poll();
			}
			Edge(t[i], t[i + 1]);
			Edge(t[i + 1], t[i + 2]);
			Edge(t[i + 2], t[i]);
		}
		double[] array = new double[num];
		for (int j = 0; j < num; j++)
		{
			array[j] = ((cnt[j] > 0) ? (sum[j] / (double)cnt[j] - v2[3 * j + 2]) : 0.0);
		}
		return array;
		void Edge(int a, int b)
		{
			if (seen.Add(((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b)))
			{
				sum[a] += v2[3 * b + 2];
				cnt[a]++;
				sum[b] += v2[3 * a + 2];
				cnt[b]++;
			}
		}
	}
}
