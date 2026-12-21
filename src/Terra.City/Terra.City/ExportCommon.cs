using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.City;

/// <summary>One merged planar face of an object's mesh: an outer ring and holes of vertex indices.</summary>
public sealed class MeshFace
{
	public byte Surface;

	public int Id;

	/// <summary>The first ring is the outer boundary; the others are holes. Counter-clockwise seen from outside for the outer ring.</summary>
	public List<int[]> Rings = new List<int[]>();
}

/// <summary>An object and its solid, ready for the writers.</summary>
public sealed class ExportItem
{
	public CityObject Object;

	public CityMesh Mesh;

	public ExportItem(CityObject o)
	{
		Object = o;
		Mesh = RoofMesher.BuildSolid(o);
	}

	/// <summary>The triangles merged into planar faces (coplanar triangles of one roof facet, wall or floor are one face with their boundary loops).</summary>
	public List<MeshFace> Faces()
	{
		return FaceMerger.Merge(Mesh);
	}
}

/// <summary>Joins the triangles of one planar face into boundary rings.</summary>
public static class FaceMerger
{
	public static List<MeshFace> Merge(CityMesh m)
	{
		Dictionary<(byte, int), List<int>> groups = new Dictionary<(byte, int), List<int>>();
		List<(byte, int)> order = new List<(byte, int)>();
		for (int t = 0; t < m.TriangleCount; t++)
		{
			(byte, int) key = (m.Surface[t], m.Face[t]);
			if (!groups.TryGetValue(key, out List<int> l))
			{
				l = new List<int>();
				groups[key] = l;
				order.Add(key);
			}
			l.Add(t);
		}
		List<MeshFace> faces = new List<MeshFace>();
		foreach ((byte, int) key in order.OrderBy(((byte s, int f) k) => k.s).ThenBy(((byte s, int f) k) => k.f))
		{
			List<int> tris = groups[key];
			Dictionary<(int, int), int> edges = new Dictionary<(int, int), int>();
			foreach (int t in tris)
			{
				for (int k = 0; k < 3; k++)
				{
					int a = m.Tri[t * 3 + k];
					int b = m.Tri[t * 3 + (k + 1) % 3];
					if (edges.ContainsKey((b, a)))
					{
						edges.Remove((b, a));
					}
					else
					{
						edges[(a, b)] = 1;
					}
				}
			}
			Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
			foreach ((int, int) e in edges.Keys.OrderBy(((int a, int b) q) => q.a).ThenBy(((int a, int b) q) => q.b))
			{
				if (!next.TryGetValue(e.Item1, out List<int> nl))
				{
					nl = new List<int>();
					next[e.Item1] = nl;
				}
				nl.Add(e.Item2);
			}
			List<int[]> rings = new List<int[]>();
			HashSet<(int, int)> used = new HashSet<(int, int)>();
			foreach ((int, int) start in edges.Keys.OrderBy(((int a, int b) q) => q.a).ThenBy(((int a, int b) q) => q.b))
			{
				if (used.Contains(start))
				{
					continue;
				}
				List<int> ring = new List<int>();
				int cur = start.Item1;
				int nxt = start.Item2;
				int guard = 0;
				while (guard++ < edges.Count + 2)
				{
					used.Add((cur, nxt));
					ring.Add(cur);
					int following = -1;
					if (next.TryGetValue(nxt, out List<int> outs))
					{
						foreach (int cand in outs)
						{
							if (!used.Contains((nxt, cand)))
							{
								following = cand;
								break;
							}
						}
					}
					cur = nxt;
					if (following < 0 || cur == start.Item1)
					{
						break;
					}
					nxt = following;
				}
				if (ring.Count >= 3)
				{
					rings.Add(ring.ToArray());
				}
			}
			if (rings.Count == 0)
			{
				continue;
			}
			// rings that run the same way round the face normal are separate pieces; rings running the other way are holes
			P3 n0 = FaceNormal(m, tris);
			List<(int[] ring, double area)> signed = rings.Select((int[] r) => (r, SignedAreaAlong(m, r, n0))).ToList();
			List<(int[] ring, double area)> outers = signed.Where(((int[] ring, double area) q) => q.area > 0.0).OrderByDescending(((int[] ring, double area) q) => q.area).ToList();
			List<(int[] ring, double area)> holes = signed.Where(((int[] ring, double area) q) => q.area <= 0.0).ToList();
			if (outers.Count == 0)
			{
				continue;
			}
			List<MeshFace> parts = outers.Select(((int[] ring, double area) q) => new MeshFace { Surface = key.Item1, Id = key.Item2, Rings = new List<int[]> { q.ring } }).ToList();
			foreach ((int[] ring, double area) h in holes)
			{
				P3 hv = m.Vertex(h.ring[0]);
				MeshFace owner = parts[0];
				double best = double.MaxValue;
				for (int k = 0; k < outers.Count; k++)
				{
					if (InsideProjected(m, outers[k].ring, hv, n0) && outers[k].area < best)
					{
						best = outers[k].area;
						owner = parts[k];
					}
				}
				owner.Rings.Add(h.ring);
			}
			faces.AddRange(parts);
		}
		return faces;
	}

	private static P3 FaceNormal(CityMesh m, List<int> tris)
	{
		double nx = 0.0;
		double ny = 0.0;
		double nz = 0.0;
		foreach (int t in tris)
		{
			P3 a = m.Vertex(m.Tri[t * 3]);
			P3 b = m.Vertex(m.Tri[t * 3 + 1]);
			P3 c = m.Vertex(m.Tri[t * 3 + 2]);
			P3 n = P3.Cross(b - a, c - a);
			nx += n.X;
			ny += n.Y;
			nz += n.Z;
		}
		double l = Math.Sqrt(nx * nx + ny * ny + nz * nz);
		return l < 1E-18 ? new P3(0.0, 0.0, 1.0) : new P3(nx / l, ny / l, nz / l);
	}

	private static double SignedAreaAlong(CityMesh m, int[] ring, P3 n)
	{
		double sx = 0.0;
		double sy = 0.0;
		double sz = 0.0;
		for (int i = 0; i < ring.Length; i++)
		{
			P3 a = m.Vertex(ring[i]);
			P3 b = m.Vertex(ring[(i + 1) % ring.Length]);
			P3 c = P3.Cross(a, b);
			sx += c.X;
			sy += c.Y;
			sz += c.Z;
		}
		return 0.5 * (sx * n.X + sy * n.Y + sz * n.Z);
	}

	private static bool InsideProjected(CityMesh m, int[] ring, P3 p, P3 n)
	{
		// drop the axis with the largest normal component
		int drop = Math.Abs(n.X) >= Math.Abs(n.Y) && Math.Abs(n.X) >= Math.Abs(n.Z) ? 0 : (Math.Abs(n.Y) >= Math.Abs(n.Z) ? 1 : 2);
		Func<P3, Pt> proj = (P3 v) => drop == 0 ? new Pt(v.Y, v.Z) : (drop == 1 ? new Pt(v.X, v.Z) : new Pt(v.X, v.Y));
		Pt pp = proj(p);
		return Poly.Contains(ring.Select((int i) => proj(m.Vertex(i))).ToList(), pp.X, pp.Y);
	}

	private static double Area3(CityMesh m, int[] ring)
	{
		double nx = 0.0;
		double ny = 0.0;
		double nz = 0.0;
		for (int i = 0; i < ring.Length; i++)
		{
			P3 a = m.Vertex(ring[i]);
			P3 b = m.Vertex(ring[(i + 1) % ring.Length]);
			nx += (a.Y - b.Y) * (a.Z + b.Z);
			ny += (a.Z - b.Z) * (a.X + b.X);
			nz += (a.X - b.X) * (a.Y + b.Y);
		}
		return Math.Sqrt(nx * nx + ny * ny + nz * nz) / 2.0;
	}
}

/// <summary>The common parts of the writers: number format, deterministic ordering, colours.</summary>
public static class ExportCommon
{
	public static string N(double v)
	{
		double r = Math.Round(v, 6);
		if (r == 0.0)
		{
			r = 0.0;
		}
		return r.ToString("0.######", CultureInfo.InvariantCulture);
	}

	public static List<ExportItem> Items(CityModel m)
	{
		return m.Objects.OrderBy((CityObject o) => o.Id, StringComparer.Ordinal).Select((CityObject o) => new ExportItem(o)).ToList();
	}

	public static string KindName(CityKind k)
	{
		return k.ToString();
	}

	/// <summary>Display colour (r, g, b 0..255) of a kind and surface.</summary>
	public static int[] Colour(CityKind k, byte surface)
	{
		if (surface == Sem.Roof)
		{
			switch (k)
			{
			case CityKind.Bridge:
				return new int[3] { 150, 150, 155 };
			case CityKind.Wall:
			case CityKind.Fence:
				return new int[3] { 170, 160, 150 };
			case CityKind.Tower:
				return new int[3] { 140, 140, 150 };
			default:
				return new int[3] { 168, 84, 66 };
			}
		}
		if (surface == Sem.Wall)
		{
			switch (k)
			{
			case CityKind.Bridge:
				return new int[3] { 170, 170, 172 };
			case CityKind.Fence:
				return new int[3] { 120, 120, 110 };
			default:
				return new int[3] { 226, 218, 200 };
			}
		}
		return new int[3] { 120, 120, 120 };
	}

	public static string SurfaceName(byte s)
	{
		return s == Sem.Roof ? "roof" : (s == Sem.Wall ? "wall" : "floor");
	}

	/// <summary>A plain name for a length unit given as metres per unit: "metre", "foot" (international), "US survey foot", or "unit of N metres".</summary>
	public static string UnitName(double metresPerUnit)
	{
		if (metresPerUnit <= 0.0 || Math.Abs(metresPerUnit - 1.0) < 1E-9)
		{
			return "metre";
		}
		if (Math.Abs(metresPerUnit - 0.3048) < 1E-9)
		{
			return "foot";
		}
		if (Math.Abs(metresPerUnit - 1200.0 / 3937.0) < 1E-9)
		{
			return "US survey foot";
		}
		return "unit of " + metresPerUnit.ToString("R", CultureInfo.InvariantCulture) + " metres";
	}

	/// <summary>
	/// The coordinate systems a model is in, as identifiers a file format can state: the plan system, and the height system when one is known (a compound plan CRS, or the vertical CRS the points were stated in).
	/// An empty string means "not stated" (QC-11 m-3: the height system used to be dropped from every export, so a model in NAP or NAVD88 metres was delivered without saying so).
	/// </summary>
	public static (string PlanId, string VerticalId, string VerticalName) CrsParts(CityModel m)
	{
		string plan = m.Crs ?? "";
		string vId = "";
		string vName = "";
		try
		{
			Terra.Geodesy.ICrs c = string.IsNullOrWhiteSpace(plan) ? null : Terra.Geodesy.ModelCrs.TryResolve(plan);
			if (c is Terra.Geodesy.CompoundCrs compound)
			{
				plan = compound.Horizontal.Id;
				vId = compound.Vertical.Id;
				vName = compound.Vertical.Name;
			}
			if (vId.Length == 0 && !string.IsNullOrWhiteSpace(m.VerticalCrs) && Terra.Geodesy.ModelCrs.TryResolve(m.VerticalCrs) is Terra.Geodesy.VerticalCrs v)
			{
				vId = v.Id;
				vName = v.Name;
			}
		}
		catch (Terra.Geodesy.CrsException)
		{
		}
		return (plan, vId, vName);
	}

	public static string Header(CityModel m)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("crs=").Append(string.IsNullOrEmpty(m.Crs) ? "unknown" : m.Crs);
		sb.Append(" origin_m=").Append(N(m.OriginX)).Append(',').Append(N(m.OriginY)).Append(',').Append(N(m.OriginZ));
		sb.Append(" horizontal_unit_m=").Append(m.HorizontalToMetre.ToString("R", CultureInfo.InvariantCulture));
		sb.Append(" vertical_unit_m=").Append(m.VerticalToMetre.ToString("R", CultureInfo.InvariantCulture));
		return sb.ToString();
	}
}
