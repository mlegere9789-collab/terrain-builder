using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

public static class FlatAreaLabeller
{
	public const long MaxNodes = 268435456L;

	public static bool Bit(byte[] bits, long i)
	{
		return (bits[i >> 3] & (1 << (int)(i & 7))) != 0;
	}

	public static FlatAreaInfo Label(byte[] bits, int cols, int rows)
	{
		long num = (long)cols * (long)rows;
		if (num > 268435456)
		{
			throw new TerraException(Messages.E140(num, 268435456L));
		}
		int[] label = new int[num];
		List<int> list = new List<int>();
		List<(int, int, int, int)> list2 = new List<(int, int, int, int)>();
		Stack<int> stack = new Stack<int>();
		for (long num2 = 0L; num2 < num; num2++)
		{
			if (!Bit(bits, num2) || label[num2] != 0)
			{
				continue;
			}
			int num3 = list.Count + 1;
			int num4 = 0;
			int num5 = int.MaxValue;
			int num6 = int.MaxValue;
			int num7 = -1;
			int num8 = -1;
			label[num2] = num3;
			stack.Push((int)num2);
			while (stack.Count > 0)
			{
				int num9 = stack.Pop();
				num4++;
				int num10 = num9 % cols;
				int num11 = num9 / cols;
				num5 = Math.Min(num5, num10);
				num7 = Math.Max(num7, num10);
				num6 = Math.Min(num6, num11);
				num8 = Math.Max(num8, num11);
				if (num10 > 0 && label[num9 - 1] == 0 && Bit(bits, num9 - 1))
				{
					label[num9 - 1] = num3;
					stack.Push(num9 - 1);
				}
				if (num10 < cols - 1 && label[num9 + 1] == 0 && Bit(bits, num9 + 1))
				{
					label[num9 + 1] = num3;
					stack.Push(num9 + 1);
				}
				if (num11 > 0 && label[num9 - cols] == 0 && Bit(bits, num9 - cols))
				{
					label[num9 - cols] = num3;
					stack.Push(num9 - cols);
				}
				if (num11 < rows - 1 && label[num9 + cols] == 0 && Bit(bits, num9 + cols))
				{
					label[num9 + cols] = num3;
					stack.Push(num9 + cols);
				}
			}
			list.Add(num4);
			list2.Add((num5, num6, num7, num8));
		}
		return new FlatAreaInfo(list.ToArray(), list2.ToArray(), Edge(rows, (int r) => (long)r * (long)cols), Edge(rows, (int r) => (long)r * (long)cols + cols - 1), Edge(cols, (int c) => c), Edge(cols, (int c) => (long)(rows - 1) * (long)cols + c));
		int[] Edge(int count, Func<int, long> index)
		{
			int[] array = new int[count];
			for (int i = 0; i < count; i++)
			{
				array[i] = label[index(i)] - 1;
			}
			return array;
		}
	}

	public static List<FlatArea> Join(IReadOnlyList<TileInfo> tiles)
	{
		List<TileInfo> list = tiles.Where((TileInfo t) => t.LoadError == null && t.Stats?.FlatAreas != null).ToList();
		int[] array = new int[list.Count];
		int num = 0;
		for (int i = 0; i < list.Count; i++)
		{
			array[i] = num;
			num += list[i].Stats.FlatAreas.Count;
		}
		int[] parent = Enumerable.Range(0, num).ToArray();
		for (int j = 0; j < list.Count; j++)
		{
			for (int k = 0; k < list.Count; k++)
			{
				if (j == k)
				{
					continue;
				}
				GridInfo grid = list[j].Grid;
				GridInfo grid2 = list[k].Grid;
				FlatAreaInfo flatAreas = list[j].Stats.FlatAreas;
				FlatAreaInfo flatAreas2 = list[k].Stats.FlatAreas;
				if (Math.Abs(grid.Dx - grid2.Dx) > 1E-09 || Math.Abs(grid.Dy - grid2.Dy) > 1E-09)
				{
					continue;
				}
				if (Math.Abs(grid2.X0 - (grid.X0 + (double)grid.Cols * grid.Dx)) < 1E-06)
				{
					for (int l = 0; l < grid.Rows; l++)
					{
						int num2 = (int)Math.Round((grid.Y(l) - grid2.Y0) / grid2.Dy);
						if (num2 >= 0 && num2 < grid2.Rows)
						{
							int num3 = flatAreas.Right[l];
							int num4 = flatAreas2.Left[num2];
							if (num3 >= 0 && num4 >= 0)
							{
								Union(array[j] + num3, array[k] + num4);
							}
						}
					}
				}
				if (!(Math.Abs(grid2.Y0 - (grid.Y0 + (double)grid.Rows * grid.Dy)) < 1E-06))
				{
					continue;
				}
				for (int m = 0; m < grid.Cols; m++)
				{
					int num5 = (int)Math.Round((grid.X(m) - grid2.X0) / grid2.Dx);
					if (num5 >= 0 && num5 < grid2.Cols)
					{
						int num6 = flatAreas.Bottom[m];
						int num7 = flatAreas2.Top[num5];
						if (num6 >= 0 && num7 >= 0)
						{
							Union(array[j] + num6, array[k] + num7);
						}
					}
				}
			}
		}
		Dictionary<int, (long nodes, double x0, double y0, double x1, double y1, SortedSet<string> tiles, double cell)> dictionary = new Dictionary<int, (long nodes, double x0, double y0, double x1, double y1, SortedSet<string> tiles, double cell)>();
		for (int n = 0; n < list.Count; n++)
		{
			GridInfo grid3 = list[n].Grid;
			FlatAreaInfo flatAreas3 = list[n].Stats.FlatAreas;
			double item = Math.Abs(grid3.Dx * grid3.Dy);
			for (int num8 = 0; num8 < flatAreas3.Count; num8++)
			{
				int key = Find(array[n] + num8);
				(int, int, int, int) tuple = flatAreas3.Box[num8];
				double val = grid3.X(tuple.Item1) - Math.Abs(grid3.Dx) / 2.0;
				double val2 = grid3.X(tuple.Item3) + Math.Abs(grid3.Dx) / 2.0;
				double val3 = grid3.Y(tuple.Item4) - Math.Abs(grid3.Dy) / 2.0;
				double val4 = grid3.Y(tuple.Item2) + Math.Abs(grid3.Dy) / 2.0;
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (0L, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, new SortedSet<string>(StringComparer.Ordinal), item);
				}
				value.Item1 += flatAreas3.Cells[num8];
				value.Item2 = Math.Min(value.Item2, val);
				value.Item3 = Math.Min(value.Item3, val3);
				value.Item4 = Math.Max(value.Item4, val2);
				value.Item5 = Math.Max(value.Item5, val4);
				value.Item6.Add(list[n].Name);
				dictionary[key] = value;
			}
		}
		return (from e in dictionary.Values
			select new FlatArea(e.nodes, (double)e.nodes * e.cell, e.x0, e.y0, e.x1, e.y1, e.tiles.ToList()) into a
			orderby a.Nodes descending, a.XMin, a.YMin
			select a).ToList();
		int Find(int x)
		{
			while (parent[x] != x)
			{
				parent[x] = parent[parent[x]];
				x = parent[x];
			}
			return x;
		}
		void Union(int a, int b)
		{
			a = Find(a);
			b = Find(b);
			if (a != b)
			{
				parent[Math.Max(a, b)] = Math.Min(a, b);
			}
		}
	}
}
