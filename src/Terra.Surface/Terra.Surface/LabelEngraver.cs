using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class LabelEngraver
{
	public static EngraveResult Engrave(SolidResult flat, LabelSet labels, double depth)
	{
		if (flat.BaseKind != "FLAT")
		{
			throw new TerraException(SolidMessages.E784("only the flat base can be engraved"));
		}
		if (!(depth > 0.0) || !Compat.IsFinite(depth))
		{
			throw new TerraException(SolidMessages.E784($"engraving depth {depth}"));
		}
		double baseZ = flat.BaseElevation;
		double[] v = flat.Vertices;
		int[] triangles = flat.Triangles;
		List<int> list = new List<int>();
		HashSet<int> hashSet = new HashSet<int>();
		List<(int, int)> list2 = new List<(int, int)>();
		int num = 0;
		for (int l = 0; l < triangles.Length; l += 3)
		{
			int num2 = triangles[l];
			int num3 = triangles[l + 1];
			int num4 = triangles[l + 2];
			bool num5 = v[3 * num2 + 2] == baseZ && v[3 * num3 + 2] == baseZ && v[3 * num4 + 2] == baseZ;
			double num6 = (v[3 * num3] - v[3 * num2]) * (v[3 * num4 + 1] - v[3 * num2 + 1]) - (v[3 * num3 + 1] - v[3 * num2 + 1]) * (v[3 * num4] - v[3 * num2]);
			if (num5 && num6 < 0.0)
			{
				hashSet.Add(num2);
				hashSet.Add(num3);
				hashSet.Add(num4);
				list2.Add((num2, num3));
				list2.Add((num3, num4));
				list2.Add((num4, num2));
				num++;
			}
			else
			{
				list.Add(num2);
				list.Add(num3);
				list.Add(num4);
			}
		}
		if (hashSet.Count == 0)
		{
			throw new TerraException(SolidMessages.E784("no flat base found"));
		}
		double num7 = double.MaxValue;
		double num8 = double.MinValue;
		double num9 = double.MaxValue;
		double num10 = double.MinValue;
		for (int m = 0; m < flat.TopVertexCount; m++)
		{
			num7 = Math.Min(num7, v[3 * m]);
			num8 = Math.Max(num8, v[3 * m]);
			num9 = Math.Min(num9, v[3 * m + 1]);
			num10 = Math.Max(num10, v[3 * m + 1]);
		}
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		HashSet<long> hashSet2 = new HashSet<long>(MixedLongComparer.Instance);
		foreach (var (num11, num12) in list2)
		{
			hashSet2.Add(((long)num11 << 32) | (uint)num12);
		}
		foreach (var (num13, num14) in list2)
		{
			if (!hashSet2.Contains(((long)num14 << 32) | (uint)num13) && !dictionary.TryAdd(num13, num14))
			{
				throw new TerraException(SolidMessages.E784("the base outline touches itself"));
			}
		}
		List<int> outline = new List<int>();
		int num15 = dictionary.Keys.Min();
		int value = num15;
		do
		{
			outline.Add(value);
			if (!dictionary.TryGetValue(value, out value))
			{
				throw new TerraException(SolidMessages.E784("the base outline is open"));
			}
		}
		while (value != num15 && outline.Count <= dictionary.Count);
		if (outline.Count != dictionary.Count)
		{
			throw new TerraException(SolidMessages.E784("the base has several outlines"));
		}
		double num16 = 0.0;
		for (int n = 0; n < outline.Count; n++)
		{
			int num17 = outline[n];
			int num18 = outline[(n + 1) % outline.Count];
			num16 += v[3 * num17] * v[3 * num18 + 1] - v[3 * num18] * v[3 * num17 + 1];
		}
		if (num16 < 0.0)
		{
			outline.Reverse();
		}
		int num19 = Corner(num7, num9);
		int num20 = Corner(num8, num9);
		int num21 = Corner(num8, num10);
		int num22 = Corner(num7, num10);
		double strokeWidth = labels.StrokeWidth;
		double num23 = strokeWidth / 3.0;
		if (!(num23 > 0.0))
		{
			throw new TerraException(SolidMessages.E784("stroke width is zero"));
		}
		(double, double, double, double) block = labels.Block;
		double num24 = block.Item1 - 3.0 * num23;
		double num25 = block.Item2 - 3.0 * num23;
		int nxp = (int)Math.Ceiling((block.Item3 - block.Item1) / num23) + 6;
		int nyp = (int)Math.Ceiling((block.Item4 - block.Item2) / num23) + 6;
		if ((long)nxp * (long)nyp > 6000000)
		{
			throw new TerraException(SolidMessages.E784(System.FormattableString.Invariant($"the label would need {(long)nxp * (long)nyp:N0} pixels")));
		}
		double[] xs = new double[nxp + 1];
		double[] ys = new double[nyp + 1];
		for (int num26 = 0; num26 <= nxp; num26++)
		{
			xs[num26] = num24 + (double)num26 * num23;
		}
		for (int num27 = 0; num27 <= nyp; num27++)
		{
			ys[num27] = num25 + (double)num27 * num23;
		}
		if (!(xs[0] > num7) || !(xs[nxp] < num8) || !(ys[0] > num9) || !(ys[nyp] < num10))
		{
			throw new TerraException(SolidMessages.E784(System.FormattableString.Invariant($"the label window {xs[0]:F2}..{xs[nxp]:F2} x {ys[0]:F2}..{ys[nyp]:F2} does not fit inside the base {num7:F2}..{num8:F2} x {num9:F2}..{num10:F2}")));
		}
		bool[,] pocket = new bool[nxp, nyp];
		double num28 = strokeWidth / 2.0 * (strokeWidth / 2.0);
		foreach (IReadOnlyList<(double, double, double)> allPolyline in labels.AllPolylines)
		{
			for (int num29 = 0; num29 + 1 < allPolyline.Count; num29++)
			{
				(double, double, double) tuple3 = allPolyline[num29];
				(double, double, double) tuple4 = allPolyline[num29 + 1];
				int num30 = Math.Max(0, (int)Math.Floor((Math.Min(tuple3.Item1, tuple4.Item1) - strokeWidth / 2.0 - num24) / num23));
				int num31 = Math.Min(nxp - 1, (int)Math.Ceiling((Math.Max(tuple3.Item1, tuple4.Item1) + strokeWidth / 2.0 - num24) / num23));
				int num32 = Math.Max(0, (int)Math.Floor((Math.Min(tuple3.Item2, tuple4.Item2) - strokeWidth / 2.0 - num25) / num23));
				int num33 = Math.Min(nyp - 1, (int)Math.Ceiling((Math.Max(tuple3.Item2, tuple4.Item2) + strokeWidth / 2.0 - num25) / num23));
				double num34 = tuple4.Item1 - tuple3.Item1;
				double num35 = tuple4.Item2 - tuple3.Item2;
				double num36 = num34 * num34 + num35 * num35;
				for (int num37 = num30; num37 <= num31; num37++)
				{
					for (int num38 = num32; num38 <= num33; num38++)
					{
						double num39 = (xs[num37] + xs[num37 + 1]) / 2.0;
						double num40 = (ys[num38] + ys[num38 + 1]) / 2.0;
						double num41 = ((num36 == 0.0) ? 0.0 : Compat.Clamp(((num39 - tuple3.Item1) * num34 + (num40 - tuple3.Item2) * num35) / num36, 0.0, 1.0));
						double num42 = num39 - (tuple3.Item1 + num41 * num34);
						double num43 = num40 - (tuple3.Item2 + num41 * num35);
						if (num42 * num42 + num43 * num43 <= num28)
						{
							pocket[num37, num38] = true;
						}
					}
				}
			}
		}
		for (int num44 = 0; num44 < nxp; num44++)
		{
			pocket[num44, 0] = false;
			pocket[num44, nyp - 1] = false;
		}
		for (int num45 = 0; num45 < nyp; num45++)
		{
			pocket[0, num45] = false;
			pocket[nxp - 1, num45] = false;
		}
		bool flag = true;
		while (flag)
		{
			flag = false;
			for (int num46 = 0; num46 + 1 < nxp; num46++)
			{
				for (int num47 = 0; num47 + 1 < nyp; num47++)
				{
					bool flag2 = pocket[num46, num47];
					bool flag3 = pocket[num46 + 1, num47];
					bool flag4 = pocket[num46, num47 + 1];
					bool flag5 = pocket[num46 + 1, num47 + 1];
					if (flag2 && flag5 && !flag3 && !flag4)
					{
						if (num46 + 1 < nxp - 1 && num47 > 0)
						{
							pocket[num46 + 1, num47] = true;
							flag = true;
						}
						else
						{
							pocket[num46, num47] = false;
							flag = true;
						}
					}
					else if (flag3 && flag4 && !flag2 && !flag5)
					{
						if (num46 > 0 && num47 > 0)
						{
							pocket[num46, num47] = true;
							flag = true;
						}
						else
						{
							pocket[num46 + 1, num47] = false;
							flag = true;
						}
					}
				}
			}
		}
		int num48 = 0;
		bool[,] array = pocket;
		int upperBound = array.GetUpperBound(0);
		int upperBound2 = array.GetUpperBound(1);
		for (int num49 = array.GetLowerBound(0); num49 <= upperBound; num49++)
		{
			for (int num50 = array.GetLowerBound(1); num50 <= upperBound2; num50++)
			{
				if (array[num49, num50])
				{
					num48++;
				}
			}
		}
		if (num48 == 0)
		{
			throw new TerraException(SolidMessages.E784("the label has no strokes"));
		}
		MeshAssembler meshAssembler = new MeshAssembler(v, list.ToArray());
		double num51 = baseZ + depth;
		(double, double, double) outward = (0.0, 0.0, -1.0);
		bool[] rowHas = new bool[nyp];
		for (int num52 = 0; num52 < nyp; num52++)
		{
			for (int num53 = 0; num53 < nxp; num53++)
			{
				if (pocket[num53, num52])
				{
					rowHas[num52] = true;
					break;
				}
			}
		}
		List<int> list3 = new List<int>();
		for (int num54 = 0; num54 <= nyp; num54++)
		{
			if (num54 == 0 || num54 == nyp || RowHas(num54 - 1) || RowHas(num54))
			{
				list3.Add(num54);
			}
		}
		Dictionary<int, List<int>> bpCache = new Dictionary<int, List<int>>();
		List<(double, double)> list4 = list3.Select((int k) => (xs[0], ys[k])).ToList();
		List<(double, double)> source = list3.Select((int k) => (xs[nxp], ys[k])).ToList();
		List<(double, double)> list5 = new List<(double, double)>();
		list5.Add((xs[0], ys[0]));
		list5.AddRange(from i in B(0)
			select (xs[i], ys[0]));
		list5.Add((xs[nxp], ys[0]));
		List<(double, double)> list6 = new List<(double, double)> { (xs[0], ys[nyp]) };
		list6.AddRange(from i in B(nyp)
			select (xs[i], ys[nyp]));
		list6.Add((xs[nxp], ys[nyp]));
		List<(double x, double y)> source2 = Chain(num19, num20);
		List<(double, double)> source3 = Chain(num20, num21);
		List<(double, double)> source4 = Chain(num21, num22);
		List<(double, double)> source5 = Chain(num22, num19);
		List<(double, double, double)> list7 = source2.Select(((double x, double y) q) => (x: q.x, y: q.y, baseZ: baseZ)).ToList();
		foreach (var item5 in Enumerable.Reverse(list5))
		{
			list7.Add(Z(item5));
		}
		meshAssembler.Polygon(list7, outward);
		List<(double, double, double)> list8 = source3.Select<(double, double), (double, double, double)>(((double x, double y) q) => (x: q.x, y: q.y, baseZ: baseZ)).ToList();
		foreach (var item6 in Enumerable.Reverse(source))
		{
			list8.Add(Z(item6));
		}
		meshAssembler.Polygon(list8, outward);
		List<(double, double, double)> list9 = source4.Select<(double, double), (double, double, double)>(((double x, double y) q) => (x: q.x, y: q.y, baseZ: baseZ)).ToList();
		foreach (var item7 in list6)
		{
			list9.Add(Z(item7));
		}
		meshAssembler.Polygon(list9, outward);
		List<(double, double, double)> list10 = source5.Select<(double, double), (double, double, double)>(((double x, double y) q) => (x: q.x, y: q.y, baseZ: baseZ)).ToList();
		foreach (var item8 in list4)
		{
			list10.Add(Z(item8));
		}
		meshAssembler.Polygon(list10, outward);
		for (int num55 = 0; num55 + 1 < list3.Count; num55++)
		{
			int num56 = list3[num55];
			int num57 = list3[num55 + 1];
			bool num58 = RowHas(num56);
			List<(int, int, bool)> list11 = new List<(int, int, bool)>();
			if (!num58)
			{
				list11.Add((0, nxp, false));
			}
			else
			{
				int num59 = 0;
				while (num59 < nxp)
				{
					int item = num59;
					bool flag6;
					for (flag6 = pocket[num59, num56]; num59 < nxp && pocket[num59, num56] == flag6; num59++)
					{
					}
					list11.Add((item, num59, flag6));
				}
			}
			foreach (var item9 in list11)
			{
				int item2 = item9.Item1;
				int item3 = item9.Item2;
				double item4 = (item9.Item3 ? num51 : baseZ);
				List<(double, double, double)> list12 = new List<(double, double, double)> { (xs[item2], ys[num56], item4) };
				foreach (int item10 in B(num56))
				{
					if (item10 > item2 && item10 < item3)
					{
						list12.Add((xs[item10], ys[num56], item4));
					}
				}
				list12.Add((xs[item3], ys[num56], item4));
				list12.Add((xs[item3], ys[num57], item4));
				foreach (int item11 in Enumerable.Reverse(B(num57)))
				{
					if (item11 > item2 && item11 < item3)
					{
						list12.Add((xs[item11], ys[num57], item4));
					}
				}
				list12.Add((xs[item2], ys[num57], item4));
				meshAssembler.Polygon(list12, outward);
			}
		}
		foreach (int item12 in list3)
		{
			if (item12 == 0 || item12 == nyp)
			{
				continue;
			}
			List<int> list13 = new List<int> { 0 };
			list13.AddRange(B(item12));
			list13.Add(nxp);
			for (int num60 = 0; num60 + 1 < list13.Count; num60++)
			{
				int num61 = list13[num60];
				int num62 = list13[num60 + 1];
				bool num63 = pocket[num61, item12 - 1];
				bool flag7 = pocket[num61, item12];
				if (num63 != flag7)
				{
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(xs[num61], ys[item12], baseZ),
						(xs[num62], ys[item12], baseZ),
						(xs[num62], ys[item12], num51),
						(xs[num61], ys[item12], num51)
					}, (x: 0.0, y: flag7 ? 1 : (-1), z: 0.0));
				}
			}
		}
		for (int num64 = 0; num64 < nyp; num64++)
		{
			if (!rowHas[num64])
			{
				continue;
			}
			for (int num65 = 1; num65 < nxp; num65++)
			{
				if (pocket[num65 - 1, num64] != pocket[num65, num64])
				{
					meshAssembler.Polygon(new(double, double, double)[4]
					{
						(xs[num65], ys[num64], baseZ),
						(xs[num65], ys[num64 + 1], baseZ),
						(xs[num65], ys[num64 + 1], num51),
						(xs[num65], ys[num64], num51)
					}, (x: pocket[num65, num64] ? 1 : (-1), y: 0.0, z: 0.0));
				}
			}
		}
		double num66 = 0.0;
		for (int num67 = 0; num67 < nxp; num67++)
		{
			for (int num68 = 0; num68 < nyp; num68++)
			{
				if (pocket[num67, num68])
				{
					num66 += (xs[num67 + 1] - xs[num67]) * (ys[num68 + 1] - ys[num68]);
				}
			}
		}
		BuildLog buildLog = new BuildLog();
		foreach (string line in flat.Log.Lines)
		{
			string text;
			if (!line.StartsWith("solid: "))
			{
				text = line;
			}
			else
			{
				string text2 = line;
				text = text2.Substring(7, text2.Length - 7);
			}
			buildLog.Add("solid", text);
		}
		buildLog.Add("label", System.FormattableString.Invariant($"engraved {num48:N0} pixels of {num23:G4} m, depth {depth} m, window {xs[0]:F2}..{xs[nxp]:F2} x {ys[0]:F2}..{ys[nyp]:F2}; base faces {num} replaced by {meshAssembler.TriangleCount - list.Count / 3}"));
		SolidResult solidResult = new SolidResult(meshAssembler.Vertices, meshAssembler.Triangles, baseZ, flat.TopTriangleCount, flat.TopVertexCount, buildLog, flat.BaseKind);
		TopologyReport topologyReport = Topology.Check(solidResult.Vertices, solidResult.Triangles);
		if (!topologyReport.IsValidSolid)
		{
			throw new TerraException(SolidMessages.E784($"the engraved base would not be a closed solid (the window collides with alignment keys or the outline): {topologyReport}"));
		}
		return new EngraveResult(solidResult, num48, num23, num66 * depth, (x0: xs[0], y0: ys[0], x1: xs[nxp], y1: ys[nyp]));
		List<int> B(int k)
		{
			if (!bpCache.TryGetValue(k, out List<int> value2))
			{
				value2 = (bpCache[k] = (from i in Bp(k - 1).Union(Bp(k))
					orderby i
					select i).ToList());
			}
			return value2;
		}
		List<int> Bp(int row)
		{
			List<int> list15 = new List<int>();
			if (row < 0 || row >= nyp)
			{
				return list15;
			}
			for (int num70 = 1; num70 < nxp; num70++)
			{
				if (pocket[num70, row] != pocket[num70 - 1, row])
				{
					list15.Add(num70);
				}
			}
			return list15;
		}
		List<(double x, double y)> Chain(int from, int to)
		{
			List<(double, double)> list14 = new List<(double, double)>();
			int num69 = from;
			while (true)
			{
				list14.Add((v[3 * outline[num69]], v[3 * outline[num69] + 1]));
				if (num69 == to)
				{
					break;
				}
				num69 = (num69 + 1) % outline.Count;
				if (list14.Count > outline.Count + 1)
				{
					throw new TerraException(SolidMessages.E784("the base corners are not in outline order"));
				}
			}
			return list14;
		}
		int Corner(double cx, double cy)
		{
			int num71 = outline.FindIndex((int i) => v[3 * i] == cx && v[3 * i + 1] == cy);
			if (num71 < 0)
			{
				throw new TerraException(SolidMessages.E784("the base outline has no corner where the terrain ends"));
			}
			return num71;
		}
		bool RowHas(int j)
		{
			if (j >= 0 && j < nyp)
			{
				return rowHas[j];
			}
			return false;
		}
		(double, double, double) Z((double x, double y) q)
		{
			return (q.x, q.y, baseZ);
		}
	}
}
