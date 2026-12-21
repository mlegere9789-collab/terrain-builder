using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class ClimateTests
{
	[Theory]
	[InlineData(-51.0, 1)]
	[InlineData(-45.0, 2)]
	[InlineData(-40.0, 3)]
	[InlineData(-34.4, 4)]
	[InlineData(-28.9, 5)]
	[InlineData(-23.4, 6)]
	[InlineData(-17.8, 7)]
	[InlineData(-12.2, 8)]
	[InlineData(-6.7, 9)]
	[InlineData(-1.1, 10)]
	[InlineData(4.4, 11)]
	[InlineData(10.0, 12)]
	[InlineData(15.6, 13)]
	[InlineData(-80.0, 1)]
	[InlineData(40.0, 13)]
	public void Hardiness_zone_follows_the_ten_degree_fahrenheit_bands(double minC, int zone)
	{
		Assert.Equal(zone, Hardiness.ZoneOf(minC + 0.1));
	}

	[Fact]
	public void Zone_bounds_are_contiguous_and_the_middle_is_inside()
	{
		for (int z = 1; z <= 12; z++)
		{
			Assert.True(Hardiness.HighC(z) < Hardiness.LowC(z + 1) && Hardiness.LowC(z + 1) - Hardiness.HighC(z) < 0.02, "zone " + z);
			Assert.Equal(z, Hardiness.ZoneOf(Hardiness.MidC(z)));
			Assert.Equal(z, Hardiness.ZoneOf(Hardiness.LowC(z) + 0.001));
		}
		Assert.Equal(-17.78, Hardiness.LowC(7), 2);
		Assert.True(Hardiness.IsValid(13) && !Hardiness.IsValid(0) && !Hardiness.IsValid(14));
	}

	[Fact]
	public void Every_koppen_class_has_a_valid_preset_for_both_hemispheres()
	{
		foreach (string z in Koppen.Known)
		{
			foreach (double lat in new[] { 50.0, -35.0 })
			{
				MonthlyClimate m = KoppenPresets.For(z, lat);
				Assert.Null(m.Validate());
				Assert.Equal(12, m.TminC.Length);
				Assert.Equal(lat, m.Latitude);
			}
		}
	}

	[Theory]
	[InlineData("Csc", 'C')]
	[InlineData("Dsa", 'D')]
	[InlineData("Dsb", 'D')]
	[InlineData("Dwb", 'D')]
	[InlineData("Dfd", 'D')]
	[InlineData("EF", 'E')]
	[InlineData("Dwd", 'D')]
	public void Derived_presets_classify_into_the_same_climate_family(string zone, char family)
	{
		MonthlyClimate m = KoppenPresets.For(zone, 55.0);
		Assert.Equal(family, Koppen.Classify(m.TmeanC, m.PrecipMm, 55.0)[0]);
	}

	[Fact]
	public void Southern_hemisphere_presets_are_shifted_by_half_a_year()
	{
		MonthlyClimate n = KoppenPresets.For("Cfb", 50);
		MonthlyClimate s = KoppenPresets.For("Cfb", -50);
		Assert.True(n.TmeanC[6] > n.TmeanC[0]);
		Assert.True(s.TmeanC[0] > s.TmeanC[6]);
		Assert.Equal(n.TmeanC[0], s.TmeanC[6], 1);
	}

	[Fact]
	public void Warmer_climates_get_higher_hardiness_zones()
	{
		string[] order = { "EF", "ET", "Dfc", "Dfb", "Cfb", "Cfa", "Csa", "Af" };
		int prev = 0;
		foreach (string z in order)
		{
			int zone = SiteClimates.ZoneOf(new KoppenPresetClimate(z, 45));
			Assert.True(zone >= prev, z + " zone " + zone + " after " + prev);
			prev = zone;
		}
		Assert.True(SiteClimates.ZoneOf(new KoppenPresetClimate("Af", 3)) >= 11);
		Assert.True(SiteClimates.ZoneOf(new KoppenPresetClimate("Dfc", 60)) <= 4);
	}

	[Theory]
	[MemberData(nameof(PlaceZones))]
	public void Zones_of_the_place_matrix_are_in_plausible_ranges(string name, int lo, int hi)
	{
		Place p = Places.All.First((Place x) => x.Name == name);
		int zone = SiteClimates.ZoneOf(p.Climate());
		Assert.InRange(zone, lo, hi);
	}

	public static IEnumerable<object[]> PlaceZones()
	{
		yield return new object[] { "Utrecht", 7, 9 };
		yield return new object[] { "Kyoto", 7, 9 };
		yield return new object[] { "Nairobi", 9, 11 };
		yield return new object[] { "Valparaiso", 8, 10 };
		yield return new object[] { "Austin", 7, 9 };
		yield return new object[] { "Bern", 7, 9 };
		yield return new object[] { "Singapore", 11, 13 };
		yield return new object[] { "Reykjavik", 5, 8 };
		yield return new object[] { "Montreal", 4, 6 };
		yield return new object[] { "Mumbai", 10, 13 };
	}

	[Fact]
	public void Unknown_class_is_read_from_the_world_map_by_the_place_and_flagged()
	{
		KoppenPresetClimate c = new KoppenPresetClimate(null, 48.0, 5.0);   // north-east France
		Assert.True(c.ZoneFromMap);
		Assert.Equal("Cfb", c.Koppen);
		Assert.Equal("preset-from-map", c.Source);
		KoppenPresetClimate known = new KoppenPresetClimate("Csb", 48.0, 5.0);
		Assert.False(known.ZoneFromMap);
		Assert.Equal("koppen-preset", known.Source);
		Assert.False(known.IsMeasured);
		Assert.Equal(5.0, known.Longitude);
	}

	[Fact]
	public void Explicit_zone_climate_uses_the_zone_and_validates_it()
	{
		ExplicitZoneClimate c = new ExplicitZoneClimate(6, "Dfb", 50);
		Assert.Equal(6, SiteClimates.ZoneOf(c));
		Assert.Equal("explicit-zone", c.Source);
		Assert.Throws<ArgumentOutOfRangeException>(() => new ExplicitZoneClimate(0, "Dfb", 50));
		Assert.Throws<ArgumentOutOfRangeException>(() => new ExplicitZoneClimate(14, "Dfb", 50));
	}

	[Fact]
	public void Measured_climate_classifies_the_data_and_prefers_a_measured_extreme_minimum()
	{
		MonthlyClimate preset = KoppenPresets.For("Cfb", 52);
		MeasuredClimate m = new MeasuredClimate(preset, -14.0, 5.0);
		Assert.True(m.IsMeasured);
		Assert.Equal("measured", m.Source);
		Assert.Equal("Cfb", m.Koppen);
		Assert.Equal(-14.0, m.ExtremeMinC);
		Assert.Equal(7, SiteClimates.ZoneOf(m));
		MeasuredClimate est = new MeasuredClimate(preset);
		Assert.Equal(KoppenPresets.ExtremeMinEstimate(preset, "Cfb"), est.ExtremeMinC);
		Assert.Throws<ArgumentException>(() => new MeasuredClimate(null));
		MonthlyClimate bad = KoppenPresets.For("Cfb", 52);
		bad.PrecipMm[3] = -1;
		Assert.Throws<ArgumentException>(() => new MeasuredClimate(bad));
	}

	[Fact]
	public void The_climate_to_use_is_chosen_in_order_measured_then_zone_then_class_then_latitude()
	{
		MonthlyClimate preset = KoppenPresets.For("Af", 1);
		Assert.True(SiteClimates.Resolve("Cfb", 6, 50, 5, preset).IsMeasured);
		Assert.Equal("explicit-zone", SiteClimates.Resolve("Cfb", 6, 50, 5).Source);
		Assert.Equal("koppen-preset", SiteClimates.Resolve("Cfb", 0, 50, 5).Source);
		Assert.Equal("preset-from-map", SiteClimates.Resolve(null, 0, 50, 5).Source);
		Assert.Equal("OC", SiteClimates.Group(new KoppenPresetClimate("Cfb", 50)));
		Assert.True(SiteClimates.IsNorth(new KoppenPresetClimate("Cfb", 50)));
		Assert.False(SiteClimates.IsNorth(new KoppenPresetClimate("Cfb", -50)));
		Assert.InRange(SiteClimates.AnnualRain(new KoppenPresetClimate("Cfb", 50)), 700, 800);
	}

	[Fact]
	public void Frost_dates_of_a_northern_oceanic_climate_are_in_spring_and_autumn()
	{
		FrostInfo f = Frost.Estimate(new KoppenPresetClimate("Cfb", 52));
		Assert.False(f.FrostFree);
		Assert.False(f.NoSeason);
		Assert.InRange(f.LastFrostDoy, 70, 140);
		Assert.InRange(f.FirstFrostDoy, 280, 345);
		Assert.InRange(f.SeasonDays, 160, 290);
		Assert.Equal(f.SeasonDays, Frost.DaysBetween(f.LastFrostDoy, f.FirstFrostDoy) + 1);
	}

	[Fact]
	public void Frost_dates_in_the_southern_hemisphere_are_half_a_year_away_and_wrap_correctly()
	{
		FrostInfo n = Frost.Estimate(new KoppenPresetClimate("Cfb", 45));
		FrostInfo s = Frost.Estimate(new KoppenPresetClimate("Cfb", -45));
		Assert.InRange(Frost.DaysBetween(n.LastFrostDoy, s.LastFrostDoy), 160, 205);
		Assert.InRange(Frost.DaysBetween(n.FirstFrostDoy, s.FirstFrostDoy), 160, 205);
		Assert.InRange(s.LastFrostDoy, 200, 335);
		Assert.InRange(s.SeasonDays, n.SeasonDays - 3, n.SeasonDays + 3);
	}

	[Fact]
	public void Warm_climates_are_frost_free_and_polar_ones_have_no_season()
	{
		Assert.True(Frost.Estimate(new KoppenPresetClimate("Af", 1)).FrostFree);
		Assert.Equal(365, Frost.Estimate(new KoppenPresetClimate("Af", 1)).SeasonDays);
		Assert.True(Frost.Estimate(new KoppenPresetClimate("EF", 80)).NoSeason);
		FrostInfo tundra = Frost.Estimate(new KoppenPresetClimate("ET", 70));
		Assert.True(tundra.NoSeason || tundra.SeasonDays < 100);
	}

	[Fact]
	public void The_daily_curve_wraps_around_the_year_and_passes_near_the_monthly_values()
	{
		double[] v = Enumerable.Range(0, 12).Select((int m) => (double)m).ToArray();
		Assert.Equal(0.0, Frost.Curve(v, 15), 6);
		Assert.Equal(11.0, Frost.Curve(v, 349), 6);
		Assert.InRange(Frost.Curve(v, 1), 0.0, 11.0);
		Assert.InRange(Frost.Curve(v, 365), 0.0, 11.0);
		Assert.Equal(Frost.Curve(v, 10), Frost.Curve(v, 375), 6);
		Assert.Equal(Frost.Curve(v, 100), Frost.Curve(v, -265), 6);
	}

	[Fact]
	public void Day_and_month_helpers_are_consistent()
	{
		Assert.Equal(1, Frost.MonthOf(1));
		Assert.Equal(1, Frost.MonthOf(31));
		Assert.Equal(2, Frost.MonthOf(32));
		Assert.Equal(12, Frost.MonthOf(365));
		for (int m = 1; m <= 12; m++)
		{
			Assert.Equal(m, Frost.MonthOf(Frost.FirstDoyOfMonth(m)));
		}
		Assert.Equal(1, Frost.AddDays(365, 1));
		Assert.Equal(365, Frost.AddDays(1, -1));
		Assert.Equal(20, Frost.DaysBetween(350, 5));
		Assert.Equal(0, Frost.DaysBetween(5, 5));
	}

	[Fact]
	public void Seasons_mirror_between_the_hemispheres()
	{
		KoppenPresetClimate n = new KoppenPresetClimate("Cfb", 50);
		KoppenPresetClimate s = new KoppenPresetClimate("Cfb", -50);
		Assert.Equal(new[] { 3, 4, 5 }, LocalSeasons.MonthsOf(Season.Spring, n));
		Assert.Equal(new[] { 9, 10, 11 }, LocalSeasons.MonthsOf(Season.Spring, s));
		Assert.Equal(new[] { 6, 7, 8 }, LocalSeasons.MonthsOf(Season.Summer, n));
		Assert.Equal(new[] { 12, 1, 2 }.OrderBy((int x) => x).ToArray(), LocalSeasons.MonthsOf(Season.Summer, s).ToArray());
		Assert.Equal(new[] { 12, 1, 2 }.OrderBy((int x) => x).ToArray(), LocalSeasons.MonthsOf(Season.Winter, n).ToArray());
	}

	[Fact]
	public void Climates_without_temperature_seasons_use_the_wet_and_dry_months()
	{
		KoppenPresetClimate aw = new KoppenPresetClimate("Aw", 12);
		Assert.True(LocalSeasons.IsAseasonal(aw));
		List<int> wet = LocalSeasons.WetMonths(aw);
		List<int> dry = LocalSeasons.DryMonths(aw);
		Assert.Equal(12, wet.Count + dry.Count);
		Assert.Empty(wet.Intersect(dry));
		Assert.Equal(dry.OrderBy((int m) => m).ToList(), LocalSeasons.MonthsOf(Season.Winter, aw).OrderBy((int m) => m).ToList());
		Assert.Contains(LocalSeasons.WetSeasonStartMonth(aw), new[] { 4, 5, 6, 7 });
		Assert.True(LocalSeasons.RainSeasonality(aw) > 0.4);
		Assert.True(LocalSeasons.RainSeasonality(new KoppenPresetClimate("Af", 1)) < 0.2);
		Assert.False(LocalSeasons.IsAseasonal(new KoppenPresetClimate("Cfb", 50)));
	}

	[Theory]
	[InlineData("Utrecht", "EUR")]
	[InlineData("Kyoto", "EAS")]
	[InlineData("Nairobi", "AFE")]
	[InlineData("Valparaiso", "SAN")]
	[InlineData("Austin", "NAM")]
	[InlineData("Bern", "EUR")]
	[InlineData("Cairo", "MED")]
	[InlineData("Perth", "AUS")]
	[InlineData("Auckland", "NZL")]
	[InlineData("Singapore", "SEA")]
	[InlineData("Mumbai", "SAS")]
	[InlineData("Johannesburg", "AFS")]
	[InlineData("Lima", "SAT")]
	[InlineData("Montreal", "NAM")]
	public void The_region_of_a_place_comes_from_its_position(string name, string region)
	{
		Place p = Places.All.First((Place x) => x.Name == name);
		Assert.Equal(region, PlantRegions.Of(p.Lat, p.Lon));
	}

	[Theory]
	[InlineData(21.31, -157.86, "PAC")]
	[InlineData(6.52, 3.38, "AFW")]
	[InlineData(24.71, 46.68, "WAS")]
	[InlineData(19.43, -99.13, "CAM")]
	[InlineData(4.71, -74.07, "SAT")]
	[InlineData(61.22, -149.9, "NAM")]
	[InlineData(-18.9, 47.5, "MAD")]
	[InlineData(23.7, 90.4, "SAS")]
	[InlineData(-5.0, 140.0, "SEA")]
	[InlineData(13.75, 100.5, "SEA")]
	[InlineData(35.7, 139.7, "EAS")]
	[InlineData(78.2, 15.6, "BOR")]
	public void More_places_fall_in_the_expected_regions(double lat, double lon, string region)
	{
		Assert.Equal(region, PlantRegions.Of(lat, lon));
	}

	[Fact]
	public void The_region_is_unknown_for_open_ocean_and_bad_input()
	{
		Assert.Null(PlantRegions.Of(double.NaN, 10));
		Assert.Null(PlantRegions.Of(95, 10));
		Assert.Null(PlantRegions.Of(10, 200));
		Assert.Null(PlantRegions.Of(-60, -30));
		Assert.Equal("Europe (temperate and northern)", PlantRegions.Name("EUR", false));
		Assert.Equal("Europe (tempérée et nordique)", PlantRegions.Name("EUR", true));
		Assert.Equal("XX", PlantRegions.Name("XX", false));
		Assert.True(PlantRegions.IsKnown("COS") && !PlantRegions.IsKnown("XX") && !PlantRegions.IsKnown(null));
	}

	[Fact]
	public void Every_place_climate_and_region_pair_in_the_matrix_agrees_with_the_regions()
	{
		foreach (Place p in Places.All)
		{
			string r = PlantRegions.Of(p.Lat, p.Lon);
			Assert.True(r == p.Region || p.Name == "Reykjavik" || p.Name == "Ulaanbaatar" || p.Name == "Cairo", p.Name + " " + r + " vs " + p.Region);
		}
	}

	[Fact]
	public void Extreme_minimum_estimate_grows_with_continentality()
	{
		MonthlyClimate m = KoppenPresets.For("Dfb", 50);
		Assert.True(KoppenPresets.ExtremeMinEstimate(m, "Dfb") < m.TminC.Min() - 10);
		MonthlyClimate t = KoppenPresets.For("Af", 1);
		Assert.True(KoppenPresets.ExtremeMinEstimate(t, "Af") > t.TminC.Min() - 4);
	}
}
