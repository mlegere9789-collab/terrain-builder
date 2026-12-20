using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Figures;

public sealed class CrowdMember
{
	/// <summary>Index into <see cref="CrowdResult.Variants"/>.</summary>
	public int Variant;

	public double X;

	public double Y;

	/// <summary>Degrees clockwise from the model's +Y axis.</summary>
	public double HeadingDeg;

	/// <summary>Instance scale (about 1; small differences in height between people who share a model).</summary>
	public double Scale = 1.0;

	/// <summary>Members of one group (family, pair) share a number; -1 for people on their own.</summary>
	public int Group = -1;
}

public sealed class CrowdResult
{
	public List<CrowdMember> Members = new List<CrowdMember>();

	public List<FigurePersonOptions> Variants = new List<FigurePersonOptions>();

	public List<Msg> Messages = new List<Msg>();

	public int Requested;

	public double AreaSquareMetres;

	public double MinSpacing;
}

/// <summary>Plans where people stand in an area and what each of them looks like. Pure computation in metres.</summary>
public static class CrowdPlanner
{
	// age bands: 0-4, 5-9, 10-14, 15-19, 20-29, 30-39, 40-49, 50-59, 60-69, 70-79, 80-99 (shares in percent of a neutral demographic profile)
	private static readonly double[][] ProfileBands =
	{
		new[] { 5.5, 6.0, 6.0, 6.0, 13.0, 13.5, 13.0, 12.5, 10.0, 6.0, 4.5 },   // Mixed
		new[] { 10.0, 10.0, 10.0, 10.0, 24.0, 14.0, 8.0, 5.0, 4.0, 3.0, 2.0 },  // Young
		new[] { 5.0, 5.5, 5.5, 5.5, 13.0, 16.0, 16.0, 15.0, 10.0, 5.0, 3.0 },   // Mature
		new[] { 3.0, 3.5, 4.0, 4.0, 9.0, 10.0, 12.0, 16.0, 18.0, 13.0, 7.5 },   // Ageing
		new[] { 30.0, 30.0, 30.0, 5.0, 2.0, 1.5, 1.0, 0.5, 0.0, 0.0, 0.0 },     // Children
		new[] { 0.0, 0.0, 1.0, 12.0, 60.0, 18.0, 5.0, 2.0, 1.0, 1.0, 0.0 }      // YoungAdults
	};

	private static readonly double[] BandLo = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80 };

	private static readonly double[] BandHi = { 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 98 };

	public const double MinCrowdAge = 3.0;

	public static double[] AgeBands(CrowdProfile p) => (double[])ProfileBands[(int)p].Clone();

	public static double PolygonArea(IList<V2> poly)
	{
		double a = 0;
		for (int i = 0; i < poly.Count; i++)
		{
			V2 p = poly[i], q = poly[(i + 1) % poly.Count];
			a += p.X * q.Y - q.X * p.Y;
		}
		return Math.Abs(a) * 0.5;
	}

	public static bool Inside(IList<V2> poly, double x, double y)
	{
		bool inside = false;
		for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
		{
			V2 a = poly[i], b = poly[j];
			if (((a.Y > y) != (b.Y > y)) && (x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X))
			{
				inside = !inside;
			}
		}
		return inside;
	}

	public static double DistanceToBoundary(IList<V2> poly, double x, double y)
	{
		double best = double.MaxValue;
		for (int i = 0; i < poly.Count; i++)
		{
			V2 a = poly[i], b = poly[(i + 1) % poly.Count];
			double dx = b.X - a.X, dy = b.Y - a.Y;
			double l2 = dx * dx + dy * dy;
			double t = l2 < 1e-12 ? 0 : M.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / l2, 0, 1);
			double px = a.X + t * dx - x, py = a.Y + t * dy - y;
			best = Math.Min(best, Math.Sqrt(px * px + py * py));
		}
		return best;
	}

	/// <summary>Heading in degrees clockwise from +Y for a direction (dx, dy).</summary>
	public static double HeadingOf(double dx, double dy) => Math.Atan2(dx, dy) / M.Deg;

	public static CrowdResult Plan(IList<V2> polygon, FigureCrowdOptions o)
	{
		CrowdResult res = new CrowdResult();
		if (polygon == null || polygon.Count < 3 || PolygonArea(polygon) < 1e-6)
		{
			throw new TerraException(FigureMessages.E1322(polygon == null ? 0 : polygon.Count));
		}
		Rng rng = new Rng(o.Seed);
		double area = PolygonArea(polygon);
		res.AreaSquareMetres = area;
		double spacing = M.Clamp(o.MinSpacing, 0.2, 3.0);
		res.MinSpacing = spacing;
		int wanted = o.Count > 0 ? o.Count : (int)Math.Round(M.Clamp(o.DensityPerSquareMetre, 0.001, 4.0) * area);
		wanted = M.Clamp(wanted, 1, 20000);
		res.Requested = wanted;
		int variants = M.Clamp(o.Variants, 1, 200);
		variants = Math.Min(variants, wanted);
		for (int v = 0; v < variants; v++)
		{
			res.Variants.Add(MakeVariant(rng, o));
		}
		double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
		double cx = 0, cy = 0;
		foreach (V2 p in polygon)
		{
			minX = Math.Min(minX, p.X);
			maxX = Math.Max(maxX, p.X);
			minY = Math.Min(minY, p.Y);
			maxY = Math.Max(maxY, p.Y);
			cx += p.X;
			cy += p.Y;
		}
		cx /= polygon.Count;
		cy /= polygon.Count;
		if (!Inside(polygon, cx, cy))
		{
			// concave outline: take the middle of the bounding box that is inside, else a vertex-weighted point
			cx = (minX + maxX) / 2;
			cy = (minY + maxY) / 2;
		}
		double edge = Math.Min(0.15, spacing * 0.3);
		Grid grid = new Grid(spacing);
		List<V2> centres = new List<V2>();
		double radius = Math.Sqrt(area / Math.PI);
		int attempts = 0;
		int maxAttempts = wanted * 60 + 2000;
		int groupId = 0;
		double flowRad = o.FlowDeg;
		if (o.Arrangement == CrowdArrangement.Queue)
		{
			PlaceQueue(res, polygon, o, rng, cx, cy, spacing, wanted, edge, grid, centres, variants);
		}
		else
		{
			while (res.Members.Count < wanted && attempts < maxAttempts)
			{
				attempts++;
				double x = rng.Range(minX, maxX), y = rng.Range(minY, maxY);
				if (!Inside(polygon, x, y) || DistanceToBoundary(polygon, x, y) < edge)
				{
					continue;
				}
				if (o.Arrangement == CrowdArrangement.Gathering)
				{
					double r = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
					double sigma = 0.55 * radius;
					if (rng.NextDouble() > Math.Exp(-0.5 * (r / sigma) * (r / sigma)))
					{
						continue;
					}
				}
				if (grid.Conflict(centres, x, y, spacing))
				{
					continue;
				}
				int remaining = wanted - res.Members.Count;
				bool asGroup = remaining >= 2 && rng.NextDouble() < M.Clamp(o.GroupShare, 0, 1) * 0.55;
				double heading = HeadingFor(o, rng, x, y, cx, cy);
				if (!asGroup)
				{
					Add(res, grid, centres, x, y, heading, rng, rng.Int(0, variants), -1);
					continue;
				}
				int size = remaining >= 3 && rng.NextDouble() < 0.35 ? 3 : 2;
				List<V2> slots = GroupSlots(rng, x, y, heading, size, spacing, o.Arrangement);
				bool ok = true;
				double gmin = spacing * 0.7;
				for (int k = 0; k < slots.Count && ok; k++)
				{
					if (!Inside(polygon, slots[k].X, slots[k].Y) || DistanceToBoundary(polygon, slots[k].X, slots[k].Y) < edge || grid.Conflict(centres, slots[k].X, slots[k].Y, spacing))
					{
						ok = false;
					}
					for (int m = 0; m < k && ok; m++)
					{
						double dx = slots[k].X - slots[m].X, dy = slots[k].Y - slots[m].Y;
						if (dx * dx + dy * dy < gmin * gmin)
						{
							ok = false;
						}
					}
				}
				if (!ok)
				{
					Add(res, grid, centres, x, y, heading, rng, rng.Int(0, variants), -1);
					continue;
				}
				// family: the first member is an adult, the others may be a child; couples keep similar ages
				for (int k = 0; k < slots.Count; k++)
				{
					double hd = o.Arrangement == CrowdArrangement.Gathering ? HeadingFor(o, rng, slots[k].X, slots[k].Y, cx, cy) : heading + rng.Range(-12, 12);
					if (o.Arrangement == CrowdArrangement.Scattered && size == 2 && rng.NextDouble() < 0.4)
					{
						// two people talking: they face each other
						hd = HeadingOf(slots[1 - k].X - slots[k].X, slots[1 - k].Y - slots[k].Y);
					}
					Add(res, grid, centres, slots[k].X, slots[k].Y, hd, rng, rng.Int(0, variants), groupId);
				}
				groupId++;
			}
		}
		if (res.Members.Count < wanted)
		{
			res.Messages.Add(FigureMessages.W1332(res.Members.Count, wanted, spacing));
		}
		res.Messages.Add(FigureMessages.I1336(res.Members.Count, res.Variants.Count));
		return res;
	}

	private static double HeadingFor(FigureCrowdOptions o, Rng rng, double x, double y, double cx, double cy)
	{
		switch (o.Arrangement)
		{
		case CrowdArrangement.Flow:
		case CrowdArrangement.Queue:
			return o.FlowDeg + rng.Normal() * 8.0;
		case CrowdArrangement.Gathering:
			return HeadingOf(cx - x, cy - y) + rng.Normal() * 18.0;
		default:
			return rng.Range(-180, 180);
		}
	}

	private static List<V2> GroupSlots(Rng rng, double x, double y, double heading, int size, double spacing, CrowdArrangement arr)
	{
		List<V2> slots = new List<V2>();
		double h = heading * M.Deg;
		// side-by-side perpendicular to the heading when walking, in a loose circle otherwise
		double gap = spacing * 0.95;
		if (arr == CrowdArrangement.Flow)
		{
			double px = Math.Cos(h), py = -Math.Sin(h);
			for (int k = 0; k < size; k++)
			{
				double off = (k - (size - 1) / 2.0) * gap;
				slots.Add(new V2(x + px * off, y + py * off));
			}
		}
		else
		{
			for (int k = 0; k < size; k++)
			{
				double a = rng.Range(0, 2 * Math.PI) * 0.0 + (2 * Math.PI * k / size) + h;
				slots.Add(new V2(x + Math.Cos(a) * gap * 0.55, y + Math.Sin(a) * gap * 0.55));
			}
		}
		return slots;
	}

	private static void Add(CrowdResult res, Grid grid, List<V2> centres, double x, double y, double heading, Rng rng, int variant, int group)
	{
		CrowdMember m = new CrowdMember { X = x, Y = y, HeadingDeg = NormalizeDeg(heading), Variant = variant, Scale = 1.0 + 0.025 * M.Clamp(rng.Normal(), -2, 2), Group = group };
		res.Members.Add(m);
		centres.Add(new V2(x, y));
		grid.Add(x, y, centres.Count - 1);
	}

	public static double NormalizeDeg(double d)
	{
		d %= 360.0;
		if (d > 180)
		{
			d -= 360;
		}
		else if (d <= -180)
		{
			d += 360;
		}
		return d;
	}

	private static void PlaceQueue(CrowdResult res, IList<V2> polygon, FigureCrowdOptions o, Rng rng, double cx, double cy, double spacing, int wanted, double edge, Grid grid, List<V2> centres, int variants)
	{
		double h = o.FlowDeg * M.Deg;
		double dx = Math.Sin(h), dy = Math.Cos(h);
		double gap = Math.Max(spacing, 0.75);
		// find the far end of the area against the queue direction, then walk along the line through the centre
		double minT = double.MaxValue, maxT = double.MinValue;
		foreach (V2 p in polygon)
		{
			double t = (p.X - cx) * dx + (p.Y - cy) * dy;
			minT = Math.Min(minT, t);
			maxT = Math.Max(maxT, t);
		}
		// people stand along the line facing the flow direction; the head of the queue is at the maxT end
		int lines = 1;
		double px = -dy, py = dx;
		int placed = 0;
		for (int line = 0; line < 40 && placed < wanted; line++)
		{
			double side = ((line + 1) / 2) * (line % 2 == 0 ? 1 : -1) * gap * 1.6;
			for (double t = maxT; t >= minT && placed < wanted; t -= gap)
			{
				double x = cx + dx * t + px * side + rng.Normal() * 0.04;
				double y = cy + dy * t + py * side + rng.Normal() * 0.04;
				if (Inside(polygon, x, y) && DistanceToBoundary(polygon, x, y) >= edge && !grid.Conflict(centres, x, y, spacing))
				{
					Add(res, grid, centres, x, y, o.FlowDeg + rng.Normal() * 4.0, rng, rng.Int(0, variants), -1);
					placed++;
				}
			}
		}
	}

	private sealed class Grid
	{
		private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
		private readonly double _s;

		public Grid(double cell)
		{
			_s = cell;
		}

		private long Key(int ix, int iy) => ((long)ix << 32) ^ (uint)iy;

		public void Add(double x, double y, int index)
		{
			long k = Key((int)Math.Floor(x / _s), (int)Math.Floor(y / _s));
			if (!_cells.TryGetValue(k, out List<int> l))
			{
				l = new List<int>();
				_cells[k] = l;
			}
			l.Add(index);
		}

		public bool Conflict(List<V2> centres, double x, double y, double r)
		{
			int ix = (int)Math.Floor(x / _s), iy = (int)Math.Floor(y / _s);
			for (int a = -1; a <= 1; a++)
			{
				for (int b = -1; b <= 1; b++)
				{
					if (_cells.TryGetValue(Key(ix + a, iy + b), out List<int> l))
					{
						foreach (int i in l)
						{
							double dx = centres[i].X - x, dy = centres[i].Y - y;
							if (dx * dx + dy * dy < r * r)
							{
								return true;
							}
						}
					}
				}
			}
			return false;
		}
	}

	// ------------------------------------------------------------------ people
	private static readonly FigureActivity[] ScatterAct = { FigureActivity.Stand, FigureActivity.StandRelaxed, FigureActivity.Walk, FigureActivity.Talk, FigureActivity.PhoneText, FigureActivity.ReadStanding, FigureActivity.HandsInPockets, FigureActivity.ArmsCrossed, FigureActivity.CarryBag, FigureActivity.Photograph };

	private static readonly FigureActivity[] GatherAct = { FigureActivity.Stand, FigureActivity.StandRelaxed, FigureActivity.Talk, FigureActivity.ArmsCrossed, FigureActivity.HandsInPockets, FigureActivity.Photograph, FigureActivity.PhoneText };

	private static readonly FigureActivity[] QueueAct = { FigureActivity.Stand, FigureActivity.StandRelaxed, FigureActivity.HandsInPockets, FigureActivity.PhoneText, FigureActivity.ArmsCrossed, FigureActivity.CarryBag };

	private static readonly FigureActivity[] FlowAct = { FigureActivity.Walk, FigureActivity.Walk, FigureActivity.Walk, FigureActivity.Walk, FigureActivity.Walk, FigureActivity.CarryBag, FigureActivity.Jog };

	private static readonly FigureHairStyle[] HairMale = { FigureHairStyle.Buzz, FigureHairStyle.Short, FigureHairStyle.Short, FigureHairStyle.Medium, FigureHairStyle.Curly, FigureHairStyle.Bald };

	private static readonly FigureHairStyle[] HairFemale = { FigureHairStyle.Short, FigureHairStyle.Medium, FigureHairStyle.Long, FigureHairStyle.Long, FigureHairStyle.Ponytail, FigureHairStyle.Bun, FigureHairStyle.Curly };

	private static readonly string[] HairColours = { "Black", "Black", "Black", "DarkBrown", "DarkBrown", "Brown", "Brown", "Blonde", "Auburn", "Ginger", "Chestnut" };

	private static readonly string[] EyeColours = { "DarkBrown", "Brown", "Brown", "Hazel", "Green", "Blue", "Grey", "Amber" };

	private static double SampleAge(Rng rng, CrowdProfile profile)
	{
		double[] w = ProfileBands[(int)profile];
		int band = rng.Weighted(w);
		double a = rng.Range(BandLo[band], BandHi[band]);
		return Math.Max(MinCrowdAge, a);
	}

	public static FigurePersonOptions MakeVariant(Rng rng, FigureCrowdOptions o)
	{
		FigurePersonOptions s = new FigurePersonOptions();
		s.Age = Math.Round(SampleAge(rng, o.Profile), 1);
		s.Sex = rng.Chance(0.5) ? FigureSex.Female : FigureSex.Male;
		s.HeightPercentile = M.Clamp(50.0 + rng.Normal() * 22.0, 2, 98);
		s.BuildPercentile = M.Clamp(50.0 + rng.Normal() * 24.0, 3, 97);
		double lo = M.Clamp(Math.Min(o.SkinShadeMin, o.SkinShadeMax), 0, 1), hi = M.Clamp(Math.Max(o.SkinShadeMin, o.SkinShadeMax), 0, 1);
		s.SkinShade = Math.Round(rng.Range(lo, hi), 3);
		s.HairColour = HairColours[rng.Int(0, HairColours.Length)];
		s.EyeColour = EyeColours[rng.Int(0, EyeColours.Length)];
		bool female = s.Sex == FigureSex.Female;
		s.HairStyle = s.Age < 6 ? FigureHairStyle.Short : (female ? HairFemale[rng.Int(0, HairFemale.Length)] : HairMale[rng.Int(0, HairMale.Length)]);
		if (!female && s.Age > 55 && rng.Chance(0.35))
		{
			s.HairStyle = FigureHairStyle.Bald;
		}
		s.Top = female && s.Age > 12 && rng.Chance(0.18) ? FigureTop.Dress : (FigureTop)rng.Weighted(new[] { 0.0, 4.0, 2.5, 1.0, 2.0, 0.0 });
		s.TopColour = Pick(rng, FigureColours.Clothes);
		s.Bottom = s.Top == FigureTop.Dress ? FigureBottom.None : (FigureBottom)(1 + rng.Weighted(new[] { 6.0, 1.5, female ? 1.5 : 0.0 }));
		s.BottomColour = Pick(rng, new[] { "Navy", "Black", "Charcoal", "Denim", "Khaki", "Grey", "Brown", "Olive", "Beige", "Burgundy" });
		s.Shoes = (FigureShoes)rng.Weighted(new[] { 0.0, 7.0, 1.2, 0.8 });
		s.ShoeColour = Pick(rng, new[] { "Black", "Brown", "White", "Grey", "Navy", "DarkBrown" });
		s.Hat = (FigureHat)rng.Weighted(new[] { 12.0, 1.2, 0.8, 0.5 });
		s.HatColour = Pick(rng, FigureColours.Clothes);
		s.Backpack = s.Age > 5 && rng.Chance(0.14);
		s.Glasses = s.Age > 8 && rng.Chance(0.16);
		s.Posture = Math.Round(rng.Range(0.0, 0.4), 2);
		switch (o.Arrangement)
		{
		case CrowdArrangement.Flow:
			s.Activity = FlowAct[rng.Int(0, FlowAct.Length)];
			break;
		case CrowdArrangement.Gathering:
			s.Activity = GatherAct[rng.Int(0, GatherAct.Length)];
			break;
		case CrowdArrangement.Queue:
			s.Activity = QueueAct[rng.Int(0, QueueAct.Length)];
			break;
		default:
			s.Activity = ScatterAct[rng.Int(0, ScatterAct.Length)];
			break;
		}
		if (s.Age < 14 && rng.Chance(0.25) && o.Arrangement != CrowdArrangement.Queue)
		{
			s.Activity = rng.Chance(0.5) ? FigureActivity.Run : FigureActivity.Jump;
		}
		s.Activity = ActivityRules.Allowed(s.Age, s.Activity);
		s.Phase = Math.Round(rng.NextDouble(), 3);
		s.Intensity = Math.Round(rng.Range(0.3, 0.8), 2);
		return s;
	}

	private static string Pick(Rng rng, string[] list) => list[rng.Int(0, list.Length)];
}

/// <summary>A point in the plan (metres).</summary>
public readonly struct V2
{
	public readonly double X;

	public readonly double Y;

	public V2(double x, double y)
	{
		X = x;
		Y = y;
	}

	public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###})", X, Y);
}
