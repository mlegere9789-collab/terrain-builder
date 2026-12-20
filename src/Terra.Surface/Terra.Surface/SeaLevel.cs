using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public static class SeaLevel
{
	public static (bool[] water, WaterReport report) Detect(float[] z, int W, int H, float nd, SeaLevelOptions o, double cellAreaM2, bool[]? aoiMask = null)
	{
		float[] z2 = z;
		SeaLevelOptions o2 = o;
		bool[] aoiMask2 = aoiMask;
		int num = W * H;
		bool[] array = new bool[num];
		bool[] array2 = new bool[num];
		int num2 = 0;
		int num3 = 0;
		long num4 = 0L;
		Stack<int> stack = new Stack<int>();
		List<int> list = new List<int>();
		for (int j = 0; j < num; j++)
		{
			if (array2[j] || !Cand(j))
			{
				continue;
			}
			list.Clear();
			stack.Push(j);
			array2[j] = true;
			while (stack.Count > 0)
			{
				int num5 = stack.Pop();
				list.Add(num5);
				int num6 = num5 % W;
				int num7 = num5 / W;
				if (num6 > 0 && !array2[num5 - 1] && Cand(num5 - 1))
				{
					array2[num5 - 1] = true;
					stack.Push(num5 - 1);
				}
				if (num6 < W - 1 && !array2[num5 + 1] && Cand(num5 + 1))
				{
					array2[num5 + 1] = true;
					stack.Push(num5 + 1);
				}
				if (num7 > 0 && !array2[num5 - W] && Cand(num5 - W))
				{
					array2[num5 - W] = true;
					stack.Push(num5 - W);
				}
				if (num7 < H - 1 && !array2[num5 + W] && Cand(num5 + W))
				{
					array2[num5 + W] = true;
					stack.Push(num5 + W);
				}
			}
			if ((double)list.Count * cellAreaM2 <= o2.MinAreaM2)
			{
				continue;
			}
			num2++;
			num4 += list.Count;
			num3 = Math.Max(num3, list.Count);
			foreach (int item in list)
			{
				array[item] = true;
			}
		}
		return (water: array, report: new WaterReport(num2, num4, (double)num4 * cellAreaM2, o2.ThresholdM, o2.MinAreaM2, 0L, 0.0, num3));
		bool Cand(int i)
		{
			if (z2[i] != nd && !float.IsNaN(z2[i]) && Math.Abs((double)z2[i]) <= o2.ThresholdM)
			{
				if (aoiMask2 != null)
				{
					return aoiMask2[i];
				}
				return true;
			}
			return false;
		}
	}

	public static WaterReport Flatten(float[] z, bool[] water, WaterReport r)
	{
		long num = 0L;
		double num2 = 0.0;
		for (int i = 0; i < z.Length; i++)
		{
			if (water[i])
			{
				if (z[i] != 0f)
				{
					num++;
					num2 = Math.Max(num2, Math.Abs((double)z[i]));
				}
				z[i] = 0f;
			}
		}
		return r with
		{
			Flattened = num,
			MaxChange = num2
		};
	}
}
