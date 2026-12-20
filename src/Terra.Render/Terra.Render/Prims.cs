using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>Simple solids and surfaces as scene meshes: the building blocks of the test scenes, the demo scene and the proxies.</summary>
public static class Prims
{
	/// <summary>A UV sphere with outward normals and (u, v) coordinates, centred at the given point.</summary>
	public static SceneMesh Sphere(string name, V3 centre, double radius, int rings, int segments, int material, SceneKind kind = SceneKind.Other)
	{
		rings = Math.Max(3, rings);
		segments = Math.Max(3, segments);
		List<float> pos = new List<float>();
		List<float> nrm = new List<float>();
		List<float> uv = new List<float>();
		for (int i = 0; i <= rings; i++)
		{
			double th = Rm.Pi * i / rings;
			for (int j = 0; j <= segments; j++)
			{
				double ph = Rm.TwoPi * j / segments;
				double nx = Math.Sin(th) * Math.Cos(ph), ny = Math.Sin(th) * Math.Sin(ph), nz = Math.Cos(th);
				pos.Add((float)(centre.X + radius * nx));
				pos.Add((float)(centre.Y + radius * ny));
				pos.Add((float)(centre.Z + radius * nz));
				nrm.Add((float)nx);
				nrm.Add((float)ny);
				nrm.Add((float)nz);
				uv.Add((float)j / segments);
				uv.Add(1f - (float)i / rings);
			}
		}
		List<int> idx = new List<int>();
		int row = segments + 1;
		for (int i = 0; i < rings; i++)
		{
			for (int j = 0; j < segments; j++)
			{
				int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
				if (i != 0)
				{
					idx.Add(a);
					idx.Add(c);
					idx.Add(b);
				}
				if (i != rings - 1)
				{
					idx.Add(b);
					idx.Add(c);
					idx.Add(d);
				}
			}
		}
		SceneMesh m = SceneMesh.Create(name, kind, pos.ToArray(), idx.ToArray(), material);
		m.Normals = nrm.ToArray();
		m.Uv = uv.ToArray();
		return m;
	}

	/// <summary>An axis-aligned box with flat shading (24 vertices) and one material.</summary>
	public static SceneMesh Box(string name, V3 min, V3 max, int material, SceneKind kind = SceneKind.Other)
	{
		List<float> pos = new List<float>();
		List<float> nrm = new List<float>();
		List<float> uv = new List<float>();
		List<int> idx = new List<int>();
		double x0 = min.X, y0 = min.Y, z0 = min.Z, x1 = max.X, y1 = max.Y, z1 = max.Z;
		// each face: four corners counter-clockwise seen from outside, then the normal
		double[,] c =
		{
			{ x0, y0, z0, x0, y1, z0, x1, y1, z0, x1, y0, z0, 0, 0, -1 },
			{ x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1, 0, 0, 1 },
			{ x0, y0, z0, x1, y0, z0, x1, y0, z1, x0, y0, z1, 0, -1, 0 },
			{ x1, y0, z0, x1, y1, z0, x1, y1, z1, x1, y0, z1, 1, 0, 0 },
			{ x1, y1, z0, x0, y1, z0, x0, y1, z1, x1, y1, z1, 0, 1, 0 },
			{ x0, y1, z0, x0, y0, z0, x0, y0, z1, x0, y1, z1, -1, 0, 0 },
		};
		for (int f = 0; f < 6; f++)
		{
			int b = pos.Count / 3;
			for (int k = 0; k < 4; k++)
			{
				pos.Add((float)c[f, 3 * k]);
				pos.Add((float)c[f, 3 * k + 1]);
				pos.Add((float)c[f, 3 * k + 2]);
				nrm.Add((float)c[f, 12]);
				nrm.Add((float)c[f, 13]);
				nrm.Add((float)c[f, 14]);
			}
			// metric uv: along the first edge and the second edge of the face
			double ux = c[f, 3] - c[f, 0], uy = c[f, 4] - c[f, 1], uz = c[f, 5] - c[f, 2];
			double vx = c[f, 9] - c[f, 0], vy = c[f, 10] - c[f, 1], vz = c[f, 11] - c[f, 2];
			double lu = Math.Sqrt(ux * ux + uy * uy + uz * uz), lv = Math.Sqrt(vx * vx + vy * vy + vz * vz);
			uv.AddRange(new[] { 0f, 0f, (float)lu, 0f, (float)lu, (float)lv, 0f, (float)lv });
			idx.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
		}
		SceneMesh m = SceneMesh.Create(name, kind, pos.ToArray(), idx.ToArray(), material);
		m.Normals = nrm.ToArray();
		m.Uv = uv.ToArray();
		return m;
	}

	/// <summary>A horizontal rectangle facing up.</summary>
	public static SceneMesh Quad(string name, double x0, double y0, double x1, double y1, double z, int material, SceneKind kind = SceneKind.Other, double uvScale = 1.0)
	{
		float[] pos = { (float)x0, (float)y0, (float)z, (float)x1, (float)y0, (float)z, (float)x1, (float)y1, (float)z, (float)x0, (float)y1, (float)z };
		SceneMesh m = SceneMesh.Create(name, kind, pos, new[] { 0, 1, 2, 0, 2, 3 }, material);
		m.Normals = new float[] { 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1 };
		m.Uv = new[] { (float)(x0 * uvScale), (float)(y0 * uvScale), (float)(x1 * uvScale), (float)(y0 * uvScale), (float)(x1 * uvScale), (float)(y1 * uvScale), (float)(x0 * uvScale), (float)(y1 * uvScale) };
		return m;
	}

	/// <summary>A height field on a regular grid: nx by ny cells of size cell, lower corner at (x0, y0), z from the function (metres). UVs run in metres.</summary>
	public static SceneMesh HeightField(string name, double x0, double y0, double cell, int nx, int ny, Func<double, double, double> height, int material, SceneKind kind = SceneKind.Terrain)
	{
		int vx = nx + 1, vy = ny + 1;
		float[] pos = new float[vx * vy * 3];
		float[] uv = new float[vx * vy * 2];
		for (int j = 0; j < vy; j++)
		{
			for (int i = 0; i < vx; i++)
			{
				double x = x0 + i * cell, y = y0 + j * cell;
				int p = (j * vx + i);
				pos[3 * p] = (float)x;
				pos[3 * p + 1] = (float)y;
				pos[3 * p + 2] = (float)height(x, y);
				uv[2 * p] = (float)x;
				uv[2 * p + 1] = (float)y;
			}
		}
		int[] idx = new int[nx * ny * 6];
		int k = 0;
		for (int j = 0; j < ny; j++)
		{
			for (int i = 0; i < nx; i++)
			{
				int a = j * vx + i, b = a + 1, c = a + vx, d = c + 1;
				idx[k++] = a;
				idx[k++] = b;
				idx[k++] = d;
				idx[k++] = a;
				idx[k++] = d;
				idx[k++] = c;
			}
		}
		SceneMesh m = SceneMesh.Create(name, kind, pos, idx, material);
		m.Uv = uv;
		return m;
	}

	/// <summary>A vertical cylinder (no caps) standing on z0, for poles, trunks and proxies.</summary>
	public static SceneMesh Cylinder(string name, V3 baseCentre, double radius, double height, int segments, int material, bool caps, SceneKind kind = SceneKind.Other)
	{
		segments = Math.Max(3, segments);
		List<float> pos = new List<float>();
		List<float> nrm = new List<float>();
		List<int> idx = new List<int>();
		for (int j = 0; j < segments; j++)
		{
			double a = Rm.TwoPi * j / segments;
			double cx = Math.Cos(a), sy = Math.Sin(a);
			for (int k = 0; k < 2; k++)
			{
				pos.Add((float)(baseCentre.X + radius * cx));
				pos.Add((float)(baseCentre.Y + radius * sy));
				pos.Add((float)(baseCentre.Z + k * height));
				nrm.Add((float)cx);
				nrm.Add((float)sy);
				nrm.Add(0f);
			}
		}
		for (int j = 0; j < segments; j++)
		{
			int a = 2 * j, b = 2 * ((j + 1) % segments);
			idx.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
		}
		if (caps)
		{
			int topC = pos.Count / 3;
			pos.AddRange(new[] { (float)baseCentre.X, (float)baseCentre.Y, (float)(baseCentre.Z + height) });
			nrm.AddRange(new[] { 0f, 0f, 1f });
			for (int j = 0; j < segments; j++)
			{
				int a = 2 * j + 1, b = 2 * ((j + 1) % segments) + 1;
				idx.AddRange(new[] { topC, a, b });
			}
		}
		SceneMesh m = SceneMesh.Create(name, kind, pos.ToArray(), idx.ToArray(), material);
		m.Normals = nrm.ToArray();
		return m;
	}
}
