using System;
using System.Collections.Generic;

namespace Terra.IO;

public static class NurbsLayout
{
	public const int MinOverlap = 1;

	public const int MaxOverlap = 8;

	public static List<(int start, int end)> Ranges(int nodes, int block, int overlap = 1)
	{
		if (block < 3)
		{
			throw new ArgumentOutOfRangeException("block", "a patch needs at least 3 nodes");
		}
		if (overlap < 1 || overlap > 8 || overlap > block - 2)
		{
			throw new ArgumentOutOfRangeException("overlap", $"the overlap must be {1} to {8} nodes and at most the patch size minus 2");
		}
		List<(int, int)> list = new List<(int, int)>();
		int num = 0;
		while (num < nodes - 1)
		{
			int num2 = Math.Min(nodes - 1, num + block - 1);
			if (nodes - 1 - num2 < 2 && num2 < nodes - 1)
			{
				num2 = nodes - 1;
			}
			list.Add((num, num2));
			if (num2 >= nodes - 1)
			{
				break;
			}
			num = num2 - (overlap - 1);
		}
		return list;
	}

	public static List<(int r0, int r1, int c0, int c1)> Patches(int rows, int cols, int block, int overlap = 1)
	{
		List<(int, int, int, int)> list = new List<(int, int, int, int)>();
		List<(int start, int end)> list2 = Ranges(rows, block, overlap);
		List<(int, int)> list3 = Ranges(cols, block, overlap);
		foreach (var (item, item2) in list2)
		{
			foreach (var (item3, item4) in list3)
			{
				list.Add((item, item2, item3, item4));
			}
		}
		return list;
	}

	public static int PatchDegree(int nodes, int degree)
	{
		return Math.Max(1, Math.Min(degree, nodes - 1));
	}

	public static bool Joinable(int overlap)
	{
		return overlap == 1;
	}
}
