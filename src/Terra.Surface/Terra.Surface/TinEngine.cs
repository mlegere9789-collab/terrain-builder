using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Terra.Core;

namespace Terra.Surface;

internal sealed class TinEngine
{
	internal readonly struct TriGeom
	{
		public readonly int ua;

		public readonly int va;

		public readonly int ub;

		public readonly int vb;

		public readonly int uc;

		public readonly int vc;

		public readonly int vmin;

		public readonly int vmax;

		public readonly long det;

		public readonly double za;

		public readonly double zb;

		public readonly double zc;

		public TriGeom(int ua, int va, int ub, int vb, int uc, int vc, double za, double zb, double zc)
		{
			this.ua = ua;
			this.va = va;
			this.ub = ub;
			this.vb = vb;
			this.uc = uc;
			this.vc = vc;
			this.za = za;
			this.zb = zb;
			this.zc = zc;
			det = (long)(ub - ua) * (long)(vc - va) - (long)(vb - va) * (long)(uc - ua);
			vmin = Math.Min(va, Math.Min(vb, vc));
			vmax = Math.Max(va, Math.Max(vb, vc));
		}

		public bool Span(int v, out long lo, out long hi)
		{
			lo = long.MaxValue;
			hi = long.MinValue;
			Edge(ua, va, ub, vb, v, ref lo, ref hi);
			Edge(ub, vb, uc, vc, v, ref lo, ref hi);
			Edge(uc, vc, ua, va, v, ref lo, ref hi);
			return lo <= hi;
		}

		private static void Edge(int pu, int pv, int qu, int qv, int v, ref long lo, ref long hi)
		{
			if (v < Math.Min(pv, qv) || v > Math.Max(pv, qv))
			{
				return;
			}
			if (pv == qv)
			{
				lo = Math.Min(lo, Math.Min(pu, qu));
				hi = Math.Max(hi, Math.Max(pu, qu));
				return;
			}
			long num = (long)pu * (long)(qv - pv) + (long)(v - pv) * (long)(qu - pu);
			long num2 = qv - pv;
			if (num2 < 0)
			{
				num = -num;
				num2 = -num2;
			}
			long val = FloorDiv(num, num2);
			long val2 = -FloorDiv(-num, num2);
			lo = Math.Min(lo, val2);
			hi = Math.Max(hi, val);
		}

		private static long FloorDiv(long a, long b)
		{
			long num = a / b;
			if (a % b == 0L || a < 0 == b < 0)
			{
				return num;
			}
			return num - 1;
		}
	}

	private readonly TinInput _in;

	private readonly int W;

	private readonly int H;

	private readonly float[] z;

	private readonly bool _uniform;

	private readonly double _thr;

	private readonly byte[] st;

	private readonly List<int> V0 = new List<int>();

	private readonly List<int> V1 = new List<int>();

	private readonly List<int> V2 = new List<int>();

	private readonly List<int> N0 = new List<int>();

	private readonly List<int> N1 = new List<int>();

	private readonly List<int> N2 = new List<int>();

	private readonly List<bool> Alive = new List<bool>();

	private int[]? vtri;

	private readonly HashSet<long> cset = new HashSet<long>(MixedLongComparer.Instance);

	private long faces;

	private int last;

	private readonly PriorityQueue<(int tri, int pt), double> heap = new PriorityQueue<(int, int), double>();

	private readonly List<int> cavity = new List<int>();

	private readonly List<int> newTris = new List<int>();

	private readonly HashSet<int> inCavity = new HashSet<int>();

	private readonly Dictionary<(int, int), (int t, int k)> edgeMap = new Dictionary<(int, int), (int, int)>();

	private readonly Stack<int> stack = new Stack<int>();

	private readonly List<(int a, int b, int outside, int outK)> boundary = new List<(int, int, int, int)>();

	[ThreadStatic]
	private static double[]? _buf;

	private const int Chunk = 512;

	private static readonly Vector<double> Iota = MakeIota();

	public TinEngine(TinInput input)
	{
		_in = input;
		W = input.W;
		H = input.H;
		z = input.Z;
		_uniform = input.ClassOf == null;
		_thr = (_uniform ? input.E : 0.0);
		st = new byte[z.Length];
	}

	private int Id(int u, int v)
	{
		return (H - 1 - v) * W + u;
	}

	private int U(int id)
	{
		return id % W;
	}

	private int Vv(int id)
	{
		return H - 1 - id / W;
	}

	private long Orient(int a, int b, int c)
	{
		return (long)(U(b) - U(a)) * (long)(Vv(c) - Vv(a)) - (long)(Vv(b) - Vv(a)) * (long)(U(c) - U(a));
	}

	private bool InCircle(int a, int b, int c, int d)
	{
		Int128 @int = U(a) - U(d);
		Int128 int2 = Vv(a) - Vv(d);
		Int128 int3 = U(b) - U(d);
		Int128 int4 = Vv(b) - Vv(d);
		Int128 int5 = U(c) - U(d);
		Int128 int6 = Vv(c) - Vv(d);
		return (@int * @int + int2 * int2) * (int3 * int6 - int5 * int4) - (int3 * int3 + int4 * int4) * (@int * int6 - int5 * int2) + (int5 * int5 + int6 * int6) * (@int * int4 - int3 * int2) > 0;
	}

	private static long Key(int a, int b)
	{
		if (a >= b)
		{
			return ((long)b << 32) | (uint)a;
		}
		return ((long)a << 32) | (uint)b;
	}

	private int Add(int a, int b, int c)
	{
		V0.Add(a);
		V1.Add(b);
		V2.Add(c);
		N0.Add(-1);
		N1.Add(-1);
		N2.Add(-1);
		Alive.Add(item: true);
		return V0.Count - 1;
	}

	private int Vtx(int t, int k)
	{
		return k switch
		{
			1 => V1[t], 
			0 => V0[t], 
			_ => V2[t], 
		};
	}

	private int Nb(int t, int k)
	{
		return k switch
		{
			1 => N1[t], 
			0 => N0[t], 
			_ => N2[t], 
		};
	}

	private void SetNb(int t, int k, int n)
	{
		switch (k)
		{
		case 0:
			N0[t] = n;
			break;
		case 1:
			N1[t] = n;
			break;
		default:
			N2[t] = n;
			break;
		}
	}

	private void SetV(int t, int a, int b, int c)
	{
		V0[t] = a;
		V1[t] = b;
		V2[t] = c;
	}

	private int SlotOf(int t, int v)
	{
		if (V0[t] != v)
		{
			if (V1[t] != v)
			{
				if (V2[t] != v)
				{
					return -1;
				}
				return 2;
			}
			return 1;
		}
		return 0;
	}

	private bool IsConstrained(int t, int k)
	{
		if (cset.Count > 0)
		{
			return cset.Contains(Key(Vtx(t, (k + 1) % 3), Vtx(t, (k + 2) % 3)));
		}
		return false;
	}

	private void SetVtri(int t)
	{
		if (vtri != null)
		{
			vtri[V0[t]] = t;
			vtri[V1[t]] = t;
			vtri[V2[t]] = t;
		}
	}

	private int NbAcross(int t, int x, int y)
	{
		for (int i = 0; i < 3; i++)
		{
			int num = Vtx(t, (i + 1) % 3);
			int num2 = Vtx(t, (i + 2) % 3);
			if ((num == x && num2 == y) || (num == y && num2 == x))
			{
				return Nb(t, i);
			}
		}
		throw new InvalidOperationException("edge not in triangle");
	}

	private void SetNbAcross(int t, int x, int y, int n)
	{
		for (int i = 0; i < 3; i++)
		{
			int num = Vtx(t, (i + 1) % 3);
			int num2 = Vtx(t, (i + 2) % 3);
			if ((num == x && num2 == y) || (num == y && num2 == x))
			{
				SetNb(t, i, n);
				return;
			}
		}
		throw new InvalidOperationException("edge not in triangle");
	}

	private void SeedFromTriangles(int[] tris)
	{
		Dictionary<long, (int, int)> dictionary = new Dictionary<long, (int, int)>(MixedLongComparer.Instance);
		for (int i = 0; i < tris.Length; i += 3)
		{
			int num = Add(tris[i], tris[i + 1], tris[i + 2]);
			for (int j = 0; j < 3; j++)
			{
				int num2 = Vtx(num, (j + 1) % 3);
				int num3 = Vtx(num, (j + 2) % 3);
				long key = ((long)num2 << 32) | (uint)num3;
				dictionary[key] = (num, j);
			}
			st[tris[i]] |= 1;
			st[tris[i + 1]] |= 1;
			st[tris[i + 2]] |= 1;
		}
		foreach (KeyValuePair<long, (int, int)> item in dictionary)
		{
			int num4 = (int)(item.Key >> 32);
			int num5 = (int)(item.Key & 0xFFFFFFFFu);
			if (dictionary.TryGetValue(((long)num5 << 32) | (uint)num4, out var value))
			{
				SetNb(item.Value.Item1, item.Value.Item2, value.Item1);
			}
		}
		faces = tris.Length / 3;
		last = V0.Count - 1;
	}

	private int Locate(int p)
	{
		int num = last;
		for (int i = 0; i < 4 * V0.Count + 16; i++)
		{
			if (!Alive[num])
			{
				num = FindAlive();
			}
			bool flag = false;
			for (int j = 0; j < 3; j++)
			{
				int a = Vtx(num, (j + 1) % 3);
				int b = Vtx(num, (j + 2) % 3);
				if (Orient(a, b, p) < 0)
				{
					int num2 = Nb(num, j);
					if (num2 >= 0)
					{
						num = num2;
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
		for (int k = 0; k < V0.Count; k++)
		{
			if (Alive[k] && Orient(V0[k], V1[k], p) >= 0 && Orient(V1[k], V2[k], p) >= 0 && Orient(V2[k], V0[k], p) >= 0)
			{
				return k;
			}
		}
		throw new InvalidOperationException("point location failed");
	}

	private int FindAlive()
	{
		for (int num = V0.Count - 1; num >= 0; num--)
		{
			if (Alive[num])
			{
				return num;
			}
		}
		throw new InvalidOperationException();
	}

	private void Insert(int p, int knownTri = -1)
	{
		int num = ((knownTri >= 0 && Alive[knownTri]) ? knownTri : Locate(p));
		cavity.Clear();
		inCavity.Clear();
		stack.Clear();
		boundary.Clear();
		bool flag = cset.Count > 0;
		stack.Push(num);
		inCavity.Add(num);
		while (stack.Count > 0)
		{
			int num2 = stack.Pop();
			cavity.Add(num2);
			for (int i = 0; i < 3; i++)
			{
				int num3 = Nb(num2, i);
				if (num3 >= 0 && !inCavity.Contains(num3) && (!flag || !IsConstrained(num2, i)) && InCircle(V0[num3], V1[num3], V2[num3], p))
				{
					inCavity.Add(num3);
					stack.Push(num3);
				}
			}
		}
		EnsureStarShaped(p, num);
		foreach (int item6 in cavity)
		{
			for (int j = 0; j < 3; j++)
			{
				int num4 = Nb(item6, j);
				if (num4 >= 0 && inCavity.Contains(num4))
				{
					continue;
				}
				int item = Vtx(item6, (j + 1) % 3);
				int item2 = Vtx(item6, (j + 2) % 3);
				int item3 = -1;
				if (num4 >= 0)
				{
					for (int k = 0; k < 3; k++)
					{
						if (Nb(num4, k) == item6)
						{
							item3 = k;
							break;
						}
					}
				}
				boundary.Add((item, item2, num4, item3));
			}
		}
		foreach (int item7 in cavity)
		{
			Alive[item7] = false;
		}
		newTris.Clear();
		edgeMap.Clear();
		foreach (var (num5, num6, num7, k2) in boundary)
		{
			if (Orient(num5, num6, p) != 0L)
			{
				int num8 = Add(num5, num6, p);
				SetNb(num8, 2, num7);
				if (num7 >= 0)
				{
					SetNb(num7, k2, num8);
				}
				newTris.Add(num8);
				edgeMap[(num6, p)] = (num8, 0);
				edgeMap[(p, num5)] = (num8, 1);
			}
		}
		foreach (int newTri in newTris)
		{
			int item4 = V1[newTri];
			int item5 = V0[newTri];
			if (edgeMap.TryGetValue((p, item4), out (int, int) value))
			{
				SetNb(newTri, 0, value.Item1);
			}
			if (edgeMap.TryGetValue((item5, p), out (int, int) value2))
			{
				SetNb(newTri, 1, value2.Item1);
			}
			SetVtri(newTri);
		}
		faces += newTris.Count - cavity.Count;
		st[p] |= 1;
		if (newTris.Count > 0)
		{
			last = newTris[0];
		}
	}

	private void EnsureStarShaped(int p, int start)
	{
		if (V0.Count == 0)
		{
			return;
		}
		bool flag = true;
		int num = 0;
		while (flag && num++ < 1000)
		{
			flag = false;
			for (int i = 0; i < cavity.Count; i++)
			{
				if (flag)
				{
					break;
				}
				int num2 = cavity[i];
				if (num2 == start)
				{
					continue;
				}
				for (int j = 0; j < 3; j++)
				{
					int num3 = Nb(num2, j);
					if (num3 < 0 || !inCavity.Contains(num3))
					{
						long num4 = Orient(Vtx(num2, (j + 1) % 3), Vtx(num2, (j + 2) % 3), p);
						if (num4 < 0 || (num4 == 0L && num3 >= 0))
						{
							inCavity.Remove(num2);
							flag = true;
							break;
						}
					}
				}
			}
			if (!flag)
			{
				break;
			}
			HashSet<int> hashSet = new HashSet<int> { start };
			Stack<int> stack = new Stack<int>();
			stack.Push(start);
			while (stack.Count > 0)
			{
				int t = stack.Pop();
				for (int k = 0; k < 3; k++)
				{
					int num5 = Nb(t, k);
					if (num5 >= 0 && inCavity.Contains(num5) && hashSet.Add(num5))
					{
						stack.Push(num5);
					}
				}
			}
			inCavity.IntersectWith(hashSet);
			cavity.RemoveAll((int x) => !inCavity.Contains(x));
		}
	}

	private List<int> Incident(int p)
	{
		List<int> list = new List<int>();
		HashSet<int> hashSet = new HashSet<int>();
		int num = vtri[p];
		if (num < 0 || !Alive[num] || SlotOf(num, p) < 0)
		{
			num = -1;
			for (int num2 = V0.Count - 1; num2 >= 0; num2--)
			{
				if (Alive[num2] && SlotOf(num2, p) >= 0)
				{
					num = num2;
					break;
				}
			}
			if (num < 0)
			{
				return list;
			}
		}
		Stack<int> stack = new Stack<int>();
		stack.Push(num);
		hashSet.Add(num);
		while (stack.Count > 0)
		{
			int num3 = stack.Pop();
			list.Add(num3);
			int num4 = SlotOf(num3, p);
			int[] array = new int[2]
			{
				(num4 + 1) % 3,
				(num4 + 2) % 3
			};
			foreach (int k in array)
			{
				int num5 = Nb(num3, k);
				if (num5 >= 0 && hashSet.Add(num5))
				{
					stack.Push(num5);
				}
			}
		}
		return list;
	}

	private bool FindEdge(int p, int q, out int t, out int k)
	{
		foreach (int item in Incident(p))
		{
			int num = SlotOf(item, p);
			if (Vtx(item, (num + 1) % 3) == q)
			{
				t = item;
				k = (num + 2) % 3;
				return true;
			}
			if (Vtx(item, (num + 2) % 3) == q)
			{
				t = item;
				k = (num + 1) % 3;
				return true;
			}
		}
		t = (k = -1);
		return false;
	}

	private (int A, int B) Flip(int t, int k)
	{
		int num = Nb(t, k);
		int num2 = Vtx(t, k);
		int num3 = Vtx(t, (k + 1) % 3);
		int num4 = Vtx(t, (k + 2) % 3);
		int num5 = -1;
		for (int i = 0; i < 3; i++)
		{
			int num6 = Vtx(num, i);
			if (num6 != num3 && num6 != num4)
			{
				num5 = num6;
			}
		}
		int value = NbAcross(t, num2, num3);
		int num7 = NbAcross(t, num4, num2);
		int num8 = NbAcross(num, num3, num5);
		int value2 = NbAcross(num, num5, num4);
		SetV(t, num2, num3, num5);
		SetV(num, num2, num5, num4);
		N0[t] = num8;
		N1[t] = num;
		N2[t] = value;
		N0[num] = value2;
		N1[num] = num7;
		N2[num] = t;
		if (num8 >= 0)
		{
			SetNbAcross(num8, num3, num5, t);
		}
		if (num7 >= 0)
		{
			SetNbAcross(num7, num4, num2, num);
		}
		if (vtri != null)
		{
			vtri[num2] = t;
			vtri[num3] = t;
			vtri[num5] = t;
			vtri[num4] = num;
		}
		return (A: num2, B: num5);
	}

	private bool ForceEdge(int a, int b, List<(int, int)> skipped)
	{
		if (a == b)
		{
			return true;
		}
		if (cset.Contains(Key(a, b)))
		{
			return true;
		}
		if (FindEdge(a, b, out var _, out var _))
		{
			cset.Add(Key(a, b));
			return true;
		}
		int num = -1;
		foreach (int item in Incident(a))
		{
			int num2 = SlotOf(item, a);
			int num3 = Vtx(item, (num2 + 1) % 3);
			int num4 = Vtx(item, (num2 + 2) % 3);
			long num5 = Orient(a, num3, b);
			long num6 = Orient(a, b, num4);
			if (num5 == 0L && Dot(a, num3, b) > 0)
			{
				return ForceEdge(a, num3, skipped) && ForceEdge(num3, b, skipped);
			}
			if (num6 == 0L && Dot(a, num4, b) > 0)
			{
				return ForceEdge(a, num4, skipped) && ForceEdge(num4, b, skipped);
			}
			if (num5 > 0 && num6 > 0)
			{
				num = item;
				break;
			}
		}
		if (num < 0)
		{
			skipped.Add((a, b));
			return false;
		}
		List<(int, int)> list = new List<(int, int)>();
		int num7 = SlotOf(num, a);
		int num8 = Vtx(num, (num7 + 1) % 3);
		int num9 = Vtx(num, (num7 + 2) % 3);
		int t2 = num;
		while (true)
		{
			if (cset.Contains(Key(num9, num8)))
			{
				skipped.Add((a, b));
				return false;
			}
			list.Add((num8, num9));
			int num10 = NbAcross(t2, num9, num8);
			if (num10 < 0)
			{
				skipped.Add((a, b));
				return false;
			}
			int num11 = -1;
			for (int i = 0; i < 3; i++)
			{
				int num12 = Vtx(num10, i);
				if (num12 != num9 && num12 != num8)
				{
					num11 = num12;
				}
			}
			if (num11 == b)
			{
				break;
			}
			long num13 = Orient(a, b, num11);
			if (num13 == 0L)
			{
				if (ForceEdge(a, num11, skipped))
				{
					return ForceEdge(num11, b, skipped);
				}
				return false;
			}
			if (num13 > 0)
			{
				num9 = num11;
			}
			else
			{
				num8 = num11;
			}
			t2 = num10;
		}
		LinkedList<(int, int)> linkedList = new LinkedList<(int, int)>(list);
		List<(int, int)> list2 = new List<(int, int)>();
		int num14 = 0;
		int num15 = 100 + 20 * list.Count * list.Count;
		while (linkedList.Count > 0)
		{
			if (++num14 > num15)
			{
				skipped.Add((a, b));
				return false;
			}
			var (num16, num17) = linkedList.First.Value;
			linkedList.RemoveFirst();
			if (!FindEdge(num16, num17, out var t3, out var k2))
			{
				continue;
			}
			int t4 = Nb(t3, k2);
			int num18 = Vtx(t3, k2);
			int num19 = Vtx(t3, (k2 + 1) % 3);
			int num20 = Vtx(t3, (k2 + 2) % 3);
			int num21 = -1;
			for (int j = 0; j < 3; j++)
			{
				int num22 = Vtx(t4, j);
				if (num22 != num19 && num22 != num20)
				{
					num21 = num22;
				}
			}
			if (Orient(num18, num19, num21) > 0 && Orient(num21, num20, num18) > 0)
			{
				Flip(t3, k2);
				long num23 = Orient(a, b, num18);
				long num24 = Orient(a, b, num21);
				if ((num23 > 0 && num24 < 0) || (num23 < 0 && num24 > 0))
				{
					linkedList.AddLast((num18, num21));
				}
				else
				{
					list2.Add((num18, num21));
				}
			}
			else
			{
				linkedList.AddLast((num16, num17));
			}
		}
		cset.Add(Key(a, b));
		Stack<(int, int)> stack = new Stack<(int, int)>(list2);
		while (stack.Count > 0)
		{
			var (num25, num26) = stack.Pop();
			if (cset.Contains(Key(num25, num26)) || !FindEdge(num25, num26, out var t5, out var k3))
			{
				continue;
			}
			int num27 = Nb(t5, k3);
			if (num27 < 0)
			{
				continue;
			}
			int num28 = Vtx(t5, k3);
			int num29 = Vtx(t5, (k3 + 1) % 3);
			int num30 = Vtx(t5, (k3 + 2) % 3);
			int num31 = -1;
			for (int l = 0; l < 3; l++)
			{
				int num32 = Vtx(num27, l);
				if (num32 != num29 && num32 != num30)
				{
					num31 = num32;
				}
			}
			if (InCircle(num28, num29, num30, num31) && Orient(num28, num29, num31) > 0 && Orient(num31, num30, num28) > 0)
			{
				Flip(t5, k3);
				stack.Push((num28, num29));
				stack.Push((num29, num31));
				stack.Push((num31, num30));
				stack.Push((num30, num28));
			}
		}
		return true;
	}

	private long Dot(int a, int p, int b)
	{
		return (long)(U(p) - U(a)) * (long)(U(b) - U(a)) + (long)(Vv(p) - Vv(a)) * (long)(Vv(b) - Vv(a));
	}

	private TriGeom Geom(int t)
	{
		int num = V0[t];
		int num2 = V1[t];
		int num3 = V2[t];
		return new TriGeom(U(num), Vv(num), U(num2), Vv(num2), U(num3), Vv(num3), z[num], z[num2], z[num3]);
	}

	private double Excess(int id, double err)
	{
		if (!_uniform)
		{
			return err - _in.ClassLimit[_in.ClassOf[id]];
		}
		return err;
	}

	private void ScanRow(in TriGeom g, int v, ref double best, ref int bestPt)
	{
		if (!g.Span(v, out var lo, out var hi))
		{
			return;
		}
		int num = (int)(hi - lo + 1);
		int num2 = Id((int)lo, v);
		double value = g.det;
		long num3 = (g.ub - lo) * (g.vc - v) - (g.vb - v) * (g.uc - lo);
		long num4 = (g.uc - lo) * (g.va - v) - (g.vc - v) * (g.ua - lo);
		long num5 = g.vb - g.vc;
		long num6 = g.vc - g.va;
		if (_in.UseSimd && Vector.IsHardwareAccelerated && num >= 4 * Vector<double>.Count)
		{
			double[] array = _buf ?? (_buf = new double[512]);
			int count = Vector<double>.Count;
			for (int i = 0; i < num; i += 512)
			{
				int num7 = Math.Min(512, num - i);
				int j;
				for (j = 0; j + 2 * count <= num7; j += 2 * count)
				{
					Vector.Widen(new Vector<float>(z, num2 + i + j), out var low, out var high);
					for (int k = 0; k < 2; k++)
					{
						int num8 = j + k * count;
						double value2 = num3 + (i + num8) * num5;
						double value3 = num4 + (i + num8) * num6;
						Vector<double> iota = Iota;
						Vector<double> vector = new Vector<double>(value2) + iota * num5;
						Vector<double> vector2 = new Vector<double>(value3) + iota * num6;
						Vector<double> vector3 = new Vector<double>(value) - vector - vector2;
						Vector<double> vector4 = (vector * g.za + vector2 * g.zb + vector3 * g.zc) / new Vector<double>(value);
						Vector.Abs(((k == 0) ? low : high) - vector4).CopyTo(array, num8);
					}
				}
				for (; j < num7; j++)
				{
					long num9 = i + j;
					long num10 = num3 + num9 * num5;
					long num11 = num4 + num9 * num6;
					long num12 = g.det - num10 - num11;
					double num13 = ((double)num10 * g.za + (double)num11 * g.zb + (double)num12 * g.zc) / (double)g.det;
					array[j] = Math.Abs((double)z[num2 + i + j] - num13);
				}
				for (int l = 0; l < num7; l++)
				{
					int num14 = num2 + i + l;
					if (st[num14] == 0)
					{
						double num15 = Excess(num14, array[l]);
						if (num15 > best || (num15 == best && num14 < bestPt))
						{
							best = num15;
							bestPt = num14;
						}
					}
				}
			}
			return;
		}
		for (int m = 0; m < num; m++)
		{
			int num16 = num2 + m;
			if (st[num16] == 0)
			{
				long num17 = num3 + m * num5;
				long num18 = num4 + m * num6;
				long num19 = g.det - num17 - num18;
				double num20 = ((double)num17 * g.za + (double)num18 * g.zb + (double)num19 * g.zc) / (double)g.det;
				double num21 = Excess(num16, Math.Abs((double)z[num16] - num20));
				if (num21 > best || (num21 == best && num16 < bestPt))
				{
					best = num21;
					bestPt = num16;
				}
			}
		}
	}

	private static Vector<double> MakeIota()
	{
		double[] array = new double[Vector<double>.Count];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = i;
		}
		return new Vector<double>(array);
	}

	private (double best, int pt) ScanTri(int t, bool allowParallel)
	{
		TriGeom g = Geom(t);
		if (g.det == 0L)
		{
			return (best: double.NegativeInfinity, pt: -1);
		}
		int num = g.vmax - g.vmin + 1;
		long num2 = (long)num * (long)(Math.Max(g.ua, Math.Max(g.ub, g.uc)) - Math.Min(g.ua, Math.Min(g.ub, g.uc)) + 1);
		double best = double.NegativeInfinity;
		int bestPt = -1;
		if (allowParallel && num2 >= 262144 && Par.Degree > 1 && num >= 64)
		{
			TriGeom gg = g;
			return Par.Reduce(num, 16, (double.NegativeInfinity, -1), delegate(long r0, long r1)
			{
				double best2 = double.NegativeInfinity;
				int bestPt2 = -1;
				for (long num3 = r0; num3 < r1; num3++)
				{
					ScanRow(in gg, gg.vmin + (int)num3, ref best2, ref bestPt2);
				}
				return (best: best2, pt: bestPt2);
			}, ((double best, int pt) x, (double best, int pt) y) => (!(y.best > x.best) && (y.best != x.best || y.pt < 0 || (x.pt >= 0 && y.pt >= x.pt))) ? x : y);
		}
		if (num2 >= 4096)
		{
			Cancel.Poll();
		}
		for (int i = g.vmin; i <= g.vmax; i++)
		{
			ScanRow(in g, i, ref best, ref bestPt);
			if (num2 >= 262144 && (i & 0x1F) == 0)
			{
				Cancel.Poll();
			}
		}
		return (best: best, pt: bestPt);
	}

	private void ScanAndEnqueue(int t, bool allowParallel)
	{
		var (num, num2) = ScanTri(t, allowParallel);
		if (num2 >= 0 && num > _thr)
		{
			heap.Enqueue((t, num2), 0.0 - num);
		}
	}

	public TinOutput Run()
	{
		TinOutput tinOutput = new TinOutput();
		Progress progress = _in.Progress;
		if (_in.SeedTris != null)
		{
			SeedFromTriangles(_in.SeedTris);
			for (int j = 0; j < z.Length; j++)
			{
				if (_in.Eligible != null && !_in.Eligible[j] && st[j] == 0)
				{
					st[j] = 2;
				}
			}
		}
		else
		{
			int num = Id(0, H - 1);
			int num2 = Id(W - 1, H - 1);
			int num3 = Id(0, 0);
			int num4 = Id(W - 1, 0);
			int num5 = Add(num3, num4, num2);
			int num6 = Add(num3, num2, num);
			SetNb(num5, 1, num6);
			SetNb(num6, 2, num5);
			int[] array = new int[4] { num, num2, num3, num4 };
			foreach (int num7 in array)
			{
				st[num7] |= 1;
			}
			faces = 2L;
			last = num6;
			for (int l = 1; l < W - 1; l++)
			{
				Insert(Id(l, H - 1));
				Insert(Id(l, 0));
				if ((l & 0x1F) == 0)
				{
					Cancel.Poll();
				}
			}
			for (int m = 1; m < H - 1; m++)
			{
				Insert(Id(0, m));
				Insert(Id(W - 1, m));
				if ((m & 0x1F) == 0)
				{
					Cancel.Poll();
				}
			}
			progress?.Step("boundary", 0.2);
			if (_in.FaceLimit < faces && !_in.StopAtFaceLimit)
			{
				throw new TerraException(Messages.E140(faces, _in.FaceBudgetForMessage));
			}
			if (_in.ForcedNodes.Length != 0 || _in.Constraints.Length != 0)
			{
				vtri = new int[z.Length];
				Compat.Fill(vtri, -1);
				for (int n = 0; n < V0.Count; n++)
				{
					if (Alive[n])
					{
						SetVtri(n);
					}
				}
				foreach (int item in from i in _in.ForcedNodes.Distinct()
					orderby i
					select i)
				{
					if ((st[item] & 1) == 0)
					{
						Insert(item);
						Cancel.Poll();
					}
				}
				(int, int)[] constraints = _in.Constraints;
				for (int k = 0; k < constraints.Length; k++)
				{
					var (num8, num9) = constraints[k];
					if (num8 != num9)
					{
						Cancel.Poll();
						ForceEdge(num8, num9, tinOutput.SkippedConstraints);
					}
				}
				if (_in.FaceLimit < faces && !_in.StopAtFaceLimit)
				{
					throw new TerraException(Messages.E140(faces, _in.FaceBudgetForMessage));
				}
			}
		}
		tinOutput.InitialFaces = faces;
		for (int num10 = 0; num10 < V0.Count; num10++)
		{
			if (Alive[num10])
			{
				ScanAndEnqueue(num10, allowParallel: true);
			}
		}
		progress?.Step("scan", 0.3);
		long num11 = 0L;
		while (heap.Count > 0)
		{
			heap.TryPeek(out (int, int) element, out double priority);
			double num12 = 0.0 - priority;
			if (!Alive[element.Item1])
			{
				heap.Dequeue();
				continue;
			}
			if (st[element.Item2] != 0)
			{
				heap.Dequeue();
				ScanAndEnqueue(element.Item1, allowParallel: true);
				continue;
			}
			if (num12 <= _thr)
			{
				break;
			}
			if ((num11 & 0x1F) == 0L)
			{
				Cancel.Poll();
			}
			if ((num11 & 0x3FF) == 0L)
			{
				progress?.Step("insert", 0.3 + 0.6 * Math.Min(1.0, (double)num11 / Math.Max(1.0, (double)z.Length / 4.0)));
			}
			if (faces + 2 > _in.FaceLimit)
			{
				if (_in.StopAtFaceLimit)
				{
					break;
				}
				throw new TerraException(Messages.E140(faces + 2, _in.FaceBudgetForMessage));
			}
			heap.Dequeue();
			Insert(element.Item2, element.Item1);
			num11++;
			foreach (int newTri in newTris)
			{
				ScanAndEnqueue(newTri, allowParallel: true);
			}
		}
		tinOutput.InsertedByGreedy = (int)num11;
		tinOutput.NextExcess = double.NegativeInfinity;
		tinOutput.NextError = 0.0;
		tinOutput.Converged = true;
		while (heap.Count > 0)
		{
			heap.TryPeek(out (int, int) element2, out double priority2);
			if (!Alive[element2.Item1])
			{
				heap.Dequeue();
				continue;
			}
			if (st[element2.Item2] != 0)
			{
				heap.Dequeue();
				ScanAndEnqueue(element2.Item1, allowParallel: true);
				continue;
			}
			tinOutput.NextExcess = 0.0 - priority2;
			tinOutput.NextError = (_uniform ? (0.0 - priority2) : double.NaN);
			tinOutput.Converged = 0.0 - priority2 <= _thr;
			break;
		}
		tinOutput.State = st;
		tinOutput.Faces = faces;
		List<int> list = new List<int>((int)Math.Min(536870911L, faces * 3));
		for (int num13 = 0; num13 < V0.Count; num13++)
		{
			if (Alive[num13])
			{
				list.Add(V0[num13]);
				list.Add(V1[num13]);
				list.Add(V2[num13]);
			}
		}
		tinOutput.Triangles = list.ToArray();
		int num14 = 0;
		for (int num15 = 0; num15 < st.Length; num15++)
		{
			if (((uint)st[num15] & (true ? 1u : 0u)) != 0)
			{
				num14++;
			}
		}
		tinOutput.Vertices = num14;
		return tinOutput;
	}

	public static (double maxErr, double[] perClass) Residuals(TinInput inp, TinOutput o, int classCount)
	{
		TinInput inp2 = inp;
		int W = inp2.W;
		int H = inp2.H;
		float[] z = inp2.Z;
		int[] tris = o.Triangles;
		byte[] st = o.State;
		int num = tris.Length / 3;
		(double max, double[] cls)[] resArr = new(double, double[])[(num + 255) / 256];
		Par.ForBlocks(num, 256, delegate(long t0, long t1)
		{
			double[] array4 = new double[Math.Max(1, classCount)];
			double num3 = 0.0;
			for (long num4 = t0; num4 < t1; num4++)
			{
				int num5 = tris[3 * num4];
				int num6 = tris[3 * num4 + 1];
				int num7 = tris[3 * num4 + 2];
				int num8 = num5 % W;
				int num9 = H - 1 - num5 / W;
				int num10 = num6 % W;
				int num11 = H - 1 - num6 / W;
				int num12 = num7 % W;
				int num13 = H - 1 - num7 / W;
				TriGeom triGeom = new TriGeom(num8, num9, num10, num11, num12, num13, z[num5], z[num6], z[num7]);
				if (triGeom.det != 0L)
				{
					for (int k = triGeom.vmin; k <= triGeom.vmax; k++)
					{
						if (triGeom.Span(k, out var lo, out var hi))
						{
							for (long num14 = lo; num14 <= hi; num14++)
							{
								int num15 = (H - 1 - k) * W + (int)num14;
								if ((st[num15] & 1) == 0 && (inp2.Eligible == null || inp2.Eligible[num15]))
								{
									long num16 = (num10 - num14) * (num13 - k) - (num11 - k) * (num12 - num14);
									long num17 = (num12 - num14) * (num9 - k) - (num13 - k) * (num8 - num14);
									long num18 = triGeom.det - num16 - num17;
									double num19 = ((double)num16 * triGeom.za + (double)num17 * triGeom.zb + (double)num18 * triGeom.zc) / (double)triGeom.det;
									double num20 = Math.Abs((double)z[num15] - num19);
									if (num20 > num3)
									{
										num3 = num20;
									}
									int num21 = ((inp2.ClassOf != null) ? inp2.ClassOf[num15] : 0);
									if (num20 > array4[num21])
									{
										array4[num21] = num20;
									}
								}
							}
						}
					}
				}
			}
			resArr[t0 / 256] = (max: num3, cls: array4);
		});
		double num2 = 0.0;
		double[] array = new double[Math.Max(1, classCount)];
		(double, double[])[] array2 = resArr;
		for (int i = 0; i < array2.Length; i++)
		{
			var (val, array3) = array2[i];
			if (array3 != null)
			{
				num2 = Math.Max(num2, val);
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = Math.Max(array[j], array3[j]);
				}
			}
		}
		return (maxErr: num2, perClass: array);
	}
}
