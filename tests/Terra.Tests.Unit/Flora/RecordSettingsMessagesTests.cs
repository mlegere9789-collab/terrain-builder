using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

[Xunit.Collection("Localization")]
public class FloraRecordTests
{
	private static FloraRecord Tree()
	{
		FloraRecord r = new FloraRecord();
		r.Kind = FloraKind.Tree;
		r.Species = "prunus-serrulata";
		r.Height = 8.5;
		r.Seed = 18446744073709551615UL;
		r.Season = "spring";
		r.Date = "2025-04-03";
		r.Latitude = 35.01;
		r.Detail = "high";
		r.CrownScale = 1.2;
		r.Vigour = 0.9;
		r.Variants = 6;
		r.HeightTolerance = 4;
		r.X = 12.5;
		r.Y = -3.25;
		r.Z = 101.125;
		r.Rotation = 33;
		r.BlockName = "Terra.Flora.Tree.prunus-serrulata.v3.h22.d4f1r0cF6C6D4.L0";
		return r;
	}

	private static FloraRecord Lawn()
	{
		FloraRecord r = new FloraRecord();
		r.Kind = FloraKind.Lawn;
		r.Outer = Shapes.LShape();
		r.Holes = new List<List<Vec2>> { Shapes.Square(2, 3, 3) };
		r.Mix = "lolium-perenne:60;festuca-rubra:40";
		r.MowHeight = 35;
		r.Irrigation = "drip";
		r.IrrigationTarget = 0.7;
		r.StripeStrength = 0.6;
		r.StripeAngle = 45;
		r.StripeWidth = 0.8;
		r.MaxEdge = 0.75;
		r.Zone = "Cfb";
		r.Season = "auto";
		r.Date = "";
		r.Latitude = double.NaN;
		r.Seed = 77;
		return r;
	}

	[Fact]
	public void Tree_record_roundtrips_every_field()
	{
		FloraRecord a = Tree();
		FloraRecord b = FloraRecord.FromJson(a.ToJson());
		Assert.Equal(a.ToJson(), b.ToJson());
		Assert.Equal(a.Seed, b.Seed);
		Assert.Equal(a.Latitude, b.Latitude);
		Assert.Equal(a.BlockName, b.BlockName);
		Assert.Equal(FloraKind.Tree, b.Kind);
	}

	[Fact]
	public void Lawn_record_roundtrips_including_holes_and_unknown_latitude()
	{
		FloraRecord a = Lawn();
		FloraRecord b = FloraRecord.FromJson(a.ToJson());
		Assert.Equal(a.ToJson(), b.ToJson());
		Assert.True(double.IsNaN(b.Latitude));
		Assert.Single(b.Holes);
		Assert.Equal(6, b.Outer.Count);
		Assert.Equal(a.Outer[3].X, b.Outer[3].X);
	}

	[Fact]
	public void Json_is_culture_invariant_and_deterministic()
	{
		CultureInfo old = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			string j = Tree().ToJson();
			Assert.Contains("8.5", j);
			Assert.DoesNotContain("8,5", j);
			Assert.Equal(j, Tree().ToJson());
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Clone_is_deep()
	{
		FloraRecord a = Lawn();
		FloraRecord b = a.Clone();
		b.Outer[0] = new Vec2(99, 99);
		Assert.NotEqual(a.Outer[0].X, b.Outer[0].X);
	}

	[Theory]
	[InlineData("")]
	[InlineData("not json")]
	[InlineData("{}")]
	[InlineData("{\"v\":1}")]
	[InlineData("{\"v\":1,\"kind\":\"rock\"}")]
	[InlineData("[1,2,3]")]
	public void Foreign_text_is_refused_with_E1386(string text)
	{
		TerraException ex = Assert.Throws<TerraException>(() => FloraRecord.FromJson(text));
		Assert.Equal("E1386", ex.Msg.Code);
	}

	[Fact]
	public void A_newer_format_is_refused_with_E1389()
	{
		string j = Tree().ToJson().Replace("\"v\":1", "\"v\":2");
		TerraException ex = Assert.Throws<TerraException>(() => FloraRecord.FromJson(j));
		Assert.Equal("E1389", ex.Msg.Code);
		Assert.Contains("2", ex.Msg.Text);
	}

	[Fact]
	public void Validate_accepts_good_and_rejects_bad_records()
	{
		Tree().Validate();
		Lawn().Validate();
		FloraRecord t = Tree();
		t.Species = "nothing";
		Assert.Equal("E1380", Assert.Throws<TerraException>(() => t.Validate()).Msg.Code);
		t = Tree();
		t.Height = 0.2;
		Assert.Equal("E1381", Assert.Throws<TerraException>(() => t.Validate()).Msg.Code);
		t = Tree();
		t.Season = "monsoon";
		Assert.Equal("E1388", Assert.Throws<TerraException>(() => t.Validate()).Msg.Code);
		FloraRecord l = Lawn();
		l.Outer = new List<Vec2> { new Vec2(0, 0), new Vec2(1, 1) };
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => l.Validate()).Msg.Code);
		l = Lawn();
		l.Mix = "lolium-perenne:50";
		Assert.Equal("E1383", Assert.Throws<TerraException>(() => l.Validate()).Msg.Code);
	}

	[Theory]
	[InlineData("height", 8.5, 8.6, EditEffect.Transform)]
	[InlineData("height", 8.5, 12.0, EditEffect.Block)]
	[InlineData("x", 12.5, 20.0, EditEffect.Transform)]
	[InlineData("rotation", 33, 90, EditEffect.Transform)]
	public void Tree_edit_effects_for_numbers(string field, double from, double to, EditEffect expect)
	{
		FloraRecord a = Tree();
		FloraRecord b = Tree();
		Set(a, field, from);
		Set(b, field, to);
		Assert.Equal(expect, FloraEdit.Classify(a, b));
	}

	private static void Set(FloraRecord r, string f, double v)
	{
		switch (f)
		{
			case "height":
				r.Height = v;
				break;
			case "x":
				r.X = v;
				break;
			case "rotation":
				r.Rotation = v;
				break;
		}
	}

	[Fact]
	public void Tree_edit_effects_for_class_changes()
	{
		FloraRecord a = Tree();
		Assert.Equal(EditEffect.None, FloraEdit.Classify(a, Tree()));
		foreach (Action<FloraRecord> change in new Action<FloraRecord>[] { (FloraRecord r) => r.Species = "tilia-cordata", (FloraRecord r) => r.Seed = 4, (FloraRecord r) => r.Season = "autumn", (FloraRecord r) => r.Date = "2025-10-01", (FloraRecord r) => r.Detail = "low", (FloraRecord r) => r.CrownScale = 0.8, (FloraRecord r) => r.Vigour = 0.5, (FloraRecord r) => r.Variants = 2, (FloraRecord r) => r.HeightTolerance = 10, (FloraRecord r) => r.Latitude = -35 })
		{
			FloraRecord b = Tree();
			change(b);
			Assert.Equal(EditEffect.Block, FloraEdit.Classify(a, b));
		}
	}

	[Fact]
	public void Lawn_edit_effects()
	{
		FloraRecord a = Lawn();
		Assert.Equal(EditEffect.None, FloraEdit.Classify(a, Lawn()));
		FloraRecord b = Lawn();
		b.Outer[2] = new Vec2(21, 8);
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(a, b));
		b = Lawn();
		b.Holes.Clear();
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(a, b));
		b = Lawn();
		b.MaxEdge = 0.5;
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(a, b));
		b = Lawn();
		b.StripeWidth = 2;
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(a, b));
		b = Lawn();
		b.StripeStrength = 0;
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(a, b));
		b = Lawn();
		b.Mix = "poa-pratensis:100";
		Assert.Equal(EditEffect.Recolour, FloraEdit.Classify(a, b));
		b = Lawn();
		b.StripeAngle = 10;
		Assert.Equal(EditEffect.Recolour, FloraEdit.Classify(a, b));
		b = Lawn();
		b.Season = "winter";
		Assert.Equal(EditEffect.Recolour, FloraEdit.Classify(a, b));
		b = Lawn();
		b.MowHeight = 60;
		Assert.Equal(EditEffect.PlanOnly, FloraEdit.Classify(a, b));
		b = Lawn();
		b.Irrigation = "none";
		Assert.Equal(EditEffect.Recolour, FloraEdit.Classify(a, b));
	}

	[Fact]
	public void Changing_kind_is_a_full_rebuild()
	{
		Assert.Equal(EditEffect.Block, FloraEdit.Classify(Lawn(), Tree()));
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(Tree(), Lawn()));
	}

	[Fact]
	public void Records_become_specs()
	{
		TreeSpec t = FloraEdit.ToSpec(Tree(), 10, new DateTime(2025, 6, 1));
		Assert.Equal("prunus-serrulata", t.SpeciesId);
		Assert.Equal(8.5, t.Height);
		Assert.Equal(TreeLod.High, t.Lod);
		Assert.Equal(new DateTime(2025, 4, 3), t.Date);
		Assert.Equal(35.01, t.Latitude);
		FloraRecord auto = Tree();
		auto.Date = "";
		auto.Season = "auto";
		auto.Latitude = double.NaN;
		TreeSpec t2 = FloraEdit.ToSpec(auto, -33, new DateTime(2025, 6, 1));
		Assert.Equal(-33.0, t2.Latitude);
		Assert.Equal(new DateTime(2025, 6, 1), t2.Date);
		FloraRecord seasonal = Tree();
		seasonal.Date = "";
		seasonal.Season = "winter";
		TreeSpec t3 = FloraEdit.ToSpec(seasonal, 35, new DateTime(2025, 6, 1));
		Assert.Equal(Season.Winter, Seasons.Of(t3.Date, 35.01));
		LawnSpec l = FloraEdit.ToSpec(Lawn(), null, 47, new DateTime(2025, 6, 1));
		Assert.Equal(6, l.Outer.Count);
		Assert.Equal(IrrigationSystem.Drip, l.Care.Irrigation);
		Assert.Equal(47.0, l.Latitude);
		Assert.Equal(2, l.Mix.Parts.Count);
		Assert.Equal(0.75, l.MaxEdge);
		LawnResult built = LawnBuilder.Build(l);
		Assert.Equal(Poly.NetArea(l.Outer, l.Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList()), built.Area, 9);
	}
}

[Xunit.Collection("Localization")]
public class FloraSettingsTests
{
	public static IEnumerable<object[]> Paths()
	{
		return FloraSettings.Options.Select((FloraOption o) => new object[] { o.Path });
	}

	[Fact]
	public void There_are_33_options_with_unique_paths()
	{
		Assert.Equal(33, FloraSettings.Options.Count);
		Assert.Equal(33, FloraSettings.Options.Select((FloraOption o) => o.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count());
		Assert.True(FloraSettings.Options.Count((FloraOption o) => o.Common) >= 9);
		Assert.True(FloraSettings.Options.Count((FloraOption o) => !o.Common) >= 15);
	}

	[Theory]
	[MemberData(nameof(Paths))]
	public void Default_value_is_accepted_and_returned(string path)
	{
		FloraSettings s = new FloraSettings();
		FloraOption o = FloraSettings.Find(path);
		string def = s.Get(path);
		Assert.Equal(o.Default, def);
		s.Set(path, def);
		Assert.Equal(def, s.Get(path));
	}

	[Theory]
	[MemberData(nameof(Paths))]
	public void Range_edges_are_accepted_and_outside_is_refused(string path)
	{
		FloraOption o = FloraSettings.Find(path);
		FloraSettings s = new FloraSettings();
		if (o.Type == OptionType.Number || o.Type == OptionType.Integer)
		{
			s.Set(path, FM.Inv(o.Min));
			Assert.Equal(o.Min, s.Num(path));
			s.Set(path, FM.Inv(o.Max));
			Assert.Equal(o.Max, s.Num(path));
			Assert.Equal("E1388", Assert.Throws<TerraException>(() => s.Set(path, FM.Inv(o.Max + 1))).Msg.Code);
			Assert.Equal("E1388", Assert.Throws<TerraException>(() => s.Set(path, FM.Inv(o.Min - 1))).Msg.Code);
			Assert.Equal("E1388", Assert.Throws<TerraException>(() => s.Set(path, "abc")).Msg.Code);
			Assert.Equal("E1388", Assert.Throws<TerraException>(() => s.Set(path, "NaN")).Msg.Code);
		}
		else if (o.Type == OptionType.Choice)
		{
			foreach (string c in o.Choices)
			{
				s.Set(path, c.ToUpperInvariant());
				Assert.Equal(c, s.Get(path));
			}
			TerraException ex = Assert.Throws<TerraException>(() => s.Set(path, "zzz-not-a-choice"));
			Assert.Equal(path == "Tree.Species" ? "E1380" : "E1388", ex.Msg.Code);
		}
		else if (o.Type == OptionType.Bool)
		{
			s.Set(path, "TRUE");
			Assert.True(s.Bool(path));
			s.Set(path, "false");
			Assert.False(s.Bool(path));
			Assert.Equal("E1388", Assert.Throws<TerraException>(() => s.Set(path, "maybe")).Msg.Code);
		}
	}

	[Fact]
	public void Integer_options_refuse_fractions()
	{
		FloraSettings s = new FloraSettings();
		Assert.Throws<TerraException>(() => s.Set("Tree.Count", "2.5"));
		s.Set("Tree.Count", "12");
		Assert.Equal(12, s.Int("Tree.Count"));
	}

	[Fact]
	public void Text_options_validate_their_content()
	{
		FloraSettings s = new FloraSettings();
		s.Set("Lawn.Mix", "lolium-perenne:70;festuca-rubra:30");
		Assert.Equal("E1383", Assert.Throws<TerraException>(() => s.Set("Lawn.Mix", "lolium-perenne:70")).Msg.Code);
		s.Set("Lawn.Mix", "");
		s.Set("Tree.Date", "2025-04-03");
		Assert.Throws<TerraException>(() => s.Set("Tree.Date", "03/04/2025"));
		s.Set("Tree.Latitude", "-33.5");
		Assert.Equal(-33.5, s.Num("Tree.Latitude"));
		s.Set("Tree.Latitude", "");
		Assert.True(double.IsNaN(s.Num("Tree.Latitude")));
		Assert.Throws<TerraException>(() => s.Set("Tree.Latitude", "120"));
	}

	[Fact]
	public void Unknown_paths_throw_key_not_found_and_lookup_ignores_case()
	{
		FloraSettings s = new FloraSettings();
		Assert.Throws<KeyNotFoundException>(() => s.Get("Tree.Nothing"));
		Assert.Throws<KeyNotFoundException>(() => s.Set("Tree.Nothing", "1"));
		Assert.Equal("10", s.Get("tree.height"));
	}

	[Fact]
	public void Json_roundtrip_keeps_changed_values_and_is_sorted()
	{
		FloraSettings s = new FloraSettings();
		s.Set("Tree.Species", "betula-pendula");
		s.Set("Tree.Height", "12.5");
		s.Set("Lawn.Irrigation", "drip");
		s.Set("Lawn.Mix", "poa-pratensis:100");
		string j = s.ToJson();
		FloraSettings b = FloraSettings.FromJson(j);
		Assert.Equal(j, b.ToJson());
		Assert.Equal("betula-pendula", b.Get("Tree.Species"));
		Assert.Equal(12.5, b.Num("Tree.Height"));
		Assert.Equal(IrrigationSystem.Drip, b.Irrigation);
		List<string> keys = Regex.Matches(j, "\"([A-Za-z.]+)\":").Cast<Match>().Select((Match m) => m.Groups[1].Value).Where((string x) => x != "version").ToList();
		Assert.Equal(keys.OrderBy((string x) => x, StringComparer.Ordinal), keys);
	}

	[Fact]
	public void Json_from_garbage_values_is_refused_and_unknown_keys_are_ignored()
	{
		Assert.Equal("10", FloraSettings.FromJson("{\"version\":1,\"Nothing.Here\":\"x\"}").Get("Tree.Height"));
		Assert.Throws<TerraException>(() => FloraSettings.FromJson("{\"Tree.Height\":\"9999\"}"));
		Assert.Equal("10", FloraSettings.FromJson("").Get("Tree.Height"));
	}

	[Theory]
	[InlineData("high", TreeLod.High)]
	[InlineData("medium", TreeLod.Medium)]
	[InlineData("low", TreeLod.Low)]
	[InlineData("proxy", TreeLod.Proxy)]
	public void Detail_maps_to_lod(string value, TreeLod lod)
	{
		FloraSettings s = new FloraSettings();
		s.Set("Tree.Detail", value);
		Assert.Equal(lod, s.Lod);
	}

	[Theory]
	[InlineData("coarse", 2.0)]
	[InlineData("normal", 1.0)]
	[InlineData("fine", 0.4)]
	public void Lawn_detail_maps_to_edge_unless_overridden(string detail, double edge)
	{
		FloraSettings s = new FloraSettings();
		s.Set("Lawn.Detail", detail);
		Assert.Equal(edge, s.LawnEdge);
		s.Set("Lawn.MaxEdge", "0.7");
		Assert.Equal(0.7, s.LawnEdge);
	}

	[Fact]
	public void Season_date_uses_explicit_date_then_chosen_season_then_fallback()
	{
		FloraSettings s = new FloraSettings();
		DateTime fb = new DateTime(2025, 6, 6);
		Assert.Equal(fb, s.SeasonDate(40, fb));
		s.Set("Tree.Season", "winter");
		Assert.Equal(Season.Winter, Seasons.Of(s.SeasonDate(40, fb), 40));
		Assert.Equal(Season.Winter, Seasons.Of(s.SeasonDate(-40, fb), -40));
		s.Set("Tree.Date", "2024-02-02");
		Assert.Equal(new DateTime(2024, 2, 2), s.SeasonDate(40, fb));
	}

	[Fact]
	public void Derived_objects_carry_the_settings()
	{
		FloraSettings s = new FloraSettings();
		s.Set("Tree.Variants", "7");
		s.Set("Tree.HeightTolerance", "8");
		s.Set("Tree.Detail", "low");
		s.Set("Lawn.MowHeight", "55");
		s.Set("Lawn.Irrigation", "smart");
		s.Set("Lawn.Blades", "true");
		s.Set("Lawn.BladesDensity", "50");
		s.Set("Lawn.Mix", "poa-pratensis:50;festuca-rubra:50");
		BlockSettings b = s.ToBlockSettings(48, new DateTime(2025, 7, 1));
		Assert.Equal(7, b.Variants);
		Assert.Equal(8.0, b.HeightTolerancePercent);
		Assert.Equal(TreeLod.Low, b.Lod);
		LawnSpec l = s.ToLawnSpec(48, new DateTime(2025, 7, 1));
		Assert.Equal(55.0, l.Care.MowHeightMm);
		Assert.Equal(IrrigationSystem.Smart, l.Care.Irrigation);
		Assert.Equal(50.0, l.TuftsPerArea);
		Assert.Equal(2, l.Mix.Parts.Count);
		FloraSettings d = new FloraSettings();
		Assert.Null(d.ToLawnSpec(-30, new DateTime(2025, 1, 1)).Mix.Validate());
	}
}

[Xunit.Collection("Localization")]
public class SettingsCatalogTests
{
	[Fact]
	public void Catalogue_and_options_match_one_to_one()
	{
		Assert.Empty(FloraSettingsCatalog.Mismatches());
		Assert.Equal(FloraSettings.Options.Count, FloraSettingsCatalog.All.Count);
	}

	[Theory]
	[MemberData(nameof(FloraSettingsTests.Paths), MemberType = typeof(FloraSettingsTests))]
	public void Every_entry_has_english_and_french_text_keywords_and_a_useful_tip(string path)
	{
		FloraSettingsCatalog.Entry e = FloraSettingsCatalog.Find(path);
		Assert.NotNull(e);
		Assert.True(e.LabelEn.Length >= 4 && e.LabelFr.Length >= 4);
		Assert.True(e.TipEn.Length >= 40, path + " tip too short");
		Assert.True(e.TipFr.Length >= 40);
		Assert.NotEqual(e.TipEn, e.TipFr);
		Assert.True(e.KwEn.Length >= 2 && e.KwFr.Length >= 2);
		Assert.EndsWith(".", e.TipEn);
		Assert.EndsWith(".", e.TipFr);
		Assert.Equal(FloraSettings.Find(path).Common, e.Common);
		Assert.DoesNotMatch("[A-Za-z]+\\.[A-Z][a-z]+", e.TipEn);
	}

	[Fact]
	public void Labels_are_unique_per_language()
	{
		Assert.Equal(FloraSettingsCatalog.All.Count, FloraSettingsCatalog.All.Select((FloraSettingsCatalog.Entry e) => e.LabelEn).Distinct().Count());
		Assert.Equal(FloraSettingsCatalog.All.Count, FloraSettingsCatalog.All.Select((FloraSettingsCatalog.Entry e) => e.LabelFr).Distinct().Count());
	}

	[Theory]
	[MemberData(nameof(FloraSettingsTests.Paths), MemberType = typeof(FloraSettingsTests))]
	public void Searching_a_settings_own_label_finds_it_first_or_near_first(string path)
	{
		FloraSettingsCatalog.Entry e = FloraSettingsCatalog.Find(path);
		List<FloraSettingsCatalog.Entry> en = FloraSettingsCatalog.Search(e.LabelEn);
		List<FloraSettingsCatalog.Entry> fr = FloraSettingsCatalog.Search(e.LabelFr);
		Assert.Contains(en.Take(3), (FloraSettingsCatalog.Entry x) => x.Path == path);
		Assert.Contains(fr.Take(3), (FloraSettingsCatalog.Entry x) => x.Path == path);
	}

	[Theory]
	[InlineData("mow", "Lawn.MowHeight")]
	[InlineData("tonte", "Lawn.MowHeight")]
	[InlineData("water", "Lawn.Irrigation")]
	[InlineData("arrosage", "Lawn.Irrigation")]
	[InlineData("stripes", "Lawn.StripeStrength")]
	[InlineData("bandes", "Lawn.StripeStrength")]
	[InlineData("season", "Tree.Season")]
	[InlineData("saison", "Tree.Season")]
	[InlineData("hauteur", "Tree.Height")]
	[InlineData("tolerance", "Tree.HeightTolerance")]
	[InlineData("koppen", "Lawn.ClimateZone")]
	[InlineData("latitude", "Tree.Latitude")]
	public void Search_finds_the_expected_setting(string query, string path)
	{
		Assert.Contains(FloraSettingsCatalog.Search(query).Take(3), (FloraSettingsCatalog.Entry e) => e.Path == path);
	}

	[Fact]
	public void Empty_query_lists_everything_and_nonsense_nothing()
	{
		Assert.Equal(33, FloraSettingsCatalog.Search("").Count);
		Assert.Empty(FloraSettingsCatalog.Search("qqqzzzxxx"));
		Assert.Equal(FloraSettingsCatalog.Search("MOW").Select((FloraSettingsCatalog.Entry e) => e.Path), FloraSettingsCatalog.Search("mow").Select((FloraSettingsCatalog.Entry e) => e.Path));
		Assert.Single(FloraSettingsCatalog.Search("mow tonte hauteur").Take(1));
	}

	[Fact]
	public void Multi_word_queries_need_every_word()
	{
		List<FloraSettingsCatalog.Entry> r = FloraSettingsCatalog.Search("stripe width");
		Assert.Contains(r, (FloraSettingsCatalog.Entry e) => e.Path == "Lawn.StripeWidth");
		Assert.DoesNotContain(r, (FloraSettingsCatalog.Entry e) => e.Path == "Tree.Species");
	}
}

[Xunit.Collection("Localization")]
public class FloraMessageTests
{
	public static IEnumerable<object[]> Codes()
	{
		return FloraMessages.Templates.Select((FloraMessages.Template t) => new object[] { t.Code });
	}

	[Fact]
	public void Codes_are_unique_in_the_allocated_range_and_letter_matches_severity()
	{
		Assert.Equal(FloraMessages.Templates.Count, FloraMessages.Templates.Select((FloraMessages.Template t) => t.Code).Distinct().Count());
		foreach (FloraMessages.Template t in FloraMessages.Templates)
		{
			Assert.Matches("^[EWI]\\d{4}$", t.Code);
			int n = int.Parse(t.Code.Substring(1), CultureInfo.InvariantCulture);
			Assert.InRange(n, 1380, 1409);
			char expect = t.Severity == Severity.Block ? 'E' : (t.Severity == Severity.Warn ? 'W' : 'I');
			Assert.Equal(expect, t.Code[0]);
		}
	}

	[Theory]
	[MemberData(nameof(Codes))]
	public void Template_has_french_and_matching_placeholders(string code)
	{
		FloraMessages.Template t = FloraMessages.Find(code);
		Assert.True(t.En.Length > 10 && t.Fr.Length > 10 && t.FixEn.Length > 5 && t.FixFr.Length > 5);
		Assert.NotEqual(t.En, t.Fr);
		Assert.NotEqual(t.FixEn, t.FixFr);
		HashSet<string> en = new HashSet<string>(Regex.Matches(t.En, "\\{\\d+\\}").Cast<Match>().Select((Match m) => m.Value));
		HashSet<string> fr = new HashSet<string>(Regex.Matches(t.Fr, "\\{\\d+\\}").Cast<Match>().Select((Match m) => m.Value));
		Assert.True(en.SetEquals(fr), code + " placeholders differ");
		Assert.DoesNotContain("{", t.FixEn);
		Assert.DoesNotContain("{", t.FixFr);
		Assert.EndsWith(".", t.En);
		Assert.EndsWith(".", t.Fr);
	}

	[Theory]
	[MemberData(nameof(Codes))]
	public void Catalogue_entries_exist_in_both_language_files_with_the_same_text(string code)
	{
		FloraMessages.Template t = FloraMessages.Find(code);
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		Assert.Equal(t.En, en["msg." + code + ".en"]);
		Assert.Equal(t.FixEn, en["msg." + code + ".fixen"]);
		Assert.Equal(t.En, en["msg." + code + ".text"]);
		Assert.Equal(t.FixEn, en["msg." + code + ".fix"]);
		Assert.Equal(t.En, fr["msg." + code + ".en"]);
		Assert.Equal(t.Fr, fr["msg." + code + ".text"]);
		Assert.Equal(t.FixFr, fr["msg." + code + ".fix"]);
	}

	[Fact]
	public void Every_factory_produces_a_message_that_localises_to_french()
	{
		List<Msg> all = new List<Msg>
		{
			FloraMessages.UnknownSpecies("zorg"), FloraMessages.BadHeight(0.2), FloraMessages.BadOutline("it crosses itself"), FloraMessages.BadMix("shares add up to 90"),
			FloraMessages.TooManyInstances(9000, 5000), FloraMessages.NoGround("lawn"), FloraMessages.NotFlora(), FloraMessages.BadClimate("a monthly value is not a number"),
			FloraMessages.BadSetting("Tree.Height", 999, 0.5, 120), FloraMessages.NewerFormat(2), FloraMessages.Unsuitable(SpeciesLibrary.Get("cocos-nucifera"), "Dfb"),
			FloraMessages.HeightUnusual(SpeciesLibrary.Get("quercus-robur"), 90), FloraMessages.TriangleCap(150000, 1.4, 1.0), FloraMessages.CrownOverlap(7),
			FloraMessages.SteepLawn(22.5, 30), FloraMessages.IrrigationUnneeded(), FloraMessages.DryMonths(4), FloraMessages.Dormant(GrassLibrary.Get("cynodon-dactylon"), 5),
			FloraMessages.MowRange(120, 10, 50), FloraMessages.BlocksReused(1000, 85), FloraMessages.SkippedOverlap(12), FloraMessages.LawnBuilt(400, 1200, "5 kg"),
			FloraMessages.TreesUpdated(3), FloraMessages.LawnUpdated("outline"), FloraMessages.NoLatitude(), FloraMessages.TropicsAllYear(SpeciesLibrary.Get("quercus-robur"), -1.3), FloraMessages.TropicsDrySeason(SpeciesLibrary.Get("quercus-robur"), -0.2)
		};
		Assert.Equal(FloraMessages.Templates.Count, all.Select((Msg m) => m.Code).Distinct().Count());
		bool old = Localization.French;
		try
		{
			foreach (Msg m in all)
			{
				Localization.French = false;
				string en = m.ToString();
				Localization.French = true;
				string fr = m.ToString();
				Assert.NotEqual(en, fr);
				FloraMessages.Template t = FloraMessages.Find(m.Code);
				Msg loc = MessageLocalization.Localize(m);
				Assert.NotEqual(m.Text, loc.Text);
				Assert.Equal(t.FixFr, loc.Fix);
				Assert.DoesNotContain("{", loc.Text);
				Assert.Contains(m.Code, fr);
			}
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void Arguments_survive_localisation()
	{
		bool old = Localization.French;
		try
		{
			Localization.French = true;
			string fr = FloraMessages.TooManyInstances(9000, 5000).ToString();
			Assert.Contains("9000", fr);
			Assert.Contains("5000", fr);
			Assert.Contains("arbres", fr);
			Assert.Contains("AVERTISSEMENT", FloraMessages.CrownOverlap(3).ToString());
			Assert.Contains("BLOCAGE", FloraMessages.NotFlora().ToString());
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void Numbers_in_messages_use_the_invariant_culture()
	{
		CultureInfo old = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			Msg m = FloraMessages.SteepLawn(22.5, 30);
			Assert.Contains("22.5", m.Text);
			Assert.DoesNotContain("22,5", m.Text);
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Messages_carry_useful_evidence_where_there_is_some()
	{
		Msg m = FloraMessages.Unsuitable(SpeciesLibrary.Get("cocos-nucifera"), "Dfb");
		Assert.Contains("Af", m.Evidence);
		Assert.Contains("Dfb", m.Text);
		Assert.Contains("Coconut", m.Text);
	}

	[Fact]
	public void Catalogue_entries_in_the_json_files_are_exactly_the_template_keys()
	{
		HashSet<string> expect = new HashSet<string>(FloraMessages.CatalogEntries().Select((KeyValuePair<string, KeyValuePair<string, string>> kv) => kv.Key));
		HashSet<string> actual = new HashSet<string>(Localization.Table("en").Keys.Where((string k) => Regex.IsMatch(k, "^msg\\.[EWI](13[89]\\d|140\\d)\\.")));
		Assert.True(expect.SetEquals(actual));
		Assert.Equal(4 * FloraMessages.Templates.Count, expect.Count);
	}
}
