using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class AoiFactory
{
	public static bool IsSimple(double[] xy)
	{
		int num = xy.Length / 2;
		if (num < 3)
		{
			return false;
		}
		for (int i = 0; i < num; i++)
		{
			int num2 = (i + 1) % num;
			for (int j = i + 1; j < num; j++)
			{
				int num3 = (j + 1) % num;
				if (j != num2 && num3 != i && SegmentsIntersect(xy[2 * i], xy[2 * i + 1], xy[2 * num2], xy[2 * num2 + 1], xy[2 * j], xy[2 * j + 1], xy[2 * num3], xy[2 * num3 + 1]))
				{
					return false;
				}
			}
		}
		return true;
	}

	private static double Orient(double ax, double ay, double bx, double by, double cx, double cy)
	{
		return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
	}

	private static bool OnSeg(double ax, double ay, double bx, double by, double px, double py)
	{
		if (Math.Min(ax, bx) <= px && px <= Math.Max(ax, bx) && Math.Min(ay, by) <= py)
		{
			return py <= Math.Max(ay, by);
		}
		return false;
	}

	private static bool SegmentsIntersect(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
	{
		double num = Orient(ax, ay, bx, by, cx, cy);
		double num2 = Orient(ax, ay, bx, by, dx, dy);
		double num3 = Orient(cx, cy, dx, dy, ax, ay);
		double num4 = Orient(cx, cy, dx, dy, bx, by);
		if (((num > 0.0 && num2 < 0.0) || (num < 0.0 && num2 > 0.0)) && ((num3 > 0.0 && num4 < 0.0) || (num3 < 0.0 && num4 > 0.0)))
		{
			return true;
		}
		if (num == 0.0 && OnSeg(ax, ay, bx, by, cx, cy))
		{
			return true;
		}
		if (num2 == 0.0 && OnSeg(ax, ay, bx, by, dx, dy))
		{
			return true;
		}
		if (num3 == 0.0 && OnSeg(cx, cy, dx, dy, ax, ay))
		{
			return true;
		}
		if (num4 == 0.0 && OnSeg(cx, cy, dx, dy, bx, by))
		{
			return true;
		}
		return false;
	}

	public static double SignedArea(double[] xy)
	{
		double num = 0.0;
		int num2 = xy.Length / 2;
		int num3 = 0;
		int num4 = num2 - 1;
		while (num3 < num2)
		{
			num += xy[2 * num4] * xy[2 * num3 + 1] - xy[2 * num3] * xy[2 * num4 + 1];
			num4 = num3++;
		}
		return num / 2.0;
	}

	public static Aoi Regular(double cx, double cy, double r, int n, double rotationDeg = 0.0, string name = "AOI")
	{
		if (!Compat.IsFinite(cx) || !Compat.IsFinite(cy) || !(r > 0.0) || !Compat.IsFinite(r) || n < 3 || n > 1000)
		{
			throw new TerraException(new Msg("E131", Severity.Block, "The outline does not enclose an area.", $"regular polygon with {n} sides and radius {r}", "Pick a closed curve with at least three corners."));
		}
		double[] array = new double[2 * n];
		for (int i = 0; i < n; i++)
		{
			double num = (rotationDeg - 360.0 * (double)i / (double)n) * Math.PI / 180.0;
			array[2 * i] = cx + r * Math.Sin(num);
			array[2 * i + 1] = cy + r * Math.Cos(num);
		}
		return Aoi.Polygon(array, name);
	}

	public static Aoi FromRing(double[] xy, string name = "AOI")
	{
		List<double> list = new List<double>(xy);
		int num = list.Count / 2;
		if (num >= 2 && list[0] == list[2 * num - 2] && list[1] == list[2 * num - 1])
		{
			list.RemoveRange(2 * num - 2, 2);
			num--;
		}
		for (int num2 = num - 1; num2 > 0; num2--)
		{
			if (list[2 * num2] == list[2 * num2 - 2] && list[2 * num2 + 1] == list[2 * num2 - 1])
			{
				list.RemoveRange(2 * num2, 2);
				num--;
			}
		}
		double[] array = list.ToArray();
		if (num < 3 || Math.Abs(SignedArea(array)) < 1E-09)
		{
			throw new TerraException(new Msg("E131", Severity.Block, "The outline does not enclose an area.", $"{num} distinct points", "Pick a closed curve with at least three corners."));
		}
		if (!IsSimple(array))
		{
			throw new TerraException(new Msg("E132", Severity.Block, "The outline crosses itself.", "", "Pick a closed curve that does not cross or touch itself."));
		}
		if (num == 4)
		{
			double num3 = array.Where((double _, int i) => i % 2 == 0).Min();
			double num4 = array.Where((double _, int i) => i % 2 == 0).Max();
			double num5 = array.Where((double _, int i) => i % 2 == 1).Min();
			double num6 = array.Where((double _, int i) => i % 2 == 1).Max();
			bool flag = true;
			for (int j = 0; j < 4; j++)
			{
				flag &= (array[2 * j] == num3 || array[2 * j] == num4) && (array[2 * j + 1] == num5 || array[2 * j + 1] == num6);
			}
			if (flag && Math.Abs(Math.Abs(SignedArea(array)) - (num4 - num3) * (num6 - num5)) < 1E-09 * Math.Max(1.0, (num4 - num3) * (num6 - num5)))
			{
				return Aoi.Rect(num3, num5, num4, num6, name);
			}
		}
		return Aoi.Polygon(array, name);
	}
}
