using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class AdvisorTests
{
	private static SiteBrief Site(string koppen, double lat, string region, double lon = double.NaN)
	{
		SiteBrief b = new SiteBrief();
		b.Climate = new KoppenPresetClimate(koppen, lat, lon);
		b.Region = region;
		return b;
	}

	private static PlantFit Rate(string id, SiteBrief site)
	{
		return PlantAdvisor.Rate(PlantLibrary.Get(id), site);
	}

	[Fact]
	public void A_plant_in_its_home_climate_rates_excellent_and_one_far_away_rates_poorly()
	{
		SiteBrief temperate = Site("Cfb", 52, "EUR");
		PlantFit oak = Rate("quercus-robur", temperate);
		Assert.Equal(FitClass.Excellent, oak.Class);
		Assert.True(oak.Score >= 90);
		PlantFit palm = Rate("cocos-nucifera", temperate);
		Assert.True(palm.Excluded);
		Assert.Equal(FitClass.Unsuitable, palm.Class);
		Assert.Contains(palm.Notes, (FitNote n) => n.Key == "plants.fit.cold2");
		SiteBrief tropical = Site("Af", 1, "SEA");
		Assert.Equal(FitClass.Excellent, Rate("cocos-nucifera", tropical).Class);
		Assert.True(Rate("quercus-robur", tropical).Score < 60);
	}

	[Fact]
	public void One_zone_too_cold_needs_winter_protection_and_two_zones_excludes()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		int zone = SiteClimates.ZoneOf(site.Climate);
		PlantSpecies one = PlantLibrary.All.First((PlantSpecies s) => s.ZoneMin == zone + 1 && s.Koppen.Contains("Cfb") && s.Sun.HasFlag(SunNeed.Full) && s.Water == WaterNeed.Moderate);
		PlantFit f = PlantAdvisor.Rate(one, site);
		Assert.True(f.NeedsWinterProtection);
		Assert.False(f.Excluded);
		Assert.Contains(f.Notes, (FitNote n) => n.Key == "plants.fit.cold1" && n.Points == -25);
		PlantSpecies two = PlantLibrary.All.First((PlantSpecies s) => s.ZoneMin == zone + 2 && s.Koppen.Contains("Cfb"));
		// QC-8 M7: a zone estimated from the class alone can be two zones off, so two zones too tender is marked down but not excluded; a measured zone excludes
		Assert.False(PlantAdvisor.Rate(two, site).Excluded);
		SiteBrief measured = new SiteBrief { Climate = new MeasuredClimate(((KoppenPresetClimate)site.Climate).Monthly, site.Climate.ExtremeMinC, 5.1), Region = "EUR" };
		Assert.True(PlantAdvisor.Rate(two, measured).Excluded);
		PlantSpecies three = PlantLibrary.All.First((PlantSpecies s) => s.ZoneMin == zone + 3);
		Assert.True(PlantAdvisor.Rate(three, site).Excluded);
	}

	[Fact]
	public void Too_warm_a_site_lowers_the_score_by_distance_from_the_upper_zone()
	{
		SiteBrief hot = Site("Cfa", 28, "NAM");
		int zone = SiteClimates.ZoneOf(hot.Climate);
		PlantSpecies p = PlantLibrary.All.First((PlantSpecies s) => s.ZoneMax <= zone - 1 && s.Koppen.Contains("Cfa") && s.Sun.HasFlag(SunNeed.Full) && s.Water == WaterNeed.Moderate && s.ZoneMin <= zone);
		PlantFit f = PlantAdvisor.Rate(p, hot);
		Assert.Contains(f.Notes, (FitNote n) => n.Key == "plants.fit.hot");
		Assert.True(f.Score <= 95);
	}

	[Fact]
	public void Climate_class_mismatch_costs_more_when_the_group_is_far()
	{
		SiteBrief temperate = Site("Cfb", 52, "EUR");
		PlantSpecies desert = PlantLibrary.All.First((PlantSpecies s) => s.Koppen.All((string z) => z.StartsWith("B", StringComparison.Ordinal)) && s.ZoneMin <= 8);
		PlantFit f = PlantAdvisor.Rate(desert, temperate);
		Assert.Contains(f.Notes, (FitNote n) => n.Key.StartsWith("plants.fit.koppen", StringComparison.Ordinal));
		SiteBrief irrigated = Site("Cfb", 52, "EUR");
		irrigated.Irrigated = true;
		Assert.True(PlantAdvisor.Rate(desert, irrigated).Score >= f.Score);
		SiteBrief subtropical = Site("Cfa", 33, "NAM");
		PlantSpecies near = Synthetic(new[] { "Cwa" });
		Assert.Contains(PlantAdvisor.Rate(near, subtropical).Notes, (FitNote n) => n.Key == "plants.fit.koppen.near");
	}

	private static PlantSpecies Synthetic(string[] koppen)
	{
		PlantSpecies s = new PlantSpecies();
		s.Id = "test-plant";
		s.Latin = "Testus plantus";
		s.Genus = "Testus";
		s.Family = "Testaceae";
		s.NameEn = "Test plant";
		s.NameFr = "";
		s.Form = PlantForm.Perennial;
		s.HeightClass = 3;
		s.ZoneMin = 3;
		s.ZoneMax = 11;
		s.Koppen = koppen;
		s.Native = new[] { "NAM" };
		s.Invasive = new string[0];
		s.Water = WaterNeed.Moderate;
		s.Sun = SunNeed.Full;
		s.Growth = GrowthRate.Medium;
		s.Bloom = new string[0];
		s.FlowerColour = "";
		s.Tags = new string[0];
		s.FloraId = "";
		return s;
	}

	[Theory]
	[InlineData(SiteLight.Full, "lavandula-angustifolia", 0)]
	[InlineData(SiteLight.Shade, "lavandula-angustifolia", -45)]
	[InlineData(SiteLight.Shade, "hosta-sieboldiana", 0)]
	[InlineData(SiteLight.Full, "hosta-sieboldiana", -15)]
	public void Light_penalties_follow_the_need_of_the_plant(SiteLight light, string id, int expectedPenalty)
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.Light = light;
		PlantFit f = Rate(id, site);
		FitNote note = f.Notes.FirstOrDefault((FitNote n) => n.Key == "plants.fit.light");
		Assert.Equal(expectedPenalty, note == null ? 0 : note.Points);
	}

	[Fact]
	public void Soil_moisture_mismatch_is_penalised_and_irrigation_softens_a_thirsty_plant()
	{
		SiteBrief dry = Site("Cfb", 52, "EUR");
		dry.SoilMoisture = WaterNeed.Dry;
		PlantFit wetPlant = Rate("caltha-palustris", dry);
		Assert.Contains(wetPlant.Notes, (FitNote n) => n.Key == "plants.fit.moisture" && n.Points == -35);
		dry.Irrigated = true;
		PlantFit irrigated = Rate("caltha-palustris", dry);
		Assert.Contains(irrigated.Notes, (FitNote n) => n.Key == "plants.fit.moisture" && n.Points == -15);
		SiteBrief wet = Site("Cfb", 52, "EUR");
		wet.SoilMoisture = WaterNeed.Wet;
		Assert.DoesNotContain(Rate("caltha-palustris", wet).Notes, (FitNote n) => n.Key == "plants.fit.moisture");
	}

	[Fact]
	public void A_thirsty_plant_in_a_dry_climate_needs_irrigation()
	{
		SiteBrief arid = Site("BWh", 24, "AFN");
		PlantFit f = Rate("hosta-sieboldiana", arid);
		Assert.True(f.NeedsIrrigation);
		SiteBrief watered = Site("BWh", 24, "AFN");
		watered.Irrigated = true;
		Assert.True(Rate("hosta-sieboldiana", watered).Score > f.Score);
		Assert.False(Rate("agave-americana", Site("BSh", 24, "CAM")).NeedsIrrigation);
	}

	[Fact]
	public void Acid_loving_plants_are_marked_down_on_neutral_and_chalky_soil()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.Soil = SoilReaction.Acid;
		int acid = Rate("calluna-vulgaris", site).Score;
		site.Soil = SoilReaction.Neutral;
		int neutral = Rate("calluna-vulgaris", site).Score;
		site.Soil = SoilReaction.Alkaline;
		int chalk = Rate("calluna-vulgaris", site).Score;
		Assert.True(acid > neutral && neutral > chalk, acid + " " + neutral + " " + chalk);
		Assert.Equal(15, acid - neutral);
		Assert.Equal(25, neutral - chalk);
		site.Soil = SoilReaction.Alkaline;
		Assert.DoesNotContain(Rate("lavandula-angustifolia", site).Notes, (FitNote n) => n.Key == "plants.fit.acid");
	}

	[Fact]
	public void Salt_tolerant_plants_are_favoured_on_salty_sites()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.Salty = true;
		PlantSpecies tolerant = PlantLibrary.All.First((PlantSpecies s) => s.HasTag("salt-tolerant") && s.Koppen.Contains("Cfb") && s.ZoneMin <= 8);
		Assert.Contains(PlantAdvisor.Rate(tolerant, site).Notes, (FitNote n) => n.Key == "plants.fit.salt.ok");
		PlantSpecies other = PlantLibrary.All.First((PlantSpecies s) => !s.HasTag("salt-tolerant") && !s.HasTag("coastal") && s.Koppen.Contains("Cfb") && s.ZoneMin <= 8);
		Assert.Contains(PlantAdvisor.Rate(other, site).Notes, (FitNote n) => n.Key == "plants.fit.salt.bad");
	}

	[Fact]
	public void Height_limit_excludes_plants_whose_whole_range_is_above_it()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.MaxHeight = 3.0;
		Assert.True(Rate("quercus-robur", site).Excluded);
		PlantFit lavender = Rate("lavandula-angustifolia", site);
		Assert.False(lavender.Excluded);
		Assert.DoesNotContain(lavender.Notes, (FitNote n) => n.Key == "plants.fit.tall");
		PlantSpecies borderline = PlantLibrary.All.First((PlantSpecies s) => s.FloraId.Length == 0 && s.HeightClass == 4 && s.Koppen.Contains("Cfb") && s.ZoneMin <= 7);
		site.MaxHeight = 2.0;
		PlantFit b = PlantAdvisor.Rate(borderline, site);
		Assert.Contains(b.Notes, (FitNote n) => n.Key == "plants.fit.tall");
	}

	[Fact]
	public void Native_status_comes_from_the_region_and_invasive_plants_are_excluded_by_default()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		Assert.Equal(NativeStatus.Native, PlantAdvisor.StatusIn(PlantLibrary.Get("quercus-robur"), "EUR"));
		Assert.Equal(NativeStatus.Introduced, PlantAdvisor.StatusIn(PlantLibrary.Get("quercus-rubra"), "EUR"));
		Assert.Equal(NativeStatus.Invasive, PlantAdvisor.StatusIn(PlantLibrary.Get("buddleja-davidii"), "EUR"));
		Assert.Equal(NativeStatus.Unknown, PlantAdvisor.StatusIn(PlantLibrary.Get("quercus-robur"), null));
		Assert.Equal(NativeStatus.Unknown, PlantAdvisor.StatusIn(PlantLibrary.Get("quercus-robur"), ""));
		PlantFit b = Rate("buddleja-davidii", site);
		Assert.True(b.Excluded);
		Assert.Equal(NativeStatus.Invasive, b.Status);
		site.AvoidInvasive = false;
		PlantFit allowed = Rate("buddleja-davidii", site);
		Assert.False(allowed.Excluded);
		Assert.Contains(allowed.Notes, (FitNote n) => n.Key == "plants.fit.invasive" && n.Points == 0);
		// the same plant is native, so no problem, in its home region
		Assert.Equal(NativeStatus.Native, PlantAdvisor.StatusIn(PlantLibrary.Get("buddleja-davidii"), "EAS"));
	}

	[Fact]
	public void Native_only_keeps_native_plants_and_unknown_origin_is_not_a_reason_to_exclude()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.NativeOnly = true;
		Assert.False(Rate("quercus-robur", site).Excluded);
		Assert.True(Rate("quercus-rubra", site).Excluded);
		Assert.Contains(Rate("quercus-rubra", site).Notes, (FitNote n) => n.Key == "plants.fit.notnative");
		site.Region = null;
		Assert.False(Rate("quercus-rubra", site).Excluded);
	}

	[Fact]
	public void Native_plants_get_a_small_bonus()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		PlantFit native = Rate("quercus-robur", site);
		Assert.Contains(native.Notes, (FitNote n) => n.Key == "plants.fit.native" && n.Points == 5);
	}

	[Fact]
	public void Toxic_plants_are_excluded_only_when_asked()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		Assert.False(Rate("taxus-baccata", site).Excluded);
		site.AvoidToxic = true;
		Assert.True(Rate("taxus-baccata", site).Excluded);
		Assert.Contains(Rate("taxus-baccata", site).Notes, (FitNote n) => n.Key == "plants.fit.toxic");
		Assert.False(Rate("lavandula-angustifolia", site).Excluded);
	}

	[Fact]
	public void Class_boundaries_are_85_65_and_40()
	{
		Assert.Equal(FitClass.Excellent, PlantAdvisor.ClassOf(85));
		Assert.Equal(FitClass.Good, PlantAdvisor.ClassOf(84));
		Assert.Equal(FitClass.Good, PlantAdvisor.ClassOf(65));
		Assert.Equal(FitClass.Marginal, PlantAdvisor.ClassOf(64));
		Assert.Equal(FitClass.Marginal, PlantAdvisor.ClassOf(40));
		Assert.Equal(FitClass.Unsuitable, PlantAdvisor.ClassOf(39));
		Assert.Equal(FitClass.Unsuitable, PlantAdvisor.ClassOf(0));
	}

	[Fact]
	public void Scores_stay_between_0_and_100_for_every_plant_on_every_site()
	{
		foreach (Place p in Places.All)
		{
			SiteBrief b = p.Brief();
			foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x, int i) => i % 7 == 0))
			{
				PlantFit f = PlantAdvisor.Rate(s, b);
				Assert.InRange(f.Score, 0, 100);
				Assert.InRange(f.GoalScore, 0, 100);
				Assert.Equal(f.Excluded ? FitClass.Unsuitable : PlantAdvisor.ClassOf(f.Score), f.Class);
			}
		}
	}

	[Fact]
	public void Goal_score_is_neutral_without_goals_and_rewards_matching_plants()
	{
		PlantSpecies bee = PlantLibrary.Get("lavandula-angustifolia");
		PlantSpecies plain = PlantLibrary.All.First((PlantSpecies s) => s.Pollinator == 0);
		Assert.Equal(50, PlantAdvisor.GoalScore(bee, GardenGoals.None));
		Assert.True(PlantAdvisor.GoalScore(bee, GardenGoals.Pollinators) > PlantAdvisor.GoalScore(plain, GardenGoals.Pollinators));
		Assert.Equal(100, PlantAdvisor.GoalScore(PlantLibrary.Get("solanum-lycopersicum"), GardenGoals.Food));
		Assert.Equal(0, PlantAdvisor.GoalScore(PlantLibrary.Get("hosta-sieboldiana"), GardenGoals.Food));
		Assert.True(PlantAdvisor.GoalScore(PlantLibrary.Get("agave-americana"), GardenGoals.LowWater) >= 80);
		Assert.True(PlantAdvisor.GoalScore(PlantLibrary.Get("quercus-robur"), GardenGoals.Shade) >= 100);
		int both = PlantAdvisor.GoalScore(bee, GardenGoals.Pollinators | GardenGoals.Food);
		Assert.InRange(both, 0, 100);
		Assert.True(PlantAdvisor.GoalScore(PlantLibrary.Get("hedera-helix"), GardenGoals.Groundcover) >= 0);
	}

	[Fact]
	public void Ranking_puts_excluded_plants_last_and_sorts_by_rank()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		List<PlantFit> ranked = PlantAdvisor.Rank(site, PlantLibrary.All.Take(400));
		int firstExcluded = ranked.FindIndex((PlantFit f) => f.Excluded);
		Assert.True(firstExcluded > 0);
		Assert.True(ranked.Skip(firstExcluded).All((PlantFit f) => f.Excluded));
		for (int i = 1; i < firstExcluded; i++)
		{
			Assert.True(ranked[i - 1].Rank >= ranked[i].Rank - 1e-9);
		}
		Assert.Equal(ranked.Select((PlantFit f) => f.Species.Id), PlantAdvisor.Rank(site, PlantLibrary.All.Take(400)).Select((PlantFit f) => f.Species.Id));
	}

	[Fact]
	public void Choose_returns_only_good_plants_that_pass_the_filter()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		PlantFilter shrubs = new PlantFilter();
		shrubs.Forms.Add(PlantForm.Shrub);
		List<PlantFit> chosen = PlantAdvisor.Choose(site, shrubs, 25);
		Assert.Equal(25, chosen.Count);
		Assert.All(chosen, (PlantFit f) => Assert.Equal(PlantForm.Shrub, f.Species.Form));
		Assert.All(chosen, (PlantFit f) => Assert.True(f.Class >= FitClass.Good && !f.Excluded));
		PlantFilter food = new PlantFilter { OnlyCrops = true, Crop = CropKind.Herb };
		Assert.All(PlantAdvisor.Choose(site, food, 10, true), (PlantFit f) => Assert.Equal(CropKind.Herb, f.Species.Crop.Kind));
		Assert.Empty(PlantAdvisor.Choose(site, shrubs, 0));
	}

	[Fact]
	public void Filter_combines_form_height_tags_crops_and_text()
	{
		PlantFilter f = new PlantFilter();
		f.RequireTags.Add("fragrant");
		f.MaxHeightClass = 3;
		List<PlantSpecies> got = f.Apply(PlantLibrary.All);
		Assert.NotEmpty(got);
		Assert.All(got, (PlantSpecies s) => Assert.True(s.HasTag("fragrant") && s.HeightClass <= 3));
		f.Query = "lavender";
		Assert.Contains(f.Apply(PlantLibrary.All), (PlantSpecies s) => s.Genus == "Lavandula");
		PlantFilter noCrops = new PlantFilter { ExcludeCrops = true };
		Assert.All(noCrops.Apply(PlantLibrary.All.Take(500)), (PlantSpecies s) => Assert.Null(s.Crop));
		Assert.False(new PlantFilter { MinHeightClass = 8 }.Accepts(PlantLibrary.Get("lavandula-angustifolia")));
	}

	[Theory]
	[MemberData(nameof(PlaceData))]
	public void Every_place_gets_a_varied_layered_suggestion(Place place)
	{
		SiteBrief site = place.Brief();
		GardenAdvisor.Suggestion s = GardenAdvisor.Suggest(site, 9);
		List<PlantFit> all = s.All.ToList();
		Assert.True(all.Count >= 6, place.Name + " got " + all.Count);
		Assert.True(all.Count <= 9);
		Assert.Equal(all.Count, all.Select((PlantFit f) => f.Species.Genus).Distinct().Count());
		Assert.All(all, (PlantFit f) => Assert.True(!f.Excluded && f.Class >= FitClass.Marginal));
		Assert.NotEmpty(s.Structure);
		Assert.NotEmpty(s.Middle);
		Assert.NotEmpty(s.Under);
		Assert.All(s.Under, (PlantFit f) => Assert.True(BedLayout.IsUnderstory(f.Species)));
		Assert.All(s.Structure, (PlantFit f) => Assert.True(f.Species.IsWoody || f.Species.Form == PlantForm.Climber));
		List<BedEntry> palette = GardenAdvisor.ToPalette(s);
		Assert.Equal(all.Count, palette.Count);
	}

	public static IEnumerable<object[]> PlaceData()
	{
		return Places.Data();
	}

	[Fact]
	public void Suggestion_with_pollinator_goal_spreads_the_bloom_over_the_year()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.Goals = GardenGoals.Pollinators;
		GardenAdvisor.Suggestion s = GardenAdvisor.Suggest(site, 12);
		HashSet<int> months = new HashSet<int>();
		foreach (PlantFit f in s.All)
		{
			foreach (int m in PlantSeasons.BloomMonths(f.Species, site.Climate))
			{
				months.Add(m);
			}
		}
		SiteBrief plain = Site("Cfb", 52, "EUR");
		HashSet<int> months2 = new HashSet<int>();
		foreach (PlantFit f in GardenAdvisor.Suggest(plain, 12).All)
		{
			foreach (int m in PlantSeasons.BloomMonths(f.Species, plain.Climate))
			{
				months2.Add(m);
			}
		}
		Assert.True(months.Count >= 7, "months in bloom: " + months.Count);
		Assert.True(months.Count >= months2.Count);
	}

	[Fact]
	public void Suggestion_respects_native_only_and_avoids_toxic_plants_when_asked()
	{
		SiteBrief site = Site("Cfb", 52, "EUR");
		site.NativeOnly = true;
		site.AvoidToxic = true;
		GardenAdvisor.Suggestion s = GardenAdvisor.Suggest(site, 8);
		Assert.NotEmpty(s.All);
		Assert.All(s.All, (PlantFit f) => Assert.True(f.Species.IsNativeTo("EUR") && !f.Species.HasTag("toxic")));
	}

	[Fact]
	public void Suggestion_is_deterministic_and_handles_extreme_counts()
	{
		SiteBrief site = Site("Af", 1, "SEA");
		Assert.Equal(GardenAdvisor.Suggest(site, 10).All.Select((PlantFit f) => f.Species.Id), GardenAdvisor.Suggest(site, 10).All.Select((PlantFit f) => f.Species.Id));
		Assert.Single(GardenAdvisor.Suggest(site, 1).All);
		Assert.Equal(2, GardenAdvisor.Suggest(site, 2).All.Count());
		Assert.True(GardenAdvisor.Suggest(site, 500).All.Count() <= 60);
	}

	[Fact]
	public void Polar_and_desert_sites_still_get_suggestions_when_marginal_plants_are_allowed()
	{
		foreach (string z in new[] { "ET", "BWh", "Dfc" })
		{
			SiteBrief site = Site(z, z == "BWh" ? 25 : 65, null);
			Assert.NotEmpty(GardenAdvisor.Suggest(site, 6).All);
		}
	}

	[Fact]
	public void Ratings_do_not_depend_on_the_culture_of_the_machine()
	{
		System.Globalization.CultureInfo old = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			SiteBrief site = Site("Cfb", 52, "EUR");
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			int a = Rate("quercus-robur", site).Score;
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
			int b = Rate("quercus-robur", site).Score;
			Assert.Equal(a, b);
			Assert.NotEmpty(PlantLibrary.Search("IRIS"));
		}
		finally
		{
			System.Globalization.CultureInfo.CurrentCulture = old;
		}
	}
}
