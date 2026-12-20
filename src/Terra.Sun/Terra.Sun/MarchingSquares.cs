using System;
using System.Collections.Generic;

namespace Terra.Sun;

/// <summary>Contours of a gridded field, joined into closed polygons. Deterministic: segments are ordered by cell, loops start at the lowest segment.</summary>
internal static class MarchingSquares
{
	private struct Seg
	{
		public long A, B; // endpoint keys
		public double Ax, Ay, Bx, By;
	}

	/// <summary>The contour of "shadow" = (1 - lit) >= 1 - threshold, i.e. the boundary between lit values above and below the threshold.</summary>
	public static IReadOnlyList<double[]> Trace(ShadowMap m, double threshold)
	{
		int nx = m.Nx, ny = m.Ny;
		// pad the field with "lit = 1, invalid" so that outlines close around the map edge
		int px = nx + 2, py = ny + 2;
		var f = new double[px * py];
		for (int i = 0; i < f.Length; i++)
		{
			f[i] = 1.0;
		}
		for (int iy = 0; iy < ny; iy++)
		{
			for (int ix = 0; ix < nx; ix++)
			{
				f[(iy + 1) * px + ix + 1] = m.Valid[iy * nx + ix] ? m.Lit[iy * nx + ix] : 1.0;
			}
		}
		var segs = new List<Seg>();
		double t = threshold;
		for (int iy = 0; iy < py - 1; iy++)
		{
			for (int ix = 0; ix < px - 1; ix++)
			{
				double v00 = f[iy * px + ix], v10 = f[iy * px + ix + 1], v11 = f[(iy + 1) * px + ix + 1], v01 = f[(iy + 1) * px + ix];
				int code = (v00 < t ? 1 : 0) | (v10 < t ? 2 : 0) | (v11 < t ? 4 : 0) | (v01 < t ? 8 : 0);
				if (code == 0 || code == 15)
				{
					continue;
				}
				// cell corner coordinates (centres of the padded grid cells) in model units
				double x0 = m.X0 + (ix - 0.5) * m.Cell, x1 = m.X0 + (ix + 0.5) * m.Cell;
				double y0 = m.Y0 + (iy - 0.5) * m.Cell, y1 = m.Y0 + (iy + 0.5) * m.Cell;
				// edge midpoints with linear interpolation along the edge
				Func<double, double, double> lerp = (a, b) => (t - a) / (b - a);
				double bx = x0 + lerp(v00, v10) * m.Cell, by = y0;       // bottom edge between v00 and v10
				double rx = x1, ry = y0 + lerp(v10, v11) * m.Cell;       // right edge
				double tx = x0 + lerp(v01, v11) * m.Cell, ty = y1;       // top edge
				double lx = x0, ly = y0 + lerp(v00, v01) * m.Cell;       // left edge
				long kB = Key(2 * ix + 1, 2 * iy, px), kR = Key(2 * ix + 2, 2 * iy + 1, px), kT = Key(2 * ix + 1, 2 * iy + 2, px), kL = Key(2 * ix, 2 * iy + 1, px);
				// the shadow (values below the threshold) ends up on the left of every directed segment, see Add
				switch (code)
				{
					case 1: Add(segs, kL, kB, lx, ly, bx, by); break;
					case 2: Add(segs, kB, kR, bx, by, rx, ry); break;
					case 3: Add(segs, kL, kR, lx, ly, rx, ry); break;
					case 4: Add(segs, kR, kT, rx, ry, tx, ty); break;
					case 5:
						{
							double c = 0.25 * (v00 + v10 + v11 + v01);
							if (c < t) { Add(segs, kL, kT, lx, ly, tx, ty); Add(segs, kR, kB, rx, ry, bx, by); }
							else { Add(segs, kL, kB, lx, ly, bx, by); Add(segs, kR, kT, rx, ry, tx, ty); }
							break;
						}
					case 6: Add(segs, kB, kT, bx, by, tx, ty); break;
					case 7: Add(segs, kL, kT, lx, ly, tx, ty); break;
					case 8: Add(segs, kT, kL, tx, ty, lx, ly); break;
					case 9: Add(segs, kT, kB, tx, ty, bx, by); break;
					case 10:
						{
							double c = 0.25 * (v00 + v10 + v11 + v01);
							if (c < t) { Add(segs, kB, kR, bx, by, rx, ry); Add(segs, kT, kL, tx, ty, lx, ly); }
							else { Add(segs, kB, kL, bx, by, lx, ly); Add(segs, kT, kR, tx, ty, rx, ry); }
							break;
						}
					case 11: Add(segs, kT, kR, tx, ty, rx, ry); break;
					case 12: Add(segs, kR, kL, rx, ry, lx, ly); break;
					case 13: Add(segs, kR, kB, rx, ry, bx, by); break;
					case 14: Add(segs, kB, kL, bx, by, lx, ly); break;
				}
			}
		}
		return Chain(segs);
	}

	private static long Key(int x, int y, int px) => (long)y * (2L * px + 2) + x;

	private static void Add(List<Seg> list, long a, long b, double ax, double ay, double bx, double by)
	{
		// the case table above lists the segments with the shadow on their right; reversing each one puts it on the left (counter-clockwise outer loops)
		list.Add(new Seg { A = b, B = a, Ax = bx, Ay = by, Bx = ax, By = ay });
	}

	private static IReadOnlyList<double[]> Chain(List<Seg> segs)
	{
		var byStart = new Dictionary<long, List<int>>();
		for (int i = 0; i < segs.Count; i++)
		{
			if (!byStart.TryGetValue(segs[i].A, out List<int> l))
			{
				byStart[segs[i].A] = l = new List<int>();
			}
			l.Add(i);
		}
		var used = new bool[segs.Count];
		var loops = new List<double[]>();
		for (int i = 0; i < segs.Count; i++)
		{
			if (used[i])
			{
				continue;
			}
			var pts = new List<double>();
			int cur = i;
			long startKey = segs[i].A;
			while (true)
			{
				used[cur] = true;
				pts.Add(segs[cur].Ax);
				pts.Add(segs[cur].Ay);
				long next = segs[cur].B;
				if (next == startKey)
				{
					break;
				}
				int found = -1;
				if (byStart.TryGetValue(next, out List<int> cand))
				{
					foreach (int c in cand)
					{
						if (!used[c])
						{
							found = c;
							break;
						}
					}
				}
				if (found < 0)
				{
					pts.Add(segs[cur].Bx);
					pts.Add(segs[cur].By);
					break;
				}
				cur = found;
			}
			if (pts.Count >= 6)
			{
				loops.Add(pts.ToArray());
			}
		}
		return loops;
	}
}
