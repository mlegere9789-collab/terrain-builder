using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.City;

/// <summary>Turns a mask of grid cells into outline rings (outer counter-clockwise, holes clockwise).</summary>
public static class FootprintTracer
{
	/// <summary>
	/// Traces the boundary of the cells flagged in <paramref name="cells"/> (indices into a grid of width nx).
	/// Returns polygons with their holes, in the plan coordinates of <paramref name="spec"/>.
	/// Cells that touch only at a corner give separate polygons.
	/// </summary>
	public static List<Polygon> Trace(IEnumerable<int> cells, GridSpec spec)
	{
		HashSet<int> set = new HashSet<int>(cells);
		int nx = spec.Nx;
		int stride = nx + 1;
		// directed boundary edges with the cell on their left
		Dictionary<int, List<int>> outgoing = new Dictionary<int, List<int>>();
		List<(int sx, int sy, int ex, int ey)> edges = new List<(int, int, int, int)>();
		foreach (int ix in set)
		{
			int r = ix / nx;
			int c = ix - r * nx;
			if (!set.Contains(ix - nx) || r == 0)
			{
				AddEdge(edges, outgoing, stride, c, r, c + 1, r);
			}
			if (c + 1 >= nx || !set.Contains(ix + 1))
			{
				AddEdge(edges, outgoing, stride, c + 1, r, c + 1, r + 1);
			}
			if (r + 1 >= spec.Ny || !set.Contains(ix + nx))
			{
				AddEdge(edges, outgoing, stride, c + 1, r + 1, c, r + 1);
			}
			if (c == 0 || !set.Contains(ix - 1))
			{
				AddEdge(edges, outgoing, stride, c, r + 1, c, r);
			}
		}
		bool[] used = new bool[edges.Count];
		List<Pt[]> outers = new List<Pt[]>();
		List<Pt[]> holes = new List<Pt[]>();
		for (int e0 = 0; e0 < edges.Count; e0++)
		{
			if (used[e0])
			{
				continue;
			}
			List<Pt> ring = new List<Pt>();
			int e = e0;
			int guard = 0;
			while (!used[e] && guard++ < edges.Count + 2)
			{
				used[e] = true;
				(int sx, int sy, int ex, int ey) ed = edges[e];
				ring.Add(new Pt(spec.X0 + ed.sx * spec.Cell, spec.Y0 + ed.sy * spec.Cell));
				int key = ed.ey * stride + ed.ex;
				int next = -1;
				int bestRank = int.MaxValue;
				if (outgoing.TryGetValue(key, out List<int> outs))
				{
					int dx = ed.ex - ed.sx;
					int dy = ed.ey - ed.sy;
					foreach (int cand in outs)
					{
						if (used[cand])
						{
							continue;
						}
						(int sx, int sy, int ex, int ey) cd = edges[cand];
						int cx = cd.ex - cd.sx;
						int cy = cd.ey - cd.sy;
						int cross = dx * cy - dy * cx;
						int dot = dx * cx + dy * cy;
						int rank = cross > 0 ? 0 : (dot > 0 ? 1 : 2);
						if (rank < bestRank)
						{
							bestRank = rank;
							next = cand;
						}
					}
				}
				if (next < 0)
				{
					break;
				}
				e = next;
			}
			Pt[] pts = RemoveStraight(ring);
			if (pts.Length < 3)
			{
				continue;
			}
			if (Poly.SignedArea(pts) > 0.0)
			{
				outers.Add(pts);
			}
			else
			{
				holes.Add(pts);
			}
		}
		List<Polygon> res = new List<Polygon>();
		foreach (Pt[] o in outers.OrderByDescending((Pt[] r) => Poly.SignedArea(r)))
		{
			res.Add(new Polygon { Outer = o });
		}
		foreach (Pt[] h in holes)
		{
			Polygon owner = null;
			double ownerArea = double.MaxValue;
			foreach (Polygon p in res)
			{
				double a = Poly.SignedArea(p.Outer);
				if (a < ownerArea && Poly.Contains(p.Outer, h[0].X, h[0].Y) && InsideRing(p.Outer, h))
				{
					owner = p;
					ownerArea = a;
				}
			}
			if (owner != null)
			{
				owner.Holes.Add(h);
			}
		}
		return res;
	}

	private static bool InsideRing(Pt[] outer, Pt[] hole)
	{
		foreach (Pt p in hole)
		{
			if (!Poly.Contains(outer, p.X + 1E-7, p.Y + 1E-7) && !Poly.Contains(outer, p.X - 1E-7, p.Y - 1E-7) && Poly.DistToRing(p, outer) > 1E-9)
			{
				return false;
			}
		}
		return true;
	}

	private static void AddEdge(List<(int, int, int, int)> edges, Dictionary<int, List<int>> outgoing, int stride, int sx, int sy, int ex, int ey)
	{
		int id = edges.Count;
		edges.Add((sx, sy, ex, ey));
		int key = sy * stride + sx;
		if (!outgoing.TryGetValue(key, out List<int> l))
		{
			l = new List<int>(2);
			outgoing[key] = l;
		}
		l.Add(id);
	}

	/// <summary>Removes vertices that lie on a straight line between their neighbours.</summary>
	public static Pt[] RemoveStraight(List<Pt> ring)
	{
		List<Pt> r = new List<Pt>();
		int n = ring.Count;
		for (int i = 0; i < n; i++)
		{
			Pt a = ring[(i + n - 1) % n];
			Pt b = ring[i];
			Pt c = ring[(i + 1) % n];
			double cross = (b - a).Cross(c - b);
			if (Math.Abs(cross) > 1E-9)
			{
				r.Add(b);
			}
		}
		return r.ToArray();
	}
}

/// <summary>Straightens outlines: nearly parallel and nearly square edges are made exactly so, small jogs are removed.</summary>
public static class FootprintRegularizer
{
	/// <summary>
	/// The dominant wall direction (degrees, 0 to 90) of an object from its points: the rotation at which the bounding rectangle
	/// of the points is smallest (the walls of a rectilinear building then run along the rectangle's sides).
	/// </summary>
	public static double DominantAngle(CityCloud c, IList<int> pts)
	{
		List<Pt> sample = new List<Pt>();
		int step = Math.Max(1, pts.Count / 4000);
		for (int i = 0; i < pts.Count; i += step)
		{
			sample.Add(new Pt(c.X[pts[i]], c.Y[pts[i]]));
		}
		return DominantAngle(sample);
	}

	public static double DominantAngle(IList<Pt> points)
	{
		Pt[] hull = Poly.ConvexHull(points);
		if (hull.Length < 3)
		{
			return 0.0;
		}
		OrientedRect rect = Poly.MinAreaRect(hull);
		double a0 = rect.AngleDeg;
		double best = a0;
		double bestArea = double.MaxValue;
		for (double da = -6.0; da <= 6.0; da += 0.25)
		{
			double a = (a0 + da) * Math.PI / 180.0;
			double ca = Math.Cos(a);
			double sa = Math.Sin(a);
			double u0 = double.MaxValue;
			double u1 = double.MinValue;
			double v0 = double.MaxValue;
			double v1 = double.MinValue;
			foreach (Pt p in hull)
			{
				double u = p.X * ca + p.Y * sa;
				double v = -p.X * sa + p.Y * ca;
				u0 = Math.Min(u0, u);
				u1 = Math.Max(u1, u);
				v0 = Math.Min(v0, v);
				v1 = Math.Max(v1, v);
			}
			double area = (u1 - u0) * (v1 - v0);
			if (area < bestArea - 1E-9)
			{
				bestArea = area;
				best = a0 + da;
			}
		}
		return ((best % 90.0) + 90.0) % 90.0;
	}

	public const double SimplifyFactor = 1.0;

	/// <summary>The bounding rectangle of a ring at the given direction when the ring fills at least 90 % of it; otherwise null.</summary>
	public static Pt[] RectangleFromRing(Pt[] ring, double alphaDeg)
	{
		double a = alphaDeg * Math.PI / 180.0;
		double ca = Math.Cos(a);
		double sa = Math.Sin(a);
		double u0 = double.MaxValue;
		double u1 = double.MinValue;
		double v0 = double.MaxValue;
		double v1 = double.MinValue;
		foreach (Pt p in ring)
		{
			double u = p.X * ca + p.Y * sa;
			double v = -p.X * sa + p.Y * ca;
			u0 = Math.Min(u0, u);
			u1 = Math.Max(u1, u);
			v0 = Math.Min(v0, v);
			v1 = Math.Max(v1, v);
		}
		double area = (u1 - u0) * (v1 - v0);
		if (area <= 1E-9 || Math.Abs(Poly.SignedArea(ring)) / area < 0.88)
		{
			return null;
		}
		Func<double, double, Pt> back = (double u, double v) => new Pt(u * ca - v * sa, u * sa + v * ca);
		return new Pt[4] { back(u0, v0), back(u1, v0), back(u1, v1), back(u0, v1) };
	}

	/// <summary>
	/// When the points fill the best-fitting rectangle (at least 90 % of its area is covered by the cells), the outline is that rectangle,
	/// taken from the points themselves (their rotated bounding box at the wall direction, trimmed of stray points).
	/// </summary>
	public static Pt[] RectangleFromPoints(CityCloud c, IList<int> pts, double alphaDeg, double cellArea, double cell)
	{
		double a = alphaDeg * Math.PI / 180.0;
		double ca = Math.Cos(a);
		double sa = Math.Sin(a);
		List<double> us = new List<double>(pts.Count);
		List<double> vs = new List<double>(pts.Count);
		foreach (int i in pts)
		{
			us.Add(c.X[i] * ca + c.Y[i] * sa);
			vs.Add(-c.X[i] * sa + c.Y[i] * ca);
		}
		double u0 = CityMath.Percentile(us, 0.002);
		double u1 = CityMath.Percentile(us, 0.998);
		double v0 = CityMath.Percentile(vs, 0.002);
		double v1 = CityMath.Percentile(vs, 0.998);
		double area = (u1 - u0) * (v1 - v0);
		if (area <= 1E-6 || cellArea > 0.0 && (cellArea / area < 0.9 || cellArea / area > 1.8))
		{
			return null;
		}
		// QC-8 M8: the traced cells reach about half a cell beyond the true edge, so a U or an L with a wide notch can still fill 90 % of its rectangle as cells. The points tell better: in blocks of two cells
		// (at least 1.5 m) a rectangle has a return in nearly every block, a U with an 8 m notch in about 80 %.
		if (cellArea > 0.0 && OccupiedShare(us, vs, u0, u1, v0, v1, Math.Max(2.0 * cell, 1.5)) < 0.93)
		{
			return null;
		}
		Func<double, double, Pt> back = (double u, double v) => new Pt(u * ca - v * sa, u * sa + v * ca);
		return new Pt[4] { back(u0, v0), back(u1, v0), back(u1, v1), back(u0, v1) };
	}

	/// <summary>The share of the blocks of a rectangle (blocks of <paramref name="block"/> metres) that hold at least one point.</summary>
	internal static double OccupiedShare(IList<double> us, IList<double> vs, double u0, double u1, double v0, double v1, double block)
	{
		int nu = Math.Max(1, (int)Math.Round((u1 - u0) / block));
		int nv = Math.Max(1, (int)Math.Round((v1 - v0) / block));
		bool[] seen = new bool[nu * nv];
		int occupied = 0;
		for (int i = 0; i < us.Count; i++)
		{
			int iu = (int)Math.Floor((us[i] - u0) / (u1 - u0) * nu), iv = (int)Math.Floor((vs[i] - v0) / (v1 - v0) * nv);
			if (iu < 0 || iu >= nu || iv < 0 || iv >= nv)
			{
				continue;
			}
			int k = iv * nu + iu;
			if (!seen[k])
			{
				seen[k] = true;
				occupied++;
			}
		}
		return occupied / (double)(nu * nv);
	}

	/// <summary>The share of the area of a convex hull of uniformly scattered points that the hull misses is about <c>3.35 / n^(2/3)</c> (n = number of points; measured by simulation on discs and ellipses from 100 to 12,000 points, constant within 3 %).</summary>
	internal const double HullMissingConstant = 3.35;

	/// <summary>
	/// The plan of a round building (silo, round tower, gazebo, oval hall) from its points (QC-8 M8: a 4 m radius disc became a 4-corner box with 13 % too much area).
	/// The plan is round when the convex hull of the points fills at most 90 % of its smallest bounding rectangle (a rectangle fills 100 %, a disc or an ellipse 78.5 %, a regular hexagon 83 %)
	/// and the traced cells fill the hull (a T, an L or a U leave gaps and are rectilinear). The outline is the hull, enlarged by the share that a hull of this many scattered points misses,
	/// resampled to between 16 and 48 corners and scaled so that its area is exactly that corrected area. Null when the plan is not round.
	/// </summary>
	public static Pt[] RoundFromPoints(CityCloud c, IList<int> pts, double cellArea)
	{
		if (pts.Count < 40)
		{
			return null;
		}
		int step = Math.Max(1, pts.Count / 30000);
		List<Pt> xy = new List<Pt>(pts.Count / step + 1);
		for (int i = 0; i < pts.Count; i += step)
		{
			xy.Add(new Pt(c.X[pts[i]], c.Y[pts[i]]));
		}
		Pt[] hull = Poly.ConvexHull(xy);
		if (hull.Length < 8)
		{
			return null;
		}
		hull = Poly.Ccw(hull);
		double hullArea = Math.Abs(Poly.SignedArea(hull));
		OrientedRect rect = Poly.MinAreaRect(hull);
		double rectArea = rect.Length * rect.Width;
		if (hullArea < 1E-6 || rectArea < 1E-6 || hullArea / rectArea > 0.90 || cellArea > 0.0 && cellArea / hullArea < 0.88)
		{
			return null;
		}
		// a curved outline is well resolved by the hull of its points: many short edges (an L, a T or a U has a few long ones, and a hexagon or octagon too few corners to be told from a chamfered box)
		double hullPerimeter = Poly.Perimeter(hull);
		double longest = 0.0;
		for (int i = 0; i < hull.Length; i++)
		{
			longest = Math.Max(longest, hull[i].Dist(hull[(i + 1) % hull.Length]));
		}
		if (hull.Length < 12 || longest > 0.2 * hullPerimeter)
		{
			return null;
		}
		double n = xy.Count * (double)step;
		double target = hullArea / Math.Max(0.75, 1.0 - HullMissingConstant * Math.Pow(n, -2.0 / 3.0));
		double perimeter = Poly.Perimeter(hull);
		int m = Math.Max(16, Math.Min(48, (int)Math.Round(perimeter / 1.0)));
		Pt[] ring = new Pt[m];
		int seg = 0;
		double acc = 0.0;
		double segLen = (hull[1 % hull.Length] - hull[0]).Length;
		for (int k = 0; k < m; k++)
		{
			double want = perimeter * k / m;
			while (acc + segLen < want && seg < hull.Length - 1)
			{
				acc += segLen;
				seg++;
				segLen = (hull[(seg + 1) % hull.Length] - hull[seg]).Length;
			}
			double t = segLen > 1E-12 ? (want - acc) / segLen : 0.0;
			Pt a = hull[seg], b = hull[(seg + 1) % hull.Length];
			ring[k] = new Pt(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
		}
		double ringArea = Math.Abs(Poly.SignedArea(ring));
		if (ringArea < 1E-9)
		{
			return null;
		}
		Pt centre = Poly.Centroid(ring);
		double scale = Math.Sqrt(target / ringArea);
		for (int k = 0; k < m; k++)
		{
			ring[k] = new Pt(centre.X + (ring[k].X - centre.X) * scale, centre.Y + (ring[k].Y - centre.Y) * scale);
		}
		return Poly.Ccw(ring);
	}

	public static Pt[] Regularize(Pt[] ring, double cell, double squareAngleDeg, double dominantDeg, bool regularize)
	{
		Pt[] s = Poly.RemoveCollinear(Poly.Simplify(ring, SimplifyFactor * cell), 0.05 * cell);
		if (!regularize || squareAngleDeg <= 0.0 || s.Length < 4)
		{
			return s;
		}
		Pt[] r = Axis(s, cell, squareAngleDeg, dominantDeg);
		if (r == null || r.Length < 3 || !Poly.IsSimple(r))
		{
			return s;
		}
		double a0 = Math.Abs(Poly.SignedArea(s));
		double a1 = Math.Abs(Poly.SignedArea(r));
		if (a0 < 1E-9 || a1 / a0 < 0.8 || a1 / a0 > 1.25)
		{
			return s;
		}
		return r;
	}

	private sealed class Seg
	{
		public bool Axis;

		public int K;

		public double Offset;

		public double Len;

		public Pt A;

		public Pt B;
	}

	internal static Pt[] Axis(Pt[] s, double cell, double tolDeg, double alphaDeg)
	{
		int n = s.Length;
		double alpha = alphaDeg * Math.PI / 180.0;
		Pt[] dir = new Pt[2]
		{
			new Pt(Math.Cos(alpha), Math.Sin(alpha)),
			new Pt(-Math.Sin(alpha), Math.Cos(alpha))
		};
		List<Seg> segs = new List<Seg>();
		for (int i = 0; i < n; i++)
		{
			Pt a = s[i];
			Pt b = s[(i + 1) % n];
			Pt d = b - a;
			double len = d.Length;
			if (len < 1E-12)
			{
				continue;
			}
			double th = Math.Atan2(d.Y, d.X) * 180.0 / Math.PI;
			double rel = th - alphaDeg;
			double k = Math.Round(rel / 90.0);
			double dev = rel - k * 90.0;
			int kk = (int)(((long)k % 2 + 2) % 2);
			Seg sg = new Seg
			{
				A = a,
				B = b,
				Len = len
			};
			if (Math.Abs(dev) <= tolDeg)
			{
				sg.Axis = true;
				sg.K = kk;
				Pt nrm = new Pt(-dir[kk].Y, dir[kk].X);
				Pt mid = new Pt((a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0);
				sg.Offset = nrm.Dot(mid);
			}
			segs.Add(sg);
		}
		// merge consecutive axis edges of the same direction
		bool changed = true;
		while (changed && segs.Count > 3)
		{
			changed = false;
			for (int i = 0; i < segs.Count; i++)
			{
				int j = (i + 1) % segs.Count;
				if (segs[i].Axis && segs[j].Axis && segs[i].K == segs[j].K && Math.Abs(segs[i].Offset - segs[j].Offset) <= 1.25 * cell)
				{
					segs[i].Offset = (segs[i].Offset * segs[i].Len + segs[j].Offset * segs[j].Len) / (segs[i].Len + segs[j].Len);
					segs[i].Len += segs[j].Len;
					segs[i].B = segs[j].B;
					segs.RemoveAt(j);
					changed = true;
					break;
				}
			}
		}
		// jogs: a short perpendicular run between two parallel runs of nearly equal offset disappears
		changed = true;
		while (changed && segs.Count > 4)
		{
			changed = false;
			for (int i = 0; i < segs.Count; i++)
			{
				int p = (i + segs.Count - 1) % segs.Count;
				int q = (i + 1) % segs.Count;
				if (segs[i].Len <= 1.6 * cell && segs[p].Axis && segs[q].Axis && segs[p].K == segs[q].K && Math.Abs(segs[p].Offset - segs[q].Offset) <= 1.25 * cell)
				{
					segs[p].Offset = (segs[p].Offset * segs[p].Len + segs[q].Offset * segs[q].Len) / (segs[p].Len + segs[q].Len);
					segs[p].Len += segs[q].Len;
					segs[p].B = segs[q].B;
					foreach (int idx in new int[2] { i, q }.OrderByDescending((int v) => v))
					{
						segs.RemoveAt(idx);
					}
					changed = true;
					break;
				}
			}
		}
		// short edges (staircase corners, bays too small for the grid) are replaced by the corner of their neighbours
		changed = true;
		while (changed && segs.Count > 4)
		{
			changed = false;
			int shortest = -1;
			double shortLen = 4.0 * cell;
			for (int i = 0; i < segs.Count; i++)
			{
				if (segs[i].Len < shortLen)
				{
					int p0 = (i + segs.Count - 1) % segs.Count;
					int q0 = (i + 1) % segs.Count;
					bool parallel = segs[p0].Axis && segs[q0].Axis && segs[p0].K == segs[q0].K;
					if (!parallel)
					{
						shortest = i;
						shortLen = segs[i].Len;
					}
				}
			}
			if (shortest >= 0)
			{
				int p = (shortest + segs.Count - 1) % segs.Count;
				int q = (shortest + 1) % segs.Count;
				Line(segs[p], dir, out Pt lp, out Pt dp);
				Line(segs[q], dir, out Pt lq, out Pt dq);
				if (Poly.LineIntersect(lp, dp, lq, dq, out Pt x) && x.Dist(segs[shortest].A) <= 4.0 * cell && x.Dist(segs[shortest].B) <= 4.0 * cell)
				{
					segs[p].B = x;
					segs[q].A = x;
					segs.RemoveAt(shortest);
					changed = true;
				}
				else
				{
					segs[shortest].Len = double.MaxValue / 4.0;
					changed = true;
				}
			}
		}
		for (int i = 0; i < segs.Count; i++)
		{
			if (segs[i].Len > 1E300)
			{
				segs[i].Len = segs[i].A.Dist(segs[i].B);
			}
		}
		int m = segs.Count;
		if (m < 3)
		{
			return null;
		}
		Pt[] res = new Pt[m];
		for (int i = 0; i < m; i++)
		{
			Seg a = segs[i];
			Seg b = segs[(i + 1) % m];
			Pt la;
			Pt da;
			Pt lb;
			Pt db;
			Line(a, dir, out la, out da);
			Line(b, dir, out lb, out db);
			Pt original = a.B;
			if (Poly.LineIntersect(la, da, lb, db, out Pt x) && x.Dist(original) <= 2.5 * cell + 0.5)
			{
				res[i] = x;
			}
			else
			{
				res[i] = original;
			}
		}
		return Poly.RemoveCollinear(res, 1E-9);
	}

	private static void Line(Seg g, Pt[] dir, out Pt p, out Pt d)
	{
		if (g.Axis)
		{
			Pt nrm = new Pt(-dir[g.K].Y, dir[g.K].X);
			p = new Pt(nrm.X * g.Offset, nrm.Y * g.Offset);
			d = dir[g.K];
		}
		else
		{
			p = g.A;
			Pt v = g.B - g.A;
			double l = v.Length;
			d = new Pt(v.X / l, v.Y / l);
		}
	}

	/// <summary>
	/// Moves each edge of the polygon to where the points of the object actually end: the outermost points near the edge
	/// (99.5th percentile), so the outline is not biased by the width of a grid cell.
	/// </summary>
	public static Polygon SnapToPoints(Polygon poly, CityCloud c, IList<int> pts, double cell)
	{
		Polygon res = new Polygon();
		res.Outer = SnapRing(poly.Outer, c, pts, cell);
		foreach (Pt[] h in poly.Holes)
		{
			res.Holes.Add(SnapRing(h, c, pts, cell));
		}
		if (!Poly.IsSimple(res.Outer) || res.Outer.Length < 3)
		{
			return poly;
		}
		double a0 = poly.Area;
		double a1 = res.Area;
		if (a0 <= 0.0 || a1 / a0 < 0.7 || a1 / a0 > 1.3)
		{
			return poly;
		}
		return res;
	}

	private static Pt[] SnapRing(Pt[] ring, CityCloud c, IList<int> pts, double cell)
	{
		int n = ring.Length;
		if (n < 3)
		{
			return ring;
		}
		double[] shift = new double[n];
		Pt[] dirs = new Pt[n];
		Pt[] nrms = new Pt[n];
		double x0;
		double y0;
		double x1;
		double y1;
		Poly.Bounds(ring, out x0, out y0, out x1, out y1);
		double band = 1.2 * cell + 0.3;
		List<int> near = new List<int>();
		foreach (int i in pts)
		{
			if (c.X[i] >= x0 - band && c.X[i] <= x1 + band && c.Y[i] >= y0 - band && c.Y[i] <= y1 + band)
			{
				near.Add(i);
			}
		}
		for (int e = 0; e < n; e++)
		{
			Pt p = ring[e];
			Pt q = ring[(e + 1) % n];
			Pt d = q - p;
			double len = d.Length;
			if (len < 1E-9)
			{
				continue;
			}
			Pt u = new Pt(d.X / len, d.Y / len);
			Pt nrm = new Pt(u.Y, -u.X);
			dirs[e] = u;
			nrms[e] = nrm;
			if (len < 1.0)
			{
				continue;
			}
			double margin = Math.Min(0.25 * len, 1.0);
			List<double> dn = new List<double>();
			foreach (int i in near)
			{
				double px = c.X[i] - p.X;
				double py = c.Y[i] - p.Y;
				double s = px * u.X + py * u.Y;
				if (s < margin || s > len - margin)
				{
					continue;
				}
				double t = px * nrm.X + py * nrm.Y;
				if (t < -band || t > band * 0.8)
				{
					continue;
				}
				dn.Add(t);
			}
			if (dn.Count < 12)
			{
				continue;
			}
			double edgeAt = CityMath.Percentile(dn, 0.995);
			if (Math.Abs(edgeAt) <= band)
			{
				shift[e] = edgeAt;
			}
		}
		Pt[] res = new Pt[n];
		for (int i = 0; i < n; i++)
		{
			int prev = (i + n - 1) % n;
			// vertex i joins edge prev (ends at i) and edge i (starts at i)
			Pt pa = new Pt(ring[prev].X + nrms[prev].X * shift[prev], ring[prev].Y + nrms[prev].Y * shift[prev]);
			Pt pb = new Pt(ring[i].X + nrms[i].X * shift[i], ring[i].Y + nrms[i].Y * shift[i]);
			if (Poly.LineIntersect(pa, dirs[prev], pb, dirs[i], out Pt x) && x.Dist(ring[i]) <= 3.0 * cell + 0.6)
			{
				res[i] = x;
			}
			else
			{
				double sh = (shift[prev] + shift[i]) / 2.0;
				Pt nn = new Pt(nrms[prev].X + nrms[i].X, nrms[prev].Y + nrms[i].Y);
				double l = nn.Length;
				res[i] = l > 1E-9 ? new Pt(ring[i].X + nn.X / l * sh, ring[i].Y + nn.Y / l * sh) : ring[i];
			}
		}
		return res;
	}
}
