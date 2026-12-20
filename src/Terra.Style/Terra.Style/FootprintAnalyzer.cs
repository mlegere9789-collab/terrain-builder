using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public static class FootprintAnalyzer
{
	public static FootprintReport Analyze(FootprintPolygon fp, double[] v, int[] t, TerrainSampler? sampler = null)
	{
		if (sampler == null)
		{
			sampler = new TerrainSampler(v, t);
		}
		List<CornerElevation> list = new List<CornerElevation>();
		List<Msg> msgs = new List<Msg>();
		for (int i = 0; i < fp.Outer.Length; i++)
		{
			double z;
			bool flag = sampler.TrySample(fp.Outer[i].x, fp.Outer[i].y, out z);
			list.Add(new CornerElevation(i, fp.Outer[i].x, fp.Outer[i].y, flag ? z : double.NaN, flag));
		}
		List<(double, double, double)> list2 = new List<(double, double, double)>();
		double x = fp.Outer.Min(((double x, double y) p) => p.x);
		double x2 = fp.Outer.Max(((double x, double y) p) => p.x);
		double y = fp.Outer.Min(((double x, double y) p) => p.y);
		double y2 = fp.Outer.Max(((double x, double y) p) => p.y);
		HashSet<int> hashSet = new HashSet<int>();
		double num = 0.0;
		double num2 = 0.0;
		foreach (int item in sampler.TrianglesInBox(x, y, x2, y2))
		{
			int[] array = new int[3]
			{
				t[item],
				t[item + 1],
				t[item + 2]
			};
			int[] array2 = array;
			foreach (int num3 in array2)
			{
				if (hashSet.Add(num3) && fp.Contains(v[3 * num3], v[3 * num3 + 1]))
				{
					list2.Add((v[3 * num3], v[3 * num3 + 1], v[3 * num3 + 2]));
				}
			}
			double x3 = (v[3 * array[0]] + v[3 * array[1]] + v[3 * array[2]]) / 3.0;
			double y3 = (v[3 * array[0] + 1] + v[3 * array[1] + 1] + v[3 * array[2] + 1]) / 3.0;
			if (fp.Contains(x3, y3))
			{
				double num4 = v[3 * array[1]] - v[3 * array[0]];
				double num5 = v[3 * array[1] + 1] - v[3 * array[0] + 1];
				double num6 = v[3 * array[1] + 2] - v[3 * array[0] + 2];
				double num7 = v[3 * array[2]] - v[3 * array[0]];
				double num8 = v[3 * array[2] + 1] - v[3 * array[0] + 1];
				double num9 = v[3 * array[2] + 2] - v[3 * array[0] + 2];
				double num10 = num5 * num9 - num6 * num8;
				double num11 = num6 * num7 - num4 * num9;
				double num12 = num4 * num8 - num5 * num7;
				double num13 = Math.Sqrt(num10 * num10 + num11 * num11 + num12 * num12);
				num += Math.Acos(Compat.Clamp(num12 / num13, -1.0, 1.0)) * (num12 / 2.0);
				num2 += num12 / 2.0;
			}
		}
		list2.Sort(((double x, double y, double z) a, (double x, double y, double z) b) => (a.x == b.x) ? ((a.y == b.y) ? a.z.CompareTo(b.z) : a.y.CompareTo(b.y)) : a.x.CompareTo(b.x));
		double num14 = double.MaxValue;
		double num15 = double.MinValue;
		foreach (var item2 in list2)
		{
			num14 = Math.Min(num14, item2.Item3);
			num15 = Math.Max(num15, item2.Item3);
		}
		foreach ((double, double)[] item3 in new(double, double)[1][] { fp.Outer }.Concat<(double, double)[]>(fp.Holes))
		{
			List<(double, double)> list3 = item3.ToList();
			list3.Add(item3[0]);
			try
			{
				foreach (ProfilePoint item4 in SectionBuilder.Cut(v, t, list3, sampler).Profile)
				{
					num14 = Math.Min(num14, item4.Z);
					num15 = Math.Max(num15, item4.Z);
				}
			}
			catch (TerraException)
			{
			}
		}
		foreach (CornerElevation item5 in list.Where((CornerElevation c) => c.OnTerrain))
		{
			num14 = Math.Min(num14, item5.Z);
			num15 = Math.Max(num15, item5.Z);
		}
		List<(double, double, double)> ground = WithCorners(list2, list);
		FootprintReport footprintReport = Build(fp, list, list2, ground, (num14 <= num15) ? num14 : double.NaN, (num14 <= num15) ? num15 : double.NaN, msgs);
		return new FootprintReport
		{
			Name = footprintReport.Name,
			AreaM2 = footprintReport.AreaM2,
			Corners = footprintReport.Corners,
			GroundPoints = footprintReport.GroundPoints,
			MinZ = footprintReport.MinZ,
			MaxZ = footprintReport.MaxZ,
			MeanZ = footprintReport.MeanZ,
			Plane = footprintReport.Plane,
			FullyOnTerrain = footprintReport.FullyOnTerrain,
			Messages = footprintReport.Messages,
			MeanSurfaceSlopeDeg = ((num2 > 0.0) ? (num / num2 * 180.0 / Math.PI) : double.NaN)
		};
	}

	public static FootprintReport Analyze(FootprintPolygon fp, IEnumerable<(double x, double y, double z)> groundPoints, TerrainSampler? surface = null)
	{
		FootprintPolygon fp2 = fp;
		List<(double, double, double)> list = (from p in groundPoints
			where Compat.IsFinite(p.z) && fp2.Contains(p.x, p.y)
			orderby p.x, p.y, p.z
			select p).ToList();
		List<CornerElevation> list2 = new List<CornerElevation>();
		List<(double, double, double)> list3 = list.ToList();
		GroundPlane groundPlane = Fit(list);
		for (int i = 0; i < fp2.Outer.Length; i++)
		{
			(double, double) tuple = fp2.Outer[i];
			if (surface != null && surface.TrySample(tuple.Item1, tuple.Item2, out var z))
			{
				list2.Add(new CornerElevation(i, tuple.Item1, tuple.Item2, z, OnTerrain: true));
			}
			else if (groundPlane != null)
			{
				list2.Add(new CornerElevation(i, tuple.Item1, tuple.Item2, groundPlane.ZAt(tuple.Item1, tuple.Item2), OnTerrain: true));
			}
			else
			{
				list2.Add(new CornerElevation(i, tuple.Item1, tuple.Item2, double.NaN, OnTerrain: false));
			}
		}
		double num = ((list.Count > 0) ? list.Min<(double, double, double)>(((double x, double y, double z) p) => p.z) : double.NaN);
		double num2 = ((list.Count > 0) ? list.Max<(double, double, double)>(((double x, double y, double z) p) => p.z) : double.NaN);
		foreach (CornerElevation item in list2.Where((CornerElevation c) => c.OnTerrain))
		{
			num = (double.IsNaN(num) ? item.Z : Math.Min(num, item.Z));
			num2 = (double.IsNaN(num2) ? item.Z : Math.Max(num2, item.Z));
		}
		return Build(fp2, list2, list, (List<(double x, double y, double z)>)((surface != null) ? ((IList)WithCorners(list3, list2)) : ((IList)list3)), num, num2, new List<Msg>());
	}

	private static List<(double x, double y, double z)> WithCorners(List<(double x, double y, double z)> points, List<CornerElevation> corners)
	{
		HashSet<(double, double)> hashSet = new HashSet<(double, double)>(points.Select(((double x, double y, double z) p) => (x: p.x, y: p.y)));
		List<(double, double, double)> list = points.ToList();
		foreach (CornerElevation corner in corners)
		{
			if (corner.OnTerrain && hashSet.Add((corner.X, corner.Y)))
			{
				list.Add((corner.X, corner.Y, corner.Z));
			}
		}
		return list;
	}

	private static FootprintReport Build(FootprintPolygon fp, List<CornerElevation> corners, List<(double x, double y, double z)> nodes, List<(double x, double y, double z)> ground, double mn, double mx, List<Msg> msgs)
	{
		GroundPlane groundPlane = Fit(ground);
		if (groundPlane == null)
		{
			msgs.Add(new Msg("W702", Severity.Warn, "Too few ground points under the footprint to fit a slope.", $"{ground.Count} points", "Use a finer surface or check the footprint position."));
		}
		if (corners.Any((CornerElevation c) => !c.OnTerrain))
		{
			msgs.Add(new Msg("W703", Severity.Warn, "Part of the footprint is outside the terrain data.", fp.Name, "Extend the area of interest."));
		}
		return new FootprintReport
		{
			Name = fp.Name,
			AreaM2 = fp.Area,
			Corners = corners,
			GroundPoints = ground.Count,
			MinZ = mn,
			MaxZ = mx,
			MeanZ = ((nodes.Count > 0) ? (nodes.Sum(((double x, double y, double z) p) => p.z) / (double)nodes.Count) : double.NaN),
			Plane = groundPlane,
			FullyOnTerrain = corners.All((CornerElevation c) => c.OnTerrain),
			Messages = msgs
		};
	}

	public static GroundPlane? Fit(IReadOnlyList<(double x, double y, double z)> pts)
	{
		int count = pts.Count;
		if (count < 3)
		{
			return null;
		}
		double num = pts.Sum(((double x, double y, double z) p) => p.x) / (double)count;
		double num2 = pts.Sum(((double x, double y, double z) p) => p.y) / (double)count;
		double num3 = pts.Sum(((double x, double y, double z) p) => p.z) / (double)count;
		double num4 = 0.0;
		double num5 = 0.0;
		double num6 = 0.0;
		double num7 = 0.0;
		double num8 = 0.0;
		foreach (var pt in pts)
		{
			double num9 = pt.x - num;
			double num10 = pt.y - num2;
			double num11 = pt.z - num3;
			num4 += num9 * num9;
			num5 += num9 * num10;
			num6 += num10 * num10;
			num7 += num9 * num11;
			num8 += num10 * num11;
		}
		double num12 = num4 * num6 - num5 * num5;
		if (!(num12 > 1E-12 * Math.Max(1.0, num4 * num6)))
		{
			return null;
		}
		double num13 = (num7 * num6 - num8 * num5) / num12;
		double num14 = (num8 * num4 - num7 * num5) / num12;
		double num15 = 0.0;
		foreach (var pt2 in pts)
		{
			double num16 = pt2.z - (num3 + num13 * (pt2.x - num) + num14 * (pt2.y - num2));
			num15 += num16 * num16;
		}
		double slopeDeg = Math.Atan(Math.Sqrt(num13 * num13 + num14 * num14)) * 180.0 / Math.PI;
		double aspectDeg = ((num13 == 0.0 && num14 == 0.0) ? double.NaN : ((Math.Atan2(0.0 - num13, 0.0 - num14) * 180.0 / Math.PI % 360.0 + 360.0) % 360.0));
		return new GroundPlane(num, num2, num3, num13, num14, slopeDeg, aspectDeg, Math.Sqrt(num15 / (double)count), count);
	}
}
