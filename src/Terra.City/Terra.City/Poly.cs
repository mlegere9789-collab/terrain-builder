using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.City;

/// <summary>A planar polygon with holes. Outer ring is counter-clockwise, holes are clockwise (normalised by <see cref="Normalize"/>).</summary>
public sealed class Polygon
{
	public Pt[] Outer { get; set; } = new Pt[0];

	public List<Pt[]> Holes { get; set; } = new List<Pt[]>();

	public Polygon()
	{
	}

	public Polygon(Pt[] outer, IEnumerable<Pt[]> holes = null)
	{
		Outer = outer;
		if (holes != null)
		{
			Holes.AddRange(holes);
		}
		Normalize();
	}

	public double Area
	{
		get
		{
			double a = Math.Abs(Poly.SignedArea(Outer));
			foreach (Pt[] h in Holes)
			{
				a -= Math.Abs(Poly.SignedArea(h));
			}
			return a;
		}
	}

	public double Perimeter
	{
		get
		{
			double l = Poly.Perimeter(Outer);
			foreach (Pt[] h in Holes)
			{
				l += Poly.Perimeter(h);
			}
			return l;
		}
	}

	public int VertexCount => Outer.Length + Holes.Sum((Pt[] h) => h.Length);

	public Pt Centroid => Poly.Centroid(Outer);

	public void Normalize()
	{
		Outer = Poly.Ccw(Poly.DropClosing(Outer));
		for (int i = 0; i < Holes.Count; i++)
		{
			Holes[i] = Poly.Cw(Poly.DropClosing(Holes[i]));
		}
		Holes.RemoveAll((Pt[] h) => h.Length < 3);
	}

	public bool Contains(double x, double y)
	{
		if (!Poly.Contains(Outer, x, y))
		{
			return false;
		}
		foreach (Pt[] h in Holes)
		{
			if (Poly.Contains(h, x, y))
			{
				return false;
			}
		}
		return true;
	}

	public void Bounds(out double x0, out double y0, out double x1, out double y1)
	{
		Poly.Bounds(Outer, out x0, out y0, out x1, out y1);
	}

	public Polygon Clone()
	{
		Polygon p = new Polygon
		{
			Outer = (Pt[])Outer.Clone()
		};
		foreach (Pt[] h in Holes)
		{
			p.Holes.Add((Pt[])h.Clone());
		}
		return p;
	}

	public IEnumerable<Pt[]> Rings()
	{
		yield return Outer;
		foreach (Pt[] h in Holes)
		{
			yield return h;
		}
	}

	/// <summary>Moves the polygon by (dx, dy).</summary>
	public Polygon Translated(double dx, double dy)
	{
		Polygon p = new Polygon();
		p.Outer = Outer.Select((Pt q) => new Pt(q.X + dx, q.Y + dy)).ToArray();
		foreach (Pt[] h in Holes)
		{
			p.Holes.Add(h.Select((Pt q) => new Pt(q.X + dx, q.Y + dy)).ToArray());
		}
		return p;
	}
}

/// <summary>An oriented rectangle: the minimum-area bounding box of a point set.</summary>
public struct OrientedRect
{
	public Pt Center;

	/// <summary>Unit vector along the long side.</summary>
	public Pt U;

	public double Length;

	public double Width;

	public double AngleDeg => Math.Atan2(U.Y, U.X) * 180.0 / Math.PI;

	public Pt[] Corners()
	{
		Pt v = new Pt(-U.Y, U.X);
		double hl = Length / 2.0;
		double hw = Width / 2.0;
		return new Pt[4]
		{
			new Pt(Center.X - U.X * hl - v.X * hw, Center.Y - U.Y * hl - v.Y * hw),
			new Pt(Center.X + U.X * hl - v.X * hw, Center.Y + U.Y * hl - v.Y * hw),
			new Pt(Center.X + U.X * hl + v.X * hw, Center.Y + U.Y * hl + v.Y * hw),
			new Pt(Center.X - U.X * hl + v.X * hw, Center.Y - U.Y * hl + v.Y * hw)
		};
	}
}

/// <summary>Plan-view polygon geometry used by every part of the city module.</summary>
public static class Poly
{
	public const double Eps = 1E-9;

	public static double SignedArea(IList<Pt> r)
	{
		double s = 0.0;
		int n = r.Count;
		for (int i = 0; i < n; i++)
		{
			Pt a = r[i];
			Pt b = r[(i + 1) % n];
			s += a.X * b.Y - b.X * a.Y;
		}
		return s / 2.0;
	}

	public static double Perimeter(IList<Pt> r)
	{
		double s = 0.0;
		int n = r.Count;
		for (int i = 0; i < n; i++)
		{
			s += r[i].Dist(r[(i + 1) % n]);
		}
		return s;
	}

	public static Pt Centroid(IList<Pt> r)
	{
		double a = SignedArea(r);
		int n = r.Count;
		if (n == 0)
		{
			return new Pt(0.0, 0.0);
		}
		if (Math.Abs(a) < 1E-12)
		{
			double sx = 0.0;
			double sy = 0.0;
			foreach (Pt p in r)
			{
				sx += p.X;
				sy += p.Y;
			}
			return new Pt(sx / n, sy / n);
		}
		double cx = 0.0;
		double cy = 0.0;
		for (int i = 0; i < n; i++)
		{
			Pt p1 = r[i];
			Pt p2 = r[(i + 1) % n];
			double f = p1.X * p2.Y - p2.X * p1.Y;
			cx += (p1.X + p2.X) * f;
			cy += (p1.Y + p2.Y) * f;
		}
		return new Pt(cx / (6.0 * a), cy / (6.0 * a));
	}

	public static void Bounds(IList<Pt> r, out double x0, out double y0, out double x1, out double y1)
	{
		x0 = double.MaxValue;
		y0 = double.MaxValue;
		x1 = double.MinValue;
		y1 = double.MinValue;
		foreach (Pt p in r)
		{
			if (p.X < x0)
			{
				x0 = p.X;
			}
			if (p.X > x1)
			{
				x1 = p.X;
			}
			if (p.Y < y0)
			{
				y0 = p.Y;
			}
			if (p.Y > y1)
			{
				y1 = p.Y;
			}
		}
	}

	public static Pt[] DropClosing(Pt[] r)
	{
		if (r.Length > 1 && r[0].X == r[r.Length - 1].X && r[0].Y == r[r.Length - 1].Y)
		{
			Pt[] c = new Pt[r.Length - 1];
			Array.Copy(r, c, c.Length);
			return c;
		}
		return r;
	}

	public static Pt[] Ccw(Pt[] r)
	{
		if (SignedArea(r) >= 0.0)
		{
			return r;
		}
		return r.Reverse().ToArray();
	}

	public static Pt[] Cw(Pt[] r)
	{
		if (SignedArea(r) <= 0.0)
		{
			return r;
		}
		return r.Reverse().ToArray();
	}

	/// <summary>Even-odd point in ring test.</summary>
	public static bool Contains(IList<Pt> r, double x, double y)
	{
		bool inside = false;
		int n = r.Count;
		int j = n - 1;
		for (int i = 0; i < n; i++)
		{
			if (r[i].Y > y != r[j].Y > y && x < (r[j].X - r[i].X) * (y - r[i].Y) / (r[j].Y - r[i].Y) + r[i].X)
			{
				inside = !inside;
			}
			j = i;
		}
		return inside;
	}

	public static double DistToSegment(Pt p, Pt a, Pt b)
	{
		double dx = b.X - a.X;
		double dy = b.Y - a.Y;
		double l2 = dx * dx + dy * dy;
		double t = (l2 == 0.0) ? 0.0 : ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2;
		t = Math.Max(0.0, Math.Min(1.0, t));
		double ex = a.X + t * dx - p.X;
		double ey = a.Y + t * dy - p.Y;
		return Math.Sqrt(ex * ex + ey * ey);
	}

	public static double DistToRing(Pt p, IList<Pt> ring)
	{
		double best = double.MaxValue;
		int n = ring.Count;
		for (int i = 0; i < n; i++)
		{
			best = Math.Min(best, DistToSegment(p, ring[i], ring[(i + 1) % n]));
		}
		return best;
	}

	/// <summary>True when segments ab and cd cross at a point interior to both.</summary>
	public static bool ProperCross(Pt a, Pt b, Pt c, Pt d)
	{
		double d1 = (b - a).Cross(c - a);
		double d2 = (b - a).Cross(d - a);
		double d3 = (d - c).Cross(a - c);
		double d4 = (d - c).Cross(b - c);
		return ((d1 > 0.0 && d2 < 0.0) || (d1 < 0.0 && d2 > 0.0)) && ((d3 > 0.0 && d4 < 0.0) || (d3 < 0.0 && d4 > 0.0));
	}

	/// <summary>True when no two edges of the ring cross and no two non-adjacent vertices coincide.</summary>
	public static bool IsSimple(IList<Pt> r)
	{
		int n = r.Count;
		if (n < 3)
		{
			return false;
		}
		for (int i = 0; i < n; i++)
		{
			Pt a = r[i];
			Pt b = r[(i + 1) % n];
			for (int j = i + 1; j < n; j++)
			{
				if (j == i || (j + 1) % n == i || (i + 1) % n == j)
				{
					continue;
				}
				Pt c = r[j];
				Pt d = r[(j + 1) % n];
				if (ProperCross(a, b, c, d))
				{
					return false;
				}
				if (a.Dist(c) < 1E-9 || a.Dist(d) < 1E-9 && (j + 1) % n != i)
				{
					return false;
				}
			}
		}
		return Math.Abs(SignedArea(r)) > 1E-9;
	}

	public static bool IsSimple(Polygon p)
	{
		if (!IsSimple(p.Outer))
		{
			return false;
		}
		foreach (Pt[] h in p.Holes)
		{
			if (!IsSimple(h))
			{
				return false;
			}
			foreach (Pt v in h)
			{
				if (!Contains(p.Outer, v.X, v.Y))
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>Douglas-Peucker for a closed ring (never returns fewer than three vertices unless the input has fewer).</summary>
	public static Pt[] Simplify(Pt[] ring, double tol)
	{
		ring = DropClosing(ring);
		int n = ring.Length;
		if (n <= 3 || tol <= 0.0)
		{
			return ring;
		}
		int i0 = 0;
		for (int i = 1; i < n; i++)
		{
			if (ring[i].X < ring[i0].X || ring[i].X == ring[i0].X && ring[i].Y < ring[i0].Y)
			{
				i0 = i;
			}
		}
		int i1 = i0;
		double far = -1.0;
		for (int i = 0; i < n; i++)
		{
			double d = ring[i].Dist(ring[i0]);
			if (d > far)
			{
				far = d;
				i1 = i;
			}
		}
		bool[] keep = new bool[n];
		keep[i0] = true;
		keep[i1] = true;
		SimplifyRange(ring, i0, i1, tol, keep);
		SimplifyRange(ring, i1, i0 + n, tol, keep);
		List<Pt> res = new List<Pt>();
		for (int i = 0; i < n; i++)
		{
			if (keep[i])
			{
				res.Add(ring[i]);
			}
		}
		return res.ToArray();
	}

	private static void SimplifyRange(Pt[] ring, int a, int b, double tol, bool[] keep)
	{
		int n = ring.Length;
		Stack<(int, int)> st = new Stack<(int, int)>();
		st.Push((a, b));
		while (st.Count > 0)
		{
			(int, int) pr = st.Pop();
			int s = pr.Item1;
			int e = pr.Item2;
			if (e - s < 2)
			{
				continue;
			}
			double best = -1.0;
			int bi = -1;
			Pt pa = ring[s % n];
			Pt pb = ring[e % n];
			for (int k = s + 1; k < e; k++)
			{
				double d = DistToSegment(ring[k % n], pa, pb);
				if (d > best)
				{
					best = d;
					bi = k;
				}
			}
			if (best > tol)
			{
				keep[bi % n] = true;
				st.Push((s, bi));
				st.Push((bi, e));
			}
		}
	}

	/// <summary>Removes consecutive duplicate vertices and vertices that are collinear within <paramref name="tol"/>.</summary>
	public static Pt[] RemoveCollinear(Pt[] ring, double tol)
	{
		List<Pt> r = new List<Pt>(DropClosing(ring));
		bool changed = true;
		while (changed && r.Count > 3)
		{
			changed = false;
			for (int i = 0; i < r.Count; i++)
			{
				Pt a = r[(i + r.Count - 1) % r.Count];
				Pt b = r[i];
				Pt c = r[(i + 1) % r.Count];
				if (a.Dist(b) < 1E-9 || DistToSegment(b, a, c) <= tol && (b - a).Dot(c - b) > 0.0)
				{
					r.RemoveAt(i);
					changed = true;
					break;
				}
			}
		}
		return r.ToArray();
	}

	public static Pt[] ConvexHull(IList<Pt> pts)
	{
		List<Pt> p = pts.OrderBy((Pt q) => q.X).ThenBy((Pt q) => q.Y).ToList();
		List<Pt> u = new List<Pt>();
		for (int i = 0; i < p.Count; i++)
		{
			if (i > 0 && p[i].X == p[i - 1].X && p[i].Y == p[i - 1].Y)
			{
				continue;
			}
			u.Add(p[i]);
		}
		if (u.Count < 3)
		{
			return u.ToArray();
		}
		List<Pt> h = new List<Pt>();
		foreach (Pt q in u)
		{
			while (h.Count >= 2 && (h[h.Count - 1] - h[h.Count - 2]).Cross(q - h[h.Count - 2]) <= 0.0)
			{
				h.RemoveAt(h.Count - 1);
			}
			h.Add(q);
		}
		int lower = h.Count + 1;
		for (int i = u.Count - 2; i >= 0; i--)
		{
			Pt q = u[i];
			while (h.Count >= lower && (h[h.Count - 1] - h[h.Count - 2]).Cross(q - h[h.Count - 2]) <= 0.0)
			{
				h.RemoveAt(h.Count - 1);
			}
			h.Add(q);
		}
		h.RemoveAt(h.Count - 1);
		return h.ToArray();
	}

	/// <summary>Minimum-area oriented bounding rectangle (rotating calipers over the hull edges).</summary>
	public static OrientedRect MinAreaRect(IList<Pt> pts)
	{
		Pt[] hull = ConvexHull(pts);
		OrientedRect best = default(OrientedRect);
		if (hull.Length == 0)
		{
			return best;
		}
		if (hull.Length < 3)
		{
			Pt a = hull[0];
			Pt b = hull[hull.Length - 1];
			double len = a.Dist(b);
			best.Center = new Pt((a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0);
			best.U = (len > 0.0) ? new Pt((b.X - a.X) / len, (b.Y - a.Y) / len) : new Pt(1.0, 0.0);
			best.Length = len;
			best.Width = 0.0;
			return best;
		}
		double bestArea = double.MaxValue;
		for (int i = 0; i < hull.Length; i++)
		{
			Pt e = hull[(i + 1) % hull.Length] - hull[i];
			double l = e.Length;
			if (l < 1E-12)
			{
				continue;
			}
			Pt u = new Pt(e.X / l, e.Y / l);
			Pt v = new Pt(-u.Y, u.X);
			double u0 = double.MaxValue;
			double u1 = double.MinValue;
			double v0 = double.MaxValue;
			double v1 = double.MinValue;
			foreach (Pt q in hull)
			{
				double pu = q.Dot(u);
				double pv = q.Dot(v);
				u0 = Math.Min(u0, pu);
				u1 = Math.Max(u1, pu);
				v0 = Math.Min(v0, pv);
				v1 = Math.Max(v1, pv);
			}
			double area = (u1 - u0) * (v1 - v0);
			if (area < bestArea - 1E-12)
			{
				bestArea = area;
				double lu = u1 - u0;
				double lv = v1 - v0;
				double cu = (u0 + u1) / 2.0;
				double cv = (v0 + v1) / 2.0;
				Pt center = new Pt(u.X * cu + v.X * cv, u.Y * cu + v.Y * cv);
				if (lu >= lv)
				{
					best.U = u;
					best.Length = lu;
					best.Width = lv;
				}
				else
				{
					best.U = v;
					best.Length = lv;
					best.Width = lu;
				}
				best.Center = center;
			}
		}
		// canonical direction: pointing into x>0 half plane (or y>0 when vertical)
		if (best.U.X < -1E-12 || Math.Abs(best.U.X) <= 1E-12 && best.U.Y < 0.0)
		{
			best.U = new Pt(-best.U.X, -best.U.Y);
		}
		return best;
	}

	// ---------------------------------------------------------------- triangulation

	/// <summary>Triangulates a polygon with holes (ear clipping with hole bridging). Triangles are counter-clockwise indices into <paramref name="verts"/>.</summary>
	public static void Triangulate(Polygon poly, out Pt[] verts, out int[] tris)
	{
		List<Pt> pts = new List<Pt>();
		List<int> outer = new List<int>();
		Pt[] o = Ccw(DropClosing(poly.Outer));
		foreach (Pt p in o)
		{
			outer.Add(pts.Count);
			pts.Add(p);
		}
		List<List<int>> holes = new List<List<int>>();
		foreach (Pt[] h0 in poly.Holes)
		{
			Pt[] h = Cw(DropClosing(h0));
			if (h.Length < 3)
			{
				continue;
			}
			List<int> hi = new List<int>();
			foreach (Pt p in h)
			{
				hi.Add(pts.Count);
				pts.Add(p);
			}
			holes.Add(hi);
		}
		List<int> merged = outer;
		List<List<int>> pending = holes.OrderByDescending((List<int> hh) => hh.Max((int ix) => pts[ix].X)).ToList();
		while (pending.Count > 0)
		{
			List<int> hole = pending[0];
			pending.RemoveAt(0);
			int hIdx = 0;
			for (int i = 1; i < hole.Count; i++)
			{
				if (pts[hole[i]].X > pts[hole[hIdx]].X)
				{
					hIdx = i;
				}
			}
			Pt hp = pts[hole[hIdx]];
			List<int> cand = Enumerable.Range(0, merged.Count).OrderBy((int ci) => pts[merged[ci]].Dist(hp)).ToList();
			int chosen = -1;
			foreach (int ci in cand)
			{
				Pt vp = pts[merged[ci]];
				if (BridgeOk(hp, vp, pts, merged, hole, pending))
				{
					chosen = ci;
					break;
				}
			}
			if (chosen < 0)
			{
				chosen = cand[0];
			}
			List<int> next = new List<int>();
			for (int i = 0; i <= chosen; i++)
			{
				next.Add(merged[i]);
			}
			for (int k = 0; k <= hole.Count; k++)
			{
				next.Add(hole[(hIdx + k) % hole.Count]);
			}
			next.Add(merged[chosen]);
			for (int i = chosen + 1; i < merged.Count; i++)
			{
				next.Add(merged[i]);
			}
			merged = next;
		}
		verts = pts.ToArray();
		tris = EarClip(pts, merged);
	}

	private static bool BridgeOk(Pt h, Pt v, List<Pt> pts, List<int> merged, List<int> hole, List<List<int>> pending)
	{
		if (h.Dist(v) < 1E-12)
		{
			return false;
		}
		int n = merged.Count;
		for (int i = 0; i < n; i++)
		{
			Pt a = pts[merged[i]];
			Pt b = pts[merged[(i + 1) % n]];
			if (ProperCross(h, v, a, b) || SegTouches(h, v, a, b))
			{
				return false;
			}
		}
		List<int>[] others = pending.Concat(new List<int>[1] { hole }).ToArray();
		foreach (List<int> r in others)
		{
			int m = r.Count;
			for (int i = 0; i < m; i++)
			{
				Pt a = pts[r[i]];
				Pt b = pts[r[(i + 1) % m]];
				if (ProperCross(h, v, a, b))
				{
					return false;
				}
				if (r == hole && (a.Dist(h) < 1E-12 || b.Dist(h) < 1E-12))
				{
					continue;
				}
				if (SegTouches(h, v, a, b))
				{
					return false;
				}
			}
		}
		Pt mid = new Pt((h.X + v.X) / 2.0, (h.Y + v.Y) / 2.0);
		List<Pt> ring = merged.Select((int ix) => pts[ix]).ToList();
		if (!Contains(ring, mid.X, mid.Y))
		{
			return false;
		}
		foreach (List<int> r in pending)
		{
			if (Contains(r.Select((int ix) => pts[ix]).ToList(), mid.X, mid.Y))
			{
				return false;
			}
		}
		if (Contains(hole.Select((int ix) => pts[ix]).ToList(), mid.X, mid.Y))
		{
			return false;
		}
		return true;
	}

	/// <summary>True when an endpoint of cd lies on the interior of ab or an endpoint of ab lies on the interior of cd (not at shared endpoints).</summary>
	private static bool SegTouches(Pt a, Pt b, Pt c, Pt d)
	{
		return PointOnSegInterior(c, a, b) || PointOnSegInterior(d, a, b) || PointOnSegInterior(a, c, d) || PointOnSegInterior(b, c, d);
	}

	private static bool PointOnSegInterior(Pt p, Pt a, Pt b)
	{
		if (p.Dist(a) < 1E-9 || p.Dist(b) < 1E-9)
		{
			return false;
		}
		return DistToSegment(p, a, b) < 1E-9;
	}

	private static int[] EarClip(List<Pt> pts, List<int> ring)
	{
		List<int> idx = new List<int>(ring);
		List<int> tris = new List<int>();
		int guard = 0;
		int limit = idx.Count * idx.Count + 16;
		while (idx.Count > 3 && guard++ < limit)
		{
			bool clipped = false;
			int n = idx.Count;
			for (int i = 0; i < n; i++)
			{
				int ia = idx[(i + n - 1) % n];
				int ib = idx[i];
				int ic = idx[(i + 1) % n];
				Pt a = pts[ia];
				Pt b = pts[ib];
				Pt c = pts[ic];
				double cr = (b - a).Cross(c - b);
				double scale = Math.Max(1E-12, (b - a).Length * (c - b).Length);
				if (ia == ic || a.Dist(b) < 1E-12 || b.Dist(c) < 1E-12 || Math.Abs(cr) <= 1E-12 * scale)
				{
					// degenerate corner: remove it without making a triangle
					if (Math.Abs(cr) <= 1E-12 * scale && (b - a).Dot(c - b) >= 0.0 && ia != ic && a.Dist(b) >= 1E-12 && b.Dist(c) >= 1E-12)
					{
						// collinear continuation: keep the vertex unless nothing else can be clipped
						continue;
					}
					idx.RemoveAt(i);
					clipped = true;
					break;
				}
				if (cr < 0.0)
				{
					continue;
				}
				bool ear = true;
				for (int j = 0; j < n; j++)
				{
					int ij = idx[j];
					if (ij == ia || ij == ib || ij == ic)
					{
						continue;
					}
					Pt p = pts[ij];
					if (p.Dist(a) < 1E-12 || p.Dist(b) < 1E-12 || p.Dist(c) < 1E-12)
					{
						continue;
					}
					if (InTriangle(p, a, b, c))
					{
						ear = false;
						break;
					}
				}
				if (!ear)
				{
					continue;
				}
				tris.Add(ia);
				tris.Add(ib);
				tris.Add(ic);
				idx.RemoveAt(i);
				clipped = true;
				break;
			}
			if (!clipped)
			{
				// relax: clip the convex corner with the smallest number of intruding vertices; else drop a collinear vertex
				int bestI = -1;
				int bestCount = int.MaxValue;
				for (int i = 0; i < n; i++)
				{
					Pt a = pts[idx[(i + n - 1) % n]];
					Pt b = pts[idx[i]];
					Pt c = pts[idx[(i + 1) % n]];
					double cr = (b - a).Cross(c - b);
					if (cr <= 0.0)
					{
						continue;
					}
					int cnt = 0;
					for (int j = 0; j < n; j++)
					{
						Pt p = pts[idx[j]];
						if (p.Dist(a) < 1E-12 || p.Dist(b) < 1E-12 || p.Dist(c) < 1E-12)
						{
							continue;
						}
						if (InTriangle(p, a, b, c))
						{
							cnt++;
						}
					}
					if (cnt < bestCount)
					{
						bestCount = cnt;
						bestI = i;
					}
				}
				if (bestI < 0)
				{
					for (int i = 0; i < n; i++)
					{
						Pt a = pts[idx[(i + n - 1) % n]];
						Pt b = pts[idx[i]];
						Pt c = pts[idx[(i + 1) % n]];
						if (Math.Abs((b - a).Cross(c - b)) <= 1E-9 * Math.Max(1.0, (b - a).Length * (c - b).Length))
						{
							idx.RemoveAt(i);
							clipped = true;
							break;
						}
					}
					if (!clipped)
					{
						break;
					}
				}
				else
				{
					tris.Add(idx[(bestI + n - 1) % n]);
					tris.Add(idx[bestI]);
					tris.Add(idx[(bestI + 1) % n]);
					idx.RemoveAt(bestI);
				}
			}
		}
		if (idx.Count == 3)
		{
			Pt a = pts[idx[0]];
			Pt b = pts[idx[1]];
			Pt c = pts[idx[2]];
			if (Math.Abs((b - a).Cross(c - a)) > 1E-12)
			{
				if ((b - a).Cross(c - a) > 0.0)
				{
					tris.Add(idx[0]);
					tris.Add(idx[1]);
					tris.Add(idx[2]);
				}
				else
				{
					tris.Add(idx[0]);
					tris.Add(idx[2]);
					tris.Add(idx[1]);
				}
			}
		}
		return tris.ToArray();
	}

	private static bool InTriangle(Pt p, Pt a, Pt b, Pt c)
	{
		double d1 = (b - a).Cross(p - a);
		double d2 = (c - b).Cross(p - b);
		double d3 = (a - c).Cross(p - c);
		bool neg = d1 < -1E-12 || d2 < -1E-12 || d3 < -1E-12;
		return !neg;
	}

	public static double TriangleArea(Pt a, Pt b, Pt c)
	{
		return Math.Abs((b - a).Cross(c - a)) / 2.0;
	}

	// ---------------------------------------------------------------- clipping

	/// <summary>
	/// Keeps the part of a convex or arbitrary vertex list where A*x + B*y + C >= 0 (Sutherland-Hodgman). Intersection points
	/// are computed from the canonically ordered end points, so two polygons that share an edge produce bit-identical vertices on it.
	/// </summary>
	public static List<Pt> ClipLinear(List<Pt> poly, double A, double B, double C, double eps)
	{
		int n = poly.Count;
		List<Pt> res = new List<Pt>(n + 2);
		if (n == 0)
		{
			return res;
		}
		double[] f = new double[n];
		for (int i = 0; i < n; i++)
		{
			f[i] = A * poly[i].X + B * poly[i].Y + C;
		}
		for (int i = 0; i < n; i++)
		{
			int j = (i + 1) % n;
			bool inI = f[i] >= -eps;
			if (inI)
			{
				res.Add(poly[i]);
			}
			bool strictIn = f[i] > eps && f[j] < -eps;
			bool strictOut = f[i] < -eps && f[j] > eps;
			if (strictIn || strictOut)
			{
				Pt p = poly[i];
				Pt q = poly[j];
				double fp = f[i];
				double fq = f[j];
				if (p.X > q.X || p.X == q.X && p.Y > q.Y)
				{
					Pt tp = p;
					p = q;
					q = tp;
					double tf = fp;
					fp = fq;
					fq = tf;
				}
				double t = fp / (fp - fq);
				res.Add(new Pt(p.X + t * (q.X - p.X), p.Y + t * (q.Y - p.Y)));
			}
		}
		return res;
	}

	/// <summary>Intersection area / union area of two polygons, estimated on a regular grid of the given step (metres).</summary>
	public static double RasterIou(Polygon a, Polygon b, double step)
	{
		a.Bounds(out double ax0, out double ay0, out double ax1, out double ay1);
		b.Bounds(out double bx0, out double by0, out double bx1, out double by1);
		double x0 = Math.Min(ax0, bx0);
		double y0 = Math.Min(ay0, by0);
		double x1 = Math.Max(ax1, bx1);
		double y1 = Math.Max(ay1, by1);
		long inter = 0L;
		long uni = 0L;
		for (double y = y0 + step / 2.0; y < y1; y += step)
		{
			for (double x = x0 + step / 2.0; x < x1; x += step)
			{
				bool ia = a.Contains(x, y);
				bool ib = b.Contains(x, y);
				if (ia && ib)
				{
					inter++;
				}
				if (ia || ib)
				{
					uni++;
				}
			}
		}
		return (uni == 0L) ? 0.0 : (double)inter / (double)uni;
	}

	/// <summary>Rotates a vector by an angle in radians.</summary>
	public static Pt Rotate(Pt p, double rad)
	{
		double c = Math.Cos(rad);
		double s = Math.Sin(rad);
		return new Pt(p.X * c - p.Y * s, p.X * s + p.Y * c);
	}

	/// <summary>Intersection of two infinite lines, each given by a point and a direction; false when parallel.</summary>
	public static bool LineIntersect(Pt p1, Pt d1, Pt p2, Pt d2, out Pt r)
	{
		double den = d1.Cross(d2);
		if (Math.Abs(den) < 1E-12)
		{
			r = p1;
			return false;
		}
		double t = (p2 - p1).Cross(d2) / den;
		r = new Pt(p1.X + t * d1.X, p1.Y + t * d1.Y);
		return true;
	}
}
