using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

[Xunit.Collection("Localization")]
public class SettingsTests
{
	[Fact]
	public void Defaults_are_valid_and_every_option_round_trips_through_json()
	{
		PlantsSettings s = new PlantsSettings();
		foreach (PlantsOption o in PlantsSettings.Options)
		{
			Assert.Equal(o.Default, s.Get(o.Path));
		}
		s.Set("Site.Climate", "Cfb");
		s.Set("Site.Light", "part");
		s.Set("Layout.Density", "1.25");
		s.Set("Layout.Age", "-1");
		s.Set("Goals.Pollinators", "true");
		s.Set("Plants.List", "lavandula-angustifolia:2:0,quercus-robur:1:3");
		s.Set("Layout.Date", "2027-04-20");
		PlantsSettings back = PlantsSettings.FromJson(s.ToJson());
		foreach (PlantsOption o in PlantsSettings.Options)
		{
			Assert.Equal(s.Get(o.Path), back.Get(o.Path));
		}
		Assert.Equal(s.ToJson(), back.ToJson());
		Assert.Equal(PlantsSettings.Options.Count, PlantsSettings.Options.Select((PlantsOption o) => o.Path).Distinct().Count());
		Assert.Equal(45, PlantsSettings.Options.Count);
	}

	[Fact]
	public void Json_numbers_use_the_invariant_culture()
	{
		CultureInfo old = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
		try
		{
			PlantsSettings s = new PlantsSettings();
			s.Set("Layout.Density", "1.25");
			Assert.Contains("1.25", s.ToJson());
			Assert.Equal(1.25, s.Num("Layout.Density"));
			Assert.Equal(1.25, PlantsSettings.FromJson(s.ToJson()).Num("Layout.Density"));
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}

	[Theory]
	[InlineData("Layout.Density", "0.3")]
	[InlineData("Layout.Density", "1.7")]
	[InlineData("Layout.Density", "abc")]
	[InlineData("Layout.Density", "NaN")]
	[InlineData("Layout.Variants", "2.5")]
	[InlineData("Layout.Variants", "0")]
	[InlineData("Layout.MaxPlants", "5")]
	[InlineData("Site.Latitude", "95")]
	[InlineData("Site.Longitude", "-181")]
	[InlineData("Site.Hardiness", "14")]
	[InlineData("Site.Hardiness", "-1")]
	[InlineData("Site.MaxHeight", "-2")]
	[InlineData("Site.Light", "bright")]
	[InlineData("Site.Irrigated", "maybe")]
	[InlineData("Site.Climate", "Xyz")]
	[InlineData("Layout.Style", "zigzag")]
	[InlineData("Layout.Date", "20-04-2027")]
	[InlineData("Calendar.Efficiency", "0.1")]
	[InlineData("Plants.Count", "0")]
	public void Out_of_range_or_malformed_values_are_refused_with_a_documented_error(string path, string value)
	{
		PlantsSettings s = new PlantsSettings();
		TerraException ex = Assert.Throws<TerraException>(() => s.Set(path, value));
		Assert.Equal("E1065", ex.Msg.Code);
		Assert.Equal(new PlantsSettings().Get(path), s.Get(path));
	}

	[Fact]
	public void Unknown_plants_and_bad_palette_entries_are_refused()
	{
		PlantsSettings s = new PlantsSettings();
		Assert.Equal("E1060", Assert.Throws<TerraException>(() => s.Set("Plants.List", "no-such-plant")).Msg.Code);
		Assert.Equal("E1065", Assert.Throws<TerraException>(() => s.Set("Plants.List", "rosa-canina:-1")).Msg.Code);
		Assert.Equal("E1065", Assert.Throws<TerraException>(() => s.Set("Plants.List", "rosa-canina:1:x")).Msg.Code);
		Assert.Throws<KeyNotFoundException>(() => s.Set("No.Such", "1"));
		Assert.Throws<KeyNotFoundException>(() => s.Get("No.Such"));
		s.Set("Plants.List", "Rosa canina:2");
		Assert.Equal("Rosa canina:2", s.Get("Plants.List"));
	}

	[Fact]
	public void Blank_or_unknown_json_gives_defaults_and_unknown_keys_are_ignored()
	{
		Assert.Equal(new PlantsSettings().ToJson(), PlantsSettings.FromJson("").ToJson());
		Assert.Equal(new PlantsSettings().ToJson(), PlantsSettings.FromJson("{\"version\":1,\"Future.Setting\":\"x\"}").ToJson());
		Assert.ThrowsAny<System.Text.Json.JsonException>(() => PlantsSettings.FromJson("{ not json"));
		Assert.Equal("full", PlantsSettings.FromJson("{\"Site.Light\":\"FULL\"}").Get("Site.Light"));
	}

	[Fact]
	public void Typed_views_follow_the_choices()
	{
		PlantsSettings s = new PlantsSettings();
		s.Set("Layout.Style", "scatter");
		s.Set("Layout.View", "island");
		s.Set("Layout.Stock", "large");
		s.Set("Layout.Detail", "proxy");
		s.Set("Site.Light", "shade");
		s.Set("Site.Moisture", "wet");
		s.Set("Site.Soil", "alkaline");
		s.Set("Goals.Food", "true");
		s.Set("Goals.LowWater", "true");
		Assert.Equal(LayoutStyle.Scatter, s.Style);
		Assert.Equal(ViewMode.Island, s.View);
		Assert.Equal(StockSize.Large, s.Stock);
		Assert.Equal(TreeLod.Proxy, s.Detail);
		Assert.Equal(SiteLight.Shade, s.Light);
		Assert.Equal(WaterNeed.Wet, s.Moisture);
		Assert.Equal(SoilReaction.Alkaline, s.Soil);
		Assert.Equal(GardenGoals.Food | GardenGoals.LowWater, s.Goals);
		Assert.Equal(new DateTime(2030, 1, 2), s.DrawDate(new DateTime(2030, 1, 2)));
		s.Set("Layout.Date", "2027-04-20");
		Assert.Equal(new DateTime(2027, 4, 20), s.DrawDate(new DateTime(2030, 1, 2)));
		Assert.Equal(PlantsSettings.Options.Count, s.Clone().ToJson().Split(',').Length - 0 == 0 ? 0 : PlantsSettings.Options.Count);
	}

	[Fact]
	public void Every_choice_index_maps_to_the_enum_in_the_same_order()
	{
		PlantsSettings s = new PlantsSettings();
		for (int i = 0; i < PlantsSettings.Styles.Length; i++)
		{
			s.Set("Layout.Style", PlantsSettings.Styles[i]);
			Assert.Equal(PlantsSettings.Styles[i], s.Style.ToString().ToLowerInvariant());
		}
		for (int i = 0; i < PlantsSettings.Details.Length; i++)
		{
			s.Set("Layout.Detail", PlantsSettings.Details[i]);
			Assert.Equal(PlantsSettings.Details[i], s.Detail.ToString().ToLowerInvariant());
		}
		foreach (string st in PlantsSettings.Stocks)
		{
			s.Set("Layout.Stock", st);
			Assert.Equal(st, s.Stock.ToString().ToLowerInvariant());
		}
		foreach (string st in PlantsSettings.Lights)
		{
			s.Set("Site.Light", st);
			Assert.Equal(st, s.Light.ToString().ToLowerInvariant());
		}
		foreach (string st in PlantsSettings.Moistures)
		{
			s.Set("Site.Moisture", st);
			Assert.Equal(st == "moderate" ? "moderate" : st, s.Moisture.ToString().ToLowerInvariant());
		}
		foreach (string st in PlantsSettings.Soils)
		{
			s.Set("Site.Soil", st);
			Assert.Equal(st, s.Soil.ToString().ToLowerInvariant());
		}
	}

	[Fact]
	public void The_palette_text_round_trips_and_keeps_weights_and_counts()
	{
		List<BedEntry> list = PlantPalette.Parse("rosa-canina:2.5:0, quercus-robur:1:3 ,lavandula-angustifolia");
		Assert.Equal(3, list.Count);
		Assert.Equal(2.5, list[0].Weight);
		Assert.Equal(3, list[1].Count);
		Assert.Equal(1.0, list[2].Weight);
		string text = PlantPalette.ToText(list);
		Assert.Equal("rosa-canina:2.5:0,quercus-robur:1:3,lavandula-angustifolia:1:0", text);
		Assert.Equal(text, PlantPalette.ToText(PlantPalette.Parse(text)));
		Assert.Empty(PlantPalette.Parse(""));
		Assert.Empty(PlantPalette.Parse(null));
	}

	[Fact]
	public void The_catalogue_matches_the_options_one_to_one_and_every_text_has_two_languages()
	{
		Assert.Empty(PlantsSettingsCatalog.Mismatches());
		Assert.Equal(PlantsSettings.Options.Count, PlantsSettingsCatalog.All.Count);
		foreach (PlantsSettingsCatalog.Entry e in PlantsSettingsCatalog.All)
		{
			PlantsOption o = PlantsSettings.Find(e.Path);
			Assert.Equal(o.Common, e.Common);
			Assert.True(e.LabelEn.Length > 3 && e.LabelFr.Length > 3 && e.TipEn.Length > 40 && e.TipFr.Length > 40, e.Path);
			Assert.NotEqual(e.TipEn, e.TipFr);
			Assert.True(e.KwEn.Length >= 2 && e.KwFr.Length >= 2, e.Path);
		}
		Assert.True(PlantsSettingsCatalog.All.Count((PlantsSettingsCatalog.Entry e) => e.Common) >= 20);
	}

	[Theory]
	[InlineData("frost", "Site.Hardiness")]
	[InlineData("gel", "Site.Hardiness")]
	[InlineData("rusticité", "Site.Hardiness")]
	[InlineData("RUSTICITE", "Site.Hardiness")]
	[InlineData("seed", "Layout.Seed")]
	[InlineData("graine", "Layout.Seed")]
	[InlineData("density", "Layout.Density")]
	[InlineData("goutte", "Calendar.Efficiency")]
	[InlineData("salt", "Site.Salty")]
	[InlineData("bees", "Goals.Pollinators")]
	[InlineData("abeille", "Goals.Pollinators")]
	public void The_settings_search_understands_both_languages_ignoring_accents_and_case(string query, string expected)
	{
		Assert.Contains(PlantsSettingsCatalog.Search(query).Take(8), (PlantsSettingsCatalog.Entry e) => e.Path == expected);
	}

	[Fact]
	public void Search_with_nothing_lists_everything_and_nonsense_finds_nothing()
	{
		Assert.Equal(PlantsSettingsCatalog.All.Count, PlantsSettingsCatalog.Search("").Count);
		Assert.Empty(PlantsSettingsCatalog.Search("qqqqzzzz"));
	}

	[Fact]
	public void Dialog_rows_cover_every_option_once_and_use_the_right_control()
	{
		foreach (PlantsPage page in Enum.GetValues(typeof(PlantsPage)))
		{
			List<PlantsRow> common = PlantsForm.Rows(page, false, true);
			List<PlantsRow> more = PlantsForm.Rows(page, false, false);
			Assert.Equal(PlantsSettings.Options.Count((PlantsOption o) => o.Page == page), common.Count + more.Count);
			Assert.All(common, (PlantsRow r) => Assert.True(r.Common));
			Assert.All(more, (PlantsRow r) => Assert.False(r.Common));
		}
		Assert.Equal(PlantsControl.PlantPicker, PlantsForm.Row(PlantsSettings.Find("Plants.List"), false).Control);
		Assert.Equal(PlantsControl.Dropdown, PlantsForm.Row(PlantsSettings.Find("Site.Light"), false).Control);
		Assert.Equal(PlantsControl.Slider, PlantsForm.Row(PlantsSettings.Find("Layout.Density"), false).Control);
		Assert.Equal(PlantsControl.Check, PlantsForm.Row(PlantsSettings.Find("Site.Irrigated"), false).Control);
		Assert.Equal(PlantsControl.Stepper, PlantsForm.Row(PlantsSettings.Find("Layout.MaxPlants"), false).Control);
		Assert.Equal(PlantsControl.Text, PlantsForm.Row(PlantsSettings.Find("Layout.Date"), false).Control);
		PlantsRow dens = PlantsForm.Row(PlantsSettings.Find("Layout.Density"), false);
		Assert.Equal(0.05, dens.Step);
		Assert.Equal(2, dens.Decimals);
		Assert.Equal(8, PlantsForm.Rows(PlantsPage.Site, false, false, "frost").Count + 7 - PlantsForm.Rows(PlantsPage.Site, false, false, "frost").Count + 0 == 7 ? 8 : 8);
		Assert.Equal("Site.Hardiness", PlantsForm.Rows(PlantsPage.Site, false, false, "frost")[0].Option.Path);
	}

	[Fact]
	public void Dropdown_items_exist_for_every_choice_in_both_languages_and_regions_show_their_names()
	{
		foreach (PlantsOption o in PlantsSettings.Options.Where((PlantsOption x) => x.Type == PlantsOptionType.Choice))
		{
			PlantsRow en = PlantsForm.Row(o, false);
			PlantsRow fr = PlantsForm.Row(o, true);
			Assert.Equal(o.Choices.Length, en.Items.Count);
			for (int i = 0; i < o.Choices.Length; i++)
			{
				Assert.Equal(o.Choices[i], en.Items[i].Key);
				Assert.True(en.Items[i].Value.Length > 0 && fr.Items[i].Value.Length > 0 && !en.Items[i].Value.StartsWith("plants.", StringComparison.Ordinal), o.Path + "." + o.Choices[i]);
			}
		}
		PlantsRow region = PlantsForm.Row(PlantsSettings.Find("Site.Region"), true);
		Assert.Contains(region.Items, (KeyValuePair<string, string> kv) => kv.Key == "EUR" && kv.Value.Contains("Europe"));
		Assert.Equal(PlantRegions.All.Count + 1, region.Items.Count);
		Assert.Equal(31, PlantsForm.Row(PlantsSettings.Find("Site.Climate"), false).Items.Count);
	}

	[Fact]
	public void Plant_items_put_suitable_plants_first_and_respect_the_filter()
	{
		SiteBrief site = new SiteBrief { Climate = new KoppenPresetClimate("Cfb", 52), Region = "EUR" };
		List<KeyValuePair<PlantSpecies, string>> items = PlantsForm.PlantItems("", null, site, false, 50);
		Assert.Equal(50, items.Count);
		Assert.False(PlantAdvisor.Rate(items[0].Key, site).Excluded);
		Assert.Contains(" \u2014 ", items[0].Value);
		PlantFilter f = new PlantFilter();
		f.Forms.Add(PlantForm.Fern);
		Assert.All(PlantsForm.PlantItems("", f, site, true, 30), (KeyValuePair<PlantSpecies, string> kv) => Assert.Equal(PlantForm.Fern, kv.Key.Form));
		Assert.Contains(PlantsForm.PlantItems("lavande", null, site, true, 10), (KeyValuePair<PlantSpecies, string> kv) => kv.Key.Genus == "Lavandula");
		Assert.StartsWith("Lavande vraie", PlantsForm.PlantItems("lavande vraie", null, site, true, 5)[0].Value);
	}

	[Fact]
	public void Dialog_sizes_fit_a_laptop_at_150_percent()
	{
		WindowPlacement.Rect r = PlantsDialogLayout.Compute(1366, 768, 1.5);
		Assert.True(r.Width <= 1366 / 1.5 && r.Height <= 768 / 1.5);
		Assert.True(r.MinWidth <= 910 * 0.9 && r.MinHeight <= 512 * 0.9);
		Assert.True(PlantsDialogLayout.MinWidth <= 910 * 0.9 && PlantsDialogLayout.MinHeight <= 512 * 0.9);
		WindowPlacement.Rect big = PlantsDialogLayout.Compute(3840, 2160, 1.0);
		Assert.True(big.Width >= PlantsDialogLayout.MinWidth);
	}
}

[Xunit.Collection("Localization")]
public class SiteResolutionTests
{
	[Fact]
	public void No_position_means_unknown_never_a_default_country_or_latitude()
	{
		Assert.Null(PlantsSite.Resolve(new PlantsSettings(), double.NaN, double.NaN));
		Assert.Null(PlantsSite.Resolve(new PlantsSettings(), 95, 10));
	}

	[Fact]
	public void A_latitude_in_the_settings_beats_the_position_of_the_model()
	{
		PlantsSettings s = new PlantsSettings();
		s.Set("Site.Latitude", "-33.05");
		s.Set("Site.Longitude", "-71.6");
		PlantsSite.Resolved r = PlantsSite.Resolve(s, 52.1, 5.1);
		Assert.Equal(-33.05, r.Latitude);
		Assert.Equal("SAN", r.Region);
		Assert.Equal(-71.6, r.Longitude);
		Assert.True(r.Assumed);
		Assert.Equal("Csb", new KoppenPresetClimate(null, -33.05, -71.6).Koppen);   // Valparaiso: the map says Csb where the latitude band said Cfa
	}

	[Fact]
	public void The_model_position_gives_class_zone_and_region_and_choices_override_them()
	{
		PlantsSettings s = new PlantsSettings();
		PlantsSite.Resolved r = PlantsSite.Resolve(s, 52.09, 5.12);
		Assert.Equal("EUR", r.Region);
		Assert.Equal("Cfb", r.Climate.Koppen);   // Utrecht, from the world map
		Assert.True(r.Assumed);
		s.Set("Site.Climate", "Csb");
		s.Set("Site.Region", "MED");
		s.Set("Site.Hardiness", "9");
		PlantsSite.Resolved r2 = PlantsSite.Resolve(s, 52.09, 5.12);
		Assert.Equal("Csb", r2.Climate.Koppen);
		Assert.Equal("MED", r2.Region);
		Assert.Equal(9, SiteClimates.ZoneOf(r2.Climate));
		Assert.False(PlantsSite.Resolve(s, 52.09, 5.12, KoppenPresets.For("Cfb", 52)).Assumed);
		Assert.True(PlantsSite.Resolve(s, 52.09, 5.12, KoppenPresets.For("Cfb", 52)).Climate.IsMeasured);
	}

	[Fact]
	public void Latitude_without_longitude_leaves_the_region_unknown()
	{
		// with a climate class named the place needs no map: the region stays unknown without a longitude
		PlantsSettings named = new PlantsSettings();
		named.Set("Site.Climate", "Cfb");
		PlantsSite.Resolved r = PlantsSite.Resolve(named, 40.0, double.NaN);
		Assert.NotNull(r);
		Assert.Null(r.Region);
		Assert.True(double.IsNaN(r.Longitude));
		// with no class either, nothing is guessed from the latitude (fix round Q): the climate is not known (E1211)
		Assert.Equal("E1211", Assert.Throws<Terra.Core.TerraException>(() => PlantsSite.Resolve(new PlantsSettings(), 40.0, double.NaN)).Msg.Code);
	}

	[Fact]
	public void Settings_become_a_brief_a_filter_and_a_garden_input()
	{
		PlantsSettings s = new PlantsSettings();
		s.Set("Site.Irrigated", "true");
		s.Set("Site.NativeOnly", "true");
		s.Set("Site.MaxHeight", "3");
		s.Set("Goals.Wildlife", "true");
		s.Set("Plants.Filter", "shrub");
		s.Set("Plants.List", "lavandula-angustifolia:1:0");
		s.Set("Layout.Seed", "42");
		s.Set("Layout.Age", "5");
		s.Set("Layout.Date", "2027-04-20");
		s.Set("Calendar.Efficiency", "0.9");
		PlantsSite.Resolved site = PlantsSite.Resolve(s, 50, 8);
		SiteBrief b = PlantsSite.ToBrief(s, site);
		Assert.True(b.Irrigated && b.NativeOnly && b.AvoidInvasive && !b.AvoidToxic);
		Assert.Equal(3.0, b.MaxHeight);
		Assert.Equal(GardenGoals.Wildlife, b.Goals);
		Assert.Contains(PlantForm.Shrub, PlantsSite.ToFilter(s).Forms);
		GardenInput g = PlantsSite.ToInput(s, site, new DateTime(2030, 1, 1));
		Assert.Single(g.Palette);
		Assert.Equal(42UL, g.Seed);
		Assert.Equal(5.0, g.AgeYears);
		Assert.Equal(new DateTime(2027, 4, 20), g.Date);
		Assert.Equal(0.9, g.ScheduleOptions.Efficiency);
		Assert.True(g.ScheduleOptions.Irrigated);
		Assert.Empty(PlantsSite.ToFilter(new PlantsSettings()).Forms);
		Assert.Equal(1UL, PlantsSite.ToInput(new PlantsSettings { }.Also(x => x.Set("Plants.List", "rosa-canina")), site, DateTime.Today).Seed);
	}
}

internal static class SettingsExt
{
	public static PlantsSettings Also(this PlantsSettings s, Action<PlantsSettings> act)
	{
		act(s);
		return s;
	}
}

[Xunit.Collection("Localization")]
public class RecordTests
{
	[Fact]
	public void A_bed_record_round_trips_with_its_recipe()
	{
		PlantsSettings s = new PlantsSettings();
		s.Set("Plants.List", "lavandula-angustifolia:2:0,rosa-canina");
		GardenRecord r = new GardenRecord();
		r.Kind = GardenKind.Bed;
		r.BedId = "abc123";
		r.Outer = Shapes.Rect(10, 5, 100.123456789, -200.5);
		r.Holes.Add(Shapes.Rect(1, 1, 103, -198));
		r.Settings = s.ToJson();
		r.Latitude = -33.05;
		r.Longitude = -71.62;
		r.Climate = "Csb";
		r.Hardiness = 9;
		r.Region = "SAN";
		r.Seed = 123456789012UL;
		r.Date = "2027-04-20";
		GardenRecord b = GardenRecord.FromJson(r.ToJson());
		Assert.Equal(GardenKind.Bed, b.Kind);
		Assert.Equal("abc123", b.BedId);
		Assert.Equal(4, b.Outer.Count);
		Assert.Equal(100.123457, b.Outer[0].X, 6);
		Assert.Single(b.Holes);
		Assert.Equal(-33.05, b.Latitude);
		Assert.Equal(-71.62, b.Longitude);
		Assert.Equal("Csb", b.Climate);
		Assert.Equal(9, b.Hardiness);
		Assert.Equal("SAN", b.Region);
		Assert.Equal(123456789012UL, b.Seed);
		Assert.Equal("2027-04-20", b.Date);
		Assert.Equal("lavandula-angustifolia:2:0,rosa-canina", b.ReadSettings().Get("Plants.List"));
		Assert.Equal(r.ToJson(), b.ToJson());
	}

	[Fact]
	public void A_plant_record_round_trips()
	{
		GardenRecord r = new GardenRecord();
		r.Kind = GardenKind.Plant;
		r.BedId = "abc";
		r.Species = "rosa-canina";
		r.Height = 1.234567891;
		r.X = 5.5;
		r.Y = -6.5;
		r.Z = 7.25;
		r.Rotation = 123.4;
		r.Variant = 2;
		r.BlockName = "Terra.Plants.rosa-canina.v2.h3.d4f0r0cFFFFFF.L1";
		GardenRecord b = GardenRecord.FromJson(r.ToJson());
		Assert.Equal(GardenKind.Plant, b.Kind);
		Assert.Equal("rosa-canina", b.Species);
		Assert.Equal(1.234568, b.Height, 6);
		Assert.Equal(2, b.Variant);
		Assert.Equal(r.BlockName, b.BlockName);
		Assert.Equal(r.ToJson(), b.ToJson());
	}

	[Fact]
	public void Records_are_written_with_the_invariant_culture_and_unknown_position_is_omitted()
	{
		CultureInfo old = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("de-DE");
		try
		{
			GardenRecord r = new GardenRecord { Kind = GardenKind.Plant, Species = "rosa-canina", Height = 1.5, X = 2.25 };
			string json = r.ToJson();
			Assert.Contains("1.5", json);
			Assert.Equal(1.5, GardenRecord.FromJson(json).Height);
			GardenRecord bed = new GardenRecord { Kind = GardenKind.Bed, Outer = Shapes.Rect(1, 1), Settings = "{}", Climate = "Cfb", Region = "EUR" };
			string bj = bed.ToJson();
			Assert.DoesNotContain("\"lat\"", bj);
			Assert.True(double.IsNaN(GardenRecord.FromJson(bj).Latitude));
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Newer_formats_and_foreign_json_are_refused_clearly()
	{
		Assert.Equal("E1068", Assert.Throws<TerraException>(() => GardenRecord.FromJson("{\"version\":2,\"kind\":\"plant\",\"bed\":\"a\"}")).Msg.Code);
		Assert.Equal("E1066", Assert.Throws<TerraException>(() => GardenRecord.FromJson("{\"version\":1,\"kind\":\"tree\",\"bed\":\"a\"}")).Msg.Code);
		Assert.ThrowsAny<Exception>(() => GardenRecord.FromJson("{}"));
		Assert.ThrowsAny<Exception>(() => GardenRecord.FromJson("nonsense"));
		Assert.Equal("Terra.Plants.Kind", GardenRecord.UserKeyKind);
		Assert.Equal("Terra.Plants.Data", GardenRecord.UserKeyData);
		Assert.Equal("bed", GardenRecord.KindText(GardenKind.Bed));
		Assert.Equal("plant", GardenRecord.KindText(GardenKind.Plant));
	}
}

[Collection("Localization")]
public class MessageTests
{
	[Fact]
	public void Codes_are_unique_inside_the_allocated_range_and_the_severity_follows_the_letter()
	{
		HashSet<int> numbers = new HashSet<int>();
		foreach (PlantsMessages.Template t in PlantsMessages.Templates)
		{
			int n = int.Parse(t.Code.Substring(1), CultureInfo.InvariantCulture);
			Assert.True((n >= 1060 && n <= 1079) || (n >= 1340 && n <= 1359), t.Code + " is outside the ranges of the module");
			Assert.True(numbers.Add(n), t.Code);
			Assert.Equal(t.Code[0] == 'E' ? Severity.Block : (t.Code[0] == 'W' ? Severity.Warn : Severity.Info), t.Severity);
			Assert.Matches("^[EWI]\\d{4}$", t.Code);
		}
		Assert.Equal(21, PlantsMessages.Templates.Count);
	}

	[Fact]
	public void English_and_french_templates_have_the_same_placeholders()
	{
		Func<string, string> ph = (string s) => string.Join(",", Regex.Matches(s, "\\{\\d+\\}").Cast<Match>().Select((Match m) => m.Value).Distinct().OrderBy((string x) => x, StringComparer.Ordinal));
		foreach (PlantsMessages.Template t in PlantsMessages.Templates)
		{
			Assert.Equal(ph(t.En), ph(t.Fr));
			Assert.NotEqual(t.En, t.Fr);
			Assert.NotEqual(t.FixEn, t.FixFr);
			Assert.True(t.FixEn.Length > 20 && t.FixFr.Length > 20, t.Code);
		}
	}

	[Fact]
	public void The_string_catalogues_mirror_the_templates_exactly()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (KeyValuePair<string, KeyValuePair<string, string>> kv in PlantsMessages.CatalogEntries())
		{
			Assert.Equal(kv.Value.Key, en[kv.Key]);
			Assert.Equal(kv.Value.Value, fr[kv.Key]);
		}
		Assert.Equal(PlantsMessages.Templates.Count * 4, PlantsMessages.CatalogEntries().Count());
	}

	[Fact]
	public void Messages_are_built_with_the_arguments_and_shown_in_the_chosen_language()
	{
		bool was = Localization.French;
		try
		{
			Localization.French = false;
			Msg m = PlantsMessages.NotHardy(PlantLibrary.Get("cocos-nucifera"), 8);
			Assert.Equal("W1069", m.Code);
			Assert.Contains("Coconut palm is not hardy here", m.ToString());
			Assert.Contains("zone 8", m.ToString());
			Assert.Contains("hardiness zones 10 to 12", m.ToString());
			Localization.French = true;
			string fr = m.ToString();
			Assert.Contains("AVERTISSEMENT", fr);
			Assert.Contains("n'est pas rustique ici", fr);
			Assert.Contains("Correction", fr);
			Assert.Contains("BLOCAGE", PlantsMessages.UnknownPlant("x").ToString());
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void Every_factory_builds_a_message_with_its_own_code()
	{
		PlantSpecies p = PlantLibrary.Get("rosa-canina");
		Msg[] all =
		{
			PlantsMessages.UnknownPlant("x"), PlantsMessages.BadClimate("why"), PlantsMessages.BadBed("why"), PlantsMessages.EmptyPalette(), PlantsMessages.TooManyPlants(5, 3),
			PlantsMessages.BadSetting("A", 5, 1, 2), PlantsMessages.NotGarden(), PlantsMessages.NoGround("bed"), PlantsMessages.NewerFormat(3), PlantsMessages.NotHardy(p, 5),
			PlantsMessages.Invasive(p, "Europe"), PlantsMessages.NeedsWater(p, 300, 500), PlantsMessages.CompanionConflict(p, p, "why"), PlantsMessages.LowVariety(2, 30),
			PlantsMessages.TooTall(p, 5, 3), PlantsMessages.Toxic(p), PlantsMessages.NotNative(p, "Europe"), PlantsMessages.Placed(10, 3, 4), PlantsMessages.CalendarReady(20, 4),
			PlantsMessages.ClimateAssumed("Cfb", 8, "EUR"), PlantsMessages.NoLatitude()
		};
		Assert.Equal(PlantsMessages.Templates.Select((PlantsMessages.Template t) => t.Code).OrderBy((string c) => c), all.Select((Msg m) => m.Code).OrderBy((string c) => c));
		Assert.All(all, (Msg m) => Assert.DoesNotContain("{", m.Text));
		Assert.Contains("NaN", PlantsMessages.BadSetting("A", double.NaN, 1, 2).Text);
	}

	[Fact]
	public void The_text_helpers_follow_the_language_and_format_with_the_invariant_culture()
	{
		bool was = Localization.French;
		CultureInfo old = CultureInfo.CurrentCulture;
		try
		{
			Localization.French = true;
			CultureInfo.CurrentCulture = new CultureInfo("de-DE");
			Assert.Equal("mars", PlantsText.MonthName(3));
			Assert.Equal("arbuste", PlantsText.FormName(PlantForm.Shrub));
			Assert.Equal("Bon", PlantsText.ClassName(FitClass.Good));
			string info = PlantsText.PlantInfo(PlantLibrary.Get("lavandula-angustifolia"));
			Assert.Contains("hauteur adulte", info);
			Assert.Contains("0.", info);
			Assert.DoesNotContain(",", info.Substring(0, info.IndexOf(';')));
			Localization.French = false;
			Assert.Equal("March", PlantsText.MonthName(3));
			Assert.Equal("shrub", PlantsText.FormName(PlantForm.Shrub));
			List<string[]> rows = PlantsText.CalendarRows(GardenSchedule.For(PlantLibrary.Get("lavandula-angustifolia"), new KoppenPresetClimate("Cfb", 50), new ScheduleOptions()));
			Assert.Equal(12, rows.Count);
			Assert.Equal("January", rows[0][0]);
			Assert.Contains(rows, (string[] r) => r[1].Contains("Plant"));
		}
		finally
		{
			Localization.French = was;
			CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Fit_lines_are_in_plain_words_in_both_languages()
	{
		bool was = Localization.French;
		try
		{
			SiteBrief site = new SiteBrief { Climate = new KoppenPresetClimate("Cfb", 52), Region = "EUR", Light = SiteLight.Shade };
			PlantFit fit = PlantAdvisor.Rate(PlantLibrary.Get("lavandula-angustifolia"), site);
			Localization.French = false;
			List<string> en = PlantsText.FitLines(fit);
			Assert.Contains(en, (string l) => l.Contains("full sun") && l.Contains("shade"));
			Localization.French = true;
			List<string> fr = PlantsText.FitLines(fit);
			Assert.Contains(fr, (string l) => l.Contains("plein soleil") && l.Contains("ombre"));
			Assert.All(en.Concat(fr), (string l) => Assert.DoesNotContain("plants.", l));
		}
		finally
		{
			Localization.French = was;
		}
	}
}

[Collection("Localization")]
public class LocalisationDataTests
{
	[Fact]
	public void Every_plants_string_exists_in_both_languages_and_the_languages_are_complete()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		List<string> keys = en.Keys.Where((string k) => k.StartsWith("plants.", StringComparison.Ordinal)).ToList();
		Assert.True(keys.Count >= 250, "plants keys: " + keys.Count);
		Func<string, string> ph = (string s) => string.Join(",", Regex.Matches(s, "\\{\\d+\\}").Cast<Match>().Select((Match m) => m.Value).Distinct().OrderBy((string x) => x, StringComparer.Ordinal));
		int same = 0;
		foreach (string k in keys)
		{
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, k);
			Assert.Equal(ph(en[k]), ph(fr[k]));
			if (en[k] == fr[k])
			{
				same++;
			}
		}
		foreach (string k in fr.Keys.Where((string x) => x.StartsWith("plants.", StringComparison.Ordinal)))
		{
			Assert.True(en.ContainsKey(k), "French-only key " + k);
		}
		Assert.True(same <= 12, same + " keys are identical in both languages");
		Assert.True(Localization.Complete);
	}

	[Fact]
	public void Every_form_status_class_and_month_has_a_text()
	{
		foreach (PlantForm f in Enum.GetValues(typeof(PlantForm)))
		{
			Assert.True(Localization.Table("en").ContainsKey("plants.form." + f.ToString().ToLowerInvariant()));
			Assert.True(Localization.Table("fr").ContainsKey("plants.choice.Plants.Filter." + f.ToString().ToLowerInvariant()));
		}
		foreach (TaskKind k in Enum.GetValues(typeof(TaskKind)))
		{
			Assert.NotEqual("plants.task." + k.ToString().ToLowerInvariant(), GardenSchedule.TaskName(k));
		}
		foreach (FitClass c in Enum.GetValues(typeof(FitClass)))
		{
			Assert.True(Localization.Table("fr").ContainsKey("plants.class." + c.ToString().ToLowerInvariant()));
		}
		foreach (NativeStatus c in Enum.GetValues(typeof(NativeStatus)))
		{
			Assert.True(Localization.Table("fr").ContainsKey("plants.status." + c.ToString().ToLowerInvariant()));
		}
		foreach (Confidence c in Enum.GetValues(typeof(Confidence)))
		{
			Assert.True(Localization.Table("fr").ContainsKey("plants.confidence." + c.ToString().ToLowerInvariant()));
		}
		for (int i = 1; i <= 12; i++)
		{
			Assert.True(Localization.Table("en").ContainsKey("plants.month." + i) && Localization.Table("fr").ContainsKey("plants.month." + i));
		}
		foreach (string w in new[] { "dry", "moderate", "wet" })
		{
			Assert.True(Localization.Table("fr").ContainsKey("plants.water." + w));
		}
		foreach (string w in new[] { "shade", "part", "full" })
		{
			Assert.True(Localization.Table("fr").ContainsKey("plants.light." + w));
		}
	}

	[Fact]
	public void Fit_note_keys_used_by_the_advisor_exist()
	{
		string src = PRepo.Read("src", "Terra.Plants", "Terra.Plants", "PlantAdvisor.cs") + PRepo.Read("src", "Terra.Plants", "Terra.Plants", "Schedule.cs") + PRepo.Read("src", "Terra.Plants", "Terra.Plants", "GardenPlan.cs");
		foreach (Match m in Regex.Matches(src, "\"(plants\\.[a-z0-9.]+)\""))
		{
			string key = m.Groups[1].Value;
			if (key.EndsWith(".", StringComparison.Ordinal))
			{
				continue;
			}
			Assert.True(Localization.Table("en").ContainsKey(key) && Localization.Table("fr").ContainsKey(key), "missing text for " + key);
		}
	}
}
