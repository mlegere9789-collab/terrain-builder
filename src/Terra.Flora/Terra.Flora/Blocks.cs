using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

/// <summary>One tree to plant.</summary>
public sealed class PlantRequest
{
	public string SpeciesId;

	public Vec3 Position;

	public double Height;

	public double RotationDeg;

	public string Tag = "";

	/// <summary>Branch-shape variant to use; -1 lets the planner choose from the position.</summary>
	public int Variant = -1;
}

public sealed class BlockSettings
{
	/// <summary>Different branch structures per species and height class.</summary>
	public int Variants = 4;

	/// <summary>Largest allowed difference between the requested height and the shared block's height (percent).</summary>
	public double HeightTolerancePercent = 5.0;

	public TreeLod Lod = TreeLod.Medium;

	public DateTime Date = new DateTime(2024, 7, 15);

	/// <summary>NaN = not given (refused unless a state is forced: no place is assumed).</summary>
	public double Latitude = double.NaN;

	public LeafState StateOverride;

	/// <summary>Monthly climate of the site (calendar months of the site); in the tropics its dry months decide when the trees lose their leaves. Null = none given.</summary>
	public MonthlyClimate Climate;

	public double CrownScale = 1.0;

	public double Vigour = 1.0;

	public int MaxInstances = 5000;

	public int MaxTriangles = 0;

	public ulong BaseSeed = 1;
}

/// <summary>A shared block definition: the tree is generated once at the nominal height and instanced many times.</summary>
public sealed class BlockDef
{
	public string Name;

	public TreeSpec Spec;

	public double NominalHeight;
}

public sealed class InstancePlan
{
	public string BlockName;

	public Vec3 Position;

	public double RotationDeg;

	/// <summary>Uniform scale to get from the block's nominal height to the requested height.</summary>
	public double Scale;

	/// <summary>Branch-shape variant of the block this instance uses.</summary>
	public int Variant;

	public PlantRequest Source;
}

public sealed class BlockPlan
{
	public List<BlockDef> Blocks = new List<BlockDef>();

	public List<InstancePlan> Instances = new List<InstancePlan>();

	/// <summary>Information about the assumptions of the seasons (see <see cref="SeasonBasis"/>).</summary>
	public List<Msg> Messages = new List<Msg>();
}

public static class BlockPlanner
{
	public const string Prefix = "Terra.Flora.Tree.";

	/// <summary>Ratio between consecutive nominal heights for a tolerance: the scale of any instance stays within 1/sqrt(r) .. sqrt(r) of 1.</summary>
	public static double BucketRatio(double tolerancePercent)
	{
		double t = FM.Clamp(tolerancePercent, 0.5, 40.0) / 100.0;
		double hi = 1.0 + t;
		return hi * hi;
	}

	public static int BucketIndex(double height, double ratio)
	{
		return (int)Math.Round(Math.Log(Math.Max(height, 0.05)) / Math.Log(ratio));
	}

	public static double NominalHeight(int bucket, double ratio)
	{
		return Math.Pow(ratio, bucket);
	}

	public static string NameFor(TreeSpecies sp, int variant, int bucket, LeafState st, TreeLod lod)
	{
		return Prefix + sp.Id + ".v" + variant.ToString(CultureInfo.InvariantCulture) + ".h" + bucket.ToString(CultureInfo.InvariantCulture) + "." + st.Key + ".L" + ((int)lod).ToString(CultureInfo.InvariantCulture);
	}

	public static BlockPlan Plan(IEnumerable<PlantRequest> requests, BlockSettings bs)
	{
		List<PlantRequest> reqs = requests.ToList();
		if (reqs.Count > bs.MaxInstances)
		{
			throw FloraErrors.Of(FloraMessages.TooManyInstances(reqs.Count, bs.MaxInstances));
		}
		if (bs.StateOverride == null && reqs.Count > 0 && (!FM.Finite(bs.Latitude) || Math.Abs(bs.Latitude) > 90.0))
		{
			throw FloraErrors.Of(FloraMessages.NoLatitude());
		}
		double ratio = BucketRatio(bs.HeightTolerancePercent);
		int variants = FM.Clamp(bs.Variants, 1, 16);
		BlockPlan plan = new BlockPlan();
		Dictionary<string, BlockDef> byName = new Dictionary<string, BlockDef>(StringComparer.Ordinal);
		Dictionary<string, LeafState> states = new Dictionary<string, LeafState>(StringComparer.Ordinal);
		foreach (PlantRequest r in reqs)
		{
			TreeSpecies sp = SpeciesLibrary.Find(r.SpeciesId);
			if (sp == null)
			{
				throw FloraErrors.Of(FloraMessages.UnknownSpecies(r.SpeciesId));
			}
			if (!(r.Height >= 0.5) || r.Height > 120.0 || !FM.Finite(r.Height))
			{
				throw FloraErrors.Of(FloraMessages.BadHeight(r.Height));
			}
			LeafState st;
			if (!states.TryGetValue(sp.Id, out st))
			{
				st = bs.StateOverride ?? Seasons.StateOn(sp, bs.Date, bs.Latitude, bs.Climate);
				states[sp.Id] = st;
				// a calendar that is not the temperate one is an assumption, and the person is told
				if (bs.StateOverride == null && sp.Phen != Phenology.Evergreen)
				{
					if (st.Basis == SeasonBasis.TropicalAllYear)
					{
						plan.Messages.Add(FloraMessages.TropicsAllYear(sp, bs.Latitude));
					}
					else if (st.Basis == SeasonBasis.TropicalDrySeason)
					{
						plan.Messages.Add(FloraMessages.TropicsDrySeason(sp, bs.Latitude));
					}
				}
			}
			int bucket = BucketIndex(r.Height, ratio);
			double nominal = NominalHeight(bucket, ratio);
			ulong h = FM.Hash(sp.Id + "|" + r.Position.X.ToString("R", CultureInfo.InvariantCulture) + "|" + r.Position.Y.ToString("R", CultureInfo.InvariantCulture) + "|" + r.Tag) ^ bs.BaseSeed;
			int variant = r.Variant >= 0 ? r.Variant % variants : (int)(h % (ulong)variants);
			string name = NameFor(sp, variant, bucket, st, bs.Lod);
			BlockDef def;
			if (!byName.TryGetValue(name, out def))
			{
				def = new BlockDef();
				def.Name = name;
				def.NominalHeight = nominal;
				TreeSpec spec = new TreeSpec();
				spec.SpeciesId = sp.Id;
				spec.Height = nominal;
				spec.Seed = FM.Hash(sp.Id) ^ (ulong)(variant + 1) * 0x9E3779B97F4A7C15UL ^ bs.BaseSeed;
				spec.Lod = bs.Lod;
				spec.Date = bs.Date;
				spec.Latitude = bs.Latitude;
				spec.StateOverride = st;
				spec.CrownScale = bs.CrownScale;
				spec.Vigour = bs.Vigour;
				spec.MaxTriangles = bs.MaxTriangles;
				def.Spec = spec;
				byName[name] = def;
				plan.Blocks.Add(def);
			}
			InstancePlan ip = new InstancePlan();
			ip.BlockName = name;
			ip.Position = r.Position;
			ip.RotationDeg = r.RotationDeg;
			ip.Scale = r.Height / nominal;
			ip.Variant = variant;
			ip.Source = r;
			plan.Instances.Add(ip);
		}
		return plan;
	}
}

/// <summary>Where to plant: dart-throwing placement in a polygon, along a line, or on a grid.</summary>
public static class TreePlacer
{
	public sealed class Mix
	{
		public List<KeyValuePair<string, double>> Species = new List<KeyValuePair<string, double>>();

		/// <summary>Height in metres that the factors below apply to; 0 = each species' typical height.</summary>
		public double BaseHeight = 0;

		/// <summary>Random height factor range applied to the base height (or the species' typical height).</summary>
		public double HeightFactorMin = 0.7;

		public double HeightFactorMax = 1.05;

		public Mix Add(string id, double weight)
		{
			Species.Add(new KeyValuePair<string, double>(id, weight));
			return this;
		}
	}

	public sealed class Result
	{
		public List<PlantRequest> Trees = new List<PlantRequest>();

		public int Skipped;

		public int Requested;
	}

	private static string Pick(Mix mix, Rng rng)
	{
		double total = mix.Species.Sum((KeyValuePair<string, double> kv) => Math.Max(0, kv.Value));
		double t = rng.Next() * total;
		double acc = 0;
		foreach (KeyValuePair<string, double> kv in mix.Species)
		{
			acc += Math.Max(0, kv.Value);
			if (t <= acc)
			{
				return kv.Key;
			}
		}
		return mix.Species[mix.Species.Count - 1].Key;
	}

	private static PlantRequest Make(Mix mix, Rng rng, Vec2 p, Func<double, double, double> ground, string pattern)
	{
		string id = Pick(mix, rng);
		TreeSpecies sp = SpeciesLibrary.Get(id);
		PlantRequest r = new PlantRequest();
		r.SpeciesId = sp.Id;
		double z = (ground == null) ? 0 : ground(p.X, p.Y);
		r.Position = new Vec3(p.X, p.Y, FM.Finite(z) ? z : double.NaN);
		r.Height = FM.Clamp((mix.BaseHeight > 0 ? mix.BaseHeight : sp.HeightTypical) * rng.Range(mix.HeightFactorMin, mix.HeightFactorMax), 0.5, 120.0);
		r.RotationDeg = rng.Range(0, 360);
		r.Tag = pattern;
		return r;
	}

	public static double CrownRadius(PlantRequest r)
	{
		return 0.5 * SpeciesLibrary.Get(r.SpeciesId).CrownRatio * r.Height;
	}

	/// <summary>Plants up to count trees at random inside the outline (holes excluded) so that no two crowns are closer than spacingFactor times the sum of their crown radii (0 = may touch centres, 1 = crowns just touch). Trees that do not fit are counted in Skipped.</summary>
	public static Result Scatter(IList<Vec2> outer, IList<IList<Vec2>> holes, int count, Mix mix, ulong seed, double spacingFactor, Func<double, double, double> ground, IEnumerable<PlantRequest> existing = null)
	{
		outer = Poly.Clean(outer);
		if (holes != null)
		{
			holes = holes.Select((IList<Vec2> h) => (IList<Vec2>)Poly.Clean(h)).ToList();
		}
		string why = Poly.Validate(outer, holes);
		if (why != null)
		{
			throw FloraErrors.Of(FloraMessages.BadOutline(why));
		}
		Rng rng = new Rng(seed);
		Result res = new Result();
		res.Requested = count;
		double x0 = outer.Min((Vec2 p) => p.X);
		double x1 = outer.Max((Vec2 p) => p.X);
		double y0 = outer.Min((Vec2 p) => p.Y);
		double y1 = outer.Max((Vec2 p) => p.Y);
		List<PlantRequest> placed = new List<PlantRequest>();
		if (existing != null)
		{
			placed.AddRange(existing);
		}
		// spatial hash: any conflicting tree lies within one cell of the candidate
		double maxR = 0;
		foreach (KeyValuePair<string, double> kv in mix.Species)
		{
			TreeSpecies sp = SpeciesLibrary.Get(kv.Key);
			double hmax = (mix.BaseHeight > 0 ? mix.BaseHeight : sp.HeightMax) * Math.Max(mix.HeightFactorMax, 1.0);
			maxR = Math.Max(maxR, 0.5 * sp.CrownRatio * Math.Min(hmax, 120.0));
		}
		foreach (PlantRequest q in placed)
		{
			maxR = Math.Max(maxR, CrownRadius(q));
		}
		double cell = Math.Max(1e-6, 2.0 * maxR * Math.Max(spacingFactor, 0.0));
		Dictionary<long, List<PlantRequest>> grid = new Dictionary<long, List<PlantRequest>>();
		Func<double, double, long> keyOf = delegate(double x, double y)
		{
			long cx = (long)Math.Floor(x / cell);
			long cy = (long)Math.Floor(y / cell);
			return (cx & 0xFFFFFFFFL) | (cy << 32);
		};
		Action<PlantRequest> put = delegate(PlantRequest t)
		{
			long k = keyOf(t.Position.X, t.Position.Y);
			List<PlantRequest> l;
			if (!grid.TryGetValue(k, out l))
			{
				l = new List<PlantRequest>();
				grid[k] = l;
			}
			l.Add(t);
		};
		foreach (PlantRequest q in placed)
		{
			put(q);
		}
		int attempts = 0;
		int maxAttempts = Math.Max(2000, count * 60);
		while (res.Trees.Count < count && attempts++ < maxAttempts)
		{
			Vec2 p = new Vec2(rng.Range(x0, x1), rng.Range(y0, y1));
			if (!Poly.Contains(outer, p) || (holes != null && holes.Any((IList<Vec2> h) => Poly.Contains(h, p))))
			{
				continue;
			}
			PlantRequest c = Make(mix, rng, p, ground, "scatter");
			if (double.IsNaN(c.Position.Z))
			{
				continue;
			}
			double rc = CrownRadius(c);
			bool ok = true;
			long cx0 = (long)Math.Floor(c.Position.X / cell);
			long cy0 = (long)Math.Floor(c.Position.Y / cell);
			for (long dx = -1; dx <= 1 && ok; dx++)
			{
				for (long dy = -1; dy <= 1 && ok; dy++)
				{
					List<PlantRequest> l;
					if (!grid.TryGetValue(((cx0 + dx) & 0xFFFFFFFFL) | ((cy0 + dy) << 32), out l))
					{
						continue;
					}
					foreach (PlantRequest q in l)
					{
						double d = Math.Sqrt((q.Position.X - c.Position.X) * (q.Position.X - c.Position.X) + (q.Position.Y - c.Position.Y) * (q.Position.Y - c.Position.Y));
						if (d < spacingFactor * (rc + CrownRadius(q)))
						{
							ok = false;
							break;
						}
					}
				}
			}
			if (ok)
			{
				placed.Add(c);
				put(c);
				res.Trees.Add(c);
			}
		}
		res.Skipped = count - res.Trees.Count;
		return res;
	}

	/// <summary>Plants trees along a polyline at a fixed spacing (an avenue or hedge row). The first tree is at the start of the line.</summary>
	public static Result Row(IList<Vec2> line, double spacing, Mix mix, ulong seed, Func<double, double, double> ground)
	{
		if (line == null || line.Count < 2 || !(spacing > 0))
		{
			throw FloraErrors.Of(FloraMessages.BadOutline("a row needs at least 2 points and a positive spacing"));
		}
		Rng rng = new Rng(seed);
		Result res = new Result();
		double carry = 0;
		for (int i = 0; i + 1 < line.Count; i++)
		{
			double len = Vec2.Distance(line[i], line[i + 1]);
			double pos = carry;
			while (pos <= len + 1e-9)
			{
				double t = len < 1e-12 ? 0 : pos / len;
				Vec2 p = new Vec2(line[i].X + (line[i + 1].X - line[i].X) * t, line[i].Y + (line[i + 1].Y - line[i].Y) * t);
				PlantRequest r = Make(mix, rng, p, ground, "row");
				if (!double.IsNaN(r.Position.Z))
				{
					res.Trees.Add(r);
				}
				else
				{
					res.Skipped++;
				}
				pos += spacing;
			}
			carry = pos - len;
		}
		res.Requested = res.Trees.Count + res.Skipped;
		return res;
	}

	/// <summary>Plants trees on a regular grid inside the outline.</summary>
	public static Result Grid(IList<Vec2> outer, IList<IList<Vec2>> holes, double spacing, Mix mix, ulong seed, Func<double, double, double> ground)
	{
		outer = Poly.Clean(outer);
		if (holes != null)
		{
			holes = holes.Select((IList<Vec2> h) => (IList<Vec2>)Poly.Clean(h)).ToList();
		}
		string why = Poly.Validate(outer, holes);
		if (why != null)
		{
			throw FloraErrors.Of(FloraMessages.BadOutline(why));
		}
		if (!(spacing > 0))
		{
			throw FloraErrors.Of(FloraMessages.BadSetting("Tree.Spacing", spacing, 0.5, 1000));
		}
		Rng rng = new Rng(seed);
		Result res = new Result();
		double x0 = outer.Min((Vec2 p) => p.X);
		double x1 = outer.Max((Vec2 p) => p.X);
		double y0 = outer.Min((Vec2 p) => p.Y);
		double y1 = outer.Max((Vec2 p) => p.Y);
		for (double y = y0 + spacing * 0.5; y < y1; y += spacing)
		{
			for (double x = x0 + spacing * 0.5; x < x1; x += spacing)
			{
				Vec2 p = new Vec2(x, y);
				if (!Poly.Contains(outer, p) || (holes != null && holes.Any((IList<Vec2> h) => Poly.Contains(h, p))))
				{
					continue;
				}
				PlantRequest r = Make(mix, rng, p, ground, "grid");
				if (double.IsNaN(r.Position.Z))
				{
					res.Skipped++;
					continue;
				}
				res.Trees.Add(r);
			}
		}
		res.Requested = res.Trees.Count + res.Skipped;
		return res;
	}

	/// <summary>Number of trees that stand closer than half the larger crown width to another tree.</summary>
	public static int CountCrowded(IList<PlantRequest> trees)
	{
		HashSet<int> crowded = new HashSet<int>();
		for (int i = 0; i < trees.Count; i++)
		{
			double wi = 2 * CrownRadius(trees[i]);
			for (int j = i + 1; j < trees.Count; j++)
			{
				double wj = 2 * CrownRadius(trees[j]);
				double d = Math.Sqrt((trees[i].Position.X - trees[j].Position.X) * (trees[i].Position.X - trees[j].Position.X) + (trees[i].Position.Y - trees[j].Position.Y) * (trees[i].Position.Y - trees[j].Position.Y));
				if (d < 0.5 * Math.Max(wi, wj))
				{
					crowded.Add(i);
					crowded.Add(j);
				}
			}
		}
		return crowded.Count;
	}
}
