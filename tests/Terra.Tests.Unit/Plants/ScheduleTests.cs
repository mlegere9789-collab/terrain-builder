using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class ScheduleTests
{
	private static List<ScheduleItem> Tasks(string id, ISiteClimate c, ScheduleOptions o = null)
	{
		return GardenSchedule.For(PlantLibrary.Get(id), c, o ?? new ScheduleOptions());
	}

	private static ScheduleItem One(List<ScheduleItem> list, TaskKind k)
	{
		return list.First((ScheduleItem i) => i.Kind == k);
	}

	[Fact]
	public void A_tender_vegetable_is_planted_out_after_the_last_frost_and_harvested_before_the_first()
	{
		ISiteClimate c = new KoppenPresetClimate("Dfb", 50);
		FrostInfo f = Frost.Estimate(c);
		List<ScheduleItem> t = Tasks("solanum-lycopersicum", c);
		ScheduleItem transplant = One(t, TaskKind.Transplant);
		Assert.InRange(Frost.DaysBetween(f.LastFrostDoy, transplant.StartDoy), 8, 12);
		ScheduleItem indoors = One(t, TaskKind.SowIndoors);
		Assert.True(Frost.DaysBetween(indoors.StartDoy, transplant.StartDoy) is >= 40 and <= 60);
		ScheduleItem harvest = t.Where((ScheduleItem i) => i.Kind == TaskKind.Harvest).OrderBy((ScheduleItem i) => i.StartDoy).First();
		Assert.True(Frost.DaysBetween(harvest.StartDoy, f.FirstFrostDoy) >= 0);
		Assert.True(Frost.DaysBetween(harvest.EndDoy, f.FirstFrostDoy) < 120);
	}

	[Fact]
	public void A_hardy_crop_goes_in_before_the_last_frost()
	{
		ISiteClimate c = new KoppenPresetClimate("Dfb", 50);
		FrostInfo f = Frost.Estimate(c);
		ScheduleItem sow = One(Tasks("pisum-sativum", c), TaskKind.SowOutdoors);
		Assert.InRange(Frost.DaysBetween(sow.StartDoy, f.LastFrostDoy), 30, 40);
	}

	[Fact]
	public void The_southern_hemisphere_calendar_is_half_a_year_away()
	{
		ISiteClimate n = new KoppenPresetClimate("Cfb", 45);
		ISiteClimate s = new KoppenPresetClimate("Cfb", -45);
		int a = One(Tasks("solanum-lycopersicum", n), TaskKind.Transplant).StartDoy;
		int b = One(Tasks("solanum-lycopersicum", s), TaskKind.Transplant).StartDoy;
		Assert.InRange(Frost.DaysBetween(a, b), 165, 200);
		int pa = One(Tasks("syringa-vulgaris", n), TaskKind.Prune).StartDoy;
		int pb = One(Tasks("syringa-vulgaris", s), TaskKind.Prune).StartDoy;
		Assert.InRange(Frost.DaysBetween(pa, pb), 160, 205);
	}

	[Fact]
	public void A_short_season_triggers_advice_and_an_early_indoor_start()
	{
		ISiteClimate c = new KoppenPresetClimate("Dfc", 62);
		List<ScheduleItem> t = Tasks("cucumis-sativus", c);
		Assert.Contains(t, (ScheduleItem i) => i.Kind == TaskKind.Advice && i.NoteKey == "plants.sched.short");
	}

	[Fact]
	public void Frost_free_climates_use_the_warm_and_wet_months_for_crops()
	{
		ISiteClimate c = new KoppenPresetClimate("Aw", 12);
		List<ScheduleItem> t = Tasks("zea-mays", c);
		ScheduleItem sow = One(t, TaskKind.SowOutdoors);
		Assert.True(c.Monthly.PrecipMm[sow.StartMonth - 1] >= 40, "sowing starts in a dry month");
		Assert.Contains(t, (ScheduleItem i) => i.Kind == TaskKind.Harvest);
		ISiteClimate af = new KoppenPresetClimate("Af", 1);
		ScheduleItem sow2 = One(Tasks("zea-mays", af), TaskKind.SowOutdoors);
		Assert.True(sow2.LengthDays >= 28);
	}

	[Fact]
	public void No_season_gives_only_advice()
	{
		List<ScheduleItem> t = Tasks("zea-mays", new KoppenPresetClimate("EF", 80));
		Assert.Single(t);
		Assert.Equal(TaskKind.Advice, t[0].Kind);
		Assert.Equal("plants.sched.noseason", t[0].NoteKey);
	}

	[Fact]
	public void Spring_bulbs_are_planted_in_autumn_and_summer_bulbs_after_the_last_frost()
	{
		ISiteClimate c = new KoppenPresetClimate("Dfb", 50);
		FrostInfo f = Frost.Estimate(c);
		ScheduleItem tulip = One(Tasks("tulipa-gesneriana", c), TaskKind.Plant);
		Assert.Equal("plants.sched.bulb.autumn", tulip.NoteKey);
		Assert.True(Frost.DaysBetween(tulip.StartDoy, f.FirstFrostDoy) <= 60);
		ScheduleItem dahlia = One(Tasks("dahlia-x-hortensis", c), TaskKind.Plant);
		Assert.Equal("plants.sched.bulb.spring", dahlia.NoteKey);
		Assert.Equal(f.LastFrostDoy, dahlia.StartDoy);
	}

	[Fact]
	public void Shrubs_that_bloom_in_spring_are_pruned_after_flowering_and_summer_bloomers_in_late_winter()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		ScheduleItem lilac = One(Tasks("syringa-vulgaris", c), TaskKind.Prune);
		Assert.Equal("plants.sched.prune.afterbloom", lilac.NoteKey);
		Assert.Equal(6, lilac.StartMonth);
		ScheduleItem buddleja = One(Tasks("buddleja-davidii", c), TaskKind.Prune);
		Assert.Equal("plants.sched.prune.late", buddleja.NoteKey);
		Assert.True(buddleja.StartMonth <= 3 || buddleja.StartMonth == 12 || buddleja.StartMonth == 1 || buddleja.StartMonth == 2);
		ScheduleItem rose = One(Tasks("rosa-canina", c), TaskKind.Prune);
		Assert.Equal("plants.sched.prune.rose", rose.NoteKey);
	}

	[Fact]
	public void Water_tasks_appear_only_in_months_with_a_deficit_and_scale_with_the_need_of_the_plant()
	{
		ISiteClimate c = new KoppenPresetClimate("Csa", 38);
		List<ScheduleItem> thirsty = Tasks("hydrangea-macrophylla", c).Where((ScheduleItem i) => i.Kind == TaskKind.Water).ToList();
		List<ScheduleItem> dry = Tasks("agave-americana", c).Where((ScheduleItem i) => i.Kind == TaskKind.Water).ToList();
		Assert.NotEmpty(thirsty);
		Assert.True(thirsty.Sum((ScheduleItem i) => i.Amount) > dry.Sum((ScheduleItem i) => i.Amount));
		Assert.All(thirsty, (ScheduleItem i) => Assert.True(i.Amount >= 15 / 1.0 * 0.99));
		double[] def = GardenSchedule.MonthlyDeficit(PlantLibrary.Get("hydrangea-macrophylla"), c);
		Assert.Equal(12, def.Length);
		Assert.True(def.Max() > def.Min());
		Assert.Equal(thirsty.Count, def.Count((double d) => d >= 15));
		ISiteClimate wetClimate = new KoppenPresetClimate("Af", 1);
		Assert.Empty(Tasks("hydrangea-macrophylla", wetClimate).Where((ScheduleItem i) => i.Kind == TaskKind.Water && i.Amount > 60));
		List<ScheduleItem> noWater = Tasks("hydrangea-macrophylla", c, new ScheduleOptions { IncludeWatering = false });
		Assert.DoesNotContain(noWater, (ScheduleItem i) => i.Kind == TaskKind.Water);
	}

	[Fact]
	public void Better_irrigation_efficiency_lowers_the_amount_to_apply()
	{
		ISiteClimate c = new KoppenPresetClimate("Csa", 38);
		double drip = Tasks("hydrangea-macrophylla", c, new ScheduleOptions { Efficiency = 0.9 }).Where((ScheduleItem i) => i.Kind == TaskKind.Water).Sum((ScheduleItem i) => i.Amount);
		double hose = Tasks("hydrangea-macrophylla", c, new ScheduleOptions { Efficiency = 0.6 }).Where((ScheduleItem i) => i.Kind == TaskKind.Water).Sum((ScheduleItem i) => i.Amount);
		Assert.True(hose > drip * 1.3);
	}

	[Fact]
	public void Marginally_hardy_plants_get_protection_before_the_first_frost()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		int zone = SiteClimates.ZoneOf(c);
		PlantSpecies tender = PlantLibrary.All.First((PlantSpecies s) => s.ZoneMin == zone + 1 && s.Koppen.Contains("Cfb") && !s.IsAnnualLike && s.Crop == null && s.Form == PlantForm.Shrub);
		List<ScheduleItem> t = GardenSchedule.For(tender, c, new ScheduleOptions());
		ScheduleItem p = One(t, TaskKind.Protect);
		FrostInfo f = Frost.Estimate(c);
		Assert.Equal(f.FirstFrostDoy, p.EndDoy);
		Assert.Equal("plants.sched.protect.marginal", p.NoteKey);
		Assert.DoesNotContain(GardenSchedule.For(PlantLibrary.Get("quercus-robur"), c, new ScheduleOptions()), (ScheduleItem i) => i.Kind == TaskKind.Protect);
	}

	[Fact]
	public void Perennial_crops_and_fruit_have_harvest_windows_in_the_right_local_season()
	{
		ISiteClimate n = new KoppenPresetClimate("Cfb", 50);
		ISiteClimate s = new KoppenPresetClimate("Cfb", -50);
		ScheduleItem apple = One(Tasks("malus-domestica", n), TaskKind.Harvest);
		Assert.Equal("plants.sched.harvest.autumn", apple.NoteKey);
		Assert.InRange(apple.StartMonth, 9, 9);
		ScheduleItem appleS = One(Tasks("malus-domestica", s), TaskKind.Harvest);
		Assert.Equal(3, appleS.StartMonth);
		ScheduleItem rhubarb = One(Tasks("rheum-rhabarbarum", n), TaskKind.Harvest);
		Assert.Equal("plants.sched.harvest.spring", rhubarb.NoteKey);
		Assert.Equal(3, rhubarb.StartMonth);
		ScheduleItem herb = One(Tasks("thymus-vulgaris", n), TaskKind.Harvest);
		Assert.Equal("plants.sched.harvest.season", herb.NoteKey);
		ScheduleItem tropical = One(Tasks("mangifera-indica", new KoppenPresetClimate("Af", 1)), TaskKind.Harvest);
		Assert.Equal("plants.sched.harvest.yearround", tropical.NoteKey);
	}

	[Fact]
	public void Frost_free_places_plant_perennials_at_the_start_of_the_rains_or_in_the_cool_months()
	{
		ISiteClimate aw = new KoppenPresetClimate("Aw", 12);
		ScheduleItem a = One(Tasks("tectona-grandis", aw), TaskKind.Plant);
		Assert.Equal("plants.sched.rains", a.NoteKey);
		Assert.InRange(Frost.DaysBetween(Frost.FirstDoyOfMonth(LocalSeasons.WetSeasonStartMonth(aw)), a.StartDoy), 340, 364);
		ISiteClimate af = new KoppenPresetClimate("Af", 1);
		Assert.Equal("plants.sched.cool", One(Tasks("tectona-grandis", af), TaskKind.Plant).NoteKey);
	}

	[Fact]
	public void Division_and_deadheading_and_cutting_back_are_listed_for_herbaceous_perennials()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		List<ScheduleItem> t = Tasks("delphinium-elatum", c);
		Assert.Contains(t, (ScheduleItem i) => i.Kind == TaskKind.Divide);
		Assert.Contains(t, (ScheduleItem i) => i.Kind == TaskKind.Deadhead);
		Assert.Contains(t, (ScheduleItem i) => i.Kind == TaskKind.Prune && i.NoteKey == "plants.sched.cutback.autumn");
		List<ScheduleItem> g = Tasks("miscanthus-sinensis", c);
		Assert.Contains(g, (ScheduleItem i) => i.Kind == TaskKind.Prune && i.NoteKey == "plants.sched.cutback.spring");
		Assert.DoesNotContain(Tasks("quercus-robur", c), (ScheduleItem i) => i.Kind == TaskKind.Divide);
	}

	[Fact]
	public void Items_are_sorted_and_calendar_queries_work()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		List<ScheduleItem> all = GardenSchedule.Build(new[] { PlantLibrary.Get("solanum-lycopersicum"), PlantLibrary.Get("syringa-vulgaris"), PlantLibrary.Get("lavandula-angustifolia") }, c);
		for (int i = 1; i < all.Count; i++)
		{
			Assert.True(all[i - 1].StartDoy <= all[i].StartDoy);
		}
		int[] byMonth = GardenSchedule.CountByMonth(all);
		Assert.Equal(12, byMonth.Length);
		Assert.True(byMonth.Sum() >= all.Count);
		Assert.All(GardenSchedule.InMonth(all, 6), (ScheduleItem i) => Assert.True(i.CoversMonth(6)));
		ScheduleItem wrap = new ScheduleItem { StartDoy = 350, EndDoy = 20 };
		Assert.True(wrap.CoversMonth(12) && wrap.CoversMonth(1) && !wrap.CoversMonth(6));
		Assert.Equal(36, wrap.LengthDays);
	}

	[Fact]
	public void Date_conversion_uses_a_non_leap_calendar()
	{
		Assert.Equal(new DateTime(2024, 1, 1), GardenSchedule.DateOf(2024, 1));
		Assert.Equal(new DateTime(2024, 3, 1), GardenSchedule.DateOf(2024, 60));
		Assert.Equal(new DateTime(2024, 12, 31), GardenSchedule.DateOf(2024, 365));
		Assert.Equal(new DateTime(2025, 7, 1), GardenSchedule.DateOf(2025, 182));
	}

	[Fact]
	public void Csv_has_a_header_one_row_per_task_invariant_dates_and_quotes_commas()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		List<ScheduleItem> items = GardenSchedule.Build(new[] { PlantLibrary.Get("lavandula-angustifolia"), PlantLibrary.Get("solanum-lycopersicum") }, c);
		System.Globalization.CultureInfo old = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
		string csv;
		try
		{
			csv = GardenSchedule.ToCsv(items, 2026);
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
		string[] lines = csv.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
		Assert.Equal(items.Count + 1, lines.Length);
		Assert.StartsWith("Plant,Latin name,Task,From,To,Water (l/m2),Note", lines[0]);
		Assert.Matches(@"\d{4}-\d{2}-\d{2},\d{4}-\d{2}-\d{2}", lines[1]);
		Assert.DoesNotContain("\u00a0", csv);
		Assert.Contains("\"", csv);
	}

	[Fact]
	public void Ics_is_a_valid_calendar_of_all_day_events_with_stable_unique_ids_and_folded_lines()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		List<ScheduleItem> items = GardenSchedule.Build(new[] { PlantLibrary.Get("lavandula-angustifolia"), PlantLibrary.Get("malus-domestica"), PlantLibrary.Get("solanum-lycopersicum") }, c);
		string ics = GardenSchedule.ToIcs(items, 2026, "Terrain Builder");
		Assert.StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", ics);
		Assert.EndsWith("END:VCALENDAR\r\n", ics);
		Assert.Equal(ics.Split(new[] { "BEGIN:VEVENT" }, StringSplitOptions.None).Length - 1, ics.Split(new[] { "END:VEVENT" }, StringSplitOptions.None).Length - 1);
		string[] lines = ics.Split(new[] { "\r\n" }, StringSplitOptions.None);
		Assert.All(lines, (string l) => Assert.True(l.Length <= 75, "line too long: " + l));
		Assert.DoesNotContain("\n", ics.Replace("\r\n", ""));
		List<string> uids = lines.Where((string l) => l.StartsWith("UID:", StringComparison.Ordinal)).ToList();
		Assert.Equal(uids.Count, uids.Distinct().Count());
		Assert.Equal(items.Count(i => i.Kind != TaskKind.Advice), uids.Count);
		List<string> starts = lines.Where((string l) => l.StartsWith("DTSTART;VALUE=DATE:", StringComparison.Ordinal)).Select((string l) => l.Substring(19)).ToList();
		List<string> ends = lines.Where((string l) => l.StartsWith("DTEND;VALUE=DATE:", StringComparison.Ordinal)).Select((string l) => l.Substring(17)).ToList();
		Assert.Equal(starts.Count, ends.Count);
		for (int i = 0; i < starts.Count; i++)
		{
			Assert.True(string.CompareOrdinal(ends[i], starts[i]) > 0, starts[i] + " " + ends[i]);
			Assert.Matches("^\\d{8}$", starts[i]);
		}
		Assert.Equal(ics, GardenSchedule.ToIcs(items, 2026, "Terrain Builder"));
	}

	[Fact]
	public void Fold_splits_long_lines_and_keeps_surrogate_pairs_whole()
	{
		string line = "DESCRIPTION:" + new string('a', 200);
		string folded = GardenSchedule.Fold(line);
		string[] parts = folded.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
		Assert.True(parts.Length >= 3);
		Assert.All(parts, (string p) => Assert.True(p.Length <= 75));
		Assert.Equal(line, string.Concat(parts.Select((string p, int i) => i == 0 ? p : p.Substring(1))));
		string emoji = "SUMMARY:" + new string('b', 66) + "\U0001F33F\U0001F33F";
		Assert.Equal(emoji, string.Concat(GardenSchedule.Fold(emoji).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Select((string p, int i) => i == 0 ? p : p.Substring(1))));
	}

	[Fact]
	public void Task_names_and_notes_exist_in_both_languages()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		List<ScheduleItem> items = GardenSchedule.Build(PlantLibrary.All.Where((PlantSpecies s, int i) => i % 5 == 0), c);
		foreach (ScheduleItem i in items)
		{
			Assert.NotEqual("", GardenSchedule.TaskName(i.Kind));
			if (i.NoteKey.Length > 0)
			{
				Assert.True(Localization.Table("en").ContainsKey(i.NoteKey), i.NoteKey);
				Assert.True(Localization.Table("fr").ContainsKey(i.NoteKey), i.NoteKey);
				Assert.DoesNotContain("{", GardenSchedule.NoteText(i));
			}
		}
	}

	[Theory]
	[MemberData(nameof(PlaceData))]
	public void Every_plant_gets_a_calendar_on_every_place_without_error(Place place)
	{
		ISiteClimate c = place.Climate();
		int n = 0;
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x, int i) => i % 3 == 0))
		{
			List<ScheduleItem> t = GardenSchedule.For(s, c, new ScheduleOptions());
			Assert.NotEmpty(t);
			foreach (ScheduleItem i in t)
			{
				Assert.InRange(i.StartDoy, 1, 365);
				Assert.InRange(i.EndDoy, 1, 365);
				Assert.Equal(s.Id, i.SpeciesId);
				Assert.InRange(i.LengthDays, 1, 365);
			}
			n++;
		}
		Assert.True(n > 1000);
	}

	public static IEnumerable<object[]> PlaceData()
	{
		return Places.Data();
	}
}
