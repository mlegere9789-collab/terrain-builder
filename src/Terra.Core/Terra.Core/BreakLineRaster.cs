using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class BreakLineRaster
{
	public static List<BreakPath> Rasterize(IReadOnlyList<BreakLine> lines, GridInfo g, GridWindow w)
	{
		List<BreakPath> res = new List<BreakPath>();
		foreach (BreakLine line in lines)
		{
			BreakLine bl = line;
			bl.Validate();
			List<(double, double)> list = new List<(double, double)>();
			for (int i = 0; i < bl.XY.Length; i += 2)
			{
				list.Add(((bl.XY[i] - g.X0) / g.Dx - (double)w.Col0, (bl.XY[i + 1] - g.Y0) / g.Dy - (double)w.Row0));
			}
			if (bl.Closed && list.Count > 2)
			{
				list.Add(list[0]);
			}
			double maxC = w.Cols - 1;
			double maxR = w.Rows - 1;
			List<(int, int)> list2 = new List<(int, int)>();
			for (int j = 0; j + 1 < list.Count; j++)
			{
				if (Clip(list[j], list[j + 1], maxC, maxR, out (double, double) a, out (double, double) b))
				{
					SnapSegment(a, b, list2);
				}
			}
			List<(int, int)> list3 = new List<(int, int)>();
			foreach (var (num, num2) in list2)
			{
				if (list3.Count != 0)
				{
					(int, int) tuple2 = list3[list3.Count - 1];
					int num3 = num;
					int num4 = num2;
					if (tuple2.Item1 == num3 && tuple2.Item2 == num4)
					{
						continue;
					}
				}
				list3.Add((num, num2));
			}
			List<(int col, int row)> cur = new List<(int, int)>();
			int piece = 0;
			foreach (var item3 in list3)
			{
				if (cur.Count > 0)
				{
					int item = item3.Item1;
					List<(int col, int row)> list4 = cur;
					int val = Math.Abs(item - list4[list4.Count - 1].col);
					int item2 = item3.Item2;
					List<(int col, int row)> list5 = cur;
					if (Math.Max(val, Math.Abs(item2 - list5[list5.Count - 1].row)) > 1)
					{
						Flush();
					}
				}
				cur.Add(item3);
			}
			Flush();
			void Flush()
			{
				if (cur.Count >= 2)
				{
					res.Add(new BreakPath((piece == 0) ? bl.Name : $"{bl.Name}#{piece}", cur.ToList(), Closed: false));
				}
				if (cur.Count >= 2)
				{
					piece++;
				}
				cur.Clear();
			}
		}
		return res;
	}

	private static void SnapSegment((double x, double y) a, (double x, double y) b, List<(int, int)> outp)
	{
		double num = b.x - a.x;
		double num2 = b.y - a.y;
		int num3 = (int)Math.Floor(a.x + 0.5);
		int num4 = (int)Math.Floor(a.y + 0.5);
		int num5 = (int)Math.Floor(b.x + 0.5);
		int num6 = (int)Math.Floor(b.y + 0.5);
		List<(int, int)> list = new List<(int, int)> { (num3, num4) };
		if (Math.Abs(num) >= Math.Abs(num2))
		{
			int num7 = ((num5 >= num3) ? 1 : (-1));
			for (int i = num3 + num7; i != num5 + num7; i += num7)
			{
				if (num3 == num5)
				{
					break;
				}
				double num8 = ((num == 0.0) ? 0.0 : (((double)i - a.x) / num));
				int j = (int)Math.Floor(a.y + num8 * num2 + 0.5);
				if (i == num5)
				{
					j = num6;
				}
				Link(list, i, j);
			}
		}
		else
		{
			int num9 = ((num6 >= num4) ? 1 : (-1));
			for (int k = num4 + num9; k != num6 + num9; k += num9)
			{
				if (num4 == num6)
				{
					break;
				}
				double num10 = ((double)k - a.y) / num2;
				int i2 = (int)Math.Floor(a.x + num10 * num + 0.5);
				if (k == num6)
				{
					i2 = num5;
				}
				Link(list, i2, k);
			}
		}
		Link(list, num5, num6);
		outp.AddRange(list);
	}

	private static void Link(List<(int, int)> seg, int i, int j)
	{
		(int, int) tuple = seg[seg.Count - 1];
		int item = tuple.Item1;
		int item2 = tuple.Item2;
		int num = Math.Abs(i - item);
		int num2 = Math.Abs(j - item2);
		if (Math.Max(num, num2) <= 1)
		{
			int num3 = item2;
			if (item != i || num3 != j)
			{
				seg.Add((i, j));
			}
			return;
		}
		int num4 = ((item < i) ? 1 : (-1));
		int num5 = ((item2 < j) ? 1 : (-1));
		int num6 = num - num2;
		int num7 = item;
		int num8 = item2;
		while (num7 != i || num8 != j)
		{
			int num9 = 2 * num6;
			if (num9 > -num2)
			{
				num6 -= num2;
				num7 += num4;
			}
			if (num9 < num)
			{
				num6 += num;
				num8 += num5;
			}
			seg.Add((num7, num8));
		}
	}

	private static bool Clip((double x, double y) p, (double x, double y) q, double maxC, double maxR, out (double x, double y) a, out (double x, double y) b)
	{
		double t0 = 0.0;
		double t1 = 1.0;
		double num = q.x - p.x;
		double num2 = q.y - p.y;
		a = (b = default((double, double)));
		if (!T(0.0 - num, p.x - 0.0) || !T(num, maxC - p.x) || !T(0.0 - num2, p.y - 0.0) || !T(num2, maxR - p.y))
		{
			return false;
		}
		a = (x: p.x + t0 * num, y: p.y + t0 * num2);
		b = (x: p.x + t1 * num, y: p.y + t1 * num2);
		return true;
		bool T(double pp, double qq)
		{
			if (pp == 0.0)
			{
				return qq >= 0.0;
			}
			double num3 = qq / pp;
			if (pp < 0.0)
			{
				if (num3 > t1)
				{
					return false;
				}
				if (num3 > t0)
				{
					t0 = num3;
				}
			}
			else
			{
				if (num3 < t0)
				{
					return false;
				}
				if (num3 < t1)
				{
					t1 = num3;
				}
			}
			return true;
		}
	}
}
