using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.City;

/// <summary>What a triangle of a city mesh is part of.</summary>
public static class Sem
{
	public const byte Roof = 0;

	public const byte Wall = 1;

	public const byte Floor = 2;

	public static string Name(byte s)
	{
		switch (s)
		{
		case Roof:
			return "RoofSurface";
		case Wall:
			return "WallSurface";
		default:
			return "GroundSurface";
		}
	}
}

/// <summary>An indexed triangle mesh of one city object, with a surface type and a planar face id per triangle.</summary>
public sealed class CityMesh
{
	public const double WeldTol = 1E-3;

	public List<double> Pos { get; } = new List<double>();

	public List<int> Tri { get; } = new List<int>();

	/// <summary>Per triangle: <see cref="Sem"/> value.</summary>
	public List<byte> Surface { get; } = new List<byte>();

	/// <summary>Per triangle: id of the planar face it belongs to (triangles of one face are coplanar and joined).</summary>
	public List<int> Face { get; } = new List<int>();

	private readonly Dictionary<(long, long, long), int> _weld = new Dictionary<(long, long, long), int>();

	public int VertexCount => Pos.Count / 3;

	public int TriangleCount => Tri.Count / 3;

	public int AddVertex(double x, double y, double z)
	{
		long kx = (long)Math.Round(x / WeldTol);
		long ky = (long)Math.Round(y / WeldTol);
		long kz = (long)Math.Round(z / WeldTol);
		if (_weld.TryGetValue((kx, ky, kz), out int found))
		{
			return found;
		}
		for (int dx = -1; dx <= 1; dx++)
		{
			for (int dy = -1; dy <= 1; dy++)
			{
				for (int dz = -1; dz <= 1; dz++)
				{
					if (dx == 0 && dy == 0 && dz == 0)
					{
						continue;
					}
					if (_weld.TryGetValue((kx + dx, ky + dy, kz + dz), out int n))
					{
						int o = n * 3;
						if (Math.Abs(Pos[o] - x) <= WeldTol && Math.Abs(Pos[o + 1] - y) <= WeldTol && Math.Abs(Pos[o + 2] - z) <= WeldTol)
						{
							_weld[(kx, ky, kz)] = n;
							return n;
						}
					}
				}
			}
		}
		int id = Pos.Count / 3;
		Pos.Add(x);
		Pos.Add(y);
		Pos.Add(z);
		_weld[(kx, ky, kz)] = id;
		return id;
	}

	public void AddTriangle(int a, int b, int c, byte surface, int face)
	{
		if (a == b || b == c || a == c)
		{
			return;
		}
		Tri.Add(a);
		Tri.Add(b);
		Tri.Add(c);
		Surface.Add(surface);
		Face.Add(face);
	}

	public P3 Vertex(int i)
	{
		return new P3(Pos[i * 3], Pos[i * 3 + 1], Pos[i * 3 + 2]);
	}

	public void Bounds(out P3 min, out P3 max)
	{
		min = new P3(double.MaxValue, double.MaxValue, double.MaxValue);
		max = new P3(double.MinValue, double.MinValue, double.MinValue);
		for (int i = 0; i < VertexCount; i++)
		{
			P3 v = Vertex(i);
			min = new P3(Math.Min(min.X, v.X), Math.Min(min.Y, v.Y), Math.Min(min.Z, v.Z));
			max = new P3(Math.Max(max.X, v.X), Math.Max(max.Y, v.Y), Math.Max(max.Z, v.Z));
		}
		if (VertexCount == 0)
		{
			min = new P3(0.0, 0.0, 0.0);
			max = new P3(0.0, 0.0, 0.0);
		}
	}

	/// <summary>Enclosed volume (positive when the triangles face outwards).</summary>
	public double Volume()
	{
		double v = 0.0;
		for (int t = 0; t < TriangleCount; t++)
		{
			P3 a = Vertex(Tri[t * 3]);
			P3 b = Vertex(Tri[t * 3 + 1]);
			P3 c = Vertex(Tri[t * 3 + 2]);
			v += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6.0;
		}
		return v;
	}

	/// <summary>Surface area of the triangles of one surface type (all types when null).</summary>
	public double Area(byte? surface = null)
	{
		double s = 0.0;
		for (int t = 0; t < TriangleCount; t++)
		{
			if (surface.HasValue && Surface[t] != surface.Value)
			{
				continue;
			}
			P3 a = Vertex(Tri[t * 3]);
			P3 b = Vertex(Tri[t * 3 + 1]);
			P3 c = Vertex(Tri[t * 3 + 2]);
			s += P3.Cross(b - a, c - a).Length / 2.0;
		}
		return s;
	}

	/// <summary>True when every edge is used by exactly two triangles in opposite directions (a closed, consistently oriented surface).</summary>
	public bool IsClosedManifold(out string why)
	{
		Dictionary<(int, int), int> directed = new Dictionary<(int, int), int>();
		for (int t = 0; t < TriangleCount; t++)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = Tri[t * 3 + k];
				int b = Tri[t * 3 + (k + 1) % 3];
				if (directed.TryGetValue((a, b), out int n))
				{
					directed[(a, b)] = n + 1;
				}
				else
				{
					directed[(a, b)] = 1;
				}
			}
		}
		foreach (KeyValuePair<(int, int), int> kv in directed)
		{
			if (kv.Value != 1)
			{
				why = "edge " + kv.Key.Item1.ToString(CultureInfo.InvariantCulture) + "-" + kv.Key.Item2.ToString(CultureInfo.InvariantCulture) + " is used " + kv.Value.ToString(CultureInfo.InvariantCulture) + " times in the same direction";
				return false;
			}
			if (!directed.ContainsKey((kv.Key.Item2, kv.Key.Item1)))
			{
				why = "edge " + kv.Key.Item1.ToString(CultureInfo.InvariantCulture) + "-" + kv.Key.Item2.ToString(CultureInfo.InvariantCulture) + " has no neighbour";
				return false;
			}
		}
		why = "";
		return TriangleCount > 0;
	}

	/// <summary>Euler characteristic V - E + F (2 for a closed surface of genus 0).</summary>
	public int EulerCharacteristic()
	{
		HashSet<(int, int)> edges = new HashSet<(int, int)>();
		HashSet<int> used = new HashSet<int>();
		for (int t = 0; t < TriangleCount; t++)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = Tri[t * 3 + k];
				int b = Tri[t * 3 + (k + 1) % 3];
				used.Add(a);
				edges.Add((Math.Min(a, b), Math.Max(a, b)));
			}
		}
		return used.Count - edges.Count + TriangleCount;
	}

	/// <summary>Appends another mesh (vertices are welded in).</summary>
	public void Append(CityMesh o, int faceOffset = 0)
	{
		int[] map = new int[o.VertexCount];
		for (int i = 0; i < o.VertexCount; i++)
		{
			map[i] = AddVertex(o.Pos[i * 3], o.Pos[i * 3 + 1], o.Pos[i * 3 + 2]);
		}
		for (int t = 0; t < o.TriangleCount; t++)
		{
			AddTriangle(map[o.Tri[t * 3]], map[o.Tri[t * 3 + 1]], map[o.Tri[t * 3 + 2]], o.Surface[t], o.Face[t] + faceOffset);
		}
	}
}

/// <summary>Builds the closed solid of a city object: floor, walls up to the roof, and the roof from its planes.</summary>
public static class RoofMesher
{
	/// <summary>Face ids: roof planes start at 0, walls at 1000, the floor is 5000.</summary>
	public const int WallFaceBase = 1000;

	public const int FloorFace = 5000;

	/// <summary>The height of the highest roof point over the outline.</summary>
	public static double MaxRoofZ(Polygon fp, RoofSpec roof)
	{
		CityMesh m = new CityMesh();
		AddRoof(fp, roof, m);
		double z = double.MinValue;
		for (int i = 0; i < m.VertexCount; i++)
		{
			z = Math.Max(z, m.Pos[i * 3 + 2]);
		}
		return z == double.MinValue ? 0.0 : z;
	}

	/// <summary>Builds the full closed solid of an object.</summary>
	public static CityMesh BuildSolid(CityObject o)
	{
		CityMesh m = new CityMesh();
		Polygon fp = o.Footprint;
		if (fp.Outer.Length < 3)
		{
			return m;
		}
		HashSet<int> roofVerts = AddRoof(fp, o.Roof, m);
		List<(int a, int b)> boundary = RoofBoundary(m);
		// floor
		Poly.Triangulate(fp, out Pt[] fv, out int[] ft);
		for (int i = 0; i < ft.Length; i += 3)
		{
			int a = m.AddVertex(fv[ft[i]].X, fv[ft[i]].Y, o.BaseZ);
			int b = m.AddVertex(fv[ft[i + 1]].X, fv[ft[i + 1]].Y, o.BaseZ);
			int c = m.AddVertex(fv[ft[i + 2]].X, fv[ft[i + 2]].Y, o.BaseZ);
			m.AddTriangle(a, c, b, Sem.Floor, FloorFace);
		}
		// walls
		int faceId = WallFaceBase;
		foreach (Pt[] ring in fp.Rings())
		{
			for (int e = 0; e < ring.Length; e++)
			{
				Pt p = ring[e];
				Pt q = ring[(e + 1) % ring.Length];
				AddWall(m, p, q, o.BaseZ, o.Roof, boundary, faceId++);
			}
		}
		return m;
	}

	/// <summary>Adds only the roof triangles of an outline; returns the roof vertex indices.</summary>
	public static HashSet<int> AddRoof(Polygon fp, RoofSpec roof, CityMesh m)
	{
		HashSet<int> verts = new HashSet<int>();
		List<Plane3> planes = Distinct(roof.Planes);
		Poly.Triangulate(fp, out Pt[] v, out int[] t);
		for (int i = 0; i < t.Length; i += 3)
		{
			Pt a = v[t[i]];
			Pt b = v[t[i + 1]];
			Pt c = v[t[i + 2]];
			if (planes.Count <= 1)
			{
				Plane3 pl = planes.Count == 1 ? planes[0] : new Plane3(0.0, 0.0, 0.0);
				int ia = m.AddVertex(a.X, a.Y, pl.ZAt(a.X, a.Y));
				int ib = m.AddVertex(b.X, b.Y, pl.ZAt(b.X, b.Y));
				int ic = m.AddVertex(c.X, c.Y, pl.ZAt(c.X, c.Y));
				m.AddTriangle(ia, ib, ic, Sem.Roof, 0);
				verts.Add(ia);
				verts.Add(ib);
				verts.Add(ic);
				continue;
			}
			for (int k = 0; k < planes.Count; k++)
			{
				List<Pt> poly = new List<Pt> { a, b, c };
				for (int j = 0; j < planes.Count && poly.Count >= 3; j++)
				{
					if (j == k)
					{
						continue;
					}
					poly = Poly.ClipLinear(poly, planes[j].A - planes[k].A, planes[j].B - planes[k].B, planes[j].C - planes[k].C, 1E-9);
				}
				poly = Dedupe(poly);
				if (poly.Count < 3 || Math.Abs(Poly.SignedArea(poly)) < 1E-10)
				{
					continue;
				}
				Poly.Triangulate(new Polygon(poly.ToArray()), out Pt[] pv, out int[] pt);
				for (int q = 0; q < pt.Length; q += 3)
				{
					int ia = m.AddVertex(pv[pt[q]].X, pv[pt[q]].Y, planes[k].ZAt(pv[pt[q]].X, pv[pt[q]].Y));
					int ib = m.AddVertex(pv[pt[q + 1]].X, pv[pt[q + 1]].Y, planes[k].ZAt(pv[pt[q + 1]].X, pv[pt[q + 1]].Y));
					int ic = m.AddVertex(pv[pt[q + 2]].X, pv[pt[q + 2]].Y, planes[k].ZAt(pv[pt[q + 2]].X, pv[pt[q + 2]].Y));
					m.AddTriangle(ia, ib, ic, Sem.Roof, k);
					verts.Add(ia);
					verts.Add(ib);
					verts.Add(ic);
				}
			}
		}
		return verts;
	}

	private static bool OnSegment(CityMesh m, int v, Pt p, Pt q, double ux, double uy, double len)
	{
		double x = m.Pos[v * 3];
		double y = m.Pos[v * 3 + 1];
		double s = (x - p.X) * ux + (y - p.Y) * uy;
		double d = (x - p.X) * -uy + (y - p.Y) * ux;
		return s >= -2E-3 && s <= len + 2E-3 && Math.Abs(d) <= 2E-3;
	}

	private static List<Pt> Dedupe(List<Pt> p)
	{
		List<Pt> r = new List<Pt>();
		foreach (Pt q in p)
		{
			if (r.Count == 0 || r[r.Count - 1].Dist(q) > 1E-9)
			{
				r.Add(q);
			}
		}
		while (r.Count > 1 && r[0].Dist(r[r.Count - 1]) <= 1E-9)
		{
			r.RemoveAt(r.Count - 1);
		}
		return r;
	}

	private static List<Plane3> Distinct(List<Plane3> planes)
	{
		List<Plane3> r = new List<Plane3>();
		foreach (Plane3 p in planes)
		{
			bool dup = false;
			foreach (Plane3 q in r)
			{
				if (Math.Abs(p.A - q.A) < 1E-9 && Math.Abs(p.B - q.B) < 1E-9 && Math.Abs(p.C - q.C) < 1E-7)
				{
					dup = true;
					break;
				}
			}
			if (!dup)
			{
				r.Add(p);
			}
		}
		return r;
	}

	/// <summary>The edges of the roof triangles that have no partner (the rim of the roof), in the direction of the triangles.</summary>
	private static List<(int a, int b)> RoofBoundary(CityMesh m)
	{
		HashSet<(int, int)> all = new HashSet<(int, int)>();
		for (int t = 0; t < m.TriangleCount; t++)
		{
			for (int k = 0; k < 3; k++)
			{
				all.Add((m.Tri[t * 3 + k], m.Tri[t * 3 + (k + 1) % 3]));
			}
		}
		List<(int a, int b)> res = new List<(int, int)>();
		foreach ((int, int) e in all)
		{
			if (!all.Contains((e.Item2, e.Item1)))
			{
				res.Add((e.Item1, e.Item2));
			}
		}
		return res;
	}

	private static void AddWall(CityMesh m, Pt p, Pt q, double baseZ, RoofSpec roof, List<(int a, int b)> boundary, int face)
	{
		double len = p.Dist(q);
		if (len < 1E-9)
		{
			return;
		}
		List<(double s, double z)> top = new List<(double, double)>();
		top.Add((0.0, roof.ZAt(p.X, p.Y)));
		top.Add((len, roof.ZAt(q.X, q.Y)));
		// the wall's top follows the rim of the roof along this edge, vertex for vertex, so the two surfaces share every vertex
		double ux = (q.X - p.X) / len;
		double uy = (q.Y - p.Y) / len;
		HashSet<int> onEdge = new HashSet<int>();
		foreach ((int a, int b) e in boundary)
		{
			if (OnSegment(m, e.a, p, q, ux, uy, len) && OnSegment(m, e.b, p, q, ux, uy, len))
			{
				onEdge.Add(e.a);
				onEdge.Add(e.b);
			}
		}
		foreach (int vi in onEdge)
		{
			double x = m.Pos[vi * 3];
			double y = m.Pos[vi * 3 + 1];
			double z = m.Pos[vi * 3 + 2];
			double s = (x - p.X) * ux + (y - p.Y) * uy;
			if (s <= 1E-4 || s >= len - 1E-4)
			{
				continue;
			}
			top.Add((s, z));
		}
		top.Sort(((double s, double z) a, (double s, double z) b) => a.s.CompareTo(b.s));
		bool any = false;
		foreach ((double s, double z) tp in top)
		{
			if (tp.z > baseZ + 1E-6)
			{
				any = true;
			}
		}
		if (!any)
		{
			return;
		}
		List<Pt> poly = new List<Pt>();
		poly.Add(new Pt(0.0, baseZ));
		poly.Add(new Pt(len, baseZ));
		for (int i = top.Count - 1; i >= 0; i--)
		{
			double z = Math.Max(top[i].z, baseZ + 1E-3);
			if (poly.Count > 2 && Math.Abs(poly[poly.Count - 1].X - top[i].s) < 1E-9 && Math.Abs(poly[poly.Count - 1].Y - z) < 1E-9)
			{
				continue;
			}
			poly.Add(new Pt(top[i].s, z));
		}
		// duplicates of the base corners (a wall that ends at the base) are not allowed in the polygon
		poly = Dedupe(poly);
		if (poly.Count < 3)
		{
			return;
		}
		Poly.Triangulate(new Polygon(poly.ToArray()), out Pt[] wv, out int[] wt);
		double dx = (q.X - p.X) / len;
		double dy = (q.Y - p.Y) / len;
		for (int i = 0; i < wt.Length; i += 3)
		{
			int[] ids = new int[3];
			for (int k = 0; k < 3; k++)
			{
				Pt w = wv[wt[i + k]];
				ids[k] = m.AddVertex(p.X + dx * w.X, p.Y + dy * w.X, w.Y);
			}
			m.AddTriangle(ids[0], ids[1], ids[2], Sem.Wall, face);
		}
	}
}
