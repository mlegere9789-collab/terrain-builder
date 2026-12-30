using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

[Xunit.Collection("Localization")]
public class PlantingTests
{
	private static PlantingInput Input(FloraSettings s, List<Vec2> outline = null)
	{
		PlantingInput i = new PlantingInput();
		i.Settings = s;
		i.Outline = outline ?? Shapes.Square(120);
		i.Latitude = 50;
		i.Today = new DateTime(2025, 7, 10);
		i.Seed = 5;
		return i;
	}

	private static FloraSettings Settings(string species, int count, double height = 15)
	{
		FloraSettings s = new FloraSettings();
		s.Set("Tree.Species", species);
		s.Set("Tree.Count", count.ToString());
		s.Set("Tree.Height", FM.Inv(height));
		s.Set("Tree.MinSpacingFactor", "0.5");
		return s;
	}

	[Fact]
	public void Random_pattern_plants_the_asked_number_of_trees_with_height_variation()
	{
		PlantingPlan p = Planting.Plan(Input(Settings("tilia-cordata", 12)));
		Assert.Equal(12, p.Requests.Count);
		Assert.All(p.Requests, (PlantRequest r) => Assert.InRange(r.Height, 15 * 0.85 - 1e-9, 15 * 1.1 + 1e-9));
		Assert.True(p.Requests.Select((PlantRequest r) => r.Height).Distinct().Count() > 6);
		Assert.Equal(12, p.Blocks.Instances.Count);
		Assert.Contains(p.Messages, (Msg m) => m.Code == "I1399");
	}

	[Fact]
	public void Single_tree_gets_exactly_the_requested_height()
	{
		PlantingInput i = Input(Settings("tilia-cordata", 1, 17.25));
		i.Outline.Clear();
		i.Points.Add(new Vec2(10, 20));
		PlantingPlan p = Planting.Plan(i);
		Assert.Single(p.Requests);
		Assert.Equal(17.25, p.Requests[0].Height);
		Assert.Equal(10.0, p.Requests[0].Position.X);
	}

	[Fact]
	public void Point_mode_uses_the_ground_and_skips_points_without_terrain()
	{
		PlantingInput i = Input(Settings("quercus-robur", 1));
		i.Outline.Clear();
		i.Points.AddRange(new Vec2[] { new Vec2(1, 1), new Vec2(50, 1), new Vec2(2, 2) });
		i.Ground = (double x, double y) => x > 40 ? double.NaN : 7.5 + x;
		PlantingPlan p = Planting.Plan(i);
		Assert.Equal(2, p.Requests.Count);
		Assert.Equal(1, p.Skipped);
		Assert.Equal(8.5, p.Requests[0].Position.Z);
		i.Points.Clear();
		i.Points.Add(new Vec2(60, 60));
		Assert.Equal("E1385", Assert.Throws<TerraException>(() => Planting.Plan(i)).Msg.Code);
	}

	[Fact]
	public void Row_pattern_follows_the_line_at_the_spacing()
	{
		FloraSettings s = Settings("acer-platanoides", 1);
		s.Set("Tree.Pattern", "row");
		s.Set("Tree.Spacing", "10");
		PlantingInput i = Input(s, new List<Vec2> { new Vec2(0, 0), new Vec2(100, 0) });
		PlantingPlan p = Planting.Plan(i);
		Assert.Equal(11, p.Requests.Count);
		Assert.All(p.Requests, (PlantRequest r) => Assert.Equal(0.0, r.Position.Y, 9));
	}

	[Fact]
	public void Grid_pattern_fills_the_square()
	{
		FloraSettings s = Settings("malus-domestica", 1, 6);
		s.Set("Tree.Pattern", "grid");
		s.Set("Tree.Spacing", "20");
		PlantingPlan p = Planting.Plan(Input(s, Shapes.Square(100)));
		Assert.Equal(25, p.Requests.Count);
		Assert.All(p.Requests, (PlantRequest r) => Assert.Equal(6.0, r.Height));
	}

	[Fact]
	public void Holes_are_kept_free()
	{
		FloraSettings s = Settings("quercus-robur", 30, 10);
		PlantingInput i = Input(s);
		i.Holes.Add(Shapes.Square(60, 30, 30));
		PlantingPlan p = Planting.Plan(i);
		Assert.All(p.Requests, (PlantRequest r) => Assert.False(Poly.Contains(i.Holes[0], new Vec2(r.Position.X, r.Position.Y))));
	}

	[Fact]
	public void Unsuitable_climate_warns_only_when_checking_is_on()
	{
		FloraSettings s = Settings("cocos-nucifera", 3, 12);
		PlantingInput i = Input(s);
		i.Latitude = 52;
		Assert.DoesNotContain(Planting.Plan(i).Messages, (Msg m) => m.Code == "W1390");   // a latitude alone gives no climate (fix round Q): the check stays silent
		i.Longitude = 5.12;   // Utrecht: the world map says Cfb
		Assert.Contains(Planting.Plan(i).Messages, (Msg m) => m.Code == "W1390");
		s.Set("Tree.ClimateCheck", "false");
		Assert.DoesNotContain(Planting.Plan(i).Messages, (Msg m) => m.Code == "W1390");
		FloraSettings ok = Settings("quercus-robur", 3, 12);
		Assert.DoesNotContain(Planting.Plan(Input(ok)).Messages, (Msg m) => m.Code == "W1390");
	}

	[Fact]
	public void An_explicit_zone_overrides_the_latitude_guess()
	{
		FloraSettings s = Settings("cocos-nucifera", 3, 12);
		s.Set("Lawn.ClimateZone", "Af");
		PlantingInput i = Input(s);
		i.Latitude = 52;
		Assert.DoesNotContain(Planting.Plan(i).Messages, (Msg m) => m.Code == "W1390");
	}

	[Fact]
	public void Unusual_height_warns()
	{
		PlantingPlan p = Planting.Plan(Input(Settings("quercus-robur", 2, 95)));
		Assert.Contains(p.Messages, (Msg m) => m.Code == "W1391");
		Assert.DoesNotContain(Planting.Plan(Input(Settings("quercus-robur", 2, 22))).Messages, (Msg m) => m.Code == "W1391");
	}

	[Fact]
	public void Crowded_trees_warn()
	{
		FloraSettings s = Settings("quercus-robur", 20, 25);
		s.Set("Tree.MinSpacingFactor", "0");
		PlantingInput i = Input(s, Shapes.Square(25));
		Assert.Contains(Planting.Plan(i).Messages, (Msg m) => m.Code == "W1393");
	}

	[Fact]
	public void Trees_that_do_not_fit_are_reported()
	{
		FloraSettings s = Settings("quercus-robur", 200, 25);
		s.Set("Tree.MinSpacingFactor", "1");
		PlantingPlan p = Planting.Plan(Input(s, Shapes.Square(60)));
		Assert.True(p.Skipped > 100);
		Assert.Contains(p.Messages, (Msg m) => m.Code == "I1400");
	}

	[Fact]
	public void Too_many_trees_are_refused()
	{
		FloraSettings s = Settings("betula-pendula", 100, 6);
		s.Set("Tree.MaxInstances", "10");
		s.Set("Tree.MinSpacingFactor", "0");
		Assert.Equal("E1384", Assert.Throws<TerraException>(() => Planting.Plan(Input(s, Shapes.Square(400)))).Msg.Code);
	}

	[Fact]
	public void Missing_ground_everywhere_is_an_error()
	{
		PlantingInput i = Input(Settings("quercus-robur", 5));
		i.Ground = (double x, double y) => double.NaN;
		Assert.Equal("E1385", Assert.Throws<TerraException>(() => Planting.Plan(i)).Msg.Code);
	}

	[Fact]
	public void Same_input_gives_the_same_plan_and_seed_changes_it()
	{
		PlantingPlan a = Planting.Plan(Input(Settings("tilia-cordata", 10)));
		PlantingPlan b = Planting.Plan(Input(Settings("tilia-cordata", 10)));
		PlantingInput c = Input(Settings("tilia-cordata", 10));
		c.Seed = 6;
		PlantingPlan d = Planting.Plan(c);
		Assert.Equal(a.Blocks.Instances.Select((InstancePlan x) => x.BlockName), b.Blocks.Instances.Select((InstancePlan x) => x.BlockName));
		Assert.NotEqual(a.Requests.Select((PlantRequest x) => x.Position.X), d.Requests.Select((PlantRequest x) => x.Position.X));
	}

	[Fact]
	public void Block_settings_follow_the_settings_and_the_place()
	{
		FloraSettings s = Settings("tilia-cordata", 3);
		s.Set("Tree.Season", "winter");
		s.Set("Tree.Detail", "low");
		PlantingInput i = Input(s);
		i.Latitude = -34;
		PlantingPlan p = Planting.Plan(i);
		Assert.Equal(TreeLod.Low, p.BlockSettings.Lod);
		Assert.Equal(Season.Winter, Seasons.Of(p.BlockSettings.Date, -34));
		Assert.Equal(5UL, p.BlockSettings.BaseSeed);
	}

	[Fact]
	public void Invalid_outline_is_reported()
	{
		PlantingInput i = Input(Settings("quercus-robur", 3), new List<Vec2> { new Vec2(0, 0), new Vec2(5, 5), new Vec2(5, 0), new Vec2(0, 5) });
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => Planting.Plan(i)).Msg.Code);
	}

	[Fact]
	public void A_thousand_tree_grove_plans_and_generates_quickly_with_few_blocks()
	{
		FloraSettings s = Settings("quercus-robur", 1000, 18);
		s.Set("Tree.MinSpacingFactor", "0.1");
		s.Set("Tree.Detail", "proxy");
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		PlantingPlan p = Planting.Plan(Input(s, Shapes.Square(1500)));
		Assert.True(p.Requests.Count >= 900);
		int tris = 0;
		foreach (BlockDef d in p.Blocks.Blocks)
		{
			tris += TreeGenerator.Generate(d.Spec).Triangles;
		}
		Assert.True(p.Blocks.Blocks.Count <= 40, "blocks " + p.Blocks.Blocks.Count);
		Assert.True(tris < 40 * 1300);
		Assert.True(sw.Elapsed.TotalSeconds < 20, "took " + sw.Elapsed);
	}
}

[Xunit.Collection("Localization")]
public class FloraEditApplyTests
{
	private static FloraRecord Tree()
	{
		FloraRecord r = new FloraRecord();
		r.Kind = FloraKind.Tree;
		r.Species = "tilia-cordata";
		r.Height = 14;
		r.Seed = 9;
		r.Season = "auto";
		r.Detail = "medium";
		r.Variants = 4;
		r.HeightTolerance = 5;
		r.X = 3;
		r.Y = 4;
		r.Z = 5;
		r.Variant = 2;
		return r;
	}

	[Fact]
	public void Only_changed_settings_reach_the_record()
	{
		FloraRecord old = Tree();
		FloraSettings before = FloraEdit.ToSettings(old);
		FloraSettings after = FloraEdit.ToSettings(old);
		after.Set("Tree.Height", "18");
		after.Set("Tree.Season", "autumn");
		FloraRecord nw = FloraEdit.Apply(old, before, after);
		Assert.Equal(18.0, nw.Height);
		Assert.Equal("autumn", nw.Season);
		Assert.Equal("tilia-cordata", nw.Species);
		Assert.Equal("medium", nw.Detail);
		Assert.Equal(14.0, old.Height);
	}

	[Fact]
	public void Settings_round_trip_through_the_record()
	{
		FloraRecord old = Tree();
		FloraSettings s = FloraEdit.ToSettings(old);
		Assert.Equal("tilia-cordata", s.Get("Tree.Species"));
		Assert.Equal(14.0, s.Num("Tree.Height"));
		Assert.Equal("medium", s.Get("Tree.Detail"));
		FloraRecord same = FloraEdit.Apply(old, s, FloraEdit.ToSettings(old));
		Assert.Equal(old.ToJson(), same.ToJson());
	}

	[Fact]
	public void Several_objects_share_one_edit()
	{
		FloraRecord a = Tree();
		FloraRecord b = Tree();
		b.Height = 9;
		b.Species = "quercus-robur";
		FloraSettings before = FloraEdit.ToSettings(a);
		FloraSettings after = FloraEdit.ToSettings(a);
		after.Set("Tree.Detail", "high");
		FloraRecord a2 = FloraEdit.Apply(a, before, after);
		FloraRecord b2 = FloraEdit.Apply(b, before, after);
		Assert.Equal("high", a2.Detail);
		Assert.Equal("high", b2.Detail);
		Assert.Equal(9.0, b2.Height);
		Assert.Equal("quercus-robur", b2.Species);
	}

	[Fact]
	public void Lawn_edits_map_every_field()
	{
		FloraRecord old = new FloraRecord { Kind = FloraKind.Lawn, Outer = Shapes.Square(10), Mix = "lolium-perenne:100", MaxEdge = 1 };
		FloraSettings before = FloraEdit.ToSettings(old);
		FloraSettings after = FloraEdit.ToSettings(old);
		after.Set("Lawn.Mix", "poa-pratensis:50;festuca-rubra:50");
		after.Set("Lawn.MowHeight", "55");
		after.Set("Lawn.Irrigation", "drip");
		after.Set("Lawn.IrrigationTarget", "0.6");
		after.Set("Lawn.StripeStrength", "0.9");
		after.Set("Lawn.StripeAngle", "30");
		after.Set("Lawn.StripeWidth", "0.4");
		after.Set("Lawn.Detail", "fine");
		after.Set("Lawn.ClimateZone", "Cfb");
		FloraRecord nw = FloraEdit.Apply(old, before, after);
		Assert.Equal("poa-pratensis:50;festuca-rubra:50", nw.Mix);
		Assert.Equal(55.0, nw.MowHeight);
		Assert.Equal("drip", nw.Irrigation);
		Assert.Equal(0.6, nw.IrrigationTarget);
		Assert.Equal(0.9, nw.StripeStrength);
		Assert.Equal(30.0, nw.StripeAngle);
		Assert.Equal(0.4, nw.StripeWidth);
		Assert.Equal(0.4, nw.MaxEdge);
		Assert.Equal("Cfb", nw.Zone);
		Assert.Equal(EditEffect.Rebuild, FloraEdit.Classify(old, nw));
	}

	[Fact]
	public void Choosing_a_season_clears_an_old_explicit_date()
	{
		FloraRecord old = Tree();
		old.Date = "2025-04-01";
		FloraSettings before = FloraEdit.ToSettings(old);
		FloraSettings after = FloraEdit.ToSettings(old);
		after.Set("Tree.Season", "winter");
		FloraRecord nw = FloraEdit.Apply(old, before, after);
		Assert.Equal("winter", nw.Season);
		Assert.Equal("", nw.Date);
	}

	[Fact]
	public void Request_and_block_settings_reproduce_the_stored_tree_exactly()
	{
		FloraRecord rec = Tree();
		rec.Date = "2025-07-01";
		rec.Latitude = 48;
		BlockSettings bs = FloraEdit.ToBlockSettings(rec, 40, new DateTime(2025, 1, 1));
		BlockPlan plan = BlockPlanner.Plan(new PlantRequest[] { FloraEdit.ToRequest(rec) }, bs);
		Assert.Equal(2, plan.Instances[0].Variant);
		Assert.Equal(4, bs.Variants);
		Assert.Equal(9UL, bs.BaseSeed);
		Assert.Equal(new DateTime(2025, 7, 1), bs.Date);
		Assert.Equal(14.0, plan.Instances[0].Source.Height);
		Assert.Equal(plan.Blocks[0].NominalHeight * plan.Instances[0].Scale, 14.0, 9);
	}

	[Fact]
	public void Variant_is_part_of_the_record_and_older_records_without_it_still_load()
	{
		FloraRecord r = Tree();
		FloraRecord back = FloraRecord.FromJson(r.ToJson());
		Assert.Equal(2, back.Variant);
		string old = r.ToJson().Replace(",\"variant\":2", "");
		Assert.DoesNotContain("\"variant\":", old);
		Assert.Equal(-1, FloraRecord.FromJson(old).Variant);
		FloraRecord other = Tree();
		other.Variant = 3;
		Assert.Equal(EditEffect.Block, FloraEdit.Classify(r, other));
	}

	[Fact]
	public void Fixed_variant_overrides_the_position_hash()
	{
		PlantRequest a = new PlantRequest { SpeciesId = "quercus-robur", Height = 10, Position = new Vec3(1, 2, 3), Variant = 3 };
		PlantRequest b = new PlantRequest { SpeciesId = "quercus-robur", Height = 10, Position = new Vec3(99, 5, 3), Variant = 3 };
		BlockPlan p = BlockPlanner.Plan(new PlantRequest[] { a, b }, new BlockSettings { Latitude = 47 });
		Assert.Single(p.Blocks);
		Assert.All(p.Instances, (InstancePlan i) => Assert.Equal(3, i.Variant));
		PlantRequest c = new PlantRequest { SpeciesId = "quercus-robur", Height = 10, Position = new Vec3(1, 2, 3), Variant = 11 };
		Assert.Equal(11 % 4, BlockPlanner.Plan(new PlantRequest[] { c }, new BlockSettings { Latitude = 47 }).Instances[0].Variant);
	}
}

[Xunit.Collection("Localization")]
public class FloraFormTests
{
	[Fact]
	public void Tree_form_shows_the_beginner_settings_first()
	{
		List<FormRow> common = FloraForm.Rows(FloraMode.Tree, false, true);
		Assert.Equal(new string[] { "Tree.Species", "Tree.Height", "Tree.Season", "Tree.Detail", "Tree.Count" }, common.Select((FormRow r) => r.Option.Path).ToArray());
		Assert.Equal(ControlKind.SpeciesPicker, common[0].Control);
		Assert.Equal(ControlKind.Slider, common[1].Control);
		Assert.Equal(ControlKind.Dropdown, common[2].Control);
		Assert.Equal(ControlKind.Stepper, common[4].Control);
	}

	[Fact]
	public void Lawn_form_has_mixture_mowing_watering_and_stripes_and_the_season()
	{
		List<string> common = FloraForm.Rows(FloraMode.Lawn, true, true).Select((FormRow r) => r.Option.Path).ToList();
		foreach (string p in new string[] { "Lawn.Mix", "Lawn.MowHeight", "Lawn.Irrigation", "Lawn.StripeStrength", "Lawn.Detail", "Tree.Season" })
		{
			Assert.Contains(p, common);
		}
		Assert.DoesNotContain("Tree.Species", common);
		Assert.Equal(ControlKind.MixEditor, FloraForm.Rows(FloraMode.Lawn, false, true).First((FormRow r) => r.Option.Path == "Lawn.Mix").Control);
	}

	[Fact]
	public void Every_option_appears_in_exactly_one_place_for_some_mode()
	{
		HashSet<string> all = new HashSet<string>(StringComparer.Ordinal);
		foreach (FloraMode m in new FloraMode[] { FloraMode.Tree, FloraMode.Lawn })
		{
			foreach (bool commonOnly in new bool[] { true, false })
			{
				foreach (FormRow r in FloraForm.Rows(m, false, commonOnly))
				{
					Assert.Equal(commonOnly, r.Option.Common);
					all.Add(r.Option.Path);
				}
			}
		}
		Assert.Equal(FloraSettings.Options.Count, all.Count);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Rows_have_labels_tips_and_valid_numeric_ranges_in_both_languages(bool french)
	{
		foreach (FloraMode m in new FloraMode[] { FloraMode.Tree, FloraMode.Lawn })
		{
			foreach (FormRow r in FloraForm.Rows(m, french, true).Concat(FloraForm.Rows(m, french, false)))
			{
				Assert.True(r.Label.Length > 3 && r.Tip.Length > 20);
				if (r.Control == ControlKind.Slider || r.Control == ControlKind.Stepper)
				{
					Assert.True(r.Max > r.Min);
					Assert.True(r.Step > 0 && r.Step <= (r.Max - r.Min));
					Assert.InRange(r.Decimals, 0, 3);
					if (r.Control == ControlKind.Slider)
					{
						Assert.InRange((r.Max - r.Min) / r.Step, 1, 100000);
					}
				}
				if (r.Control == ControlKind.Dropdown)
				{
					Assert.True(r.Items.Count >= 2);
					Assert.Equal(r.Option.Choices.Length, r.Items.Count);
					foreach (KeyValuePair<string, string> kv in r.Items)
					{
						Assert.False(kv.Value.StartsWith("flora.choice"), "missing label for " + kv.Key + " of " + r.Option.Path);
						Assert.True(kv.Value.Length >= 3);
					}
					Assert.Equal(r.Items.Count, r.Items.Select((KeyValuePair<string, string> kv) => kv.Value).Distinct().Count());
				}
			}
		}
	}

	[Fact]
	public void Choice_labels_differ_between_languages()
	{
		FormRow en = FloraForm.Row(FloraSettings.Find("Tree.Season"), false);
		FormRow fr = FloraForm.Row(FloraSettings.Find("Tree.Season"), true);
		Assert.Equal("Spring", en.Items.First((KeyValuePair<string, string> kv) => kv.Key == "spring").Value);
		Assert.Equal("Printemps", fr.Items.First((KeyValuePair<string, string> kv) => kv.Key == "spring").Value);
	}

	[Fact]
	public void More_settings_are_searchable_and_the_search_filters_only_uncommon_rows()
	{
		List<FormRow> hits = FloraForm.Rows(FloraMode.Lawn, false, false, "stripe");
		Assert.Contains(hits, (FormRow r) => r.Option.Path == "Lawn.StripeAngle");
		Assert.DoesNotContain(hits, (FormRow r) => r.Option.Common);
		Assert.Empty(FloraForm.Rows(FloraMode.Tree, false, false, "qqqzzz"));
		Assert.True(FloraForm.Rows(FloraMode.Tree, false, false, "").Count >= 10);
		Assert.Contains(FloraForm.Rows(FloraMode.Tree, true, false, "tolérance"), (FormRow r) => r.Option.Path == "Tree.HeightTolerance");
	}

	[Fact]
	public void Species_picker_lists_suited_trees_first_for_a_zone_and_filters_by_query()
	{
		List<KeyValuePair<TreeSpecies, string>> list = FloraForm.SpeciesItems("", "Af", false);
		Assert.Equal(SpeciesLibrary.All.Count, list.Count);
		Assert.Equal(Suitability.Native, SpeciesAdvisor.Rate(list[0].Key, "Af"));
		Assert.Equal(Suitability.None, SpeciesAdvisor.Rate(list[list.Count - 1].Key, "Af"));
		List<KeyValuePair<TreeSpecies, string>> oak = FloraForm.SpeciesItems("oak", "Cfb", false);
		Assert.All(oak, (KeyValuePair<TreeSpecies, string> kv) => Assert.Contains("\u2014", kv.Value));
		Assert.Contains(oak, (KeyValuePair<TreeSpecies, string> kv) => kv.Key.Id == "quercus-robur");
		Assert.Contains("Chêne", FloraForm.SpeciesItems("quercus robur", "Cfb", true)[0].Value);
	}

	[Fact]
	public void Step_sizes_suit_the_range()
	{
		Assert.Equal(0.05, FloraForm.StepFor(FloraSettings.Find("Lawn.StripeStrength")));
		Assert.Equal(1, FloraForm.StepFor(FloraSettings.Find("Tree.Count")));
		Assert.Equal(0.5, FloraForm.StepFor(FloraSettings.Find("Tree.Height")));
		Assert.Equal(0.1, FloraForm.StepFor(FloraSettings.Find("Lawn.StripeWidth")));
	}
}

[Xunit.Collection("Localization")]
public class FloraSupportTests
{
	[Theory]
	[InlineData("Meters", 1.0)]
	[InlineData("Millimeters", 0.001)]
	[InlineData("Centimeters", 0.01)]
	[InlineData("Kilometers", 1000.0)]
	[InlineData("Inches", 0.0254)]
	[InlineData("Feet", 0.3048)]
	[InlineData("Yards", 0.9144)]
	[InlineData("Miles", 1609.344)]
	[InlineData("UsSurveyFeet", 0.3048006096012192)]
	public void Unit_factors(string name, double metres)
	{
		Assert.Equal(metres, FloraUnits.MetresPerUnit(name), 12);
		Assert.True(FloraUnits.Known(name));
	}

	[Fact]
	public void No_unit_system_has_no_length()
	{
		Assert.Throws<ArgumentException>(() => FloraUnits.MetresPerUnit("None"));
		Assert.Throws<ArgumentException>(() => FloraUnits.MetresPerUnit(null));
		Assert.False(FloraUnits.Known("None"));
		Assert.False(FloraUnits.Known("Furlongs"));
	}

	[Fact]
	public void Every_unit_name_of_rhino_with_a_length_is_in_the_table()
	{
		// the names of Rhino's UnitSystem enum (RhinoCommon 8) except None and Unset
		string[] rhino = { "Angstroms", "Nanometers", "Microns", "Millimeters", "Centimeters", "Decimeters", "Meters", "Dekameters", "Hectometers", "Kilometers", "Megameters", "Gigameters", "Microinches", "Mils", "Inches", "Feet", "Yards", "Miles", "PrinterPoints", "PrinterPicas", "NauticalMiles", "AstronomicalUnits", "LightYears", "Parsecs", "UsSurveyFeet", "UsSurveyInches", "UsSurveyYards", "UsSurveyMiles" };
		foreach (string n in rhino)
		{
			Assert.True(FloraUnits.Known(n), n);
		}
	}

	[Fact]
	public void Latitude_resolution_order()
	{
		Assert.Equal(-33.0, FloraSite.Latitude(-33, 10, 20, 30));
		Assert.Equal(10.0, FloraSite.Latitude(double.NaN, 10, 20, 30));
		Assert.Equal(20.0, FloraSite.Latitude(double.NaN, double.NaN, 20, 30));
		Assert.True(double.IsNaN(FloraSite.Latitude(double.NaN, double.NaN, 0, 0)));
		Assert.Equal(0.0, FloraSite.Latitude(0.0, 10, 20, 30));
		Assert.Equal(10.0, FloraSite.Latitude(120, 10, 20, 30));
		Assert.True(double.IsNaN(FloraSite.Latitude(double.NaN, 95, 100, 30)));
		Assert.Equal(5.0, FloraSite.Latitude(double.NaN, double.NaN, 5, 0));
	}

	[Fact]
	public void Zone_resolution()
	{
		Assert.Equal("Aw", FloraSite.Zone("Aw", 50));
		Assert.Equal("Cfb", FloraSite.Zone("", 52.09, 5.12));          // Utrecht: the class of the place from the world map
		Assert.Equal("Csb", FloraSite.Zone("Nonsense", -33.05, -71.62)); // Valparaiso
		Assert.Equal("", FloraSite.Zone("", 50));                       // no longitude: unknown, never guessed from the latitude
		Assert.Equal("", FloraSite.Zone("Nonsense", 50));
		Assert.Equal("", FloraSite.Zone("", double.NaN));
		Assert.True(FloraSite.ZoneWasGuessed(""));
		Assert.False(FloraSite.ZoneWasGuessed("Cfb"));
	}

	[Theory]
	[InlineData(1366, 768, 1.5)]
	[InlineData(1366, 768, 1.25)]
	[InlineData(1366, 768, 1.0)]
	[InlineData(1920, 1080, 1.5)]
	[InlineData(1920, 1080, 1.0)]
	[InlineData(2560, 1440, 1.5)]
	[InlineData(3840, 2160, 2.0)]
	[InlineData(1280, 720, 1.5)]
	public void Dialog_always_fits_the_screen(double w, double h, double scale)
	{
		WindowPlacement.Rect r = FloraDialogLayout.Compute(w, h, scale);
		double sw = w / scale;
		double sh = h / scale;
		Assert.True(r.Width <= sw * 0.9 + 1, "width " + r.Width + " of " + sw);
		Assert.True(r.Height <= sh * 0.9 + 1, "height " + r.Height + " of " + sh);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= sw + 1 && r.Y + r.Height <= sh + 1);
	}

	[Fact]
	public void Dialog_is_comfortably_large_on_a_big_screen()
	{
		WindowPlacement.Rect r = FloraDialogLayout.Compute(2560, 1440, 1.0);
		Assert.Equal(FloraDialogLayout.DefaultWidth, r.Width);
		Assert.Equal(FloraDialogLayout.DefaultHeight, r.Height);
	}

	[Fact]
	public void Plan_rows_have_twelve_months_and_translated_headers()
	{
		LawnPlan plan = LawnCare.Plan(LawnMix.Single("lolium-perenne"), ClimatePresets.ForZone("Cfb", 50), new CareSettings());
		List<string[]> rows = FloraText.PlanRows(plan);
		Assert.Equal(12, rows.Count);
		Assert.All(rows, (string[] r) => Assert.Equal(6, r.Length));
		bool old = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Equal("January", rows[0][0]);
			Assert.Equal("Month", FloraText.PlanHeader()[0]);
			Localization.French = true;
			Assert.Equal("janvier", FloraText.PlanRows(plan)[0][0]);
			Assert.Equal("Mois", FloraText.PlanHeader()[0]);
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void Texts_are_formatted_with_the_invariant_culture()
	{
		System.Globalization.CultureInfo old = System.Globalization.CultureInfo.CurrentCulture;
		bool oldFr = Localization.French;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			Localization.French = false;
			Assert.Contains("12.5", FloraText.F("flora.zone.label", 12.5));
			TreeSpecies s = SpeciesLibrary.Get("quercus-robur");
			Assert.Contains("25", FloraText.SpeciesInfo(s));
			Assert.Equal("kg", FloraText.SeedText(new LawnResultSeed(new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>("lolium-perenne", 1.5) })).Split(' ').Last());
			Assert.Contains("1.5", FloraText.SeedText(new LawnResultSeed(new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>("lolium-perenne", 1.5) })));
		}
		finally
		{
			System.Globalization.CultureInfo.CurrentCulture = old;
			Localization.French = oldFr;
		}
	}

	[Fact]
	public void Suitability_text_follows_the_rating()
	{
		bool old = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Equal("Suits the climate here", FloraText.Suitability(SpeciesLibrary.Get("quercus-robur"), "Cfb"));
			Assert.Equal("Not suited to this climate", FloraText.Suitability(SpeciesLibrary.Get("cocos-nucifera"), "Dfb"));
			Assert.Equal("Similar climates only", FloraText.Suitability(SpeciesLibrary.Get("quercus-robur"), "Csa"));
			Localization.French = true;
			Assert.Equal("Convient au climat d'ici", FloraText.Suitability(SpeciesLibrary.Get("quercus-robur"), "Cfb"));
		}
		finally
		{
			Localization.French = old;
		}
	}
}
