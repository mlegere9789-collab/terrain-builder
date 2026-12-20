using System;
using System.Collections.Generic;

namespace Terra.Surface;

public sealed class LatticeDelaunay
{
	private readonly long[] _x;

	private readonly long[] _y;

	private readonly int _n;

	private readonly List<int[]> _tv = new List<int[]>();

	private readonly List<int[]> _ta = new List<int[]>();

	private readonly List<bool> _dead = new List<bool>();

	private readonly HashSet<(long, long)> _seen = new HashSet<(long, long)>();

	public IReadOnlyList<(int A, int B, int C)> Triangles { get; }

	private static long Orient(long ax, long ay, long bx, long by, long cx, long cy)
	{
		return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
	}

	private static int InCircle(long ax, long ay, long bx, long by, long cx, long cy, long dx, long dy)
	{
		Int128 @int = ax - dx;
		Int128 int2 = ay - dy;
		Int128 int3 = bx - dx;
		Int128 int4 = by - dy;
		Int128 int5 = cx - dx;
		Int128 int6 = cy - dy;
		Int128 int7 = @int * @int + int2 * int2;
		Int128 int8 = int3 * int3 + int4 * int4;
		Int128 int9 = int5 * int5 + int6 * int6;
		Int128 int10 = @int * (int4 * int9 - int8 * int6) - int2 * (int3 * int9 - int8 * int5) + int7 * (int3 * int6 - int4 * int5);
		if (!(int10 > 0))
		{
			if (!(int10 < 0))
			{
				return 0;
			}
			return -1;
		}
		return 1;
	}

	public LatticeDelaunay(IReadOnlyList<(long x, long y)> pts)
	{
		_n = pts.Count;
		_x = new long[_n + 3];
		_y = new long[_n + 3];
		long num = long.MaxValue;
		long num2 = long.MaxValue;
		long num3 = long.MinValue;
		long num4 = long.MinValue;
		for (int i = 0; i < _n; i++)
		{
			_x[i] = pts[i].x;
			_y[i] = pts[i].y;
			num = Math.Min(num, _x[i]);
			num3 = Math.Max(num3, _x[i]);
			num2 = Math.Min(num2, _y[i]);
			num4 = Math.Max(num4, _y[i]);
		}
		if (_n == 0)
		{
			Triangles = Array.Empty<(int, int, int)>();
			return;
		}
		long num5 = (Math.Max(num3 - num, num4 - num2) + 1) * 400;
		long num6 = (num + num3) / 2;
		long num7 = (num2 + num4) / 2;
		_x[_n] = num6 - 2 * num5;
		_y[_n] = num7 - num5;
		_x[_n + 1] = num6 + 2 * num5;
		_y[_n + 1] = num7 - num5;
		_x[_n + 2] = num6;
		_y[_n + 2] = num7 + 2 * num5;
		AddTri(_n, _n + 1, _n + 2, -1, -1, -1);
		int start = 0;
		for (int j = 0; j < _n; j++)
		{
			if (!Duplicate(j))
			{
				start = Insert(j, start);
			}
		}
		List<(int, int, int)> list = new List<(int, int, int)>();
		for (int k = 0; k < _tv.Count; k++)
		{
			if (!_dead[k])
			{
				int[] array = _tv[k];
				if (array[0] < _n && array[1] < _n && array[2] < _n)
				{
					list.Add((array[0], array[1], array[2]));
				}
			}
		}
		Triangles = list;
	}

	private bool Duplicate(int p)
	{
		return !_seen.Add((_x[p], _y[p]));
	}

	private int AddTri(int a, int b, int c, int na, int nb, int nc)
	{
		_tv.Add(new int[3] { a, b, c });
		_ta.Add(new int[3] { na, nb, nc });
		_dead.Add(item: false);
		return _tv.Count - 1;
	}

	private int Locate(int p, int start)
	{
		long cx = _x[p];
		long cy = _y[p];
		int num = start;
		if (_dead[num])
		{
			num = _dead.LastIndexOf(item: false);
		}
		for (int i = 0; i < 4 * _tv.Count + 16; i++)
		{
			int[] array = _tv[num];
			bool flag = false;
			for (int j = 0; j < 3; j++)
			{
				int num2 = array[(j + 1) % 3];
				int num3 = array[(j + 2) % 3];
				if (Orient(_x[num2], _y[num2], _x[num3], _y[num3], cx, cy) < 0)
				{
					int num4 = _ta[num][j];
					if (num4 >= 0)
					{
						num = num4;
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				return num;
			}
		}
		for (int k = 0; k < _tv.Count; k++)
		{
			if (!_dead[k])
			{
				int[] array2 = _tv[k];
				if (Orient(_x[array2[0]], _y[array2[0]], _x[array2[1]], _y[array2[1]], cx, cy) >= 0 && Orient(_x[array2[1]], _y[array2[1]], _x[array2[2]], _y[array2[2]], cx, cy) >= 0 && Orient(_x[array2[2]], _y[array2[2]], _x[array2[0]], _y[array2[0]], cx, cy) >= 0)
				{
					return k;
				}
			}
		}
		throw new InvalidOperationException("point outside the super triangle");
	}

	private int Insert(int p, int start)
	{
		long dx = _x[p];
		long dy = _y[p];
		int item = Locate(p, start);
		List<int> list = new List<int> { item };
		HashSet<int> hashSet = new HashSet<int> { item };
		for (int i = 0; i < list.Count; i++)
		{
			int index = list[i];
			for (int j = 0; j < 3; j++)
			{
				int num = _ta[index][j];
				if (num >= 0 && !hashSet.Contains(num))
				{
					int[] array = _tv[num];
					if (InCircle(_x[array[0]], _y[array[0]], _x[array[1]], _y[array[1]], _x[array[2]], _y[array[2]], dx, dy) > 0)
					{
						hashSet.Add(num);
						list.Add(num);
					}
				}
			}
		}
		List<(int, int, int)> list2 = new List<(int, int, int)>();
		foreach (int item5 in list)
		{
			int[] array2 = _tv[item5];
			for (int k = 0; k < 3; k++)
			{
				int num2 = _ta[item5][k];
				if (num2 < 0 || !hashSet.Contains(num2))
				{
					list2.Add((array2[(k + 1) % 3], array2[(k + 2) % 3], num2));
				}
			}
		}
		list2.Sort(((int a, int b, int outside) e1, (int a, int b, int outside) e2) => (e1.a == e2.a) ? e1.b.CompareTo(e2.b) : e1.a.CompareTo(e2.a));
		foreach (int item6 in list)
		{
			_dead[item6] = true;
		}
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		Dictionary<int, int> dictionary2 = new Dictionary<int, int>();
		List<int> list3 = new List<int>();
		foreach (var item7 in list2)
		{
			int item2 = item7.Item1;
			int item3 = item7.Item2;
			int item4 = item7.Item3;
			int num3 = AddTri(item2, item3, p, -1, -1, item4);
			list3.Add(num3);
			dictionary[item2] = num3;
			dictionary2[item3] = num3;
			if (item4 < 0)
			{
				continue;
			}
			int[] array3 = _tv[item4];
			for (int l = 0; l < 3; l++)
			{
				int num4 = array3[(l + 1) % 3];
				int num5 = array3[(l + 2) % 3];
				if (num4 == item3 && num5 == item2)
				{
					_ta[item4][l] = num3;
					break;
				}
			}
		}
		foreach (int item8 in list3)
		{
			int[] array4 = _tv[item8];
			_ta[item8][0] = (dictionary.TryGetValue(array4[1], out var value) ? value : (-1));
			_ta[item8][1] = (dictionary2.TryGetValue(array4[0], out var value2) ? value2 : (-1));
		}
		return list3[0];
	}
}
