using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class GapFill
{
	private sealed class SolveStats
	{
		public int Direct;

		public int Iterative;
	}

	private sealed class PointBins
	{
		private readonly (double x, double y)[] _p;

		private readonly List<int>[] _bins;

		private readonly int _nx;

		private readonly int _ny;

		private readonly double _x0;

		private readonly double _y0;

		private readonly double _cs;

		public PointBins((double, double)[] pts)
		{
			_p = pts;
			double num = double.MaxValue;
			double num2 = double.MaxValue;
			double num3 = double.MinValue;
			double num4 = double.MinValue;
			for (int i = 0; i < pts.Length; i++)
			{
				(double, double) tuple = pts[i];
				double item = tuple.Item1;
				double item2 = tuple.Item2;
				num = Math.Min(num, item);
				num3 = Math.Max(num3, item);
				num2 = Math.Min(num2, item2);
				num4 = Math.Max(num4, item2);
			}
			_x0 = num;
			_y0 = num2;
			_cs = Math.Max(1.0, Math.Sqrt(Math.Max(1.0, (num3 - num + 1.0) * (num4 - num2 + 1.0) / (double)Math.Max(1, pts.Length)) * 2.0));
			_nx = (int)((num3 - num) / _cs) + 1;
			_ny = (int)((num4 - num2) / _cs) + 1;
			_bins = new List<int>[_nx * _ny];
			for (int j = 0; j < pts.Length; j++)
			{
				List<int>[] bins = _bins;
				int i = BinY(pts[j].Item2) * _nx + BinX(pts[j].Item1);
				(bins[i] ?? (bins[i] = new List<int>())).Add(j);
			}
		}

		private int BinX(double x)
		{
			return Compat.Clamp((int)Math.Floor((x - _x0) / _cs), 0, _nx - 1);
		}

		private int BinY(double y)
		{
			return Compat.Clamp((int)Math.Floor((y - _y0) / _cs), 0, _ny - 1);
		}

		public List<(int idx, double d2)> Nearest(double x, double y, int k)
		{
			List<(int, double)> list = new List<(int, double)>();
			int num = BinX(x);
			int num2 = BinY(y);
			int num3 = Math.Max(_nx, _ny);
			for (int i = 0; i <= num3; i++)
			{
				for (int j = num2 - i; j <= num2 + i; j++)
				{
					for (int l = num - i; l <= num + i; l++)
					{
						if (Math.Max(Math.Abs(l - num), Math.Abs(j - num2)) != i || l < 0 || j < 0 || l >= _nx || j >= _ny)
						{
							continue;
						}
						List<int> list2 = _bins[j * _nx + l];
						if (list2 == null)
						{
							continue;
						}
						foreach (int item in list2)
						{
							double num4 = _p[item].x - x;
							double num5 = _p[item].y - y;
							list.Add((item, num4 * num4 + num5 * num5));
						}
					}
				}
				if (list.Count >= k)
				{
					list.Sort(((int idx, double d2) a, (int idx, double d2) b) => (a.d2 == b.d2) ? a.idx.CompareTo(b.idx) : a.d2.CompareTo(b.d2));
					if (list.Count > k)
					{
						list.RemoveRange(k, list.Count - k);
					}
					double num6 = (double)i * _cs;
					if (list[list.Count - 1].Item2 <= num6 * num6)
					{
						return list;
					}
				}
			}
			list.Sort(((int idx, double d2) a, (int idx, double d2) b) => (a.d2 == b.d2) ? a.idx.CompareTo(b.idx) : a.d2.CompareTo(b.d2));
			if (list.Count > k)
			{
				list.RemoveRange(k, list.Count - k);
			}
			return list;
		}
	}

	private static bool Bad(float v, float nd)
	{
		if (v != nd && !float.IsNaN(v))
		{
			return float.IsInfinity(v);
		}
		return true;
	}

	public static (bool[] filled, FillReport report) Fill(float[] z, int W, int H, float nd, NodataPolicy method, FillOptions fo, double maxGapNodes, bool[]? aoiMask, Func<int, int, double>? nodeX = null, Func<int, int, double>? nodeY = null, IElevationSource? other = null, GridWindow? window = null, Progress? progress = null)
	{
		if ((uint)(method - 3) > 3u)
		{
			throw new ArgumentException("not an interpolating fill method: " + method);
		}
		int num = W * H;
		bool[] filled = new bool[num];
		bool[] array = new bool[num];
		for (int j = 0; j < num; j++)
		{
			array[j] = Bad(z[j], nd);
		}
		int[] dist = new int[num];
		Compat.Fill(dist, int.MaxValue);
		Queue<int> queue = new Queue<int>();
		for (int k = 0; k < num; k++)
		{
			if (!array[k])
			{
				dist[k] = 0;
				queue.Enqueue(k);
			}
		}
		while (queue.Count > 0)
		{
			int num2 = queue.Dequeue();
			int num3 = num2 % W;
			int num4 = num2 / W;
			for (int l = -1; l <= 1; l++)
			{
				for (int m = -1; m <= 1; m++)
				{
					int num5 = num3 + m;
					int num6 = num4 + l;
					if (num5 >= 0 && num6 >= 0 && num5 < W && num6 < H)
					{
						int num7 = num6 * W + num5;
						if (dist[num7] == int.MaxValue)
						{
							dist[num7] = dist[num2] + 1;
							queue.Enqueue(num7);
						}
					}
				}
			}
		}
		int[] array2 = new int[num];
		Compat.Fill(array2, -1);
		List<List<int>> list = new List<List<int>>();
		long num8 = 0L;
		for (int n = 0; n < num; n++)
		{
			if (!array[n] || array2[n] >= 0 || (aoiMask != null && !aoiMask[n]))
			{
				continue;
			}
			List<int> list2 = new List<int>();
			Stack<int> stack = new Stack<int>();
			stack.Push(n);
			array2[n] = list.Count;
			while (stack.Count > 0)
			{
				int num9 = stack.Pop();
				list2.Add(num9);
				int num10 = num9 % W;
				int num11 = num9 / W;
				for (int num12 = -1; num12 <= 1; num12++)
				{
					for (int num13 = -1; num13 <= 1; num13++)
					{
						int num14 = num10 + num13;
						int num15 = num11 + num12;
						if (num14 >= 0 && num15 >= 0 && num14 < W && num15 < H)
						{
							int num16 = num15 * W + num14;
							if (array[num16] && array2[num16] < 0 && (aoiMask == null || aoiMask[num16]))
							{
								array2[num16] = list.Count;
								stack.Push(num16);
							}
						}
					}
				}
			}
			list2.Sort();
			list.Add(list2);
			num8 += list2.Count;
		}
		if (list.Count == 0)
		{
			return (filled: filled, report: new FillReport(method, 0L, 0, 0, 0, 0L, 0L, 0.0, 0L, 0, 0.0, Converged: true, "no nodata nodes in the area"));
		}
		double num17 = (double.IsNaN(maxGapNodes) ? 0.0 : maxGapNodes);
		List<int> list3 = new List<int>();
		int num18 = 0;
		double num19 = 0.0;
		long num20 = 0L;
		for (int num21 = 0; num21 < list.Count; num21++)
		{
			int num22 = list[num21].Max((int i) => (dist[i] != int.MaxValue) ? dist[i] : 1073741823);
			num19 = Math.Max(num19, num22);
			if ((double)num22 <= num17 && num22 < 1073741823)
			{
				list3.Add(num21);
				continue;
			}
			num18++;
			num20 += list[num21].Count;
		}
		long num23 = 0L;
		int iterations = 0;
		double residual = 0.0;
		bool converged = true;
		string solverNote = "";
		double[] array3 = new double[num];
		for (int num24 = 0; num24 < num; num24++)
		{
			array3[num24] = z[num24];
		}
		int count;
		switch (method)
		{
		case NodataPolicy.Idw:
			foreach (int item in list3)
			{
				IdwFill(array3, array, W, H, list[item], fo.IdwNeighbours, fo.IdwPower, filled, out count);
			}
			break;
		case NodataPolicy.Tin:
			foreach (int item2 in list3)
			{
				TinFill(array3, array, W, H, list[item2], filled, out var outside);
				num23 += outside;
			}
			foreach (int item3 in list3)
			{
				List<int> list4 = list[item3].Where((int i) => !filled[i]).ToList();
				if (list4.Count > 0)
				{
					IdwFill(array3, array, W, H, list4, Math.Max(fo.IdwNeighbours, 8), fo.IdwPower, filled, out count, list[item3]);
				}
			}
			break;
		case NodataPolicy.MinCurvature:
			(iterations, residual, converged) = MinCurvature(array3, array, W, H, list, list3, fo, filled, progress, out solverNote);
			break;
		case NodataPolicy.OtherSource:
		{
			if (other == null || nodeX == null || nodeY == null || !window.HasValue)
			{
				throw new ArgumentException("fill from another source needs the source and the node coordinates");
			}
			int num25 = 0;
			foreach (int item4 in list3)
			{
				num25 += OtherFill(array3, W, window.Value, list[item4], other, nodeX, nodeY, filled);
			}
			solverNote = System.FormattableString.Invariant($"other source {other.Info.Dx:G6} m step, {num25:N0} hole nodes not covered by it (bilinear, needs 4 valid corners)");
			break;
		}
		}
		long num26 = 0L;
		for (int num27 = 0; num27 < num; num27++)
		{
			if (filled[num27])
			{
				z[num27] = (float)array3[num27];
				num26++;
			}
		}
		num20 = num8 - num26;
		return (filled: filled, report: new FillReport(method, num8, list.Count, list3.Count, num18, num26, num20, num19, num23, iterations, residual, converged, solverNote));
	}

	private static void IdwFill(double[] z, bool[] bad, int W, int H, List<int> holes, int k, double power, bool[] filled, out int count, List<int>? ringFrom = null)
	{
		count = 0;
		List<int> list = new List<int>();
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int item3 in ringFrom ?? holes)
		{
			int num = item3 % W;
			int num2 = item3 / W;
			for (int j = -1; j <= 1; j++)
			{
				for (int l = -1; l <= 1; l++)
				{
					int num3 = num + l;
					int num4 = num2 + j;
					if (num3 >= 0 && num4 >= 0 && num3 < W && num4 < H)
					{
						int num5 = num4 * W + num3;
						if (!bad[num5] && hashSet.Add(num5))
						{
							list.Add(num5);
						}
					}
				}
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		list.Sort();
		PointBins pointBins = new PointBins(list.Select((int i) => ((double, double))(i % W, i / W)).ToArray());
		k = Math.Max(1, k);
		List<(double, int)> list2 = new List<(double, int)>();
		foreach (int hole in holes)
		{
			if (filled[hole])
			{
				continue;
			}
			List<(int idx, double d2)> list3 = pointBins.Nearest(hole % W, hole / W, k);
			double num6 = 0.0;
			double num7 = 0.0;
			bool flag = false;
			double num8 = 0.0;
			foreach (var item4 in list3)
			{
				int item = item4.idx;
				double item2 = item4.d2;
				double num9 = z[list[item]];
				if (item2 == 0.0)
				{
					flag = true;
					num8 = num9;
					break;
				}
				double num10 = 1.0 / Math.Pow(Math.Sqrt(item2), power);
				num6 += num10;
				num7 += num10 * num9;
			}
			list2.Add((flag ? num8 : (num7 / num6), hole));
		}
		foreach (var (num11, num12) in list2)
		{
			z[num12] = num11;
			filled[num12] = true;
			count++;
		}
	}

	private static void TinFill(double[] z, bool[] bad, int W, int H, List<int> holes, bool[] filled, out int outside)
	{
		outside = 0;
		List<int> list = new List<int>();
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int hole in holes)
		{
			int num = hole % W;
			int num2 = hole / W;
			for (int j = -1; j <= 1; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					int num3 = num + k;
					int num4 = num2 + j;
					if (num3 >= 0 && num4 >= 0 && num3 < W && num4 < H)
					{
						int num5 = num4 * W + num3;
						if (!bad[num5] && hashSet.Add(num5))
						{
							list.Add(num5);
						}
					}
				}
			}
		}
		if (list.Count < 3)
		{
			outside = holes.Count;
			return;
		}
		list.Sort();
		List<(long, long)> list2 = list.Select((int i) => ((long, long))(i % W, i / W)).ToList();
		LatticeDelaunay latticeDelaunay = new LatticeDelaunay(list2);
		HashSet<int> hashSet2 = new HashSet<int>(holes);
		foreach (var triangle in latticeDelaunay.Triangles)
		{
			int item = triangle.A;
			int item2 = triangle.B;
			int item3 = triangle.C;
			double num6 = list2[item].Item1;
			double num7 = list2[item].Item2;
			double num8 = list2[item2].Item1;
			double num9 = list2[item2].Item2;
			double num10 = list2[item3].Item1;
			double num11 = list2[item3].Item2;
			double num12 = z[list[item]];
			double num13 = z[list[item2]];
			double num14 = z[list[item3]];
			double num15 = (num8 - num6) * (num11 - num7) - (num9 - num7) * (num10 - num6);
			if (num15 == 0.0)
			{
				continue;
			}
			int num16 = (int)Math.Max(0.0, Math.Min(num7, Math.Min(num9, num11)));
			int num17 = (int)Math.Min(H - 1, Math.Max(num7, Math.Max(num9, num11)));
			int y3;
			for (y3 = num16; y3 <= num17; y3++)
			{
				double lo = double.MaxValue;
				double hi = double.MinValue;
				Edge(num6, num7, num8, num9);
				Edge(num8, num9, num10, num11);
				Edge(num10, num11, num6, num7);
				if (lo > hi)
				{
					continue;
				}
				int num18 = (int)Math.Max(0.0, Math.Ceiling(lo - 1E-09));
				int num19 = (int)Math.Min(W - 1, Math.Floor(hi + 1E-09));
				for (int l = num18; l <= num19; l++)
				{
					int num20 = y3 * W + l;
					if (!filled[num20] && hashSet2.Contains(num20))
					{
						double num21 = (((double)l - num6) * (num11 - num7) - ((double)y3 - num7) * (num10 - num6)) / num15;
						double num22 = ((num8 - num6) * ((double)y3 - num7) - (num9 - num7) * ((double)l - num6)) / num15;
						double num23 = 1.0 - num21 - num22;
						if (!(num23 < -1E-09) && !(num21 < -1E-09) && !(num22 < -1E-09))
						{
							z[num20] = num23 * num12 + num21 * num13 + num22 * num14;
							filled[num20] = true;
						}
					}
				}
				void Edge(double x1, double y1_, double x2, double y2)
				{
					if (y1_ == y2)
					{
						if ((double)y3 == y1_)
						{
							lo = Math.Min(lo, Math.Min(x1, x2));
							hi = Math.Max(hi, Math.Max(x1, x2));
						}
					}
					else if (!(((double)y3 - y1_) * ((double)y3 - y2) > 0.0))
					{
						double val = x1 + (x2 - x1) * ((double)y3 - y1_) / (y2 - y1_);
						lo = Math.Min(lo, val);
						hi = Math.Max(hi, val);
					}
				}
			}
		}
		foreach (int hole2 in holes)
		{
			if (!filled[hole2])
			{
				outside++;
			}
		}
	}

	private static (int iterations, double residual, bool converged) MinCurvature(double[] z, bool[] bad, int W, int H, List<List<int>> comps, List<int> eligible, FillOptions fo, bool[] filled, Progress? progress, out string solverNote)
	{
		List<(int, int, int, int, List<int>)> list = new List<(int, int, int, int, List<int>)>();
		foreach (int item9 in eligible)
		{
			int num = int.MaxValue;
			int num2 = int.MaxValue;
			int num3 = -1;
			int num4 = -1;
			foreach (int item10 in comps[item9])
			{
				int val = item10 % W;
				int val2 = item10 / W;
				num = Math.Min(num, val);
				num3 = Math.Max(num3, val);
				num2 = Math.Min(num2, val2);
				num4 = Math.Max(num4, val2);
			}
			list.Add((Math.Max(0, num - 4), Math.Max(0, num2 - 4), Math.Min(W - 1, num3 + 4), Math.Min(H - 1, num4 + 4), new List<int>(comps[item9])));
		}
		bool flag = true;
		while (flag)
		{
			flag = false;
			for (int i = 0; i < list.Count; i++)
			{
				if (flag)
				{
					break;
				}
				for (int j = i + 1; j < list.Count; j++)
				{
					if (flag)
					{
						break;
					}
					(int, int, int, int, List<int>) tuple = list[i];
					(int, int, int, int, List<int>) tuple2 = list[j];
					if (tuple.Item1 <= tuple2.Item3 && tuple2.Item1 <= tuple.Item3 && tuple.Item2 <= tuple2.Item4 && tuple2.Item2 <= tuple.Item4)
					{
						tuple.Item5.AddRange(tuple2.Item5);
						list[i] = (Math.Min(tuple.Item1, tuple2.Item1), Math.Min(tuple.Item2, tuple2.Item2), Math.Max(tuple.Item3, tuple2.Item3), Math.Max(tuple.Item4, tuple2.Item4), tuple.Item5);
						list.RemoveAt(j);
						flag = true;
					}
				}
			}
		}
		list.Sort(((int c0, int r0, int c1, int r1, List<int> members) a, (int c0, int r0, int c1, int r1, List<int> members) b) => (a.r0 == b.r0) ? a.c0.CompareTo(b.c0) : a.r0.CompareTo(b.r0));
		int num5 = 0;
		double num6 = 0.0;
		bool flag2 = true;
		SolveStats solveStats = new SolveStats();
		foreach (var item11 in list)
		{
			int item = item11.Item1;
			int item2 = item11.Item2;
			int item3 = item11.Item3;
			int item4 = item11.Item4;
			List<int> item5 = item11.Item5;
			int num7 = item3 - item + 1;
			int num8 = item4 - item2 + 1;
			int num9 = num7 * num8;
			double[] array = new double[num9];
			bool[] array2 = new bool[num9];
			bool[] array3 = new bool[num9];
			for (int k = 0; k < num8; k++)
			{
				for (int l = 0; l < num7; l++)
				{
					int num10 = (item2 + k) * W + item + l;
					array[k * num7 + l] = z[num10];
					array2[k * num7 + l] = bad[num10];
				}
			}
			foreach (int item12 in item5)
			{
				array3[(item12 / W - item2) * num7 + item12 % W - item] = true;
			}
			(int iterations, double rel, bool converged) tuple3 = SolveLevel(array, array2, num7, num8, fo, 0, progress, solveStats);
			int item6 = tuple3.iterations;
			double item7 = tuple3.rel;
			bool item8 = tuple3.converged;
			num5 += item6;
			num6 = Math.Max(num6, item7);
			flag2 = flag2 && item8;
			for (int m = 0; m < num8; m++)
			{
				for (int n = 0; n < num7; n++)
				{
					int num11 = m * num7 + n;
					if (array3[num11])
					{
						int num12 = (item2 + m) * W + item + n;
						z[num12] = array[num11];
						filled[num12] = true;
					}
				}
			}
		}
		solverNote = ((solveStats.Direct > 0) ? $"exact banded Cholesky solve of {solveStats.Direct} block(s)" : "") + ((solveStats.Direct > 0 && solveStats.Iterative > 0) ? ", " : "") + ((solveStats.Iterative > 0) ? $"cascadic conjugate-gradient solve of {solveStats.Iterative} block(s) too large for the direct solver" : "") + System.FormattableString.Invariant($"; worst relative residual {num6:E1}");
		return (iterations: num5, residual: num6, converged: flag2);
	}

	private static (int iterations, double rel, bool converged) SolveLevel(double[] u, bool[] isBad, int bw, int bh, FillOptions fo, int depth, Progress? progress, SolveStats? stats = null)
	{
		int num = bw * bh;
		List<int> list = new List<int>();
		for (int i = 0; i < num; i++)
		{
			if (isBad[i])
			{
				list.Add(i);
			}
		}
		if (list.Count == 0)
		{
			return (iterations: 0, rel: 0.0, converged: true);
		}
		if (list.Count == num)
		{
			return (iterations: 0, rel: 0.0, converged: true);
		}
		if (depth == 0 && TryBandedSolve(u, isBad, bw, bh, list, fo, out var residual))
		{
			if (stats != null)
			{
				stats.Direct++;
			}
			return (iterations: 0, rel: residual, converged: true);
		}
		if (depth == 0 && stats != null)
		{
			stats.Iterative++;
		}
		int num2 = 0;
		double val = 0.0;
		bool flag = true;
		if (list.Count > 3000 && bw >= 24 && bh >= 24 && depth < 10)
		{
			int num3 = (bw + 1) / 2;
			int num4 = (bh + 1) / 2;
			double[] array = new double[num3 * num4];
			bool[] array2 = new bool[num3 * num4];
			for (int j = 0; j < num4; j++)
			{
				for (int k = 0; k < num3; k++)
				{
					array[j * num3 + k] = u[2 * j * bw + 2 * k];
					array2[j * num3 + k] = isBad[2 * j * bw + 2 * k];
				}
			}
			(int iterations, double rel, bool converged) tuple = SolveLevel(array, array2, num3, num4, fo, depth + 1, progress);
			int item = tuple.iterations;
			double item2 = tuple.rel;
			bool item3 = tuple.converged;
			num2 += item;
			val = Math.Max(val, item2);
			flag = flag && item3;
			foreach (int item4 in list)
			{
				int num5 = item4 % bw;
				int num6 = item4 / bw;
				double num7 = (double)num5 / 2.0;
				double num8 = (double)num6 / 2.0;
				int num9 = (int)Math.Floor(num7);
				int num10 = (int)Math.Floor(num8);
				int num11 = Math.Min(num9 + 1, num3 - 1);
				int num12 = Math.Min(num10 + 1, num4 - 1);
				double num13 = num7 - (double)num9;
				double num14 = num8 - (double)num10;
				u[item4] = (array[num10 * num3 + num9] * (1.0 - num13) + array[num10 * num3 + num11] * num13) * (1.0 - num14) + (array[num12 * num3 + num9] * (1.0 - num13) + array[num12 * num3 + num11] * num13) * num14;
			}
		}
		else
		{
			IdwFill(u, isBad, bw, bh, list, 8, 2.0, new bool[num], out var _);
		}
		var (num15, val2, flag2) = Cg(u, isBad, bw, bh, list, fo, (depth == 0) ? fo.MinCurvatureTolerance : 1E-07, progress);
		return (iterations: num2 + num15, rel: Math.Max(val, val2), converged: flag && flag2);
	}

	private static bool TryBandedSolve(double[] u, bool[] isBad, int bw, int bh, List<int> unk, FillOptions fo, out double residual)
	{
		residual = 0.0;
		int num = bw * bh;
		int count = unk.Count;
		if (bw < 3 || bh < 3 || count == 0)
		{
			return false;
		}
		bool rowMajor = bw <= bh;
		int[] array = unk.OrderBy(Key).ToArray();
		int[] array2 = new int[num];
		Compat.Fill(array2, -1);
		for (int j = 0; j < count; j++)
		{
			array2[array[j]] = j;
		}
		int num2 = 0;
		List<(int node, double coef)> stencil = new List<(int, double)>(5);
		for (int k = 0; k < bh; k++)
		{
			for (int l = 0; l < bw; l++)
			{
				Stencil(l, k);
				int num3 = int.MaxValue;
				int num4 = int.MinValue;
				foreach (var item8 in stencil)
				{
					int item = item8.node;
					if (array2[item] >= 0)
					{
						num3 = Math.Min(num3, array2[item]);
						num4 = Math.Max(num4, array2[item]);
					}
				}
				if (num4 >= num3)
				{
					num2 = Math.Max(num2, num4 - num3);
				}
			}
		}
		if ((long)count * (long)(num2 + 1) * 8 > (long)(fo.MinCurvatureDirectMemoryMB * 1048576.0))
		{
			return false;
		}
		double[] array3 = new double[(long)count * (long)(num2 + 1)];
		double[] array4 = new double[count];
		for (int m = 0; m < bh; m++)
		{
			for (int n = 0; n < bw; n++)
			{
				Stencil(n, m);
				if (stencil.Count == 0)
				{
					continue;
				}
				double num5 = 0.0;
				foreach (var (num6, num7) in stencil)
				{
					if (array2[num6] < 0)
					{
						num5 += num7 * u[num6];
					}
				}
				foreach (var item9 in stencil)
				{
					int item2 = item9.node;
					double item3 = item9.coef;
					int num8 = array2[item2];
					if (num8 < 0)
					{
						continue;
					}
					array4[num8] -= item3 * num5;
					foreach (var item10 in stencil)
					{
						int item4 = item10.node;
						double item5 = item10.coef;
						int num9 = array2[item4];
						if (num9 >= 0 && num9 <= num8)
						{
							array3[(long)num8 * (long)(num2 + 1) + (num8 - num9)] += item3 * item5;
						}
					}
				}
			}
		}
		int num10 = num2 + 1;
		for (int num11 = 0; num11 < count; num11++)
		{
			int num12 = Math.Max(0, num11 - num2);
			for (int num13 = num12; num13 <= num11; num13++)
			{
				double num14 = array3[(long)num11 * (long)num10 + (num11 - num13)];
				for (int num15 = Math.Max(num12, Math.Max(0, num13 - num2)); num15 < num13; num15++)
				{
					num14 -= array3[(long)num11 * (long)num10 + (num11 - num15)] * array3[(long)num13 * (long)num10 + (num13 - num15)];
				}
				if (num13 == num11)
				{
					if (!(num14 > 1E-12))
					{
						return false;
					}
					array3[(long)num11 * (long)num10] = Math.Sqrt(num14);
				}
				else
				{
					array3[(long)num11 * (long)num10 + (num11 - num13)] = num14 / array3[(long)num13 * (long)num10];
				}
			}
		}
		double[] array5 = new double[count];
		for (int num16 = 0; num16 < count; num16++)
		{
			double num17 = array4[num16];
			for (int num18 = Math.Max(0, num16 - num2); num18 < num16; num18++)
			{
				num17 -= array3[(long)num16 * (long)num10 + (num16 - num18)] * array5[num18];
			}
			array5[num16] = num17 / array3[(long)num16 * (long)num10];
		}
		double[] array6 = new double[count];
		for (int num19 = count - 1; num19 >= 0; num19--)
		{
			double num20 = array5[num19];
			for (int num21 = num19 + 1; num21 <= Math.Min(count - 1, num19 + num2); num21++)
			{
				num20 -= array3[(long)num21 * (long)num10 + (num21 - num19)] * array6[num21];
			}
			array6[num19] = num20 / array3[(long)num19 * (long)num10];
		}
		for (int num22 = 0; num22 < count; num22++)
		{
			u[array[num22]] = array6[num22];
		}
		_ = new double[num];
		double num23 = 0.0;
		double num24 = 0.0;
		double[] array7 = new double[count];
		for (int num25 = 0; num25 < bh; num25++)
		{
			for (int num26 = 0; num26 < bw; num26++)
			{
				Stencil(num26, num25);
				if (stencil.Count == 0)
				{
					continue;
				}
				double num27 = 0.0;
				foreach (var item11 in stencil)
				{
					int item6 = item11.node;
					double item7 = item11.coef;
					num27 += item7 * u[item6];
				}
				foreach (var (num28, num29) in stencil)
				{
					if (array2[num28] >= 0)
					{
						array7[array2[num28]] += num29 * num27;
					}
				}
			}
		}
		for (int num30 = 0; num30 < count; num30++)
		{
			num23 += array7[num30] * array7[num30];
			num24 += array4[num30] * array4[num30];
		}
		residual = Math.Sqrt(num23) / Math.Max(Math.Sqrt(num24), 1E-12);
		return true;
		int Key(int i)
		{
			if (!rowMajor)
			{
				return i % bw * bh + i / bw;
			}
			return i;
		}
		void Stencil(int c, int r)
		{
			stencil.Clear();
			int num31 = r * bw + c;
			bool flag = c >= 1 && c <= bw - 2;
			bool flag2 = r >= 1 && r <= bh - 2;
			if (flag && flag2)
			{
				stencil.Add((num31, -4.0));
				stencil.Add((num31 - 1, 1.0));
				stencil.Add((num31 + 1, 1.0));
				stencil.Add((num31 - bw, 1.0));
				stencil.Add((num31 + bw, 1.0));
			}
			else if (flag)
			{
				stencil.Add((num31, -2.0));
				stencil.Add((num31 - 1, 1.0));
				stencil.Add((num31 + 1, 1.0));
			}
			else if (flag2)
			{
				stencil.Add((num31, -2.0));
				stencil.Add((num31 - bw, 1.0));
				stencil.Add((num31 + bw, 1.0));
			}
		}
	}

	private static (int iterations, double rel, bool converged) Cg(double[] u, bool[] isBad, int bw, int bh, List<int> unk, FillOptions fo, double tol, Progress? progress)
	{
		List<int> unk2 = unk;
		int bn = bw * bh;
		int nu = unk2.Count;
		if (bw < 3 || bh < 3)
		{
			return (iterations: 0, rel: 0.0, converged: true);
		}
		byte[] ct = new byte[bn];
		for (int i = 0; i < bh; i++)
		{
			for (int j = 0; j < bw; j++)
			{
				bool flag = j >= 1 && j <= bw - 2;
				bool flag2 = i >= 1 && i <= bh - 2;
				ct[i * bw + j] = (byte)((flag && flag2) ? 1u : ((flag && !flag2) ? 2u : ((!flag && flag2) ? 3u : 0u)));
			}
		}
		double[] lap = new double[bn];
		double[] array = new double[nu];
		for (int k = 0; k < nu; k++)
		{
			array[k] = u[unk2[k]];
		}
		double[] array2 = new double[nu];
		double[] array3 = new double[nu];
		double[] array4 = new double[nu];
		double[] array5 = new double[nu];
		Apply(u, array5);
		double num = 0.0;
		for (int l = 0; l < nu; l++)
		{
			array2[l] = -array5[l];
			array3[l] = array2[l];
			num += array2[l] * array2[l];
		}
		double[] array6 = (double[])u.Clone();
		foreach (int item in unk2)
		{
			array6[item] = 0.0;
		}
		Apply(array6, array5);
		double num2 = 0.0;
		for (int m = 0; m < nu; m++)
		{
			num2 += array5[m] * array5[m];
		}
		num2 = Math.Sqrt(num2);
		double num3 = Math.Max(num2, 1E-12);
		double num4 = num;
		int num5 = 0;
		double num6 = Math.Sqrt(num) / num3;
		bool flag3 = num6 <= tol || Math.Sqrt(num) < 1E-12;
		double[] array7 = new double[bn];
		while (!flag3 && num5 < fo.MinCurvatureMaxIterations)
		{
			Compat.Clear(array7);
			for (int n = 0; n < nu; n++)
			{
				array7[unk2[n]] = array3[n];
			}
			Apply(array7, array4);
			double num7 = 0.0;
			for (int num8 = 0; num8 < nu; num8++)
			{
				num7 += array3[num8] * array4[num8];
			}
			if (num7 <= 0.0)
			{
				break;
			}
			double num9 = num4 / num7;
			for (int num10 = 0; num10 < nu; num10++)
			{
				array[num10] += num9 * array3[num10];
				array2[num10] -= num9 * array4[num10];
			}
			double num11 = 0.0;
			for (int num12 = 0; num12 < nu; num12++)
			{
				num11 += array2[num12] * array2[num12];
			}
			num5++;
			num6 = Math.Sqrt(num11) / num3;
			if (num6 <= tol || Math.Sqrt(num11) < 1E-13)
			{
				flag3 = true;
				num4 = num11;
				break;
			}
			double num13 = num11 / num4;
			num4 = num11;
			for (int num14 = 0; num14 < nu; num14++)
			{
				array3[num14] = array2[num14] + num13 * array3[num14];
			}
			if ((num5 & 0xFF) == 0)
			{
				progress?.Step("fill", 0.15);
			}
		}
		for (int num15 = 0; num15 < nu; num15++)
		{
			u[unk2[num15]] = array[num15];
		}
		return (iterations: num5, rel: num6, converged: flag3);
		void Apply(double[] v, double[] outU)
		{
			for (int num16 = 0; num16 < bn; num16++)
			{
				double[] array8 = lap;
				int num17 = num16;
				array8[num17] = ct[num16] switch
				{
					1 => v[num16 - 1] + v[num16 + 1] + v[num16 - bw] + v[num16 + bw] - 4.0 * v[num16], 
					2 => v[num16 - 1] + v[num16 + 1] - 2.0 * v[num16], 
					3 => v[num16 - bw] + v[num16 + bw] - 2.0 * v[num16], 
					_ => 0.0, 
				};
			}
			for (int num18 = 0; num18 < nu; num18++)
			{
				int num19 = unk2[num18];
				int num20 = num19 % bw;
				int num21 = num19 / bw;
				double num22 = 0.0;
				double num23 = num22;
				double num24;
				switch (ct[num19])
				{
				case 1:
					num24 = -4.0 * lap[num19];
					break;
				case 2:
				case 3:
					num24 = -2.0 * lap[num19];
					break;
				default:
					num24 = 0.0;
					break;
				}
				num22 = num23 + num24;
				bool flag4 = num20 > 0;
				if (flag4)
				{
					byte b = ct[num19 - 1];
					bool flag5 = (uint)(b - 1) <= 1u;
					flag4 = flag5;
				}
				if (flag4)
				{
					num22 += lap[num19 - 1];
				}
				flag4 = num20 < bw - 1;
				if (flag4)
				{
					byte b = ct[num19 + 1];
					bool flag5 = (uint)(b - 1) <= 1u;
					flag4 = flag5;
				}
				if (flag4)
				{
					num22 += lap[num19 + 1];
				}
				flag4 = num21 > 0;
				if (flag4)
				{
					byte b = ct[num19 - bw];
					bool flag5 = ((b == 1 || b == 3) ? true : false);
					flag4 = flag5;
				}
				if (flag4)
				{
					num22 += lap[num19 - bw];
				}
				flag4 = num21 < bh - 1;
				if (flag4)
				{
					byte b = ct[num19 + bw];
					bool flag5 = ((b == 1 || b == 3) ? true : false);
					flag4 = flag5;
				}
				if (flag4)
				{
					num22 += lap[num19 + bw];
				}
				outU[num18] = num22;
			}
		}
	}

	private static int OtherFill(double[] z, int W, GridWindow win, List<int> holes, IElevationSource other, Func<int, int, double> nodeX, Func<int, int, double> nodeY, bool[] filled)
	{
		GridInfo info = other.Info;
		int num = int.MaxValue;
		int num2 = int.MaxValue;
		int num3 = int.MinValue;
		int num4 = int.MinValue;
		foreach (int hole in holes)
		{
			double num5 = nodeX(win.Col0 + hole % W, win.Row0 + hole / W);
			double num6 = nodeY(win.Col0 + hole % W, win.Row0 + hole / W);
			double d = (num5 - info.X0) / info.Dx;
			double d2 = (num6 - info.Y0) / info.Dy;
			num = Math.Min(num, (int)Math.Floor(d));
			num3 = Math.Max(num3, (int)Math.Floor(d) + 1);
			num2 = Math.Min(num2, (int)Math.Floor(d2));
			num4 = Math.Max(num4, (int)Math.Floor(d2) + 1);
		}
		GridWindow need = new GridWindow(num, num2, num3 - num + 1, num4 - num2 + 1).Intersect(info.Full);
		int num7 = 0;
		if (need.IsEmpty)
		{
			return holes.Count;
		}
		float[] buf = new float[need.Count];
		other.Read(need, buf);
		float ond = info.NoData;
		foreach (int hole2 in holes)
		{
			double num8 = nodeX(win.Col0 + hole2 % W, win.Row0 + hole2 / W);
			double num9 = nodeY(win.Col0 + hole2 % W, win.Row0 + hole2 / W);
			double num10 = (num8 - info.X0) / info.Dx;
			double num11 = (num9 - info.Y0) / info.Dy;
			int num12 = (int)Math.Floor(num10);
			int num13 = (int)Math.Floor(num11);
			double num14 = num10 - (double)num12;
			double num15 = num11 - (double)num13;
			bool flag = num14 == 0.0;
			bool flag2 = num15 == 0.0;
			if (!Ok(num12, num13, out var v2) || (!flag && !Ok(num12 + 1, num13, out var _)) || (!flag2 && !Ok(num12, num13 + 1, out var _)) || (!flag && !flag2 && !Ok(num12 + 1, num13 + 1, out var _)))
			{
				num7++;
				continue;
			}
			Ok(num12 + 1, num13, out var v6);
			Ok(num12, num13 + 1, out var v7);
			Ok(num12 + 1, num13 + 1, out var v8);
			if (flag)
			{
				v6 = v2;
				v8 = v7;
			}
			if (flag2)
			{
				v7 = v2;
				v8 = v6;
			}
			z[hole2] = (v2 * (1.0 - num14) + v6 * num14) * (1.0 - num15) + (v7 * (1.0 - num14) + v8 * num14) * num15;
			filled[hole2] = true;
		}
		return num7;
		bool Ok(int c, int r, out double v)
		{
			v = 0.0;
			int num16 = c - need.Col0;
			int num17 = r - need.Row0;
			if (num16 < 0 || num17 < 0 || num16 >= need.Cols || num17 >= need.Rows)
			{
				return false;
			}
			float num18 = buf[num17 * need.Cols + num16];
			if (num18 == ond || float.IsNaN(num18) || float.IsInfinity(num18))
			{
				return false;
			}
			v = num18;
			return true;
		}
	}
}
