using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class Topology
{
	public static TopologyReport Check(double[] verts, int[] tris)
	{
		int[] tris2 = tris;
		double[] verts2 = verts;
		long num = verts2.Length / 3;
		long num2 = tris2.Length / 3;
		long[] keys = new long[3 * num2];
		bool[] array = new bool[num];
		long degenerateTriangles = Par.Reduce(num2, 8192, 0L, delegate(long f0, long f1)
		{
			long num23 = 0L;
			for (long num24 = f0; num24 < f1; num24++)
			{
				int num25 = tris2[3 * num24];
				int num26 = tris2[3 * num24 + 1];
				int num27 = tris2[3 * num24 + 2];
				if (num25 == num26 || num26 == num27 || num25 == num27)
				{
					num23++;
					keys[3 * num24] = (keys[3 * num24 + 1] = (keys[3 * num24 + 2] = long.MaxValue));
				}
				else
				{
					double num28 = verts2[3 * num26] - verts2[3 * num25];
					double num29 = verts2[3 * num26 + 1] - verts2[3 * num25 + 1];
					double num30 = verts2[3 * num26 + 2] - verts2[3 * num25 + 2];
					double num31 = verts2[3 * num27] - verts2[3 * num25];
					double num32 = verts2[3 * num27 + 1] - verts2[3 * num25 + 1];
					double num33 = verts2[3 * num27 + 2] - verts2[3 * num25 + 2];
					double num34 = num29 * num33 - num30 * num32;
					double num35 = num30 * num31 - num28 * num33;
					double num36 = num28 * num32 - num29 * num31;
					if (num34 == 0.0 && num35 == 0.0 && num36 == 0.0)
					{
						num23++;
					}
					keys[3 * num24] = Key(num25, num26);
					keys[3 * num24 + 1] = Key(num26, num27);
					keys[3 * num24 + 2] = Key(num27, num25);
				}
			}
			return num23;
		}, (long x, long y) => x + y);
		for (long num3 = 0L; num3 < num2; num3++)
		{
			array[tris2[3 * num3]] = true;
			array[tris2[3 * num3 + 1]] = true;
			array[tris2[3 * num3 + 2]] = true;
		}
		Array.Sort(keys);
		long nKeys;
		for (nKeys = keys.LongLength; nKeys > 0 && keys[nKeys - 1] == long.MaxValue; nKeys--)
		{
		}
		bool flag = Par.Reduce(nKeys, 16384, identity: true, delegate(long i0, long i1)
		{
			for (long num22 = Math.Max(1L, i0); num22 < i1; num22++)
			{
				if (keys[num22] == keys[num22 - 1])
				{
					return false;
				}
			}
			return true;
		}, (bool x, bool y) => x && y);
		(long, long) tuple = Par.Reduce(nKeys, 16384, (0L, 0L), delegate(long i0, long i1)
		{
			long num16 = 0L;
			long num17 = 0L;
			for (long num18 = i0; num18 < i1; num18++)
			{
				long num19 = keys[num18];
				int num20 = (int)(num19 >> 32);
				int num21 = (int)(num19 & 0xFFFFFFFFu);
				bool flag2 = Array.BinarySearch(keys, 0, (int)nKeys, Key(num21, num20)) >= 0;
				if (!flag2)
				{
					num16++;
				}
				if ((num20 < num21 || !flag2) && (num18 == 0L || keys[num18 - 1] != num19))
				{
					num17++;
				}
			}
			return (num16, num17);
		}, ((long, long) x, (long, long) y) => (x.Item1 + y.Item1, x.Item2 + y.Item2));
		long item = tuple.Item1;
		long item2 = tuple.Item2;
		bool closed = item == 0;
		bool edgeManifold = flag;
		int[] parent = new int[num];
		for (int j = 0; j < num; j++)
		{
			parent[j] = j;
		}
		for (long num4 = 0L; num4 < num2; num4++)
		{
			if ((num4 & 0x3FFF) == 0L)
			{
				Cancel.Poll();
			}
			int num5 = Find(tris2[3 * num4]);
			int num6 = Find(tris2[3 * num4 + 1]);
			int x2 = Find(tris2[3 * num4 + 2]);
			parent[num6] = num5;
			parent[Find(x2)] = Find(num5);
		}
		HashSet<int> hashSet = new HashSet<int>();
		for (int k = 0; k < num; k++)
		{
			if (array[k])
			{
				hashSet.Add(Find(k));
			}
		}
		long num7 = array.Count((bool u) => u);
		long num8 = 0L;
		HashSet<(double, double, double)> hashSet2 = new HashSet<(double, double, double)>();
		for (int l = 0; l < num; l++)
		{
			if ((l & 0x3FFF) == 0)
			{
				Cancel.Poll();
			}
			if (!hashSet2.Add((verts2[3 * l], verts2[3 * l + 1], verts2[3 * l + 2])))
			{
				num8++;
			}
		}
		long eulerCharacteristic = num7 - item2 + num2;
		long num9 = 0L;
		int[] fp = new int[num2];
		for (int m = 0; m < num2; m++)
		{
			fp[m] = m;
		}
		Dictionary<long, int> dictionary = new Dictionary<long, int>(MixedLongComparer.Instance);
		for (int n = 0; n < num2; n++)
		{
			if ((n & 0x3FFF) == 0)
			{
				Cancel.Poll();
			}
			for (int num10 = 0; num10 < 3; num10++)
			{
				int val = tris2[3 * n + num10];
				int val2 = tris2[3 * n + (num10 + 1) % 3];
				long key = ((long)Math.Min(val, val2) << 32) | (uint)Math.Max(val, val2);
				if (dictionary.TryGetValue(key, out var value))
				{
					fp[FindF(n)] = FindF(value);
				}
				else
				{
					dictionary[key] = n;
				}
			}
		}
		int[] array2 = new int[num];
		Compat.Fill(array2, -1);
		bool[] array3 = new bool[num];
		for (int num11 = 0; num11 < num2; num11++)
		{
			for (int num12 = 0; num12 < 3; num12++)
			{
				int num13 = tris2[3 * num11 + num12];
				int num14 = FindF(num11);
				if (array2[num13] < 0)
				{
					array2[num13] = num14;
				}
				else if (array2[num13] != num14)
				{
					array3[num13] = true;
				}
			}
		}
		for (int num15 = 0; num15 < num; num15++)
		{
			if (array3[num15])
			{
				num9++;
			}
		}
		return new TopologyReport(edgeManifold, flag, closed, hashSet.Count, num7, item2, num2, eulerCharacteristic, degenerateTriangles, num8, num - num7, SignedVolume(verts2, tris2), num9);
		int Find(int x)
		{
			while (parent[x] != x)
			{
				parent[x] = parent[parent[x]];
				x = parent[x];
			}
			return x;
		}
		int FindF(int x)
		{
			while (fp[x] != x)
			{
				fp[x] = fp[fp[x]];
				x = fp[x];
			}
			return x;
		}
		static long Key(int a, int b)
		{
			return ((long)a << 32) | (uint)b;
		}
	}

	public static double SignedVolume(double[] verts, int[] tris)
	{
		int[] tris2 = tris;
		double[] verts2 = verts;
		long num = verts2.Length / 3;
		if (num == 0L)
		{
			return 0.0;
		}
		double cx = 0.0;
		double cy = 0.0;
		double cz = 0.0;
		for (long num2 = 0L; num2 < num; num2++)
		{
			cx += verts2[3 * num2];
			cy += verts2[3 * num2 + 1];
			cz += verts2[3 * num2 + 2];
		}
		cx /= num;
		cy /= num;
		cz /= num;
		return Par.Reduce(tris2.Length / 3, 16384, (0.0, 0.0), delegate(long f0, long f1)
		{
			double num5 = 0.0;
			double num6 = 0.0;
			for (long num7 = f0; num7 < f1; num7++)
			{
				int num8 = tris2[3 * num7];
				int num9 = tris2[3 * num7 + 1];
				int num10 = tris2[3 * num7 + 2];
				double num11 = verts2[3 * num8] - cx;
				double num12 = verts2[3 * num8 + 1] - cy;
				double num13 = verts2[3 * num8 + 2] - cz;
				double num14 = verts2[3 * num9] - cx;
				double num15 = verts2[3 * num9 + 1] - cy;
				double num16 = verts2[3 * num9 + 2] - cz;
				double num17 = verts2[3 * num10] - cx;
				double num18 = verts2[3 * num10 + 1] - cy;
				double num19 = verts2[3 * num10 + 2] - cz;
				double num20 = (num11 * (num15 * num19 - num16 * num18) - num12 * (num14 * num19 - num16 * num17) + num13 * (num14 * num18 - num15 * num17)) / 6.0 - num6;
				double num21 = num5 + num20;
				num6 = num21 - num5 - num20;
				num5 = num21;
			}
			return (num5, num6);
		}, delegate((double, double) x, (double, double) y)
		{
			double num3 = y.Item1 - x.Item2;
			double num4 = x.Item1 + num3;
			return (num4, num4 - x.Item1 - num3);
		}).Item1;
	}
}
