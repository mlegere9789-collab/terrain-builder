using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Surface;

public static class CellSets
{
	private static bool Has(bool[,] c, int i, int j)
	{
		if (i >= 0 && j >= 0 && i < c.GetLength(0) && j < c.GetLength(1))
		{
			return c[i, j];
		}
		return false;
	}

	public static List<Outline2D> Outlines(bool[,] cells, double[] xs, double[] ys)
	{
		double[] xs2 = xs;
		double[] ys2 = ys;
		int length = cells.GetLength(0);
		int length2 = cells.GetLength(1);
		Dictionary<(int i, int j), List<(int di, int dj, int dir)>> edges = new Dictionary<(int, int), List<(int, int, int)>>();
		for (int l = 0; l < length; l++)
		{
			for (int m = 0; m < length2; m++)
			{
				if (cells[l, m])
				{
					if (!Has(cells, l, m - 1))
					{
						Add(l, m, l + 1, m, 0);
					}
					if (!Has(cells, l + 1, m))
					{
						Add(l + 1, m, l + 1, m + 1, 1);
					}
					if (!Has(cells, l, m + 1))
					{
						Add(l + 1, m + 1, l, m + 1, 2);
					}
					if (!Has(cells, l - 1, m))
					{
						Add(l, m + 1, l, m, 3);
					}
				}
			}
		}
		HashSet<((int, int), (int, int))> used = new HashSet<((int, int), (int, int))>();
		List<Outline2D> list = new List<Outline2D>();
		foreach (var item2 in (from k in edges.Keys
			orderby k.i, k.j
			select k).ToList())
		{
			foreach (var item3 in edges[item2])
			{
				if (used.Contains((item2, (item3.di, item3.dj))))
				{
					continue;
				}
				List<(int, int)> list2 = new List<(int, int)>();
				(int i, int j) cur = item2;
				(int, int, int) tuple = item3;
				(int, int) tuple3;
				(int, int) tuple4;
				do
				{
					used.Add((cur, (tuple.Item1, tuple.Item2)));
					list2.Add(cur);
					(int, int) tuple2 = (tuple.Item1, tuple.Item2);
					int dir2 = tuple.Item3;
					cur = tuple2;
					if (!edges.TryGetValue(cur, out List<(int di, int dj, int dir)> value))
					{
						break;
					}
					List<(int, int, int)> list3 = (from o in value
						where !used.Contains((cur, (o.di, o.dj)))
						orderby TurnRank((o.dir - dir2 + 4) % 4)
						select o).ToList();
					if (list3.Count == 0)
					{
						break;
					}
					tuple = list3[0];
					tuple3 = cur;
					tuple4 = item2;
				}
				while (tuple3.Item1 != tuple4.Item1 || tuple3.Item2 != tuple4.Item2 || tuple.Item1 != item3.di || tuple.Item2 != item3.dj);
				List<(int, int)> list4 = new List<(int, int)>();
				int count = list2.Count;
				for (int n = 0; n < count; n++)
				{
					(int, int) tuple5 = list2[(n + count - 1) % count];
					(int, int) item = list2[n];
					(int, int) tuple6 = list2[(n + 1) % count];
					if ((item.Item1 - tuple5.Item1) * (tuple6.Item2 - item.Item2) - (item.Item2 - tuple5.Item2) * (tuple6.Item1 - item.Item1) != 0)
					{
						list4.Add(item);
					}
				}
				if (list4.Count >= 3)
				{
					List<(double, double)> list5 = list4.Select<(int, int), (double, double)>(((int i, int j) p) => (xs2[p.i], ys2[p.j])).ToList();
					double num = 0.0;
					for (int num2 = 0; num2 < list5.Count; num2++)
					{
						(double, double) tuple7 = list5[num2];
						(double, double) tuple8 = list5[(num2 + 1) % list5.Count];
						num += tuple7.Item1 * tuple8.Item2 - tuple8.Item1 * tuple7.Item2;
					}
					list.Add(new Outline2D(list5, num / 2.0));
				}
			}
		}
		return list;
		void Add(int i, int j, int i2, int j2, int dir)
		{
			if (!edges.TryGetValue((i, j), out List<(int di, int dj, int dir)> value2))
			{
				value2 = (edges[(i, j)] = new List<(int, int, int)>());
			}
			value2.Add((i2, j2, dir));
		}
	}

	private static int TurnRank(int turn)
	{
		return turn switch
		{
			1 => 0, 
			0 => 1, 
			3 => 2, 
			_ => 3, 
		};
	}

	public static double Area(bool[,] cells, double[] xs, double[] ys)
	{
		double num = 0.0;
		for (int i = 0; i < cells.GetLength(0); i++)
		{
			for (int j = 0; j < cells.GetLength(1); j++)
			{
				if (cells[i, j])
				{
					num += (xs[i + 1] - xs[i]) * (ys[j + 1] - ys[j]);
				}
			}
		}
		return num;
	}

	public static (double[] vertices, int[] triangles) Prism(bool[,] cells, double[] xs, double[] ys, Func<int, int, double> zTop, Func<int, int, double> zBottom, Func<int, int, bool>? backslashTop = null, Func<int, int, bool>? backslashBottom = null)
	{
		bool[,] cells2 = cells;
		double[] xs2 = xs;
		double[] ys2 = ys;
		Func<int, int, double> zTop2 = zTop;
		Func<int, int, double> zBottom2 = zBottom;
		int length = cells2.GetLength(0);
		int length2 = cells2.GetLength(1);
		List<double> verts = new List<double>();
		List<int> list = new List<int>();
		Dictionary<(int, int, int, int), int> ids = new Dictionary<(int, int, int, int), int>();
		for (int k = 0; k < length; k++)
		{
			for (int l = 0; l < length2; l++)
			{
				if (cells2[k, l])
				{
					int[] array = new int[4]
					{
						k,
						k + 1,
						k + 1,
						k
					};
					int[] array2 = new int[4]
					{
						l,
						l,
						l + 1,
						l + 1
					};
					int[] array3 = new int[4];
					int[] array4 = new int[4];
					for (int m = 0; m < 4; m++)
					{
						int fan2 = Fan(array[m], array2[m], k, l);
						array3[m] = V(array[m], array2[m], fan2, 1);
						array4[m] = V(array[m], array2[m], fan2, 0);
					}
					bool flag = backslashTop?.Invoke(k, l) ?? false;
					bool num = backslashBottom?.Invoke(k, l) ?? flag;
					if (!flag)
					{
						Add(list, array3[0], array3[1], array3[2]);
						Add(list, array3[0], array3[2], array3[3]);
					}
					else
					{
						Add(list, array3[0], array3[1], array3[3]);
						Add(list, array3[1], array3[2], array3[3]);
					}
					if (!num)
					{
						Add(list, array4[0], array4[2], array4[1]);
						Add(list, array4[0], array4[3], array4[2]);
					}
					else
					{
						Add(list, array4[0], array4[3], array4[1]);
						Add(list, array4[1], array4[3], array4[2]);
					}
					if (!Has(cells2, k, l - 1))
					{
						Wall(list, array4[0], array4[1], array3[1], array3[0]);
					}
					if (!Has(cells2, k + 1, l))
					{
						Wall(list, array4[1], array4[2], array3[2], array3[1]);
					}
					if (!Has(cells2, k, l + 1))
					{
						Wall(list, array4[2], array4[3], array3[3], array3[2]);
					}
					if (!Has(cells2, k - 1, l))
					{
						Wall(list, array4[3], array4[0], array3[0], array3[3]);
					}
				}
			}
		}
		return (vertices: verts.ToArray(), triangles: list.ToArray());
		int Fan(int i, int j, int ci, int cj)
		{
			bool flag2 = Has(cells2, i - 1, j - 1);
			bool flag3 = Has(cells2, i, j - 1);
			bool flag4 = Has(cells2, i, j);
			bool flag5 = Has(cells2, i - 1, j);
			if (flag2 && flag4 && !flag3 && !flag5)
			{
				return (ci != i - 1) ? 1 : 0;
			}
			if (flag3 && flag5 && !flag2 && !flag4)
			{
				return (ci != i) ? 1 : 0;
			}
			return 0;
		}
		int V(int i, int j, int fan, int side)
		{
			if (ids.TryGetValue((i, j, fan, side), out var value))
			{
				return value;
			}
			value = verts.Count / 3;
			verts.Add(xs2[i]);
			verts.Add(ys2[j]);
			verts.Add((side == 1) ? zTop2(i, j) : zBottom2(i, j));
			ids[(i, j, fan, side)] = value;
			return value;
		}
	}

	private static void Add(List<int> t, int a, int b, int c)
	{
		t.Add(a);
		t.Add(b);
		t.Add(c);
	}

	private static void Wall(List<int> t, int bp, int bq, int tq, int tp)
	{
		Add(t, bp, bq, tq);
		Add(t, bp, tq, tp);
	}
}
