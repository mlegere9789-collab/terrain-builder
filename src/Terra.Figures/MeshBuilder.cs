using System;
using System.Collections.Generic;

namespace Terra.Figures;

/// <summary>One elliptical cross-section of a tube: centre, two orthonormal axes and the two half-widths.</summary>
internal sealed class Ring
{
	public V3 C;

	public V3 Ex;

	public V3 Ey;

	public double Ax;

	public double Ay;

	/// <summary>Optional multiplicative shape (1 = plain ellipse) as a function of the angle around the ring.</summary>
	public Func<double, double> Shape;

	public Ring Copy() => new Ring { C = C, Ex = Ex, Ey = Ey, Ax = Ax, Ay = Ay, Shape = Shape };
}

/// <summary>Builds closed shells out of rings, with welded smooth normals and a metric UV atlas.</summary>
internal sealed class MeshBuilder
{
	private sealed class ShellRec
	{
		public string Name;
		public bool Open;
		public int FirstTri;
		public int TriCount;
		public int FirstVert;
		public int VertCount;
		public double W;
		public double H;
		public double U0, V0, U1, V1;
	}

	private readonly List<V3> _pos = new List<V3>();
	private readonly List<double> _u = new List<double>();
	private readonly List<double> _v = new List<double>();
	private readonly List<int> _tri = new List<int>();
	private readonly List<int> _triMat = new List<int>();
	private readonly List<int> _triShell = new List<int>();
	private readonly List<ShellRec> _shells = new List<ShellRec>();
	private readonly List<MaterialInfo> _mats = new List<MaterialInfo>();
	private readonly Dictionary<string, int> _matIndex = new Dictionary<string, int>();
	private ShellRec _cur;

	public int Material(string key, int rgb, double roughness = 0.7, double metallic = 0.0, double opacity = 1.0)
	{
		if (_matIndex.TryGetValue(key, out int i))
		{
			return i;
		}
		_mats.Add(new MaterialInfo { Key = key, Rgb = rgb & 0xFFFFFF, Roughness = roughness, Metallic = metallic, Opacity = opacity });
		_matIndex[key] = _mats.Count - 1;
		return _mats.Count - 1;
	}

	public int ShellCount => _shells.Count;

	public void BeginShell(string name, bool open = false)
	{
		_cur = new ShellRec { Name = name, Open = open, FirstTri = _tri.Count / 3, FirstVert = _pos.Count };
		_shells.Add(_cur);
	}

	public void EndShell(double rectW, double rectH)
	{
		_cur.TriCount = _tri.Count / 3 - _cur.FirstTri;
		_cur.VertCount = _pos.Count - _cur.FirstVert;
		_cur.W = Math.Max(rectW, 1e-4);
		_cur.H = Math.Max(rectH, 1e-4);
		_cur = null;
	}

	private int AddVertex(V3 p, double u, double v)
	{
		_pos.Add(p);
		_u.Add(u);
		_v.Add(v);
		return _pos.Count - 1;
	}

	private void AddTri(int a, int b, int c, int mat)
	{
		_tri.Add(a);
		_tri.Add(b);
		_tri.Add(c);
		_triMat.Add(mat);
		_triShell.Add(_shells.Count - 1);
	}

	/// <summary>
	/// Sweeps the rings into a tube. <paramref name="mat"/> chooses the material of the quad between ring i and i+1 at angular segment k.
	/// A cap closes an end with a fan to <paramref name="startApex"/>/<paramref name="endApex"/> (or the ring centre when null).
	/// Rings that share a position (hems, steps) are allowed: the band between them is the step surface.
	/// </summary>
	public void Tube(string name, IList<Ring> rings, int seg, Func<int, int, int> mat, bool capStart, bool capEnd, V3? startApex = null, V3? endApex = null, bool open = false)
	{
		BeginShell(name, open);
		int n = rings.Count;
		// arc length of the centre line
		double[] arc = new double[n];
		for (int i = 1; i < n; i++)
		{
			arc[i] = arc[i - 1] + V3.Distance(rings[i].C, rings[i - 1].C);
		}
		double total = Math.Max(arc[n - 1], 1e-6);
		double circ = 0;
		for (int i = 0; i < n; i++)
		{
			circ += EllipseCircumference(rings[i].Ax, rings[i].Ay);
		}
		circ /= n;
		// extend the rectangle for the cap areas so texel density stays even
		double capLen = 0;
		if (capStart)
		{
			capLen += 0.5 * Math.Max(rings[0].Ax, rings[0].Ay);
		}
		if (capEnd)
		{
			capLen += 0.5 * Math.Max(rings[n - 1].Ax, rings[n - 1].Ay);
		}
		double rectH = total + capLen;
		double vOff = capStart ? 0.5 * Math.Max(rings[0].Ax, rings[0].Ay) / Math.Max(rectH, 1e-9) : 0;
		// tube direction versus ring orientation decides the winding
		V3 t = (rings[n - 1].C - rings[0].C);
		if (t.LengthSquared < 1e-14)
		{
			t = rings[n - 1].C - rings[0].C + V3.Cross(rings[0].Ex, rings[0].Ey) * 1e-6;
		}
		double sgn = V3.Dot(V3.Cross(rings[0].Ex, rings[0].Ey), t);
		bool flip = sgn < 0;
		int[][] vi = new int[n][];
		for (int i = 0; i < n; i++)
		{
			vi[i] = new int[seg + 1];
			double v = vOff + (arc[i] / Math.Max(rectH, 1e-9));
			for (int k = 0; k <= seg; k++)
			{
				int kk = k % seg;
				vi[i][k] = AddVertex(RingPoint(rings[i], kk, seg), (double)k / seg, v);
			}
		}
		for (int i = 0; i + 1 < n; i++)
		{
			for (int k = 0; k < seg; k++)
			{
				int m = mat(i, k);
				int a = vi[i][k], b = vi[i][k + 1], c = vi[i + 1][k], d = vi[i + 1][k + 1];
				if (!flip)
				{
					AddTri(a, b, c, m);
					AddTri(b, d, c, m);
				}
				else
				{
					AddTri(a, c, b, m);
					AddTri(b, c, d, m);
				}
			}
		}
		if (capStart)
		{
			V3 apex = startApex ?? rings[0].C;
			int[] rim = new int[seg + 1];
			for (int k = 0; k <= seg; k++)
			{
				rim[k] = AddVertex(_pos[vi[0][k]], (double)k / seg, vOff);
			}
			for (int k = 0; k < seg; k++)
			{
				int ap = AddVertex(apex, (k + 0.5) / seg, 0.0);
				int m = mat(0, k);
				// the start cap faces against the tube direction
				if (!flip)
				{
					AddTri(rim[k], ap, rim[k + 1], m);
				}
				else
				{
					AddTri(rim[k], rim[k + 1], ap, m);
				}
			}
		}
		if (capEnd)
		{
			V3 apex = endApex ?? rings[n - 1].C;
			int[] rim = new int[seg + 1];
			double vEnd = vOff + total / Math.Max(rectH, 1e-9);
			for (int k = 0; k <= seg; k++)
			{
				rim[k] = AddVertex(_pos[vi[n - 1][k]], (double)k / seg, vEnd);
			}
			for (int k = 0; k < seg; k++)
			{
				int ap = AddVertex(apex, (k + 0.5) / seg, 1.0);
				int m = mat(n - 2 >= 0 ? n - 2 : 0, k);
				if (!flip)
				{
					AddTri(rim[k], rim[k + 1], ap, m);
				}
				else
				{
					AddTri(rim[k], ap, rim[k + 1], m);
				}
			}
		}
		EndShell(circ, rectH);
	}

	public static double EllipseCircumference(double a, double b)
	{
		double h = (a - b) * (a - b) / Math.Max((a + b) * (a + b), 1e-18);
		return Math.PI * (a + b) * (1 + 3 * h / (10 + Math.Sqrt(4 - 3 * h)));
	}

	public static V3 RingPoint(Ring r, int k, int seg)
	{
		double phi = 2 * Math.PI * k / seg;
		double c = Math.Cos(phi);
		double s = Math.Sin(phi);
		double f = r.Shape == null ? 1.0 : r.Shape(phi);
		return r.C + r.Ex * (r.Ax * c * f) + r.Ey * (r.Ay * s * f);
	}

	/// <summary>Oriented box as one shell; the six faces are unwrapped in a 3 x 2 grid.</summary>
	public void Box(string name, V3 centre, Q rot, double hx, double hy, double hz, int mat)
	{
		BeginShell(name);
		V3[] ax = { rot.Rotate(V3.UnitX), rot.Rotate(V3.UnitY), rot.Rotate(V3.UnitZ) };
		double[] h = { hx, hy, hz };
		for (int f = 0; f < 6; f++)
		{
			int a = f / 2;
			int sgn = (f % 2 == 0) ? 1 : -1;
			int b = (a + 1) % 3;
			int c = (a + 2) % 3;
			V3 n = ax[a] * sgn;
			V3 u = ax[b];
			V3 v = ax[c];
			double hu = h[b];
			double hv = h[c];
			if (V3.Dot(V3.Cross(u, v), n) < 0)
			{
				V3 tmp = u;
				u = v;
				v = tmp;
				double th = hu;
				hu = hv;
				hv = th;
			}
			AddQuad(centre + n * h[a], u, v, hu, hv, mat, f);
		}
		double l = 2 * Math.Max(hx, Math.Max(hy, hz));
		EndShell(3 * l, 2 * l);
	}

	private void AddQuad(V3 c, V3 u, V3 v, double hu, double hv, int mat, int face)
	{
		double u0 = (face % 3) / 3.0, v0 = (face / 3) * 0.5;
		int p0 = AddVertex(c - u * hu - v * hv, u0, v0);
		int p1 = AddVertex(c + u * hu - v * hv, u0 + 1 / 3.0, v0);
		int p2 = AddVertex(c + u * hu + v * hv, u0 + 1 / 3.0, v0 + 0.5);
		int p3 = AddVertex(c - u * hu + v * hv, u0, v0 + 0.5);
		AddTri(p0, p1, p2, mat);
		AddTri(p0, p2, p3, mat);
	}

	public FigureMesh Build()
	{
		FigureMesh mesh = new FigureMesh();
		foreach (MaterialInfo m in _mats)
		{
			mesh.Materials.Add(m);
		}
		// fix orientation shell by shell
		for (int s = 0; s < _shells.Count; s++)
		{
			ShellRec sh = _shells[s];
			if (sh.Open || sh.TriCount == 0)
			{
				continue;
			}
			double vol = 0;
			for (int t = sh.FirstTri; t < sh.FirstTri + sh.TriCount; t++)
			{
				V3 a = _pos[_tri[t * 3]], b = _pos[_tri[t * 3 + 1]], c = _pos[_tri[t * 3 + 2]];
				vol += V3.Dot(a, V3.Cross(b, c));
			}
			if (vol < 0)
			{
				for (int t = sh.FirstTri; t < sh.FirstTri + sh.TriCount; t++)
				{
					int tmp = _tri[t * 3 + 1];
					_tri[t * 3 + 1] = _tri[t * 3 + 2];
					_tri[t * 3 + 2] = tmp;
				}
			}
		}
		PackAtlas();
		for (int i = 0; i < _pos.Count; i++)
		{
			mesh.Vertices.Add(_pos[i].X);
			mesh.Vertices.Add(_pos[i].Y);
			mesh.Vertices.Add(_pos[i].Z);
		}
		// UV: local rectangle -> atlas
		int[] vShell = new int[_pos.Count];
		for (int s = 0; s < _shells.Count; s++)
		{
			ShellRec sh = _shells[s];
			for (int i = sh.FirstVert; i < sh.FirstVert + sh.VertCount; i++)
			{
				vShell[i] = s;
			}
		}
		for (int i = 0; i < _pos.Count; i++)
		{
			ShellRec sh = _shells[vShell[i]];
			mesh.Uv.Add(sh.U0 + (sh.U1 - sh.U0) * M.Clamp(_u[i], 0, 1));
			mesh.Uv.Add(sh.V0 + (sh.V1 - sh.V0) * M.Clamp(_v[i], 0, 1));
		}
		mesh.Triangles.AddRange(_tri);
		mesh.TriangleMaterial.AddRange(_triMat);
		mesh.TriangleShell.AddRange(_triShell);
		foreach (ShellRec sh in _shells)
		{
			mesh.Shells.Add(new ShellInfo { Name = sh.Name, FirstTriangle = sh.FirstTri, TriangleCount = sh.TriCount, Open = sh.Open, RectW = sh.W, RectH = sh.H, U0 = sh.U0, V0 = sh.V0, U1 = sh.U1, V1 = sh.V1 });
		}
		ComputeNormals(mesh);
		for (int s = 0; s < mesh.Shells.Count; s++)
		{
			mesh.Shells[s].Volume = mesh.ShellVolume(s);
		}
		return mesh;
	}

	/// <summary>Shelf-packs the unwrapped rectangles at one common scale so texel density is the same on every part.</summary>
	private void PackAtlas()
	{
		int n = _shells.Count;
		if (n == 0)
		{
			return;
		}
		int[] order = new int[n];
		for (int i = 0; i < n; i++)
		{
			order[i] = i;
		}
		Array.Sort(order, (x, y) =>
		{
			int c = _shells[y].H.CompareTo(_shells[x].H);
			return c != 0 ? c : x.CompareTo(y);
		});
		double lo = 1e-4, hi = 50.0;
		const double pad = 0.003;
		for (int iter = 0; iter < 40; iter++)
		{
			double mid = 0.5 * (lo + hi);
			if (Fits(order, mid, pad, false))
			{
				lo = mid;
			}
			else
			{
				hi = mid;
			}
		}
		Fits(order, lo * 0.995, pad, true);
	}

	private bool Fits(int[] order, double scale, double pad, bool assign)
	{
		double x = 0, y = 0, rowH = 0;
		foreach (int i in order)
		{
			ShellRec s = _shells[i];
			double w = s.W * scale, h = s.H * scale;
			if (w + 2 * pad > 1.0)
			{
				return false;
			}
			if (x + w + 2 * pad > 1.0)
			{
				x = 0;
				y += rowH;
				rowH = 0;
			}
			if (y + h + 2 * pad > 1.0)
			{
				return false;
			}
			if (assign)
			{
				s.U0 = x + pad;
				s.U1 = x + pad + w;
				s.V0 = y + pad;
				s.V1 = y + pad + h;
			}
			x += w + 2 * pad;
			rowH = Math.Max(rowH, h + 2 * pad);
		}
		return true;
	}

	private void ComputeNormals(FigureMesh mesh)
	{
		int nv = _pos.Count;
		int nt = _tri.Count / 3;
		V3[] fn = new V3[nt];
		for (int t = 0; t < nt; t++)
		{
			V3 a = _pos[_tri[t * 3]], b = _pos[_tri[t * 3 + 1]], c = _pos[_tri[t * 3 + 2]];
			fn[t] = V3.Cross(b - a, c - a);
		}
		Dictionary<(long, long, long), List<int>> weld = new Dictionary<(long, long, long), List<int>>();
		int[] groupOf = new int[nv];
		List<List<int>> groups = new List<List<int>>();
		for (int i = 0; i < nv; i++)
		{
			(long, long, long) key = ((long)Math.Round(_pos[i].X * 1e6), (long)Math.Round(_pos[i].Y * 1e6), (long)Math.Round(_pos[i].Z * 1e6));
			// weld only within the same shell: include the shell in the grouping through a separate lookup
			if (!weld.TryGetValue(key, out List<int> list))
			{
				list = new List<int>();
				weld[key] = list;
			}
			list.Add(i);
		}
		// faces incident to each vertex
		List<int>[] vf = new List<int>[nv];
		for (int i = 0; i < nv; i++)
		{
			vf[i] = new List<int>(6);
		}
		for (int t = 0; t < nt; t++)
		{
			vf[_tri[t * 3]].Add(t);
			vf[_tri[t * 3 + 1]].Add(t);
			vf[_tri[t * 3 + 2]].Add(t);
		}
		int[] vShell = new int[nv];
		for (int s = 0; s < _shells.Count; s++)
		{
			for (int i = _shells[s].FirstVert; i < _shells[s].FirstVert + _shells[s].VertCount; i++)
			{
				vShell[i] = s;
			}
		}
		const double cosLimit = 0.5736; // 55 degrees
		for (int i = 0; i < nv; i++)
		{
			(long, long, long) key = ((long)Math.Round(_pos[i].X * 1e6), (long)Math.Round(_pos[i].Y * 1e6), (long)Math.Round(_pos[i].Z * 1e6));
			List<int> list = weld[key];
			V3 own = V3.Zero;
			foreach (int t in vf[i])
			{
				V3 nrm = fn[t];
				if (nrm.LengthSquared > 1e-24)
				{
					own = nrm.Normalized();
					break;
				}
			}
			V3 acc = V3.Zero;
			foreach (int j in list)
			{
				if (vShell[j] != vShell[i])
				{
					continue;
				}
				foreach (int t in vf[j])
				{
					V3 f = fn[t];
					double len = f.Length;
					if (len < 1e-12)
					{
						continue;
					}
					if (own.LengthSquared < 0.5 || V3.Dot(f / len, own) > cosLimit)
					{
						acc = acc + f;
					}
				}
			}
			V3 nn = acc.Normalized();
			if (nn.LengthSquared < 0.5)
			{
				nn = own.LengthSquared > 0.5 ? own : V3.UnitZ;
			}
			mesh.Normals.Add(nn.X);
			mesh.Normals.Add(nn.Y);
			mesh.Normals.Add(nn.Z);
		}
	}
}
