using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public sealed class ExactDelaunay
{
	public readonly long[] U;

	public readonly long[] V;

	public readonly double[] Z;

	public readonly int N;

	private int[] _tv = new int[192];

	private int[] _tn = new int[192];

	private int[] _mark = new int[64];

	private int[] _ver = new int[64];

	private bool[] _alive = new bool[64];

	private List<int>?[] _owned = new List<int>[64];

	private int _nTri;

	private readonly Stack<int> _free = new Stack<int>();

	private readonly List<int> _pendingFree = new List<int>();

	private int _markId;

	private int _last;

	private readonly List<int> _cav = new List<int>();

	private readonly List<int> _created = new List<int>();

	private readonly List<int> _killed = new List<int>();

	private readonly Stack<int> _stack = new Stack<int>();

	private readonly int[] _startTri;

	private readonly int[] _endTri;

	private readonly int[] _startStamp;

	private readonly int[] _endStamp;

	private readonly bool[] _inserted;

	private const double GhostBase = 1000000000000.0;

	public IReadOnlyList<int> LastCreated => _created;

	public IReadOnlyList<int> LastKilled => _killed;

	public int InsertedCount { get; private set; }

	public int TriangleSlots => _nTri;

	public ExactDelaunay(long[] u, long[] v, double[] z)
	{
		if (u.Length != v.Length || u.Length != z.Length)
		{
			throw new ArgumentException("array lengths differ");
		}
		U = u;
		V = v;
		Z = z;
		N = u.Length;
		for (int i = 0; i < N; i++)
		{
			if (Math.Abs(u[i]) >= 536870912 || Math.Abs(v[i]) >= 536870912)
			{
				throw new ArgumentOutOfRangeException("u", "lattice coordinate outside +-2^29");
			}
		}
		_startTri = new int[N + 1];
		_endTri = new int[N + 1];
		_startStamp = new int[N + 1];
		_endStamp = new int[N + 1];
		_inserted = new bool[N];
	}

	public long Orient(int a, int b, int c)
	{
		return (U[b] - U[a]) * (V[c] - V[a]) - (V[b] - V[a]) * (U[c] - U[a]);
	}

	public bool InCircle(int a, int b, int c, int d)
	{
		Int128 @int = U[a] - U[d];
		Int128 int2 = V[a] - V[d];
		Int128 int3 = U[b] - U[d];
		Int128 int4 = V[b] - V[d];
		Int128 int5 = U[c] - U[d];
		Int128 int6 = V[c] - V[d];
		return (@int * @int + int2 * int2) * (int3 * int6 - int5 * int4) - (int3 * int3 + int4 * int4) * (@int * int6 - int5 * int2) + (int5 * int5 + int6 * int6) * (@int * int4 - int3 * int2) > 0;
	}

	private bool GhostConflict(int u, int w, int p)
	{
		long num = Orient(u, w, p);
		if (num > 0)
		{
			return true;
		}
		if (num < 0)
		{
			return false;
		}
		if ((U[p] - U[u]) * (U[w] - U[u]) + (V[p] - V[u]) * (V[w] - V[u]) > 0)
		{
			return (U[p] - U[w]) * (U[u] - U[w]) + (V[p] - V[w]) * (V[u] - V[w]) > 0;
		}
		return false;
	}

	private bool InConflict(int t, int p)
	{
		int num = _tv[3 * t];
		int num2 = _tv[3 * t + 1];
		int num3 = _tv[3 * t + 2];
		if (num < 0)
		{
			return GhostConflict(num2, num3, p);
		}
		if (num2 < 0)
		{
			return GhostConflict(num3, num, p);
		}
		if (num3 < 0)
		{
			return GhostConflict(num, num2, p);
		}
		return InCircle(num, num2, num3, p);
	}

	private int NewTri(int a, int b, int c)
	{
		int num;
		if (_free.Count > 0)
		{
			num = _free.Pop();
		}
		else
		{
			num = _nTri++;
			if (num >= _alive.Length)
			{
				int num2 = _alive.Length * 2;
				Array.Resize(ref _tv, 3 * num2);
				Array.Resize(ref _tn, 3 * num2);
				Array.Resize(ref _mark, num2);
				Array.Resize(ref _ver, num2);
				Array.Resize(ref _alive, num2);
				Array.Resize(ref _owned, num2);
			}
		}
		_tv[3 * num] = a;
		_tv[3 * num + 1] = b;
		_tv[3 * num + 2] = c;
		_tn[3 * num] = (_tn[3 * num + 1] = (_tn[3 * num + 2] = -1));
		_alive[num] = true;
		_ver[num]++;
		_owned[num] = null;
		_mark[num] = 0;
		return num;
	}

	public bool IsAlive(int t)
	{
		return _alive[t];
	}

	public int Version(int t)
	{
		return _ver[t];
	}

	public (int a, int b, int c) Vertices(int t)
	{
		return (a: _tv[3 * t], b: _tv[3 * t + 1], c: _tv[3 * t + 2]);
	}

	public bool IsGhost(int t)
	{
		if (_tv[3 * t] >= 0 && _tv[3 * t + 1] >= 0)
		{
			return _tv[3 * t + 2] < 0;
		}
		return true;
	}

	private int AnyAlive()
	{
		for (int num = _nTri - 1; num >= 0; num--)
		{
			if (_alive[num])
			{
				return num;
			}
		}
		throw new InvalidOperationException("no triangle");
	}

	private void Seed(int p0, int p1, int p2)
	{
		if (Orient(p0, p1, p2) < 0)
		{
			int num = p1;
			p1 = p0;
			p0 = num;
		}
		int[] array = new int[3] { p0, p1, p2 };
		int num2 = NewTri(p0, p1, p2);
		int[] array2 = new int[3];
		for (int i = 0; i < 3; i++)
		{
			int b = array[i];
			int a = array[(i + 1) % 3];
			array2[i] = NewTri(a, b, -1);
		}
		for (int j = 0; j < 3; j++)
		{
			_tn[3 * num2 + (j + 2) % 3] = array2[j];
			_tn[3 * array2[j] + 2] = num2;
			int num3 = array2[(j + 2) % 3];
			int num4 = array2[(j + 1) % 3];
			_tn[3 * array2[j]] = num3;
			_tn[3 * array2[j] + 1] = num4;
		}
		for (int k = 0; k < 3; k++)
		{
			int num5 = (k + 1) % 3;
			_tn[3 * array2[k] + 1] = array2[num5];
			_tn[3 * array2[num5]] = array2[k];
		}
		bool[] inserted = _inserted;
		int num6 = p0;
		bool flag;
		_inserted[p1] = (flag = (_inserted[p2] = true));
		inserted[num6] = flag;
		InsertedCount = 3;
		_last = num2;
	}

	private int Locate(int p, int t)
	{
		if (t < 0 || !_alive[t])
		{
			t = AnyAlive();
		}
		long num = 8L * (long)_nTri + 1000;
		long num2 = 0L;
		do
		{
			int num3 = _tv[3 * t];
			int num4 = _tv[3 * t + 1];
			int num5 = _tv[3 * t + 2];
			int num6 = ((num3 >= 0) ? ((num4 < 0) ? 1 : ((num5 < 0) ? 2 : (-1))) : 0);
			if (num6 >= 0)
			{
				if (GhostConflict(_tv[3 * t + (num6 + 1) % 3], _tv[3 * t + (num6 + 2) % 3], p))
				{
					return t;
				}
				t = _tn[3 * t + num6];
				continue;
			}
			int num7 = -1;
			for (int i = 0; i < 3; i++)
			{
				if (Orient(_tv[3 * t + (i + 1) % 3], _tv[3 * t + (i + 2) % 3], p) < 0)
				{
					num7 = _tn[3 * t + i];
					break;
				}
			}
			if (num7 < 0)
			{
				return t;
			}
			t = num7;
		}
		while (++num2 <= num);
		for (int j = 0; j < _nTri; j++)
		{
			if (_alive[j] && InConflict(j, p))
			{
				return j;
			}
		}
		throw new InvalidOperationException("point location failed");
	}

	public void Insert(int p, int hint = -1)
	{
		foreach (int item4 in _pendingFree)
		{
			_free.Push(item4);
		}
		_pendingFree.Clear();
		_created.Clear();
		_killed.Clear();
		_cav.Clear();
		if (_inserted[p])
		{
			throw new InvalidOperationException("point inserted twice");
		}
		int num = Locate(p, (hint >= 0) ? hint : _last);
		if (++_markId == int.MaxValue)
		{
			Compat.Clear(_mark);
			_markId = 1;
		}
		_mark[num] = _markId;
		_cav.Add(num);
		_stack.Push(num);
		while (_stack.Count > 0)
		{
			int num2 = _stack.Pop();
			for (int i = 0; i < 3; i++)
			{
				int num3 = _tn[3 * num2 + i];
				if (_mark[num3] != _markId && InConflict(num3, p))
				{
					_mark[num3] = _markId;
					_cav.Add(num3);
					_stack.Push(num3);
				}
			}
		}
		List<(int, int, int)> list = new List<(int, int, int)>(_cav.Count + 2);
		foreach (int item5 in _cav)
		{
			for (int j = 0; j < 3; j++)
			{
				int num4 = _tn[3 * item5 + j];
				if (_mark[num4] != _markId)
				{
					list.Add((_tv[3 * item5 + (j + 1) % 3], _tv[3 * item5 + (j + 2) % 3], num4));
				}
			}
		}
		foreach (int item6 in _cav)
		{
			_alive[item6] = false;
			_killed.Add(item6);
		}
		int markId = _markId;
		List<(int, int, int)> list2 = new List<(int, int, int)>(list.Count);
		foreach (var item7 in list)
		{
			int item = item7.Item1;
			int item2 = item7.Item2;
			int item3 = item7.Item3;
			int num5 = NewTri(item, item2, p);
			_tn[3 * num5 + 2] = item3;
			for (int k = 0; k < 3; k++)
			{
				int num6 = _tn[3 * item3 + k];
				if (num6 >= 0 && _mark[num6] == markId && !_alive[num6] && IsKilledNeighbour(item3, k, item, item2))
				{
					_tn[3 * item3 + k] = num5;
					break;
				}
			}
			_created.Add(num5);
			list2.Add((num5, item, item2));
			_startTri[item + 1] = num5;
			_startStamp[item + 1] = markId;
			_endTri[item2 + 1] = num5;
			_endStamp[item2 + 1] = markId;
		}
		foreach (var (num7, num8, num9) in list2)
		{
			_tn[3 * num7] = _startTri[num9 + 1];
			_tn[3 * num7 + 1] = _endTri[num8 + 1];
		}
		foreach (int item8 in _cav)
		{
			_pendingFree.Add(item8);
		}
		_inserted[p] = true;
		InsertedCount++;
		_last = _created[0];
	}

	private bool IsKilledNeighbour(int t, int j, int a, int b)
	{
		if (_tv[3 * t + (j + 1) % 3] == b)
		{
			return _tv[3 * t + (j + 2) % 3] == a;
		}
		return false;
	}

	public void Triangulate(int[] order)
	{
		if (order.Length < 3)
		{
			throw new TerraException(Messages.E130("fewer than three points"));
		}
		int num = order[0];
		int num2 = order[1];
		int num3 = -1;
		for (int i = 2; i < order.Length; i++)
		{
			if (Orient(num, num2, order[i]) != 0L)
			{
				num3 = i;
				break;
			}
		}
		if (num3 < 0)
		{
			throw new TerraException(Messages.E130("all points are collinear"));
		}
		Seed(num, num2, order[num3]);
		for (int j = 2; j < order.Length; j++)
		{
			if (j != num3)
			{
				Insert(order[j]);
			}
		}
	}

	public int[] RealTriangles()
	{
		List<int> list = new List<int>();
		for (int i = 0; i < _nTri; i++)
		{
			if (_alive[i] && _tv[3 * i] >= 0 && _tv[3 * i + 1] >= 0 && _tv[3 * i + 2] >= 0)
			{
				list.Add(_tv[3 * i]);
				list.Add(_tv[3 * i + 1]);
				list.Add(_tv[3 * i + 2]);
			}
		}
		return list.ToArray();
	}

	private double Error(int t, int q)
	{
		int num = _tv[3 * t];
		int num2 = _tv[3 * t + 1];
		int num3 = _tv[3 * t + 2];
		if (num < 0)
		{
			return 1000000000000.0 + Math.Max(0.0, Orient(num2, num3, q));
		}
		if (num2 < 0)
		{
			return 1000000000000.0 + Math.Max(0.0, Orient(num3, num, q));
		}
		if (num3 < 0)
		{
			return 1000000000000.0 + Math.Max(0.0, Orient(num, num2, q));
		}
		long num4 = Orient(num2, num3, q);
		long num5 = Orient(num3, num, q);
		long num6 = Orient(num, num2, q);
		long num7 = num4 + num5 + num6;
		double num8 = ((double)num4 * Z[num] + (double)num5 * Z[num2] + (double)num6 * Z[num3]) / (double)num7;
		return Math.Abs(Z[q] - num8);
	}

	private bool Contains(int t, int q)
	{
		int num = _tv[3 * t];
		int num2 = _tv[3 * t + 1];
		int num3 = _tv[3 * t + 2];
		if (num < 0)
		{
			return GhostConflict(num2, num3, q);
		}
		if (num2 < 0)
		{
			return GhostConflict(num3, num, q);
		}
		if (num3 < 0)
		{
			return GhostConflict(num, num2, q);
		}
		if (Orient(num, num2, q) >= 0 && Orient(num2, num3, q) >= 0)
		{
			return Orient(num3, num, q) >= 0;
		}
		return false;
	}

	public int[] GreedyInsert(double e, long maxVertices, out double residual, Progress? progress = null)
	{
		if (N < 3)
		{
			throw new TerraException(Messages.E130("fewer than three points"));
		}
		int num = 0;
		int num2 = 0;
		for (int i = 1; i < N; i++)
		{
			if (U[i] < U[num] || (U[i] == U[num] && V[i] < V[num]))
			{
				num = i;
			}
			if (U[i] > U[num2] || (U[i] == U[num2] && V[i] > V[num2]))
			{
				num2 = i;
			}
		}
		int num3 = -1;
		long num4 = 0L;
		for (int j = 0; j < N; j++)
		{
			long num5 = Math.Abs(Orient(num, num2, j));
			if (num5 > num4)
			{
				num4 = num5;
				num3 = j;
			}
		}
		if (num3 < 0)
		{
			throw new TerraException(Messages.E130("all points are collinear"));
		}
		Seed(num, num2, num3);
		PriorityQueue<(int t, int ver, int pt), (double, int)> heap = new PriorityQueue<(int, int, int), (double, int)>();
		List<int> list = new List<int>();
		for (int k = 0; k < _nTri; k++)
		{
			if (_alive[k])
			{
				list.Add(k);
			}
		}
		for (int l = 0; l < N; l++)
		{
			if (_inserted[l])
			{
				continue;
			}
			int num6 = -1;
			foreach (int item2 in list)
			{
				if (Contains(item2, l))
				{
					num6 = item2;
					break;
				}
			}
			if (num6 < 0)
			{
				throw new InvalidOperationException("seed does not cover a point");
			}
			List<int>[] owned = _owned;
			int num7 = num6;
			(owned[num7] ?? (owned[num7] = new List<int>())).Add(l);
		}
		foreach (int item3 in list)
		{
			Score(item3);
		}
		long num8 = 0L;
		while (heap.Count > 0)
		{
			heap.TryPeek(out (int, int, int) element, out (double, int) priority);
			double num9 = 0.0 - priority.Item1;
			if (!_alive[element.Item1] || _ver[element.Item1] != element.Item2)
			{
				heap.Dequeue();
				continue;
			}
			if (num9 <= e || InsertedCount >= maxVertices)
			{
				break;
			}
			if ((++num8 & 0xFFF) == 0L)
			{
				progress?.Step("thin", 0.2 + 0.6 * Math.Min(1.0, (double)InsertedCount / (double)Math.Max(1, N)));
			}
			heap.Dequeue();
			int item = element.Item3;
			Insert(item, element.Item1);
			foreach (int item4 in _killed)
			{
				List<int> list2 = _owned[item4];
				if (list2 == null)
				{
					continue;
				}
				foreach (int item5 in list2)
				{
					if (item5 == item)
					{
						continue;
					}
					int num10 = -1;
					foreach (int item6 in _created)
					{
						if (Contains(item6, item5))
						{
							num10 = item6;
							break;
						}
					}
					if (num10 < 0)
					{
						throw new InvalidOperationException("a point lost its triangle");
					}
					List<int>[] owned = _owned;
					int num7 = num10;
					(owned[num7] ?? (owned[num7] = new List<int>())).Add(item5);
				}
				_owned[item4] = null;
			}
			foreach (int item7 in _created)
			{
				Score(item7);
			}
		}
		residual = 0.0;
		for (int m = 0; m < _nTri; m++)
		{
			if (!_alive[m] || _owned[m] == null)
			{
				continue;
			}
			if (IsGhost(m) && _owned[m].Count > 0)
			{
				residual = double.PositiveInfinity;
				continue;
			}
			foreach (int item8 in _owned[m])
			{
				residual = Math.Max(residual, Error(m, item8));
			}
		}
		List<int> list3 = new List<int>();
		for (int n = 0; n < N; n++)
		{
			if (_inserted[n])
			{
				list3.Add(n);
			}
		}
		return list3.ToArray();
		void Score(int t)
		{
			List<int> list4 = _owned[t];
			if (list4 != null && list4.Count != 0)
			{
				double num11 = -1.0;
				int num12 = -1;
				foreach (int item9 in list4)
				{
					double num13 = Error(t, item9);
					if (num13 > num11 || (num13 == num11 && item9 < num12))
					{
						num11 = num13;
						num12 = item9;
					}
				}
				heap.Enqueue((t, _ver[t], num12), (0.0 - num11, num12));
			}
		}
	}
}
