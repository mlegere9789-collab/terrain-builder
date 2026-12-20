using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Style;
using Terra.Surface;

namespace Terra.Pipeline;

public static class Buffering
{
	public static Aoi Grow(Aoi a, double meters)
	{
		if (meters <= 0.0)
		{
			return a;
		}
		if (a.Shape != AoiShape.Circle)
		{
			return Aoi.Rect(a.XMin - meters, a.YMin - meters, a.XMax + meters, a.YMax + meters, a.Name + "+buffer");
		}
		return Aoi.Circle(a.CenterX, a.CenterY, a.Radius + meters, a.Name + "+buffer");
	}

	public static int[] BufferedColors(IElevationSource src, Aoi aoi, SurfaceOptions so, SurfaceResult top, Func<SurfaceResult, int[]> colorize, double bufferM, out SurfaceResult bufTop)
	{
		SurfaceOptions opt = new SurfaceOptions
		{
			Mode = SurfaceMode.ExactGrid,
			Diagonal = so.Diagonal,
			MaxError = 0.0,
			FaceBudget = long.MaxValue,
			Nodata = so.Nodata,
			FillConstant = so.FillConstant,
			MaxFillDistance = so.MaxFillDistance
		};
		bufTop = ExactGrid.Build(src, Grow(aoi, bufferM), opt);
		int[] array = colorize(bufTop);
		int[] array2 = (int[])colorize(top).Clone();
		GridWindow window = top.Window;
		for (int i = window.Row0; i < window.Row1; i++)
		{
			for (int j = window.Col0; j < window.Col1; j++)
			{
				int num = top.NodeToVertex.Get(j, i);
				int num2 = bufTop.NodeToVertex.Get(j, i);
				if (num >= 0 && num2 >= 0)
				{
					array2[num] = array[num2];
				}
			}
		}
		return array2;
	}

	public static List<Polyline> Clip(IEnumerable<Polyline> lines, Aoi aoi)
	{
		Aoi aoi2 = aoi;
		List<Polyline> res = new List<Polyline>();
		Polyline pl;
		List<(double x, double y, double z)> cur;
		foreach (Polyline line in lines)
		{
			pl = line;
			List<(double, double, double)> points = pl.Points;
			if (points.Count == 0)
			{
				continue;
			}
			if (points.All<(double, double, double)>(((double x, double y, double z) p) => aoi2.Contains(p.x, p.y)))
			{
				res.Add(pl);
				continue;
			}
			cur = new List<(double, double, double)>();
			int num = (pl.Closed ? points.Count : (points.Count - 1));
			for (int i = 0; i < num; i++)
			{
				(double, double, double) a = points[i];
				(double, double, double) b = points[(i + 1) % points.Count];
				double t3;
				(double, double, double) item2;
				if (aoi2.Shape == AoiShape.Rectangle)
				{
					if (!SlabClip(a, b, aoi2, out var t2, out t3))
					{
						Flush();
						continue;
					}
					(double, double, double) item = Lerp(a, b, t2);
					item2 = Lerp(a, b, t3);
					if (t2 > 0.0 || cur.Count == 0)
					{
						Flush();
						cur.Add(item);
					}
					else if (cur.Count > 0)
					{
						List<(double x, double y, double z)> list = cur;
						if (list[list.Count - 1].x == item.Item1)
						{
							List<(double x, double y, double z)> list2 = cur;
							if (list2[list2.Count - 1].y == item.Item2)
							{
								goto IL_01bd;
							}
						}
						cur.Add(item);
					}
					goto IL_01bd;
				}
				List<double> list3 = new List<double> { 0.0, 1.0 };
				list3.AddRange(Crossings(a, b, aoi2));
				list3 = (from t in list3.Where((double t) => t >= 0.0 && t <= 1.0).Distinct()
					orderby t
					select t).ToList();
				for (int j = 0; j + 1 < list3.Count; j++)
				{
					double num2 = list3[j];
					double num3 = list3[j + 1];
					(double, double, double) tuple = Lerp(a, b, (num2 + num3) / 2.0);
					if (!aoi2.Contains(tuple.Item1, tuple.Item2))
					{
						Flush();
						continue;
					}
					(double, double, double) item3 = Lerp(a, b, num2);
					(double, double, double) item4 = Lerp(a, b, num3);
					if (cur.Count != 0)
					{
						List<(double x, double y, double z)> list4 = cur;
						if (list4[list4.Count - 1].x == item3.Item1)
						{
							List<(double x, double y, double z)> list5 = cur;
							if (list5[list5.Count - 1].y == item3.Item2)
							{
								goto IL_035e;
							}
						}
					}
					Flush();
					cur.Add(item3);
					goto IL_035e;
					IL_035e:
					cur.Add(item4);
				}
				if (!aoi2.Contains(b.Item1, b.Item2))
				{
					Flush();
				}
				continue;
				IL_01bd:
				cur.Add(item2);
				if (t3 < 1.0)
				{
					Flush();
				}
			}
			Flush();
		}
		return res;
		void Flush()
		{
			if (cur.Count >= 2)
			{
				res.Add(new Polyline(pl.Level, pl.IsIndex, cur, Closed: false));
			}
			cur = new List<(double, double, double)>();
		}
	}

	private static (double x, double y, double z) Lerp((double x, double y, double z) a, (double x, double y, double z) b, double t)
	{
		if (t != 0.0)
		{
			if (t != 1.0)
			{
				return (x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t, z: a.z + (b.z - a.z) * t);
			}
			return b;
		}
		return a;
	}

	private static bool SlabClip((double x, double y, double z) a, (double x, double y, double z) b, Aoi r, out double t0, out double t1)
	{
		double lo2 = 0.0;
		double hi2 = 1.0;
		bool result = Slab(a.x, b.x - a.x, r.XMin, r.XMax, ref lo2, ref hi2) && Slab(a.y, b.y - a.y, r.YMin, r.YMax, ref lo2, ref hi2) && lo2 <= hi2;
		t0 = lo2;
		t1 = hi2;
		return result;
		static bool Slab(double p, double d, double min, double max, ref double lo, ref double hi)
		{
			if (d == 0.0)
			{
				if (p >= min)
				{
					return p <= max;
				}
				return false;
			}
			double num = (min - p) / d;
			double num2 = (max - p) / d;
			if (num > num2)
			{
				double num3 = num2;
				num2 = num;
				num = num3;
			}
			lo = Math.Max(lo, num);
			hi = Math.Min(hi, num2);
			return lo <= hi;
		}
	}

	private static IEnumerable<double> Crossings((double x, double y, double z) a, (double x, double y, double z) b, Aoi aoi)
	{
		double dx = b.x - a.x;
		double dy = b.y - a.y;
		if (aoi.Shape == AoiShape.Circle)
		{
			double num = a.x - aoi.CenterX;
			double num2 = a.y - aoi.CenterY;
			double A = dx * dx + dy * dy;
			double B = 2.0 * (num * dx + num2 * dy);
			double num3 = num * num + num2 * num2 - aoi.Radius * aoi.Radius;
			double num4 = B * B - 4.0 * A * num3;
			if (A > 0.0 && num4 >= 0.0)
			{
				double sq = Math.Sqrt(num4);
				yield return (0.0 - B - sq) / (2.0 * A);
				yield return (0.0 - B + sq) / (2.0 * A);
			}
			yield break;
		}
		double[] p = aoi.PolygonXY;
		int j = p.Length / 2;
		int i = 0;
		int num5 = j - 1;
		while (i < j)
		{
			double num6 = p[2 * i] - p[2 * num5];
			double num7 = p[2 * i + 1] - p[2 * num5 + 1];
			double num8 = dx * num7 - dy * num6;
			if (num8 != 0.0)
			{
				double num9 = ((p[2 * num5] - a.x) * num7 - (p[2 * num5 + 1] - a.y) * num6) / num8;
				double num10 = ((p[2 * num5] - a.x) * dy - (p[2 * num5 + 1] - a.y) * dx) / num8;
				if (num10 >= 0.0 && num10 <= 1.0)
				{
					yield return num9;
				}
			}
			num5 = i++;
		}
	}
}
