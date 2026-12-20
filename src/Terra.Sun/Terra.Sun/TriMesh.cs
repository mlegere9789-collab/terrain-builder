using System;
using System.Collections.Generic;

namespace Terra.Sun;

/// <summary>An indexed triangle mesh. Vertices are x,y,z triples in model units; triangles are index triples.</summary>
public sealed class TriMesh
{
	public double[] Vertices { get; }
	public int[] Triangles { get; }
	/// <summary>A free-form tag (for example the Rhino object id) the caller can use to recognise the mesh again.</summary>
	public string Tag { get; set; } = "";

	public int VertexCount => Vertices.Length / 3;
	public int TriangleCount => Triangles.Length / 3;

	public TriMesh(double[] vertices, int[] triangles)
	{
		if (vertices == null || triangles == null)
		{
			throw new ArgumentNullException(vertices == null ? "vertices" : "triangles");
		}
		if (vertices.Length % 3 != 0 || triangles.Length % 3 != 0)
		{
			throw new ArgumentException("vertices and triangles must be multiples of 3");
		}
		int n = vertices.Length / 3;
		foreach (int i in triangles)
		{
			if (i < 0 || i >= n)
			{
				throw new ArgumentException("triangle index out of range");
			}
		}
		Vertices = vertices;
		Triangles = triangles;
	}

	public Vec3 Vertex(int i) => new Vec3(Vertices[3 * i], Vertices[3 * i + 1], Vertices[3 * i + 2]);

	public void Corners(int tri, out Vec3 a, out Vec3 b, out Vec3 c)
	{
		a = Vertex(Triangles[3 * tri]);
		b = Vertex(Triangles[3 * tri + 1]);
		c = Vertex(Triangles[3 * tri + 2]);
	}

	/// <summary>Unit normal of a triangle by the right-hand rule on its index order (zero vector for a degenerate triangle).</summary>
	public Vec3 Normal(int tri)
	{
		Corners(tri, out Vec3 a, out Vec3 b, out Vec3 c);
		return Vec3.Cross(b - a, c - a).Unit();
	}

	public double Area(int tri)
	{
		Corners(tri, out Vec3 a, out Vec3 b, out Vec3 c);
		return 0.5 * Vec3.Cross(b - a, c - a).Length;
	}

	public double TotalArea()
	{
		double s = 0;
		for (int t = 0; t < TriangleCount; t++)
		{
			s += Area(t);
		}
		return s;
	}

	/// <summary>Signed volume by the divergence theorem; positive when the triangles wind counter-clockwise seen from outside.</summary>
	public double SignedVolume()
	{
		double v = 0;
		for (int t = 0; t < TriangleCount; t++)
		{
			Corners(t, out Vec3 a, out Vec3 b, out Vec3 c);
			v += Vec3.Dot(a, Vec3.Cross(b, c)) / 6.0;
		}
		return v;
	}

	/// <summary>True when every edge is shared by exactly two triangles in opposite directions (a closed, consistently oriented surface).</summary>
	public bool IsClosedAndOriented()
	{
		var edges = new Dictionary<long, int>();
		long n = VertexCount;
		for (int t = 0; t < TriangleCount; t++)
		{
			for (int k = 0; k < 3; k++)
			{
				int a = Triangles[3 * t + k], b = Triangles[3 * t + (k + 1) % 3];
				long key = (long)a * n + b;
				edges.TryGetValue(key, out int c);
				edges[key] = c + 1;
			}
		}
		foreach (var kv in edges)
		{
			long a = kv.Key / n, b = kv.Key % n;
			if (kv.Value != 1 || !edges.ContainsKey(b * n + a))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>The same mesh with every triangle reversed.</summary>
	public TriMesh Flipped()
	{
		var t = new int[Triangles.Length];
		for (int i = 0; i < t.Length; i += 3)
		{
			t[i] = Triangles[i];
			t[i + 1] = Triangles[i + 2];
			t[i + 2] = Triangles[i + 1];
		}
		return new TriMesh(Vertices, t) { Tag = Tag };
	}

	/// <summary>For a closed mesh, makes the normals point outwards (reverses it when its signed volume is negative); open meshes are returned unchanged.</summary>
	public TriMesh OrientedOutward()
	{
		if (IsClosedAndOriented() && SignedVolume() < 0)
		{
			return Flipped();
		}
		return this;
	}

	/// <summary>An axis-aligned box as a closed, outward-oriented mesh (12 triangles).</summary>
	public static TriMesh Box(double x0, double y0, double z0, double x1, double y1, double z1, string tag = "")
	{
		double[] v = { x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0, x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1 };
		int[] t =
		{
			0, 2, 1, 0, 3, 2, // bottom (normal -Z)
			4, 5, 6, 4, 6, 7, // top
			0, 1, 5, 0, 5, 4, // -Y
			1, 2, 6, 1, 6, 5, // +X
			2, 3, 7, 2, 7, 6, // +Y
			3, 0, 4, 3, 4, 7, // -X
		};
		return new TriMesh(v, t) { Tag = tag };
	}

	/// <summary>A horizontal rectangle (two triangles, normal +Z).</summary>
	public static TriMesh Plane(double x0, double y0, double x1, double y1, double z, string tag = "")
	{
		return new TriMesh(new[] { x0, y0, z, x1, y0, z, x1, y1, z, x0, y1, z }, new[] { 0, 1, 2, 0, 2, 3 }) { Tag = tag };
	}

	/// <summary>Merges meshes into one (tags are dropped).</summary>
	public static TriMesh Merge(IReadOnlyList<TriMesh> meshes)
	{
		int nv = 0, nt = 0;
		foreach (TriMesh m in meshes)
		{
			nv += m.Vertices.Length;
			nt += m.Triangles.Length;
		}
		var v = new double[nv];
		var t = new int[nt];
		int ov = 0, ot = 0;
		foreach (TriMesh m in meshes)
		{
			Array.Copy(m.Vertices, 0, v, ov, m.Vertices.Length);
			int baseIndex = ov / 3;
			for (int i = 0; i < m.Triangles.Length; i++)
			{
				t[ot + i] = m.Triangles[i] + baseIndex;
			}
			ov += m.Vertices.Length;
			ot += m.Triangles.Length;
		}
		return new TriMesh(v, t);
	}
}
