using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class SolidBoundary
{
	public static List<int> Loop(double[] v, int[] t)
	{
		HashSet<long> hashSet = new HashSet<long>(MixedLongComparer.Instance);
		for (int i = 0; i < t.Length; i += 3)
		{
			hashSet.Add(K(t[i], t[i + 1]));
			hashSet.Add(K(t[i + 1], t[i + 2]));
			hashSet.Add(K(t[i + 2], t[i]));
		}
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		foreach (long item in hashSet)
		{
			int num = (int)(item >> 32);
			int num2 = (int)(item & 0xFFFFFFFFu);
			if (!hashSet.Contains(K(num2, num)) && !dictionary.TryAdd(num, num2))
			{
				throw new TerraException(Messages.E160($"vertex {num} starts two boundary edges: two parts of the area touch at a single node"));
			}
		}
		if (dictionary.Count == 0)
		{
			throw new TerraException(Messages.E301("surface has no boundary"));
		}
		int num3 = dictionary.Keys.Min();
		List<int> list = new List<int>();
		int value = num3;
		do
		{
			list.Add(value);
			if (!dictionary.TryGetValue(value, out value))
			{
				throw new TerraException(Messages.E401("open boundary chain"));
			}
		}
		while (value != num3 && list.Count <= dictionary.Count);
		if (list.Count != dictionary.Count)
		{
			throw new TerraException(Messages.E401($"boundary has {dictionary.Count} edges but the main loop has {list.Count}: voids or several regions"));
		}
		return list;
		static long K(int a, int b)
		{
			return ((long)a << 32) | (uint)b;
		}
	}
}
