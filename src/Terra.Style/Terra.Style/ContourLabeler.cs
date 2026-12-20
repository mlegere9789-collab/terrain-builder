using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class ContourLabeler
{
	public static int DecimalsFor(double interval)
	{
		for (int i = 0; i <= 6; i++)
		{
			double num = interval * Math.Pow(10.0, i);
			if (Math.Abs(num - Math.Round(num)) < 1E-09 * Math.Max(1.0, num))
			{
				return i;
			}
		}
		return 3;
	}

	public static string Format(double level, int decimals)
	{
		return ((Math.Abs(level) < 0.5 * Math.Pow(10.0, -decimals)) ? 0.0 : level).ToString("F" + decimals, CultureInfo.InvariantCulture);
	}

	public static List<ContourLabel> Place(IReadOnlyList<Polyline> lines, double contourInterval, LabelOptions o, TerrainSampler? surface = null)
	{
		LabelOptions o2 = o;
		if (!(o2.Spacing > 0.0) || !(o2.TextHeight > 0.0))
		{
			throw new ArgumentOutOfRangeException("o", "spacing and text height must be positive");
		}
		int decimals = ((o2.Decimals >= 0) ? o2.Decimals : DecimalsFor(contourInterval));
		List<ContourLabel> list = new List<ContourLabel>();
		Dictionary<(int, int), List<int>> grid = new Dictionary<(int, int), List<int>>();
		double cell = Math.Max(o2.TextHeight * 12.0, 1.0);
		double clear = o2.Clearance * o2.TextHeight;
		foreach (var item3 in (from p in lines.Select((Polyline l, int i) => (l: l, i: i))
			where !o2.IndexOnly || p.l.IsIndex
			orderby p.l.Level, p.i
			select p).ToList())
		{
			Polyline item = item3.l;
			int item2 = item3.i;
			List<(double, double, double)> points = item.Points;
			if (points.Count < 2)
			{
				continue;
			}
			double[] array = new double[points.Count];
			for (int j = 1; j < points.Count; j++)
			{
				array[j] = array[j - 1] + Dist(points[j - 1], points[j]);
			}
			double num = array[^1];
			string text = Format(item.Level, decimals);
			double num2 = (double)text.Length * 0.6 * o2.TextHeight;
			if (num < num2 * 1.5)
			{
				continue;
			}
			double num3 = o2.Spacing / 2.0;
			while (true)
			{
				double num4 = num3;
				if (num4 + num2 / 2.0 > num)
				{
					if (num3 != o2.Spacing / 2.0)
					{
						break;
					}
					num4 = num / 2.0;
				}
				bool flag = false;
				double[] array2 = new double[9] { 0.0, 0.1, -0.1, 0.2, -0.2, 0.3, -0.3, 0.4, -0.4 };
				foreach (double num5 in array2)
				{
					double num6 = num4 + num5 * o2.Spacing;
					if (!(num6 - num2 / 2.0 < 0.0) && !(num6 + num2 / 2.0 > num))
					{
						ContourLabel contourLabel = TryLabel(item, item2, points, array, num6, num2, text, o2, surface, clear);
						if (!(contourLabel == null) && !Collides(contourLabel, list, grid, cell))
						{
							Add(contourLabel, list, grid, cell);
							flag = true;
							break;
						}
					}
				}
				if (num4 != num3)
				{
					break;
				}
				num3 += o2.Spacing;
			}
		}
		return list;
	}

	private static double Dist((double x, double y, double z) a, (double x, double y, double z) b)
	{
		return Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
	}

	private static (double x, double y, double z) At(List<(double x, double y, double z)> pts, double[] cum, double s)
	{
		int num = Array.BinarySearch(cum, s);
		if (num < 0)
		{
			num = ~num;
		}
		if (num <= 0)
		{
			return pts[0];
		}
		if (num >= pts.Count)
		{
			return pts[pts.Count - 1];
		}
		double num2 = cum[num] - cum[num - 1];
		double num3 = ((num2 > 0.0) ? ((s - cum[num - 1]) / num2) : 0.0);
		(double, double, double) tuple = pts[num - 1];
		(double, double, double) tuple2 = pts[num];
		return (x: tuple.Item1 + num3 * (tuple2.Item1 - tuple.Item1), y: tuple.Item2 + num3 * (tuple2.Item2 - tuple.Item2), z: tuple.Item3 + num3 * (tuple2.Item3 - tuple.Item3));
	}

	private static ContourLabel? TryLabel(Polyline line, int li, List<(double x, double y, double z)> pts, double[] cum, double s, double width, string text, LabelOptions o, TerrainSampler? surface, double clear)
	{
		(double, double, double) tuple = At(pts, cum, s - width / 2.0);
		(double, double, double) tuple2 = At(pts, cum, s + width / 2.0);
		(double, double, double) tuple3 = At(pts, cum, s);
		double num = Math.Atan2(tuple2.Item2 - tuple.Item2, tuple2.Item1 - tuple.Item1);
		int num2 = Array.BinarySearch(cum, s - width / 2.0);
		if (num2 < 0)
		{
			num2 = ~num2;
		}
		int num3 = Array.BinarySearch(cum, s + width / 2.0);
		if (num3 < 0)
		{
			num3 = ~num3;
		}
		double num4 = 0.0;
		for (int i = Math.Max(1, num2); i <= Math.Min(pts.Count - 1, num3); i++)
		{
			double num5 = pts[i].x - pts[i - 1].x;
			double num6 = pts[i].y - pts[i - 1].y;
			if (num5 != 0.0 || num6 != 0.0)
			{
				double val = Math.Abs(NormalizeRad(Math.Atan2(num6, num5) - num));
				num4 = Math.Max(num4, val);
			}
		}
		if (num4 * 180.0 / Math.PI > o.MaxBendDegrees)
		{
			return null;
		}
		double num7 = num;
		if (surface != null)
		{
			double num8 = 0.0 - Math.Sin(num);
			double num9 = Math.Cos(num);
			double textHeight = o.TextHeight;
			if (surface.TrySample(tuple3.Item1 + num8 * textHeight, tuple3.Item2 + num9 * textHeight, out var z) && surface.TrySample(tuple3.Item1 - num8 * textHeight, tuple3.Item2 - num9 * textHeight, out var z2) && z < z2)
			{
				num7 += Math.PI;
			}
		}
		if (o.Orientation == LabelOrientation.TopDownhill)
		{
			num7 += Math.PI;
		}
		num7 = NormalizeRad(num7);
		double num10 = width / 2.0 + clear;
		double num11 = o.TextHeight / 2.0 + clear;
		double num12 = Math.Cos(num7);
		double num13 = Math.Sin(num7);
		(double, double)[] array = new(double, double)[4];
		int num14 = 0;
		(double, double)[] array2 = new(double, double)[4]
		{
			(-1.0, -1.0),
			(1.0, -1.0),
			(1.0, 1.0),
			(-1.0, 1.0)
		};
		for (int j = 0; j < array2.Length; j++)
		{
			(double, double) tuple4 = array2[j];
			double item = tuple4.Item1;
			double item2 = tuple4.Item2;
			double num15 = item * num10;
			double num16 = item2 * num11;
			array[num14++] = (tuple3.Item1 + num15 * num12 - num16 * num13, tuple3.Item2 + num15 * num13 + num16 * num12);
		}
		return new ContourLabel(tuple3.Item1, tuple3.Item2, line.Level, num7 * 180.0 / Math.PI, text, line.Level, li, o.TextHeight, width, array);
	}

	private static double NormalizeRad(double a)
	{
		while (a > Math.PI)
		{
			a -= Math.PI * 2.0;
		}
		while (a <= -Math.PI)
		{
			a += Math.PI * 2.0;
		}
		return a;
	}

	private static IEnumerable<(int, int)> Cells(ContourLabel l, double cell)
	{
		double num = l.Box.Min(((double x, double y) p) => p.x);
		double x1 = l.Box.Max(((double x, double y) p) => p.x);
		double y0 = l.Box.Min(((double x, double y) p) => p.y);
		double y1 = l.Box.Max(((double x, double y) p) => p.y);
		for (int cx = (int)Math.Floor(num / cell); cx <= (int)Math.Floor(x1 / cell); cx++)
		{
			for (int cy = (int)Math.Floor(y0 / cell); cy <= (int)Math.Floor(y1 / cell); cy++)
			{
				yield return (cx, cy);
			}
		}
	}

	private static bool Collides(ContourLabel l, List<ContourLabel> placed, Dictionary<(int, int), List<int>> grid, double cell)
	{
		HashSet<int> hashSet = new HashSet<int>();
		foreach (var item in Cells(l, cell))
		{
			if (!grid.TryGetValue(item, out List<int> value))
			{
				continue;
			}
			foreach (int item2 in value)
			{
				if (hashSet.Add(item2) && Overlap(l.Box, placed[item2].Box))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static void Add(ContourLabel l, List<ContourLabel> placed, Dictionary<(int, int), List<int>> grid, double cell)
	{
		int count = placed.Count;
		placed.Add(l);
		foreach (var item in Cells(l, cell))
		{
			if (!grid.TryGetValue(item, out List<int> value))
			{
				value = (grid[item] = new List<int>());
			}
			value.Add(count);
		}
	}

	public static bool Overlap((double x, double y)[] a, (double x, double y)[] b)
	{
		(double, double)[][] array = new(double, double)[2][] { a, b };
		foreach ((double, double)[] array2 in array)
		{
			for (int j = 0; j < array2.Length; j++)
			{
				(double, double) tuple = array2[j];
				(double, double) tuple2 = array2[(j + 1) % array2.Length];
				double num = 0.0 - (tuple2.Item2 - tuple.Item2);
				double num2 = tuple2.Item1 - tuple.Item1;
				double num3 = double.MaxValue;
				double num4 = double.MinValue;
				double num5 = double.MaxValue;
				double num6 = double.MinValue;
				(double, double)[] array3 = a;
				for (int k = 0; k < array3.Length; k++)
				{
					(double, double) tuple3 = array3[k];
					double val = tuple3.Item1 * num + tuple3.Item2 * num2;
					num3 = Math.Min(num3, val);
					num4 = Math.Max(num4, val);
				}
				array3 = b;
				for (int k = 0; k < array3.Length; k++)
				{
					(double, double) tuple4 = array3[k];
					double val2 = tuple4.Item1 * num + tuple4.Item2 * num2;
					num5 = Math.Min(num5, val2);
					num6 = Math.Max(num6, val2);
				}
				if (num4 < num5 || num6 < num3)
				{
					return false;
				}
			}
		}
		return true;
	}
}
