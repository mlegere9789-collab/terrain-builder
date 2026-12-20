using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Intent;

/// <summary>A rectangle in plan with any direction: the smallest one that holds a set of points.</summary>
public sealed class OrientedBox
{
	public double CenterX;

	public double CenterY;

	/// <summary>Direction of the long side, degrees counter-clockwise from +X, in [0, 180).</summary>
	public double LongAxisDeg;

	public double Length;

	public double Width;

	public double Elongation => Width < 1e-9 ? double.PositiveInfinity : Length / Width;

	public bool Valid => Length > 0;
}

/// <summary>Plain plan geometry on points: no Rhino types, so the same code is tested headless and used by the shell.</summary>
public static class PlanOrientation
{
	public static double Wrap180(double deg)
	{
		double d = deg % 180.0;
		if (d < 0)
		{
			d += 180.0;
		}
		return d >= 180.0 ? 0.0 : d;
	}

	/// <summary>Smallest turn that carries one axis onto another, in [-90, 90): axes have no arrow.</summary>
	public static double AxisDelta(double fromDeg, double toDeg)
	{
		double d = (toDeg - fromDeg) % 180.0;
		if (d < -90.0)
		{
			d += 180.0;
		}
		else if (d >= 90.0)
		{
			d -= 180.0;
		}
		return d;
	}

	private static double Cross(double ox, double oy, double ax, double ay, double bx, double by) => (ax - ox) * (by - oy) - (ay - oy) * (bx - ox);

	public static List<double[]> ConvexHull(IEnumerable<double[]> points)
	{
		List<double[]> p = points.Where(q => q != null && q.Length >= 2 && !double.IsNaN(q[0]) && !double.IsNaN(q[1])).Distinct(new PointComparer()).OrderBy(q => q[0]).ThenBy(q => q[1]).ToList();
		if (p.Count < 3)
		{
			return p;
		}
		List<double[]> h = new List<double[]>();
		for (int pass = 0; pass < 2; pass++)
		{
			int start = h.Count;
			IEnumerable<double[]> seq = pass == 0 ? p : Enumerable.Reverse(p);
			foreach (double[] q in seq)
			{
				while (h.Count >= start + 2 && Cross(h[h.Count - 2][0], h[h.Count - 2][1], h[h.Count - 1][0], h[h.Count - 1][1], q[0], q[1]) <= 0)
				{
					h.RemoveAt(h.Count - 1);
				}
				h.Add(q);
			}
			h.RemoveAt(h.Count - 1);
		}
		return h;
	}

	private sealed class PointComparer : IEqualityComparer<double[]>
	{
		public bool Equals(double[] a, double[] b) => Math.Abs(a[0] - b[0]) < 1e-12 && Math.Abs(a[1] - b[1]) < 1e-12;

		public int GetHashCode(double[] a) => Math.Round(a[0], 9).GetHashCode() * 31 + Math.Round(a[1], 9).GetHashCode();
	}

	/// <summary>The minimum-area rectangle of the points (rotating calipers over the convex hull).</summary>
	public static OrientedBox FromPoints(IEnumerable<double[]> points)
	{
		List<double[]> hull = ConvexHull(points);
		OrientedBox best = new OrientedBox();
		if (hull.Count == 0)
		{
			return best;
		}
		if (hull.Count == 1)
		{
			best.CenterX = hull[0][0];
			best.CenterY = hull[0][1];
			return best;
		}
		if (hull.Count == 2)
		{
			double dx = hull[1][0] - hull[0][0], dy = hull[1][1] - hull[0][1];
			best.CenterX = (hull[0][0] + hull[1][0]) / 2;
			best.CenterY = (hull[0][1] + hull[1][1]) / 2;
			best.Length = Math.Sqrt(dx * dx + dy * dy);
			best.LongAxisDeg = Wrap180(Math.Atan2(dy, dx) * 180.0 / Math.PI);
			return best;
		}
		double bestArea = double.PositiveInfinity;
		for (int i = 0; i < hull.Count; i++)
		{
			double[] a = hull[i], b = hull[(i + 1) % hull.Count];
			double ex = b[0] - a[0], ey = b[1] - a[1];
			double len = Math.Sqrt(ex * ex + ey * ey);
			if (len < 1e-12)
			{
				continue;
			}
			double ux = ex / len, uy = ey / len, vx = -uy, vy = ux;
			double minU = double.PositiveInfinity, maxU = double.NegativeInfinity, minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
			foreach (double[] q in hull)
			{
				double pu = (q[0] - a[0]) * ux + (q[1] - a[1]) * uy;
				double pv = (q[0] - a[0]) * vx + (q[1] - a[1]) * vy;
				minU = Math.Min(minU, pu);
				maxU = Math.Max(maxU, pu);
				minV = Math.Min(minV, pv);
				maxV = Math.Max(maxV, pv);
			}
			double w = maxU - minU, h = maxV - minV;
			double area = w * h;
			if (area < bestArea - 1e-12)
			{
				bestArea = area;
				double cu = (minU + maxU) / 2, cv = (minV + maxV) / 2;
				best.CenterX = a[0] + cu * ux + cv * vx;
				best.CenterY = a[1] + cu * uy + cv * vy;
				if (w >= h)
				{
					best.Length = w;
					best.Width = h;
					best.LongAxisDeg = Wrap180(Math.Atan2(uy, ux) * 180.0 / Math.PI);
				}
				else
				{
					best.Length = h;
					best.Width = w;
					best.LongAxisDeg = Wrap180(Math.Atan2(vy, vx) * 180.0 / Math.PI);
				}
			}
		}
		return best;
	}

	/// <summary>A box that is only known by its axis-aligned bounds (no orientation of its own: the long side is along X or Y).</summary>
	public static OrientedBox FromBounds(double minX, double minY, double maxX, double maxY)
	{
		double w = maxX - minX, h = maxY - minY;
		return new OrientedBox { CenterX = (minX + maxX) / 2, CenterY = (minY + maxY) / 2, Length = Math.Max(w, h), Width = Math.Min(w, h), LongAxisDeg = w >= h ? 0.0 : 90.0 };
	}
}

/// <summary>A part of something (a fence panel, a post) as the geometry helper sees it: where it is and which way its long side runs.</summary>
public sealed class PartGeometry
{
	public string Id = "";

	public double CenterX;

	public double CenterY;

	public double CenterZ;

	public double LongAxisDeg;

	public double Length;

	public double Width;

	public double Elongation => Width < 1e-9 ? double.PositiveInfinity : Length / Width;

	public static PartGeometry From(string id, OrientedBox box, double z = 0)
	{
		return new PartGeometry { Id = id, CenterX = box.CenterX, CenterY = box.CenterY, CenterZ = z, LongAxisDeg = box.LongAxisDeg, Length = box.Length, Width = box.Width };
	}
}

public sealed class RotateToPeersOptions
{
	/// <summary>A box counts as having a direction when its long side is at least this many times its short side.</summary>
	public double MinElongation = 1.25;

	/// <summary>Rotations smaller than this (degrees) are not worth doing.</summary>
	public double ToleranceDeg = 0.05;

	/// <summary>Peers whose axes agree at least this well (0 to 1) give one common direction.</summary>
	public double GlobalConcentration = 0.9;

	/// <summary>Below this concentration the peers do not agree on any direction and nothing is guessed.</summary>
	public double MinConcentration = 0.3;
}

public enum RotateFailure
{
	None,
	NoPeers,
	/// <summary>The part is as wide as it is long: it has no direction to turn.</summary>
	PartHasNoDirection,
	/// <summary>The other parts point every which way.</summary>
	PeersDisagree,
	/// <summary>Peers without a direction of their own and fewer than two to draw a line through.</summary>
	PeersHaveNoDirection
}

public sealed class RotateToPeersResult
{
	public bool Ok;

	public RotateFailure Failure;

	/// <summary>Signed turn about the vertical axis, degrees counter-clockwise seen from above, in [-90, 90).</summary>
	public double DeltaDeg;

	/// <summary>The direction the part will have afterwards, degrees counter-clockwise from +X, in [0, 180).</summary>
	public double TargetAxisDeg;

	public double PivotX;

	public double PivotY;

	public bool AlreadyAligned;

	/// <summary>How the direction was found: "dominant" (all the others agree), "local" (the line through the nearest others) or "line" (a line through the centres of the others).</summary>
	public string Method = "";

	/// <summary>How well the other parts agree, 0 to 1.</summary>
	public double Concentration;

	public int PeerCount;

	/// <summary>Distance of the part's centre from the line of the others, metres (information only: the part is only turned, never moved).</summary>
	public double OffsetM;
}

/// <summary>"Rotate the selected part to line up with the other parts of the fence." Turns a part about its own centre, by the smallest angle, to the direction of its peers.</summary>
public static class RotateToPeers
{
	public static RotateToPeersResult Compute(PartGeometry part, IReadOnlyList<PartGeometry> peers, RotateToPeersOptions opt = null)
	{
		opt = opt ?? new RotateToPeersOptions();
		RotateToPeersResult r = new RotateToPeersResult { PivotX = part.CenterX, PivotY = part.CenterY };
		List<PartGeometry> others = peers.Where(p => p != null && p.Id != part.Id).ToList();
		r.PeerCount = others.Count;
		if (others.Count == 0)
		{
			r.Failure = RotateFailure.NoPeers;
			return r;
		}
		if (part.Elongation < opt.MinElongation)
		{
			r.Failure = RotateFailure.PartHasNoDirection;
			return r;
		}
		List<PartGeometry> oriented = others.Where(p => p.Elongation >= opt.MinElongation).ToList();
		double target;
		if (oriented.Count == 0)
		{
			// posts and other squat parts: the line through their centres is the direction of the fence
			if (others.Count < 2)
			{
				r.Failure = RotateFailure.PeersHaveNoDirection;
				return r;
			}
			double lineAxis = FitLine(others, out double residual);
			if (residual <= Math.Max(0.35 * MeanSpacing(others), 0.05))
			{
				r.Method = "line";
				r.Concentration = 1.0;
				target = lineAxis;
			}
			else
			{
				// a curved row of posts: only when the part sits between two neighbours that make a smooth path
				double? local = StrictLocalAxis(part, others);
				if (!local.HasValue)
				{
					r.Failure = RotateFailure.PeersDisagree;
					return r;
				}
				r.Method = "local";
				r.Concentration = 0.5;
				target = local.Value;
			}
		}
		else
		{
			double sx = 0, sy = 0, sw = 0;
			foreach (PartGeometry p in oriented)
			{
				double w = Math.Min(p.Elongation, 4.0) * Math.Max(p.Length, 1e-6);
				double a = 2.0 * p.LongAxisDeg * Math.PI / 180.0;
				sx += w * Math.Cos(a);
				sy += w * Math.Sin(a);
				sw += w;
			}
			double conc = sw > 0 ? Math.Sqrt(sx * sx + sy * sy) / sw : 0;
			r.Concentration = conc;
			if (conc >= opt.GlobalConcentration || oriented.Count == 1)
			{
				r.Method = "dominant";
				target = PlanOrientation.Wrap180(0.5 * Math.Atan2(sy, sx) * 180.0 / Math.PI);
			}
			else if (conc >= opt.MinConcentration && others.Count >= 2)
			{
				// a curved fence: the direction of the line through the nearest neighbours on both sides
				r.Method = "local";
				target = LocalAxis(part, others);
			}
			else
			{
				r.Failure = RotateFailure.PeersDisagree;
				return r;
			}
		}
		r.TargetAxisDeg = PlanOrientation.Wrap180(target);
		r.DeltaDeg = PlanOrientation.AxisDelta(part.LongAxisDeg, r.TargetAxisDeg);
		if (Math.Abs(r.DeltaDeg + 90.0) < 1e-9)
		{
			r.DeltaDeg = 90.0;
		}
		r.AlreadyAligned = Math.Abs(r.DeltaDeg) < opt.ToleranceDeg;
		if (r.AlreadyAligned)
		{
			r.DeltaDeg = 0;
		}
		// lateral offset from the line of the others
		double cx = others.Average(p => p.CenterX), cy = others.Average(p => p.CenterY);
		double ar = r.TargetAxisDeg * Math.PI / 180.0;
		r.OffsetM = Math.Abs(-(part.CenterX - cx) * Math.Sin(ar) + (part.CenterY - cy) * Math.Cos(ar));
		r.Ok = true;
		return r;
	}

	private static double MeanSpacing(IReadOnlyList<PartGeometry> ps)
	{
		if (ps.Count < 2)
		{
			return 1.0;
		}
		double sum = 0;
		int n = 0;
		for (int i = 0; i < ps.Count; i++)
		{
			double best = double.PositiveInfinity;
			for (int j = 0; j < ps.Count; j++)
			{
				if (i != j)
				{
					best = Math.Min(best, Dist(ps[i], ps[j]));
				}
			}
			sum += best;
			n++;
		}
		return sum / n;
	}

	private static double Dist(PartGeometry a, PartGeometry b) => Math.Sqrt((a.CenterX - b.CenterX) * (a.CenterX - b.CenterX) + (a.CenterY - b.CenterY) * (a.CenterY - b.CenterY));

	/// <summary>The direction of the best line through the centres (principal axis); residual is the largest distance of a centre from it.</summary>
	private static double FitLine(IReadOnlyList<PartGeometry> ps, out double residual)
	{
		double cx = ps.Average(p => p.CenterX), cy = ps.Average(p => p.CenterY);
		double sxx = 0, syy = 0, sxy = 0;
		foreach (PartGeometry p in ps)
		{
			double dx = p.CenterX - cx, dy = p.CenterY - cy;
			sxx += dx * dx;
			syy += dy * dy;
			sxy += dx * dy;
		}
		double theta = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
		residual = 0;
		foreach (PartGeometry p in ps)
		{
			double dx = p.CenterX - cx, dy = p.CenterY - cy;
			residual = Math.Max(residual, Math.Abs(-dx * Math.Sin(theta) + dy * Math.Cos(theta)));
		}
		return PlanOrientation.Wrap180(theta * 180.0 / Math.PI);
	}

	private static double? StrictLocalAxis(PartGeometry part, IReadOnlyList<PartGeometry> others)
	{
		List<PartGeometry> byDist = others.OrderBy(p => Dist(part, p)).ToList();
		PartGeometry n1 = byDist[0];
		double v1x = n1.CenterX - part.CenterX, v1y = n1.CenterY - part.CenterY;
		foreach (PartGeometry p in byDist.Skip(1))
		{
			double v2x = p.CenterX - part.CenterX, v2y = p.CenterY - part.CenterY;
			double dot = v1x * v2x + v1y * v2y;
			double cos = dot / (Math.Sqrt(v1x * v1x + v1y * v1y) * Math.Sqrt(v2x * v2x + v2y * v2y) + 1e-12);
			if (cos < -0.9)
			{
				return PlanOrientation.Wrap180(Math.Atan2(n1.CenterY - p.CenterY, n1.CenterX - p.CenterX) * 180.0 / Math.PI);
			}
		}
		return null;
	}

	/// <summary>The direction of the fence at the part: through the nearest peer on each side when there are two, else along the nearest peer.</summary>
	private static double LocalAxis(PartGeometry part, IReadOnlyList<PartGeometry> others)
	{
		List<PartGeometry> byDist = others.OrderBy(p => Dist(part, p)).ToList();
		PartGeometry n1 = byDist[0];
		PartGeometry n2 = byDist.Skip(1).FirstOrDefault(p => ((p.CenterX - part.CenterX) * (n1.CenterX - part.CenterX) + (p.CenterY - part.CenterY) * (n1.CenterY - part.CenterY)) < 0);
		if (n2 != null)
		{
			return PlanOrientation.Wrap180(Math.Atan2(n1.CenterY - n2.CenterY, n1.CenterX - n2.CenterX) * 180.0 / Math.PI);
		}
		return n1.Elongation > 1.0 ? n1.LongAxisDeg : PlanOrientation.Wrap180(Math.Atan2(n1.CenterY - part.CenterY, n1.CenterX - part.CenterX) * 180.0 / Math.PI);
	}
}

/// <summary>Finds "the other parts" of the part that is selected: the same group, else the same layer, else the same name stem, else the nearest of the same kind.</summary>
public static class PeerResolver
{
	public sealed class Peers
	{
		public List<SceneItem> Items = new List<SceneItem>();

		/// <summary>group, layer, name or nearby.</summary>
		public string Basis = "";
	}

	public static string NameStem(string name)
	{
		string n = (name ?? "").Trim();
		int end = n.Length;
		while (end > 0 && (char.IsDigit(n[end - 1]) || n[end - 1] == '_' || n[end - 1] == '-' || n[end - 1] == ' ' || n[end - 1] == '.' || n[end - 1] == '#'))
		{
			end--;
		}
		return n.Substring(0, end).ToLowerInvariant();
	}

	public static Peers Resolve(SceneItem part, IEnumerable<SceneItem> scene, string noun = "")
	{
		List<SceneItem> all = scene.Where(s => s.Id != part.Id).ToList();
		Peers p = new Peers();
		if (part.GroupId.Length > 0)
		{
			p.Items = all.Where(s => s.GroupId == part.GroupId).ToList();
			if (p.Items.Count > 0)
			{
				p.Basis = "group";
				return Narrow(p, noun);
			}
		}
		if (part.Layer.Length > 0)
		{
			p.Items = all.Where(s => s.Layer == part.Layer).ToList();
			if (p.Items.Count > 0)
			{
				p.Basis = "layer";
				return Narrow(p, noun);
			}
		}
		string stem = NameStem(part.Name);
		if (stem.Length >= 2)
		{
			p.Items = all.Where(s => NameStem(s.Name) == stem).ToList();
			if (p.Items.Count > 0)
			{
				p.Basis = "name";
				return Narrow(p, noun);
			}
		}
		p.Items = all.Where(s => s.Kind == part.Kind && s.Kind != SceneKind.Unknown).OrderBy(s => (s.X - part.X) * (s.X - part.X) + (s.Y - part.Y) * (s.Y - part.Y)).Take(8).ToList();
		p.Basis = p.Items.Count > 0 ? "nearby" : "";
		return p;
	}

	private static Peers Narrow(Peers p, string noun)
	{
		if (noun.Length == 0)
		{
			return p;
		}
		List<SceneItem> narrowed = p.Items.Where(s => (s.Name + " " + s.Layer).ToLowerInvariant().Contains(noun)).ToList();
		if (narrowed.Count > 0)
		{
			p.Items = narrowed;
		}
		return p;
	}

	public static PartGeometry GeometryOf(SceneItem item)
	{
		OrientedBox box = item.Outline.Count >= 2 ? PlanOrientation.FromPoints(item.Outline) : new OrientedBox { CenterX = item.X, CenterY = item.Y };
		PartGeometry g = PartGeometry.From(item.Id, box, item.Z);
		if (item.Outline.Count < 2)
		{
			g.CenterX = item.X;
			g.CenterY = item.Y;
		}
		return g;
	}
}
