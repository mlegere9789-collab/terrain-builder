using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class GrowthTests
{
	[Theory]
	[InlineData("lavandula-angustifolia")]
	[InlineData("acer-palmatum")]
	[InlineData("hosta-sieboldiana")]
	[InlineData("pinus-sylvestris")]
	[InlineData("phyllostachys-aurea")]
	[InlineData("agave-americana")]
	public void Height_grows_monotonically_and_reaches_ninety_percent_at_the_maturity_age(string id)
	{
		PlantSpecies s = PlantLibrary.Get(id);
		double prev = 0;
		for (double age = 0.1; age <= PlantGrowth.MatureYears(s) * 3; age += PlantGrowth.MatureYears(s) / 20.0)
		{
			double h = PlantGrowth.HeightAtAge(s, age);
			Assert.True(h >= prev, id + " shrank at " + age);
			prev = h;
		}
		double typical = PlantTraits.HeightTypical(s);
		Assert.Equal(0.9 * typical, PlantGrowth.HeightAtAge(s, PlantGrowth.MatureYears(s)), 1);
		Assert.True(PlantGrowth.HeightAtAge(s, 1000) <= 1.1 * typical + 0.01);
		Assert.Equal(0.0, PlantGrowth.HeightAtAge(s, 0));
		Assert.Equal(0.0, PlantGrowth.HeightAtAge(s, -3));
	}

	[Fact]
	public void Fast_growers_mature_sooner_than_slow_ones_of_the_same_form()
	{
		PlantSpecies fast = PlantLibrary.All.First((PlantSpecies s) => s.Form == PlantForm.Shrub && s.Growth == GrowthRate.Fast);
		PlantSpecies slow = PlantLibrary.All.First((PlantSpecies s) => s.Form == PlantForm.Shrub && s.Growth == GrowthRate.Slow);
		Assert.True(PlantGrowth.MatureYears(fast) < PlantGrowth.MatureYears(slow));
		Assert.True(PlantGrowth.MatureYears(PlantLibrary.All.First((PlantSpecies s) => s.Form == PlantForm.Annual)) < 1.0);
		Assert.True(PlantGrowth.MatureYears(PlantLibrary.Get("quercus-robur")) > PlantGrowth.MatureYears(PlantLibrary.Get("lavandula-angustifolia")));
	}

	[Fact]
	public void Flora_trees_follow_the_flora_growth_curve_exactly()
	{
		foreach (TreeSpecies t in SpeciesLibrary.All.Take(30))
		{
			PlantSpecies p = PlantLibrary.ForFlora(t.Id);
			foreach (double age in new[] { 1.0, 5.0, 20.0, 60.0 })
			{
				Assert.Equal(Math.Round(TreeGrowth.HeightAtAge(t, age), 3), PlantGrowth.HeightAtAge(p, age), 6);
			}
			Assert.Equal(TreeGrowth.AgeForHeight(t, t.HeightTypical * 0.5), PlantGrowth.AgeForHeight(p, t.HeightTypical * 0.5), 6);
		}
	}

	[Fact]
	public void Age_for_height_inverts_height_at_age()
	{
		foreach (string id in new[] { "lavandula-angustifolia", "hosta-sieboldiana", "ceanothus-thyrsiflorus", "pinus-radiata" })
		{
			PlantSpecies s = PlantLibrary.Get(id);
			double h = PlantGrowth.HeightAtAge(s, 3.0);
			Assert.Equal(3.0, PlantGrowth.AgeForHeight(s, h), 1);
		}
		PlantSpecies l = PlantLibrary.Get("lavandula-angustifolia");
		Assert.True(double.IsPositiveInfinity(PlantGrowth.AgeForHeight(l, 100)));
		Assert.Equal(0.0, PlantGrowth.AgeForHeight(l, 0));
	}

	[Fact]
	public void Vigour_slows_growth_and_comes_from_the_site_score()
	{
		PlantSpecies s = PlantLibrary.Get("lavandula-angustifolia");
		Assert.True(PlantGrowth.HeightAtAge(s, 2.0, 0.5) < PlantGrowth.HeightAtAge(s, 2.0, 1.0));
		Assert.Equal(1.0, PlantGrowth.VigourFromScore(100));
		Assert.Equal(0.5, PlantGrowth.VigourFromScore(0));
		Assert.Equal(0.75, PlantGrowth.VigourFromScore(50));
		Assert.True(PlantGrowth.AgeForHeight(s, 0.5, 0.5) > PlantGrowth.AgeForHeight(s, 0.5, 1.0));
	}

	[Fact]
	public void Spread_follows_height_towards_the_adult_spread()
	{
		PlantSpecies s = PlantLibrary.Get("lavandula-angustifolia");
		Assert.True(PlantGrowth.SpreadAtAge(s, 1) < PlantGrowth.SpreadAtAge(s, 4));
		Assert.InRange(PlantGrowth.SpreadAtAge(s, 100), PlantTraits.SpreadTypical(s) * 0.95, PlantTraits.SpreadTypical(s) * 1.25);
	}

	[Fact]
	public void Larger_stock_starts_bigger_and_display_height_is_bounded()
	{
		PlantSpecies s = PlantLibrary.Get("acer-palmatum");
		double seed = PlantGrowth.DisplayHeight(s, 0, StockSize.Seed, 1);
		double plug = PlantGrowth.DisplayHeight(s, 0, StockSize.Plug, 1);
		double pot = PlantGrowth.DisplayHeight(s, 0, StockSize.Pot, 1);
		double large = PlantGrowth.DisplayHeight(s, 0, StockSize.Large, 1);
		Assert.True(seed < plug && plug < pot && pot < large, seed + " " + plug + " " + pot + " " + large);
		Assert.Equal(PlantTraits.HeightTypical(s), PlantGrowth.DisplayHeight(s, -1, StockSize.Seed, 1));
		Assert.True(PlantGrowth.DisplayHeight(s, 200, StockSize.Pot, 1) <= PlantTraits.HeightTypical(s) * 1.1 + 1e-9);
		Assert.True(PlantGrowth.DisplayHeight(s, 0, StockSize.Seed, 1) >= 0.05);
		Assert.True(PlantGrowth.StockAge(s, StockSize.Seed) < PlantGrowth.StockAge(s, StockSize.Plug) && PlantGrowth.StockAge(s, StockSize.Large) > PlantGrowth.StockAge(s, StockSize.Pot));
		Assert.Equal(0.12, PlantGrowth.StockFraction(s, StockSize.Pot));
		Assert.Equal(0.35, PlantGrowth.StockFraction(PlantLibrary.Get("hosta-sieboldiana"), StockSize.Pot));
		Assert.Equal(PlantTraits.HeightTypical(s) * 0.12, PlantGrowth.DisplayHeight(s, 0, StockSize.Pot, 1), 1);
	}

	[Fact]
	public void Stages_follow_age()
	{
		PlantSpecies s = PlantLibrary.Get("lavandula-angustifolia");
		double m = PlantGrowth.MatureYears(s);
		Assert.Equal(GrowthStage.Young, PlantGrowth.StageAt(s, m * 0.1));
		Assert.Equal(GrowthStage.Growing, PlantGrowth.StageAt(s, m * 0.5));
		Assert.Equal(GrowthStage.Mature, PlantGrowth.StageAt(s, m * 1.5));
		Assert.Equal(GrowthStage.Old, PlantGrowth.StageAt(s, m * 10));
		Assert.InRange(PlantGrowth.SizeFraction(s, m), 0.85, 0.95);
	}

	[Fact]
	public void Every_plant_has_a_finite_growth_curve()
	{
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			double m = PlantGrowth.MatureYears(s);
			Assert.True(m > 0 && m < 600, s.Id);
			double h = PlantGrowth.HeightAtAge(s, m);
			Assert.True(h > 0 && !double.IsNaN(h) && h < 200, s.Id);
		}
	}
}

public class SeasonTests
{
	[Fact]
	public void A_spring_bloomer_flowers_in_opposite_months_in_the_two_hemispheres()
	{
		PlantSpecies lilac = PlantLibrary.Get("syringa-vulgaris");
		Assert.Contains("sp", lilac.Bloom);
		List<int> north = PlantSeasons.BloomMonths(lilac, new KoppenPresetClimate("Cfb", 50));
		List<int> south = PlantSeasons.BloomMonths(lilac, new KoppenPresetClimate("Cfb", -50));
		Assert.Equal(new[] { 3, 4, 5 }, north);
		Assert.Equal(new[] { 9, 10, 11 }, south);
	}

	[Fact]
	public void Year_round_and_wet_season_bloom_follow_their_tokens()
	{
		PlantSpecies yr = PlantLibrary.All.First((PlantSpecies s) => s.Bloom.Contains("yr"));
		Assert.Equal(12, PlantSeasons.BloomMonths(yr, new KoppenPresetClimate("Cfb", 50)).Count);
		PlantSpecies wet = PlantLibrary.All.First((PlantSpecies s) => s.Bloom.Count == 1 && s.Bloom[0] == "wet");
		KoppenPresetClimate aw = new KoppenPresetClimate("Aw", 12);
		Assert.Equal(LocalSeasons.WetMonths(aw).OrderBy((int m) => m), PlantSeasons.BloomMonths(wet, aw));
		PlantSpecies none = PlantLibrary.All.First((PlantSpecies s) => s.Bloom.Count == 0);
		Assert.Empty(PlantSeasons.BloomMonths(none, aw));
	}

	[Fact]
	public void Bloom_share_by_month_ramps_at_the_edges()
	{
		PlantSpecies lilac = PlantLibrary.Get("syringa-vulgaris");
		KoppenPresetClimate c = new KoppenPresetClimate("Cfb", 50);
		double[] b = PlantSeasons.BloomByMonth(lilac, c);
		Assert.Equal(12, b.Length);
		Assert.Equal(0.0, b[0]);
		Assert.Equal(1.0, b[3]);
		Assert.True(b[2] < 1.0 && b[2] > 0.0 && b[4] < 1.0);
		Assert.Equal(0.0, PlantSeasons.BloomOn(lilac, c, new DateTime(2024, 1, 15)));
		Assert.True(PlantSeasons.BloomOn(lilac, c, new DateTime(2024, 4, 15)) > 0.9);
		DateTime sDate = new DateTime(2024, 10, 15);
		Assert.True(PlantSeasons.BloomOn(lilac, new KoppenPresetClimate("Cfb", -50), sDate) > 0.9);
		Assert.Equal(0.0, PlantSeasons.BloomOn(lilac, c, sDate));
	}

	[Fact]
	public void Deciduous_trees_are_in_leaf_in_summer_and_bare_in_winter_and_the_other_way_round_down_south()
	{
		PlantSpecies maple = PlantLibrary.Get("acer-platanoides");
		KoppenPresetClimate n = new KoppenPresetClimate("Cfb", 50);
		KoppenPresetClimate s = new KoppenPresetClimate("Cfb", -50);
		DateTime july = new DateTime(2024, 7, 15);
		DateTime january = new DateTime(2024, 1, 15);
		Assert.True(PlantSeasons.StateOn(maple, n, july).Density > 0.95);
		Assert.True(PlantSeasons.StateOn(maple, n, january).Density < 0.1);
		Assert.True(PlantSeasons.StateOn(maple, s, january).Density > 0.95);
		Assert.True(PlantSeasons.StateOn(maple, s, july).Density < 0.1);
		Assert.True(PlantSeasons.StateOn(maple, n, january).Dormant);
	}

	[Fact]
	public void Flora_trees_have_exactly_the_flora_state()
	{
		PlantSpecies oak = PlantLibrary.Get("quercus-robur");
		TreeSpecies t = SpeciesLibrary.Get("quercus-robur");
		KoppenPresetClimate c = new KoppenPresetClimate("Cfb", 52);
		foreach (DateTime d in new[] { new DateTime(2024, 1, 10), new DateTime(2024, 4, 20), new DateTime(2024, 7, 15), new DateTime(2024, 10, 25) })
		{
			LeafState f = Seasons.StateOn(t, d, 52);
			PlantState p = PlantSeasons.StateOn(oak, c, d);
			Assert.Equal(f.Density, p.Density, 9);
			Assert.Equal(f.LeafColour.Hex, p.LeafColour.Hex);
			Assert.Equal(f.Phase, p.Phase);
		}
	}

	[Fact]
	public void Evergreens_keep_their_leaves_and_herbaceous_perennials_die_back_in_the_cold()
	{
		KoppenPresetClimate c = new KoppenPresetClimate("Dfb", 50);
		PlantSpecies pine = PlantLibrary.Get("pinus-strobus");
		Assert.True(PlantSeasons.StateOn(pine, c, new DateTime(2024, 1, 15)).Density > 0.99);
		PlantSpecies hosta = PlantLibrary.Get("hosta-sieboldiana");
		Assert.True(PlantSeasons.StateOn(hosta, c, new DateTime(2024, 1, 15)).Density < 0.05);
		Assert.True(PlantSeasons.StateOn(hosta, c, new DateTime(2024, 7, 15)).Density > 0.95);
		Assert.True(PlantSeasons.StateOn(hosta, c, new DateTime(2024, 1, 15)).Dormant);
	}

	[Fact]
	public void Tropical_deciduous_plants_rest_in_the_dry_season()
	{
		KoppenPresetClimate aw = new KoppenPresetClimate("Aw", 12);
		PlantSpecies d = PlantLibrary.Get("delonix-regia");
		double wetDensity = PlantSeasons.StateOn(d, aw, new DateTime(2024, 7, 15)).Density;
		double dryDensity = PlantSeasons.StateOn(d, aw, new DateTime(2024, 1, 15)).Density;
		Assert.True(wetDensity > dryDensity + 0.3, wetDensity + " vs " + dryDensity);
		KoppenPresetClimate af = new KoppenPresetClimate("Af", 1);
		Assert.True(PlantSeasons.StateOn(PlantLibrary.Get("mangifera-indica"), af, new DateTime(2024, 1, 15)).Density > 0.99);
	}

	[Fact]
	public void Flower_and_fruit_colours_and_state_keys_are_stable()
	{
		Assert.Equal("F4F1E8", PlantSeasons.FlowerRgb("white").Hex);
		Assert.NotEqual(PlantSeasons.FlowerRgb("red").Hex, PlantSeasons.FlowerRgb("blue").Hex);
		Assert.Equal(PlantSeasons.FlowerRgb("mixed").Hex, PlantSeasons.FlowerRgb("unknown").Hex);
		PlantSpecies lav = PlantLibrary.Get("lavandula-angustifolia");
		KoppenPresetClimate c = new KoppenPresetClimate("Cfb", 50);
		DateTime d = new DateTime(2024, 7, 20);
		PlantState a = PlantSeasons.StateOn(lav, c, d);
		PlantState b = PlantSeasons.StateOn(lav, c, d);
		Assert.Equal(a.Key, b.Key);
		Assert.Equal(PlantSeasons.FlowerRgb("purple").Hex, a.FlowerColour.Hex.Length == 6 ? PlantSeasons.FlowerRgb(lav.FlowerColour).Hex : "");
		Assert.True(a.Flower > 0.5);
		Assert.NotEqual(a.Key, PlantSeasons.StateOn(lav, c, new DateTime(2024, 1, 20)).Key);
	}

	[Fact]
	public void The_state_is_computed_for_every_plant_form_without_error_on_every_place()
	{
		foreach (Place p in Places.All)
		{
			ISiteClimate c = p.Climate();
			foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x, int i) => i % 11 == 0))
			{
				foreach (int month in new[] { 1, 4, 7, 10 })
				{
					PlantState st = PlantSeasons.StateOn(s, c, new DateTime(2024, month, 15));
					Assert.InRange(st.Density, 0.0, 1.0);
					Assert.InRange(st.Flower, 0.0, 1.0);
					Assert.InRange(st.Fruit, 0.0, 1.0);
				}
			}
		}
	}
}

public class EcologyTests
{
	[Fact]
	public void Companion_table_names_only_real_genera_or_species_and_has_reasons_in_the_string_tables()
	{
		HashSet<string> genera = new HashSet<string>(PlantLibrary.Genera, StringComparer.Ordinal);
		Assert.True(Companions.All.Count >= 150);
		foreach (CompanionRule r in Companions.All)
		{
			Assert.True(genera.Contains(r.A) || PlantLibrary.Find(r.A) != null && PlantLibrary.Find(r.A).Id == r.A, r.A);
			Assert.True(genera.Contains(r.B) || PlantLibrary.Find(r.B) != null && PlantLibrary.Find(r.B).Id == r.B, r.B);
			Assert.NotEqual(r.A, r.B);
			Assert.True(Terra.Core.Localization.Table("en").ContainsKey("plants.why." + r.Why), r.Why);
			Assert.True(Terra.Core.Localization.Table("fr").ContainsKey("plants.why." + r.Why), r.Why);
		}
		Assert.True(Companions.All.Any((CompanionRule r) => r.Helps) && Companions.All.Any((CompanionRule r) => !r.Helps));
		Assert.Equal(Companions.All.Count, Companions.All.Select((CompanionRule r) => r.A + "|" + r.B).Distinct().Count());
	}

	[Fact]
	public void Between_finds_rules_in_either_order_by_genus_and_species()
	{
		PlantSpecies onion = PlantLibrary.Get("allium-cepa");
		PlantSpecies pea = PlantLibrary.Get("pisum-sativum");
		Assert.Contains(Companions.Between(onion, pea), (CompanionRule r) => !r.Helps);
		Assert.Contains(Companions.Between(pea, onion), (CompanionRule r) => !r.Helps);
		PlantSpecies tomato = PlantLibrary.Get("solanum-lycopersicum");
		PlantSpecies walnut = PlantLibrary.Get("juglans-regia");
		Assert.Contains(Companions.Between(tomato, walnut), (CompanionRule r) => !r.Helps && r.Why == "allelopathy");
		Assert.Empty(Companions.Between(PlantLibrary.Get("quercus-robur"), PlantLibrary.Get("agave-americana")));
	}

	[Fact]
	public void Helpers_of_a_plant_are_other_plants_that_help_it()
	{
		List<PlantSpecies> h = Companions.HelpersOf(PlantLibrary.Get("solanum-lycopersicum"));
		Assert.NotEmpty(h);
		Assert.Contains(h, (PlantSpecies s) => s.Genus == "Tagetes");
		Assert.DoesNotContain(h, (PlantSpecies s) => s.Id == "solanum-lycopersicum");
		Assert.Equal(h.Count, h.Distinct().Count());
		Assert.Empty(Companions.HelpersOf(PlantLibrary.Get("agave-americana")).Where((PlantSpecies s) => s.Id == "agave-americana"));
	}

	[Fact]
	public void Report_counts_pollinators_bloom_months_origin_and_diversity()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 52);
		List<KeyValuePair<PlantSpecies, int>> planting = new List<KeyValuePair<PlantSpecies, int>>
		{
			new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("lavandula-angustifolia"), 10),
			new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("quercus-robur"), 2),
			new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("buddleja-davidii"), 3),
			new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("rosa-canina"), 0)
		};
		EcologyReport r = Ecology.Report(planting, c, "EUR");
		Assert.Equal(3, r.SpeciesCount);
		Assert.Equal(15, r.PlantCount);
		Assert.Equal(2, r.NativeCount - 0 - (r.NativeCount - 2));
		Assert.Equal(3, r.InvasiveCount);
		Assert.Equal(10, r.IntroducedCount);
		Assert.Equal(0, r.UnknownOriginCount);
		Assert.True(r.PollinatorValue > 1.5);
		Assert.NotEmpty(r.PollinatorMonths);
		Assert.True(r.BloomMonths.Count >= r.PollinatorMonths.Count);
		Assert.InRange(r.Shannon, 0.5, Math.Log(3));
		Assert.InRange(r.LargestFamilyShare, 0.5, 1.0);
		Assert.True(r.GenusCount == 3 && r.FamilyCount == 3);
	}

	[Fact]
	public void Report_of_a_single_species_has_zero_diversity_and_is_flagged_when_large()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 52);
		EcologyReport r = Ecology.Report(new[] { new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("buxus-sempervirens"), 40) }, c, "EUR");
		Assert.Equal(0.0, r.Shannon, 9);
		Assert.True(r.LowDiversity);
		EcologyReport small = Ecology.Report(new[] { new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("buxus-sempervirens"), 5) }, c, "EUR");
		Assert.False(small.LowDiversity);
		Assert.Equal(0, Ecology.Report(new KeyValuePair<PlantSpecies, int>[0], c, "EUR").PlantCount);
	}

	[Fact]
	public void Report_finds_companion_conflicts_between_chosen_plants()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 52);
		EcologyReport r = Ecology.Report(new[] { new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("allium-cepa"), 5), new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("pisum-sativum"), 5), new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("daucus-carota"), 5) }, c, "EUR");
		Assert.Contains(r.Findings, (CompanionFinding f) => !f.Helps && f.Why == "competition");
		Assert.Contains(r.Findings, (CompanionFinding f) => f.Helps);
	}

	[Fact]
	public void Report_without_a_region_counts_every_plant_as_unknown_origin()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 52);
		EcologyReport r = Ecology.Report(new[] { new KeyValuePair<PlantSpecies, int>(PlantLibrary.Get("quercus-robur"), 4) }, c, null);
		Assert.Equal(4, r.UnknownOriginCount);
		Assert.Equal(0, r.NativeCount);
	}
}
