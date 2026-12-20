using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class SpeciesTableTests
{
	[Fact]
	public void Table_has_at_least_the_target_number_of_species()
	{
		Assert.True(PlantLibrary.Count >= 2832, "species: " + PlantLibrary.Count);
	}

	[Fact]
	public void Ids_are_unique_slugs_of_the_latin_name()
	{
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			Assert.True(seen.Add(s.Id), "duplicate " + s.Id);
			Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", s.Id);
			string slug = s.Latin.Replace("\u00d7", " x ").ToLowerInvariant();
			slug = System.Text.RegularExpressions.Regex.Replace(slug, "[^a-z0-9]+", "-").Trim('-');
			Assert.Equal(slug, s.Id);
		}
	}

	[Fact]
	public void Latin_names_start_with_their_genus_and_every_row_has_family_and_english_name()
	{
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			Assert.StartsWith(s.Genus + " ", s.Latin);
			Assert.Matches("^[A-Z][a-z]+$", s.Genus);
			Assert.True(s.Family.Length > 3 && s.Family.EndsWith("aceae") || s.Family == "Compositae" || s.Family == "Cruciferae" || s.Family == "Palmae" || s.Family == "Leguminosae" || s.Family == "Gramineae" || s.Family.Length > 3, s.Id + " family " + s.Family);
			Assert.True(s.NameEn.Length >= 3, s.Id);
			Assert.DoesNotContain("|", s.NameEn + s.NameFr);
		}
	}

	[Fact]
	public void Every_class_field_is_inside_its_range()
	{
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			Assert.InRange(s.HeightClass, 1, 8);
			Assert.InRange(s.ZoneMin, 1, 13);
			Assert.InRange(s.ZoneMax, 1, 13);
			Assert.True(s.ZoneMin <= s.ZoneMax, s.Id);
			Assert.InRange(s.Pollinator, 0, 3);
			Assert.InRange(s.Habitat, 0, 3);
			Assert.True(Enum.IsDefined(typeof(PlantForm), s.Form), s.Id);
			Assert.NotEqual(SunNeed.None, s.Sun);
			Assert.NotEmpty(s.Koppen);
			Assert.NotEmpty(s.Native);
			foreach (string z in s.Koppen)
			{
				Assert.True(Koppen.IsValid(z), s.Id + " " + z);
			}
			foreach (string r in s.Native.Concat(s.Invasive))
			{
				Assert.True(PlantRegions.IsKnown(r), s.Id + " region " + r);
			}
		}
	}

	[Fact]
	public void Bloom_tokens_and_flower_colours_are_known_and_a_blooming_plant_has_a_colour_or_is_inconspicuous()
	{
		string[] tokens = { "sp", "su", "au", "wi", "yr", "wet", "dry" };
		string[] colours = { "", "white", "yellow", "orange", "red", "pink", "purple", "blue", "green", "brown", "mixed" };
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			foreach (string b in s.Bloom)
			{
				Assert.Contains(b, tokens);
			}
			Assert.Contains(s.FlowerColour, colours);
		}
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Bloom.Count > 0) > 1500);
	}

	[Fact]
	public void Invasive_regions_are_never_native_regions_of_the_same_plant()
	{
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			foreach (string r in s.Invasive)
			{
				Assert.False(s.Native.Contains(r), s.Id + " " + r);
			}
		}
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Invasive.Count > 0) >= 100);
	}

	[Fact]
	public void Hardiness_and_climate_classes_agree_with_each_other()
	{
		foreach (PlantSpecies s in PlantLibrary.All)
		{
			bool onlyTropical = s.Koppen.All((string z) => z.StartsWith("A", StringComparison.Ordinal));
			bool cold = s.Koppen.Any((string z) => z.StartsWith("D", StringComparison.Ordinal) || z.StartsWith("E", StringComparison.Ordinal));
			if (onlyTropical)
			{
				Assert.True(s.ZoneMin >= 9 || s.IsAnnualLike || s.Crop != null, s.Id + " tropical only but zone " + s.ZoneMin);
			}
			if (cold && !s.IsAnnualLike)
			{
				Assert.True(s.ZoneMin <= 7, s.Id + " is listed for cold climates but needs zone " + s.ZoneMin);
			}
		}
	}

	[Fact]
	public void Annual_and_biennial_plants_can_be_grown_as_annuals_in_any_zone()
	{
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x) => x.Form == PlantForm.Annual))
		{
			Assert.True(s.ZoneMin == 1 || s.ZoneMax >= 9, s.Id);
		}
	}

	[Fact]
	public void Every_plant_form_is_present_and_the_table_covers_all_five_climate_families()
	{
		foreach (PlantForm f in Enum.GetValues(typeof(PlantForm)))
		{
			Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Form == f) >= 20, f + " is thin");
		}
		foreach (string g in new[] { "A", "B", "C", "D" })
		{
			Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Koppen.Any((string z) => z.StartsWith(g, StringComparison.Ordinal))) >= 100, g);
		}
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Koppen.Any((string z) => z.StartsWith("E", StringComparison.Ordinal))) >= 10, "polar");
	}

	[Fact]
	public void Every_biogeographic_region_has_native_plants_and_every_class_is_used()
	{
		foreach (PlantRegions.Region r in PlantRegions.All.Where((PlantRegions.Region x) => x.Code != "COS"))
		{
			Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Native.Contains(r.Code)) >= 15, r.Code);
		}
		foreach (string z in Koppen.Known)
		{
			Assert.True(PlantLibrary.All.Any((PlantSpecies s) => s.Koppen.Contains(z)), z);
		}
	}

	[Fact]
	public void Confidence_is_present_on_every_row_and_all_three_levels_are_used()
	{
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Confidence == Confidence.High) > 250);
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Confidence == Confidence.Medium) > 300);
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Confidence == Confidence.Low) > 40);
		Assert.True(PlantLibrary.All.Count((PlantSpecies s) => s.Confidence == Confidence.High) < PlantLibrary.Count / 3, "too many rows claim high confidence");
		string raw = PRepo.Read("src", "Terra.Plants", "Terra.Plants.species.psv");
		foreach (string line in raw.Split('\n').Where((string l) => l.Length > 0 && l[0] != '#'))
		{
			string[] c = line.Split('|');
			Assert.Equal(PlantLibrary.Columns, c.Length);
			Assert.Contains(c[PlantLibrary.Columns - 1], new[] { "H", "M", "L" });
		}
	}

	[Fact]
	public void Crop_fields_parse_and_describe_edible_plants()
	{
		List<PlantSpecies> crops = PlantLibrary.All.Where((PlantSpecies s) => s.Crop != null).ToList();
		Assert.True(crops.Count >= 250, "crops: " + crops.Count);
		foreach (PlantSpecies s in crops)
		{
			Assert.NotEqual(CropKind.None, s.Crop.Kind);
			Assert.InRange(s.Crop.DaysClass, 0, 4);
			Assert.True(s.Crop.DaysMin <= s.Crop.DaysTypical && s.Crop.DaysTypical <= s.Crop.DaysMax, s.Id);
			Assert.Equal(s.Crop.ToText(), CropInfo.Parse(s.Crop.ToText()).ToText());
		}
		foreach (CropKind k in new[] { CropKind.Vegetable, CropKind.Herb, CropKind.Fruit, CropKind.Nut, CropKind.Grain, CropKind.Pulse })
		{
			Assert.True(crops.Any((PlantSpecies s) => s.Crop.Kind == k), k.ToString());
		}
		Assert.Throws<FormatException>(() => CropInfo.Parse("veg:cool"));
	}

	[Fact]
	public void Every_Flora_tree_has_exactly_one_plant_row_and_the_link_is_symmetrical()
	{
		foreach (TreeSpecies t in SpeciesLibrary.All)
		{
			PlantSpecies p = PlantLibrary.ForFlora(t.Id);
			Assert.NotNull(p);
			Assert.Equal(t.Id, p.FloraId);
			Assert.True(p.IsTreeLike, t.Id);
			string genus = t.Latin.Split(' ')[0];
			Assert.Equal(genus, p.Genus);
		}
		Assert.Equal(SpeciesLibrary.All.Count, PlantLibrary.All.Count((PlantSpecies s) => s.FloraId.Length > 0));
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x) => x.FloraId.Length > 0))
		{
			Assert.NotNull(SpeciesLibrary.Find(s.FloraId));
		}
	}

	[Fact]
	public void Heights_of_Flora_trees_follow_Flora_and_other_rows_follow_their_class()
	{
		PlantSpecies oak = PlantLibrary.Get("quercus-robur");
		Assert.Equal(SpeciesLibrary.Get("quercus-robur").HeightTypical, PlantTraits.HeightTypical(oak));
		PlantSpecies lilac = PlantLibrary.Get("syringa-vulgaris");
		double lo;
		double hi;
		PlantTraits.HeightRange(lilac, out lo, out hi);
		Assert.Equal(1.5, lo);
		Assert.Equal(4, hi);
		double t = PlantTraits.HeightTypical(lilac);
		Assert.InRange(t, lo, hi);
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x) => x.FloraId.Length == 0))
		{
			PlantTraits.HeightRange(s, out lo, out hi);
			Assert.InRange(PlantTraits.HeightTypical(s), lo, hi);
			Assert.True(PlantTraits.SpreadTypical(s) > 0);
			Assert.True(PlantTraits.Spacing(s, 0.8) >= 0.08);
		}
	}

	[Fact]
	public void Spacing_scales_with_density_and_height_class()
	{
		PlantSpecies p = PlantLibrary.Get("lavandula-angustifolia");
		Assert.True(PlantTraits.Spacing(p, 1.2) > PlantTraits.Spacing(p, 0.6));
		Assert.Equal(PlantTraits.SpreadTypical(p), PlantTraits.Spacing(p, 1.0), 6);
		Assert.True(PlantTraits.SpreadTypical(PlantLibrary.Get("acer-palmatum")) > PlantTraits.SpreadTypical(p));
	}

	[Theory]
	[InlineData("lavender", "lavandula-angustifolia")]
	[InlineData("lavande", "lavandula-angustifolia")]
	[InlineData("Lavandula angustifolia", "lavandula-angustifolia")]
	[InlineData("ERABLE DU JAPON", "acer-palmatum")]
	[InlineData("érable du japon", "acer-palmatum")]
	[InlineData("japanese maple", "acer-palmatum")]
	[InlineData("tomato", "solanum-lycopersicum")]
	[InlineData("tomate", "solanum-lycopersicum")]
	[InlineData("olive", "olea-europaea")]
	[InlineData("sacred lotus", "nelumbo-nucifera")]
	[InlineData("baobab", "adansonia-digitata")]
	[InlineData("kangaroo paw", "anigozanthos-flavidus")]
	public void Search_finds_plants_by_english_french_or_latin_name_ignoring_accents_and_case(string query, string expected)
	{
		List<PlantSpecies> hits = PlantLibrary.Search(query);
		Assert.Contains(hits.Take(10), (PlantSpecies s) => s.Id == expected);
	}

	[Fact]
	public void Search_exact_name_ranks_first_and_empty_query_lists_everything_sorted()
	{
		Assert.Equal("quercus-robur", PlantLibrary.Search("Quercus robur")[0].Id);
		Assert.Equal("olea-europaea", PlantLibrary.Search("olive")[0].Id);
		List<PlantSpecies> all = PlantLibrary.Search("");
		Assert.Equal(PlantLibrary.Count, all.Count);
		Assert.True(string.CompareOrdinal(all[0].NameEn, all[1].NameEn) <= 0);
		Assert.Empty(PlantLibrary.Search("zzzzqqqq"));
	}

	[Fact]
	public void Search_can_work_inside_a_given_pool_and_matches_tags_and_families()
	{
		List<PlantSpecies> shrubs = PlantLibrary.All.Where((PlantSpecies s) => s.Form == PlantForm.Shrub).ToList();
		List<PlantSpecies> hits = PlantLibrary.Search("rose", shrubs);
		Assert.All(hits, (PlantSpecies s) => Assert.Equal(PlantForm.Shrub, s.Form));
		Assert.Contains(hits, (PlantSpecies s) => s.Genus == "Rosa");
		Assert.Contains(PlantLibrary.Search("Lamiaceae"), (PlantSpecies s) => s.Genus == "Lavandula");
		Assert.Contains(PlantLibrary.Search("fragrant").Take(50), (PlantSpecies s) => s.HasTag("fragrant"));
	}

	[Fact]
	public void Find_accepts_id_or_latin_name_and_rejects_unknown()
	{
		Assert.NotNull(PlantLibrary.Find("rosa-canina"));
		Assert.Same(PlantLibrary.Find("rosa-canina"), PlantLibrary.Find("Rosa canina"));
		Assert.Same(PlantLibrary.Find("rosa-canina"), PlantLibrary.Find(" ROSA CANINA "));
		Assert.Null(PlantLibrary.Find("not a plant"));
		Assert.Null(PlantLibrary.Find(null));
		Assert.Throws<KeyNotFoundException>(() => PlantLibrary.Get("nope"));
		Assert.Equal(PlantLibrary.All.Select((PlantSpecies s) => s.Genus).Distinct().Count(), PlantLibrary.Genera.Count());
		Assert.True(PlantLibrary.OfGenus("Rosa").Count() >= 30);
	}

	[Fact]
	public void French_names_are_given_only_where_known_and_the_english_name_is_the_fallback()
	{
		int withFrench = PlantLibrary.All.Count((PlantSpecies s) => s.NameFr.Length > 0);
		Assert.True(withFrench > PlantLibrary.Count / 2, "french names: " + withFrench);
		Assert.True(withFrench < PlantLibrary.Count, "every plant has a French name: the table claims more than anyone knows");
		PlantSpecies without = PlantLibrary.All.First((PlantSpecies s) => s.NameFr.Length == 0);
		Assert.Equal(without.NameEn, without.Name(true));
		PlantSpecies with = PlantLibrary.Get("lavandula-angustifolia");
		Assert.Equal("Lavande vraie", with.Name(true));
		Assert.Equal("English lavender", with.Name(false));
	}

	[Fact]
	public void Parse_rejects_malformed_tables()
	{
		Assert.Throws<FormatException>(() => PlantLibrary.Parse("a|b|c"));
		string row = string.Join("|", Enumerable.Repeat("x", PlantLibrary.Columns));
		Assert.ThrowsAny<Exception>(() => PlantLibrary.Parse(row));
		string good = PRepo.Read("src", "Terra.Plants", "Terra.Plants.species.psv").Split('\n').First((string l) => l.StartsWith("rosa-canina|", StringComparison.Ordinal));
		Assert.Throws<FormatException>(() => PlantLibrary.Parse(good + "\n" + good));
		Assert.Single(PlantLibrary.Parse("# comment\n\n" + good));
	}

	[Fact]
	public void Climate_groups_expand_to_koppen_classes_and_reject_unknown_tokens()
	{
		Assert.Equal(new[] { "Af", "Am", "Aw" }, KoppenSets.Expand("TR"));
		Assert.Contains("Cfb", KoppenSets.Expand("OC+MD"));
		Assert.Contains("Csa", KoppenSets.Expand("OC+MD"));
		Assert.Equal(new[] { "Cfb" }, KoppenSets.Expand("Cfb"));
		Assert.Throws<FormatException>(() => KoppenSets.Expand("XX"));
		Assert.Equal("OC", KoppenSets.GroupOf("Cfb"));
		Assert.Equal("MD", KoppenSets.GroupOf("Csa"));
		Assert.Null(KoppenSets.GroupOf("zz"));
		Assert.Equal(30, KoppenSets.Groups.Values.Sum((string[] g) => g.Length));
	}
}
