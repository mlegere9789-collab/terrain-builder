using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Style;

public static class DerivedGeometry
{
	public static List<Polyline> Contours(double[] v, int[] t, double interval, int indexEvery = 5, double? start = null)
	{
		return ContourBuilder.Extract(v, t, interval, indexEvery, start);
	}

	public static (List<Polyline> lines, List<(double dist, double z)> profile) Section(double[] v, int[] t, (double x, double y) p0, (double x, double y) p1)
	{
		double[] v2 = v;
		double dx = p1.x - p0.x;
		double dy = p1.y - p0.y;
		double len = Math.Sqrt(dx * dx + dy * dy);
		if (len == 0.0)
		{
			throw new ArgumentException("zero-length section");
		}
		double nx = (0.0 - dy) / len;
		double ny = dx / len;
		List<((double, double, double), (double, double, double))> list = new List<((double, double, double), (double, double, double))>();
		List<(double x, double y, double z)> pts;
		for (int j = 0; j < t.Length; j += 3)
		{
			int num = t[j];
			int num2 = t[j + 1];
			int num3 = t[j + 2];
			if (!((v2[3 * num2] - v2[3 * num]) * (v2[3 * num3 + 1] - v2[3 * num + 1]) - (v2[3 * num2 + 1] - v2[3 * num + 1]) * (v2[3 * num3] - v2[3 * num]) <= 0.0))
			{
				pts = new List<(double, double, double)>(2);
				Cross(num, num2);
				Cross(num2, num3);
				Cross(num3, num);
				if (pts.Count == 2)
				{
					list.Add((pts[0], pts[1]));
				}
			}
		}
		List<((double, double, double), (double, double, double))> list2 = new List<((double, double, double), (double, double, double))>();
		foreach (var item4 in list)
		{
			(double x, double y, double z) pa = item4.Item1;
			(double x, double y, double z) pb = item4.Item2;
			double sa = Along(pa);
			double sb = Along(pb);
			if ((sa < 0.0 && sb < 0.0) || (sa > len && sb > len))
			{
				continue;
			}
			(double, double, double) item = pa;
			(double, double, double) item2 = pb;
			if (sb != sa)
			{
				if (sa < 0.0)
				{
					item = At(0.0);
				}
				else if (sa > len)
				{
					item = At(len);
				}
				if (sb < 0.0)
				{
					item2 = At(0.0);
				}
				else if (sb > len)
				{
					item2 = At(len);
				}
			}
			if (!(Math.Abs(item.Item1 - item2.Item1) < 1E-12) || !(Math.Abs(item.Item2 - item2.Item2) < 1E-12) || !(Math.Abs(item.Item3 - item2.Item3) < 1E-12))
			{
				list2.Add((item, item2));
			}
			(double, double, double) At(double target)
			{
				double num4 = (target - sa) / (sb - sa);
				return (pa.x + num4 * (pb.x - pa.x), pa.y + num4 * (pb.y - pa.y), pa.z + num4 * (pb.z - pa.z));
			}
		}
		List<(double, double)> item3 = (from p in list2.SelectMany<((double x, double y, double z), (double x, double y, double z)), (double x, double y, double z)>((((double x, double y, double z) a, (double x, double y, double z) b) s) => new(double x, double y, double z)[2] { s.a, s.b }).OrderBy(Along).ToList()
			select (Along(p), z: p.z)).ToList();
		return (lines: list2.Select<((double, double, double), (double, double, double)), Polyline>((((double x, double y, double z) a, (double x, double y, double z) b) s) => new Polyline(0.0, IsIndex: false, new List<(double, double, double)> { s.a, s.b }, Closed: false)).ToList(), profile: item3);
		double Along((double x, double y, double z) p)
		{
			return ((p.x - p0.x) * dx + (p.y - p0.y) * dy) / len;
		}
		void Cross(int p, int q)
		{
			double num5 = D(p);
			double num6 = D(q);
			if (num5 >= 0.0 != num6 >= 0.0)
			{
				double num7 = num5 / (num5 - num6);
				pts.Add((v2[3 * p] + num7 * (v2[3 * q] - v2[3 * p]), v2[3 * p + 1] + num7 * (v2[3 * q + 1] - v2[3 * p + 1]), v2[3 * p + 2] + num7 * (v2[3 * q + 2] - v2[3 * p + 2])));
			}
		}
		double D(int i)
		{
			return (v2[3 * i] - p0.x) * nx + (v2[3 * i + 1] - p0.y) * ny;
		}
	}
}
