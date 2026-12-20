using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.City;

/// <summary>
/// M1.4 other structures: bridges (deck class 17, or a flat elongated deck with ground at both ends), towers and masts,
/// solid walls, and fences, from the points that are neither ground, plants nor buildings.
/// </summary>
public static class StructureFinder
{
	/// <summary>Nominal thickness given to a fence (a fence's own thickness is not measurable from aerial LiDAR).</summary>
	public const double FenceThickness = 0.06;

	/// <summary>Thickness of a bridge deck (the underside is not seen from above).</summary>
	public const double DeckThickness = 0.6;

	public static List<CityObject> Find(CityCloud c, GridSpec spec, GroundModel gm, CityOptions opt, double cell, List<BuildingBlock> buildingBlocks, Func<bool> cancelled)
	{
		List<CityObject> res = new List<CityObject>();
		if (opt.DetectBridges)
		{
			res.AddRange(FindBridges(c, spec, gm, opt, cell, cancelled));
		}
		if (opt.DetectWalls || opt.DetectFences || opt.DetectTowers)
		{
			res.AddRange(FindLinear(c, spec, gm, opt, cell, cancelled));
		}
		return res;
	}

	// ------------------------------------------------------------------ bridges

	private static List<CityObject> FindBridges(CityCloud c, GridSpec spec, GroundModel gm, CityOptions opt, double cell, Func<bool> cancelled)
	{
		List<CityObject> res = new List<CityObject>();
		BlockFinderOptions bo = new BlockFinderOptions
		{
			Cell = cell,
			MinArea = 20.0,
			MinHeight = 0.8,
			Regularize = opt.RegularizeFootprints,
			SquareAngle = opt.SquareAngle,
			StepLimit = 3.0
		};
		List<BuildingBlock> blocks = BlockFinder.Find(c, spec, gm, (int i) => c.Class[i] == LasClass.BridgeDeck, bo, cancelled);
		string optHash = CityBuilder.OptionsHash(opt, cell);
		foreach (BuildingBlock b in blocks)
		{
			if (b.Points.Length < 20)
			{
				continue;
			}
			CityObject o = DeckObject(c, b, optHash);
			if (o != null)
			{
				res.Add(o);
			}
		}
		return res;
	}

	/// <summary>The bridge object of a deck block: a plane fitted to the deck points, a slab below it.</summary>
	public static CityObject DeckObject(CityCloud c, BuildingBlock b, string optHash)
	{
		List<int> inside = b.Points.Where((int i) => b.Footprint.Contains(c.X[i], c.Y[i])).ToList();
		if (inside.Count < 10)
		{
			inside = b.Points.ToList();
		}
		if (!CityMath.FitPlane(c.X, c.Y, c.Z, inside, out Plane3 p, out double rms))
		{
			return null;
		}
		// one trimming pass: drop points that are not on the deck (rails, vehicles), refit
		List<int> keep = inside.Where((int i) => Math.Abs(p.Residual(c.X[i], c.Y[i], c.Z[i])) <= Math.Max(0.15, 2.5 * rms)).ToList();
		if (keep.Count >= 10 && CityMath.FitPlane(c.X, c.Y, c.Z, keep, out Plane3 p2, out double rms2))
		{
			p = p2;
			rms = rms2;
		}
		if (p.SlopeDeg > 12.0)
		{
			double mz = CityMath.Median(inside.Select((int i) => c.Z[i]).ToList());
			p = new Plane3(0.0, 0.0, mz);
		}
		double lowest = double.MaxValue;
		foreach (Pt v in b.Footprint.Outer)
		{
			lowest = Math.Min(lowest, p.ZAt(v.X, v.Y));
		}
		CityObject o = new CityObject
		{
			Kind = CityKind.Bridge,
			Footprint = b.Footprint,
			BaseZ = lowest - DeckThickness,
			Roof = new RoofSpec { Type = RoofType.Flat, Source = "measured", FitRms = rms, Coverage = 1.0 },
			Lod = 1,
			PointCount = b.Points.Length,
			Confidence = 0.8
		};
		o.Roof.Planes.Add(p);
		o.Attributes["deckThickness"] = DeckThickness.ToString("R", CultureInfo.InvariantCulture);
		o.Fingerprint = CityBuilder.Fingerprint(c, b.Points, optHash);
		return o;
	}

	/// <summary>
	/// Decides whether a building-like block is a bridge deck: flat, elongated, and it meets the ground at its ends while
	/// standing clear of the ground in the middle (a building stands clear of the ground all round).
	/// </summary>
	public static bool LooksLikeBridge(Polygon fp, RoofSpec roof, GroundModel gm)
	{
		OrientedRect r = Poly.MinAreaRect(fp.Outer);
		if (r.Width < 3.0 || r.Length < 8.0 || r.Length / Math.Max(0.1, r.Width) < 1.6)
		{
			return false;
		}
		if (roof.Planes.Count != 1 || roof.Planes[0].SlopeDeg > 10.0)
		{
			return false;
		}
		Pt u = r.U;
		Pt end1 = new Pt(r.Center.X + u.X * (r.Length / 2.0 + 2.0), r.Center.Y + u.Y * (r.Length / 2.0 + 2.0));
		Pt end2 = new Pt(r.Center.X - u.X * (r.Length / 2.0 + 2.0), r.Center.Y - u.Y * (r.Length / 2.0 + 2.0));
		double d1 = roof.ZAt(end1.X, end1.Y) - gm.ZAt(end1.X, end1.Y);
		double d2 = roof.ZAt(end2.X, end2.Y) - gm.ZAt(end2.X, end2.Y);
		Pt v = new Pt(-u.Y, u.X);
		Pt side1 = new Pt(r.Center.X + v.X * (r.Width / 2.0 + 2.0), r.Center.Y + v.Y * (r.Width / 2.0 + 2.0));
		Pt side2 = new Pt(r.Center.X - v.X * (r.Width / 2.0 + 2.0), r.Center.Y - v.Y * (r.Width / 2.0 + 2.0));
		double s1 = roof.ZAt(side1.X, side1.Y) - gm.ZAt(side1.X, side1.Y);
		double s2 = roof.ZAt(side2.X, side2.Y) - gm.ZAt(side2.X, side2.Y);
		double centre = roof.ZAt(r.Center.X, r.Center.Y) - gm.ZAt(r.Center.X, r.Center.Y);
		bool endsAtGround = Math.Max(d1, d2) <= 2.2;
		bool sidesHigh = Math.Min(s1, s2) >= 2.5;
		return endsAtGround && sidesHigh && centre >= 1.0;
	}

	// ------------------------------------------------------------------ walls, fences, towers

	private sealed class Comp
	{
		public List<int> Pts = new List<int>();
	}

	private static List<Comp> Cluster(CityCloud c, GridSpec spec, Func<int, bool> sel, double link)
	{
		// cells of the link size
		c.Bounds(out double x0, out double y0, out double _, out double x1, out double y1, out double _);
		GridSpec ls = GridSpec.Cover(x0, y0, x1, y1, link, 1);
		PointGrid pg = new PointGrid(c, ls, sel);
		int cells = (int)ls.Cells;
		bool[] mask = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			mask[i] = pg.Start[i + 1] > pg.Start[i];
		}
		int[] lab = Morph.Label(mask, ls.Nx, ls.Ny, out int n);
		Comp[] comps = new Comp[n + 1];
		for (int k = 1; k <= n; k++)
		{
			comps[k] = new Comp();
		}
		for (int i = 0; i < cells; i++)
		{
			if (lab[i] > 0)
			{
				for (int k = pg.Start[i]; k < pg.Start[i + 1]; k++)
				{
					comps[lab[i]].Pts.Add(pg.Order[k]);
				}
			}
		}
		return comps.Skip(1).ToList();
	}

	private static List<CityObject> FindLinear(CityCloud c, GridSpec spec, GroundModel gm, CityOptions opt, double cell, Func<bool> cancelled)
	{
		List<CityObject> res = new List<CityObject>();
		Func<int, bool> sel = (int i) => c.Class[i] == LasClass.PermanentOverground || c.Class[i] == LasClass.TransmissionTower || c.Class[i] == LasClass.WireConnector;
		List<Comp> comps = Cluster(c, spec, sel, 1.6);
		string optHash = CityBuilder.OptionsHash(opt, cell);
		foreach (Comp comp in comps)
		{
			if (cancelled != null && cancelled())
			{
				throw new OperationCanceledException();
			}
			if (comp.Pts.Count < 12)
			{
				continue;
			}
			List<double> hs = comp.Pts.Select((int i) => c.Z[i] - gm.ZAt(c.X[i], c.Y[i])).ToList();
			double h95 = CityMath.Percentile(hs, 0.95);
			if (h95 < 0.6)
			{
				continue;
			}
			List<Pt> xy = comp.Pts.Select((int i) => new Pt(c.X[i], c.Y[i])).ToList();
			OrientedRect r = Poly.MinAreaRect(xy);
			double length = r.Length;
			double width = r.Width;
			bool linear = length >= 4.0 && comp.Pts.Count >= 30 && length / Math.Max(0.3, width) >= 5.0;
			if (linear)
			{
				res.AddRange(Segments(c, gm, comp.Pts, opt, optHash));
			}
			else if (opt.DetectTowers && h95 >= 5.0 && length * Math.Max(width, 0.5) <= 120.0 && comp.Pts.Count(i => c.Class[i] == LasClass.TransmissionTower || c.Class[i] == LasClass.WireConnector) * 2 >= comp.Pts.Count)
			{
				CityObject t = TowerObject(c, spec, gm, comp.Pts, cell, optHash, opt);
				if (t != null)
				{
					res.Add(t);
				}
			}
		}
		return res;
	}

	private static CityObject TowerObject(CityCloud c, GridSpec spec, GroundModel gm, List<int> pts, double cell, string optHash, CityOptions opt)
	{
		BlockFinderOptions bo = new BlockFinderOptions
		{
			Cell = cell,
			MinArea = 1.0,
			MinHeight = 3.0,
			Regularize = opt.RegularizeFootprints,
			SquareAngle = opt.SquareAngle,
			HoleFill = 2.0,
			Snap = false
		};
		HashSet<int> set = new HashSet<int>(pts);
		List<BuildingBlock> blocks = BlockFinder.Find(c, spec, gm, (int i) => set.Contains(i), bo);
		if (blocks.Count == 0)
		{
			// too thin for the grid: a small square around the points
			double cx = pts.Average((int i) => c.X[i]);
			double cy = pts.Average((int i) => c.Y[i]);
			double half = Math.Max(0.4, pts.Max((int i) => Math.Max(Math.Abs(c.X[i] - cx), Math.Abs(c.Y[i] - cy))));
			blocks.Add(new BuildingBlock
			{
				Footprint = new Polygon(new Pt[4]
				{
					new Pt(cx - half, cy - half),
					new Pt(cx + half, cy - half),
					new Pt(cx + half, cy + half),
					new Pt(cx - half, cy + half)
				}),
				Points = pts.ToArray(),
				MedianHeight = 5.0
			});
		}
		BuildingBlock b = blocks.OrderByDescending((BuildingBlock q) => q.Points.Length).First();
		List<double> tops = b.Points.Select((int i) => c.Z[i]).OrderByDescending((double z) => z).Take(Math.Max(3, b.Points.Length / 10)).ToList();
		double topZ = CityMath.Median(tops);
		CityObject o = new CityObject
		{
			Kind = CityKind.Tower,
			Footprint = b.Footprint,
			BaseZ = CityBuilder.BaseHeight(b.Footprint, gm, opt.BaseMode),
			Roof = RoofSpec.Flat(topZ),
			Lod = 1,
			PointCount = pts.Count,
			Confidence = 0.7
		};
		o.Fingerprint = CityBuilder.Fingerprint(c, pts, optHash);
		return o;
	}

	private static List<CityObject> Segments(CityCloud c, GroundModel gm, List<int> pts, CityOptions opt, string optHash)
	{
		List<CityObject> res = new List<CityObject>();
		List<int> remaining = new List<int>(pts);
		CityRng rng = new CityRng(opt.Seed + pts.Count);
		for (int round = 0; round < 6 && remaining.Count >= 12; round++)
		{
			int bestCount = 0;
			Pt bp = default(Pt);
			Pt bd = default(Pt);
			for (int it = 0; it < 160; it++)
			{
				int i = remaining[rng.Int(remaining.Count)];
				int j = remaining[rng.Int(remaining.Count)];
				Pt a = new Pt(c.X[i], c.Y[i]);
				Pt b = new Pt(c.X[j], c.Y[j]);
				double len = a.Dist(b);
				if (len < 2.0)
				{
					continue;
				}
				Pt d = new Pt((b.X - a.X) / len, (b.Y - a.Y) / len);
				int cnt = 0;
				foreach (int q in remaining)
				{
					Pt p = new Pt(c.X[q], c.Y[q]);
					double dist = Math.Abs((p - a).Cross(d));
					if (dist <= 0.35)
					{
						cnt++;
					}
				}
				if (cnt > bestCount)
				{
					bestCount = cnt;
					bp = a;
					bd = d;
				}
			}
			if (bestCount < 12)
			{
				break;
			}
			// refine: principal axis of the inliers
			List<int> inl = remaining.Where((int q) => Math.Abs((new Pt(c.X[q], c.Y[q]) - bp).Cross(bd)) <= 0.35).ToList();
			OrientedRect r = Poly.MinAreaRect(inl.Select((int q) => new Pt(c.X[q], c.Y[q])).ToList());
			Pt u = r.U;
			Pt mean = new Pt(inl.Average((int q) => c.X[q]), inl.Average((int q) => c.Y[q]));
			List<int> inl2 = remaining.Where((int q) => Math.Abs((new Pt(c.X[q], c.Y[q]) - mean).Cross(u)) <= 0.35).ToList();
			if (inl2.Count < 12)
			{
				break;
			}
			CityObject o = SegmentObject(c, gm, inl2, mean, u, opt, optHash);
			HashSet<int> gone = new HashSet<int>(inl2);
			remaining.RemoveAll((int q) => gone.Contains(q));
			if (o != null)
			{
				res.Add(o);
			}
		}
		return res;
	}

	private static CityObject SegmentObject(CityCloud c, GroundModel gm, List<int> pts, Pt mean, Pt u, CityOptions opt, string optHash)
	{
		Pt v = new Pt(-u.Y, u.X);
		List<double> s = pts.Select((int i) => (new Pt(c.X[i], c.Y[i]) - mean).Dot(u)).ToList();
		List<double> t = pts.Select((int i) => (new Pt(c.X[i], c.Y[i]) - mean).Dot(v)).ToList();
		double s0 = CityMath.Percentile(s, 0.01);
		double s1 = CityMath.Percentile(s, 0.99);
		double length = s1 - s0;
		if (length < 2.0)
		{
			return null;
		}
		List<double> h = pts.Select((int i) => c.Z[i] - gm.ZAt(c.X[i], c.Y[i])).ToList();
		double h95 = CityMath.Percentile(h, 0.95);
		if (h95 < 0.6 || h95 > 12.0)
		{
			return null;
		}
		// occupancy of the vertical face: share of 0.5 m x 0.5 m bins along the segment that hold a return
		int nu = Math.Max(1, (int)Math.Ceiling(length / 0.5));
		int nz = Math.Max(1, (int)Math.Ceiling(h95 / 0.5));
		bool[,] occ = new bool[nu, nz];
		for (int k = 0; k < pts.Count; k++)
		{
			int iu = (int)Math.Min(nu - 1, Math.Max(0, Math.Floor((s[k] - s0) / 0.5)));
			int iz = (int)Math.Min(nz - 1, Math.Max(0, Math.Floor(h[k] / 0.5)));
			occ[iu, iz] = true;
		}
		int occupied = 0;
		for (int a = 0; a < nu; a++)
		{
			for (int b = 0; b < nz; b++)
			{
				if (occ[a, b])
				{
					occupied++;
				}
			}
		}
		double occupancy = (double)occupied / (nu * nz);
		double lateral = Math.Sqrt(Math.Max(0.0, t.Select((double q) => q * q).Average() - Math.Pow(t.Average(), 2.0)));
		int multi = 0;
		foreach (int i in pts)
		{
			if (c.NumberOfReturns[i] > 1 && c.ReturnNumber[i] < c.NumberOfReturns[i])
			{
				multi++;
			}
		}
		double multiFrac = (double)multi / pts.Count;
		// a fence lets pulses through (many first-of-several returns), shows a sparse face and has no measurable thickness
		bool wall = !(multiFrac >= 0.5 || occupancy < 0.45 && lateral < 0.10);
		if (occupancy < (wall ? 0.3 : 0.1))
		{
			return null;
		}
		if (wall && !opt.DetectWalls || !wall && !opt.DetectFences)
		{
			return null;
		}
		double thickness = FenceThickness;
		if (wall)
		{
			List<double> topT = new List<double>();
			for (int k = 0; k < pts.Count; k++)
			{
				if (h[k] >= 0.85 * h95)
				{
					topT.Add(t[k]);
				}
			}
			double w = topT.Count >= 8 ? CityMath.Percentile(topT, 0.95) - CityMath.Percentile(topT, 0.05) : 0.3;
			thickness = Math.Max(0.2, Math.Min(1.2, w));
		}
		// top surface: plane through the highest returns, flat when it would be steep
		List<int> top = new List<int>();
		for (int k = 0; k < pts.Count; k++)
		{
			if (h[k] >= 0.8 * h95)
			{
				top.Add(pts[k]);
			}
		}
		Plane3 plane;
		double zTop = CityMath.Median(top.Select((int i) => c.Z[i]).ToList());
		plane = new Plane3(0.0, 0.0, zTop);
		if (top.Count >= 10 && CityMath.FitPlane(c.X, c.Y, c.Z, top, out Plane3 fp, out double _) && fp.SlopeDeg <= 15.0)
		{
			// a sloping top only along the wall (across it the wall is thin)
			plane = fp;
		}
		Pt p0 = new Pt(mean.X + u.X * s0, mean.Y + u.Y * s0);
		Pt p1 = new Pt(mean.X + u.X * s1, mean.Y + u.Y * s1);
		double half = thickness / 2.0;
		Polygon fpoly = new Polygon(new Pt[4]
		{
			new Pt(p0.X - v.X * half, p0.Y - v.Y * half),
			new Pt(p1.X - v.X * half, p1.Y - v.Y * half),
			new Pt(p1.X + v.X * half, p1.Y + v.Y * half),
			new Pt(p0.X + v.X * half, p0.Y + v.Y * half)
		});
		double baseZ = Math.Min(gm.ZAt(p0.X, p0.Y), gm.ZAt(p1.X, p1.Y));
		CityObject o = new CityObject
		{
			Kind = wall ? CityKind.Wall : CityKind.Fence,
			Footprint = fpoly,
			Line = new Pt[2] { p0, p1 },
			Thickness = thickness,
			BaseZ = baseZ,
			Roof = new RoofSpec { Type = RoofType.Flat, Source = "measured", Coverage = 1.0 },
			Lod = 1,
			PointCount = pts.Count,
			Confidence = wall ? 0.85 : 0.6
		};
		o.Roof.Planes.Add(plane);
		o.Attributes["occupancy"] = occupancy.ToString("F2", CultureInfo.InvariantCulture);
		o.Attributes["throughReturns"] = multiFrac.ToString("F2", CultureInfo.InvariantCulture);
		if (!wall)
		{
			o.Attributes["thickness"] = "nominal";
		}
		o.Fingerprint = CityBuilder.Fingerprint(c, pts, optHash);
		return o;
	}
}
