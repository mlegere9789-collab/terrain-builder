using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class ContourBuilder
{
	public static ContourSet Build(double[] v, int[] t, double interval, int indexEvery, ContourOptions? opt = null)
	{
		ContourOptions opt2 = opt;
		if (opt2 == null)
		{
			opt2 = new ContourOptions();
		}
		List<Polyline> list = Extract(v, t, interval, indexEvery, opt2.Start);
		double num = double.MaxValue;
		for (int i = 2; i < v.Length; i += 3)
		{
			if (Compat.IsFinite(v[i]))
			{
				num = Math.Min(num, v[i]);
			}
		}
		double start = opt2.Start ?? ((num == double.MaxValue) ? 0.0 : (Math.Ceiling(num / interval) * interval));
		if (opt2.Smoothing != 0)
		{
			list = list.Select((Polyline l) => Smooth(l, opt2.Smoothing, opt2.SmoothingMethod)).ToList();
		}
		return new ContourSet(list, interval, start, indexEvery, opt2.Smoothing, opt2.SmoothingMethod);
	}

	private static long VKey(int vertex)
	{
		return 0x4000000000000000L | (long)(uint)vertex;
	}

	private static long EKey(int a, int b)
	{
		return ((long)Math.Min(a, b) << 31) | (uint)Math.Max(a, b);
	}

	public static List<Polyline> Extract(double[] v, int[] t, double interval, int indexEvery = 5, double? start = null)
	{
		double[] v2 = v;
		if (!(interval > 0.0) || double.IsInfinity(interval))
		{
			throw new ArgumentOutOfRangeException("interval", "interval must be a positive finite number");
		}
		double num = double.MaxValue;
		double num2 = double.MinValue;
		for (int i = 2; i < v2.Length; i += 3)
		{
			if (Compat.IsFinite(v2[i]))
			{
				num = Math.Min(num, v2[i]);
				num2 = Math.Max(num2, v2[i]);
			}
		}
		List<Polyline> list = new List<Polyline>();
		if (num > num2)
		{
			return list;
		}
		double s0 = start ?? (Math.Ceiling(num / interval) * interval);
		double num3 = Math.Floor((num - s0) / interval) + 1.0;
		double num4 = Math.Floor((num2 - s0) / interval);
		if (num4 < num3)
		{
			return list;
		}
		if (num4 - num3 + 1.0 > 1000000.0)
		{
			throw new TerraException(new Msg("E601", Severity.Block, System.FormattableString.Invariant($"{num4 - num3 + 1.0:N0} contour levels would be created."), System.FormattableString.Invariant($"relief {num2 - num:G6} m, interval {interval:G6} m"), "Use a larger contour interval."));
		}
		long num5 = (long)num3;
		long num6 = (long)num4;
		Dictionary<long, List<int>> dictionary = new Dictionary<long, List<int>>();
		Cancel.Poll();
		for (int j = 0; j < t.Length; j += 3)
		{
			if ((j & 0xFFFF) == 0)
			{
				Cancel.Poll();
			}
			int num7 = t[j];
			int num8 = t[j + 1];
			int num9 = t[j + 2];
			double num10 = v2[3 * num7 + 2];
			double num11 = v2[3 * num8 + 2];
			double num12 = v2[3 * num9 + 2];
			if (!Compat.IsFinite(num10) || !Compat.IsFinite(num11) || !Compat.IsFinite(num12) || (v2[3 * num8] - v2[3 * num7]) * (v2[3 * num9 + 1] - v2[3 * num7 + 1]) - (v2[3 * num8 + 1] - v2[3 * num7 + 1]) * (v2[3 * num9] - v2[3 * num7]) <= 0.0)
			{
				continue;
			}
			double num13 = Math.Min(num10, Math.Min(num11, num12));
			double num14 = Math.Max(num10, Math.Max(num11, num12));
			if (num13 == num14)
			{
				continue;
			}
			long num15 = (long)Math.Floor((num13 - s0) / interval) + 1;
			long num16 = (long)Math.Floor((num14 - s0) / interval);
			while (num15 > num5 && Level(num15 - 1) > num13)
			{
				num15--;
			}
			for (; Level(num15) <= num13; num15++)
			{
			}
			while (Level(num16) > num14)
			{
				num16--;
			}
			for (; num16 < num6 && Level(num16 + 1) <= num14; num16++)
			{
			}
			num15 = Math.Max(num15, num5);
			num16 = Math.Min(num16, num6);
			for (long num17 = num15; num17 <= num16; num17++)
			{
				if (!dictionary.TryGetValue(num17, out var value))
				{
					value = (dictionary[num17] = new List<int>());
				}
				value.Add(j);
			}
		}
		double level;
		Dictionary<long, int> ids;
		List<double> px;
		List<double> py;
		foreach (long item3 in dictionary.Keys.OrderBy((long x) => x))
		{
			Cancel.Poll();
			level = Level(item3);
			bool isIndex = indexEvery > 0 && ((!start.HasValue) ? ((long)Math.Round(level / interval)) : item3) % indexEvery == 0;
			ids = new Dictionary<long, int>(MixedLongComparer.Instance);
			px = new List<double>();
			py = new List<double>();
			List<int> list3 = new List<int>();
			List<int> list4 = new List<int>();
			foreach (int item4 in dictionary[item3])
			{
				int num18 = t[item4];
				int num19 = t[item4 + 1];
				int num20 = t[item4 + 2];
				bool flag = v2[3 * num18 + 2] >= level;
				bool flag2 = v2[3 * num19 + 2] >= level;
				bool flag3 = v2[3 * num20 + 2] >= level;
				int sp;
				int ep;
				if (flag != flag2 || flag2 != flag3)
				{
					sp = -1;
					ep = -1;
					Edge(num18, num19, flag, flag2);
					Edge(num19, num20, flag2, flag3);
					Edge(num20, num18, flag3, flag);
					if (sp >= 0 && ep >= 0 && sp != ep)
					{
						list3.Add(sp);
						list4.Add(ep);
					}
				}
				void Edge(int p, int q, bool up, bool uq)
				{
					if (up != uq)
					{
						int num26 = Point(p, q);
						if (up)
						{
							sp = num26;
						}
						else
						{
							ep = num26;
						}
					}
				}
			}
			foreach (Polyline item5 in Chain(level, isIndex, px, py, list3, list4))
			{
				list.Add(item5);
			}
		}
		return list;
		double Level(long k)
		{
			return s0 + (double)k * interval;
		}
		int Point(int p, int q)
		{
			int num21 = Math.Min(p, q);
			int num22 = Math.Max(p, q);
			double num23 = v2[3 * num21 + 2];
			double num24 = v2[3 * num22 + 2];
			long key;
			double item;
			double item2;
			if (num23 == level)
			{
				key = VKey(num21);
				item = v2[3 * num21];
				item2 = v2[3 * num21 + 1];
			}
			else if (num24 == level)
			{
				key = VKey(num22);
				item = v2[3 * num22];
				item2 = v2[3 * num22 + 1];
			}
			else
			{
				key = EKey(num21, num22);
				if (ids.TryGetValue(key, out var value2))
				{
					return value2;
				}
				double num25 = (level - num23) / (num24 - num23);
				item = v2[3 * num21] + num25 * (v2[3 * num22] - v2[3 * num21]);
				item2 = v2[3 * num21 + 1] + num25 * (v2[3 * num22 + 1] - v2[3 * num21 + 1]);
			}
			if (ids.TryGetValue(key, out var value3))
			{
				return value3;
			}
			value3 = px.Count;
			ids[key] = value3;
			px.Add(item);
			py.Add(item2);
			return value3;
		}
	}

	private static List<Polyline> Chain(double level, bool isIndex, List<double> px, List<double> py, List<int> sStart, List<int> sEnd)
	{
		List<int> sStart2 = sStart;
		List<double> px2 = px;
		List<double> py2 = py;
		List<int> sEnd2 = sEnd;
		int count = sStart2.Count;
		Dictionary<int, int> head = new Dictionary<int, int>(count);
		int[] nextSame = new int[count];
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		HashSet<int> hashSet = new HashSet<int>();
		for (int i = 0; i < count; i++)
		{
			nextSame[i] = -1;
			if (head.TryGetValue(sStart2[i], out var _))
			{
				nextSame[dictionary[sStart2[i]]] = i;
				dictionary[sStart2[i]] = i;
			}
			else
			{
				head[sStart2[i]] = i;
				dictionary[sStart2[i]] = i;
			}
			hashSet.Add(sEnd2[i]);
		}
		bool[] used = new bool[count];
		Dictionary<int, int> cursor = new Dictionary<int, int>();
		List<Polyline> list = new List<Polyline>();
		for (int j = 0; j < count; j++)
		{
			if (!used[j] && !hashSet.Contains(sStart2[j]))
			{
				list.Add(Follow(j));
			}
		}
		for (int k = 0; k < count; k++)
		{
			if (!used[k])
			{
				list.Add(Follow(k));
			}
		}
		return list;
		Polyline Follow(int first)
		{
			List<(double, double, double)> list2 = new List<(double, double, double)>();
			int num = first;
			int num2 = sStart2[first];
			list2.Add((px2[num2], py2[num2], level));
			int num3 = num2;
			while (num >= 0)
			{
				used[num] = true;
				num3 = sEnd2[num];
				list2.Add((px2[num3], py2[num3], level));
				num = NextFrom(num3);
			}
			bool closed = list2.Count > 2 && num3 == num2;
			return new Polyline(level, isIndex, list2, closed);
		}
		int NextFrom(int pid)
		{
			if (!head.TryGetValue(pid, out var value2))
			{
				return -1;
			}
			if (cursor.TryGetValue(pid, out var value3))
			{
				value2 = value3;
			}
			while (value2 >= 0 && used[value2])
			{
				value2 = nextSame[value2];
			}
			cursor[pid] = value2;
			return value2;
		}
	}

	public static Polyline Smooth(Polyline l, ContourSmoothing amount, ContourSmoothingMethod method)
	{
		if (amount == ContourSmoothing.Off || l.Points.Count < 3)
		{
			return l;
		}
		int num = ((amount == ContourSmoothing.Light) ? 1 : 2);
		List<(double, double, double)> points = ((method == ContourSmoothingMethod.Chaikin) ? Chaikin(l.Points, l.Closed, num) : CatmullRom(l.Points, l.Closed, (num == 1) ? 2 : 4));
		return l with
		{
			Points = points
		};
	}

	public static List<(double x, double y, double z)> Chaikin(List<(double x, double y, double z)> pts, bool closed, int iterations)
	{
		List<(double, double, double)> list = new List<(double, double, double)>(pts);
		for (int i = 0; i < iterations; i++)
		{
			bool flag = closed && list.Count > 3;
			int num = (flag ? (list.Count - 1) : list.Count);
			List<(double, double, double)> list2 = new List<(double, double, double)>();
			if (!flag)
			{
				list2.Add(list[0]);
			}
			int num2 = (flag ? num : (num - 1));
			for (int j = 0; j < num2; j++)
			{
				(double, double, double) tuple = list[j];
				(double, double, double) tuple2 = list[(j + 1) % num];
				list2.Add((0.75 * tuple.Item1 + 0.25 * tuple2.Item1, 0.75 * tuple.Item2 + 0.25 * tuple2.Item2, 0.75 * tuple.Item3 + 0.25 * tuple2.Item3));
				list2.Add((0.25 * tuple.Item1 + 0.75 * tuple2.Item1, 0.25 * tuple.Item2 + 0.75 * tuple2.Item2, 0.25 * tuple.Item3 + 0.75 * tuple2.Item3));
			}
			if (!flag)
			{
				List<(double, double, double)> list3 = list;
				list2.Add(list3[list3.Count - 1]);
			}
			else
			{
				list2.Add(list2[0]);
			}
			list = list2;
		}
		return list;
	}

	public static List<(double x, double y, double z)> CatmullRom(List<(double x, double y, double z)> pts, bool closed, int perSegment)
	{
		List<(double x, double y, double z)> pts2 = pts;
		bool ring = closed && pts2.Count > 3;
		int j = (ring ? (pts2.Count - 1) : pts2.Count);
		List<(double, double, double)> list = new List<(double, double, double)>();
		int num = (ring ? j : (j - 1));
		for (int k = 0; k < num; k++)
		{
			(double, double, double) tuple = P(k - 1);
			(double, double, double) tuple2 = P(k);
			(double, double, double) tuple3 = P(k + 1);
			(double, double, double) tuple4 = P(k + 2);
			for (int l = 0; l < perSegment; l++)
			{
				double u = (double)l / (double)perSegment;
				double u2 = u * u;
				double u3 = u2 * u;
				list.Add((F(tuple.Item1, tuple2.Item1, tuple3.Item1, tuple4.Item1), F(tuple.Item2, tuple2.Item2, tuple3.Item2, tuple4.Item2), F(tuple.Item3, tuple2.Item3, tuple3.Item3, tuple4.Item3)));
				double F(double a, double b, double c, double d)
				{
					return 0.5 * (2.0 * b + (-a + c) * u + (2.0 * a - 5.0 * b + 4.0 * c - d) * u2 + (-a + 3.0 * b - 3.0 * c + d) * u3);
				}
			}
		}
		(double, double, double) item;
		if (!ring)
		{
			List<(double x, double y, double z)> list2 = pts2;
			item = list2[list2.Count - 1];
		}
		else
		{
			item = list[0];
		}
		list.Add(item);
		return list;
		(double x, double y, double z) P(int i)
		{
			if (!ring)
			{
				return pts2[Compat.Clamp(i, 0, j - 1)];
			}
			return pts2[(i % j + j) % j];
		}
	}

	public static double MaxDeviationFromSurface(IEnumerable<Polyline> lines, TerrainSampler surface)
	{
		double num = 0.0;
		foreach (Polyline line in lines)
		{
			foreach (var point in line.Points)
			{
				if (!surface.TrySample(point.x, point.y, out var z))
				{
					return double.PositiveInfinity;
				}
				num = Math.Max(num, Math.Abs(z - point.z));
			}
		}
		return num;
	}
}
