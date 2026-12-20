using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Flora;

/// <summary>2D polygon operations for lawns: area, orientation, simplicity, containment and triangulation with holes.</summary>
public static class Poly
{
	public static double SignedArea(IList<Vec2> r)
	{
		double a = 0;
		for (int i = 0, j = r.Count - 1; i < r.Count; j = i++)
		{
			a += (r[j].X * r[i].Y) - (r[i].X * r[j].Y);
		}
		return a * 0.5;
	}

	public static double Perimeter(IList<Vec2> r)
	{
		double p = 0;
		for (int i = 0, j = r.Count - 1; i < r.Count; j = i++)
		{
			p += Vec2.Distance(r[j], r[i]);
		}
		return p;
	}

	/// <summary>Removes a duplicated closing vertex and consecutive duplicates.</summary>
	public static List<Vec2> Clean(IList<Vec2> r, double tol = 1e-9)
	{
		List<Vec2> o = new List<Vec2>();
		foreach (Vec2 p in r)
		{
			if (o.Count == 0 || Vec2.Distance(o[o.Count - 1], p) > tol)
			{
				o.Add(p);
			}
		}
		while (o.Count > 1 && Vec2.Distance(o[0], o[o.Count - 1]) <= tol)
		{
			o.RemoveAt(o.Count - 1);
		}
		return o;
	}

	public static bool Contains(IList<Vec2> r, Vec2 p)
	{
		bool inside = false;
		for (int i = 0, j = r.Count - 1; i < r.Count; j = i++)
		{
			if (((r[i].Y > p.Y) != (r[j].Y > p.Y)) && (p.X < (r[j].X - r[i].X) * (p.Y - r[i].Y) / (r[j].Y - r[i].Y) + r[i].X))
			{
				inside = !inside;
			}
		}
		return inside;
	}

	private static double Cross(Vec2 o, Vec2 a, Vec2 b)
	{
		return (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
	}

	/// <summary>True when segments ab and cd cross at a point interior to both (touching at endpoints does not count).</summary>
	public static bool ProperCross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
	{
		double d1 = Cross(a, b, c);
		double d2 = Cross(a, b, d);
		double d3 = Cross(c, d, a);
		double d4 = Cross(c, d, b);
		return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
	}

	/// <summary>True when the ring has no self-intersection and no repeated vertex (brute force).</summary>
	public static bool IsSimple(IList<Vec2> r)
	{
		int n = r.Count;
		if (n < 3 || Math.Abs(SignedArea(r)) < 1e-12)
		{
			return false;
		}
		for (int i = 0; i < n; i++)
		{
			for (int j = i + 1; j < n; j++)
			{
				if (Vec2.Distance(r[i], r[j]) < 1e-12)
				{
					return false;
				}
			}
		}
		for (int i = 0; i < n; i++)
		{
			Vec2 a = r[i];
			Vec2 b = r[(i + 1) % n];
			for (int j = i + 1; j < n; j++)
			{
				if (j == i || (j + 1) % n == i || (i + 1) % n == j)
				{
					continue;
				}
				if (ProperCross(a, b, r[j], r[(j + 1) % n]))
				{
					return false;
				}
			}
		}
		return true;
	}

	public static bool RingsCross(IList<Vec2> a, IList<Vec2> b)
	{
		for (int i = 0; i < a.Count; i++)
		{
			for (int j = 0; j < b.Count; j++)
			{
				if (ProperCross(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]))
				{
					return true;
				}
			}
		}
		return false;
	}

	/// <summary>Validates an outer ring with holes. Returns null when valid or a short English reason.</summary>
	public static string Validate(IList<Vec2> outer, IList<IList<Vec2>> holes)
	{
		if (outer == null || outer.Count < 3)
		{
			return "fewer than 3 corners";
		}
		foreach (Vec2 p in outer)
		{
			if (!FM.Finite(p.X) || !FM.Finite(p.Y))
			{
				return "a corner has no valid coordinates";
			}
		}
		if (!IsSimple(outer))
		{
			return "the outline crosses itself or repeats a corner";
		}
		if (holes != null)
		{
			for (int h = 0; h < holes.Count; h++)
			{
				if (!IsSimple(holes[h]))
				{
					return "a hole crosses itself";
				}
				if (RingsCross(outer, holes[h]))
				{
					return "a hole crosses the outline";
				}
				if (!Contains(outer, holes[h][0]))
				{
					return "a hole lies outside the outline";
				}
				for (int k = h + 1; k < holes.Count; k++)
				{
					if (RingsCross(holes[h], holes[k]) || Contains(holes[k], holes[h][0]) || Contains(holes[h], holes[k][0]))
					{
						return "two holes overlap";
					}
				}
			}
		}
		return null;
	}

	public static double NetArea(IList<Vec2> outer, IList<IList<Vec2>> holes)
	{
		double a = Math.Abs(SignedArea(outer));
		if (holes != null)
		{
			foreach (IList<Vec2> h in holes)
			{
				a -= Math.Abs(SignedArea(h));
			}
		}
		return a;
	}

	// ---------------------------------------------------------------- triangulation

	/// <summary>Triangulates a simple polygon with optional holes (ear clipping with hole bridges). Returns triangles as index triplets into the returned vertex list; throws when the input is invalid.</summary>
	public static void Triangulate(IList<Vec2> outerIn, IList<IList<Vec2>> holesIn, out List<Vec2> verts, out List<int> tris)
	{
		string why = Validate(outerIn, holesIn);
		if (why != null)
		{
			throw new ArgumentException("invalid polygon: " + why);
		}
		List<Vec2> outer = Clean(outerIn);
		if (SignedArea(outer) < 0)
		{
			outer.Reverse();
		}
		List<List<Vec2>> holes = new List<List<Vec2>>();
		if (holesIn != null)
		{
			foreach (IList<Vec2> h in holesIn)
			{
				List<Vec2> hc = Clean(h);
				if (SignedArea(hc) > 0)
				{
					hc.Reverse();
				}
				holes.Add(hc);
			}
		}
		// Process holes from the right-most one so that earlier bridges are never crossed by later ones.
		holes = holes.OrderByDescending((List<Vec2> h) => h.Max((Vec2 p) => p.X)).ToList();
		List<Vec2> ring = new List<Vec2>(outer);
		List<List<Vec2>> pending = new List<List<Vec2>>(holes);
		List<List<Vec2>> all = new List<List<Vec2>>();
		all.Add(outer);
		all.AddRange(holes);
		while (pending.Count > 0)
		{
			// pick the pending hole with the shortest valid bridge to the current ring
			double best = double.MaxValue;
			int bh = -1;
			int bi = -1;
			int bj = -1;
			for (int h = 0; h < pending.Count; h++)
			{
				List<Vec2> hole = pending[h];
				for (int j = 0; j < hole.Count; j++)
				{
					for (int i = 0; i < ring.Count; i++)
					{
						double d = Vec2.Distance(ring[i], hole[j]);
						if (d >= best)
						{
							continue;
						}
						if (BridgeOk(ring[i], hole[j], ring, all, pending))
						{
							best = d;
							bh = h;
							bi = i;
							bj = j;
						}
					}
				}
			}
			if (bh < 0)
			{
				throw new InvalidOperationException("no valid bridge to a hole");
			}
			List<Vec2> hh = pending[bh];
			List<Vec2> merged = new List<Vec2>();
			for (int i = 0; i <= bi; i++)
			{
				merged.Add(ring[i]);
			}
			for (int k = 0; k < hh.Count; k++)
			{
				merged.Add(hh[(bj + k) % hh.Count]);
			}
			merged.Add(hh[bj]);
			for (int i = bi; i < ring.Count; i++)
			{
				merged.Add(ring[i]);
			}
			ring = merged;
			pending.RemoveAt(bh);
		}
		List<int> raw = EarClip(ring);
		Weld(ring, raw, out verts, out tris);
	}

	/// <summary>Merges vertices with identical coordinates (the two copies created by hole bridges) and drops unused vertices.</summary>
	public static void Weld(List<Vec2> ring, List<int> raw, out List<Vec2> verts, out List<int> tris)
	{
		Dictionary<string, int> first = new Dictionary<string, int>(StringComparer.Ordinal);
		int[] remap = new int[ring.Count];
		List<Vec2> outv = new List<Vec2>();
		for (int i = 0; i < ring.Count; i++)
		{
			string k = ring[i].X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + ring[i].Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
			int j;
			if (!first.TryGetValue(k, out j))
			{
				j = outv.Count;
				outv.Add(ring[i]);
				first[k] = j;
			}
			remap[i] = j;
		}
		tris = new List<int>(raw.Count);
		foreach (int t in raw)
		{
			tris.Add(remap[t]);
		}
		verts = outv;
	}

	private static bool BridgeOk(Vec2 a, Vec2 b, List<Vec2> ring, List<List<Vec2>> all, List<List<Vec2>> pending)
	{
		// must not properly cross any edge of the ring or of any pending hole
		if (CrossesAny(a, b, ring) )
		{
			return false;
		}
		foreach (List<Vec2> h in pending)
		{
			if (CrossesAny(a, b, h))
			{
				return false;
			}
		}
		// the segment must run through the polygon's interior: its midpoint is inside the outer ring and outside every hole
		Vec2 mid = new Vec2((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5);
		if (!Contains(all[0], mid))
		{
			return false;
		}
		for (int k = 1; k < all.Count; k++)
		{
			if (Contains(all[k], mid))
			{
				return false;
			}
		}
		// must not pass through other vertices
		foreach (Vec2 p in ring)
		{
			if (PointOnSegment(p, a, b) && Vec2.Distance(p, a) > 1e-9 && Vec2.Distance(p, b) > 1e-9)
			{
				return false;
			}
		}
		foreach (List<Vec2> h in pending)
		{
			foreach (Vec2 p in h)
			{
				if (PointOnSegment(p, a, b) && Vec2.Distance(p, a) > 1e-9 && Vec2.Distance(p, b) > 1e-9)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static bool CrossesAny(Vec2 a, Vec2 b, List<Vec2> ring)
	{
		for (int i = 0; i < ring.Count; i++)
		{
			if (ProperCross(a, b, ring[i], ring[(i + 1) % ring.Count]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool PointOnSegment(Vec2 p, Vec2 a, Vec2 b)
	{
		double c = Cross(a, b, p);
		double len = Vec2.Distance(a, b);
		if (len < 1e-15 || Math.Abs(c) > 1e-9 * Math.Max(1.0, len))
		{
			return false;
		}
		double t = ((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / (len * len);
		return t >= -1e-12 && t <= 1 + 1e-12;
	}

	private static bool InTriangle(Vec2 a, Vec2 b, Vec2 c, Vec2 p)
	{
		double d1 = Cross(a, b, p);
		double d2 = Cross(b, c, p);
		double d3 = Cross(c, a, p);
		return d1 >= -1e-12 && d2 >= -1e-12 && d3 >= -1e-12;
	}

	private static List<int> EarClip(List<Vec2> v)
	{
		int n = v.Count;
		List<int> idx = new List<int>();
		for (int i = 0; i < n; i++)
		{
			idx.Add(i);
		}
		List<int> tris = new List<int>();
		int guard = 0;
		int cur = 0;
		while (idx.Count > 3 && guard++ < 10 * n * n + 100)
		{
			bool clipped = false;
			int m = idx.Count;
			for (int k = 0; k < m; k++)
			{
				int ia = idx[(cur + k) % m];
				int ib = idx[(cur + k + 1) % m];
				int ic = idx[(cur + k + 2) % m];
				Vec2 a = v[ia];
				Vec2 b = v[ib];
				Vec2 c = v[ic];
				double area = Cross(a, b, c);
				if (area <= 1e-12)
				{
					continue;
				}
				bool ear = true;
				for (int t = 0; t < m; t++)
				{
					int ip = idx[t];
					if (ip == ia || ip == ib || ip == ic)
					{
						continue;
					}
					Vec2 p = v[ip];
					if (SamePoint(p, a) || SamePoint(p, b) || SamePoint(p, c))
					{
						continue;
					}
					if (InTriangle(a, b, c, p))
					{
						ear = false;
						break;
					}
				}
				if (ear)
				{
					tris.Add(ia);
					tris.Add(ib);
					tris.Add(ic);
					idx.RemoveAt((cur + k + 1) % m);
					cur = (cur + k) % Math.Max(1, idx.Count);
					clipped = true;
					break;
				}
			}
			if (!clipped)
			{
				// degenerate (collinear) leftovers: drop a zero-area vertex
				int drop = -1;
				for (int k = 0; k < m; k++)
				{
					int ia = idx[k];
					int ib = idx[(k + 1) % m];
					int ic = idx[(k + 2) % m];
					if (Math.Abs(Cross(v[ia], v[ib], v[ic])) <= 1e-9)
					{
						drop = (k + 1) % m;
						break;
					}
				}
				if (drop < 0)
				{
					throw new InvalidOperationException("ear clipping failed");
				}
				idx.RemoveAt(drop);
				cur = 0;
			}
		}
		if (idx.Count == 3 && Cross(v[idx[0]], v[idx[1]], v[idx[2]]) > 1e-12)
		{
			tris.Add(idx[0]);
			tris.Add(idx[1]);
			tris.Add(idx[2]);
		}
		return tris;
	}

	private static bool SamePoint(Vec2 a, Vec2 b)
	{
		return Math.Abs(a.X - b.X) < 1e-12 && Math.Abs(a.Y - b.Y) < 1e-12;
	}

	/// <summary>Conforming longest-edge refinement: edges longer than maxEdge are split at their midpoint (in every triangle that shares them) until none remains. Stops at maxTriangles and reports whether the limit was reached.</summary>
	public static bool Refine(List<Vec2> verts, List<int> tris, double maxEdge, int maxTriangles)
	{
		int nt = tris.Count / 3;
		List<int[]> T = new List<int[]>(nt);
		for (int i = 0; i < nt; i++)
		{
			T.Add(new int[] { tris[3 * i], tris[3 * i + 1], tris[3 * i + 2] });
		}
		Dictionary<long, List<int>> edgeTris = new Dictionary<long, List<int>>();
		SortedSet<KeyValuePair<double, long>> queue = new SortedSet<KeyValuePair<double, long>>(new LongestFirst());
		Action<int> addTri = delegate(int ti)
		{
			int[] t = T[ti];
			for (int e = 0; e < 3; e++)
			{
				long k = EdgeKey(t[e], t[(e + 1) % 3]);
				List<int> l;
				if (!edgeTris.TryGetValue(k, out l))
				{
					l = new List<int>(2);
					edgeTris[k] = l;
					double len = Vec2.Distance(verts[t[e]], verts[t[(e + 1) % 3]]);
					if (len > maxEdge)
					{
						queue.Add(new KeyValuePair<double, long>(len, k));
					}
				}
				l.Add(ti);
			}
		};
		for (int i = 0; i < T.Count; i++)
		{
			addTri(i);
		}
		int live = T.Count;
		bool limited = false;
		while (queue.Count > 0)
		{
			if (live + 2 > maxTriangles)
			{
				limited = true;
				break;
			}
			KeyValuePair<double, long> top = queue.Max;
			queue.Remove(top);
			long key = top.Value;
			List<int> users;
			if (!edgeTris.TryGetValue(key, out users) || users.Count == 0)
			{
				continue;
			}
			int a = (int)(key >> 32);
			int b = (int)(key & 0xFFFFFFFFL);
			Vec2 pm = new Vec2((verts[a].X + verts[b].X) * 0.5, (verts[a].Y + verts[b].Y) * 0.5);
			int m = verts.Count;
			verts.Add(pm);
			List<int> old = new List<int>(users);
			edgeTris.Remove(key);
			foreach (int ti in old)
			{
				int[] t = T[ti];
				// remove this triangle from its other edges
				for (int e = 0; e < 3; e++)
				{
					long k2 = EdgeKey(t[e], t[(e + 1) % 3]);
					if (k2 == key)
					{
						continue;
					}
					List<int> l2;
					if (edgeTris.TryGetValue(k2, out l2))
					{
						l2.Remove(ti);
					}
				}
				// find the opposite vertex c: orientation a->b in t
				int c = -1;
				bool forward = false;
				for (int e = 0; e < 3; e++)
				{
					if (t[e] == a && t[(e + 1) % 3] == b)
					{
						c = t[(e + 2) % 3];
						forward = true;
					}
					else if (t[e] == b && t[(e + 1) % 3] == a)
					{
						c = t[(e + 2) % 3];
						forward = false;
					}
				}
				int[] t1;
				int[] t2;
				if (forward)
				{
					t1 = new int[] { a, m, c };
					t2 = new int[] { m, b, c };
				}
				else
				{
					t1 = new int[] { b, m, c };
					t2 = new int[] { m, a, c };
				}
				T[ti] = t1;
				T.Add(t2);
				live++;
				addTri(ti);
				addTri(T.Count - 1);
				// the edges (c,a)/(c,b) shared with the untouched neighbours were re-registered by addTri
			}
			if (queue.Count > 4 * maxTriangles)
			{
				limited = true;
				break;
			}
		}
		tris.Clear();
		foreach (int[] t in T)
		{
			tris.Add(t[0]);
			tris.Add(t[1]);
			tris.Add(t[2]);
		}
		return limited;
	}

	private sealed class LongestFirst : IComparer<KeyValuePair<double, long>>
	{
		public int Compare(KeyValuePair<double, long> x, KeyValuePair<double, long> y)
		{
			int c = x.Key.CompareTo(y.Key);
			return c != 0 ? c : x.Value.CompareTo(y.Value);
		}
	}

	private static long EdgeKey(int a, int b)
	{
		int lo = Math.Min(a, b);
		int hi = Math.Max(a, b);
		return ((long)lo << 32) | (uint)hi;
	}
}
