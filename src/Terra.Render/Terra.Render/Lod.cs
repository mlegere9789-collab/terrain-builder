using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>Levels of detail: 0 the object as it is, 1 and 2 merged by vertex clustering, 3 a proxy (box, or trunk and crown for trees).</summary>
public static class MeshSimplifier
{
	public const int MaxLevel = 3;

	/// <summary>Merges vertices that fall in the same cell of a grid with the given edge length and drops the triangles that collapse. Materials, uvs and snow follow the first vertex of each cell; normals are recomputed.</summary>
	public static SceneMesh Cluster(SceneMesh m, double cell)
	{
		if (!(cell > 0.0) || m.TriangleCount == 0)
		{
			return m.Clone();
		}
		Dictionary<long, int> map = new Dictionary<long, int>();
		int[] remap = new int[m.VertexCount];
		List<float> pos = new List<float>();
		List<float> uv = m.Uv != null ? new List<float>() : null;
		List<float> snow = m.Snow != null ? new List<float>() : null;
		List<int> counts = new List<int>();
		List<double> sum = new List<double>();
		for (int i = 0; i < m.VertexCount; i++)
		{
			long cx = (long)Math.Floor(m.Pos[3 * i] / cell), cy = (long)Math.Floor(m.Pos[3 * i + 1] / cell), cz = (long)Math.Floor(m.Pos[3 * i + 2] / cell);
			long key = unchecked((cx * 73856093L) ^ (cy * 19349663L) ^ (cz * 83492791L));
			key = unchecked(key * 31 + (cx & 0xFFFF) + ((cy & 0xFFFF) << 16) + ((cz & 0xFFFF) << 32));
			if (!map.TryGetValue(key, out int v))
			{
				v = counts.Count;
				map[key] = v;
				counts.Add(0);
				sum.Add(0);
				sum.Add(0);
				sum.Add(0);
				if (uv != null)
				{
					uv.Add(m.Uv[2 * i]);
					uv.Add(m.Uv[2 * i + 1]);
				}
				if (snow != null)
				{
					snow.Add(m.Snow[i]);
				}
			}
			counts[v]++;
			sum[3 * v] += m.Pos[3 * i];
			sum[3 * v + 1] += m.Pos[3 * i + 1];
			sum[3 * v + 2] += m.Pos[3 * i + 2];
			remap[i] = v;
		}
		for (int v = 0; v < counts.Count; v++)
		{
			pos.Add((float)(sum[3 * v] / counts[v]));
			pos.Add((float)(sum[3 * v + 1] / counts[v]));
			pos.Add((float)(sum[3 * v + 2] / counts[v]));
		}
		List<int> idx = new List<int>();
		List<int> mats = new List<int>();
		for (int t = 0; t < m.TriangleCount; t++)
		{
			int a = remap[m.Indices[3 * t]], b = remap[m.Indices[3 * t + 1]], c = remap[m.Indices[3 * t + 2]];
			if (a == b || b == c || a == c)
			{
				continue;
			}
			idx.Add(a);
			idx.Add(b);
			idx.Add(c);
			mats.Add(m.TriMaterial[t]);
		}
		SceneMesh r = new SceneMesh { Name = m.Name, Kind = m.Kind, Backdrop = m.Backdrop, Pos = pos.ToArray(), Indices = idx.ToArray(), TriMaterial = mats.ToArray(), Uv = uv?.ToArray(), Snow = snow?.ToArray(), Lod = m.Lod };
		return r;
	}

	/// <summary>The dominant material of a mesh by triangle area (used for proxies).</summary>
	private static int Dominant(SceneMesh m, int fallback)
	{
		Dictionary<int, double> area = new Dictionary<int, double>();
		for (int t = 0; t < m.TriangleCount; t++)
		{
			int a = m.Indices[3 * t] * 3, b = m.Indices[3 * t + 1] * 3, c = m.Indices[3 * t + 2] * 3;
			double ux = m.Pos[b] - m.Pos[a], uy = m.Pos[b + 1] - m.Pos[a + 1], uz = m.Pos[b + 2] - m.Pos[a + 2];
			double vx = m.Pos[c] - m.Pos[a], vy = m.Pos[c + 1] - m.Pos[a + 1], vz = m.Pos[c + 2] - m.Pos[a + 2];
			double ar = Math.Sqrt(Math.Pow(uy * vz - uz * vy, 2) + Math.Pow(uz * vx - ux * vz, 2) + Math.Pow(ux * vy - uy * vx, 2));
			area.TryGetValue(m.TriMaterial[t], out double s);
			area[m.TriMaterial[t]] = s + ar;
		}
		int best = fallback;
		double bs = -1;
		foreach (KeyValuePair<int, double> kv in area)
		{
			if (kv.Value > bs)
			{
				bs = kv.Value;
				best = kv.Key;
			}
		}
		return best;
	}

	/// <summary>A cheap stand-in of a mesh: its bounding box, or for trees a trunk and an ellipsoid crown, for people a capsule-like pillar. At most a few hundred triangles.</summary>
	public static SceneMesh Proxy(SceneMesh m, int trunkMaterial, int crownMaterial)
	{
		m.Bounds(out V3 lo, out V3 hi);
		int dom = Dominant(m, 0);
		if (m.Kind == SceneKind.Tree)
		{
			double h = hi.Z - lo.Z, w = Math.Max(hi.X - lo.X, hi.Y - lo.Y);
			double cx = 0.5 * (lo.X + hi.X), cy = 0.5 * (lo.Y + hi.Y);
			double trunkH = Math.Max(0.5, h * 0.35);
			SceneMesh trunk = Prims.Cylinder("trunk", new V3(cx, cy, lo.Z), Math.Max(0.05, Math.Min(0.25, w * 0.04)), trunkH, 6, trunkMaterial, true, SceneKind.Tree);
			SceneMesh crown = Prims.Sphere("crown", new V3(cx, cy, lo.Z + trunkH + (h - trunkH) * 0.5), 0.5, 6, 10, crownMaterial, SceneKind.Tree);
			for (int i = 0; i < crown.Pos.Length; i += 3)
			{
				crown.Pos[i] = (float)(cx + (crown.Pos[i] - cx) * w);
				crown.Pos[i + 1] = (float)(cy + (crown.Pos[i + 1] - cy) * w);
				double cz = lo.Z + trunkH + (h - trunkH) * 0.5;
				crown.Pos[i + 2] = (float)(cz + (crown.Pos[i + 2] - cz) * (h - trunkH));
			}
			crown.Normals = null;
			SceneMesh merged = Merge(new[] { trunk, crown }, "tree-proxy", SceneKind.Tree);
			merged.Lod = 3;
			return merged;
		}
		SceneMesh box = Prims.Box(m.Name + "-proxy", lo, hi, dom, m.Kind);
		box.Lod = 3;
		return box;
	}

	public static SceneMesh Merge(IList<SceneMesh> meshes, string name, SceneKind kind)
	{
		List<float> pos = new List<float>();
		List<float> uv = new List<float>();
		List<int> idx = new List<int>();
		List<int> mats = new List<int>();
		foreach (SceneMesh m in meshes)
		{
			int b = pos.Count / 3;
			pos.AddRange(m.Pos);
			if (m.Uv != null)
			{
				uv.AddRange(m.Uv);
			}
			else
			{
				for (int i = 0; i < m.VertexCount; i++)
				{
					uv.Add(0f);
					uv.Add(0f);
				}
			}
			foreach (int i in m.Indices)
			{
				idx.Add(i + b);
			}
			mats.AddRange(m.TriMaterial);
		}
		return new SceneMesh { Name = name, Kind = kind, Pos = pos.ToArray(), Uv = uv.ToArray(), Indices = idx.ToArray(), TriMaterial = mats.ToArray() };
	}
}

/// <summary>One line of the level-of-detail report: what an object became.</summary>
public sealed class LodRow
{
	public string Source { get; set; } = "";

	public string Name { get; set; } = "";

	public SceneKind Kind { get; set; }

	public int Level { get; set; }

	public double Distance { get; set; }

	public int TrianglesBefore { get; set; }

	public int TrianglesAfter { get; set; }
}

public sealed class LodResult
{
	public RenderScene Scene { get; set; }

	public List<LodRow> Rows { get; } = new List<LodRow>();

	public long TrianglesBefore { get; set; }

	public long TrianglesAfter { get; set; }

	public int[] CountPerLevel { get; } = new int[MeshSimplifier.MaxLevel + 1];

	/// <summary>True when the budget could not be met even with every object at its coarsest level.</summary>
	public bool OverBudget { get; set; }

	/// <summary>True when the triangle budget, not the distance of the objects, made the levels coarser.</summary>
	public bool BudgetForced { get; set; }
}

/// <summary>Chooses a level of detail for every instance from its size on the screen and a triangle budget, and builds the simplified scene.</summary>
public static class LodPlanner
{
	/// <summary>Thresholds of the apparent size (radius over distance) below which an object drops to level 1, 2 and 3 at bias 1.</summary>
	public static readonly double[] Thresholds = { 0.06, 0.02, 0.006 };

	/// <summary>Plans the levels. Objects bigger than a quarter of the scene (terrain) never go to a proxy. The bias scales all thresholds and is raised until the budget fits.</summary>
	public static LodResult Plan(RenderScene scene, long budget, double bias = 1.0, bool forceAllLevel0 = false)
	{
		LodResult res = new LodResult();
		RenderScene o = new RenderScene { Name = scene.Name, Place = scene.Place, Sky = scene.Sky, SunDirection = scene.SunDirection, NorthAngleDeg = scene.NorthAngleDeg, Camera = scene.Camera, ExposureEv = scene.ExposureEv, Effects = scene.Effects };
		o.Materials.AddRange(scene.Materials);
		o.Textures.AddRange(scene.Textures);
		scene.Bounds(out V3 smin, out V3 smax);
		double sceneRadius = 0.5 * (smax - smin).Length;
		V3 eye = scene.Camera.Eye;
		int n = scene.Instances.Count;
		double[] dist = new double[n];
		double[] radius = new double[n];
		int[] tris = new int[n];
		for (int i = 0; i < n; i++)
		{
			SceneInstance inst = scene.Instances[i];
			SceneMesh m = scene.Meshes[inst.Mesh];
			m.Bounds(out V3 lo, out V3 hi);
			V3 c = inst.Transform.Point((lo + hi) * 0.5);
			double s = Math.Pow(Math.Abs(inst.Transform.Determinant3), 1.0 / 3.0);
			radius[i] = 0.5 * (hi - lo).Length * (s > 0 ? s : 1.0);
			dist[i] = Math.Max(0.5, (c - eye).Length);
			tris[i] = m.TriangleCount;
			res.TrianglesBefore += tris[i];
		}
		int[] level = new int[n];
		double b = bias;
		for (int attempt = 0; attempt < 24; attempt++)
		{
			long total = 0;
			for (int i = 0; i < n; i++)
			{
				SceneMesh m = scene.Meshes[scene.Instances[i].Mesh];
				double app = radius[i] / dist[i];
				int lv = 0;
				if (!forceAllLevel0)
				{
					if (app < Thresholds[0] * b)
					{
						lv = 1;
					}
					if (app < Thresholds[1] * b)
					{
						lv = 2;
					}
					if (app < Thresholds[2] * b)
					{
						lv = 3;
					}
				}
				if (radius[i] > sceneRadius * 0.25 && lv > 2)
				{
					lv = 2;
				}
				if (tris[i] < 40 || m.Backdrop)
				{
					lv = 0;
				}
				level[i] = lv;
				total += EstimateTriangles(tris[i], lv);
			}
			if (total <= budget || forceAllLevel0)
			{
				break;
			}
			b *= 1.6;
			res.BudgetForced = true;
			if (attempt == 23)
			{
				res.OverBudget = true;
			}
		}
		Dictionary<string, int> meshOf = new Dictionary<string, int>();
		for (int i = 0; i < n; i++)
		{
			SceneInstance inst = scene.Instances[i];
			SceneMesh m = scene.Meshes[inst.Mesh];
			int lv = level[i];
			int newIndex;
			string key = inst.Mesh.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + lv.ToString(System.Globalization.CultureInfo.InvariantCulture);
			if (!meshOf.TryGetValue(key, out newIndex))
			{
				SceneMesh lm = BuildLevel(m, lv, o);
				newIndex = o.AddMesh(lm);
				meshOf[key] = newIndex;
			}
			o.AddInstance(newIndex, inst.Transform, inst.Name, inst.Source);
			int after = o.Meshes[newIndex].TriangleCount;
			res.TrianglesAfter += after;
			res.CountPerLevel[lv]++;
			res.Rows.Add(new LodRow { Source = inst.Source, Name = inst.Name, Kind = m.Kind, Level = lv, Distance = dist[i], TrianglesBefore = tris[i], TrianglesAfter = after });
		}
		res.Scene = o;
		return res;
	}

	private static long EstimateTriangles(int t, int level)
	{
		switch (level)
		{
			case 0: return t;
			case 1: return Math.Max(12, t / 4);
			case 2: return Math.Max(12, t / 16);
			default: return 120;
		}
	}

	private static SceneMesh BuildLevel(SceneMesh m, int level, RenderScene o)
	{
		if (level == 0)
		{
			return m;
		}
		m.Bounds(out V3 lo, out V3 hi);
		double size = (hi - lo).Length;
		if (level == 3)
		{
			int trunk = FindMaterialByName(o, "bark", m);
			int crown = FindMaterialByName(o, "leaf", m);
			SceneMesh p = MeshSimplifier.Proxy(m, trunk, crown);
			return p;
		}
		double cell = size * (level == 1 ? 0.012 : 0.04);
		SceneMesh c = MeshSimplifier.Cluster(m, cell);
		if (c.TriangleCount < 4 && m.TriangleCount >= 4)
		{
			c = MeshSimplifier.Cluster(m, cell * 0.4);
		}
		c.Lod = level;
		c.Kind = m.Kind;
		return c;
	}

	private static int FindMaterialByName(RenderScene o, string part, SceneMesh m)
	{
		foreach (int mi in m.TriMaterial)
		{
			if (mi >= 0 && mi < o.Materials.Count && o.Materials[mi].Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return mi;
			}
		}
		return m.TriMaterial.Length > 0 ? m.TriMaterial[0] : 0;
	}
}
