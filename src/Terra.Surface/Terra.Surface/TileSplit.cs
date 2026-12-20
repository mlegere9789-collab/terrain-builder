using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class TileSplit
{
	public static List<SurfaceResult> Partition(SurfaceResult whole, GridInfo g, IReadOnlyList<Aoi> tiles, int cols, int rows)
	{
		GridWindow win = whole.NodeToVertex.Window;
		int cols2 = win.Cols;
		int vertexCount = whole.VertexCount;
		int[] array = new int[vertexCount];
		int[] array2 = new int[vertexCount];
		int[] index = whole.NodeToVertex.Index;
		for (int i = 0; i < index.Length; i++)
		{
			if (index[i] >= 0)
			{
				array[index[i]] = win.Col0 + i % cols2;
				array2[index[i]] = win.Row0 + i / cols2;
			}
		}
		GridWindow[] array3 = tiles.Select((Aoi a) => a.NodeWindow(g).Intersect(win)).ToArray();
		int[] array4 = new int[win.Cols];
		int[] array5 = new int[win.Rows];
		Compat.Fill(array4, -1);
		Compat.Fill(array5, -1);
		for (int j = 0; j < cols; j++)
		{
			GridWindow gridWindow = array3[j];
			for (int k = gridWindow.Col0; k < gridWindow.Col0 + gridWindow.Cols - 1; k++)
			{
				array4[k - win.Col0] = j;
			}
		}
		for (int l = 0; l < rows; l++)
		{
			GridWindow gridWindow2 = array3[l * cols];
			for (int m = gridWindow2.Row0; m < gridWindow2.Row0 + gridWindow2.Rows - 1; m++)
			{
				array5[m - win.Row0] = l;
			}
		}
		List<int>[] array6 = new List<int>[tiles.Count];
		for (int n = 0; n < array6.Length; n++)
		{
			array6[n] = new List<int>();
		}
		int[] triangles = whole.Triangles;
		for (int num = 0; num < triangles.Length; num += 3)
		{
			int num2 = triangles[num];
			int num3 = triangles[num + 1];
			int num4 = triangles[num + 2];
			int num5 = Math.Min(array[num2], Math.Min(array[num3], array[num4])) - win.Col0;
			int num6 = Math.Min(array2[num2], Math.Min(array2[num3], array2[num4])) - win.Row0;
			int num7 = array4[num5];
			int num8 = array5[num6];
			if (num7 < 0 || num8 < 0)
			{
				throw new TerraException(Messages.E301("a triangle lies outside every block"));
			}
			List<int> obj = array6[num8 * cols + num7];
			obj.Add(num2);
			obj.Add(num3);
			obj.Add(num4);
		}
		List<SurfaceResult> list = new List<SurfaceResult>();
		for (int num9 = 0; num9 < tiles.Count; num9++)
		{
			GridWindow gridWindow3 = array3[num9];
			bool[] array7 = new bool[vertexCount];
			foreach (int item in array6[num9])
			{
				array7[item] = true;
			}
			int[] map = new int[vertexCount];
			Compat.Fill(map, -1);
			int num10 = 0;
			for (int num11 = 0; num11 < vertexCount; num11++)
			{
				if (array7[num11])
				{
					map[num11] = num10++;
				}
			}
			double[] array8 = new double[3 * num10];
			for (int num12 = 0; num12 < vertexCount; num12++)
			{
				if (map[num12] >= 0)
				{
					array8[3 * map[num12]] = whole.Vertices[3 * num12];
					array8[3 * map[num12] + 1] = whole.Vertices[3 * num12 + 1];
					array8[3 * map[num12] + 2] = whole.Vertices[3 * num12 + 2];
				}
			}
			int[] array9 = array6[num9].Select((int q) => map[q]).ToArray();
			int[] array10 = new int[gridWindow3.Count];
			Compat.Fill(array10, -1);
			for (int num13 = 0; num13 < gridWindow3.Rows; num13++)
			{
				for (int num14 = 0; num14 < gridWindow3.Cols; num14++)
				{
					int num15 = index[(gridWindow3.Row0 - win.Row0 + num13) * cols2 + (gridWindow3.Col0 - win.Col0 + num14)];
					if (num15 >= 0 && map[num15] >= 0)
					{
						array10[num13 * gridWindow3.Cols + num14] = map[num15];
					}
				}
			}
			bool[] array11 = null;
			bool[] filledMask = whole.FilledMask;
			if (filledMask != null)
			{
				array11 = new bool[gridWindow3.Count];
				for (int num16 = 0; num16 < gridWindow3.Rows; num16++)
				{
					for (int num17 = 0; num17 < gridWindow3.Cols; num17++)
					{
						array11[num16 * gridWindow3.Cols + num17] = filledMask[(gridWindow3.Row0 - win.Row0 + num16) * cols2 + (gridWindow3.Col0 - win.Col0 + num17)];
					}
				}
			}
			BuildLog buildLog = new BuildLog();
			foreach (string line in whole.Log.Lines)
			{
				buildLog.Add("surface", line);
			}
			buildLog.Add("tile", $"block {num9 + 1}: nodes {gridWindow3.Cols} x {gridWindow3.Rows}, {array9.Length / 3} triangles cut from the whole surface");
			list.Add(new SurfaceResult(array8, array9, new NodeMap(gridWindow3, array10), buildLog, gridWindow3, array11, Sensitivity(array8, array9), whole.AchievedMaxError, whole.ModeLabel));
		}
		return list;
	}

	private static DiagonalSensitivity Sensitivity(double[] v, int[] t)
	{
		Dictionary<long, (int, int)> dictionary = new Dictionary<long, (int, int)>(MixedLongComparer.Instance);
		List<double> list = new List<double>();
		for (int i = 0; i < t.Length; i += 3)
		{
			for (int j = 0; j < 3; j++)
			{
				int num = t[i + j];
				int num2 = t[i + (j + 1) % 3];
				int num3 = t[i + (j + 2) % 3];
				long key = ((long)Math.Min(num, num2) << 32) | (uint)Math.Max(num, num2);
				if (dictionary.TryGetValue(key, out var value))
				{
					double num4 = v[3 * num] - v[3 * num2];
					double num5 = v[3 * num + 1] - v[3 * num2 + 1];
					if (num4 != 0.0 && num5 != 0.0)
					{
						double num6 = (v[3 * num + 2] + v[3 * num2 + 2]) / 2.0;
						double num7 = (v[3 * value.Item1 + 2] + v[3 * num3 + 2]) / 2.0;
						list.Add(Math.Abs(num6 - num7));
					}
				}
				else
				{
					dictionary[key] = (num3, num3);
				}
			}
		}
		if (list.Count == 0)
		{
			return new DiagonalSensitivity(0L, 0.0, 0.0, 0.0);
		}
		list.Sort();
		return new DiagonalSensitivity(list.Count, list[(int)Math.Ceiling(0.5 * (double)list.Count) - 1], list[(int)Math.Ceiling(0.99 * (double)list.Count) - 1], list[list.Count - 1]);
	}

	public static List<KeySpec>[] PlanKeys(IReadOnlyList<SurfaceResult> tops, int cols, int rows, TileKeyOptions o, double baseZ, double step)
	{
		List<KeySpec>[] array = new List<KeySpec>[tops.Count];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new List<KeySpec>();
		}
		if (o.Mode == TileKeyMode.None || tops.Count < 2)
		{
			return array;
		}
		if (o.CountPerEdge < 1 || o.WidthNodes < 1 || !(o.Depth > 0.0) || !(o.HeightFraction > 0.0) || !(o.HeightFraction <= 0.9) || !Compat.IsFinite(o.Depth))
		{
			throw new TerraException(SolidMessages.E783($"count {o.CountPerEdge}, width {o.WidthNodes} nodes, depth {o.Depth}, height fraction {o.HeightFraction}"));
		}
		(double, double, double, double)[] bb = tops.Select(Extent).ToArray();
		for (int j = 0; j < rows; j++)
		{
			for (int k = 0; k < cols; k++)
			{
				int num = j * cols + k;
				if (k + 1 < cols)
				{
					AddFace(array, tops, bb, num, num + 1, east: true, o, baseZ, step);
				}
				if (j + 1 < rows)
				{
					AddFace(array, tops, bb, num, num + cols, east: false, o, baseZ, step);
				}
			}
		}
		return array;
	}

	private static (double x0, double x1, double y0, double y1) Extent(SurfaceResult s)
	{
		double num = double.MaxValue;
		double num2 = double.MinValue;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		for (int i = 0; i < s.Vertices.Length; i += 3)
		{
			num = Math.Min(num, s.Vertices[i]);
			num2 = Math.Max(num2, s.Vertices[i]);
			num3 = Math.Min(num3, s.Vertices[i + 1]);
			num4 = Math.Max(num4, s.Vertices[i + 1]);
		}
		return (x0: num, x1: num2, y0: num3, y1: num4);
	}

	private static void AddFace(List<KeySpec>[] plan, IReadOnlyList<SurfaceResult> tops, (double x0, double x1, double y0, double y1)[] bb, int a, int b, bool east, TileKeyOptions o, double baseZ, double step)
	{
		double num = (east ? Math.Max(bb[a].y0, bb[b].y0) : Math.Max(bb[a].x0, bb[b].x0));
		double num2 = (east ? Math.Min(bb[a].y1, bb[b].y1) : Math.Min(bb[a].x1, bb[b].x1));
		double num3 = (east ? bb[a].x1 : bb[a].y0);
		double num4 = (east ? Math.Min(bb[a].x1 - bb[a].x0, bb[b].x1 - bb[b].x0) : Math.Min(bb[a].y1 - bb[a].y0, bb[b].y1 - bb[b].y0));
		int num5 = (int)Math.Round((num2 - num) / step) + 1;
		if (o.Depth >= num4 / 4.0)
		{
			throw new TerraException(SolidMessages.E783($"depth {o.Depth} is not below a quarter of the tile size {num4}"));
		}
		List<(int, int)> list = new List<(int, int)>();
		int num6;
		int num7;
		for (int i = 0; i < o.CountPerEdge; list.Add((num6, num7)), i++)
		{
			num6 = (int)Math.Round((double)(i + 1) * ((double)num5 - 1.0) / (double)(o.CountPerEdge + 1) - (double)o.WidthNodes / 2.0);
			num7 = num6 + o.WidthNodes;
			if (num6 >= 1 && num7 <= num5 - 2)
			{
				if (list.Count <= 0)
				{
					continue;
				}
				if (num6 > list[list.Count - 1].Item2)
				{
					continue;
				}
			}
			throw new TerraException(SolidMessages.E783($"{o.CountPerEdge} key(s) of {o.WidthNodes} nodes do not fit on a face of {num5} nodes"));
		}
		foreach (var item3 in list)
		{
			int item = item3.Item1;
			int item2 = item3.Item2;
			double num8 = num + (double)item * step;
			double num9 = num + (double)item2 * step;
			double num10 = double.MaxValue;
			int[] array = new int[2] { a, b };
			foreach (int index in array)
			{
				double[] vertices = tops[index].Vertices;
				for (int k = 0; k < vertices.Length; k += 3)
				{
					double num11 = (east ? vertices[k + 1] : vertices[k]);
					double value = (east ? (vertices[k] - num3) : (vertices[k + 1] - num3));
					if (num11 >= num8 - step - 1E-09 && num11 <= num9 + step + 1E-09 && Math.Abs(value) <= o.Depth + step + 1E-09)
					{
						num10 = Math.Min(num10, vertices[k + 2]);
					}
				}
			}
			double num12 = baseZ + o.HeightFraction * (num10 - baseZ);
			if (!(num12 > baseZ) || !(num12 < num10))
			{
				throw new TerraException(SolidMessages.E783($"no room for a key above the base (lowest terrain {num10}, base {baseZ})"));
			}
			plan[a].Add(new KeySpec(east ? 1 : 0, num8, num9, Pin: true, o.Depth, num12));
			plan[b].Add(new KeySpec(east ? 3 : 2, num8, num9, Pin: false, o.Depth, num12));
		}
	}

	public static SolidResult BuildTileSolid(SurfaceResult top, double baseZ, IReadOnlyList<KeySpec> keys, bool cleanWalls, BuildLog log)
	{
		double[] v = top.Vertices;
		int[] triangles = top.Triangles;
		List<int> list = SolidBoundary.Loop(v, triangles);
		double num = double.MaxValue;
		for (int k = 2; k < v.Length; k += 3)
		{
			num = Math.Min(num, v[k]);
		}
		if (!(baseZ < num))
		{
			throw new TerraException(new Msg("E410", Severity.Block, "The base elevation must be below the lowest terrain point.", $"base {baseZ}, lowest {num}", "Choose a lower base."));
		}
		double x0 = double.MaxValue;
		double x1 = double.MinValue;
		double y0 = double.MaxValue;
		double y1 = double.MinValue;
		foreach (int item2 in list)
		{
			x0 = Math.Min(x0, v[3 * item2]);
			x1 = Math.Max(x1, v[3 * item2]);
			y0 = Math.Min(y0, v[3 * item2 + 1]);
			y1 = Math.Max(y1, v[3 * item2 + 1]);
		}
		if (!list.All((int i) => v[3 * i] == x0 || v[3 * i] == x1 || v[3 * i + 1] == y0 || v[3 * i + 1] == y1))
		{
			throw new TerraException(SolidMessages.E783("the block is not a full rectangle (nodata or a non-rectangular area)"));
		}
		MeshAssembler meshAssembler = new MeshAssembler(v, triangles);
		int count = list.FindIndex((int i) => v[3 * i] == x0 && v[3 * i + 1] == y0);
		List<int> list2 = list.Skip(count).Concat(list.Take(count)).ToList();
		List<(double, double, double)>[] array = new List<(double, double, double)>[4];
		for (int l = 0; l < 4; l++)
		{
			array[l] = new List<(double, double, double)>();
		}
		int num2 = 0;
		for (int m = 0; m < list2.Count; m++)
		{
			int num3 = list2[m];
			(double, double, double) item = (v[3 * num3], v[3 * num3 + 1], v[3 * num3 + 2]);
			if (num2 == 0 && item.Item1 == x1 && m > 0)
			{
				num2 = 1;
			}
			if (num2 == 1 && item.Item2 == y1)
			{
				num2 = 2;
			}
			if (num2 == 2 && item.Item1 == x0)
			{
				num2 = 3;
			}
			array[num2].Add(item);
		}
		for (int n = 0; n < 4; n++)
		{
			array[n].Add(array[(n + 1) % 4][0]);
		}
		(double, double)[] array2 = new(double, double)[4]
		{
			(0.0, -1.0),
			(1.0, 0.0),
			(0.0, 1.0),
			(-1.0, 0.0)
		};
		List<(double, double, double)> list3 = new List<(double, double, double)>();
		int num4 = 0;
		int num5 = 0;
		for (int s = 0; s < 4; s++)
		{
			List<(double x, double y, double z)> pts = array[s];
			int count2 = pts.Count;
			(double, double) tuple = array2[s];
			bool alongX = s % 2 == 0;
			bool ascending = s == 0 || s == 1;
			List<(int, int, KeySpec)> list4 = new List<(int, int, KeySpec)>();
			foreach (KeySpec j in keys.Where((KeySpec q) => q.Side == s))
			{
				double tol = 1E-06 * Math.Max(1E-09, Math.Abs(j.Hi - j.Lo));
				int num6 = pts.FindIndex(((double x, double y, double z) p) => Math.Abs(Along(p) - (ascending ? j.Lo : j.Hi)) <= tol);
				int num7 = pts.FindIndex(((double x, double y, double z) p) => Math.Abs(Along(p) - (ascending ? j.Hi : j.Lo)) <= tol);
				if (num6 < 1 || num7 < 0 || num7 > count2 - 2)
				{
					throw new TerraException(SolidMessages.E783($"key at {j.Lo}..{j.Hi} does not sit on nodes of side {s}"));
				}
				list4.Add((num6, num7, j));
			}
			list4.Sort(((int ia, int ib, KeySpec k) p, (int ia, int ib, KeySpec k) q) => p.ia.CompareTo(q.ia));
			List<(double x, double y, double z)> bottom = new List<(double, double, double)>();
			List<(double, double, double)> list5 = new List<(double, double, double)>();
			int q2;
			for (q2 = 0; q2 < count2; q2++)
			{
				if (q2 == count2 - 1)
				{
					BottomNode(q2);
					break;
				}
				(int, int, KeySpec) tuple2 = list4.FirstOrDefault<(int, int, KeySpec)>(((int ia, int ib, KeySpec k) r) => r.ia == q2);
				if (tuple2.Item3 != null)
				{
					double num8 = (tuple2.Item3.Pin ? 1 : (-1));
					double num9 = tuple2.Item3.Depth * num8;
					(double, double) tuple3 = (pts[tuple2.Item1].x, pts[tuple2.Item1].y);
					(double, double) tuple4 = (pts[tuple2.Item2].x, pts[tuple2.Item2].y);
					(double, double) tuple5 = (tuple3.Item1 + num9 * tuple.Item1, tuple3.Item2 + num9 * tuple.Item2);
					(double, double) tuple6 = (tuple4.Item1 + num9 * tuple.Item1, tuple4.Item2 + num9 * tuple.Item2);
					double topZ = tuple2.Item3.TopZ;
					BottomNode(q2);
					bottom.Add((tuple3.Item1, tuple3.Item2, topZ));
					bottom.Add((tuple4.Item1, tuple4.Item2, topZ));
					list5.Add((tuple3.Item1, tuple3.Item2, baseZ));
					list5.Add((tuple5.Item1, tuple5.Item2, baseZ));
					list5.Add((tuple6.Item1, tuple6.Item2, baseZ));
					BottomNode(tuple2.Item2);
					(double, double) tuple7 = ((!alongX) ? (ascending ? (0.0, 1.0) : (0.0, -1.0)) : (ascending ? (1.0, 0.0) : (-1.0, 0.0)));
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(tuple3.Item1, tuple3.Item2, topZ),
						(tuple4.Item1, tuple4.Item2, topZ),
						(tuple6.Item1, tuple6.Item2, topZ),
						(tuple5.Item1, tuple5.Item2, topZ)
					}, (x: 0.0, y: 0.0, z: num8));
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(tuple5.Item1, tuple5.Item2, baseZ),
						(tuple6.Item1, tuple6.Item2, baseZ),
						(tuple6.Item1, tuple6.Item2, topZ),
						(tuple5.Item1, tuple5.Item2, topZ)
					}, (x: tuple.Item1, y: tuple.Item2, z: 0.0));
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(tuple3.Item1, tuple3.Item2, baseZ),
						(tuple5.Item1, tuple5.Item2, baseZ),
						(tuple5.Item1, tuple5.Item2, topZ),
						(tuple3.Item1, tuple3.Item2, topZ)
					}, (x: (0.0 - tuple7.Item1) * num8, y: (0.0 - tuple7.Item2) * num8, z: 0.0));
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(tuple4.Item1, tuple4.Item2, baseZ),
						(tuple6.Item1, tuple6.Item2, baseZ),
						(tuple6.Item1, tuple6.Item2, topZ),
						(tuple4.Item1, tuple4.Item2, topZ)
					}, (x: tuple7.Item1 * num8, y: tuple7.Item2 * num8, z: 0.0));
					if (tuple2.Item3.Pin)
					{
						num4++;
					}
					else
					{
						num5++;
					}
					list5.Add((tuple4.Item1, tuple4.Item2, baseZ));
					q2 = tuple2.Item2;
				}
				else
				{
					BottomNode(q2);
					if (!cleanWalls || q2 == 0)
					{
						list5.Add((pts[q2].x, pts[q2].y, baseZ));
					}
				}
			}
			if (cleanWalls)
			{
				bottom = Simplify(bottom);
			}
			List<(double, double, double)> list6 = new List<(double, double, double)>(pts);
			for (int num10 = bottom.Count - 1; num10 >= 0; num10--)
			{
				list6.Add(bottom[num10]);
			}
			meshAssembler.Polygon(list6, (x: tuple.Item1, y: tuple.Item2, z: 0.0));
			list3.AddRange(list5);
			double Along((double x, double y, double z) p)
			{
				if (!alongX)
				{
					return p.y;
				}
				return p.x;
			}
			void BottomNode(int i)
			{
				bottom.Add((pts[i].x, pts[i].y, baseZ));
			}
		}
		meshAssembler.Polygon(Dedupe(list3), (x: 0.0, y: 0.0, z: -1.0));
		log.Add("solid", $"base=FLAT tile with {num4} pin(s) and {num5} slot(s) cleanWalls={cleanWalls} faces={meshAssembler.TriangleCount}");
		return new SolidResult(meshAssembler.Vertices, meshAssembler.Triangles, baseZ, triangles.Length / 3, v.Length / 3, log, "FLAT");
	}

	private static List<(double x, double y, double z)> Dedupe(List<(double x, double y, double z)> p)
	{
		List<(double, double, double)> list = new List<(double, double, double)>();
		foreach (var item in p)
		{
			if (list.Count != 0)
			{
				(double, double, double) tuple = list[list.Count - 1];
				(double, double, double) tuple2 = item;
				if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2 && tuple.Item3 == tuple2.Item3)
				{
					continue;
				}
			}
			list.Add(item);
		}
		if (list.Count > 1)
		{
			(double, double, double) tuple2 = list[0];
			(double, double, double) tuple = list[list.Count - 1];
			if (tuple2.Item1 == tuple.Item1 && tuple2.Item2 == tuple.Item2 && tuple2.Item3 == tuple.Item3)
			{
				list.RemoveAt(list.Count - 1);
			}
		}
		return list;
	}

	private static List<(double x, double y, double z)> Simplify(List<(double x, double y, double z)> p)
	{
		List<(double, double, double)> list = new List<(double, double, double)> { p[0] };
		for (int i = 1; i < p.Count - 1; i++)
		{
			(double, double, double) tuple = list[list.Count - 1];
			(double, double, double) item = p[i];
			(double, double, double) tuple2 = p[i + 1];
			double num = (item.Item2 - tuple.Item2) * (tuple2.Item3 - item.Item3) - (item.Item3 - tuple.Item3) * (tuple2.Item2 - item.Item2);
			double num2 = (item.Item3 - tuple.Item3) * (tuple2.Item1 - item.Item1) - (item.Item1 - tuple.Item1) * (tuple2.Item3 - item.Item3);
			double num3 = (item.Item1 - tuple.Item1) * (tuple2.Item2 - item.Item2) - (item.Item2 - tuple.Item2) * (tuple2.Item1 - item.Item1);
			if (num != 0.0 || num2 != 0.0 || num3 != 0.0)
			{
				list.Add(item);
			}
		}
		list.Add(p[p.Count - 1]);
		return list;
	}
}
