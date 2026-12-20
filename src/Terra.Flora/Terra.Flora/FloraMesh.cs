using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Terra.Flora;

/// <summary>Material slot of a triangle: the Rhino shell maps each slot to one render material.</summary>
public enum Slot : byte
{
	Bark = 0,
	Leaf = 1,
	Flower = 2,
	Fruit = 3,
	Grass = 4,
	Soil = 5,
	Needle = 6
}

/// <summary>Axis aligned box.</summary>
public readonly struct Bounds3
{
	public readonly Vec3 Min;

	public readonly Vec3 Max;

	public Bounds3(Vec3 min, Vec3 max)
	{
		Min = min;
		Max = max;
	}

	public double SizeX => Max.X - Min.X;

	public double SizeY => Max.Y - Min.Y;

	public double SizeZ => Max.Z - Min.Z;

	public Vec3 Size => Max - Min;
}

/// <summary>Plain triangle mesh with UVs, per-triangle material slot and optional per-vertex colour (0xRRGGBB, -1 = none).</summary>
public sealed class FMesh
{
	public readonly List<Vec3> V = new List<Vec3>();

	public readonly List<Vec2> UV = new List<Vec2>();

	public readonly List<int> Color = new List<int>();

	/// <summary>Triangle index triplets.</summary>
	public readonly List<int> T = new List<int>();

	public readonly List<byte> TriSlot = new List<byte>();

	public int VertexCount => V.Count;

	public int TriangleCount => T.Count / 3;

	public int AddVertex(Vec3 p, Vec2 uv, int color = -1)
	{
		V.Add(p);
		UV.Add(uv);
		Color.Add(color);
		return V.Count - 1;
	}

	public void AddTri(int a, int b, int c, Slot slot)
	{
		T.Add(a);
		T.Add(b);
		T.Add(c);
		TriSlot.Add((byte)slot);
	}

	public void AddQuad(int a, int b, int c, int d, Slot slot)
	{
		AddTri(a, b, c, slot);
		AddTri(a, c, d, slot);
	}

	public int CountSlot(Slot s)
	{
		int n = 0;
		for (int i = 0; i < TriSlot.Count; i++)
		{
			if (TriSlot[i] == (byte)s)
			{
				n++;
			}
		}
		return n;
	}

	public Bounds3 Bounds()
	{
		if (V.Count == 0)
		{
			return new Bounds3(Vec3.Zero, Vec3.Zero);
		}
		double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue;
		double x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
		foreach (Vec3 p in V)
		{
			x0 = Math.Min(x0, p.X);
			y0 = Math.Min(y0, p.Y);
			z0 = Math.Min(z0, p.Z);
			x1 = Math.Max(x1, p.X);
			y1 = Math.Max(y1, p.Y);
			z1 = Math.Max(z1, p.Z);
		}
		return new Bounds3(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1));
	}

	public double SurfaceArea()
	{
		double a = 0;
		for (int i = 0; i < T.Count; i += 3)
		{
			a += 0.5 * Vec3.Cross(V[T[i + 1]] - V[T[i]], V[T[i + 2]] - V[T[i]]).Length;
		}
		return a;
	}

	public double SlotArea(Slot s)
	{
		double a = 0;
		for (int i = 0; i < T.Count; i += 3)
		{
			if (TriSlot[i / 3] == (byte)s)
			{
				a += 0.5 * Vec3.Cross(V[T[i + 1]] - V[T[i]], V[T[i + 2]] - V[T[i]]).Length;
			}
		}
		return a;
	}

	/// <summary>Appends another mesh after applying uniform scale then translation.</summary>
	public void Append(FMesh o, double scale = 1.0, Vec3 offset = default(Vec3))
	{
		int b = V.Count;
		for (int i = 0; i < o.V.Count; i++)
		{
			V.Add(o.V[i] * scale + offset);
			UV.Add(o.UV[i]);
			Color.Add(o.Color[i]);
		}
		for (int i = 0; i < o.T.Count; i++)
		{
			T.Add(o.T[i] + b);
		}
		TriSlot.AddRange(o.TriSlot);
	}

	public FMesh Scaled(double s)
	{
		FMesh m = new FMesh();
		m.Append(this, s);
		return m;
	}

	/// <summary>Frustum between two points (an open or capped tube): 2*sides triangles.</summary>
	public void AddFrustum(Vec3 p0, double r0, Vec3 p1, double r1, int sides, Slot slot, bool capEnd = false)
	{
		Vec3 axis = (p1 - p0);
		Vec3 u = axis.Perpendicular();
		Vec3 w = Vec3.Cross(axis.Unit(), u).Unit();
		int b = V.Count;
		double len = axis.Length;
		for (int i = 0; i <= sides; i++)
		{
			double a = 2.0 * Math.PI * i / sides;
			Vec3 d = u * Math.Cos(a) + w * Math.Sin(a);
			double uu = (double)i / sides;
			AddVertex(p0 + d * r0, new Vec2(uu, 0.0));
			AddVertex(p1 + d * r1, new Vec2(uu, Math.Max(len, 1e-9)));
		}
		for (int i = 0; i < sides; i++)
		{
			int a0 = b + 2 * i;
			int a1 = b + 2 * i + 1;
			int b0 = b + 2 * i + 2;
			int b1 = b + 2 * i + 3;
			AddTri(a0, b0, b1, slot);
			AddTri(a0, b1, a1, slot);
		}
		if (capEnd && r1 > 1e-9)
		{
			int c = AddVertex(p1, new Vec2(0.5, 0.5));
			for (int i = 0; i < sides; i++)
			{
				AddTri(c, b + 2 * i + 1, b + 2 * i + 3, slot);
			}
		}
	}

	/// <summary>A flat rectangle centred at c spanned by u (width) and v (height), two triangles.</summary>
	public void AddCard(Vec3 c, Vec3 u, Vec3 v, Slot slot)
	{
		int a = AddVertex(c - u * 0.5 - v * 0.5, new Vec2(0, 0));
		int b = AddVertex(c + u * 0.5 - v * 0.5, new Vec2(1, 0));
		int d = AddVertex(c + u * 0.5 + v * 0.5, new Vec2(1, 1));
		int e = AddVertex(c - u * 0.5 + v * 0.5, new Vec2(0, 1));
		AddQuad(a, b, d, e, slot);
	}

	/// <summary>Ellipsoid made of rings x segments (2*segments*(rings-1) triangles).</summary>
	public void AddEllipsoid(Vec3 c, Vec3 radii, int rings, int segments, Slot slot)
	{
		if (rings < 2)
		{
			rings = 2;
		}
		if (segments < 3)
		{
			segments = 3;
		}
		int top = AddVertex(c + new Vec3(0, 0, radii.Z), new Vec2(0.5, 1));
		int[,] ring = new int[rings - 1, segments];
		for (int i = 1; i < rings; i++)
		{
			double phi = Math.PI * i / rings;
			for (int j = 0; j < segments; j++)
			{
				double th = 2.0 * Math.PI * j / segments;
				ring[i - 1, j] = AddVertex(c + new Vec3(radii.X * Math.Sin(phi) * Math.Cos(th), radii.Y * Math.Sin(phi) * Math.Sin(th), radii.Z * Math.Cos(phi)), new Vec2((double)j / segments, 1.0 - (double)i / rings));
			}
		}
		int bottom = AddVertex(c - new Vec3(0, 0, radii.Z), new Vec2(0.5, 0));
		for (int j = 0; j < segments; j++)
		{
			int j2 = (j + 1) % segments;
			AddTri(top, ring[0, j], ring[0, j2], slot);
			for (int i = 0; i < rings - 2; i++)
			{
				AddQuad(ring[i, j], ring[i + 1, j], ring[i + 1, j2], ring[i, j2], slot);
			}
			AddTri(bottom, ring[rings - 2, j2], ring[rings - 2, j], slot);
		}
	}

	/// <summary>Cone from a base ellipse at z0 to an apex at z1 (segments*2 triangles with a cap).</summary>
	public void AddCone(Vec3 baseCentre, double radius, Vec3 apex, int segments, Slot slot, bool cap = true)
	{
		Vec3 axis = apex - baseCentre;
		Vec3 u = axis.Perpendicular();
		Vec3 w = Vec3.Cross(axis.Unit(), u).Unit();
		int a = AddVertex(apex, new Vec2(0.5, 1));
		int b = V.Count;
		for (int i = 0; i <= segments; i++)
		{
			double t = 2.0 * Math.PI * i / segments;
			AddVertex(baseCentre + (u * Math.Cos(t) + w * Math.Sin(t)) * radius, new Vec2((double)i / segments, 0));
		}
		for (int i = 0; i < segments; i++)
		{
			AddTri(a, b + i, b + i + 1, slot);
		}
		if (cap)
		{
			int c = AddVertex(baseCentre, new Vec2(0.5, 0));
			for (int i = 0; i < segments; i++)
			{
				AddTri(c, b + i + 1, b + i, slot);
			}
		}
	}

	/// <summary>Per-vertex unit normals (area weighted).</summary>
	public Vec3[] Normals()
	{
		Vec3[] n = new Vec3[V.Count];
		for (int i = 0; i < T.Count; i += 3)
		{
			Vec3 f = Vec3.Cross(V[T[i + 1]] - V[T[i]], V[T[i + 2]] - V[T[i]]);
			n[T[i]] = n[T[i]] + f;
			n[T[i + 1]] = n[T[i + 1]] + f;
			n[T[i + 2]] = n[T[i + 2]] + f;
		}
		for (int i = 0; i < n.Length; i++)
		{
			n[i] = n[i].Unit();
		}
		return n;
	}

	/// <summary>Structural problems: indices out of range, non-finite coordinates, slot count mismatch. Empty = valid.</summary>
	public List<string> Validate()
	{
		List<string> p = new List<string>();
		if (T.Count % 3 != 0)
		{
			p.Add("index count is not a multiple of 3");
		}
		if (TriSlot.Count != T.Count / 3)
		{
			p.Add("slot count does not match triangle count");
		}
		if (UV.Count != V.Count || Color.Count != V.Count)
		{
			p.Add("uv/colour count does not match vertex count");
		}
		for (int i = 0; i < V.Count; i++)
		{
			if (!V[i].IsFinite)
			{
				p.Add("vertex " + i.ToString(CultureInfo.InvariantCulture) + " is not finite");
				break;
			}
		}
		for (int i = 0; i < T.Count; i++)
		{
			if (T[i] < 0 || T[i] >= V.Count)
			{
				p.Add("triangle index " + i.ToString(CultureInfo.InvariantCulture) + " out of range");
				break;
			}
		}
		return p;
	}

	/// <summary>Deterministic fingerprint (SHA-256 of rounded coordinates, indices, slots and vertex colours).</summary>
	public string Fingerprint()
	{
		StringBuilder sb = new StringBuilder();
		sb.Append(V.Count.ToString(CultureInfo.InvariantCulture)).Append(':').Append(TriangleCount.ToString(CultureInfo.InvariantCulture)).Append('\n');
		foreach (Vec3 p in V)
		{
			sb.Append(Math.Round(p.X, 6).ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(Math.Round(p.Y, 6).ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(Math.Round(p.Z, 6).ToString("R", CultureInfo.InvariantCulture)).Append(';');
		}
		foreach (int i in T)
		{
			sb.Append(i.ToString(CultureInfo.InvariantCulture)).Append(' ');
		}
		foreach (byte s in TriSlot)
		{
			sb.Append((char)('a' + s));
		}
		foreach (int c in Color)
		{
			sb.Append(c.ToString("x", CultureInfo.InvariantCulture)).Append(',');
		}
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
			StringBuilder r = new StringBuilder();
			foreach (byte b in h)
			{
				r.Append(b.ToString("x2", CultureInfo.InvariantCulture));
			}
			return r.ToString();
		}
	}

	/// <summary>Wavefront OBJ text (one group per slot), invariant culture.</summary>
	public string ToObj(string name)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("# ").Append(name).Append('\n');
		foreach (Vec3 p in V)
		{
			sb.Append("v ").Append(p.X.ToString("0.#####", CultureInfo.InvariantCulture)).Append(' ').Append(p.Y.ToString("0.#####", CultureInfo.InvariantCulture)).Append(' ').Append(p.Z.ToString("0.#####", CultureInfo.InvariantCulture)).Append('\n');
		}
		foreach (Vec2 t in UV)
		{
			sb.Append("vt ").Append(t.X.ToString("0.#####", CultureInfo.InvariantCulture)).Append(' ').Append(t.Y.ToString("0.#####", CultureInfo.InvariantCulture)).Append('\n');
		}
		for (int s = 0; s < 8; s++)
		{
			bool header = false;
			for (int i = 0; i < T.Count; i += 3)
			{
				if (TriSlot[i / 3] != s)
				{
					continue;
				}
				if (!header)
				{
					sb.Append("g ").Append(((Slot)s).ToString()).Append('\n');
					header = true;
				}
				sb.Append("f ").Append(T[i] + 1).Append('/').Append(T[i] + 1).Append(' ').Append(T[i + 1] + 1).Append('/').Append(T[i + 1] + 1).Append(' ').Append(T[i + 2] + 1).Append('/').Append(T[i + 2] + 1).Append('\n');
			}
		}
		return sb.ToString();
	}
}

public static class FMeshExtensions
{
	/// <summary>Moves the mesh so its lowest point is at z = 0 and scales it uniformly so its height is exactly <paramref name="height"/>. Returns the scale factor applied.</summary>
	public static double NormaliseHeight(this FMesh m, double height)
	{
		Bounds3 b = m.Bounds();
		double h = b.SizeZ;
		double f = h < 1e-12 ? 1.0 : height / h;
		for (int i = 0; i < m.V.Count; i++)
		{
			Vec3 p = m.V[i];
			m.V[i] = new Vec3(p.X * f, p.Y * f, (p.Z - b.Min.Z) * f);
		}
		return f;
	}
}
