using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class MeshQuality
{
	public static MeshQualityResult Run(double[] verts, int[] tris, MeshQualityOptions o)
	{
		int num = verts.Length / 3;
		int num2 = tris.Length / 3;
		int[] vertexMap = Enumerable.Range(0, num).ToArray();
		int[] array = Enumerable.Range(0, num2).ToArray();
		double[] array2 = verts;
		int[] array3 = tris;
		int weldedVertices = 0;
		int repeatedVertexTriangles = 0;
		int zeroAreaTriangles = 0;
		int nonFiniteTriangles = 0;
		if (o.WeldExact)
		{
			(array2, array3, vertexMap, weldedVertices) = Weld(array2, array3);
		}
		if (o.RemoveDegenerate)
		{
			(int[] t, int[] map, int repeated, int zeroArea, int nonFinite) tuple2 = RemoveDegenerate(array2, array3, o.DegenerateArea);
			int[] item = tuple2.t;
			int[] item2 = tuple2.map;
			int item3 = tuple2.repeated;
			int item4 = tuple2.zeroArea;
			int item5 = tuple2.nonFinite;
			array3 = item;
			repeatedVertexTriangles = item3;
			zeroAreaTriangles = item4;
			nonFiniteTriangles = item5;
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = item2[i];
			}
		}
		int components = 0;
		int flippedTriangles = 0;
		int componentsFlippedOutward = 0;
		int nonManifoldEdges = 0;
		int inconsistentEdges = 0;
		int boundaryEdges = 0;
		if (o.UnifyNormals)
		{
			(array3, components, flippedTriangles, componentsFlippedOutward, nonManifoldEdges, inconsistentEdges, boundaryEdges) = UnifyNormals(array2, array3);
		}
		return new MeshQualityResult(array2, array3, vertexMap, array, new MeshQualityReport(num, array2.Length / 3, weldedVertices, num2, array3.Length / 3, repeatedVertexTriangles, zeroAreaTriangles, nonFiniteTriangles, components, flippedTriangles, componentsFlippedOutward, nonManifoldEdges, inconsistentEdges, boundaryEdges));
	}

	public static (double[] v, int[] t, int[] map, int welded) Weld(double[] verts, int[] tris)
	{
		int num = verts.Length / 3;
		int[] array = new int[num];
		Dictionary<(long, long, long), int> dictionary = new Dictionary<(long, long, long), int>();
		List<double> list = new List<double>(verts.Length);
		int num2 = 0;
		for (int i = 0; i < num; i++)
		{
			double num3 = verts[3 * i];
			double num4 = verts[3 * i + 1];
			double num5 = verts[3 * i + 2];
			bool flag = Compat.IsFinite(num3) && Compat.IsFinite(num4) && Compat.IsFinite(num5);
			if (flag && dictionary.TryGetValue((Bits(num3), Bits(num4), Bits(num5)), out var value))
			{
				array[i] = value;
				continue;
			}
			array[i] = num2;
			if (flag)
			{
				dictionary[(Bits(num3), Bits(num4), Bits(num5))] = num2;
			}
			list.Add(num3);
			list.Add(num4);
			list.Add(num5);
			num2++;
		}
		int[] array2 = new int[tris.Length];
		for (int j = 0; j < tris.Length; j++)
		{
			array2[j] = array[tris[j]];
		}
		return (v: list.ToArray(), t: array2, map: array, welded: num - num2);
		static long Bits(double d)
		{
			if (d != 0.0)
			{
				return BitConverter.DoubleToInt64Bits(d);
			}
			return 0L;
		}
	}

	public static (int[] t, int[] map, int repeated, int zeroArea, int nonFinite) RemoveDegenerate(double[] v, int[] tris, double minArea)
	{
		int num = tris.Length / 3;
		int[] array = new int[num];
		List<int> list = new List<int>(tris.Length);
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		for (int i = 0; i < num; i++)
		{
			int num6 = tris[3 * i];
			int num7 = tris[3 * i + 1];
			int num8 = tris[3 * i + 2];
			array[i] = -1;
			if (num6 == num7 || num7 == num8 || num6 == num8)
			{
				num2++;
				continue;
			}
			double num9 = v[3 * num6];
			double num10 = v[3 * num6 + 1];
			double num11 = v[3 * num6 + 2];
			double num12 = v[3 * num7];
			double num13 = v[3 * num7 + 1];
			double num14 = v[3 * num7 + 2];
			double num15 = v[3 * num8];
			double num16 = v[3 * num8 + 1];
			double num17 = v[3 * num8 + 2];
			if (!Compat.IsFinite(num9 + num10 + num11 + num12 + num13 + num14 + num15 + num16 + num17))
			{
				num4++;
				continue;
			}
			double num18 = num12 - num9;
			double num19 = num13 - num10;
			double num20 = num14 - num11;
			double num21 = num15 - num9;
			double num22 = num16 - num10;
			double num23 = num17 - num11;
			double num24 = num19 * num23 - num20 * num22;
			double num25 = num20 * num21 - num18 * num23;
			double num26 = num18 * num22 - num19 * num21;
			if (0.5 * Math.Sqrt(num24 * num24 + num25 * num25 + num26 * num26) <= minArea)
			{
				num3++;
				continue;
			}
			list.Add(num6);
			list.Add(num7);
			list.Add(num8);
			array[i] = num5++;
		}
		return (t: list.ToArray(), map: array, repeated: num2, zeroArea: num3, nonFinite: num4);
	}

	public static (int[] t, int components, int flipped, int outward, int nonManifold, int inconsistent, int boundary) UnifyNormals(double[] v, int[] tris)
	{
		int num = tris.Length / 3;
		int[] array = (int[])tris.Clone();
		Dictionary<long, List<(int, bool)>> dictionary = new Dictionary<long, List<(int, bool)>>(MixedLongComparer.Instance);
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				int num2 = array[3 * i + j];
				int num3 = array[3 * i + (j + 1) % 3];
				if (num2 != num3)
				{
					long key = ((num2 < num3) ? (((long)num2 << 32) | (uint)num3) : (((long)num3 << 32) | (uint)num2));
					if (!dictionary.TryGetValue(key, out var value))
					{
						value = (dictionary[key] = new List<(int, bool)>(2));
					}
					value.Add((i, num2 < num3));
				}
			}
		}
		int num4 = 0;
		int num5 = 0;
		List<(int, bool)>[] array2 = new List<(int, bool)>[num];
		foreach (KeyValuePair<long, List<(int, bool)>> item5 in dictionary)
		{
			List<(int, bool)> value2 = item5.Value;
			if (value2.Count == 1)
			{
				num5++;
				continue;
			}
			if (value2.Count > 2)
			{
				num4++;
				continue;
			}
			bool item = value2[0].Item2 == value2[1].Item2;
			List<(int, bool)>[] array3 = array2;
			int item2 = value2[0].Item1;
			(array3[item2] ?? (array3[item2] = new List<(int, bool)>())).Add((value2[1].Item1, item));
			array3 = array2;
			item2 = value2[1].Item1;
			(array3[item2] ?? (array3[item2] = new List<(int, bool)>())).Add((value2[0].Item1, item));
		}
		bool[] array4 = new bool[num];
		bool[] array5 = new bool[num];
		int[] array6 = new int[num];
		int num6 = 0;
		int num7 = 0;
		List<List<int>> list2 = new List<List<int>>();
		for (int k = 0; k < num; k++)
		{
			if (array5[k])
			{
				continue;
			}
			Queue<int> queue = new Queue<int>();
			queue.Enqueue(k);
			array5[k] = true;
			array6[k] = num6;
			List<int> list3 = new List<int>();
			while (queue.Count > 0)
			{
				int num8 = queue.Dequeue();
				list3.Add(num8);
				if (array2[num8] == null)
				{
					continue;
				}
				foreach (var item6 in array2[num8])
				{
					int item3 = item6.Item1;
					bool item4 = item6.Item2;
					bool flag = array4[num8] ^ item4;
					if (!array5[item3])
					{
						array5[item3] = true;
						array4[item3] = flag;
						array6[item3] = num6;
						queue.Enqueue(item3);
					}
					else if (array4[item3] != flag)
					{
						num7++;
					}
				}
			}
			list2.Add(list3);
			num6++;
		}
		num7 /= 2;
		int num9 = 0;
		int num10 = 0;
		for (int l = 0; l < num6; l++)
		{
			List<int> list4 = list2[l];
			bool flag2 = true;
			foreach (int item7 in list4)
			{
				for (int m = 0; m < 3 && flag2; m++)
				{
					int num11 = array[3 * item7 + m];
					int num12 = array[3 * item7 + (m + 1) % 3];
					long key2 = ((num11 < num12) ? (((long)num11 << 32) | (uint)num12) : (((long)num12 << 32) | (uint)num11));
					if (num11 == num12 || dictionary[key2].Count != 2)
					{
						flag2 = false;
					}
				}
				if (!flag2)
				{
					break;
				}
			}
			double num13 = 0.0;
			double num14 = 0.0;
			double num15 = v[3 * array[3 * list4[0]]];
			double num16 = v[3 * array[3 * list4[0]] + 1];
			double num17 = v[3 * array[3 * list4[0]] + 2];
			foreach (int item8 in list4)
			{
				int num18 = array[3 * item8];
				int num19 = array[3 * item8 + 1];
				int num20 = array[3 * item8 + 2];
				if (array4[item8])
				{
					int num21 = num20;
					num20 = num19;
					num19 = num21;
				}
				double num22 = v[3 * num18] - num15;
				double num23 = v[3 * num18 + 1] - num16;
				double num24 = v[3 * num18 + 2] - num17;
				double num25 = v[3 * num19] - num15;
				double num26 = v[3 * num19 + 1] - num16;
				double num27 = v[3 * num19 + 2] - num17;
				double num28 = v[3 * num20] - num15;
				double num29 = v[3 * num20 + 1] - num16;
				double num30 = v[3 * num20 + 2] - num17;
				num13 += (num22 * (num26 * num30 - num27 * num29) - num23 * (num25 * num30 - num27 * num28) + num24 * (num25 * num29 - num26 * num28)) / 6.0;
				num14 += (num25 - num22) * (num29 - num23) - (num26 - num23) * (num28 - num22);
			}
			if (!(flag2 ? (num13 < 0.0) : (num14 < 0.0)))
			{
				continue;
			}
			num10++;
			foreach (int item9 in list4)
			{
				array4[item9] = !array4[item9];
			}
		}
		for (int n = 0; n < num; n++)
		{
			if (array4[n])
			{
				ref int reference = ref array[3 * n + 1];
				ref int reference2 = ref array[3 * n + 2];
				int item2 = array[3 * n + 2];
				int num31 = array[3 * n + 1];
				reference = item2;
				reference2 = num31;
				num9++;
			}
		}
		return (t: array, components: num6, flipped: num9, outward: num10, nonManifold: num4, inconsistent: num7, boundary: num5);
	}
}
