using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class SectionBuilder
{
	private readonly record struct Pt(double X, double Y, double Z, double D);

	public static SectionResult CutPlane(double[] v, int[] t, (double x, double y) p0, (double x, double y) p1)
	{
		return Cut(v, t, new(double, double)[2] { p0, p1 });
	}

	public static SectionResult Cut(double[] v, int[] t, IReadOnlyList<(double x, double y)> path, TerrainSampler? sampler = null)
	{
		List<(double, double)> list = new List<(double, double)>();
		foreach (var item in path)
		{
			if (!Compat.IsFinite(item.x) || !Compat.IsFinite(item.y))
			{
				throw new TerraException(StyleMessages.E704("a path point is not finite"));
			}
			if (list.Count != 0)
			{
				(double, double) tuple = list[list.Count - 1];
				(double, double) tuple2 = item;
				if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2)
				{
					continue;
				}
			}
			list.Add(item);
		}
		if (list.Count < 2)
		{
			throw new TerraException(StyleMessages.E704("fewer than two distinct points"));
		}
		if (sampler == null)
		{
			sampler = new TerrainSampler(v, t);
		}
		List<List<Pt>> list2 = new List<List<Pt>>();
		double num = 0.0;
		for (int i = 0; i + 1 < list.Count; i++)
		{
			(double, double) p2 = list[i];
			(double, double) p3 = list[i + 1];
			double num2 = Math.Sqrt((p3.Item1 - p2.Item1) * (p3.Item1 - p2.Item1) + (p3.Item2 - p2.Item2) * (p3.Item2 - p2.Item2));
			List<List<Pt>> list3 = CutSegment(v, t, sampler, p2, p3, num2, num);
			double num3 = 1E-07 * Math.Max(1.0, num2);
			for (int j = 0; j < list3.Count; j++)
			{
				List<Pt> list4 = list3[j];
				if (j == 0 && list2.Count > 0)
				{
					List<Pt> list5 = list2[list2.Count - 1];
					if (Math.Abs(list5[list5.Count - 1].D - list4[0].D) <= num3)
					{
						List<Pt> list6 = list2[list2.Count - 1];
						if (Math.Abs(list6[list6.Count - 1].X - list4[0].X) <= 1E-07)
						{
							List<Pt> list7 = list2[list2.Count - 1];
							if (Math.Abs(list7[list7.Count - 1].Y - list4[0].Y) <= 1E-07)
							{
								list2[list2.Count - 1].AddRange(list4.Skip(1));
								continue;
							}
						}
					}
				}
				list2.Add(list4);
			}
			num += num2;
		}
		List<List<ProfilePoint>> list8 = new List<List<ProfilePoint>>();
		List<Polyline> list9 = new List<Polyline>();
		List<(double, double)> list10 = new List<(double, double)>();
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		foreach (List<Pt> item2 in list2)
		{
			list8.Add(item2.Select((Pt p) => new ProfilePoint(p.D, p.Z, p.X, p.Y)).ToList());
			list9.Add(new Polyline(0.0, IsIndex: false, item2.Select((Pt p) => (X: p.X, Y: p.Y, Z: p.Z)).ToList(), Closed: false));
			for (int k = 1; k < item2.Count; k++)
			{
				double num7 = item2[k].Z - item2[k - 1].Z;
				double num8 = item2[k].D - item2[k - 1].D;
				if (num7 > 0.0)
				{
					num4 += num7;
				}
				else
				{
					num5 -= num7;
				}
				num6 += Math.Sqrt(num8 * num8 + num7 * num7);
			}
		}
		double num9 = 0.0;
		foreach (List<ProfilePoint> item3 in list8)
		{
			if (item3[0].Distance - num9 > 1E-09 * Math.Max(1.0, num))
			{
				list10.Add((num9, item3[0].Distance));
			}
			num9 = item3[item3.Count - 1].Distance;
		}
		if (num - num9 > 1E-09 * Math.Max(1.0, num))
		{
			list10.Add((num9, num));
		}
		return new SectionResult
		{
			Path = list,
			PathLength = num,
			Runs = list8,
			Lines = list9,
			Gaps = list10,
			TotalAscent = num4,
			TotalDescent = num5,
			Length3D = num6
		};
	}

	private static List<List<Pt>> CutSegment(double[] v, int[] t, TerrainSampler sampler, (double x, double y) p0, (double x, double y) p1, double len, double offset)
	{
		double[] v2 = v;
		double dx = p1.x - p0.x;
		double dy = p1.y - p0.y;
		double nx = (0.0 - dy) / len;
		double ny = dx / len;
		List<(Pt, Pt)> list = new List<(Pt, Pt)>();
		HashSet<(double, double, double, double, double, double)> hashSet = new HashSet<(double, double, double, double, double, double)>();
		foreach (int item3 in sampler.TrianglesNearSegment(p0.x, p0.y, p1.x, p1.y))
		{
			int[] array = new int[3]
			{
				t[item3],
				t[item3 + 1],
				t[item3 + 2]
			};
			double[] array2 = new double[3]
			{
				Dd(array[0]),
				Dd(array[1]),
				Dd(array[2])
			};
			List<(double, double, double)> list2 = new List<(double, double, double)>(2);
			for (int j = 0; j < 3; j++)
			{
				int num = array[j];
				int val = array[(j + 1) % 3];
				double num2 = array2[j];
				double num3 = array2[(j + 1) % 3];
				if (num2 >= 0.0 != num3 >= 0.0)
				{
					int num4 = Math.Min(num, val);
					int num5 = Math.Max(num, val);
					double num6 = ((num4 == num) ? num2 : num3);
					double num7 = ((num4 == num) ? num3 : num2);
					double num8 = num6 / (num6 - num7);
					list2.Add((v2[3 * num4] + num8 * (v2[3 * num5] - v2[3 * num4]), v2[3 * num4 + 1] + num8 * (v2[3 * num5 + 1] - v2[3 * num4 + 1]), v2[3 * num4 + 2] + num8 * (v2[3 * num5 + 2] - v2[3 * num4 + 2])));
				}
			}
			if (list2.Count != 2)
			{
				for (int k = 0; k < 3; k++)
				{
					if (list2.Count == 2)
					{
						break;
					}
					int num9 = array[k];
					int num10 = array[(k + 1) % 3];
					_ = array[(k + 2) % 3];
					if (array2[k] == 0.0 && array2[(k + 1) % 3] == 0.0 && array2[(k + 2) % 3] > 0.0)
					{
						list2.Clear();
						list2.Add((v2[3 * num9], v2[3 * num9 + 1], v2[3 * num9 + 2]));
						list2.Add((v2[3 * num10], v2[3 * num10 + 1], v2[3 * num10 + 2]));
					}
				}
				if (list2.Count != 2)
				{
					continue;
				}
			}
			(double x, double y, double z) pa = list2[0];
			(double x, double y, double z) pb = list2[1];
			double sa = Along(pa.x, pa.y);
			double sb = Along(pb.x, pb.y);
			if ((sa < 0.0 && sb < 0.0) || (sa > len && sb > len))
			{
				continue;
			}
			(double, double, double) tuple = pa;
			(double, double, double) tuple2 = pb;
			double num11 = sa;
			double num12 = sb;
			if (sb != sa)
			{
				if (sa < 0.0)
				{
					tuple = At(0.0);
					num11 = 0.0;
				}
				else if (sa > len)
				{
					tuple = At(len);
					num11 = len;
				}
				if (sb < 0.0)
				{
					tuple2 = At(0.0);
					num12 = 0.0;
				}
				else if (sb > len)
				{
					tuple2 = At(len);
					num12 = len;
				}
			}
			if (num11 > num12)
			{
				(double, double, double) tuple3 = tuple2;
				tuple2 = tuple;
				tuple = tuple3;
				double num13 = num12;
				num12 = num11;
				num11 = num13;
			}
			if (!(num12 - num11 <= 0.0) && hashSet.Add((tuple.Item1, tuple.Item2, tuple.Item3, tuple2.Item1, tuple2.Item2, tuple2.Item3)))
			{
				list.Add((new Pt(tuple.Item1, tuple.Item2, tuple.Item3, offset + num11), new Pt(tuple2.Item1, tuple2.Item2, tuple2.Item3, offset + num12)));
			}
			(double x, double y, double z) At(double target)
			{
				double num15 = (target - sa) / (sb - sa);
				return (x: pa.x + num15 * (pb.x - pa.x), y: pa.y + num15 * (pb.y - pa.y), z: pa.z + num15 * (pb.z - pa.z));
			}
		}
		list.Sort(delegate((Pt a, Pt b) p, (Pt a, Pt b) q)
		{
			int num16 = p.a.D.CompareTo(q.a.D);
			return (num16 == 0) ? p.b.D.CompareTo(q.b.D) : num16;
		});
		List<List<Pt>> list3 = new List<List<Pt>>();
		double num14 = 1E-09 * Math.Max(1.0, len);
		foreach (var (item, item2) in list)
		{
			if (list3.Count > 0)
			{
				List<Pt> list4 = list3[list3.Count - 1];
				Pt pt = list4[list4.Count - 1];
				if (item2.D <= pt.D + num14)
				{
					continue;
				}
				if (item.D <= pt.D + num14)
				{
					list4.Add(item2);
					continue;
				}
			}
			list3.Add(new List<Pt> { item, item2 });
		}
		return list3;
		double Along(double x, double y)
		{
			return ((x - p0.x) * dx + (y - p0.y) * dy) / len;
		}
		double Dd(int i)
		{
			return (v2[3 * i] - p0.x) * nx + (v2[3 * i + 1] - p0.y) * ny;
		}
	}
}
