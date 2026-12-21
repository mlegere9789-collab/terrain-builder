using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.City;

/// <summary>The result of fitting a roof to the points of one building.</summary>
public sealed class RoofFit
{
	public RoofSpec Roof { get; set; }

	/// <summary>Median height of the roof points: the flat roof of the block model (LoD1).</summary>
	public double Lod1Z { get; set; }

	/// <summary>The number of facets found before the form was decided.</summary>
	public int FacetCount { get; set; }

	/// <summary>Why the real roof was not used ("" when it was).</summary>
	public string Note { get; set; } = "";

	public int RoofPoints { get; set; }

	/// <summary>The facets found, as "slope:points@height" (for reports and diagnosis).</summary>
	public string Detail { get; set; } = "";
}

/// <summary>
/// M1.3 real roofs (LoD2): fits planes to the roof points by RANSAC with local sampling, merges and straightens them
/// (flat roofs level, slopes square to the walls, opposite slopes equal) and names the form: flat, shed, gable, hip or mansard.
/// </summary>
public static class RoofFitter
{
	/// <summary>Half a metre: the cell of the top-surface filter.</summary>
	private const double TopCell = 0.5;

	/// <summary>How far below the highest return of its cell a return may be and still belong to the roof.</summary>
	private const double TopBand = 0.4;

	/// <summary>
	/// The returns of a building that belong to its roof: in every cell of half a metre the returns within 0.4 m of the highest one. Facade returns (a mobile survey, a steep flight line, walls classed with the roof) lie
	/// below the roof in the cells at its edge and are left out; without this a building whose walls gave many more returns than its roof (QC-8 m8: 17 times more) was fitted on the walls and became a block.
	/// The order of the returns is kept (deterministic).
	/// </summary>
	internal static List<int> TopSurface(CityCloud c, IList<int> candidate)
	{
		Dictionary<long, double> top = new Dictionary<long, double>();
		foreach (int i in candidate)
		{
			long key = Key(c.X[i], c.Y[i]);
			if (!top.TryGetValue(key, out double z) || c.Z[i] > z)
			{
				top[key] = c.Z[i];
			}
		}
		List<int> keep = new List<int>(candidate.Count);
		foreach (int i in candidate)
		{
			if (c.Z[i] >= top[Key(c.X[i], c.Y[i])] - TopBand)
			{
				keep.Add(i);
			}
		}
		return keep;
	}

	private static long Key(double x, double y)
	{
		return ((long)Math.Floor(x / TopCell) << 32) ^ (uint)(int)Math.Floor(y / TopCell);
	}

	public static RoofFit Fit(CityCloud c, Polygon footprint, IList<int> candidate, CityOptions opt, int seed)
	{
		RoofFit fit = new RoofFit();
		List<int> pts = new List<int>();
		List<int> interior = new List<int>();
		Polygon inner = footprint;
		foreach (int i in TopSurface(c, candidate))
		{
			if (footprint.Contains(c.X[i], c.Y[i]) || Poly.DistToRing(new Pt(c.X[i], c.Y[i]), footprint.Outer) < 0.3)
			{
				pts.Add(i);
				if (Poly.DistToRing(new Pt(c.X[i], c.Y[i]), footprint.Outer) > 0.5)
				{
					interior.Add(i);
				}
			}
		}
		_ = inner;
		fit.RoofPoints = pts.Count;
		if (pts.Count < 6)
		{
			fit.Lod1Z = pts.Count == 0 ? 0.0 : CityMath.Median(pts.Select((int i) => c.Z[i]).ToList());
			fit.Roof = RoofSpec.Flat(fit.Lod1Z);
			fit.Roof.Type = RoofType.Complex;
			fit.Note = "too few roof points";
			return fit;
		}
		List<int> scoring = interior.Count >= 20 ? interior : pts;
		fit.Lod1Z = CityMath.Median(scoring.Select((int i) => c.Z[i]).ToList());
		if (opt.Lod == CityLod.Lod1)
		{
			fit.Roof = RoofSpec.Flat(fit.Lod1Z);
			return fit;
		}
		double area = Math.Max(1.0, footprint.Area);
		double density = pts.Count / area;
		double tol = opt.PlaneTolerance;
		int minPts = Math.Max(10, (int)Math.Ceiling(opt.MinPlaneArea * density * 0.6));
		// subsample very dense roofs (deterministic stride)
		int stride = Math.Max(1, pts.Count / 5000);
		List<int> work = new List<int>();
		for (int k = 0; k < pts.Count; k += stride)
		{
			work.Add(pts[k]);
		}
		int minWork = Math.Max(8, minPts / stride);
		CityRng rng = new CityRng(seed);
		List<Facet> facets = Ransac(c, work, tol, minWork, rng, opt);
		fit.FacetCount = facets.Count;
		if (facets.Count == 0)
		{
			fit.Roof = RoofSpec.Flat(fit.Lod1Z);
			fit.Roof.Type = RoofType.Complex;
			fit.Note = "no roof plane found";
			return fit;
		}
		// the facets were found on the subsample; refit and re-assign on all points
		facets = Reassign(c, pts, facets, tol);
		facets = Merge(c, facets, opt, tol);
		RoofFactory.Frame frame = RoofFactory.FrameOf(footprint, null);
		double axisDeg = Math.Atan2(frame.U.Y, frame.U.X) * 180.0 / Math.PI;
		facets = Straighten(c, facets, opt, tol, axisDeg);
		facets = facets.Where((Facet f) => f.Idx.Count >= minPts && f.P.SlopeDeg <= 72.0 && HasExtent(c, f, opt)).ToList();
		facets = DropMinorFacets(facets, minPts);
		fit.Detail = string.Join(" ", facets.Select((Facet f) => f.P.SlopeDeg.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "deg:" + f.Idx.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "@" + f.P.C.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)));
		if (facets.Count == 0)
		{
			fit.Roof = RoofSpec.Flat(fit.Lod1Z);
			fit.Roof.Type = RoofType.Complex;
			fit.Note = "no roof plane large enough";
			return fit;
		}
		RoofSpec roof = Classify(facets, opt);
		// how well does the roof describe the points?
		double within = 0.0;
		double ss = 0.0;
		int n = 0;
		foreach (int i in scoring)
		{
			double z = roof.ZAt(c.X[i], c.Y[i]);
			double r = Math.Abs(c.Z[i] - z);
			if (r <= 3.0 * tol)
			{
				within += 1.0;
				ss += r * r;
				n++;
			}
		}
		roof.Coverage = within / Math.Max(1, scoring.Count);
		roof.FitRms = n == 0 ? 0.0 : Math.Sqrt(ss / n);
		if (roof.Type != RoofType.Complex && roof.Coverage < 0.72)
		{
			fit.Note = "the planes describe only " + ((int)Math.Round(roof.Coverage * 100.0)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " % of the roof points";
			RoofSpec fallback = RoofSpec.Flat(fit.Lod1Z);
			fallback.Type = RoofType.Complex;
			fallback.Coverage = roof.Coverage;
			fit.Roof = fallback;
			return fit;
		}
		if (roof.Type == RoofType.Complex)
		{
			fit.Note = "roof form not supported (cross or curved roof)";
			RoofSpec fallback = RoofSpec.Flat(fit.Lod1Z);
			fallback.Type = RoofType.Complex;
			fallback.Coverage = roof.Coverage;
			fit.Roof = fallback;
			return fit;
		}
		fit.Roof = roof;
		return fit;
	}

	/// <summary>
	/// A roof facet has an extent in both directions and fills its outline: a slice of a wall (a line or a ring of points at one height)
	/// has a large hull but occupies few cells, and is not a facet.
	/// </summary>
	private static bool HasExtent(CityCloud c, IList<int> idx, CityOptions opt)
	{
		List<Pt> xy = idx.Select((int q) => new Pt(c.X[q], c.Y[q])).ToList();
		OrientedRect r = Poly.MinAreaRect(xy);
		if (r.Width < 0.8 || r.Length * r.Width < opt.MinPlaneArea * 0.5)
		{
			return false;
		}
		const double g = 0.6;
		HashSet<(int, int)> occ = new HashSet<(int, int)>();
		foreach (Pt p in xy)
		{
			occ.Add(((int)Math.Floor(p.X / g), (int)Math.Floor(p.Y / g)));
		}
		double occupied = occ.Count * g * g;
		double hull = Math.Abs(Poly.SignedArea(Poly.ConvexHull(xy)));
		return occupied >= opt.MinPlaneArea * 0.5 && (hull <= 1E-6 || occupied >= 0.45 * hull);
	}

	private static bool HasExtent(CityCloud c, Facet f, CityOptions opt)
	{
		return HasExtent(c, f.Idx, opt);
	}

	internal sealed class Facet
	{
		public Plane3 P;

		public List<int> Idx = new List<int>();

		public double Rms;
	}

	private static double Dist(Plane3 p, CityCloud c, int i)
	{
		return Math.Abs(c.Z[i] - p.ZAt(c.X[i], c.Y[i])) / Math.Sqrt(p.A * p.A + p.B * p.B + 1.0);
	}

	private static List<Facet> Ransac(CityCloud c, List<int> work, double tol, int minPts, CityRng rng, CityOptions opt)
	{
		List<Facet> res = new List<Facet>();
		List<int> remaining = new List<int>(work);
		double maxSlopeTan = Math.Tan(72.0 * Math.PI / 180.0);
		// local sampling grid
		double gcell = 2.5;
		Dictionary<(int, int), List<int>> grid = new Dictionary<(int, int), List<int>>();
		foreach (int i in work)
		{
			(int, int) k = ((int)Math.Floor(c.X[i] / gcell), (int)Math.Floor(c.Y[i] / gcell));
			if (!grid.TryGetValue(k, out List<int> l))
			{
				l = new List<int>();
				grid[k] = l;
			}
			l.Add(i);
		}
		HashSet<int> removed = new HashSet<int>();
		for (int round = 0; round < 14 && remaining.Count >= minPts; round++)
		{
			Plane3 best = default(Plane3);
			int bestCount = 0;
			int iterations = 260;
			for (int it = 0; it < iterations; it++)
			{
				int i0 = remaining[rng.Int(remaining.Count)];
				(int, int) k0 = ((int)Math.Floor(c.X[i0] / gcell), (int)Math.Floor(c.Y[i0] / gcell));
				List<int> near = new List<int>();
				for (int dx = -1; dx <= 1; dx++)
				{
					for (int dy = -1; dy <= 1; dy++)
					{
						if (grid.TryGetValue((k0.Item1 + dx, k0.Item2 + dy), out List<int> l))
						{
							foreach (int q in l)
							{
								if (!removed.Contains(q) && q != i0)
								{
									near.Add(q);
								}
							}
						}
					}
				}
				if (near.Count < 2)
				{
					continue;
				}
				int i1 = near[rng.Int(near.Count)];
				int i2 = near[rng.Int(near.Count)];
				if (i1 == i2)
				{
					continue;
				}
				if (!CityMath.PlaneFrom3(c.X[i0], c.Y[i0], c.Z[i0], c.X[i1], c.Y[i1], c.Z[i1], c.X[i2], c.Y[i2], c.Z[i2], out Plane3 p))
				{
					continue;
				}
				if (Math.Sqrt(p.A * p.A + p.B * p.B) > maxSlopeTan)
				{
					continue;
				}
				int cnt = 0;
				foreach (int q in remaining)
				{
					if (Dist(p, c, q) <= tol)
					{
						cnt++;
					}
				}
				if (cnt > bestCount)
				{
					bestCount = cnt;
					best = p;
				}
			}
			if (bestCount < minPts)
			{
				break;
			}
			// refine by least squares on the inliers
			List<int> inl = new List<int>();
			for (int refine = 0; refine < 4; refine++)
			{
				inl.Clear();
				foreach (int q in remaining)
				{
					if (Dist(best, c, q) <= tol)
					{
						inl.Add(q);
					}
				}
				if (inl.Count < 3)
				{
					break;
				}
				if (CityMath.FitPlane(c.X, c.Y, c.Z, inl, out Plane3 lp, out double _) && Math.Sqrt(lp.A * lp.A + lp.B * lp.B) <= maxSlopeTan)
				{
					best = lp;
				}
			}
			inl.Clear();
			foreach (int q in remaining)
			{
				if (Dist(best, c, q) <= tol)
				{
					inl.Add(q);
				}
			}
			if (inl.Count < minPts)
			{
				break;
			}
			// keep the largest connected group of inliers (2 m linking), the rest stays available
			List<int> keep = LargestGroup(c, inl, 2.0);
			if (keep.Count < minPts)
			{
				foreach (int q in inl)
				{
					removed.Add(q);
				}
				remaining.RemoveAll((int q) => removed.Contains(q));
				continue;
			}
			if (CityMath.FitPlane(c.X, c.Y, c.Z, keep, out Plane3 fp, out double rms))
			{
				best = fp;
				// a facet has an extent in both directions; a slice of a wall (a line of points) is not a roof facet
				if (HasExtent(c, keep, opt))
				{
					res.Add(new Facet { P = best, Idx = keep, Rms = rms });
				}
			}
			HashSet<int> keepSet = new HashSet<int>(keep);
			foreach (int q in keep)
			{
				removed.Add(q);
			}
			remaining.RemoveAll((int q) => keepSet.Contains(q));
		}
		return res;
	}

	private static List<int> LargestGroup(CityCloud c, List<int> idx, double link)
	{
		Dictionary<(int, int), List<int>> g = new Dictionary<(int, int), List<int>>();
		foreach (int i in idx)
		{
			(int, int) k = ((int)Math.Floor(c.X[i] / link), (int)Math.Floor(c.Y[i] / link));
			if (!g.TryGetValue(k, out List<int> l))
			{
				l = new List<int>();
				g[k] = l;
			}
			l.Add(i);
		}
		Dictionary<(int, int), int> lab = new Dictionary<(int, int), int>();
		List<int> sizes = new List<int>();
		foreach (KeyValuePair<(int, int), List<int>> kv in g.OrderBy((KeyValuePair<(int, int), List<int>> e) => e.Key.Item1).ThenBy((KeyValuePair<(int, int), List<int>> e) => e.Key.Item2))
		{
			if (lab.ContainsKey(kv.Key))
			{
				continue;
			}
			int id = sizes.Count;
			sizes.Add(0);
			Stack<(int, int)> st = new Stack<(int, int)>();
			st.Push(kv.Key);
			lab[kv.Key] = id;
			while (st.Count > 0)
			{
				(int, int) k = st.Pop();
				sizes[id] += g[k].Count;
				for (int dx = -1; dx <= 1; dx++)
				{
					for (int dy = -1; dy <= 1; dy++)
					{
						(int, int) nk = (k.Item1 + dx, k.Item2 + dy);
						if (g.ContainsKey(nk) && !lab.ContainsKey(nk))
						{
							lab[nk] = id;
							st.Push(nk);
						}
					}
				}
			}
		}
		int bestId = 0;
		for (int k = 1; k < sizes.Count; k++)
		{
			if (sizes[k] > sizes[bestId])
			{
				bestId = k;
			}
		}
		List<int> res = new List<int>();
		foreach (int i in idx)
		{
			(int, int) k = ((int)Math.Floor(c.X[i] / link), (int)Math.Floor(c.Y[i] / link));
			if (lab[k] == bestId)
			{
				res.Add(i);
			}
		}
		return res;
	}

	/// <summary>Assigns every roof point to the nearest facet plane (within tolerance) and refits.</summary>
	private static List<Facet> Reassign(CityCloud c, List<int> pts, List<Facet> facets, double tol)
	{
		List<Facet> res = facets.Select((Facet f) => new Facet { P = f.P }).ToList();
		foreach (int i in pts)
		{
			int best = -1;
			double bd = tol;
			for (int k = 0; k < res.Count; k++)
			{
				double d = Dist(res[k].P, c, i);
				if (d <= bd)
				{
					bd = d;
					best = k;
				}
			}
			if (best >= 0)
			{
				res[best].Idx.Add(i);
			}
		}
		foreach (Facet f in res)
		{
			if (f.Idx.Count >= 3 && CityMath.FitPlane(c.X, c.Y, c.Z, f.Idx, out Plane3 p, out double rms))
			{
				f.P = p;
				f.Rms = rms;
			}
		}
		return res.Where((Facet f) => f.Idx.Count >= 3).ToList();
	}

	private static List<Facet> Merge(CityCloud c, List<Facet> facets, CityOptions opt, double tol)
	{
		List<Facet> f = new List<Facet>(facets);
		bool changed = true;
		while (changed)
		{
			changed = false;
			for (int i = 0; i < f.Count && !changed; i++)
			{
				for (int j = i + 1; j < f.Count && !changed; j++)
				{
					P3 n1 = f[i].P.Normal;
					P3 n2 = f[j].P.Normal;
					double dot = n1.X * n2.X + n1.Y * n2.Y + n1.Z * n2.Z;
					double ang = Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) * 180.0 / Math.PI;
					if (ang > opt.MergeAngle)
					{
						continue;
					}
					List<int> union = f[i].Idx.Concat(f[j].Idx).ToList();
					if (!CityMath.FitPlane(c.X, c.Y, c.Z, union, out Plane3 p, out double rms))
					{
						continue;
					}
					int bad = 0;
					foreach (int q in union)
					{
						if (Dist(p, c, q) > tol * 1.5)
						{
							bad++;
						}
					}
					if (bad <= union.Count * 0.04)
					{
						f[i] = new Facet { P = p, Idx = union, Rms = rms };
						f.RemoveAt(j);
						changed = true;
					}
				}
			}
		}
		return f;
	}

	/// <summary>Levels flat roofs, turns slopes to face along the walls, and gives opposite slopes equal angles.</summary>
	private static List<Facet> Straighten(CityCloud c, List<Facet> facets, CityOptions opt, double tol, double axisDeg)
	{
		List<Facet> res = new List<Facet>();
		foreach (Facet f in facets)
		{
			Plane3 p = f.P;
			double slope = p.SlopeDeg;
			if (slope < opt.FlatSlope)
			{
				double sum = 0.0;
				foreach (int i in f.Idx)
				{
					sum += c.Z[i] - 0.0;
				}
				double mz = sum / f.Idx.Count;
				// the level that keeps the mean residual at zero over the facet's own points
				double cc = 0.0;
				foreach (int i in f.Idx)
				{
					cc += c.Z[i];
				}
				cc /= f.Idx.Count;
				_ = mz;
				res.Add(new Facet { P = new Plane3(0.0, 0.0, cc), Idx = f.Idx, Rms = f.Rms });
				continue;
			}
			// descent direction angle
			double desc = Math.Atan2(-p.B, -p.A) * 180.0 / Math.PI;
			double rel = desc - axisDeg;
			double k = Math.Round(rel / 90.0);
			double dev = rel - k * 90.0;
			if (Math.Abs(dev) <= 12.0)
			{
				double a = (axisDeg + k * 90.0) * Math.PI / 180.0;
				Pt n = new Pt(Math.Cos(a), Math.Sin(a));
				// z = c0 + s * (-(n . p)) ; least squares for s and c0
				double sx = 0.0;
				double sz = 0.0;
				double sxx = 0.0;
				double sxz = 0.0;
				int cnt = f.Idx.Count;
				foreach (int i in f.Idx)
				{
					double w = -(n.X * c.X[i] + n.Y * c.Y[i]);
					sx += w;
					sz += c.Z[i];
					sxx += w * w;
					sxz += w * c.Z[i];
				}
				double den = cnt * sxx - sx * sx;
				if (Math.Abs(den) > 1E-9)
				{
					double s = (cnt * sxz - sx * sz) / den;
					double c0 = (sz - s * sx) / cnt;
					p = new Plane3(-s * n.X, -s * n.Y, c0);
				}
			}
			res.Add(new Facet { P = p, Idx = f.Idx, Rms = f.Rms });
		}
		// facets that became flat at the same level are one
		bool changed = true;
		while (changed)
		{
			changed = false;
			for (int i = 0; i < res.Count && !changed; i++)
			{
				for (int j = i + 1; j < res.Count && !changed; j++)
				{
					if (res[i].P.A == 0.0 && res[i].P.B == 0.0 && res[j].P.A == 0.0 && res[j].P.B == 0.0 && Math.Abs(res[i].P.C - res[j].P.C) <= tol * 1.5)
					{
						List<int> u = res[i].Idx.Concat(res[j].Idx).ToList();
						double m = 0.0;
						foreach (int q in u)
						{
							m += c.Z[q];
						}
						res[i] = new Facet { P = new Plane3(0.0, 0.0, m / u.Count), Idx = u };
						res.RemoveAt(j);
						changed = true;
					}
				}
			}
		}
		// opposite facets get the same slope
		for (int i = 0; i < res.Count; i++)
		{
			for (int j = i + 1; j < res.Count; j++)
			{
				Plane3 a = res[i].P;
				Plane3 b = res[j].P;
				double sa = a.SlopeDeg;
				double sb = b.SlopeDeg;
				if (sa < opt.FlatSlope || sb < opt.FlatSlope)
				{
					continue;
				}
				double diff = CityMath.AngleDiff(a.AspectDeg, b.AspectDeg);
				if (Math.Abs(diff - 180.0) <= 2.0 && Math.Abs(sa - sb) <= 3.0)
				{
					double mean = Math.Tan((sa + sb) / 2.0 * Math.PI / 180.0);
					res[i] = Refit(c, res[i], mean);
					res[j] = Refit(c, res[j], mean);
				}
			}
		}
		return res;
	}

	/// <summary>Keeps the facet's direction and sets the slope (tangent), refitting the height.</summary>
	private static Facet Refit(CityCloud c, Facet f, double tanSlope)
	{
		double l = Math.Sqrt(f.P.A * f.P.A + f.P.B * f.P.B);
		if (l < 1E-12)
		{
			return f;
		}
		double a = f.P.A / l * tanSlope;
		double b = f.P.B / l * tanSlope;
		double sum = 0.0;
		foreach (int i in f.Idx)
		{
			sum += c.Z[i] - a * c.X[i] - b * c.Y[i];
		}
		return new Facet { P = new Plane3(a, b, sum / f.Idx.Count), Idx = f.Idx, Rms = f.Rms };
	}

	private static RoofSpec Classify(List<Facet> facets, CityOptions opt)
	{
		RoofSpec r = new RoofSpec
		{
			Source = "measured"
		};
		List<Plane3> sloped = facets.Where((Facet f) => f.P.SlopeDeg >= opt.FlatSlope).Select((Facet f) => f.P).ToList();
		List<Plane3> flats = facets.Where((Facet f) => f.P.SlopeDeg < opt.FlatSlope).OrderByDescending((Facet f) => f.Idx.Count).Select((Facet f) => f.P).ToList();
		if (sloped.Count == 0)
		{
			// flat: the dominant level; several levels is a roof the min rule cannot describe
			Facet top = facets.OrderByDescending((Facet f) => f.Idx.Count).First();
			int total = facets.Sum((Facet f) => f.Idx.Count);
			double share = (double)top.Idx.Count / total;
			if (facets.Count > 1 && share < 0.8)
			{
				r.Type = RoofType.Complex;
				r.Planes.Add(top.P);
				return r;
			}
			r.Type = RoofType.Flat;
			r.Planes.Add(top.P);
			return r;
		}
		bool IsOpposite(Plane3 a, Plane3 b)
		{
			return Math.Abs(CityMath.AngleDiff(a.AspectDeg, b.AspectDeg) - 180.0) <= 25.0;
		}
		List<Plane3> steep = sloped.Where((Plane3 p) => p.SlopeDeg >= 50.0).ToList();
		List<Plane3> shallow = sloped.Where((Plane3 p) => p.SlopeDeg < 50.0).ToList();
		foreach (Plane3 p in sloped)
		{
			r.Planes.Add(p);
		}
		if (steep.Count >= 2 && (shallow.Count >= 2 || flats.Count >= 1))
		{
			bool paired = shallow.Count == 0 || shallow.All((Plane3 s) => steep.Any((Plane3 t) => CityMath.AngleDiff(s.AspectDeg, t.AspectDeg) <= 20.0));
			if (paired)
			{
				foreach (Plane3 f in flats.Take(1))
				{
					r.Planes.Add(f);
				}
				r.Type = RoofType.Mansard;
				return r;
			}
		}
		if (sloped.Count == 1 && flats.Count == 0)
		{
			r.Type = RoofType.Shed;
			return r;
		}
		if (sloped.Count == 2 && flats.Count == 0 && IsOpposite(sloped[0], sloped[1]))
		{
			r.Type = RoofType.Gable;
			return r;
		}
		if (sloped.Count >= 3 && flats.Count == 0)
		{
			// a hip roof has facets in at least three directions
			int dirs = 0;
			List<double> aspects = sloped.Select((Plane3 p) => p.AspectDeg).ToList();
			List<double> reps = new List<double>();
			foreach (double a in aspects)
			{
				if (!reps.Any((double q) => CityMath.AngleDiff(q, a) <= 30.0))
				{
					reps.Add(a);
					dirs++;
				}
			}
			if (dirs >= 3)
			{
				r.Type = RoofType.Hip;
				return r;
			}
		}
		if (sloped.Count >= 2 && flats.Count >= 1)
		{
			// a pitched roof truncated by a flat deck is a mansard-like roof when the facets face opposite ways
			bool anyOpp = false;
			for (int i = 0; i < sloped.Count; i++)
			{
				for (int j = i + 1; j < sloped.Count; j++)
				{
					if (IsOpposite(sloped[i], sloped[j]))
					{
						anyOpp = true;
					}
				}
			}
			if (anyOpp)
			{
				r.Planes.Add(flats[0]);
				r.Type = RoofType.Mansard;
				return r;
			}
		}
		r.Type = RoofType.Complex;
		r.Planes.Clear();
		r.Planes.Add(sloped[0]);
		return r;
	}

	/// <summary>
	/// A facet that holds only a sliver of the roof's points cannot change the form: it is a few returns of a wall, a chimney or a dormer that the planes found, and it turned a plain gable into a three-plane "cross or curved" roof
	/// (QC-11 M-1). A facet must hold at least 4 % of the points that the facets hold together; the largest one is always kept.
	/// </summary>
	private static List<Facet> DropMinorFacets(List<Facet> facets, int minPts)
	{
		if (facets.Count < 2)
		{
			return facets;
		}
		int total = facets.Sum((Facet f) => f.Idx.Count);
		int floor = Math.Max(minPts, (int)Math.Ceiling(0.04 * total));
		int largest = facets.Max((Facet f) => f.Idx.Count);
		return facets.Where((Facet f) => f.Idx.Count >= floor || f.Idx.Count == largest).ToList();
	}

	/// <summary>
	/// The same fit in a frame whose origin is the lower-left corner of the footprint, with the returns in the order of their coordinates there: every grid, cell and random pick of the fit is then the same wherever the
	/// building stands, so the roof of a building does not depend on the translation of the data (QC-11 M-1: a 0.1 m shift of the cloud made a gable a flat "complex" block). The planes come back in the frame of the cloud.
	/// </summary>
	public static RoofFit FitAnchored(CityCloud c, Polygon footprint, IList<int> candidate, CityOptions opt, int seed)
	{
		footprint.Bounds(out double x0, out double y0, out double _, out double _);
		List<int> order = candidate.OrderBy((int i) => c.X[i] - x0).ThenBy((int i) => c.Y[i] - y0).ThenBy((int i) => c.Z[i]).ToList();
		CityCloud w = new CityCloud(order.Count);
		List<int> idx = new List<int>(order.Count);
		foreach (int i in order)
		{
			idx.Add(w.Count);
			w.Add(c.X[i] - x0, c.Y[i] - y0, c.Z[i], c.Class[i], c.ReturnNumber[i], c.NumberOfReturns[i], c.Intensity[i]);
		}
		Polygon fp = new Polygon(footprint.Outer.Select((Pt p) => new Pt(p.X - x0, p.Y - y0)).ToArray(), footprint.Holes.Select((Pt[] h) => h.Select((Pt p) => new Pt(p.X - x0, p.Y - y0)).ToArray()));
		RoofFit fit = Fit(w, fp, idx, opt, seed);
		for (int k = 0; k < fit.Roof.Planes.Count; k++)
		{
			Plane3 p = fit.Roof.Planes[k];
			fit.Roof.Planes[k] = new Plane3(p.A, p.B, p.C - p.A * x0 - p.B * y0);
		}
		return fit;
	}
}
