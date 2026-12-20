using System;
using System.Collections.Generic;

namespace Terra.Core;

public static class AoiOverlap
{
	public static double Area(Aoi aoi, double x0, double y0, double x1, double y1)
	{
		if (aoi.XMax <= x0 || aoi.XMin >= x1 || aoi.YMax <= y0 || aoi.YMin >= y1)
		{
			return 0.0;
		}
		switch (aoi.Shape)
		{
		case AoiShape.Rectangle:
			return Math.Max(0.0, Math.Min(aoi.XMax, x1) - Math.Max(aoi.XMin, x0)) * Math.Max(0.0, Math.Min(aoi.YMax, y1) - Math.Max(aoi.YMin, y0));
		case AoiShape.Circle:
		{
			double[] array = new double[1440];
			for (int i = 0; i < 720; i++)
			{
				double num = Math.PI * 2.0 * (double)i / 720.0;
				array[2 * i] = aoi.CenterX + aoi.Radius * Math.Cos(num);
				array[2 * i + 1] = aoi.CenterY + aoi.Radius * Math.Sin(num);
			}
			return Clip(array, x0, y0, x1, y1);
		}
		default:
			return Clip(aoi.PolygonXY, x0, y0, x1, y1);
		}
	}

	public static double Area(Aoi aoi)
	{
		return Area(aoi, aoi.XMin - 1.0, aoi.YMin - 1.0, aoi.XMax + 1.0, aoi.YMax + 1.0);
	}

	private static double Clip(double[] xy, double x0, double y0, double x1, double y1)
	{
		List<(double, double)> list = new List<(double, double)>();
		for (int i = 0; i < xy.Length; i += 2)
		{
			list.Add((xy[i], xy[i + 1]));
		}
		int plane;
		for (plane = 0; plane < 4; plane++)
		{
			if (list.Count <= 0)
			{
				break;
			}
			List<(double, double)> list2 = new List<(double, double)>();
			for (int j = 0; j < list.Count; j++)
			{
				(double, double) item = list[j];
				(double, double) tuple = list[(j + 1) % list.Count];
				double num = D(item.Item1, item.Item2);
				double num2 = D(tuple.Item1, tuple.Item2);
				if (num >= 0.0)
				{
					list2.Add(item);
				}
				if (num >= 0.0 != num2 >= 0.0)
				{
					double num3 = num / (num - num2);
					list2.Add((item.Item1 + num3 * (tuple.Item1 - item.Item1), item.Item2 + num3 * (tuple.Item2 - item.Item2)));
				}
			}
			list = list2;
		}
		double num4 = 0.0;
		double num5 = x0;
		double num6 = y0;
		int num7 = 0;
		int index = list.Count - 1;
		while (num7 < list.Count)
		{
			num4 += (list[index].Item1 - num5) * (list[num7].Item2 - num6) - (list[num7].Item1 - num5) * (list[index].Item2 - num6);
			index = num7++;
		}
		return Math.Abs(num4) / 2.0;
		double D(double x, double y)
		{
			return plane switch
			{
				0 => x - x0, 
				1 => x1 - x, 
				2 => y - y0, 
				_ => y1 - y, 
			};
		}
	}
}
