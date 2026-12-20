using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Flora;

namespace Terra.Plants;

public sealed class GardenInput
{
	public SiteBrief Brief;

	public List<Vec2> Outline = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	public List<BedEntry> Palette = new List<BedEntry>();

	public LayoutStyle Style = LayoutStyle.Drifts;

	public ViewMode View = ViewMode.Front;

	public double Density = 0.8;

	public double EdgeBuffer = 0.15;

	public int FrontEdge = -1;

	public StockSize Stock = StockSize.Pot;

	/// <summary>Years after planting at which the garden is drawn; a negative value draws every plant fully grown.</summary>
	public double AgeYears;

	public DateTime Date = new DateTime(2024, 7, 15);

	public ulong Seed = 1;

	public int MaxPlants = 5000;

	public TreeLod Lod = TreeLod.Medium;

	/// <summary>Different shapes per plant kind that share blocks.</summary>
	public int Variants = 3;

	/// <summary>Largest allowed difference between the wanted height and the shared block's height (percent).</summary>
	public double HeightTolerancePercent = 8.0;

	public Func<double, double, double> Ground;

	public ScheduleOptions ScheduleOptions = new ScheduleOptions();

	public bool Check = true;
}

/// <summary>A shared block: one plant shape generated once at a nominal height and instanced many times.</summary>
public sealed class GardenBlock
{
	public string Name;

	public PlantSpecies Species;

	public double NominalHeight;

	public int Variant;

	public ulong Seed;

	public PlantState State;

	public TreeLod Lod;

	public double Latitude;

	public DateTime Date;
}

public sealed class GardenInstance
{
	public PlantSpecies Species;

	public double X;

	public double Y;

	public double Z;

	public double RotationDeg;

	public double Height;

	public double Scale;

	public int Variant;

	public string BlockName;

	public int Layer;
}

public sealed class GardenPlan
{
	public BedResult Bed;

	public List<GardenInstance> Instances = new List<GardenInstance>();

	public List<GardenBlock> Blocks = new List<GardenBlock>();

	public List<Msg> Messages = new List<Msg>();

	public Dictionary<string, PlantFit> Fits = new Dictionary<string, PlantFit>(StringComparer.Ordinal);

	public EcologyReport Ecology;

	public List<ScheduleItem> Schedule = new List<ScheduleItem>();

	public Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);

	/// <summary>Estimated water need of the whole bed over the year in cubic metres (zero when irrigation is not planned).</summary>
	public double YearlyWaterM3;

	/// <summary>Chosen kinds that got no place in the bed (it was too small for them).</summary>
	public int NotPlaced;
}

public static class GardenPlanner
{
	public const string BlockPrefix = "Terra.Plants.";

	/// <summary>Plans a garden: rates the chosen plants for the site, lays the plants out in the bed, sizes them for the chosen age and season, groups them into shared blocks, and builds the calendar.</summary>
	public static GardenPlan Plan(GardenInput input)
	{
		if (input.Brief == null || input.Brief.Climate == null)
		{
			throw PlantsErrors.Of(PlantsMessages.BadClimate("no site climate"));
		}
		GardenPlan plan = new GardenPlan();
		SiteBrief brief = input.Brief;
		ISiteClimate climate = brief.Climate;
		BedInput bed = new BedInput();
		bed.Outline = input.Outline;
		bed.Holes = input.Holes;
		bed.Palette = input.Palette;
		bed.Style = input.Style;
		bed.View = input.View;
		bed.Density = input.Density;
		bed.EdgeBuffer = input.EdgeBuffer;
		bed.FrontEdge = input.FrontEdge;
		bed.Seed = input.Seed;
		bed.MaxPlants = input.MaxPlants;
		bed.Ground = input.Ground;
		plan.Bed = BedLayout.Lay(bed);
		// ratings of the chosen plants
		List<PlantSpecies> species = new List<PlantSpecies>();
		foreach (string id in plan.Bed.Counts.Keys.OrderBy((string k) => k, StringComparer.Ordinal))
		{
			PlantSpecies sp = PlantLibrary.Get(id);
			species.Add(sp);
			PlantFit fit = PlantAdvisor.Rate(sp, brief);
			plan.Fits[id] = fit;
		}
		if (input.Check)
		{
			AddChecks(plan, species, brief);
		}
		// sizes, state and blocks
		double ratio = BlockRatio(input.HeightTolerancePercent);
		int variants = Math.Max(1, Math.Min(16, input.Variants));
		Dictionary<string, PlantState> states = new Dictionary<string, PlantState>(StringComparer.Ordinal);
		Dictionary<string, GardenBlock> blocks = new Dictionary<string, GardenBlock>(StringComparer.Ordinal);
		Rng rng = new Rng(input.Seed ^ 0x51F15EUL);
		foreach (BedPlant bp in plan.Bed.Plants)
		{
			PlantSpecies sp = bp.Species;
			PlantFit fit = plan.Fits[sp.Id];
			PlantState state;
			if (!states.TryGetValue(sp.Id, out state))
			{
				state = PlantSeasons.StateOn(sp, climate, input.Date);
				states[sp.Id] = state;
			}
			double vigour = PlantGrowth.VigourFromScore(fit.Score);
			double h = PlantGrowth.DisplayHeight(sp, input.AgeYears, input.Stock, vigour) * rng.Range(0.92, 1.08);
			h = Math.Max(0.05, Math.Min(h, PlantTraits.HeightTypical(sp) * 1.2));
			int bucket = BucketIndex(h, ratio);
			double nominal = Math.Pow(ratio, bucket);
			int variant = (int)(Math.Floor(Math.Abs(bp.X * 7.31 + bp.Y * 3.17) * 10.0) % variants);
			string name = BlockName(sp, variant, bucket, state, input.Lod);
			GardenBlock blk;
			if (!blocks.TryGetValue(name, out blk))
			{
				blk = new GardenBlock();
				blk.Name = name;
				blk.Species = sp;
				blk.NominalHeight = nominal;
				blk.Variant = variant;
				blk.Seed = input.Seed * 1000003UL + (ulong)variant + 1UL;
				blk.State = state;
				blk.Lod = input.Lod;
				blk.Latitude = climate.Latitude;
				blk.Date = input.Date;
				blocks[name] = blk;
			}
			GardenInstance gi = new GardenInstance();
			gi.Species = sp;
			gi.X = bp.X;
			gi.Y = bp.Y;
			gi.Z = bp.Z;
			gi.RotationDeg = bp.RotationDeg;
			gi.Height = h;
			gi.Scale = h / nominal;
			gi.Variant = variant;
			gi.BlockName = name;
			gi.Layer = bp.Layer;
			plan.Instances.Add(gi);
		}
		plan.Blocks = blocks.Values.OrderBy((GardenBlock b) => b.Name, StringComparer.Ordinal).ToList();
		foreach (PlantSpecies sp in species)
		{
			plan.Counts[sp.Id] = plan.Instances.Count((GardenInstance i) => i.Species.Id == sp.Id);
		}
		plan.Ecology = Ecology.Report(species.Select((PlantSpecies sp) => new KeyValuePair<PlantSpecies, int>(sp, plan.Counts[sp.Id])), climate, brief.Region);
		if (input.Check)
		{
			foreach (CompanionFinding f in plan.Ecology.Findings.Where((CompanionFinding x) => !x.Helps))
			{
				plan.Messages.Add(PlantsMessages.CompanionConflict(f.A, f.B, Localization.T("plants.why." + f.Why)));
			}
			if (plan.Ecology.LowDiversity)
			{
				plan.Messages.Add(PlantsMessages.LowVariety(plan.Ecology.SpeciesCount, plan.Ecology.PlantCount));
			}
		}
		plan.Schedule = GardenSchedule.Build(species, climate, input.ScheduleOptions);
		double water = 0;
		foreach (PlantSpecies sp in species)
		{
			double[] def = GardenSchedule.MonthlyDeficit(sp, climate);
			double area = plan.Counts[sp.Id] * Math.Pow(PlantTraits.SpreadTypical(sp), 2) * 0.785;
			water += def.Sum() * area / 1000.0;
		}
		plan.YearlyWaterM3 = Math.Round(water, 2);
		List<string> noRoom = species.Where((PlantSpecies sp) => plan.Counts[sp.Id] == 0).Select((PlantSpecies sp) => sp.Name(Localization.French)).ToList();
		plan.NotPlaced = noRoom.Count;
		plan.Messages.Add(PlantsMessages.Placed(plan.Instances.Count, species.Count - noRoom.Count, plan.Blocks.Count, noRoom.Count == 0 ? "" : string.Format(CultureInfo.InvariantCulture, Localization.T("plants.msg.noroom"), string.Join(", ", noRoom))));
		return plan;
	}

	private static void AddChecks(GardenPlan plan, List<PlantSpecies> species, SiteBrief brief)
	{
		int zone = SiteClimates.ZoneOf(brief.Climate);
		double rain = SiteClimates.AnnualRain(brief.Climate);
		foreach (PlantSpecies sp in species)
		{
			PlantFit fit = plan.Fits[sp.Id];
			if (zone < sp.ZoneMin)
			{
				plan.Messages.Add(PlantsMessages.NotHardy(sp, zone));
			}
			if (fit.Status == NativeStatus.Invasive)
			{
				plan.Messages.Add(PlantsMessages.Invasive(sp, PlantRegions.Name(brief.Region, Localization.French)));
			}
			if (fit.NeedsIrrigation && !brief.Irrigated)
			{
				plan.Messages.Add(PlantsMessages.NeedsWater(sp, rain, sp.Water == WaterNeed.Wet ? 800 : 500));
			}
			if (brief.AvoidToxic && sp.HasTag("toxic"))
			{
				plan.Messages.Add(PlantsMessages.Toxic(sp));
			}
			if (brief.NativeOnly && fit.Status == NativeStatus.Introduced)
			{
				plan.Messages.Add(PlantsMessages.NotNative(sp, PlantRegions.Name(brief.Region, Localization.French)));
			}
			if (FM.Finite(brief.MaxHeight) && brief.MaxHeight > 0 && PlantTraits.HeightTypical(sp) > brief.MaxHeight)
			{
				plan.Messages.Add(PlantsMessages.TooTall(sp, PlantTraits.HeightTypical(sp), brief.MaxHeight));
			}
		}
	}

	/// <summary>Ratio between consecutive nominal heights for a tolerance: an instance is scaled by at most 1/sqrt(r) to sqrt(r).</summary>
	public static double BlockRatio(double tolerancePercent)
	{
		double t = FM.Clamp(tolerancePercent, 0.5, 40.0) / 100.0;
		double hi = 1.0 + t;
		return hi * hi;
	}

	public static int BucketIndex(double height, double ratio)
	{
		return (int)Math.Round(Math.Log(Math.Max(height, 0.02)) / Math.Log(ratio));
	}

	public static string BlockName(PlantSpecies sp, int variant, int bucket, PlantState st, TreeLod lod)
	{
		return BlockPrefix + sp.Id + ".v" + variant.ToString(CultureInfo.InvariantCulture) + ".h" + bucket.ToString(CultureInfo.InvariantCulture) + "." + st.Key + ".L" + ((int)lod).ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>Builds the mesh of a block: the plant at its nominal height.</summary>
	public static FMesh BuildBlock(GardenBlock b)
	{
		PlantGenSpec g = new PlantGenSpec();
		g.Species = b.Species;
		g.Height = Math.Max(0.02, b.NominalHeight);
		g.Seed = b.Seed;
		g.Lod = b.Lod;
		g.State = b.State;
		g.Latitude = b.Latitude;
		g.Date = b.Date;
		return PlantGenerator.Generate(g).Mesh;
	}
}

/// <summary>Suggests plants for a site: a layered, varied selection of well-suited plants.</summary>
public static class GardenAdvisor
{
	public sealed class Suggestion
	{
		public List<PlantFit> Structure = new List<PlantFit>();

		public List<PlantFit> Middle = new List<PlantFit>();

		public List<PlantFit> Under = new List<PlantFit>();

		public IEnumerable<PlantFit> All => Structure.Concat(Middle).Concat(Under);
	}

	/// <summary>Picks about <paramref name="count"/> plants in three layers (structure: shrubs and small trees; middle: perennials and grasses; understory: groundcover and bulbs), one plant per genus, best rated first, and with bloom spread over the year when pollinators are a goal.</summary>
	public static Suggestion Suggest(SiteBrief site, int count, PlantFilter filter = null)
	{
		count = Math.Max(1, Math.Min(60, count));
		List<PlantFit> ranked = PlantAdvisor.Choose(site, filter, 600, false);
		if (ranked.Count < count * 3)
		{
			ranked = PlantAdvisor.Choose(site, filter, 600, true);
		}
		int nStruct = count >= 3 ? Math.Max(1, (int)Math.Round(count * 0.25)) : (count == 2 ? 1 : 0);
		int nUnder = count >= 3 ? Math.Max(1, (int)Math.Round(count * 0.25)) : 0;
		int nMid = count - nStruct - nUnder;
		Suggestion s = new Suggestion();
		HashSet<string> genera = new HashSet<string>(StringComparer.Ordinal);
		HashSet<int> covered = new HashSet<int>();
		bool bloomMatters = (site.Goals & GardenGoals.Pollinators) != 0 || (site.Goals & GardenGoals.Colour) != 0;
		Func<PlantFit, int> layer = delegate(PlantFit f)
		{
			if (BedLayout.IsUnderstory(f.Species))
			{
				return 2;
			}
			if (f.Species.Form == PlantForm.Tree || f.Species.Form == PlantForm.Shrub || f.Species.Form == PlantForm.Conifer || f.Species.Form == PlantForm.Palm || f.Species.Form == PlantForm.Climber || f.Species.Form == PlantForm.Bamboo)
			{
				return 0;
			}
			return 1;
		};
		Action<List<PlantFit>, int, int> fill = delegate(List<PlantFit> target, int layerIndex, int n)
		{
			List<PlantFit> pool = ranked.Where((PlantFit f) => layer(f) == layerIndex && !f.Species.HasTag("weedy")).ToList();
			while (target.Count < n && pool.Count > 0)
			{
				PlantFit best = null;
				double bestValue = double.MinValue;
				foreach (PlantFit f in pool)
				{
					if (genera.Contains(f.Species.Genus))
					{
						continue;
					}
					double v = f.Rank;
					if (bloomMatters)
					{
						int fresh = PlantSeasons.BloomMonths(f.Species, site.Climate).Count((int m) => !covered.Contains(m));
						v += fresh * 1.5;
					}
					if (v > bestValue + 1e-9)
					{
						bestValue = v;
						best = f;
					}
				}
				if (best == null)
				{
					break;
				}
				target.Add(best);
				genera.Add(best.Species.Genus);
				foreach (int m in PlantSeasons.BloomMonths(best.Species, site.Climate))
				{
					covered.Add(m);
				}
				pool.Remove(best);
			}
		};
		fill(s.Structure, 0, nStruct);
		fill(s.Middle, 1, nMid);
		fill(s.Under, 2, nUnder);
		// when a layer could not be filled, give its places to the others
		int missing = count - s.Structure.Count - s.Middle.Count - s.Under.Count;
		if (missing > 0)
		{
			fill(s.Middle, 1, s.Middle.Count + missing);
			missing = count - s.Structure.Count - s.Middle.Count - s.Under.Count;
		}
		if (missing > 0)
		{
			fill(s.Structure, 0, s.Structure.Count + missing);
		}
		return s;
	}

	/// <summary>Turns a suggestion into a palette with area shares: the structure plants get fewer places, the underplanting more.</summary>
	public static List<BedEntry> ToPalette(Suggestion s)
	{
		List<BedEntry> list = new List<BedEntry>();
		foreach (PlantFit f in s.Structure)
		{
			list.Add(new BedEntry { SpeciesId = f.Species.Id, Weight = 1.0 });
		}
		foreach (PlantFit f in s.Middle)
		{
			list.Add(new BedEntry { SpeciesId = f.Species.Id, Weight = 1.5 });
		}
		foreach (PlantFit f in s.Under)
		{
			list.Add(new BedEntry { SpeciesId = f.Species.Id, Weight = 1.0 });
		}
		return list;
	}
}

/// <summary>The ground patch of a bed: the outline filled with a mesh that follows the terrain, so the plants stand on soil and the bed shows as one object.</summary>
public static class BedSurface
{
	/// <summary>Builds the patch as a mesh with the soil material slot. The mesh is refined so no edge is longer than maxEdge metres (but never beyond maxTriangles) and lifted by lift metres above the ground.</summary>
	public static FMesh Build(IList<Vec2> outline, IList<IList<Vec2>> holes, Func<double, double, double> ground, double maxEdge, int maxTriangles, double lift)
	{
		string why = Poly.Validate(outline, holes);
		if (why != null)
		{
			throw PlantsErrors.Of(PlantsMessages.BadBed(why));
		}
		List<Vec2> verts;
		List<int> tris;
		Poly.Triangulate(outline, holes, out verts, out tris);
		Poly.Refine(verts, tris, Math.Max(0.05, maxEdge), Math.Max(100, maxTriangles));
		FMesh m = new FMesh();
		int[] map = new int[verts.Count];
		for (int i = 0; i < verts.Count; i++)
		{
			double z = ground == null ? 0.0 : ground(verts[i].X, verts[i].Y);
			if (!FM.Finite(z))
			{
				z = double.NaN;
			}
			map[i] = FM.Finite(z) ? m.AddVertex(new Vec3(verts[i].X, verts[i].Y, z + lift), new Vec2(verts[i].X, verts[i].Y)) : -1;
		}
		for (int i = 0; i + 2 < tris.Count; i += 3)
		{
			int a = map[tris[i]];
			int b = map[tris[i + 1]];
			int c = map[tris[i + 2]];
			if (a < 0 || b < 0 || c < 0)
			{
				continue;
			}
			m.AddTri(a, b, c, Slot.Soil);
		}
		if (m.TriangleCount == 0)
		{
			throw PlantsErrors.Of(PlantsMessages.NoGround("bed"));
		}
		return m;
	}
}
