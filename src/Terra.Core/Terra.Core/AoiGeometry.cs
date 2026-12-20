using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Terra.Core;

/// <summary>
/// Checks the outline of a polygon area. A polygon whose outline crosses itself (a bow-tie, a figure of eight), touches itself or doubles back on itself has no inside that
/// the grid can follow; the build then stopped much later with a message about voids. The check finds the first pair of edges that meet, with a grid of cells so that a boundary of
/// a hundred thousand corners is still checked in a moment.
/// </summary>
public static class AoiGeometry
{
	private static readonly ConditionalWeakTable<Aoi, Box> Checked = new ConditionalWeakTable<Aoi, Box>();

	private sealed class Box
	{
		public bool Done;

		public double X;

		public double Y;

		public bool Bad;
	}

	/// <summary>The place (in the units of the area) where the outline first meets itself; null when the outline is simple or the area is not a polygon.</summary>
	public static (double X, double Y)? SelfIntersection(Aoi aoi)
	{
		if (aoi == null || aoi.Shape != AoiShape.Polygon || aoi.PolygonXY == null)
		{
			return null;
		}
		Box b = Checked.GetOrCreateValue(aoi);
		lock (b)
		{
			if (!b.Done)
			{
				(double X, double Y)? hit = Find(aoi.PolygonXY);
				b.Bad = hit.HasValue;
				if (hit.HasValue)
				{
					b.X = hit.Value.X;
					b.Y = hit.Value.Y;
				}
				b.Done = true;
			}
			return b.Bad ? ((double X, double Y)?)(b.X, b.Y) : null;
		}
	}

	/// <summary>Throws E1155 when the outline of a polygon area meets itself.</summary>
	public static void Require(Aoi aoi)
	{
		if (aoi == null)
		{
			// a job with no area: the same E130 as the build says, never a NullReferenceException (QC-6 m-1)
			throw new TerraException(Messages.E130(Messages.NoAreaEvidence));
		}
		(double X, double Y)? hit = SelfIntersection(aoi);
		if (hit.HasValue)
		{
			throw new TerraException(Messages.E1155(aoi.Name, hit.Value.X, hit.Value.Y));
		}
	}

	private static (double X, double Y)? Find(double[] xy)
	{
		// the corners without a repeated neighbour and without the closing copy of the first one
		List<double> px = new List<double>();
		List<double> py = new List<double>();
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			double x = xy[i];
			double y = xy[i + 1];
			if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y))
			{
				return null; // not numbers: the area is refused elsewhere as empty
			}
			if (px.Count > 0 && px[px.Count - 1] == x && py[py.Count - 1] == y)
			{
				continue;
			}
			px.Add(x);
			py.Add(y);
		}
		while (px.Count > 1 && px[0] == px[px.Count - 1] && py[0] == py[py.Count - 1])
		{
			px.RemoveAt(px.Count - 1);
			py.RemoveAt(py.Count - 1);
		}
		int n = px.Count;
		if (n < 4)
		{
			return null; // a triangle cannot cross itself; fewer corners are refused elsewhere
		}
		double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
		for (int i = 0; i < n; i++)
		{
			x0 = Math.Min(x0, px[i]);
			x1 = Math.Max(x1, px[i]);
			y0 = Math.Min(y0, py[i]);
			y1 = Math.Max(y1, py[i]);
		}
		int cells = Math.Max(1, Math.Min(1024, (int)Math.Sqrt(n)));
		double cw = Math.Max((x1 - x0) / cells, 1E-300);
		double ch = Math.Max((y1 - y0) / cells, 1E-300);
		List<int>[] grid = new List<int>[cells * cells];
		for (int i = 0; i < n; i++)
		{
			int j = (i + 1) % n;
			int cx0 = Cell(Math.Min(px[i], px[j]), x0, cw, cells);
			int cx1 = Cell(Math.Max(px[i], px[j]), x0, cw, cells);
			int cy0 = Cell(Math.Min(py[i], py[j]), y0, ch, cells);
			int cy1 = Cell(Math.Max(py[i], py[j]), y0, ch, cells);
			for (int cy = cy0; cy <= cy1; cy++)
			{
				for (int cx = cx0; cx <= cx1; cx++)
				{
					(grid[cy * cells + cx] ?? (grid[cy * cells + cx] = new List<int>())).Add(i);
				}
			}
		}
		HashSet<long> tested = new HashSet<long>();
		foreach (List<int> list in grid)
		{
			if (list == null)
			{
				continue;
			}
			for (int a = 0; a < list.Count; a++)
			{
				for (int c = a + 1; c < list.Count; c++)
				{
					int i = list[a];
					int j = list[c];
					if (!tested.Add((long)Math.Min(i, j) * n + Math.Max(i, j)))
					{
						continue;
					}
					(double X, double Y)? hit = Meet(px, py, n, i, j);
					if (hit.HasValue)
					{
						return hit;
					}
				}
			}
		}
		return null;
	}

	private static int Cell(double v, double lo, double size, int cells)
	{
		int c = (int)((v - lo) / size);
		return c < 0 ? 0 : (c >= cells ? cells - 1 : c);
	}

	private static double Cross(double ax, double ay, double bx, double by, double cx, double cy)
	{
		return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
	}

	private static bool OnSegment(double ax, double ay, double bx, double by, double px, double py)
	{
		return px >= Math.Min(ax, bx) && px <= Math.Max(ax, bx) && py >= Math.Min(ay, by) && py <= Math.Max(ay, by);
	}

	/// <summary>Where edge i (corner i to i+1) and edge j meet, if they do in more than the corner they share.</summary>
	private static (double X, double Y)? Meet(List<double> px, List<double> py, int n, int i, int j)
	{
		int i2 = (i + 1) % n;
		int j2 = (j + 1) % n;
		bool adjacent = i2 == j || j2 == i;
		double ax = px[i], ay = py[i], bx = px[i2], by = py[i2], cx = px[j], cy = py[j], dx = px[j2], dy = py[j2];
		double d1 = Cross(ax, ay, bx, by, cx, cy);
		double d2 = Cross(ax, ay, bx, by, dx, dy);
		double d3 = Cross(cx, cy, dx, dy, ax, ay);
		double d4 = Cross(cx, cy, dx, dy, bx, by);
		if (adjacent)
		{
			// two edges that share a corner only meet again when they lie on one line and fold back over each other
			double sx = i2 == j ? bx : ax;
			double sy = i2 == j ? by : ay;
			double ox1 = i2 == j ? ax : bx, oy1 = i2 == j ? ay : by;
			double ox2 = i2 == j ? dx : cx, oy2 = i2 == j ? dy : cy;
			double cr = (ox1 - sx) * (oy2 - sy) - (oy1 - sy) * (ox2 - sx);
			double dot = (ox1 - sx) * (ox2 - sx) + (oy1 - sy) * (oy2 - sy);
			return (cr == 0.0 && dot > 0.0) ? ((double X, double Y)?)(sx, sy) : null;
		}
		if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
		{
			double t = d1 / (d1 - d2);
			return (ax + t * (bx - ax), ay + t * (by - ay));
		}
		if (d1 == 0.0 && OnSegment(ax, ay, bx, by, cx, cy))
		{
			return (cx, cy);
		}
		if (d2 == 0.0 && OnSegment(ax, ay, bx, by, dx, dy))
		{
			return (dx, dy);
		}
		if (d3 == 0.0 && OnSegment(cx, cy, dx, dy, ax, ay))
		{
			return (ax, ay);
		}
		if (d4 == 0.0 && OnSegment(cx, cy, dx, dy, bx, by))
		{
			return (bx, by);
		}
		return null;
	}
}
