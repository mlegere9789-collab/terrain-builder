using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public static class Nodata
{
	public static bool[] Fill(float[] z, int W, int H, float nd, NodataPolicy policy, double constant, double maxDistNodes, BuildLog log)
	{
		bool[] array = new bool[z.Length];
		int[] dist = new int[z.Length];
		Queue<int> queue = new Queue<int>();
		long num = 0L;
		for (int i = 0; i < z.Length; i++)
		{
			if (z[i] == nd || float.IsNaN(z[i]))
			{
				dist[i] = int.MaxValue;
				num++;
			}
			else
			{
				dist[i] = 0;
				queue.Enqueue(i);
			}
		}
		if (num == 0L)
		{
			log.Add("nodata", "no nodata nodes in the area");
			return array;
		}
		while (queue.Count > 0)
		{
			int num2 = queue.Dequeue();
			int num3 = num2 % W;
			int num4 = num2 / W;
			for (int j = -1; j <= 1; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					int num5 = num3 + k;
					int num6 = num4 + j;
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
		int num8 = ((!double.IsNaN(maxDistNodes) && !(maxDistNodes < 0.0)) ? ((int)Math.Min(1073741823.0, Math.Ceiling(maxDistNodes))) : 0);
		long num9 = 0L;
		double num10 = 0.0;
		List<int> list = new List<int>();
		for (int l = 0; l < z.Length; l++)
		{
			if (dist[l] != 0 && dist[l] != int.MaxValue)
			{
				list.Add(l);
			}
		}
		list.Sort((int x, int y) => (dist[x] == dist[y]) ? x.CompareTo(y) : dist[x].CompareTo(dist[y]));
		foreach (int item in list)
		{
			if (dist[item] > num8)
			{
				break;
			}
			if (policy == NodataPolicy.Constant)
			{
				z[item] = (float)constant;
			}
			else
			{
				int num11 = item % W;
				int num12 = item / W;
				double num13 = 0.0;
				double num14 = 0.0;
				for (int m = -1; m <= 1; m++)
				{
					for (int n = -1; n <= 1; n++)
					{
						if (m == 0 && n == 0)
						{
							continue;
						}
						int num15 = num11 + n;
						int num16 = num12 + m;
						if (num15 >= 0 && num16 >= 0 && num15 < W && num16 < H)
						{
							int num17 = num16 * W + num15;
							if (dist[num17] == dist[item] - 1)
							{
								double num18 = ((m == 0 || n == 0) ? 1.0 : 0.7071067811865476);
								num13 += num18;
								num14 += num18 * (double)z[num17];
							}
						}
					}
				}
				z[item] = (float)(num14 / num13);
			}
			array[item] = true;
			num9++;
			num10 = Math.Max(num10, dist[item]);
		}
		log.Add("nodata", $"policy={policy} holes={num} filled={num9} remaining={num - num9} maxFillDistanceNodes={num10}");
		return array;
	}
}
