using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class SpotHeightFinder
{
	public static List<(int node, double prominence)> Summits(double[] z, int cols, int rows)
	{
		double[] z2 = z;
		int num = z2.Length;
		List<int> list = new List<int>(num);
		double num2 = double.MaxValue;
		for (int i = 0; i < num; i++)
		{
			if (Compat.IsFinite(z2[i]))
			{
				list.Add(i);
				num2 = Math.Min(num2, z2[i]);
			}
		}
		list.Sort(delegate(int a, int b)
		{
			int num13 = z2[b].CompareTo(z2[a]);
			return (num13 == 0) ? a.CompareTo(b) : num13;
		});
		int[] parent = new int[num];
		int[] array = new int[num];
		bool[] array2 = new bool[num];
		List<(int, double)> list2 = new List<(int, double)>();
		Span<int> span = stackalloc int[8];
		foreach (int item in list)
		{
			parent[item] = item;
			array[item] = item;
			array2[item] = true;
			int num3 = item % cols;
			int num4 = item / cols;
			int num5 = 0;
			for (int j = -1; j <= 1; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					if (j == 0 && k == 0)
					{
						continue;
					}
					int num6 = num3 + k;
					int num7 = num4 + j;
					if (num6 < 0 || num7 < 0 || num6 >= cols || num7 >= rows)
					{
						continue;
					}
					int num8 = num7 * cols + num6;
					if (array2[num8])
					{
						int num9 = Find(num8);
						int l;
						for (l = 0; l < num5 && span[l] != num9; l++)
						{
						}
						if (l == num5)
						{
							span[num5++] = num9;
						}
					}
				}
			}
			if (num5 == 0)
			{
				continue;
			}
			int num10 = span[0];
			for (int m = 1; m < num5; m++)
			{
				if (Higher(z2, array[span[m]], array[num10]))
				{
					num10 = span[m];
				}
			}
			parent[item] = num10;
			for (int n = 0; n < num5; n++)
			{
				if (span[n] != num10)
				{
					double num11 = z2[array[span[n]]] - z2[item];
					if (num11 > 0.0)
					{
						list2.Add((array[span[n]], num11));
					}
					parent[span[n]] = num10;
				}
			}
		}
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int item2 in list)
		{
			int num12 = Find(item2);
			if (hashSet.Add(num12) && z2[array[num12]] - num2 > 0.0)
			{
				list2.Add((array[num12], z2[array[num12]] - num2));
			}
		}
		return list2;
		int Find(int x)
		{
			while (parent[x] != x)
			{
				parent[x] = parent[parent[x]];
				x = parent[x];
			}
			return x;
		}
	}

	private static bool Higher(double[] z, int a, int b)
	{
		if (!(z[a] > z[b]))
		{
			if (z[a] == z[b])
			{
				return a < b;
			}
			return false;
		}
		return true;
	}

	public static SpotHeightResult FindOnGrid(double[] z, int cols, int rows, Func<int, double> xOf, Func<int, double> yOf, SpotHeightOptions o)
	{
		SpotHeightOptions o2 = o;
		double[] z2 = z;
		Func<int, double> xOf2 = xOf;
		Func<int, double> yOf2 = yOf;
		List<SpotHeight> list = new List<SpotHeight>();
		list.AddRange(Collect(z2, SpotKind.Peak, o2.MinPeakProminence, 1.0));
		double[] array = new double[z2.Length];
		for (int i = 0; i < z2.Length; i++)
		{
			array[i] = 0.0 - z2[i];
		}
		list.AddRange(Collect(array, SpotKind.Pit, o2.MinPitProminence, -1.0));
		return new SpotHeightResult
		{
			Spots = list
		};
		List<SpotHeight> Collect(double[] data, SpotKind kind, double minProm, double sign)
		{
			List<SpotHeight> list2 = (from s in Summits(data, cols, rows)
				where s.prominence >= minProm
				orderby s.prominence descending, s.node
				select s).Select(delegate((int node, double prominence) s)
			{
				int arg = s.node % cols;
				int arg2 = s.node / cols;
				double num = z2[s.node];
				return new SpotHeight(xOf2(arg), yOf2(arg2), num, kind, s.prominence, Fmt(num));
			}).ToList();
			if (o2.MinSeparation > 0.0)
			{
				List<SpotHeight> list3 = new List<SpotHeight>();
				foreach (SpotHeight s2 in list2)
				{
					if (!list3.Any((SpotHeight k) => (k.X - s2.X) * (k.X - s2.X) + (k.Y - s2.Y) * (k.Y - s2.Y) < o2.MinSeparation * o2.MinSeparation))
					{
						list3.Add(s2);
					}
				}
				list2 = list3;
			}
			if (o2.MaxPerKind > 0 && list2.Count > o2.MaxPerKind)
			{
				list2 = list2.Take(o2.MaxPerKind).ToList();
			}
			return list2;
		}
		string Fmt(double v)
		{
			return v.ToString("F" + Math.Max(0, o2.Decimals), CultureInfo.InvariantCulture);
		}
	}

	public static SpotHeightResult Find(IElevationSource src, GridWindow win, SpotHeightOptions o, TerrainSampler? surface = null)
	{
		GridInfo g = src.Info;
		float[] array = new float[win.Count];
		src.Read(win, array);
		SpotHeightResult spotHeightResult = FindOnGrid(GridCurvature.ToDouble(array, g.NoData), win.Cols, win.Rows, (int c) => g.X(win.Col0 + c), (int r) => g.Y(win.Row0 + r), o);
		if (o.UserPointsXY == null || o.UserPointsXY.Length == 0 || surface == null)
		{
			return spotHeightResult;
		}
		SpotHeightResult spotHeightResult2 = User(o.UserPointsXY, surface, o.Decimals);
		spotHeightResult.Spots.AddRange(spotHeightResult2.Spots);
		return new SpotHeightResult
		{
			Spots = spotHeightResult.Spots,
			UserPointsOutside = spotHeightResult2.UserPointsOutside
		};
	}

	public static SpotHeightResult User(double[] xy, TerrainSampler surface, int decimals = 2)
	{
		List<SpotHeight> list = new List<SpotHeight>();
		int num = 0;
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			if (surface.TrySample(xy[i], xy[i + 1], out var z))
			{
				list.Add(new SpotHeight(xy[i], xy[i + 1], z, SpotKind.User, double.NaN, z.ToString("F" + Math.Max(0, decimals), CultureInfo.InvariantCulture)));
			}
			else
			{
				num++;
			}
		}
		return new SpotHeightResult
		{
			Spots = list,
			UserPointsOutside = num
		};
	}
}
