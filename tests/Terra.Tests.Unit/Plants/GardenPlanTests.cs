using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class GardenPlanTests
{
	private static GardenInput Input(Place p, params string[] ids)
	{
		GardenInput g = new GardenInput();
		g.Brief = p.Brief();
		g.Outline = Shapes.Rect(24, 14);
		g.Palette = ids.Select((string id) => new BedEntry { SpeciesId = id, Weight = 1 }).ToList();
		g.Seed = 5;
		g.Date = new DateTime(2025, 7, 10);
		return g;
	}

	private static readonly string[] Temperate = { "lavandula-angustifolia", "echinacea-purpurea", "geranium-sanguineum", "ceanothus-thyrsiflorus", "vinca-minor" };

	private static Place Utrecht => Places.All.First((Place p) => p.Name == "Utrecht");

	[Fact]
	public void A_plan_places_every_chosen_plant_on_the_ground_inside_the_bed()
	{
		GardenInput g = Input(Utrecht, Temperate);
		g.Ground = (double x, double y) => 1.0 + 0.05 * x;
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.True(plan.Instances.Count > 50);
		Assert.Equal(plan.Instances.Count, plan.Counts.Values.Sum());
		foreach (GardenInstance i in plan.Instances)
		{
			Assert.True(Poly.Contains(g.Outline, new Vec2(i.X, i.Y)));
			Assert.Equal(1.0 + 0.05 * i.X, i.Z, 9);
			Assert.True(i.Height > 0 && i.Scale > 0);
			Assert.Contains(plan.Blocks, (GardenBlock b) => b.Name == i.BlockName);
		}
		foreach (string id in Temperate)
		{
			Assert.True(plan.Counts[id] > 0, id);
		}
	}

	[Fact]
	public void Plants_share_blocks_and_scales_stay_within_the_tolerance()
	{
		GardenInput g = Input(Utrecht, Temperate);
		g.HeightTolerancePercent = 8;
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.True(plan.Blocks.Count * 3 < plan.Instances.Count, plan.Blocks.Count + " blocks for " + plan.Instances.Count + " plants");
		double ratio = GardenPlanner.BlockRatio(8);
		double limit = Math.Sqrt(ratio) * 1.0001;
		Assert.All(plan.Instances, (GardenInstance i) => Assert.InRange(i.Scale, 1.0 / limit, limit));
		Assert.Equal(plan.Blocks.Count, plan.Blocks.Select((GardenBlock b) => b.Name).Distinct().Count());
		GardenInput loose = Input(Utrecht, Temperate);
		loose.HeightTolerancePercent = 30;
		Assert.True(GardenPlanner.Plan(loose).Blocks.Count < plan.Blocks.Count);
	}

	[Fact]
	public void The_age_setting_grows_the_garden_and_minus_one_shows_it_fully_grown()
	{
		GardenInput young = Input(Utrecht, Temperate);
		young.AgeYears = 0;
		GardenInput older = Input(Utrecht, Temperate);
		older.AgeYears = 4;
		GardenInput mature = Input(Utrecht, Temperate);
		mature.AgeYears = -1;
		double Mean(GardenPlan p) => p.Instances.Average((GardenInstance i) => i.Height / PlantTraits.HeightTypical(i.Species));
		double a = Mean(GardenPlanner.Plan(young));
		double b = Mean(GardenPlanner.Plan(older));
		double c = Mean(GardenPlanner.Plan(mature));
		Assert.True(a < b && a < c && b <= c * 1.1, a + " " + b + " " + c);
		Assert.InRange(c, 0.9, 1.1);
	}

	[Fact]
	public void The_date_changes_the_look_and_the_hemisphere_changes_the_season()
	{
		Place n = Utrecht;
		Place s = Places.All.First((Place p) => p.Name == "Valparaiso");
		GardenInput gn = Input(n, "acer-platanoides", "lavandula-angustifolia");
		gn.Outline = Shapes.Rect(30, 20);
		gn.Date = new DateTime(2025, 1, 15);
		GardenInput gs = Input(s, "acer-platanoides", "lavandula-angustifolia");
		gs.Outline = Shapes.Rect(30, 20);
		gs.Date = new DateTime(2025, 1, 15);
		GardenBlock mapleN = GardenPlanner.Plan(gn).Blocks.First((GardenBlock b) => b.Species.Id == "acer-platanoides");
		GardenBlock mapleS = GardenPlanner.Plan(gs).Blocks.First((GardenBlock b) => b.Species.Id == "acer-platanoides");
		Assert.True(mapleN.State.Density < 0.1, "bare in northern January");
		Assert.True(mapleS.State.Density > 0.9, "in leaf in southern January");
		Assert.NotEqual(mapleN.Name, mapleS.Name);
	}

	[Fact]
	public void Block_meshes_are_valid_deterministic_and_have_the_nominal_height()
	{
		GardenPlan plan = GardenPlanner.Plan(Input(Utrecht, Temperate));
		foreach (GardenBlock b in plan.Blocks.Take(12))
		{
			FMesh m = GardenPlanner.BuildBlock(b);
			Assert.Empty(m.Validate());
			Assert.True(m.TriangleCount > 0);
			Assert.Equal(b.NominalHeight, m.Bounds().SizeZ, 3);
			Assert.Equal(m.Fingerprint(), GardenPlanner.BuildBlock(b).Fingerprint());
		}
	}

	[Fact]
	public void The_plan_carries_the_ecology_and_the_calendar()
	{
		GardenPlan plan = GardenPlanner.Plan(Input(Utrecht, Temperate));
		Assert.Equal(Temperate.Length, plan.Ecology.SpeciesCount);
		Assert.Equal(plan.Instances.Count, plan.Ecology.PlantCount);
		Assert.NotEmpty(plan.Schedule);
		Assert.All(plan.Schedule, (ScheduleItem i) => Assert.Contains(i.SpeciesId, Temperate));
		Assert.True(plan.YearlyWaterM3 >= 0);
		Assert.Contains(plan.Messages, (Msg m) => m.Code == "I1077");
		Assert.Equal(Temperate.Length, plan.Fits.Count);
		Assert.Equal(0, plan.NotPlaced);
		Assert.Equal("", plan.Messages.First((Msg m) => m.Code == "I1077").Evidence);
	}

	[Fact]
	public void Warnings_name_the_problem_plants()
	{
		GardenInput g = Input(Utrecht, "cocos-nucifera", "buddleja-davidii", "hosta-sieboldiana", "taxus-baccata", "quercus-rubra", "quercus-robur");
		g.Outline = Shapes.Rect(60, 40);
		g.Brief.NativeOnly = true;
		g.Brief.AvoidToxic = true;
		g.Brief.MaxHeight = 5.0;
		GardenPlan plan = GardenPlanner.Plan(g);
		string[] codes = plan.Messages.Select((Msg m) => m.Code).ToArray();
		Assert.Contains("W1069", codes);
		Assert.Contains("W1070", codes);
		Assert.Contains("W1075", codes);
		Assert.Contains("W1076", codes);
		Assert.Contains("W1074", codes);
		Assert.Contains(plan.Messages, (Msg m) => m.Code == "W1069" && m.Text.Contains("Coconut"));
	}

	[Fact]
	public void A_thirsty_plant_in_a_dry_place_warns_about_water_and_checks_can_be_turned_off()
	{
		Place cairo = Places.All.First((Place p) => p.Name == "Cairo");
		GardenInput g = Input(cairo, "hosta-sieboldiana", "agave-americana");
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.Contains(plan.Messages, (Msg m) => m.Code == "W1071");
		g.Check = false;
		GardenPlan quiet = GardenPlanner.Plan(g);
		Assert.DoesNotContain(quiet.Messages, (Msg m) => m.Code.StartsWith("W", StringComparison.Ordinal));
		Assert.Contains(quiet.Messages, (Msg m) => m.Code == "I1077");
	}

	[Fact]
	public void Companion_conflicts_and_low_variety_are_reported()
	{
		GardenInput g = Input(Utrecht, "allium-cepa", "pisum-sativum", "daucus-carota");
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.Contains(plan.Messages, (Msg m) => m.Code == "W1072");
		GardenInput mono = Input(Utrecht, "buxus-sempervirens");
		mono.Outline = Shapes.Rect(10, 10);
		Assert.Contains(GardenPlanner.Plan(mono).Messages, (Msg m) => m.Code == "W1073");
	}

	[Fact]
	public void The_same_input_gives_the_same_plan_and_the_calendar_follows_the_hemisphere()
	{
		GardenPlan a = GardenPlanner.Plan(Input(Utrecht, Temperate));
		GardenPlan b = GardenPlanner.Plan(Input(Utrecht, Temperate));
		Assert.Equal(string.Join(";", a.Instances.Select((GardenInstance i) => i.BlockName + Math.Round(i.X, 6))), string.Join(";", b.Instances.Select((GardenInstance i) => i.BlockName + Math.Round(i.X, 6))));
		Place south = Places.All.First((Place p) => p.Name == "Valparaiso");
		GardenPlan s = GardenPlanner.Plan(Input(south, "lavandula-angustifolia"));
		GardenPlan n = GardenPlanner.Plan(Input(Utrecht, "lavandula-angustifolia"));
		int pn = n.Schedule.First((ScheduleItem i) => i.Kind == TaskKind.Plant).StartDoy;
		int ps = s.Schedule.First((ScheduleItem i) => i.Kind == TaskKind.Plant).StartDoy;
		Assert.NotEqual(pn, ps);
	}

	[Theory]
	[MemberData(nameof(PlaceData))]
	public void A_suggested_garden_can_be_planned_on_every_place(Place place)
	{
		SiteBrief site = place.Brief();
		List<BedEntry> palette = GardenAdvisor.ToPalette(GardenAdvisor.Suggest(site, 8));
		GardenInput g = new GardenInput();
		g.Brief = site;
		g.Palette = palette;
		g.Outline = Shapes.Rect(25, 12);
		g.Date = new DateTime(2025, 10, 1);
		g.Seed = 3;
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.True(plan.Instances.Count > 20, place.Name);
		Assert.NotEmpty(plan.Schedule);
		Assert.Empty(plan.Messages.Where((Msg m) => m.Code == "W1069" || m.Code == "W1070"));
		foreach (GardenBlock b in plan.Blocks.Take(5))
		{
			Assert.Empty(GardenPlanner.BuildBlock(b).Validate());
		}
	}

	public static IEnumerable<object[]> PlaceData()
	{
		return Places.Data();
	}

	[Fact]
	public void Bed_surface_follows_the_ground_and_has_no_holes_where_the_island_is()
	{
		List<Vec2> outer = Shapes.Rect(10, 10);
		List<Vec2> hole = Shapes.Rect(2, 2, 4, 4);
		FMesh m = BedSurface.Build(outer, new IList<Vec2>[] { hole }, (double x, double y) => 3.0 + 0.1 * x, 2.0, 5000, 0.01);
		Assert.Empty(m.Validate());
		Assert.True(m.TriangleCount >= 20);
		Assert.All(m.V, (Vec3 v) => Assert.Equal(3.0 + 0.1 * v.X + 0.01, v.Z, 9));
		double area = 0;
		for (int t = 0; t < m.T.Count; t += 3)
		{
			Vec3 a = m.V[m.T[t]];
			Vec3 b = m.V[m.T[t + 1]];
			Vec3 c = m.V[m.T[t + 2]];
			area += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) / 2.0;
		}
		Assert.Equal(96.0, area, 4);
		Assert.All(Enumerable.Range(0, m.T.Count / 3), (int t) => Assert.Equal((byte)Slot.Soil, m.TriSlot[t]));
		Assert.Throws<TerraException>(() => BedSurface.Build(outer, new IList<Vec2>[0], (double x, double y) => double.NaN, 2.0, 5000, 0.01));
		Assert.Throws<TerraException>(() => BedSurface.Build(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 0) }, new IList<Vec2>[0], null, 2.0, 5000, 0.01));
	}

	[Fact]
	public void Block_names_are_stable_and_carry_the_species_variant_height_state_and_detail()
	{
		PlantSpecies s = PlantLibrary.Get("lavandula-angustifolia");
		PlantState st = PlantSeasons.StateOn(s, new KoppenPresetClimate("Cfb", 50), new DateTime(2025, 7, 1));
		string name = GardenPlanner.BlockName(s, 2, 5, st, TreeLod.Medium);
		Assert.StartsWith("Terra.Plants.lavandula-angustifolia.v2.h5.", name);
		Assert.EndsWith(".L1", name);
		Assert.Contains(st.Key, name);
		Assert.Equal(GardenPlanner.BucketIndex(1.0, 1.2), 0);
		Assert.True(GardenPlanner.BucketIndex(2.0, 1.2) > GardenPlanner.BucketIndex(1.0, 1.2));
		Assert.InRange(GardenPlanner.BlockRatio(8), 1.16, 1.17);
	}

	[Fact]
	public void A_plan_without_a_climate_is_rejected()
	{
		GardenInput g = Input(Utrecht, Temperate);
		g.Brief = null;
		Assert.Equal("E1061", Assert.Throws<TerraException>(() => GardenPlanner.Plan(g)).Msg.Code);
	}
}

public class GardenRoomTests
{
	[Fact]
	public void A_kind_that_does_not_fit_is_named_in_the_placement_message()
	{
		GardenInput g = new GardenInput();
		g.Brief = Places.All.First((Place p) => p.Name == "Utrecht").Brief();
		g.Outline = Shapes.Rect(6, 4);
		g.Palette = new List<BedEntry> { new BedEntry { SpeciesId = "lavandula-angustifolia" }, new BedEntry { SpeciesId = "quercus-robur" } };
		GardenPlan plan = GardenPlanner.Plan(g);
		Assert.Equal(1, plan.NotPlaced);
		Msg m = plan.Messages.First((Msg x) => x.Code == "I1077");
		Assert.Contains("English oak", m.Evidence);
	}
}
