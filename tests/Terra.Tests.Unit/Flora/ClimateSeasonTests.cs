using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

/// <summary>Climate zone classification, labelled test matrix: rounded monthly normals of places on every continent (illustrative values, rounded from published normals).</summary>
public class KoppenTests
{
	public static IEnumerable<object[]> Matrix()
	{
		// place, latitude, Tmean per month, precip per month, expected zone
		yield return new object[] { "Utrecht NL", 52.1, new double[] { 3.1, 3.3, 6.1, 9.7, 13.5, 16.2, 18.4, 18.0, 14.7, 10.9, 6.9, 3.9 }, new double[] { 70, 53, 60, 41, 60, 69, 76, 78, 80, 78, 77, 81 }, "Cfb" };
		yield return new object[] { "Kyoto JP", 35.0, new double[] { 4.9, 5.5, 8.7, 14.4, 19.0, 22.8, 26.7, 28.0, 24.1, 17.9, 12.3, 7.3 }, new double[] { 50, 64, 105, 114, 156, 201, 226, 138, 175, 114, 67, 43 }, "Cfa" };
		yield return new object[] { "Austin US", 30.3, new double[] { 9.7, 12.0, 16.0, 20.2, 24.2, 27.8, 29.2, 29.4, 26.2, 20.8, 14.5, 10.4 }, new double[] { 55, 52, 68, 74, 117, 92, 59, 60, 86, 95, 66, 58 }, "Cfa" };
		yield return new object[] { "Valparaiso CL", -33.0, new double[] { 16.6, 16.9, 15.9, 14.5, 13.4, 12.0, 11.4, 11.8, 12.5, 13.4, 14.7, 16.0 }, new double[] { 1, 1, 3, 9, 35, 85, 80, 60, 40, 20, 8, 3 }, "Csb" };
		yield return new object[] { "Singapore SG", 1.3, new double[] { 26.8, 27.3, 27.8, 28.2, 28.4, 28.3, 28.0, 27.9, 27.8, 27.8, 27.0, 26.6 }, new double[] { 243, 160, 177, 170, 171, 135, 145, 147, 150, 169, 253, 269 }, "Af" };
		yield return new object[] { "Mumbai IN", 19.1, new double[] { 24.0, 24.5, 26.8, 28.5, 29.8, 29.1, 27.7, 27.5, 27.4, 28.0, 27.2, 25.4 }, new double[] { 0.5, 0.5, 0.5, 0.5, 11, 520, 710, 440, 300, 50, 8, 2 }, "Aw" };
		yield return new object[] { "Phoenix US", 33.4, new double[] { 12.5, 14.5, 18.0, 22.0, 26.5, 31.5, 34.5, 33.5, 30.5, 23.5, 16.5, 12.0 }, new double[] { 23, 25, 22, 8, 3, 1, 21, 27, 18, 14, 16, 22 }, "BWh" };
		yield return new object[] { "Moscow RU", 55.8, new double[] { -6.5, -6.0, -0.5, 7.0, 14.0, 17.5, 19.5, 17.5, 11.5, 5.0, -1.0, -5.0 }, new double[] { 52, 40, 37, 40, 55, 80, 85, 80, 70, 70, 55, 50 }, "Dfb" };
		yield return new object[] { "Sydney AU", -33.9, new double[] { 22.1, 22.1, 21.0, 18.5, 15.5, 13.2, 12.2, 13.5, 15.5, 18.0, 19.5, 21.5 }, new double[] { 100, 120, 130, 125, 120, 130, 100, 80, 70, 70, 80, 75 }, "Cfa" };
		yield return new object[] { "Lisbon PT", 38.7, new double[] { 11.5, 12.5, 14.5, 16.0, 18.5, 21.5, 23.5, 24.0, 22.0, 18.5, 14.5, 12.0 }, new double[] { 100, 85, 55, 65, 45, 15, 4, 6, 30, 90, 105, 120 }, "Csa" };
		yield return new object[] { "Kuopio FI", 62.9, new double[] { -8.0, -8.0, -3.5, 3.0, 9.5, 14.0, 17.0, 15.0, 10.0, 4.0, -1.0, -5.5 }, new double[] { 45, 35, 35, 35, 40, 65, 75, 80, 60, 60, 55, 50 }, "Dfc" };
		yield return new object[] { "Yakutsk RU", 62.0, new double[] { -38.6, -32.0, -19.0, -4.0, 8.5, 17.0, 19.5, 15.5, 7.0, -7.5, -26.0, -36.0 }, new double[] { 7, 4, 4, 8, 20, 35, 45, 42, 28, 18, 12, 8 }, "Dwd" };
		yield return new object[] { "Cairo EG", 30.1, new double[] { 14.0, 15.5, 18.0, 21.5, 25.0, 27.5, 28.5, 28.5, 26.5, 23.5, 19.5, 15.5 }, new double[] { 5, 4, 4, 1, 0.5, 0, 0, 0, 0, 0.5, 3, 5 }, "BWh" };
		yield return new object[] { "Denver US", 39.7, new double[] { -0.5, 1.0, 5.0, 9.5, 14.5, 20.0, 23.5, 22.5, 17.5, 11.0, 4.0, -0.5 }, new double[] { 12, 14, 38, 48, 75, 50, 52, 45, 38, 29, 21, 15 }, "BSk" };
		yield return new object[] { "Dar es Salaam TZ", -6.8, new double[] { 28.0, 28.5, 28.0, 27.0, 26.0, 25.0, 24.0, 24.0, 25.0, 26.0, 27.0, 28.0 }, new double[] { 70, 60, 130, 270, 190, 40, 30, 30, 30, 60, 100, 100 }, "Aw" };
		yield return new object[] { "Torshavn FO", 62.0, new double[] { 3.6, 3.5, 4.0, 5.5, 7.5, 9.5, 11.0, 11.2, 9.7, 7.5, 5.0, 4.0 }, new double[] { 160, 130, 140, 100, 80, 70, 80, 100, 140, 160, 170, 180 }, "Cfc" };
	}

	[Theory]
	[MemberData(nameof(Matrix))]
	public void Classify_matches_the_expected_zone(string place, double lat, double[] t, double[] p, string expected)
	{
		string zone = Koppen.Classify(t, p, lat);
		Assert.Equal(expected, zone);
	}

	[Fact]
	public void Classify_rejects_wrong_array_sizes()
	{
		Assert.Throws<ArgumentException>(() => Koppen.Classify(new double[11], new double[12], 10));
		Assert.Throws<ArgumentException>(() => Koppen.Classify(new double[12], null, 10));
	}

	[Fact]
	public void Hemisphere_flip_of_a_climate_gives_the_same_zone()
	{
		double[] t = { 3.1, 3.3, 6.1, 9.7, 13.5, 16.2, 18.4, 18.0, 14.7, 10.9, 6.9, 3.9 };
		double[] p = { 70, 53, 60, 41, 60, 69, 76, 78, 80, 78, 77, 81 };
		double[] t2 = t.Skip(6).Concat(t.Take(6)).ToArray();
		double[] p2 = p.Skip(6).Concat(p.Take(6)).ToArray();
		Assert.Equal(Koppen.Classify(t, p, 50), Koppen.Classify(t2, p2, -50));
	}

	[Theory]
	[InlineData(-33.05, -71.62, "Csb")]    // Valparaiso
	[InlineData(-33.87, 151.2, "Cfa")]     // Sydney: the same latitude band, another climate
	[InlineData(52.09, 5.12, "Cfb")]       // Utrecht
	[InlineData(30.27, -97.74, "Cfa")]     // Austin
	[InlineData(1.35, 103.82, "Af")]       // Singapore
	[InlineData(-1.29, 36.82, "Cfb")]      // Nairobi
	public void ZoneAt_reads_the_world_map_by_the_place_and_the_latitude_guess_is_gone(double lat, double lon, string zone)
	{
		Assert.Equal(zone, Koppen.ZoneAt(lat, lon));
		Assert.True(Koppen.IsValid(Koppen.ZoneAt(lat, lon)));
		Assert.Null(typeof(Koppen).GetMethod("FromLatitude"));
		Assert.Equal("", Koppen.ZoneAt(lat, double.NaN));
		Assert.Equal("", Koppen.ZoneAt(double.NaN, lon));
		Assert.Equal("", Koppen.ZoneAt(95.0, lon));
	}

	[Fact]
	public void Known_zones_are_unique_and_valid()
	{
		Assert.Equal(Koppen.Known.Count, Koppen.Known.Distinct().Count());
		Assert.False(Koppen.IsValid("Xyz"));
	}

	[Theory]
	[InlineData("quercus-robur", "Cfb", Suitability.Native)]
	[InlineData("quercus-robur", "Cfa", Suitability.Native)]
	[InlineData("quercus-robur", "Af", Suitability.None)]
	[InlineData("cocos-nucifera", "Af", Suitability.Native)]
	[InlineData("cocos-nucifera", "Dfb", Suitability.None)]
	[InlineData("quercus-robur", "Csb", Suitability.Native)]
	[InlineData("quercus-robur", "Csa", Suitability.Related)]
	public void Species_suitability(string id, string zone, Suitability expect)
	{
		Assert.Equal(expect, SpeciesAdvisor.Rate(SpeciesLibrary.Get(id), zone));
	}

	[Fact]
	public void Related_zone_family_counts_as_related()
	{
		TreeSpecies s = SpeciesLibrary.Get("tilia-cordata"); // Cfb, Dfb, Dfc
		Assert.Equal(Suitability.Related, SpeciesAdvisor.Rate(s, "Dfa"));
	}

	[Theory]
	[InlineData("Cfb")]
	[InlineData("Aw")]
	[InlineData("BSk")]
	[InlineData("Csb")]
	[InlineData("Dfb")]
	[InlineData("Cfa")]
	[InlineData("Af")]
	public void Recommend_returns_suitable_species_best_first(string zone)
	{
		List<TreeSpecies> r = SpeciesAdvisor.Recommend(zone);
		Assert.NotEmpty(r);
		Assert.All(r, (TreeSpecies s) => Assert.NotEqual(Suitability.None, SpeciesAdvisor.Rate(s, zone)));
		int prev = 99;
		foreach (TreeSpecies s in r)
		{
			int cur = (int)SpeciesAdvisor.Rate(s, zone);
			Assert.True(cur <= prev);
			prev = cur;
		}
	}

	[Fact]
	public void Recommend_filters_by_form_and_height()
	{
		List<TreeSpecies> palms = SpeciesAdvisor.Recommend("Af", GrowthForm.Palm);
		Assert.NotEmpty(palms);
		Assert.All(palms, (TreeSpecies s) => Assert.Equal(GrowthForm.Palm, s.Form));
		List<TreeSpecies> small = SpeciesAdvisor.Recommend("Cfb", null, 10);
		Assert.All(small, (TreeSpecies s) => Assert.True(s.HeightTypical <= 10));
	}

	[Theory]
	[InlineData("Af")]
	[InlineData("Am")]
	[InlineData("Aw")]
	[InlineData("BWh")]
	[InlineData("BWk")]
	[InlineData("BSh")]
	[InlineData("BSk")]
	[InlineData("Csa")]
	[InlineData("Csb")]
	[InlineData("Cwa")]
	[InlineData("Cwb")]
	[InlineData("Cfa")]
	[InlineData("Cfb")]
	[InlineData("Cfc")]
	[InlineData("Dfa")]
	[InlineData("Dfb")]
	[InlineData("Dfc")]
	[InlineData("Dwa")]
	[InlineData("ET")]
	public void Preset_climates_classify_back_to_their_zone_in_both_hemispheres(string zone)
	{
		foreach (double lat in new double[] { 45, -35 })
		{
			MonthlyClimate c = ClimatePresets.ForZone(zone, lat);
			Assert.Null(c.Validate());
			Assert.Equal(zone, Koppen.Classify(c.TmeanC, c.PrecipMm, lat));
		}
	}

	[Fact]
	public void Preset_hemispheres_are_six_months_apart()
	{
		MonthlyClimate n = ClimatePresets.ForZone("Cfb", 50);
		MonthlyClimate s = ClimatePresets.ForZone("Cfb", -50);
		for (int m = 0; m < 12; m++)
		{
			Assert.Equal(n.TmeanC[m], s.TmeanC[(m + 6) % 12], 1);
		}
		Assert.True(n.TmeanC[6] > n.TmeanC[0]);
		Assert.True(s.TmeanC[0] > s.TmeanC[6]);
	}

	[Fact]
	public void An_unknown_zone_is_refused_and_a_valid_class_without_a_row_takes_the_row_of_its_nearest_class()
	{
		Assert.Equal("E1211", Assert.Throws<Terra.Core.TerraException>(() => ClimatePresets.ForZone("Zzz", 50)).Msg.Code);
		Assert.Equal("E1211", Assert.Throws<Terra.Core.TerraException>(() => ClimatePresets.ForZone("", 50)).Msg.Code);
		Assert.Equal("E1211", Assert.Throws<Terra.Core.TerraException>(() => ClimatePresets.ForZone(null, 50)).Msg.Code);
		foreach (string zone in Koppen.Known)
		{
			MonthlyClimate c = ClimatePresets.ForZone(zone, 40);
			Assert.Equal(zone, c.Zone);
			Assert.Null(c.Validate());
		}
		// the nearest class of the same family has the same numbers
		Assert.Equal(ClimatePresets.ForZone("Dfc", 40).TminC, ClimatePresets.ForZone("Dwc", 40).TminC);
	}
}

public class SeasonTests
{
	[Theory]
	[InlineData(1, 47, Season.Winter)]
	[InlineData(4, 47, Season.Spring)]
	[InlineData(7, 47, Season.Summer)]
	[InlineData(10, 47, Season.Autumn)]
	[InlineData(1, -33, Season.Summer)]
	[InlineData(4, -33, Season.Autumn)]
	[InlineData(7, -33, Season.Winter)]
	[InlineData(10, -33, Season.Spring)]
	public void Season_of_follows_hemisphere(int month, double lat, Season expect)
	{
		Assert.Equal(expect, Seasons.Of(new DateTime(2025, month, 15), lat));
	}

	[Theory]
	[InlineData(47)]
	[InlineData(-33)]
	[InlineData(0.1)]
	[InlineData(-0.1)]
	public void Representative_date_lies_in_the_requested_season(double lat)
	{
		foreach (Season s in Enum.GetValues(typeof(Season)))
		{
			DateTime d = Seasons.RepresentativeDate(s, lat, 2026);
			Assert.Equal(s, Seasons.Of(d, lat));
			Assert.Equal(2026, d.Year);
		}
	}

	[Fact]
	public void Effective_day_shifts_half_a_year_in_the_south()
	{
		DateTime d = new DateTime(2025, 1, 15);
		Assert.Equal(15.0, Seasons.EffectiveDay(d, 40));
		Assert.Equal(15.0 + 182.5, Seasons.EffectiveDay(d, -40), 6);
		Assert.InRange(Seasons.EffectiveDay(new DateTime(2025, 12, 31), -40), 1, 365);
	}

	[Fact]
	public void Latitude_shift_is_monotone_and_capped()
	{
		double prev = double.MinValue;
		for (double lat = 0; lat <= 80; lat += 1)
		{
			double v = Seasons.LatitudeShift(lat);
			Assert.True(v >= prev);
			prev = v;
		}
		Assert.Equal(-12.0, Seasons.LatitudeShift(0));
		Assert.Equal(25.0, Seasons.LatitudeShift(80));
		Assert.Equal(1.2 * 7, Seasons.LatitudeShift(52), 9);
		Assert.Equal(0.0, Seasons.LatitudeShift(45));
		Assert.Equal(Seasons.LatitudeShift(50), Seasons.LatitudeShift(-50));
	}

	[Fact]
	public void Deciduous_tree_is_bare_in_northern_winter_and_full_in_summer()
	{
		TreeSpecies oak = SpeciesLibrary.Get("quercus-robur");
		LeafState jan = Seasons.StateOn(oak, new DateTime(2025, 1, 15), 52);
		LeafState jul = Seasons.StateOn(oak, new DateTime(2025, 7, 15), 52);
		Assert.Equal(0.0, jan.Density);
		Assert.Equal(LeafPhase.Bare, jan.Phase);
		Assert.Equal(1.0, jul.Density);
		Assert.Equal(LeafPhase.Full, jul.Phase);
		Assert.Equal(oak.Summer.Hex, jul.LeafColour.Hex);
	}

	[Fact]
	public void Same_tree_in_the_south_has_opposite_seasons()
	{
		TreeSpecies oak = SpeciesLibrary.Get("quercus-robur");
		Assert.Equal(1.0, Seasons.StateOn(oak, new DateTime(2025, 1, 15), -34).Density);
		Assert.Equal(0.0, Seasons.StateOn(oak, new DateTime(2025, 7, 15), -34).Density);
	}

	[Fact]
	public void Autumn_leaves_change_colour_before_they_fall()
	{
		TreeSpecies maple = SpeciesLibrary.Get("acer-rubrum");
		LeafState oct1 = Seasons.StateOn(maple, new DateTime(2025, 10, 5), 45);
		LeafState oct25 = Seasons.StateOn(maple, new DateTime(2025, 10, 25), 45);
		LeafState nov20 = Seasons.StateOn(maple, new DateTime(2025, 11, 20), 45);
		Assert.Equal(1.0, oct1.Density);
		Assert.Equal(LeafPhase.Colouring, oct1.Phase);
		Assert.NotEqual(maple.Summer.Hex, oct25.LeafColour.Hex);
		Assert.True(nov20.Density < oct25.Density);
		Assert.Equal(maple.Autumn.Hex, nov20.LeafColour.Hex);
	}

	[Fact]
	public void Evergreen_keeps_its_leaves_all_year()
	{
		TreeSpecies pine = SpeciesLibrary.Get("pinus-sylvestris");
		for (int d = 1; d <= 365; d += 7)
		{
			LeafState s = Seasons.StateOn(pine, new DateTime(2025, 1, 1).AddDays(d - 1), 50);
			Assert.Equal(1.0, s.Density);
		}
	}

	[Fact]
	public void Larch_is_a_deciduous_conifer()
	{
		TreeSpecies larch = SpeciesLibrary.Get("larix-decidua");
		Assert.Equal(0.0, Seasons.StateOn(larch, new DateTime(2025, 1, 10), 46).Density);
		Assert.Equal(1.0, Seasons.StateOn(larch, new DateTime(2025, 7, 10), 46).Density);
	}

	[Fact]
	public void Semi_evergreen_never_drops_below_its_floor()
	{
		TreeSpecies jac = SpeciesLibrary.Get("jacaranda-mimosifolia");
		double min = 1;
		for (int d = 0; d < 365; d++)
		{
			min = Math.Min(min, Seasons.StateOn(jac, new DateTime(2025, 1, 1).AddDays(d), -33).Density);
		}
		Assert.InRange(min, 0.34, 0.36);
	}

	[Fact]
	public void Dry_deciduous_loses_leaves_in_the_dry_season_only()
	{
		TreeSpecies teak = SpeciesLibrary.Get("tectona-grandis");
		double min = 1;
		double max = 0;
		for (int d = 0; d < 365; d++)
		{
			double v = Seasons.StateOn(teak, new DateTime(2025, 1, 1).AddDays(d), 12).Density;
			min = Math.Min(min, v);
			max = Math.Max(max, v);
		}
		Assert.InRange(min, 0.09, 0.11);
		Assert.Equal(1.0, max);
		Assert.Equal(1.0, Seasons.StateOn(teak, new DateTime(2025, 8, 1), 12).Density);
		Assert.True(Seasons.StateOn(teak, new DateTime(2025, 1, 20), 12).Density < 0.2);
	}

	[Fact]
	public void Spring_comes_later_at_higher_latitude()
	{
		TreeSpecies b = SpeciesLibrary.Get("betula-pendula");
		DateTime d = new DateTime(2025, 4, 30);
		double south = Seasons.StateOn(b, d, 35).Density;
		double mid = Seasons.StateOn(b, d, 50).Density;
		double north = Seasons.StateOn(b, d, 62).Density;
		Assert.True(south > mid && mid > north, south + " " + mid + " " + north);
	}

	[Fact]
	public void Cherry_blossom_comes_in_spring_in_both_hemispheres()
	{
		TreeSpecies c = SpeciesLibrary.Get("prunus-serrulata");
		double apr = Seasons.StateOn(c, new DateTime(2025, 4, 3), 35).Flower;
		double oct = Seasons.StateOn(c, new DateTime(2025, 10, 3), -35).Flower;
		double jul = Seasons.StateOn(c, new DateTime(2025, 7, 10), 35).Flower;
		Assert.True(apr > 0.8, "april " + apr);
		Assert.True(oct > 0.8, "october south " + oct);
		Assert.Equal(0.0, jul);
	}

	[Fact]
	public void Fruit_follows_flowers()
	{
		TreeSpecies a = SpeciesLibrary.Get("malus-domestica");
		Assert.Equal(0.0, Seasons.StateOn(a, new DateTime(2025, 4, 25), 47).Fruit);
		Assert.True(Seasons.StateOn(a, new DateTime(2025, 9, 25), 47).Fruit > 0.5);
	}

	public static IEnumerable<object[]> AllIds()
	{
		return SpeciesLibrary.All.Select((TreeSpecies s) => new object[] { s.Id });
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void State_is_bounded_and_changes_smoothly_through_the_year_at_all_latitudes(string id)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		foreach (double lat in new double[] { 60, 47, 35, 10, 0, -23, -41 })
		{
			LeafState prev = null;
			for (int d = 0; d < 366; d++)
			{
				LeafState s = Seasons.StateOn(sp, new DateTime(2024, 1, 1).AddDays(d), lat);
				Assert.InRange(s.Density, 0.0, 1.0);
				Assert.InRange(s.Flower, 0.0, 1.0);
				Assert.InRange(s.Fruit, 0.0, 1.0);
				if (!sp.HasFlower)
				{
					Assert.Equal(0.0, s.Flower);
				}
				if (!sp.HasFruit)
				{
					Assert.Equal(0.0, s.Fruit);
				}
				if (prev != null)
				{
					Assert.True(Math.Abs(s.Density - prev.Density) < 0.2, id + " density jumps at day " + d + " lat " + lat);
					Assert.True(Math.Abs(s.Flower - prev.Flower) < 0.55, id + " flower jumps at day " + d);
				}
				prev = s;
			}
		}
	}

	[Fact]
	public void State_key_is_stable_and_distinguishes_looks()
	{
		TreeSpecies oak = SpeciesLibrary.Get("quercus-robur");
		LeafState a = Seasons.StateOn(oak, new DateTime(2025, 7, 1), 50);
		LeafState b = Seasons.StateOn(oak, new DateTime(2025, 7, 2), 50);
		LeafState c = Seasons.StateOn(oak, new DateTime(2025, 1, 2), 50);
		Assert.Equal(a.Key, b.Key);
		Assert.NotEqual(a.Key, c.Key);
	}
}

public class TreeGrowthTests
{
	[Theory]
	[InlineData("quercus-robur")]
	[InlineData("pinus-sylvestris")]
	[InlineData("phoenix-canariensis")]
	[InlineData("eucalyptus-globulus")]
	public void Mature_age_gives_ninety_percent_of_typical_height(string id)
	{
		TreeSpecies s = SpeciesLibrary.Get(id);
		Assert.Equal(0.9 * s.HeightTypical, TreeGrowth.HeightAtAge(s, s.MatureAge), 6);
	}

	[Fact]
	public void Height_age_is_monotone_and_invertible()
	{
		TreeSpecies s = SpeciesLibrary.Get("fagus-sylvatica");
		double prev = -1;
		for (double a = 1; a <= 400; a += 3)
		{
			double h = TreeGrowth.HeightAtAge(s, a);
			Assert.True(h > prev);
			Assert.True(h < 1.1 * s.HeightTypical);
			Assert.Equal(a, TreeGrowth.AgeForHeight(s, h), 6);
			prev = h;
		}
		Assert.Equal(0.0, TreeGrowth.HeightAtAge(s, 0));
		Assert.True(double.IsPositiveInfinity(TreeGrowth.AgeForHeight(s, 2 * s.HeightTypical)));
		Assert.Equal(0.0, TreeGrowth.AgeForHeight(s, 0));
	}
}
