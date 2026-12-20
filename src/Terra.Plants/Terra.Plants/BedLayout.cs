using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Flora;

namespace Terra.Plants;

public enum LayoutStyle
{
	/// <summary>Informal masses of each plant, tall at the back.</summary>
	Drifts,
	/// <summary>Straight rows parallel to the front edge, short plants in front.</summary>
	Rows,
	/// <summary>A formal staggered grid, one band per plant.</summary>
	Grid,
	/// <summary>A naturalistic scatter: plants mixed at random without bands.</summary>
	Scatter
}

public enum ViewMode
{
	/// <summary>The bed is seen from one edge: tall plants at the back.</summary>
	Front,
	/// <summary>The bed is seen from all sides: tall plants in the middle.</summary>
	Island
}

public sealed class BedEntry
{
	public string SpeciesId;

	/// <summary>Relative share of the bed area.</summary>
	public double Weight = 1.0;

	/// <summary>Exact number of plants; 0 lets the area and the weight decide.</summary>
	public int Count;
}

public sealed class BedInput
{
	public List<Vec2> Outline = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	public List<BedEntry> Palette = new List<BedEntry>();

	public LayoutStyle Style = LayoutStyle.Drifts;

	public ViewMode View = ViewMode.Front;

	/// <summary>Spacing as a share of the adult spread: 1 = plants just touch when grown; lower plants are packed closer (0.4 to 1.6).</summary>
	public double Density = 0.8;

	/// <summary>Distance kept free along the edge of the bed in metres.</summary>
	public double EdgeBuffer = 0.15;

	/// <summary>Index of the edge that is the front (the side people look from); -1 chooses the longest edge.</summary>
	public int FrontEdge = -1;

	public ulong Seed = 1;

	public int MaxPlants = 5000;

	/// <summary>Ground height in metres at (x, y); NaN = no ground; null = flat.</summary>
	public Func<double, double, double> Ground;
}

public sealed class BedPlant
{
	public PlantSpecies Species;

	public double X;

	public double Y;

	public double Z;

	public double RotationDeg;

	/// <summary>0 = understory (groundcover, bulbs and low fillers), 1 = main planting.</summary>
	public int Layer;

	/// <summary>Depth into the bed, 0 at the front to 1 at the back (0.5 when not meaningful).</summary>
	public double Depth;
}

public sealed class BedResult
{
	public List<BedPlant> Plants = new List<BedPlant>();

	public Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);

	public double Area;

	public int Skipped;

	public List<Msg> Messages = new List<Msg>();

	/// <summary>Index of the edge used as the front.</summary>
	public int FrontEdge;

	public Dictionary<string, double> Spacing = new Dictionary<string, double>(StringComparer.Ordinal);
}

public static class BedLayout
{
	/// <summary>True for plants that go under the main planting: groundcover, bulbs, mats and small fillers.</summary>
	public static bool IsUnderstory(PlantSpecies s)
	{
		return s.Form == PlantForm.Groundcover || s.Form == PlantForm.Bulb || (s.HeightClass <= 2 && s.Form != PlantForm.Tree && s.Form != PlantForm.Shrub && s.Form != PlantForm.Conifer);
	}

	private static double Hash01(int ix, int iy, ulong seed)
	{
		ulong h = seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)ix * 0xBF58476D1CE4E5B9UL + (ulong)(uint)iy * 0x94D049BB133111EBUL;
		h ^= h >> 30;
		h *= 0xBF58476D1CE4E5B9UL;
		h ^= h >> 27;
		h *= 0x94D049BB133111EBUL;
		h ^= h >> 31;
		return (h >> 11) / 9007199254740992.0;
	}

	/// <summary>Smooth value noise in 0..1.</summary>
	public static double Noise(double x, double y, ulong seed)
	{
		int ix = (int)Math.Floor(x);
		int iy = (int)Math.Floor(y);
		double fx = FM.Smooth(x - ix);
		double fy = FM.Smooth(y - iy);
		double a = Hash01(ix, iy, seed);
		double b = Hash01(ix + 1, iy, seed);
		double c = Hash01(ix, iy + 1, seed);
		double d = Hash01(ix + 1, iy + 1, seed);
		return FM.Lerp(FM.Lerp(a, b, fx), FM.Lerp(c, d, fx), fy);
	}

	private static double DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
	{
		double vx = b.X - a.X;
		double vy = b.Y - a.Y;
		double len2 = vx * vx + vy * vy;
		double t = len2 <= 0 ? 0 : FM.Clamp01(((p.X - a.X) * vx + (p.Y - a.Y) * vy) / len2);
		double dx = p.X - (a.X + t * vx);
		double dy = p.Y - (a.Y + t * vy);
		return Math.Sqrt(dx * dx + dy * dy);
	}

	/// <summary>Distance from a point to the nearest edge of the outline or of a hole.</summary>
	public static double DistanceToEdges(Vec2 p, IList<Vec2> outer, IList<IList<Vec2>> holes)
	{
		double best = double.MaxValue;
		Action<IList<Vec2>> scan = delegate(IList<Vec2> ring)
		{
			for (int i = 0; i < ring.Count; i++)
			{
				best = Math.Min(best, DistanceToSegment(p, ring[i], ring[(i + 1) % ring.Count]));
			}
		};
		scan(outer);
		foreach (IList<Vec2> h in holes)
		{
			scan(h);
		}
		return best;
	}

	private static bool Inside(Vec2 p, IList<Vec2> outer, IList<IList<Vec2>> holes)
	{
		if (!Poly.Contains(outer, p))
		{
			return false;
		}
		foreach (IList<Vec2> h in holes)
		{
			if (Poly.Contains(h, p))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>Picks the front edge: the given index, or the longest edge.</summary>
	public static int ChooseFront(IList<Vec2> outline, int requested)
	{
		if (requested >= 0 && requested < outline.Count)
		{
			return requested;
		}
		int best = 0;
		double len = -1;
		for (int i = 0; i < outline.Count; i++)
		{
			double l = Vec2.Distance(outline[i], outline[(i + 1) % outline.Count]);
			if (l > len + 1e-12)
			{
				len = l;
				best = i;
			}
		}
		return best;
	}

	private sealed class Plan
	{
		public PlantSpecies Species;

		public double Spacing;

		public double Share;

		public int Target;

		public double Band0;

		public double Band1;

		public bool Understory;
	}

	public static BedResult Lay(BedInput input)
	{
		if (input.Outline == null || input.Outline.Count < 3)
		{
			throw PlantsErrors.Of(PlantsMessages.BadBed("fewer than three corners"));
		}
		IList<IList<Vec2>> holes = input.Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList();
		string why = Poly.Validate(input.Outline, holes);
		if (why != null)
		{
			throw PlantsErrors.Of(PlantsMessages.BadBed(why));
		}
		if (input.Palette == null || input.Palette.Count == 0)
		{
			throw PlantsErrors.Of(PlantsMessages.EmptyPalette());
		}
		BedResult res = new BedResult();
		res.Area = Poly.NetArea(input.Outline, holes);
		double density = FM.Clamp(input.Density, 0.4, 1.6);
		List<Plan> plans = new List<Plan>();
		foreach (BedEntry e in input.Palette)
		{
			PlantSpecies sp = PlantLibrary.Find(e.SpeciesId);
			if (sp == null)
			{
				throw PlantsErrors.Of(PlantsMessages.UnknownPlant(e.SpeciesId));
			}
			if (plans.Any((Plan p) => p.Species.Id == sp.Id))
			{
				continue;
			}
			Plan pl = new Plan();
			pl.Species = sp;
			pl.Spacing = PlantTraits.Spacing(sp, density);
			if (IsUnderstory(sp))
			{
				// tiny plants are placed as clumps, one object about every 30 cm
				pl.Spacing = Math.Max(pl.Spacing, 0.3);
			}
			pl.Share = Math.Max(0.0, e.Weight);
			pl.Target = Math.Max(0, e.Count);
			pl.Understory = IsUnderstory(sp);
			plans.Add(pl);
			res.Spacing[sp.Id] = pl.Spacing;
		}
		double minSpacing = plans.Min((Plan p) => p.Spacing);
		double estimate = res.Area / (minSpacing * minSpacing * 0.866);
		if (estimate > input.MaxPlants * 4.0)
		{
			throw PlantsErrors.Of(PlantsMessages.TooManyPlants((int)Math.Min(int.MaxValue, Math.Round(estimate)), input.MaxPlants));
		}
		// bands: the main planting is arranged by height from front to back (or from the edge to the middle)
		List<Plan> main = plans.Where((Plan p) => !p.Understory).OrderBy((Plan p) => PlantTraits.HeightTypical(p.Species)).ThenBy((Plan p) => p.Species.Id, StringComparer.Ordinal).ToList();
		double shareSum = main.Sum((Plan p) => p.Share);
		if (shareSum <= 0)
		{
			foreach (Plan p in main)
			{
				p.Share = 1.0;
			}
			shareSum = main.Count;
		}
		double acc = 0;
		foreach (Plan p in main)
		{
			p.Band0 = acc / shareSum;
			acc += p.Share;
			p.Band1 = acc / shareSum;
		}
		int front = ChooseFront(input.Outline, input.FrontEdge);
		res.FrontEdge = front;
		Vec2 a = input.Outline[front];
		Vec2 b = input.Outline[(front + 1) % input.Outline.Count];
		Vec2 along = b - a;
		double alen = along.Length;
		Vec2 dir = alen > 0 ? new Vec2(along.X / alen, along.Y / alen) : new Vec2(1, 0);
		Vec2 normal = new Vec2(-dir.Y, dir.X);
		Vec2 centroid = new Vec2(input.Outline.Average((Vec2 v) => v.X), input.Outline.Average((Vec2 v) => v.Y));
		if ((centroid.X - a.X) * normal.X + (centroid.Y - a.Y) * normal.Y < 0)
		{
			normal = new Vec2(-normal.X, -normal.Y);
		}
		double dmin = double.MaxValue;
		double dmax = double.MinValue;
		foreach (Vec2 v in input.Outline)
		{
			double d = (v.X - a.X) * normal.X + (v.Y - a.Y) * normal.Y;
			dmin = Math.Min(dmin, d);
			dmax = Math.Max(dmax, d);
		}
		double maxEdgeDist = 0;
		if (input.View == ViewMode.Island)
		{
			// the deepest point of the bed: the largest distance to any edge, sampled
			double minX = input.Outline.Min((Vec2 v) => v.X);
			double maxX = input.Outline.Max((Vec2 v) => v.X);
			double minY = input.Outline.Min((Vec2 v) => v.Y);
			double maxY = input.Outline.Max((Vec2 v) => v.Y);
			for (int i = 0; i <= 24; i++)
			{
				for (int j = 0; j <= 24; j++)
				{
					Vec2 q = new Vec2(minX + (maxX - minX) * i / 24.0, minY + (maxY - minY) * j / 24.0);
					if (Inside(q, input.Outline, holes))
					{
						maxEdgeDist = Math.Max(maxEdgeDist, DistanceToEdges(q, input.Outline, holes));
					}
				}
			}
		}
		Func<Vec2, double> depth = delegate(Vec2 p)
		{
			if (input.View == ViewMode.Island)
			{
				return maxEdgeDist <= 0 ? 0.5 : FM.Clamp01(DistanceToEdges(p, input.Outline, holes) / maxEdgeDist);
			}
			double span = Math.Max(1e-9, dmax - dmin);
			return FM.Clamp01(((p.X - a.X) * normal.X + (p.Y - a.Y) * normal.Y - dmin) / span);
		};
		double buffer = Math.Max(0.0, input.EdgeBuffer);
		Rng rng = new Rng(input.Seed);
		double bx0 = input.Outline.Min((Vec2 v) => v.X);
		double bx1 = input.Outline.Max((Vec2 v) => v.X);
		double by0 = input.Outline.Min((Vec2 v) => v.Y);
		double by1 = input.Outline.Max((Vec2 v) => v.Y);
		List<BedPlant> placed = new List<BedPlant>();
		Func<Plan, Vec2, bool> fits = delegate(Plan pl, Vec2 p)
		{
			double rI = pl.Spacing * 0.5;
			foreach (BedPlant q in placed)
			{
				double dx = q.X - p.X;
				double dy = q.Y - p.Y;
				double rJ = res.Spacing[q.Species.Id] * 0.5;
				bool qUnder = q.Layer == 0;
				double need;
				if (pl.Understory && !qUnder)
				{
					need = 0.25 * rJ + 0.3 * rI;
				}
				else if (!pl.Understory && qUnder)
				{
					need = 0.25 * rI + 0.3 * rJ;
				}
				else
				{
					need = (rI + rJ) * 0.92;
				}
				if (dx * dx + dy * dy < need * need)
				{
					return false;
				}
			}
			return true;
		};
		Action<Plan, Vec2, double> add = delegate(Plan pl, Vec2 p, double dep)
		{
			BedPlant bp = new BedPlant();
			bp.Species = pl.Species;
			bp.X = p.X;
			bp.Y = p.Y;
			bp.RotationDeg = rng.Range(0, 360);
			bp.Layer = pl.Understory ? 0 : 1;
			bp.Depth = dep;
			placed.Add(bp);
		};
		// main planting, tallest and widest first so that they get their room
		List<Plan> order = main.OrderByDescending((Plan p) => p.Spacing).ThenBy((Plan p) => p.Species.Id, StringComparer.Ordinal).ToList();
		foreach (Plan pl in order)
		{
			int count = 0;
			List<Vec2> candidates = Candidates(input, pl, a, dir, normal, dmin, dmax, bx0, bx1, by0, by1, rng.Fork(pl.Species.Id), main.Count);
			foreach (Vec2 p in candidates)
			{
				if (pl.Target > 0 && count >= pl.Target)
				{
					break;
				}
				if (!Inside(p, input.Outline, holes) || DistanceToEdges(p, input.Outline, holes) < buffer)
				{
					continue;
				}
				double dep = depth(p);
				if (input.Style != LayoutStyle.Scatter && main.Count > 1)
				{
					double u = BandPosition(input, p, dep, pl);
					if (u < pl.Band0 - 1e-9 || u >= pl.Band1 + (pl.Band1 >= 1.0 - 1e-9 ? 1e-6 : 0.0) - 1e-9)
					{
						continue;
					}
				}
				else if (input.Style == LayoutStyle.Scatter && main.Count > 1)
				{
					double pick = Hash01((int)Math.Floor(p.X * 1000), (int)Math.Floor(p.Y * 1000), input.Seed + 17);
					double u = pick;
					if (u < pl.Band0 - 1e-9 || u >= pl.Band1 + (pl.Band1 >= 1.0 - 1e-9 ? 1e-6 : 0.0) - 1e-9)
					{
						continue;
					}
				}
				if (!fits(pl, p))
				{
					continue;
				}
				add(pl, p, dep);
				count++;
				if (placed.Count > input.MaxPlants)
				{
					throw PlantsErrors.Of(PlantsMessages.TooManyPlants(placed.Count, input.MaxPlants));
				}
			}
		}
		// understory: patches of low plants under and between the main planting; each kind covers its share of the bed
		double allShare = plans.Sum((Plan p) => Math.Max(0.0, p.Share));
		foreach (Plan pl in plans.Where((Plan p) => p.Understory).OrderByDescending((Plan p) => p.Spacing).ThenBy((Plan p) => p.Species.Id, StringComparer.Ordinal))
		{
			List<Vec2> inside = Candidates(input, pl, a, dir, normal, dmin, dmax, bx0, bx1, by0, by1, rng.Fork(pl.Species.Id), 1).Where((Vec2 p) => Inside(p, input.Outline, holes) && DistanceToEdges(p, input.Outline, holes) >= buffer).ToList();
			double share = allShare <= 0 ? 1.0 : Math.Max(0.0, pl.Share) / allShare;
			double wanted = pl.Target > 0 ? pl.Target : Math.Ceiling(res.Area * share / (pl.Spacing * pl.Spacing * 0.866));
			if (inside.Count == 0 || wanted <= 0)
			{
				continue;
			}
			double fraction = Math.Min(1.0, wanted * 1.1 / inside.Count);
			ulong patchSeed = input.Seed + 101 + (ulong)(FM.Hash(pl.Species.Id) % 1000);
			double scale = Math.Max(1.5, pl.Spacing * 6.0);
			List<KeyValuePair<double, Vec2>> scored = inside.Select((Vec2 p) => new KeyValuePair<double, Vec2>(Noise(p.X / scale, p.Y / scale, patchSeed), p)).ToList();
			List<KeyValuePair<double, Vec2>> ranked = scored.OrderByDescending((KeyValuePair<double, Vec2> kv) => kv.Key).ThenBy((KeyValuePair<double, Vec2> kv) => kv.Value.Y).ThenBy((KeyValuePair<double, Vec2> kv) => kv.Value.X).ToList();
			int take = (int)Math.Ceiling(fraction * inside.Count);
			int count = 0;
			foreach (KeyValuePair<double, Vec2> kv in ranked.Take(take))
			{
				if (pl.Target > 0 && count >= pl.Target)
				{
					break;
				}
				if (!fits(pl, kv.Value))
				{
					continue;
				}
				add(pl, kv.Value, depth(kv.Value));
				count++;
				if (placed.Count > input.MaxPlants)
				{
					throw PlantsErrors.Of(PlantsMessages.TooManyPlants(placed.Count, input.MaxPlants));
				}
			}
		}
		if (placed.Count == 0)
		{
			throw PlantsErrors.Of(PlantsMessages.BadBed("the bed is too small for the chosen plants"));
		}
		// ground height
		foreach (BedPlant bp in placed)
		{
			double z = input.Ground == null ? 0.0 : input.Ground(bp.X, bp.Y);
			if (!FM.Finite(z))
			{
				res.Skipped++;
				continue;
			}
			bp.Z = z;
			res.Plants.Add(bp);
		}
		foreach (Plan pl in plans)
		{
			res.Counts[pl.Species.Id] = res.Plants.Count((BedPlant q) => q.Species.Id == pl.Species.Id);
		}
		if (res.Plants.Count == 0)
		{
			throw PlantsErrors.Of(PlantsMessages.NoGround("bed"));
		}
		return res;
	}

	/// <summary>Position of a point along the bands 0..1 (with drifting edges for the informal style).</summary>
	private static double BandPosition(BedInput input, Vec2 p, double depth, Plan pl)
	{
		if (input.Style != LayoutStyle.Drifts)
		{
			return depth;
		}
		double scale = Math.Max(1.2, pl.Spacing * 3.0);
		double n = Noise(p.X / scale, p.Y / scale, input.Seed + 5) - 0.5;
		return FM.Clamp(depth + 0.28 * n, 0.0, 1.0 - 1e-9);
	}

	private static List<Vec2> Candidates(BedInput input, Plan pl, Vec2 origin, Vec2 dir, Vec2 normal, double dmin, double dmax, double bx0, double bx1, double by0, double by1, Rng rng, int bandCount)
	{
		List<Vec2> pts = new List<Vec2>();
		double s = pl.Spacing;
		switch (input.Style)
		{
			case LayoutStyle.Grid:
			case LayoutStyle.Rows:
				{
					// rows parallel to the front edge, in the frame of the edge
					double rowStep = input.Style == LayoutStyle.Grid ? s * 0.866 : s;
					double minAlong = double.MaxValue;
					double maxAlong = double.MinValue;
					foreach (Vec2 v in input.Outline)
					{
						double al = (v.X - origin.X) * dir.X + (v.Y - origin.Y) * dir.Y;
						minAlong = Math.Min(minAlong, al);
						maxAlong = Math.Max(maxAlong, al);
					}
					int row = 0;
					for (double d = dmin + s * 0.5; d <= dmax + 1e-9; d += rowStep, row++)
					{
						double shift = input.Style == LayoutStyle.Grid && row % 2 == 1 ? s * 0.5 : 0.0;
						for (double al = minAlong + s * 0.5 + shift; al <= maxAlong + 1e-9; al += s)
						{
							pts.Add(new Vec2(origin.X + al * dir.X + d * normal.X, origin.Y + al * dir.Y + d * normal.Y));
						}
					}
					break;
				}
			case LayoutStyle.Scatter:
				{
					int n = (int)Math.Min(200000, Math.Max(50, (bx1 - bx0) * (by1 - by0) / (s * s * 0.5)) * 2);
					for (int i = 0; i < n; i++)
					{
						pts.Add(new Vec2(rng.Range(bx0, bx1), rng.Range(by0, by1)));
					}
					break;
				}
			default:
				{
					// hexagonal lattice with a small jitter so that drifts look natural
					double rowStep = s * 0.866;
					int row = 0;
					for (double y = by0 + s * 0.5; y <= by1 + 1e-9; y += rowStep, row++)
					{
						double shift = row % 2 == 1 ? s * 0.5 : 0.0;
						for (double x = bx0 + s * 0.5 + shift; x <= bx1 + 1e-9; x += s)
						{
							pts.Add(new Vec2(x + rng.Range(-0.06, 0.06) * s, y + rng.Range(-0.06, 0.06) * s));
						}
					}
					break;
				}
		}
		return pts;
	}
}
