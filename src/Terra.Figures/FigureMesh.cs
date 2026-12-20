using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Terra.Figures;

/// <summary>Surface appearance of one material of a figure (the Rhino shell turns it into a render material).</summary>
public sealed class MaterialInfo
{
	public string Key;

	public int Rgb;

	public double Roughness = 0.7;

	public double Metallic;

	public double Opacity = 1.0;
}

/// <summary>One closed (or declared open) piece of a figure with its own UV rectangle in the atlas.</summary>
public sealed class ShellInfo
{
	public string Name;

	public int FirstTriangle;

	public int TriangleCount;

	public bool Open;

	public double Volume;

	/// <summary>Unwrapped size in metres (circumference x length).</summary>
	public double RectW;

	public double RectH;

	/// <summary>Where the rectangle sits in the atlas, in 0..1 UV space.</summary>
	public double U0, V0, U1, V1;
}

/// <summary>Triangle mesh of a figure: positions in metres, per-vertex normals and UVs, one material per triangle.</summary>
public sealed class FigureMesh
{
	public List<double> Vertices = new List<double>();

	public List<double> Normals = new List<double>();

	public List<double> Uv = new List<double>();

	public List<int> Triangles = new List<int>();

	public List<int> TriangleMaterial = new List<int>();

	public List<int> TriangleShell = new List<int>();

	public List<MaterialInfo> Materials = new List<MaterialInfo>();

	public List<ShellInfo> Shells = new List<ShellInfo>();

	public int VertexCount => Vertices.Count / 3;

	public int TriangleCount => Triangles.Count / 3;

	public V3 Vertex(int i) => new V3(Vertices[i * 3], Vertices[i * 3 + 1], Vertices[i * 3 + 2]);

	public V3 Normal(int i) => new V3(Normals[i * 3], Normals[i * 3 + 1], Normals[i * 3 + 2]);

	public void Bounds(out V3 min, out V3 max)
	{
		double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
		for (int i = 0; i < VertexCount; i++)
		{
			V3 v = Vertex(i);
			x0 = Math.Min(x0, v.X);
			y0 = Math.Min(y0, v.Y);
			z0 = Math.Min(z0, v.Z);
			x1 = Math.Max(x1, v.X);
			y1 = Math.Max(y1, v.Y);
			z1 = Math.Max(z1, v.Z);
		}
		min = new V3(x0, y0, z0);
		max = new V3(x1, y1, z1);
	}

	/// <summary>Signed volume of the triangles of one shell (positive when the triangles face outward).</summary>
	public double ShellVolume(int shell)
	{
		ShellInfo s = Shells[shell];
		double v = 0;
		for (int t = s.FirstTriangle; t < s.FirstTriangle + s.TriangleCount; t++)
		{
			V3 a = Vertex(Triangles[t * 3]);
			V3 b = Vertex(Triangles[t * 3 + 1]);
			V3 c = Vertex(Triangles[t * 3 + 2]);
			v += V3.Dot(a, V3.Cross(b, c)) / 6.0;
		}
		return v;
	}

	public double TotalVolume(Func<ShellInfo, bool> include = null)
	{
		double v = 0;
		for (int i = 0; i < Shells.Count; i++)
		{
			if (include == null || include(Shells[i]))
			{
				v += ShellVolume(i);
			}
		}
		return v;
	}

	public double TriangleArea(int t)
	{
		V3 a = Vertex(Triangles[t * 3]);
		V3 b = Vertex(Triangles[t * 3 + 1]);
		V3 c = Vertex(Triangles[t * 3 + 2]);
		return 0.5 * V3.Cross(b - a, c - a).Length;
	}

	/// <summary>Appends another mesh transformed by a rotation about Z, a uniform scale and a translation (used for placing props and crowds).</summary>
	public void Append(FigureMesh other, V3 offset, double yawRad, double scale)
	{
		int vBase = VertexCount;
		int matBase = Materials.Count;
		int shellBase = Shells.Count;
		Q rot = Q.RotZ(yawRad);
		for (int i = 0; i < other.VertexCount; i++)
		{
			V3 p = rot.Rotate(other.Vertex(i)) * scale + offset;
			Vertices.Add(p.X);
			Vertices.Add(p.Y);
			Vertices.Add(p.Z);
			V3 n = rot.Rotate(other.Normal(i));
			Normals.Add(n.X);
			Normals.Add(n.Y);
			Normals.Add(n.Z);
			Uv.Add(other.Uv[i * 2]);
			Uv.Add(other.Uv[i * 2 + 1]);
		}
		int tBase = TriangleCount;
		for (int t = 0; t < other.TriangleCount; t++)
		{
			Triangles.Add(other.Triangles[t * 3] + vBase);
			Triangles.Add(other.Triangles[t * 3 + 1] + vBase);
			Triangles.Add(other.Triangles[t * 3 + 2] + vBase);
			TriangleMaterial.Add(other.TriangleMaterial[t] + matBase);
			TriangleShell.Add(other.TriangleShell[t] + shellBase);
		}
		foreach (MaterialInfo m in other.Materials)
		{
			Materials.Add(m);
		}
		foreach (ShellInfo s in other.Shells)
		{
			Shells.Add(new ShellInfo { Name = s.Name, FirstTriangle = s.FirstTriangle + tBase, TriangleCount = s.TriangleCount, Open = s.Open, Volume = s.Volume * scale * scale * scale, RectW = s.RectW * scale, RectH = s.RectH * scale, U0 = s.U0, V0 = s.V0, U1 = s.U1, V1 = s.V1 });
		}
	}

	/// <summary>Deterministic Wavefront OBJ (one group per material) with its MTL text; coordinates rounded to 0.01 mm.</summary>
	public string ToObj(string name, string mtlFile, double scale = 1.0)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("# Terrain Builder figure ").Append(name).Append('\n');
		sb.Append("mtllib ").Append(mtlFile).Append('\n');
		for (int i = 0; i < VertexCount; i++)
		{
			V3 v = Vertex(i) * scale;
			sb.Append("v ").Append(Num(v.X)).Append(' ').Append(Num(v.Y)).Append(' ').Append(Num(v.Z)).Append('\n');
		}
		for (int i = 0; i < VertexCount; i++)
		{
			sb.Append("vt ").Append(Num(Uv[i * 2])).Append(' ').Append(Num(Uv[i * 2 + 1])).Append('\n');
		}
		for (int i = 0; i < VertexCount; i++)
		{
			V3 n = Normal(i);
			sb.Append("vn ").Append(Num(n.X)).Append(' ').Append(Num(n.Y)).Append(' ').Append(Num(n.Z)).Append('\n');
		}
		for (int m = 0; m < Materials.Count; m++)
		{
			bool any = false;
			for (int t = 0; t < TriangleCount; t++)
			{
				if (TriangleMaterial[t] != m)
				{
					continue;
				}
				if (!any)
				{
					sb.Append("g ").Append(Materials[m].Key).Append('\n');
					sb.Append("usemtl ").Append(Materials[m].Key).Append('\n');
					any = true;
				}
				int a = Triangles[t * 3] + 1, b = Triangles[t * 3 + 1] + 1, c = Triangles[t * 3 + 2] + 1;
				sb.Append("f ").Append(a).Append('/').Append(a).Append('/').Append(a).Append(' ')
					.Append(b).Append('/').Append(b).Append('/').Append(b).Append(' ')
					.Append(c).Append('/').Append(c).Append('/').Append(c).Append('\n');
			}
		}
		return sb.ToString();
	}

	public string ToMtl()
	{
		StringBuilder sb = new StringBuilder();
		foreach (MaterialInfo m in Materials)
		{
			sb.Append("newmtl ").Append(m.Key).Append('\n');
			sb.Append("Kd ").Append(Num(((m.Rgb >> 16) & 255) / 255.0)).Append(' ').Append(Num(((m.Rgb >> 8) & 255) / 255.0)).Append(' ').Append(Num((m.Rgb & 255) / 255.0)).Append('\n');
			sb.Append("Ns ").Append(Num((1.0 - M.Clamp(m.Roughness, 0, 1)) * 200.0)).Append('\n');
			sb.Append("d ").Append(Num(m.Opacity)).Append('\n');
		}
		return sb.ToString();
	}

	private static string Num(double v)
	{
		double r = Math.Round(v, 5);
		if (r == 0)
		{
			r = 0;
		}
		return r.ToString("0.#####", CultureInfo.InvariantCulture);
	}

	/// <summary>FNV-1a hash of the rounded geometry: equal specs must give equal hashes on every machine.</summary>
	public string GeometryHash()
	{
		ulong h = 14695981039346656037UL;
		unchecked
		{
			for (int i = 0; i < Vertices.Count; i++)
			{
				long q = (long)Math.Round(Vertices[i] * 100000.0);
				h = (h ^ (ulong)q) * 1099511628211UL;
			}
			for (int i = 0; i < Triangles.Count; i++)
			{
				h = (h ^ (ulong)Triangles[i]) * 1099511628211UL;
			}
			for (int i = 0; i < TriangleMaterial.Count; i++)
			{
				h = (h ^ (ulong)TriangleMaterial[i]) * 1099511628211UL;
			}
		}
		return h.ToString("x16", CultureInfo.InvariantCulture);
	}
}
