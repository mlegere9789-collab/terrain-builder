using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Surface;

public sealed class CellLattice
{
	public double[] Xs { get; }

	public double[] Ys { get; }

	public bool[,] Covered { get; }

	public double[,] MinZ { get; }

	public int NX => Xs.Length - 1;

	public int NY => Ys.Length - 1;

	public CellLattice(double[] v, int[] t, List<int> loop)
	{
		double[] v2 = v;
		base._002Ector();
		Xs = (from x in loop.Select((int i) => v2[3 * i]).Distinct()
			orderby x
			select x).ToArray();
		Ys = (from y in loop.Select((int i) => v2[3 * i + 1]).Distinct()
			orderby y
			select y).ToArray();
		Covered = new bool[Math.Max(0, NX), Math.Max(0, NY)];
		MinZ = new double[Math.Max(0, NX), Math.Max(0, NY)];
		for (int j = 0; j < NX; j++)
		{
			for (int k = 0; k < NY; k++)
			{
				MinZ[j, k] = double.NaN;
			}
		}
		for (int l = 0; l < t.Length; l += 3)
		{
			int num = t[l];
			int num2 = t[l + 1];
			int num3 = t[l + 2];
			double num4 = v2[3 * num];
			double num5 = v2[3 * num + 1];
			double num6 = v2[3 * num + 2];
			double num7 = v2[3 * num2];
			double num8 = v2[3 * num2 + 1];
			double num9 = v2[3 * num2 + 2];
			double num10 = v2[3 * num3];
			double num11 = v2[3 * num3 + 1];
			double num12 = v2[3 * num3 + 2];
			double x2 = Math.Min(num4, Math.Min(num7, num10));
			double x3 = Math.Max(num4, Math.Max(num7, num10));
			double x4 = Math.Min(num5, Math.Min(num8, num11));
			double x5 = Math.Max(num5, Math.Max(num8, num11));
			int num13 = Math.Max(0, UpperIndex(Xs, x2) - 1);
			int num14 = Math.Min(NX - 1, LowerIndex(Xs, x3));
			int num15 = Math.Max(0, UpperIndex(Ys, x4) - 1);
			int num16 = Math.Min(NY - 1, LowerIndex(Ys, x5));
			double num17 = (num7 - num4) * (num11 - num5) - (num8 - num5) * (num10 - num4);
			if (num17 == 0.0)
			{
				continue;
			}
			for (int m = num13; m <= num14; m++)
			{
				for (int n = num15; n <= num16; n++)
				{
					List<(double, double)> list = new List<(double, double)>
					{
						(num4, num5),
						(num7, num8),
						(num10, num11)
					};
					if (num17 < 0.0)
					{
						list.Reverse();
					}
					list = ClipRect(list, Xs[m], Xs[m + 1], Ys[n], Ys[n + 1]);
					if (list.Count < 3 || Area(list) <= 1E-12 * (Xs[m + 1] - Xs[m]) * (Ys[n + 1] - Ys[n]))
					{
						continue;
					}
					double num18 = double.MaxValue;
					foreach (var item3 in list)
					{
						double item = item3.Item1;
						double item2 = item3.Item2;
						double num19 = ((item - num4) * (num11 - num5) - (item2 - num5) * (num10 - num4)) / num17;
						double num20 = ((num7 - num4) * (item2 - num5) - (num8 - num5) * (item - num4)) / num17;
						double val = num6 + num19 * (num9 - num6) + num20 * (num12 - num6);
						num18 = Math.Min(num18, val);
					}
					Covered[m, n] = true;
					MinZ[m, n] = (double.IsNaN(MinZ[m, n]) ? num18 : Math.Min(MinZ[m, n], num18));
				}
			}
		}
	}

	private static int LowerIndex(double[] a, double x)
	{
		int num = 0;
		int num2 = a.Length - 1;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (a[num3] <= x)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		return num;
	}

	private static int UpperIndex(double[] a, double x)
	{
		int num = 0;
		int num2 = a.Length;
		while (num < num2)
		{
			int num3 = (num + num2) / 2;
			if (a[num3] <= x)
			{
				num = num3 + 1;
			}
			else
			{
				num2 = num3;
			}
		}
		return num;
	}

	private static double Area(List<(double x, double y)> p)
	{
		double num = 0.0;
		for (int i = 0; i < p.Count; i++)
		{
			(double, double) tuple = p[i];
			(double, double) tuple2 = p[(i + 1) % p.Count];
			num += tuple.Item1 * tuple2.Item2 - tuple2.Item1 * tuple.Item2;
		}
		return num / 2.0;
	}

	public static List<(double x, double y)> ClipRect(List<(double x, double y)> poly, double x0, double x1, double y0, double y1)
	{
		poly = ClipHalf(poly, ((double x, double y) p) => p.x - x0, ((double, double) a, (double, double) b) => 0);
		poly = ClipHalf(poly, ((double x, double y) p) => x1 - p.x, ((double, double) a, (double, double) b) => 0);
		poly = ClipHalf(poly, ((double x, double y) p) => p.y - y0, ((double, double) a, (double, double) b) => 0);
		poly = ClipHalf(poly, ((double x, double y) p) => y1 - p.y, ((double, double) a, (double, double) b) => 0);
		return poly;
	}

	public static List<(double x, double y)> ClipHalf(List<(double x, double y)> poly, Func<(double x, double y), double> d, Func<(double, double), (double, double), int> _)
	{
		List<(double, double)> list = new List<(double, double)>();
		for (int i = 0; i < poly.Count; i++)
		{
			(double, double) tuple = poly[i];
			(double, double) arg = poly[(i + 1) % poly.Count];
			double num = d(tuple);
			double num2 = d(arg);
			if (num >= 0.0)
			{
				list.Add(tuple);
			}
			if ((num > 0.0 && num2 < 0.0) || (num < 0.0 && num2 > 0.0))
			{
				double num3 = num / (num - num2);
				list.Add((tuple.Item1 + num3 * (arg.Item1 - tuple.Item1), tuple.Item2 + num3 * (arg.Item2 - tuple.Item2)));
			}
		}
		return list;
	}
}
