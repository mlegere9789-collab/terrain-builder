using System;
using System.Collections.Generic;
using System.Threading;
using Terra.Core;

namespace Terra.Pipeline;

public static class VoidScan
{
	private static class Holes
	{
		public static int Find(List<int> uf, int a)
		{
			while (uf[a] != a)
			{
				uf[a] = uf[uf[a]];
				a = uf[a];
			}
			return a;
		}

		public static void Union(List<int> uf, List<long> cnt, List<int> cmin, List<int> cmax, List<int> rmin, List<int> rmax, int a, int b)
		{
			a = Find(uf, a);
			b = Find(uf, b);
			if (a != b)
			{
				if (a > b)
				{
					int num = b;
					b = a;
					a = num;
				}
				uf[b] = a;
				cnt[a] += cnt[b];
				cmin[a] = Math.Min(cmin[a], cmin[b]);
				cmax[a] = Math.Max(cmax[a], cmax[b]);
				rmin[a] = Math.Min(rmin[a], rmin[b]);
				rmax[a] = Math.Max(rmax[a], rmax[b]);
			}
		}
	}

	public const long MaxScanNodes = 30000000L;

	private const int MaxRuns = 6000000;

	private const int BandRows = 16;

	private static bool Bad(float v, float nd)
	{
		if (v != nd && !float.IsNaN(v))
		{
			return float.IsInfinity(v);
		}
		return true;
	}

	public static VoidReport? Scan(IElevationSource src, Aoi aoi, CancellationToken cancel = default(CancellationToken))
	{
		GridInfo info = src.Info;
		GridWindow window = aoi.NodeWindow(info).Intersect(info.Full);
		if (window.IsEmpty || window.Count > 30000000)
		{
			return null;
		}
		bool flag = aoi.Shape == AoiShape.Rectangle;
		int cols = window.Cols;
		int rows = window.Rows;
		float noData = info.NoData;
		float[] array = new float[cols * 16];
		bool[] array2 = new bool[cols];
		FullRectFinder fullRectFinder = (flag ? new FullRectFinder(cols) : null);
		List<int> list = new List<int>();
		List<long> list2 = new List<long>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		List<int> list6 = new List<int>();
		List<(int, int, int)> list7 = new List<(int, int, int)>();
		List<(int, int, int)> list8 = new List<(int, int, int)>();
		bool flag2 = false;
		long num = 0L;
		long num2 = 0L;
		for (int i = 0; i < rows; i += 16)
		{
			cancel.ThrowIfCancellationRequested();
			int num3 = Math.Min(16, rows - i);
			src.Read(new GridWindow(window.Col0, window.Row0 + i, cols, num3), array);
			for (int j = 0; j < num3; j++)
			{
				int num4 = i + j;
				double y = info.Y(window.Row0 + num4);
				list8.Clear();
				int num5 = -1;
				for (int k = 0; k <= cols; k++)
				{
					bool flag3 = k < cols && (flag || aoi.Contains(info.X(window.Col0 + k), y));
					bool flag4 = k < cols && flag3 && Bad(array[j * cols + k], noData);
					if (k < cols)
					{
						if (flag3)
						{
							num++;
						}
						array2[k] = !flag4;
						if (flag4)
						{
							num2++;
						}
					}
					if (flag4 && num5 < 0)
					{
						num5 = k;
					}
					else
					{
						if (flag4 || num5 < 0)
						{
							continue;
						}
						if (!flag2)
						{
							if (list.Count >= 6000000)
							{
								flag2 = true;
							}
							else
							{
								int count = list.Count;
								list.Add(count);
								list2.Add(k - num5);
								list3.Add(num5);
								list4.Add(k - 1);
								list5.Add(num4);
								list6.Add(num4);
								list8.Add((num5, k - 1, count));
							}
						}
						num5 = -1;
					}
				}
				if (!flag2 && list7.Count > 0 && list8.Count > 0)
				{
					int l = 0;
					foreach (var item in list8)
					{
						for (; l < list7.Count && list7[l].Item2 < item.Item1 - 1; l++)
						{
						}
						for (int m = l; m < list7.Count && list7[m].Item1 <= item.Item2 + 1; m++)
						{
							Holes.Union(list, list2, list3, list4, list5, list6, item.Item3, list7[m].Item3);
						}
					}
				}
				List<(int, int, int)> list9 = list8;
				list8 = list7;
				list7 = list9;
				fullRectFinder?.AddRow(array2);
			}
		}
		long num6 = 0L;
		int num7 = 0;
		int num8 = 0;
		if (flag2)
		{
			num6 = num2;
			num7 = Math.Max(cols, rows);
		}
		else
		{
			for (int n = 0; n < list.Count; n++)
			{
				if (list[n] == n)
				{
					num8++;
					if (list2[n] > num6)
					{
						num6 = list2[n];
					}
				}
			}
			for (int num9 = 0; num9 < list.Count; num9++)
			{
				if (list[num9] == num9)
				{
					int num10 = list4[num9] - list3[num9] + 1;
					int num11 = list6[num9] - list5[num9] + 1;
					int val = ((list3[num9] > 0 && list4[num9] < cols - 1) ? ((num10 + 2) / 2) : int.MaxValue);
					int val2 = ((list5[num9] > 0 && list6[num9] < rows - 1) ? ((num11 + 2) / 2) : int.MaxValue);
					int num12 = Math.Min(val, val2);
					if (num12 == int.MaxValue)
					{
						num12 = Math.Max(num10, num11) + 1;
					}
					num7 = Math.Max(num7, num12);
				}
			}
		}
		(int, int, int, int)? tuple = fullRectFinder?.Best;
		(int, int, int, int)? obj;
		if (tuple.HasValue)
		{
			(int, int, int, int) valueOrDefault = tuple.GetValueOrDefault();
			obj = (window.Col0 + valueOrDefault.Item1, window.Row0 + valueOrDefault.Item2, valueOrDefault.Item3, valueOrDefault.Item4);
		}
		else
		{
			obj = null;
		}
		(int, int, int, int)? fullRect = obj;
		return new VoidReport(window, num, num2, num8, num6, num7, fullRect);
	}
}
