using System;
using System.Collections.Generic;
using System.Threading;
using Terra.Flora;

namespace Terra.Render;

/// <summary>A hit of a ray with the scene.</summary>
public struct RtHit
{
	public double T;

	public int Tri;

	/// <summary>Barycentric weights of the second and third vertex.</summary>
	public double U;

	public double V;
}

/// <summary>Per-thread scratch space of the BVH traversal.</summary>
public sealed class RtStack
{
	public readonly int[] Nodes = new int[96];
}

/// <summary>
/// The scene flattened for ray tracing: world-space vertices (float), a bounding volume hierarchy built with the binned surface area heuristic, per-vertex normals, uvs and snow,
/// and a material index per triangle. Built once, then read by many threads.
/// </summary>
public sealed class RtScene
{
	private struct Node
	{
		public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;

		/// <summary>Interior: index of the first child (the second is the next node). Leaf: index of the first triangle in the ordered list.</summary>
		public int A;

		/// <summary>0 for an interior node, else the number of triangles.</summary>
		public int Count;
	}

	private Node[] _nodes;

	private int _nodeCount;

	private int[] _order;

	public float[] P { get; private set; }

	public float[] N { get; private set; }

	public float[] Uv { get; private set; }

	public float[] Snow { get; private set; }

	public int[] Idx { get; private set; }

	public int[] Mat { get; private set; }

	public IReadOnlyList<SceneMaterial> Materials { get; private set; }

	public IReadOnlyList<SceneTexture> Textures { get; private set; }

	public int TriangleCount => Idx.Length / 3;

	public int VertexCount => P.Length / 3;

	public V3 Min { get; private set; }

	public V3 Max { get; private set; }

	/// <summary>Radius of the bounding sphere.</summary>
	public double Radius { get; private set; }

	public V3 Centre => (Min + Max) * 0.5;

	/// <summary>Distance by which rays are moved off surfaces.</summary>
	public double Epsilon { get; private set; }

	private bool[] _cutout;

	private CutoutKind[] _cutKind;

	/// <summary>Flattens a scene (all instances, in world coordinates) and builds the hierarchy. Honours cancellation.</summary>
	public static RtScene Build(RenderScene scene, CancellationToken cancel = default(CancellationToken))
	{
		RtScene r = new RtScene();
		r.Materials = scene.Materials.ToArray();
		r.Textures = scene.Textures.ToArray();
		long nv = 0, nt = 0;
		bool anyUv = false, anySnow = false;
		foreach (SceneInstance inst in scene.Instances)
		{
			SceneMesh m = scene.Meshes[inst.Mesh];
			nv += m.VertexCount;
			nt += m.TriangleCount;
			anyUv |= m.Uv != null;
			anySnow |= m.Snow != null;
		}
		if (nv > 400000000L || nt > 200000000L)
		{
			throw new InvalidOperationException("The scene has too many triangles for the ray tracer.");
		}
		int vcount = (int)nv, tcount = (int)nt;
		r.P = new float[vcount * 3];
		r.N = new float[vcount * 3];
		r.Uv = anyUv ? new float[vcount * 2] : null;
		r.Snow = anySnow ? new float[vcount] : null;
		r.Idx = new int[tcount * 3];
		r.Mat = new int[tcount];
		int vo = 0, to = 0;
		int matMax = Math.Max(0, scene.Materials.Count - 1);
		foreach (SceneInstance inst in scene.Instances)
		{
			cancel.ThrowIfCancellationRequested();
			SceneMesh m = scene.Meshes[inst.Mesh];
			if (m.VertexCount == 0 || m.TriangleCount == 0)
			{
				continue;
			}
			float[] nrm = m.EnsureNormals();
			Mat4 xf = inst.Transform;
			bool flip = xf.Determinant3 < 0.0;
			for (int i = 0; i < m.VertexCount; i++)
			{
				V3 p = xf.Point(new V3(m.Pos[3 * i], m.Pos[3 * i + 1], m.Pos[3 * i + 2]));
				V3 n = xf.Normal(new V3(nrm[3 * i], nrm[3 * i + 1], nrm[3 * i + 2])).Unit();
				if (flip)
				{
					n = -n;
				}
				int o = (vo + i) * 3;
				r.P[o] = (float)p.X;
				r.P[o + 1] = (float)p.Y;
				r.P[o + 2] = (float)p.Z;
				r.N[o] = (float)n.X;
				r.N[o + 1] = (float)n.Y;
				r.N[o + 2] = (float)n.Z;
				if (r.Uv != null && m.Uv != null)
				{
					r.Uv[(vo + i) * 2] = m.Uv[2 * i];
					r.Uv[(vo + i) * 2 + 1] = m.Uv[2 * i + 1];
				}
				if (r.Snow != null && m.Snow != null)
				{
					r.Snow[vo + i] = m.Snow[i];
				}
			}
			for (int t = 0; t < m.TriangleCount; t++)
			{
				int a = m.Indices[3 * t] + vo, b = m.Indices[3 * t + 1] + vo, c = m.Indices[3 * t + 2] + vo;
				if (flip)
				{
					int tmp = b;
					b = c;
					c = tmp;
				}
				r.Idx[3 * (to + t)] = a;
				r.Idx[3 * (to + t) + 1] = b;
				r.Idx[3 * (to + t) + 2] = c;
				int mt = t < m.TriMaterial.Length ? m.TriMaterial[t] : 0;
				r.Mat[to + t] = Math.Max(0, Math.Min(matMax, mt));
			}
			vo += m.VertexCount;
			to += m.TriangleCount;
		}
		r._cutout = new bool[scene.Materials.Count];
		r._cutKind = new CutoutKind[scene.Materials.Count];
		for (int i = 0; i < scene.Materials.Count; i++)
		{
			r._cutKind[i] = scene.Materials[i].Cutout;
			r._cutout[i] = scene.Materials[i].Cutout != CutoutKind.None;
		}
		r.BuildBvh(cancel);
		return r;
	}

	private void BuildBvh(CancellationToken cancel)
	{
		int n = TriangleCount;
		_order = new int[n];
		for (int i = 0; i < n; i++)
		{
			_order[i] = i;
		}
		float[] cx = new float[n], cy = new float[n], cz = new float[n];
		float[] bx0 = new float[n], by0 = new float[n], bz0 = new float[n], bx1 = new float[n], by1 = new float[n], bz1 = new float[n];
		float gx0 = float.MaxValue, gy0 = float.MaxValue, gz0 = float.MaxValue, gx1 = float.MinValue, gy1 = float.MinValue, gz1 = float.MinValue;
		for (int t = 0; t < n; t++)
		{
			int a = Idx[3 * t] * 3, b = Idx[3 * t + 1] * 3, c = Idx[3 * t + 2] * 3;
			float x0 = Math.Min(P[a], Math.Min(P[b], P[c])), x1 = Math.Max(P[a], Math.Max(P[b], P[c]));
			float y0 = Math.Min(P[a + 1], Math.Min(P[b + 1], P[c + 1])), y1 = Math.Max(P[a + 1], Math.Max(P[b + 1], P[c + 1]));
			float z0 = Math.Min(P[a + 2], Math.Min(P[b + 2], P[c + 2])), z1 = Math.Max(P[a + 2], Math.Max(P[b + 2], P[c + 2]));
			bx0[t] = x0;
			by0[t] = y0;
			bz0[t] = z0;
			bx1[t] = x1;
			by1[t] = y1;
			bz1[t] = z1;
			cx[t] = 0.5f * (x0 + x1);
			cy[t] = 0.5f * (y0 + y1);
			cz[t] = 0.5f * (z0 + z1);
			gx0 = Math.Min(gx0, x0);
			gy0 = Math.Min(gy0, y0);
			gz0 = Math.Min(gz0, z0);
			gx1 = Math.Max(gx1, x1);
			gy1 = Math.Max(gy1, y1);
			gz1 = Math.Max(gz1, z1);
		}
		if (n == 0)
		{
			gx0 = gy0 = gz0 = -0.5f;
			gx1 = gy1 = gz1 = 0.5f;
		}
		Min = new V3(gx0, gy0, gz0);
		Max = new V3(gx1, gy1, gz1);
		Radius = Math.Max(1e-3, 0.5 * (Max - Min).Length);
		Epsilon = Math.Max(1e-5, Radius * 2e-6);
		_nodes = new Node[Math.Max(2, 2 * n + 1)];
		_nodeCount = 1;
		const int bins = 16;
		float[] binMin = new float[bins * 3 * 2];
		int[] binCount = new int[bins];
		Stack<int[]> work = new Stack<int[]>();
		_nodes[0] = new Node { MinX = gx0, MinY = gy0, MinZ = gz0, MaxX = gx1, MaxY = gy1, MaxZ = gz1 };
		work.Push(new[] { 0, 0, n });
		int guard = 0;
		while (work.Count > 0)
		{
			if ((++guard & 1023) == 0)
			{
				cancel.ThrowIfCancellationRequested();
			}
			int[] job = work.Pop();
			int ni = job[0], first = job[1], count = job[2];
			Node node = _nodes[ni];
			if (count <= 4)
			{
				node.A = first;
				node.Count = count;
				_nodes[ni] = node;
				continue;
			}
			float ex = node.MaxX - node.MinX, ey = node.MaxY - node.MinY, ez = node.MaxZ - node.MinZ;
			int axis = ex >= ey && ex >= ez ? 0 : (ey >= ez ? 1 : 2);
			float[] cc = axis == 0 ? cx : (axis == 1 ? cy : cz);
			float cmin = float.MaxValue, cmax = float.MinValue;
			for (int i = first; i < first + count; i++)
			{
				float v = cc[_order[i]];
				cmin = Math.Min(cmin, v);
				cmax = Math.Max(cmax, v);
			}
			int mid;
			if (!(cmax > cmin))
			{
				mid = first + count / 2;
			}
			else
			{
				float[][] bb = new float[bins][];
				Array.Clear(binCount, 0, bins);
				float scale = bins / (cmax - cmin) * 0.99999f;
				for (int i = 0; i < bins; i++)
				{
					bb[i] = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
				}
				for (int i = first; i < first + count; i++)
				{
					int t = _order[i];
					int b = Math.Min(bins - 1, (int)((cc[t] - cmin) * scale));
					binCount[b]++;
					float[] q = bb[b];
					q[0] = Math.Min(q[0], bx0[t]);
					q[1] = Math.Min(q[1], by0[t]);
					q[2] = Math.Min(q[2], bz0[t]);
					q[3] = Math.Max(q[3], bx1[t]);
					q[4] = Math.Max(q[4], by1[t]);
					q[5] = Math.Max(q[5], bz1[t]);
				}
				float[] rightArea = new float[bins];
				int[] rightCount = new int[bins];
				float[] run = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
				int rc = 0;
				for (int b = bins - 1; b >= 1; b--)
				{
					if (binCount[b] > 0)
					{
						Grow(run, bb[b]);
					}
					rc += binCount[b];
					rightCount[b] = rc;
					rightArea[b] = rc > 0 ? Area(run) : 0f;
				}
				float[] left = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
				int lc = 0;
				float best = float.MaxValue;
				int bestSplit = -1;
				for (int b = 0; b < bins - 1; b++)
				{
					if (binCount[b] > 0)
					{
						Grow(left, bb[b]);
					}
					lc += binCount[b];
					if (lc == 0 || rightCount[b + 1] == 0)
					{
						continue;
					}
					float cost = lc * Area(left) + rightCount[b + 1] * rightArea[b + 1];
					if (cost < best)
					{
						best = cost;
						bestSplit = b;
					}
				}
				if (bestSplit < 0)
				{
					mid = first + count / 2;
				}
				else
				{
					int i = first, j = first + count - 1;
					while (i <= j)
					{
						int t = _order[i];
						int b = Math.Min(bins - 1, (int)((cc[t] - cmin) * scale));
						if (b <= bestSplit)
						{
							i++;
						}
						else
						{
							_order[i] = _order[j];
							_order[j] = t;
							j--;
						}
					}
					mid = i;
					if (mid == first || mid == first + count)
					{
						mid = first + count / 2;
					}
				}
			}
			int l = _nodeCount;
			_nodeCount += 2;
			node.A = l;
			node.Count = 0;
			_nodes[ni] = node;
			for (int side = 0; side < 2; side++)
			{
				int s0 = side == 0 ? first : mid, s1 = side == 0 ? mid : first + count;
				float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
				for (int i = s0; i < s1; i++)
				{
					int t = _order[i];
					x0 = Math.Min(x0, bx0[t]);
					y0 = Math.Min(y0, by0[t]);
					z0 = Math.Min(z0, bz0[t]);
					x1 = Math.Max(x1, bx1[t]);
					y1 = Math.Max(y1, by1[t]);
					z1 = Math.Max(z1, bz1[t]);
				}
				_nodes[l + side] = new Node { MinX = x0, MinY = y0, MinZ = z0, MaxX = x1, MaxY = y1, MaxZ = z1 };
				work.Push(new[] { l + side, s0, s1 - s0 });
			}
		}
		// reorder the triangles so that leaves read contiguous memory
		int[] idx2 = new int[Idx.Length];
		int[] mat2 = new int[Mat.Length];
		for (int i = 0; i < n; i++)
		{
			int t = _order[i];
			idx2[3 * i] = Idx[3 * t];
			idx2[3 * i + 1] = Idx[3 * t + 1];
			idx2[3 * i + 2] = Idx[3 * t + 2];
			mat2[i] = Mat[t];
		}
		Idx = idx2;
		Mat = mat2;
		_order = null;
	}

	private static void Grow(float[] a, float[] b)
	{
		a[0] = Math.Min(a[0], b[0]);
		a[1] = Math.Min(a[1], b[1]);
		a[2] = Math.Min(a[2], b[2]);
		a[3] = Math.Max(a[3], b[3]);
		a[4] = Math.Max(a[4], b[4]);
		a[5] = Math.Max(a[5], b[5]);
	}

	private static float Area(float[] a)
	{
		float x = a[3] - a[0], y = a[4] - a[1], z = a[5] - a[2];
		return 2f * (x * y + y * z + z * x);
	}

	/// <summary>The nearest hit with t in (tMin, tMax). Cut-out materials are alpha tested.</summary>
	public bool Closest(V3 o, V3 d, double tMin, double tMax, RtStack st, out RtHit hit)
	{
		hit = new RtHit { T = tMax, Tri = -1 };
		if (TriangleCount == 0)
		{
			return false;
		}
		double ix = 1.0 / (d.X == 0.0 ? 1e-30 : d.X), iy = 1.0 / (d.Y == 0.0 ? 1e-30 : d.Y), iz = 1.0 / (d.Z == 0.0 ? 1e-30 : d.Z);
		int[] stack = st.Nodes;
		int sp = 0;
		int cur = 0;
		bool found = false;
		double best = tMax;
		while (true)
		{
			Node nd = _nodes[cur];
			if (BoxHit(ref nd, o, ix, iy, iz, tMin, best))
			{
				if (nd.Count == 0)
				{
					int l = nd.A;
					Node n0 = _nodes[l], n1 = _nodes[l + 1];
					double t0 = BoxEntry(ref n0, o, ix, iy, iz, tMin, best);
					double t1 = BoxEntry(ref n1, o, ix, iy, iz, tMin, best);
					if (t0 <= t1)
					{
						if (t1 < double.MaxValue)
						{
							stack[sp++] = l + 1;
						}
						if (t0 < double.MaxValue)
						{
							cur = l;
							continue;
						}
					}
					else
					{
						if (t0 < double.MaxValue)
						{
							stack[sp++] = l;
						}
						if (t1 < double.MaxValue)
						{
							cur = l + 1;
							continue;
						}
					}
				}
				else
				{
					int end = nd.A + nd.Count;
					for (int ti = nd.A; ti < end; ti++)
					{
						if (Triangle(ti, o, d, tMin, best, out double t, out double u, out double v))
						{
							if (_cutout[Mat[ti]] && !CutoutPasses(ti, u, v))
							{
								continue;
							}
							best = t;
							hit.T = t;
							hit.Tri = ti;
							hit.U = u;
							hit.V = v;
							found = true;
						}
					}
				}
			}
			if (sp == 0)
			{
				break;
			}
			cur = stack[--sp];
		}
		return found;
	}

	/// <summary>True when anything blocks the ray in (tMin, tMax).</summary>
	public bool Occluded(V3 o, V3 d, double tMin, double tMax, RtStack st)
	{
		return Closest(o, d, tMin, tMax, st, out _);
	}

	private static bool BoxHit(ref Node n, V3 o, double ix, double iy, double iz, double tMin, double tMax)
	{
		double t0 = (n.MinX - o.X) * ix, t1 = (n.MaxX - o.X) * ix;
		double lo = Math.Min(t0, t1), hi = Math.Max(t0, t1);
		t0 = (n.MinY - o.Y) * iy;
		t1 = (n.MaxY - o.Y) * iy;
		lo = Math.Max(lo, Math.Min(t0, t1));
		hi = Math.Min(hi, Math.Max(t0, t1));
		t0 = (n.MinZ - o.Z) * iz;
		t1 = (n.MaxZ - o.Z) * iz;
		lo = Math.Max(lo, Math.Min(t0, t1));
		hi = Math.Min(hi, Math.Max(t0, t1));
		return hi >= Math.Max(lo, tMin) && lo <= tMax;
	}

	private static double BoxEntry(ref Node n, V3 o, double ix, double iy, double iz, double tMin, double tMax)
	{
		double t0 = (n.MinX - o.X) * ix, t1 = (n.MaxX - o.X) * ix;
		double lo = Math.Min(t0, t1), hi = Math.Max(t0, t1);
		t0 = (n.MinY - o.Y) * iy;
		t1 = (n.MaxY - o.Y) * iy;
		lo = Math.Max(lo, Math.Min(t0, t1));
		hi = Math.Min(hi, Math.Max(t0, t1));
		t0 = (n.MinZ - o.Z) * iz;
		t1 = (n.MaxZ - o.Z) * iz;
		lo = Math.Max(lo, Math.Min(t0, t1));
		hi = Math.Min(hi, Math.Max(t0, t1));
		if (hi >= Math.Max(lo, tMin) && lo <= tMax)
		{
			return Math.Max(lo, tMin);
		}
		return double.MaxValue;
	}

	private bool Triangle(int ti, V3 o, V3 d, double tMin, double tMax, out double t, out double u, out double v)
	{
		int a = Idx[3 * ti] * 3, b = Idx[3 * ti + 1] * 3, c = Idx[3 * ti + 2] * 3;
		double e1x = P[b] - P[a], e1y = P[b + 1] - P[a + 1], e1z = P[b + 2] - P[a + 2];
		double e2x = P[c] - P[a], e2y = P[c + 1] - P[a + 1], e2z = P[c + 2] - P[a + 2];
		double px = d.Y * e2z - d.Z * e2y, py = d.Z * e2x - d.X * e2z, pz = d.X * e2y - d.Y * e2x;
		double det = e1x * px + e1y * py + e1z * pz;
		t = u = v = 0;
		if (det > -1e-18 && det < 1e-18)
		{
			return false;
		}
		double inv = 1.0 / det;
		double tx = o.X - P[a], ty = o.Y - P[a + 1], tz = o.Z - P[a + 2];
		u = (tx * px + ty * py + tz * pz) * inv;
		if (u < 0.0 || u > 1.0)
		{
			return false;
		}
		double qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
		v = (d.X * qx + d.Y * qy + d.Z * qz) * inv;
		if (v < 0.0 || u + v > 1.0)
		{
			return false;
		}
		t = (e2x * qx + e2y * qy + e2z * qz) * inv;
		return t > tMin && t < tMax;
	}

	private bool CutoutPasses(int ti, double u, double v)
	{
		if (Uv == null)
		{
			return true;
		}
		int a = Idx[3 * ti], b = Idx[3 * ti + 1], c = Idx[3 * ti + 2];
		double w = 1.0 - u - v;
		double s = w * Uv[2 * a] + u * Uv[2 * b] + v * Uv[2 * c];
		double q = w * Uv[2 * a + 1] + u * Uv[2 * b + 1] + v * Uv[2 * c + 1];
		return Coverage(_cutKind[Mat[ti]], s, q) >= 0.5;
	}

	public static double Coverage(CutoutKind kind, double u, double v)
	{
		u -= Math.Floor(u);
		v -= Math.Floor(v);
		switch (kind)
		{
			case CutoutKind.BroadLeaf:
				return LeafTexture.Coverage(LeafKind.Broad, u, v);
			case CutoutKind.Needle:
				return LeafTexture.Coverage(LeafKind.Needle, u, v);
			case CutoutKind.Frond:
				return LeafTexture.Coverage(LeafKind.Frond, u, v);
			default:
				return 1.0;
		}
	}

	/// <summary>Unit geometric normal of a triangle (right-hand rule on its index order).</summary>
	public V3 GeometricNormal(int ti)
	{
		int a = Idx[3 * ti] * 3, b = Idx[3 * ti + 1] * 3, c = Idx[3 * ti + 2] * 3;
		V3 e1 = new V3(P[b] - P[a], P[b + 1] - P[a + 1], P[b + 2] - P[a + 2]);
		V3 e2 = new V3(P[c] - P[a], P[c + 1] - P[a + 1], P[c + 2] - P[a + 2]);
		return V3.Cross(e1, e2).Unit();
	}

	public V3 Vertex(int vi)
	{
		return new V3(P[3 * vi], P[3 * vi + 1], P[3 * vi + 2]);
	}
}
