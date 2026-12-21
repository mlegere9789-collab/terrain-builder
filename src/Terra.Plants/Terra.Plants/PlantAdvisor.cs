using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

public enum SiteLight
{
	Shade,
	Part,
	Full
}

public enum SoilReaction
{
	Acid,
	Neutral,
	Alkaline
}

/// <summary>What the person wants from a planting. Every goal adds to the ranking of the plants that serve it; none removes a plant.</summary>
[Flags]
public enum GardenGoals
{
	None = 0,
	Pollinators = 1,
	Wildlife = 2,
	Food = 4,
	Fragrance = 8,
	Colour = 16,
	Screening = 32,
	Shade = 64,
	LowWater = 128,
	CutFlowers = 256,
	Groundcover = 512
}

/// <summary>Everything the adviser needs to know about a site and the wishes of the person.</summary>
public sealed class SiteBrief
{
	public ISiteClimate Climate;

	/// <summary>Biogeographic region code (see <see cref="PlantRegions"/>); null when unknown, then the native and invasive checks are skipped.</summary>
	public string Region;

	public SiteLight Light = SiteLight.Full;

	/// <summary>Moisture of the soil: Dry (fast-draining), Moderate, Wet (waterlogged or bog).</summary>
	public WaterNeed SoilMoisture = WaterNeed.Moderate;

	public SoilReaction Soil = SoilReaction.Neutral;

	/// <summary>The site is watered regularly by hand or system.</summary>
	public bool Irrigated;

	/// <summary>Salt spray or salty soil (coast, road de-icing).</summary>
	public bool Salty;

	/// <summary>Only plants native to the region.</summary>
	public bool NativeOnly;

	/// <summary>Leave out plants reported invasive in the region.</summary>
	public bool AvoidInvasive = true;

	/// <summary>Leave out plants that are toxic (children or pets use the garden).</summary>
	public bool AvoidToxic;

	/// <summary>Largest adult height allowed in metres; 0 or NaN for no limit.</summary>
	public double MaxHeight;

	public GardenGoals Goals = GardenGoals.None;
}

public enum FitClass
{
	Unsuitable,
	Marginal,
	Good,
	Excellent
}

/// <summary>One reason behind a rating, a localisation key and its arguments.</summary>
public sealed class FitNote
{
	public string Key;

	public object[] Args;

	/// <summary>Points added to (positive) or taken from (negative) the score.</summary>
	public int Points;

	public FitNote(string key, int points, params object[] args)
	{
		Key = key;
		Points = points;
		Args = args;
	}
}

public enum NativeStatus
{
	Unknown,
	Native,
	Introduced,
	Invasive
}

/// <summary>How well one plant suits one site.</summary>
public sealed class PlantFit
{
	public PlantSpecies Species;

	/// <summary>0 to 100: how well the plant suits the site (hardiness, climate, light, moisture, soil).</summary>
	public int Score;

	/// <summary>0 to 100: how well it serves the goals of the person.</summary>
	public int GoalScore;

	public FitClass Class;

	public bool NeedsIrrigation;

	public bool NeedsWinterProtection;

	public NativeStatus Status;

	/// <summary>True when the plant must not be used at all (out of its hardiness range by two zones or more, or excluded by a setting).</summary>
	public bool Excluded;

	public List<FitNote> Notes = new List<FitNote>();

	/// <summary>Ranking value: suitability first, goals second.</summary>
	public double Rank => Score * 0.75 + GoalScore * 0.25;
}

public static class PlantAdvisor
{
	public static FitClass ClassOf(int score)
	{
		return score >= 85 ? FitClass.Excellent : (score >= 65 ? FitClass.Good : (score >= 40 ? FitClass.Marginal : FitClass.Unsuitable));
	}

	public static NativeStatus StatusIn(PlantSpecies s, string region)
	{
		if (string.IsNullOrEmpty(region))
		{
			return NativeStatus.Unknown;
		}
		if (s.IsInvasiveIn(region) && !s.IsNativeTo(region))
		{
			return NativeStatus.Invasive;
		}
		return s.IsNativeTo(region) ? NativeStatus.Native : NativeStatus.Introduced;
	}

	private static string GroupOfPlant(PlantSpecies s)
	{
		return string.Join(",", s.Koppen.Select((string z) => KoppenSets.GroupOf(z)).Distinct().OrderBy((string g) => g, StringComparer.Ordinal));
	}

	/// <summary>Rates one plant for a site. The rating is a transparent sum of penalties and bonuses; every one of them is returned as a note.</summary>
	public static PlantFit Rate(PlantSpecies s, SiteBrief site)
	{
		if (s == null)
		{
			throw new ArgumentNullException("s");
		}
		if (site == null || site.Climate == null)
		{
			throw new ArgumentNullException("site");
		}
		PlantFit f = new PlantFit();
		f.Species = s;
		ISiteClimate c = site.Climate;
		int score = 100;
		int zone = SiteClimates.ZoneOf(c);
		// hardiness
		if (zone < s.ZoneMin)
		{
			int d = s.ZoneMin - zone;
			int error = SiteClimates.ZoneUncertainty(c);
			if (d == 1)
			{
				score -= 25;
				f.NeedsWinterProtection = true;
				f.Notes.Add(new FitNote("plants.fit.cold1", -25, zone, s.ZoneMin));
			}
			else if (d <= error && s.Koppen.Contains(c.Koppen))
			{
				// QC-8 M7: a zone worked out from the climate class alone can be this far off, so a plant of the site's own climate class is not ruled out for cold; it is marked down and the note says why
				score -= 45;
				f.NeedsWinterProtection = true;
				f.Notes.Add(new FitNote("plants.fit.cold.estimated", -45, zone, s.ZoneMin, error));
			}
			else
			{
				score -= 100;
				f.Excluded = true;
				f.Notes.Add(new FitNote("plants.fit.cold2", -100, zone, s.ZoneMin));
			}
		}
		else if (zone > s.ZoneMax)
		{
			int d = zone - s.ZoneMax;
			int p = d == 1 ? 5 : (d == 2 ? 20 : 45);
			score -= p;
			f.Notes.Add(new FitNote("plants.fit.hot", -p, zone, s.ZoneMax));
		}
		else if (zone == s.ZoneMin && s.ZoneMin > 1)
		{
			f.NeedsWinterProtection = s.IsWoody && s.ZoneMin >= 8;
		}
		// climate class
		string group = SiteClimates.Group(c);
		bool classOk = s.Koppen.Contains(c.Koppen);
		if (!classOk)
		{
			bool groupOk = s.Koppen.Any((string z) => KoppenSets.GroupOf(z) == group);
			if (groupOk)
			{
				score -= 5;
				f.Notes.Add(new FitNote("plants.fit.koppen.near", -5, c.Koppen));
			}
			else
			{
				int p = 30;
				bool dryProblem = (group == "AR" || group == "MD") && site.Irrigated && s.Koppen.Any((string z) => KoppenSets.GroupOf(z) == "OC" || KoppenSets.GroupOf(z) == "ST" || KoppenSets.GroupOf(z) == "CC");
				if (dryProblem)
				{
					p = 15;
				}
				score -= p;
				f.Notes.Add(new FitNote("plants.fit.koppen.far", -p, c.Koppen));
			}
		}
		// light
		SunNeed need = s.Sun;
		int lightPenalty = 0;
		switch (site.Light)
		{
			case SiteLight.Full:
				lightPenalty = (need & SunNeed.Full) != 0 ? 0 : ((need & SunNeed.Part) != 0 ? 15 : 40);
				break;
			case SiteLight.Part:
				lightPenalty = (need & SunNeed.Part) != 0 ? 0 : 10;
				break;
			default:
				lightPenalty = (need & SunNeed.Shade) != 0 ? 0 : ((need & SunNeed.Part) != 0 ? 20 : 45);
				break;
		}
		if (lightPenalty > 0)
		{
			score -= lightPenalty;
			f.Notes.Add(new FitNote("plants.fit.light", -lightPenalty, LightKey(site.Light), SunText(need)));
		}
		// moisture
		int moisturePenalty = 0;
		int gap = Math.Abs((int)s.Water - (int)site.SoilMoisture);
		if (gap == 1)
		{
			moisturePenalty = 10;
			if (site.Irrigated && s.Water > site.SoilMoisture)
			{
				moisturePenalty = 4;
			}
		}
		else if (gap >= 2)
		{
			moisturePenalty = (s.Water == WaterNeed.Wet && site.Irrigated) ? 15 : 35;
		}
		if (moisturePenalty > 0)
		{
			score -= moisturePenalty;
			f.Notes.Add(new FitNote("plants.fit.moisture", -moisturePenalty, WaterKey(site.SoilMoisture), WaterKey(s.Water)));
		}
		// rain
		double rain = SiteClimates.AnnualRain(c);
		double need2 = s.Water == WaterNeed.Dry ? 250 : (s.Water == WaterNeed.Moderate ? 500 : 800);
		if (rain < need2 && !site.Irrigated && !s.HasTag("drought-tolerant") && s.Water != WaterNeed.Dry)
		{
			f.NeedsIrrigation = true;
			score -= 15;
			f.Notes.Add(new FitNote("plants.fit.rain", -15, (int)Math.Round(rain), (int)need2));
		}
		else if (rain < need2 * 0.6 && !site.Irrigated)
		{
			f.NeedsIrrigation = true;
		}
		// soil reaction
		if (s.HasTag("acid-soil"))
		{
			int p = site.Soil == SoilReaction.Acid ? 0 : (site.Soil == SoilReaction.Neutral ? 15 : 40);
			if (p > 0)
			{
				score -= p;
				f.Notes.Add(new FitNote("plants.fit.acid", -p));
			}
		}
		// salt
		if (site.Salty)
		{
			if (s.HasTag("salt-tolerant") || s.HasTag("coastal"))
			{
				score += 5;
				f.Notes.Add(new FitNote("plants.fit.salt.ok", 5));
			}
			else
			{
				score -= 10;
				f.Notes.Add(new FitNote("plants.fit.salt.bad", -10));
			}
		}
		// size
		if (FM.Finite(site.MaxHeight) && site.MaxHeight > 0)
		{
			double lo;
			double hi;
			PlantTraits.HeightRange(s, out lo, out hi);
			if (lo >= site.MaxHeight)
			{
				score -= 60;
				f.Excluded = true;
				f.Notes.Add(new FitNote("plants.fit.tall", -60, Math.Round(lo, 2), site.MaxHeight));
			}
			else if (PlantTraits.HeightTypical(s) > site.MaxHeight)
			{
				score -= 25;
				f.Notes.Add(new FitNote("plants.fit.tall", -25, Math.Round(PlantTraits.HeightTypical(s), 2), site.MaxHeight));
			}
		}
		// native and invasive
		f.Status = StatusIn(s, site.Region);
		if (f.Status == NativeStatus.Native)
		{
			score += 5;
			f.Notes.Add(new FitNote("plants.fit.native", 5, PlantRegions.Name(site.Region, false)));
		}
		else if (f.Status == NativeStatus.Invasive)
		{
			f.Notes.Add(new FitNote("plants.fit.invasive", site.AvoidInvasive ? -100 : 0, PlantRegions.Name(site.Region, false)));
			if (site.AvoidInvasive)
			{
				score -= 100;
				f.Excluded = true;
			}
		}
		if (site.NativeOnly && f.Status != NativeStatus.Native && f.Status != NativeStatus.Unknown)
		{
			score -= 100;
			f.Excluded = true;
			f.Notes.Add(new FitNote("plants.fit.notnative", -100));
		}
		if (site.AvoidToxic && s.HasTag("toxic"))
		{
			score -= 100;
			f.Excluded = true;
			f.Notes.Add(new FitNote("plants.fit.toxic", -100));
		}
		f.Score = Math.Max(0, Math.Min(100, score));
		f.Class = f.Excluded ? FitClass.Unsuitable : ClassOf(f.Score);
		f.GoalScore = GoalScore(s, site.Goals);
		return f;
	}

	private static string LightKey(SiteLight l)
	{
		return "plants.light." + l.ToString().ToLowerInvariant();
	}

	private static string WaterKey(WaterNeed w)
	{
		return "plants.water." + w.ToString().ToLowerInvariant();
	}

	private static string SunText(SunNeed s)
	{
		List<string> parts = new List<string>();
		if ((s & SunNeed.Full) != 0)
		{
			parts.Add("plants.light.full");
		}
		if ((s & SunNeed.Part) != 0)
		{
			parts.Add("plants.light.part");
		}
		if ((s & SunNeed.Shade) != 0)
		{
			parts.Add("plants.light.shade");
		}
		return string.Join(",", parts);
	}

	/// <summary>0 to 100 for how well a plant serves the goals. With no goals every plant scores 50, so goals only ever reorder.</summary>
	public static int GoalScore(PlantSpecies s, GardenGoals goals)
	{
		if (goals == GardenGoals.None)
		{
			return 50;
		}
		int total = 0;
		int hit = 0;
		Action<bool, double> add = delegate(bool wanted, double value)
		{
			if (wanted)
			{
				total++;
				hit += (int)Math.Round(100 * FM.Clamp01(value));
			}
		};
		add((goals & GardenGoals.Pollinators) != 0, s.Pollinator / 3.0);
		add((goals & GardenGoals.Wildlife) != 0, s.Habitat / 3.0);
		add((goals & GardenGoals.Food) != 0, s.Crop != null ? 1.0 : 0.0);
		add((goals & GardenGoals.Fragrance) != 0, s.HasTag("fragrant") ? 1.0 : (s.HasTag("aromatic") ? 0.6 : 0.0));
		add((goals & GardenGoals.Colour) != 0, s.Bloom.Count > 0 && s.FlowerColour.Length > 0 && s.FlowerColour != "green" ? Math.Min(1.0, 0.5 + 0.25 * s.Bloom.Count) : (s.HasTag("autumn-colour") || s.HasTag("ornamental-foliage") ? 0.6 : 0.0));
		add((goals & GardenGoals.Screening) != 0, (s.IsEvergreen || s.HasTag("hedge")) && s.HeightClass >= 4 ? 1.0 : ((s.HasTag("hedge") ? 0.6 : 0.0)));
		add((goals & GardenGoals.Shade) != 0, (s.Form == PlantForm.Tree || s.HasTag("shade-tree")) && s.HeightClass >= 5 ? 1.0 : 0.0);
		add((goals & GardenGoals.LowWater) != 0, s.Water == WaterNeed.Dry ? 1.0 : (s.HasTag("drought-tolerant") ? 0.8 : 0.0));
		add((goals & GardenGoals.CutFlowers) != 0, s.HasTag("cut-flower") ? 1.0 : 0.0);
		add((goals & GardenGoals.Groundcover) != 0, s.Form == PlantForm.Groundcover || s.HasTag("groundcover") ? 1.0 : 0.0);
		return total == 0 ? 50 : hit / total;
	}

	/// <summary>Rates every plant of a list (all plants of the table when null), best first. Excluded plants are returned last and flagged.</summary>
	public static List<PlantFit> Rank(SiteBrief site, IEnumerable<PlantSpecies> pool = null)
	{
		IEnumerable<PlantSpecies> src = pool ?? PlantLibrary.All;
		List<PlantFit> fits = src.Select((PlantSpecies s) => Rate(s, site)).ToList();
		// QC-8 m4: hundreds of plants tie at the top score; among equals the plants that are native to the place come first, then the ones that feed pollinators and wildlife, and only then the name
		return fits.OrderBy((PlantFit x) => x.Excluded ? 1 : 0).ThenByDescending((PlantFit x) => x.Rank).ThenByDescending((PlantFit x) => StatusIn(x.Species, site.Region) == NativeStatus.Native ? 1 : 0).ThenByDescending((PlantFit x) => x.Species.Pollinator + x.Species.Habitat).ThenBy((PlantFit x) => x.Species.Id, StringComparer.Ordinal).ToList();
	}

	/// <summary>The plants worth planting: suitable (not excluded, at least Marginal when allowMarginal) and matching the form and crop filters, best first.</summary>
	public static List<PlantFit> Choose(SiteBrief site, PlantFilter filter, int max, bool allowMarginal = false)
	{
		IEnumerable<PlantSpecies> pool = PlantLibrary.All;
		if (filter != null)
		{
			pool = filter.Apply(pool);
		}
		FitClass min = allowMarginal ? FitClass.Marginal : FitClass.Good;
		return Rank(site, pool).Where((PlantFit x) => !x.Excluded && x.Class >= min).Take(Math.Max(0, max)).ToList();
	}
}

/// <summary>Which plants to consider.</summary>
public sealed class PlantFilter
{
	public HashSet<PlantForm> Forms = new HashSet<PlantForm>();

	public CropKind? Crop;

	public bool OnlyCrops;

	public bool ExcludeCrops;

	public string Query = "";

	public HashSet<string> RequireTags = new HashSet<string>(StringComparer.Ordinal);

	public int MinHeightClass = 1;

	public int MaxHeightClass = 8;

	public bool Accepts(PlantSpecies s)
	{
		if (Forms.Count > 0 && !Forms.Contains(s.Form))
		{
			return false;
		}
		if (OnlyCrops && s.Crop == null)
		{
			return false;
		}
		if (ExcludeCrops && s.Crop != null)
		{
			return false;
		}
		if (Crop.HasValue && (s.Crop == null || s.Crop.Kind != Crop.Value))
		{
			return false;
		}
		if (s.HeightClass < MinHeightClass || s.HeightClass > MaxHeightClass)
		{
			return false;
		}
		foreach (string t in RequireTags)
		{
			if (!s.HasTag(t))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>The plants that pass every filter, the text query included (best text matches first).</summary>
	public List<PlantSpecies> Apply(IEnumerable<PlantSpecies> pool)
	{
		List<PlantSpecies> kept = pool.Where((PlantSpecies s) => Accepts(s)).ToList();
		return string.IsNullOrWhiteSpace(Query) ? kept : PlantLibrary.Search(Query, kept);
	}
}
