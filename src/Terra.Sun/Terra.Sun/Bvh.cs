using System;
using System.Collections.Generic;

namespace Terra.Sun;

/// <summary>A bounding-volume hierarchy over the triangles of one or more meshes, for fast ray queries. Built once, read-only afterwards, so any number of threads may query it.</summary>
public sealed class Bvh
{
	private sealed class Node
	{
		public double MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
		public int Left = -1, Right = -1; // child node indices, -1 for a leaf
		public int First, Count;          // leaf: range in _order
	}

	private readonly List<Node> _nodes = new List<Node>();
	private readonly double[] _tri; // 9 doubles per triangle: ax ay az bx by bz cx cy cz
	private readonly int[] _order;  // triangle ids in leaf order
	private readonly int[] _meshOf;
	private readonly int[] _localTri;

	/// <summary>Number of triangles.</summary>
	public int TriangleCount { get; }

	/// <summary>Axis-aligned bounds of everything in the tree.</summary>
	public void Bounds(out Vec3 min, out Vec3 max)
	{
		if (_nodes.Count == 0)
		{
			min = max = new Vec3(0, 0, 0);
			return;
		}
		Node r = _nodes[0];
		min = new Vec3(r.MinX, r.MinY, r.MinZ);
		max = new Vec3(r.MaxX, r.MaxY, r.MaxZ);
	}

	public Bvh(IReadOnlyList<TriMesh> meshes)
	{
		int total = 0;
		foreach (TriMesh m in meshes)
		{
			total += m.TriangleCount;
		}
		TriangleCount = total;
		_tri = new double[9 * total];
		_meshOf = new int[total];
		_localTri = new int[total];
		var cx = new double[total];
		var cy = new double[total];
		var cz = new double[total];
		int k = 0;
		for (int mi = 0; mi < meshes.Count; mi++)
		{
			TriMesh m = meshes[mi];
			for (int t = 0; t < m.TriangleCount; t++, k++)
			{
				m.Corners(t, out Vec3 a, out Vec3 b, out Vec3 c);
				_tri[9 * k] = a.X; _tri[9 * k + 1] = a.Y; _tri[9 * k + 2] = a.Z;
				_tri[9 * k + 3] = b.X; _tri[9 * k + 4] = b.Y; _tri[9 * k + 5] = b.Z;
				_tri[9 * k + 6] = c.X; _tri[9 * k + 7] = c.Y; _tri[9 * k + 8] = c.Z;
				cx[k] = (a.X + b.X + c.X) / 3.0;
				cy[k] = (a.Y + b.Y + c.Y) / 3.0;
				cz[k] = (a.Z + b.Z + c.Z) / 3.0;
				_meshOf[k] = mi;
				_localTri[k] = t;
			}
		}
		_order = new int[total];
		for (int i = 0; i < total; i++)
		{
			_order[i] = i;
		}
		if (total > 0)
		{
			Build(0, total, cx, cy, cz);
		}
	}

	private int Build(int first, int count, double[] cx, double[] cy, double[] cz)
	{
		var node = new Node { First = first, Count = count };
		int index = _nodes.Count;
		_nodes.Add(node);
		double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
		double cminX = double.MaxValue, cminY = double.MaxValue, cminZ = double.MaxValue, cmaxX = double.MinValue, cmaxY = double.MinValue, cmaxZ = double.MinValue;
		for (int i = first; i < first + count; i++)
		{
			int t = _order[i];
			for (int v = 0; v < 3; v++)
			{
				double x = _tri[9 * t + 3 * v], y = _tri[9 * t + 3 * v + 1], z = _tri[9 * t + 3 * v + 2];
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (z < minZ) minZ = z;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;
				if (z > maxZ) maxZ = z;
			}
			if (cx[t] < cminX) cminX = cx[t];
			if (cy[t] < cminY) cminY = cy[t];
			if (cz[t] < cminZ) cminZ = cz[t];
			if (cx[t] > cmaxX) cmaxX = cx[t];
			if (cy[t] > cmaxY) cmaxY = cy[t];
			if (cz[t] > cmaxZ) cmaxZ = cz[t];
		}
		node.MinX = minX; node.MinY = minY; node.MinZ = minZ; node.MaxX = maxX; node.MaxY = maxY; node.MaxZ = maxZ;
		if (count <= 4)
		{
			return index;
		}
		double ex = cmaxX - cminX, ey = cmaxY - cminY, ez = cmaxZ - cminZ;
		int axis = ex >= ey && ex >= ez ? 0 : (ey >= ez ? 1 : 2);
		double[] c = axis == 0 ? cx : (axis == 1 ? cy : cz);
		// median split (quickselect on the centroid, ties broken by triangle id so the tree is deterministic)
		int half = count / 2;
		Select(_order, first, first + count - 1, first + half, c);
		node.Left = Build(first, half, cx, cy, cz);
		node.Right = Build(first + half, count - half, cx, cy, cz);
		node.Count = 0;
		return index;
	}

	private static int Cmp(double[] c, int a, int b)
	{
		int r = c[a].CompareTo(c[b]);
		return r != 0 ? r : a.CompareTo(b);
	}

	/// <summary>Rearranges order[lo..hi] so that order[k] is the element that would be there if sorted; smaller ones before it, larger after.</summary>
	private static void Select(int[] order, int lo, int hi, int k, double[] c)
	{
		while (lo < hi)
		{
			int mid = lo + (hi - lo) / 2;
			// median of three as pivot
			if (Cmp(c, order[mid], order[lo]) < 0) { int t = order[mid]; order[mid] = order[lo]; order[lo] = t; }
			if (Cmp(c, order[hi], order[lo]) < 0) { int t = order[hi]; order[hi] = order[lo]; order[lo] = t; }
			if (Cmp(c, order[hi], order[mid]) < 0) { int t = order[hi]; order[hi] = order[mid]; order[mid] = t; }
			int pivot = order[mid];
			int i = lo, j = hi;
			while (i <= j)
			{
				while (Cmp(c, order[i], pivot) < 0) i++;
				while (Cmp(c, order[j], pivot) > 0) j--;
				if (i <= j)
				{
					int t = order[i]; order[i] = order[j]; order[j] = t;
					i++;
					j--;
				}
			}
			if (k <= j) hi = j;
			else if (k >= i) lo = i;
			else return;
		}
	}

	private static bool SlabHit(Node n, double ox, double oy, double oz, double ix, double iy, double iz, double tMax)
	{
		double t0 = 0.0, t1 = tMax;
		double a = (n.MinX - ox) * ix, b = (n.MaxX - ox) * ix;
		if (double.IsNaN(a)) a = double.NegativeInfinity;
		if (double.IsNaN(b)) b = double.PositiveInfinity;
		if (a > b) { double s = a; a = b; b = s; }
		if (a > t0) t0 = a;
		if (b < t1) t1 = b;
		if (t0 > t1) return false;
		a = (n.MinY - oy) * iy; b = (n.MaxY - oy) * iy;
		if (double.IsNaN(a)) a = double.NegativeInfinity;
		if (double.IsNaN(b)) b = double.PositiveInfinity;
		if (a > b) { double s = a; a = b; b = s; }
		if (a > t0) t0 = a;
		if (b < t1) t1 = b;
		if (t0 > t1) return false;
		a = (n.MinZ - oz) * iz; b = (n.MaxZ - oz) * iz;
		if (double.IsNaN(a)) a = double.NegativeInfinity;
		if (double.IsNaN(b)) b = double.PositiveInfinity;
		if (a > b) { double s = a; a = b; b = s; }
		if (a > t0) t0 = a;
		if (b < t1) t1 = b;
		return t0 <= t1;
	}

	/// <summary>Moller-Trumbore ray / triangle test; returns the ray parameter or a negative number for a miss. Both faces are tested.</summary>
	private double Intersect(int t, double ox, double oy, double oz, double dx, double dy, double dz)
	{
		int o = 9 * t;
		double ax = _tri[o], ay = _tri[o + 1], az = _tri[o + 2];
		double e1x = _tri[o + 3] - ax, e1y = _tri[o + 4] - ay, e1z = _tri[o + 5] - az;
		double e2x = _tri[o + 6] - ax, e2y = _tri[o + 7] - ay, e2z = _tri[o + 8] - az;
		double px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
		double det = e1x * px + e1y * py + e1z * pz;
		if (det > -1e-14 && det < 1e-14)
		{
			return -1.0;
		}
		double inv = 1.0 / det;
		double sx = ox - ax, sy = oy - ay, sz = oz - az;
		double u = (sx * px + sy * py + sz * pz) * inv;
		if (u < -1e-12 || u > 1.0 + 1e-12)
		{
			return -1.0;
		}
		double qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x;
		double v = (dx * qx + dy * qy + dz * qz) * inv;
		if (v < -1e-12 || u + v > 1.0 + 1e-12)
		{
			return -1.0;
		}
		return (e2x * qx + e2y * qy + e2z * qz) * inv;
	}

	/// <summary>True when the ray origin + t * direction hits any triangle for t in (tMin, tMax]. The direction need not be normalised (t is in units of its length).</summary>
	public bool AnyHit(Vec3 origin, Vec3 direction, double tMin, double tMax)
	{
		return Trace(origin, direction, tMin, tMax, false, out _, out _, out _);
	}

	/// <summary>The nearest hit in (tMin, tMax]; returns false for a miss.</summary>
	public bool Nearest(Vec3 origin, Vec3 direction, double tMin, double tMax, out double t, out int mesh, out int triangle)
	{
		return Trace(origin, direction, tMin, tMax, true, out t, out mesh, out triangle);
	}

	private bool Trace(Vec3 o, Vec3 d, double tMin, double tMax, bool nearest, out double bestT, out int mesh, out int triangle)
	{
		bestT = tMax;
		mesh = -1;
		triangle = -1;
		if (_nodes.Count == 0)
		{
			return false;
		}
		double ix = d.X == 0.0 ? double.PositiveInfinity : 1.0 / d.X;
		double iy = d.Y == 0.0 ? double.PositiveInfinity : 1.0 / d.Y;
		double iz = d.Z == 0.0 ? double.PositiveInfinity : 1.0 / d.Z;
		var stack = new int[64];
		int sp = 0;
		stack[sp++] = 0;
		bool hit = false;
		while (sp > 0)
		{
			Node n = _nodes[stack[--sp]];
			if (!SlabHit(n, o.X, o.Y, o.Z, ix, iy, iz, bestT))
			{
				continue;
			}
			if (n.Left < 0)
			{
				for (int i = n.First; i < n.First + n.Count; i++)
				{
					int t = _order[i];
					double h = Intersect(t, o.X, o.Y, o.Z, d.X, d.Y, d.Z);
					if (h > tMin && h <= bestT)
					{
						if (!nearest)
						{
							return true;
						}
						bestT = h;
						hit = true;
						mesh = _meshOf[t];
						triangle = _localTri[t];
					}
				}
			}
			else
			{
				stack[sp++] = n.Right;
				stack[sp++] = n.Left;
			}
		}
		return hit;
	}
}
