using System;
using System.Collections.Generic;

namespace Terra.City;

/// <summary>A regular grid of square cells in local metres.</summary>
public sealed class GridSpec
{
	public double X0 { get; }

	public double Y0 { get; }

	public double Cell { get; }

	public int Nx { get; }

	public int Ny { get; }

	public long Cells => (long)Nx * Ny;

	public GridSpec(double x0, double y0, double cell, int nx, int ny)
	{
		X0 = x0;
		Y0 = y0;
		Cell = cell;
		Nx = Math.Max(1, nx);
		Ny = Math.Max(1, ny);
	}

	public static GridSpec Cover(double x0, double y0, double x1, double y1, double cell, int pad = 1)
	{
		int nx = (int)Math.Ceiling((x1 - x0) / cell) + 1 + 2 * pad;
		int ny = (int)Math.Ceiling((y1 - y0) / cell) + 1 + 2 * pad;
		return new GridSpec(x0 - pad * cell, y0 - pad * cell, cell, nx, ny);
	}

	public int Col(double x)
	{
		return (int)Math.Floor((x - X0) / Cell);
	}

	public int Row(double y)
	{
		return (int)Math.Floor((y - Y0) / Cell);
	}

	public bool In(int c, int r)
	{
		return c >= 0 && r >= 0 && c < Nx && r < Ny;
	}

	public int Index(int c, int r)
	{
		return r * Nx + c;
	}

	public double CenterX(int c)
	{
		return X0 + (c + 0.5) * Cell;
	}

	public double CenterY(int r)
	{
		return Y0 + (r + 0.5) * Cell;
	}
}

/// <summary>Points sorted into the cells of a grid (counting sort): cell lookups without per-cell lists.</summary>
public sealed class PointGrid
{
	public GridSpec Spec { get; }

	/// <summary>Start of each cell in <see cref="Order"/> (length cells + 1).</summary>
	public int[] Start { get; }

	/// <summary>Point indices ordered by cell.</summary>
	public int[] Order { get; }

	public PointGrid(CityCloud c, GridSpec spec, Func<int, bool> include = null)
	{
		Spec = spec;
		int cells = checked((int)spec.Cells);
		int[] cellOf = new int[c.Count];
		int[] count = new int[cells + 1];
		int kept = 0;
		for (int i = 0; i < c.Count; i++)
		{
			cellOf[i] = -1;
			if (include != null && !include(i))
			{
				continue;
			}
			int col = spec.Col(c.X[i]);
			int row = spec.Row(c.Y[i]);
			if (!spec.In(col, row))
			{
				continue;
			}
			int ix = spec.Index(col, row);
			cellOf[i] = ix;
			count[ix + 1]++;
			kept++;
		}
		for (int i = 0; i < cells; i++)
		{
			count[i + 1] += count[i];
		}
		Start = count;
		Order = new int[kept];
		int[] fill = new int[cells];
		for (int i = 0; i < c.Count; i++)
		{
			int ix = cellOf[i];
			if (ix < 0)
			{
				continue;
			}
			Order[Start[ix] + fill[ix]++] = i;
		}
	}

	public int CountIn(int col, int row)
	{
		int ix = Spec.Index(col, row);
		return Start[ix + 1] - Start[ix];
	}

	/// <summary>Calls <paramref name="visit"/> for each point within <paramref name="r"/> metres of (x, y).</summary>
	public void Radius(CityCloud c, double x, double y, double r, Action<int> visit)
	{
		int c0 = Spec.Col(x - r);
		int c1 = Spec.Col(x + r);
		int r0 = Spec.Row(y - r);
		int r1 = Spec.Row(y + r);
		double r2 = r * r;
		for (int row = Math.Max(0, r0); row <= Math.Min(Spec.Ny - 1, r1); row++)
		{
			for (int col = Math.Max(0, c0); col <= Math.Min(Spec.Nx - 1, c1); col++)
			{
				int ix = Spec.Index(col, row);
				for (int k = Start[ix]; k < Start[ix + 1]; k++)
				{
					int p = Order[k];
					double dx = c.X[p] - x;
					double dy = c.Y[p] - y;
					if (dx * dx + dy * dy <= r2)
					{
						visit(p);
					}
				}
			}
		}
	}
}

/// <summary>Sliding-window minimum and maximum filters (square window, linear time).</summary>
public static class GridFilters
{
	public static float[] Erode(float[] g, int nx, int ny, int halfWindow)
	{
		return Filter(g, nx, ny, halfWindow, min: true);
	}

	public static float[] Dilate(float[] g, int nx, int ny, int halfWindow)
	{
		return Filter(g, nx, ny, halfWindow, min: false);
	}

	private static float[] Filter(float[] g, int nx, int ny, int h, bool min)
	{
		float[] tmp = new float[g.Length];
		float[] res = new float[g.Length];
		float[] line = new float[Math.Max(nx, ny)];
		float[] outLine = new float[Math.Max(nx, ny)];
		for (int r = 0; r < ny; r++)
		{
			for (int c = 0; c < nx; c++)
			{
				line[c] = g[r * nx + c];
			}
			Slide(line, outLine, nx, h, min);
			for (int c = 0; c < nx; c++)
			{
				tmp[r * nx + c] = outLine[c];
			}
		}
		for (int c = 0; c < nx; c++)
		{
			for (int r = 0; r < ny; r++)
			{
				line[r] = tmp[r * nx + c];
			}
			Slide(line, outLine, ny, h, min);
			for (int r = 0; r < ny; r++)
			{
				res[r * nx + c] = outLine[r];
			}
		}
		return res;
	}

	private static void Slide(float[] a, float[] o, int n, int h, bool min)
	{
		int[] dq = new int[n + 1];
		int head = 0;
		int tail = 0;
		int next = 0;
		for (int i = 0; i < n; i++)
		{
			int hi = Math.Min(n - 1, i + h);
			while (next <= hi)
			{
				while (tail > head && (min ? a[dq[tail - 1]] >= a[next] : a[dq[tail - 1]] <= a[next]))
				{
					tail--;
				}
				dq[tail++] = next;
				next++;
			}
			int lo = i - h;
			while (dq[head] < lo)
			{
				head++;
			}
			o[i] = a[dq[head]];
		}
	}
}

/// <summary>
/// The bare-earth surface: a grid of ground heights, voids (under buildings, water, bridges) filled by harmonic
/// interpolation from the surrounding ground, queried bilinearly.
/// </summary>
public sealed class GroundModel
{
	public GridSpec Spec { get; }

	public float[] Z { get; }

	/// <summary>True where a real ground point (not interpolation) fed the cell.</summary>
	public bool[] Measured { get; }

	/// <summary>True when the model has no ground at all (every query returns the fallback height).</summary>
	public bool Empty { get; private set; }

	public double Fallback { get; private set; }

	private GroundModel(GridSpec spec)
	{
		Spec = spec;
		Z = new float[spec.Cells];
		Measured = new bool[spec.Cells];
	}

	/// <summary>Builds the model from the points for which <paramref name="isGround"/> is true.</summary>
	public static GroundModel Build(CityCloud c, GridSpec spec, Func<int, bool> isGround, int relaxIterations = 120)
	{
		GroundModel g = new GroundModel(spec);
		int cells = (int)spec.Cells;
		double[] sum = new double[cells];
		int[] n = new int[cells];
		float[] low = new float[cells];
		for (int i = 0; i < cells; i++)
		{
			low[i] = float.MaxValue;
		}
		double zsum = 0.0;
		long zn = 0L;
		for (int i = 0; i < c.Count; i++)
		{
			if (!isGround(i))
			{
				continue;
			}
			int col = spec.Col(c.X[i]);
			int row = spec.Row(c.Y[i]);
			if (!spec.In(col, row))
			{
				continue;
			}
			int ix = spec.Index(col, row);
			sum[ix] += c.Z[i];
			n[ix]++;
			if (c.Z[i] < low[ix])
			{
				low[ix] = (float)c.Z[i];
			}
			zsum += c.Z[i];
			zn++;
		}
		if (zn == 0L)
		{
			g.Empty = true;
			g.Fallback = 0.0;
			return g;
		}
		g.Fallback = zsum / zn;
		bool[] known = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			if (n[i] > 0)
			{
				// the mean of the ground points in the cell; a cell with a wide spread (a kerb, a wall foot) takes its lower half
				double mean = sum[i] / n[i];
				g.Z[i] = (float)(n[i] >= 4 && mean - low[i] > 0.3 ? (mean + low[i]) / 2.0 : mean);
				known[i] = true;
				g.Measured[i] = true;
			}
		}
		FillVoids(g.Z, known, spec.Nx, spec.Ny, relaxIterations);
		return g;
	}

	/// <summary>Fills cells that have no value: nearest-first averaging, then Laplace relaxation (planar ground stays planar).</summary>
	public static void FillVoids(float[] z, bool[] known, int nx, int ny, int relax)
	{
		int cells = nx * ny;
		bool[] fixedCell = (bool[])known.Clone();
		bool[] have = (bool[])known.Clone();
		// 1. wave fill: repeated passes assign the average of known 8-neighbours (breadth first)
		int remaining = 0;
		for (int i = 0; i < cells; i++)
		{
			if (!have[i])
			{
				remaining++;
			}
		}
		int safety = nx + ny + 8;
		while (remaining > 0 && safety-- > 0)
		{
			List<int> newly = new List<int>();
			List<float> vals = new List<float>();
			for (int r = 0; r < ny; r++)
			{
				for (int c = 0; c < nx; c++)
				{
					int ix = r * nx + c;
					if (have[ix])
					{
						continue;
					}
					double s = 0.0;
					int k = 0;
					for (int dr = -1; dr <= 1; dr++)
					{
						for (int dc = -1; dc <= 1; dc++)
						{
							if (dr == 0 && dc == 0)
							{
								continue;
							}
							int rr = r + dr;
							int cc = c + dc;
							if (rr < 0 || cc < 0 || rr >= ny || cc >= nx)
							{
								continue;
							}
							int j = rr * nx + cc;
							if (have[j])
							{
								s += z[j];
								k++;
							}
						}
					}
					if (k > 0)
					{
						newly.Add(ix);
						vals.Add((float)(s / k));
					}
				}
			}
			if (newly.Count == 0)
			{
				break;
			}
			for (int i = 0; i < newly.Count; i++)
			{
				z[newly[i]] = vals[i];
				have[newly[i]] = true;
			}
			remaining -= newly.Count;
		}
		// 2. relaxation of the filled cells towards the harmonic solution
		bool any = false;
		for (int i = 0; i < cells; i++)
		{
			if (!fixedCell[i])
			{
				any = true;
				break;
			}
		}
		if (!any)
		{
			return;
		}
		for (int it = 0; it < relax; it++)
		{
			double maxChange = 0.0;
			for (int r = 0; r < ny; r++)
			{
				for (int c = 0; c < nx; c++)
				{
					int ix = r * nx + c;
					if (fixedCell[ix])
					{
						continue;
					}
					double s = 0.0;
					int k = 0;
					if (c > 0)
					{
						s += z[ix - 1];
						k++;
					}
					if (c < nx - 1)
					{
						s += z[ix + 1];
						k++;
					}
					if (r > 0)
					{
						s += z[ix - nx];
						k++;
					}
					if (r < ny - 1)
					{
						s += z[ix + nx];
						k++;
					}
					if (k == 0)
					{
						continue;
					}
					float nv = (float)(s / k);
					maxChange = Math.Max(maxChange, Math.Abs(nv - z[ix]));
					z[ix] = nv;
				}
			}
			if (maxChange < 1E-4)
			{
				break;
			}
		}
	}

	/// <summary>Ground height at (x, y), bilinear between cell centres.</summary>
	public double ZAt(double x, double y)
	{
		if (Empty)
		{
			return Fallback;
		}
		double fx = (x - Spec.X0) / Spec.Cell - 0.5;
		double fy = (y - Spec.Y0) / Spec.Cell - 0.5;
		int c0 = (int)Math.Floor(fx);
		int r0 = (int)Math.Floor(fy);
		double tx = fx - c0;
		double ty = fy - r0;
		double z00 = At(c0, r0);
		double z10 = At(c0 + 1, r0);
		double z01 = At(c0, r0 + 1);
		double z11 = At(c0 + 1, r0 + 1);
		return (z00 * (1.0 - tx) + z10 * tx) * (1.0 - ty) + (z01 * (1.0 - tx) + z11 * tx) * ty;
	}

	private double At(int c, int r)
	{
		c = Math.Max(0, Math.Min(Spec.Nx - 1, c));
		r = Math.Max(0, Math.Min(Spec.Ny - 1, r));
		return Z[r * Spec.Nx + c];
	}

	/// <summary>Bytes of the model (for the memory guard and its calibration).</summary>
	public long Bytes => Spec.Cells * (4 + 1);
}
