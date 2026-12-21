using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.City;

/// <summary>A cluster of elevated points that forms one object (building, bridge deck, tower ...) with its outline.</summary>
public sealed class BuildingBlock
{
	public int Index { get; set; }

	/// <summary>Outline after straightening and snapping to the points.</summary>
	public Polygon Footprint { get; set; }

	/// <summary>Outline of the grid cells only (what the clustering saw).</summary>
	public Polygon CellOutline { get; set; }

	/// <summary>Indices (into the cloud) of the selected points of this block.</summary>
	public int[] Points { get; set; }

	public int CellCount { get; set; }

	/// <summary>Median height of the block's cells above the ground (the roof height).</summary>
	public double MedianHeight { get; set; }

	public double MaxHeight { get; set; }

	public double Area => Footprint == null ? 0.0 : Footprint.Area;
}

public sealed class BlockFinderOptions
{
	public double Cell = 0.5;

	public double MinArea = 12.0;

	/// <summary>Cells higher than this above the ground count.</summary>
	public double MinHeight = 2.5;

	/// <summary>Neighbouring cells whose top heights differ by more than this are separate objects (default: chosen from the cell size).</summary>
	public double StepLimit;

	/// <summary>Holes smaller than this (square metres) are filled (skylights, gaps in the data).</summary>
	public double HoleFill = 8.0;

	public bool Regularize = true;

	public double SquareAngle = 15.0;

	public bool Snap = true;
}

/// <summary>M1.1: finds the building blocks of a classified point cloud (cell clustering, outlines).</summary>
public static class BlockFinder
{

	public static List<BuildingBlock> Find(CityCloud c, GridSpec spec, GroundModel gm, Func<int, bool> select, BlockFinderOptions o, Func<bool> cancelled = null)
	{
		int cells = (int)spec.Cells;
		int nx = spec.Nx;
		int ny = spec.Ny;
		float[] zmax = new float[cells];
		float[] hmax = new float[cells];
		int[] cnt = new int[cells];
		for (int i = 0; i < cells; i++)
		{
			zmax[i] = float.MinValue;
			hmax[i] = float.MinValue;
		}
		List<int> sel = new List<int>();
		double[] h = new double[c.Count];
		for (int i = 0; i < c.Count; i++)
		{
			if (!select(i))
			{
				continue;
			}
			h[i] = c.Z[i] - gm.ZAt(c.X[i], c.Y[i]);
			int col = spec.Col(c.X[i]);
			int row = spec.Row(c.Y[i]);
			if (!spec.In(col, row))
			{
				continue;
			}
			int ix = spec.Index(col, row);
			sel.Add(i);
			cnt[ix]++;
			if (c.Z[i] > zmax[ix])
			{
				zmax[ix] = (float)c.Z[i];
			}
			if (h[i] > hmax[ix])
			{
				hmax[ix] = (float)h[i];
			}
		}
		bool[] mask = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			mask[i] = cnt[i] > 0 && hmax[i] >= o.MinHeight;
		}
		int holeCells = (int)Math.Max(1.0, Math.Round(o.HoleFill / (spec.Cell * spec.Cell)));
		mask = Morph.FillHoles(mask, nx, ny, holeCells);
		// cells filled in above carry the height of their neighbours
		for (int i = 0; i < cells; i++)
		{
			if (mask[i] && zmax[i] == float.MinValue)
			{
				zmax[i] = NeighbourMax(zmax, nx, ny, i);
				hmax[i] = NeighbourMax(hmax, nx, ny, i);
			}
		}
		double step = o.StepLimit > 0.0 ? o.StepLimit : Math.Max(2.0, spec.Cell * 2.5);
		int[] lab = Morph.Label(mask, nx, ny, out int n, (int p, int q) => Math.Abs(zmax[p] - zmax[q]) <= step, false);
		lab = MergeSmallFragments(lab, n, mask, nx, ny, (int)Math.Ceiling(o.MinArea / (spec.Cell * spec.Cell)), out n);
		if (cancelled != null && cancelled())
		{
			throw new OperationCanceledException();
		}
		List<int>[] comp = new List<int>[n + 1];
		for (int k = 0; k <= n; k++)
		{
			comp[k] = new List<int>();
		}
		for (int i = 0; i < cells; i++)
		{
			if (lab[i] > 0)
			{
				comp[lab[i]].Add(i);
			}
		}
		// points by component
		List<int>[] pts = new List<int>[n + 1];
		for (int k = 0; k <= n; k++)
		{
			pts[k] = new List<int>();
		}
		foreach (int i in sel)
		{
			int ix = spec.Index(spec.Col(c.X[i]), spec.Row(c.Y[i]));
			if (lab[ix] > 0)
			{
				pts[lab[ix]].Add(i);
			}
		}
		List<BuildingBlock> res = new List<BuildingBlock>();
		for (int k = 1; k <= n; k++)
		{
			if (comp[k].Count * spec.Cell * spec.Cell < o.MinArea * 0.6)
			{
				continue;
			}
			List<double> top = new List<double>();
			foreach (int ix in comp[k])
			{
				if (hmax[ix] > float.MinValue)
				{
					top.Add(hmax[ix]);
				}
			}
			double med = CityMath.Median(top);
			if (med < o.MinHeight)
			{
				continue;
			}
			List<Polygon> polys = FootprintTracer.Trace(comp[k], spec);
			foreach (Polygon raw in polys)
			{
				if (raw.Area < o.MinArea * 0.6)
				{
					continue;
				}
				List<int> mine = pts[k].Where((int pi) => PointIn(raw, c.X[pi], c.Y[pi], spec.Cell)).ToList();
				double alpha = mine.Count >= 8 ? FootprintRegularizer.DominantAngle(c, mine) : 0.0;
				Polygon poly = new Polygon();
				poly.Outer = FootprintRegularizer.Regularize(raw.Outer, spec.Cell, o.SquareAngle, alpha, o.Regularize);
				Pt[] round = o.Regularize && mine.Count >= 40 ? FootprintRegularizer.RoundFromPoints(c, mine, Math.Abs(Poly.SignedArea(raw.Outer))) : null;
				if (round != null)
				{
					poly.Outer = round;
				}
				else if (o.Regularize && mine.Count >= 20)
				{
					Pt[] rect = FootprintRegularizer.RectangleFromPoints(c, mine, alpha, Poly.SignedArea(raw.Outer), spec.Cell);
					if (rect != null)
					{
						poly.Outer = rect;
					}
				}
				foreach (Pt[] hole in raw.Holes)
				{
					if (Math.Abs(Poly.SignedArea(hole)) < o.HoleFill)
					{
						continue;
					}
					Pt[] hr = o.Regularize ? FootprintRegularizer.RectangleFromRing(hole, alpha) : null;
					poly.Holes.Add(hr ?? FootprintRegularizer.Regularize(hole, spec.Cell, o.SquareAngle, alpha, o.Regularize));
				}
				poly.Normalize();
				if (poly.Outer.Length < 3)
				{
					continue;
				}
				Polygon snapped = poly;
				if (o.Snap && mine.Count >= 20 && round == null)
				{
					snapped = FootprintRegularizer.SnapToPoints(poly, c, mine, spec.Cell);
				}
				if (snapped.Area < o.MinArea)
				{
					continue;
				}
				res.Add(new BuildingBlock
				{
					Footprint = snapped,
					CellOutline = raw,
					Points = mine.ToArray(),
					CellCount = comp[k].Count,
					MedianHeight = med,
					MaxHeight = top.Count == 0 ? 0.0 : top.Max()
				});
			}
		}
		// deterministic order: south to north, then west to east
		res = res.OrderBy((BuildingBlock b) => Math.Round(b.Footprint.Centroid.Y, 3)).ThenBy((BuildingBlock b) => Math.Round(b.Footprint.Centroid.X, 3)).ToList();
		for (int i = 0; i < res.Count; i++)
		{
			res[i].Index = i;
		}
		return res;
	}

	/// <summary>
	/// Small objects (sheds, towers) are only a few cells wide, so a cell outline is as wide as the object itself. Their outline is
	/// taken again from every non-ground return in the roof's own level close to the block, not only from the points that were classified.
	/// </summary>
	public static void RefineSmall(CityCloud c, GridSpec spec, List<BuildingBlock> blocks, double maxArea, BlockFinderOptions o)
	{
		PointGrid pg = null;
		foreach (BuildingBlock b in blocks)
		{
			if (b.Footprint.Area > maxArea || b.Footprint.Outer.Length != 4 || b.Footprint.Holes.Count > 0 || b.Points.Length < 12)
			{
				continue;
			}
			if (pg == null)
			{
				pg = new PointGrid(c, spec, (int i) => !LasClass.IsGroundLike(c.Class[i]) && !LasClass.IsNoise(c.Class[i]));
			}
			List<double> zs = b.Points.Select((int i) => c.Z[i]).ToList();
			double z0 = CityMath.Median(zs);
			b.Footprint.Bounds(out double bx0, out double by0, out double bx1, out double by1);
			HashSet<int> set = new HashSet<int>(b.Points);
			int c0 = Math.Max(0, spec.Col(bx0 - 1.0));
			int c1 = Math.Min(spec.Nx - 1, spec.Col(bx1 + 1.0));
			int r0 = Math.Max(0, spec.Row(by0 - 1.0));
			int r1 = Math.Min(spec.Ny - 1, spec.Row(by1 + 1.0));
			for (int r = r0; r <= r1; r++)
			{
				for (int col = c0; col <= c1; col++)
				{
					int ix = spec.Index(col, r);
					for (int k = pg.Start[ix]; k < pg.Start[ix + 1]; k++)
					{
						int p = pg.Order[k];
						if (Math.Abs(c.Z[p] - z0) <= 0.4 && (b.Footprint.Contains(c.X[p], c.Y[p]) || Poly.DistToRing(new Pt(c.X[p], c.Y[p]), b.Footprint.Outer) <= 1.0))
						{
							set.Add(p);
						}
					}
				}
			}
			if (set.Count <= b.Points.Length)
			{
				continue;
			}
			List<int> pts = set.OrderBy((int i) => i).ToList();
			double alpha = FootprintRegularizer.DominantAngle(c, pts);
			Pt[] rect = FootprintRegularizer.RectangleFromPoints(c, pts, alpha, 0.0, spec.Cell);
			if (rect != null && HullFill(c, pts, rect) >= 0.8)
			{
				b.Footprint = new Polygon(rect);
				b.Points = pts.ToArray();
			}
		}
	}

	/// <summary>The area of the convex hull of the points as a share of the rectangle.</summary>
	private static double HullFill(CityCloud c, IList<int> pts, Pt[] rect)
	{
		double ra = Math.Abs(Poly.SignedArea(rect));
		if (ra < 1E-9)
		{
			return 0.0;
		}
		List<Pt> xy = pts.Where((int i) => Poly.Contains(rect, c.X[i], c.Y[i]) || Poly.DistToRing(new Pt(c.X[i], c.Y[i]), rect) < 0.05).Select((int i) => new Pt(c.X[i], c.Y[i])).ToList();
		return Math.Abs(Poly.SignedArea(Poly.ConvexHull(xy))) / ra;
	}

	private static bool PointIn(Polygon p, double x, double y, double cell)
	{
		if (p.Contains(x, y))
		{
			return true;
		}
		return Poly.DistToRing(new Pt(x, y), p.Outer) <= cell * 0.75;
	}

	private static float NeighbourMax(float[] a, int nx, int ny, int ix)
	{
		int r = ix / nx;
		int c = ix - r * nx;
		float m = float.MinValue;
		for (int dr = -1; dr <= 1; dr++)
		{
			for (int dc = -1; dc <= 1; dc++)
			{
				int rr = r + dr;
				int cc = c + dc;
				if (rr < 0 || cc < 0 || rr >= ny || cc >= nx)
				{
					continue;
				}
				m = Math.Max(m, a[rr * nx + cc]);
			}
		}
		return m;
	}

	private static int[] MergeSmallFragments(int[] lab, int n, bool[] mask, int nx, int ny, int minCells, out int newCount)
	{
		List<int>[] cellsOf = new List<int>[n + 1];
		for (int k = 0; k <= n; k++)
		{
			cellsOf[k] = new List<int>();
		}
		for (int i = 0; i < lab.Length; i++)
		{
			if (lab[i] > 0)
			{
				cellsOf[lab[i]].Add(i);
			}
		}
		int[] map = new int[n + 1];
		for (int k = 0; k <= n; k++)
		{
			map[k] = k;
		}
		bool changed = true;
		int rounds = 0;
		while (changed && rounds++ < 8)
		{
			changed = false;
			for (int k = 1; k <= n; k++)
			{
				if (map[k] != k || cellsOf[k].Count == 0 || cellsOf[k].Count >= minCells)
				{
					continue;
				}
				Dictionary<int, int> contact = new Dictionary<int, int>();
				foreach (int i in cellsOf[k])
				{
					int r = i / nx;
					int c = i - r * nx;
					for (int dr = -1; dr <= 1; dr++)
					{
						for (int dc = -1; dc <= 1; dc++)
						{
							int rr = r + dr;
							int cc = c + dc;
							if (rr < 0 || cc < 0 || rr >= ny || cc >= nx)
							{
								continue;
							}
							int l2 = Resolve(map, lab[rr * nx + cc]);
							if (l2 > 0 && l2 != k)
							{
								contact[l2] = contact.TryGetValue(l2, out int v) ? v + 1 : 1;
							}
						}
					}
				}
				if (contact.Count == 0)
				{
					continue;
				}
				int best = contact.OrderByDescending((KeyValuePair<int, int> kv) => kv.Value).ThenBy((KeyValuePair<int, int> kv) => kv.Key).First().Key;
				map[k] = best;
				cellsOf[best].AddRange(cellsOf[k]);
				cellsOf[k].Clear();
				changed = true;
			}
		}
		int[] outLab = new int[lab.Length];
		Dictionary<int, int> renum = new Dictionary<int, int>();
		for (int i = 0; i < lab.Length; i++)
		{
			if (lab[i] == 0)
			{
				continue;
			}
			int r = Resolve(map, lab[i]);
			if (!renum.TryGetValue(r, out int id))
			{
				id = renum.Count + 1;
				renum[r] = id;
			}
			outLab[i] = id;
		}
		newCount = renum.Count;
		return outLab;
	}

	private static int Resolve(int[] map, int k)
	{
		if (k == 0)
		{
			return 0;
		}
		while (map[k] != k)
		{
			k = map[k];
		}
		return k;
	}
}
