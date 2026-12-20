using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Verify;

public static class BreakLineCheck
{
	public static BreakLineVerdict Check(GridInfo g, GridWindow w, IReadOnlyList<BreakPath> paths, double[] verts, int[] tris, ModelTransform xf, IElevationSource src, double slack = 0.0)
	{
		Dictionary<(int, int), (double, double, double)> dictionary = new Dictionary<(int, int), (double, double, double)>();
		new Dictionary<(long, long), List<(int, int)>>();
		float[] array = new float[w.Count];
		src.Read(w, array);
		foreach (BreakPath path in paths)
		{
			foreach (var (num, num2) in path.Nodes)
			{
				if (!dictionary.ContainsKey((num, num2)))
				{
					(double, double, double) value = xf.Apply(g.X(w.Col0 + num), g.Y(w.Row0 + num2), array[(long)num2 * (long)w.Cols + num]);
					dictionary[(num, num2)] = value;
				}
			}
		}
		Dictionary<(long, long), int> dictionary2 = new Dictionary<(long, long), int>();
		for (int i = 0; i < verts.Length / 3; i++)
		{
			dictionary2[(BitConverter.DoubleToInt64Bits(verts[3 * i]), BitConverter.DoubleToInt64Bits(verts[3 * i + 1]))] = i;
		}
		Dictionary<(int, int), int> dictionary3 = new Dictionary<(int, int), int>();
		double num3 = 0.0;
		foreach (KeyValuePair<(int, int), (double, double, double)> item3 in dictionary)
		{
			if (dictionary2.TryGetValue((BitConverter.DoubleToInt64Bits(item3.Value.Item1), BitConverter.DoubleToInt64Bits(item3.Value.Item2)), out var value2) || (slack > 0.0 && dictionary2.TryGetValue((BitConverter.DoubleToInt64Bits((float)item3.Value.Item1), BitConverter.DoubleToInt64Bits((float)item3.Value.Item2)), out value2)))
			{
				dictionary3[item3.Key] = value2;
				num3 = Math.Max(num3, Math.Abs(verts[3 * value2 + 2] - item3.Value.Item3));
			}
		}
		HashSet<int> hashSet = new HashSet<int>(dictionary3.Values);
		HashSet<long> hashSet2 = new HashSet<long>(MixedLongComparer.Instance);
		for (int j = 0; j < tris.Length; j += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				int num4 = tris[j + k];
				int num5 = tris[j + (k + 1) % 3];
				if (hashSet.Contains(num4) && hashSet.Contains(num5))
				{
					hashSet2.Add((num4 < num5) ? (((long)num4 << 32) | (uint)num5) : (((long)num5 << 32) | (uint)num4));
				}
			}
		}
		long num6 = 0L;
		long num7 = 0L;
		foreach (BreakPath path2 in paths)
		{
			foreach (var item4 in path2.Segments())
			{
				(int, int) item = item4.a;
				(int, int) item2 = item4.b;
				(int, int) tuple2 = item;
				(int, int) tuple3 = item2;
				if (tuple2.Item1 != tuple3.Item1 || tuple2.Item2 != tuple3.Item2)
				{
					num6++;
					if (dictionary3.TryGetValue(item, out var value3) && dictionary3.TryGetValue(item2, out var value4) && hashSet2.Contains((value3 < value4) ? (((long)value3 << 32) | (uint)value4) : (((long)value4 << 32) | (uint)value3)))
					{
						num7++;
					}
				}
			}
		}
		return new BreakLineVerdict(paths.Count, num6, num7, num6 - num7, num3);
	}
}
