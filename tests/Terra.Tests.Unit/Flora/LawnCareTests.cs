using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

public class HydroTests
{
	[Fact]
	public void Ra_matches_the_FAO56_worked_example()
	{
		// FAO Irrigation and Drainage Paper 56, Example 8: latitude 20 deg S, 3 September -> Ra = 32.2 MJ m-2 day-1
		Assert.Equal(32.2, Hydro.ExtraterrestrialRadiation(-20.0, 246), 0.1);
	}

	[Theory]
	[InlineData(0, 80, 36.0, 38.5)]
	[InlineData(0, 172, 32.5, 34.5)]
	[InlineData(50, 172, 41.0, 43.5)]
	[InlineData(50, 355, 6.8, 8.0)]
	[InlineData(-50, 355, 43.5, 45.5)]
	public void Ra_has_sensible_values_across_latitudes_and_seasons(double lat, int doy, double lo, double hi)
	{
		Assert.InRange(Hydro.ExtraterrestrialRadiation(lat, doy), lo, hi);
	}

	[Fact]
	public void Ra_is_zero_in_polar_night_and_never_negative()
	{
		Assert.Equal(0.0, Hydro.ExtraterrestrialRadiation(85, 355), 6);
		Assert.Equal(0.0, Hydro.ExtraterrestrialRadiation(-85, 172), 6);
		for (int d = 1; d <= 365; d += 5)
		{
			foreach (double lat in new double[] { -90, -60, -30, 0, 30, 60, 90 })
			{
				Assert.True(Hydro.ExtraterrestrialRadiation(lat, d) >= 0);
			}
		}
	}

	[Fact]
	public void Hargreaves_grows_with_temperature_range_and_mean_temperature()
	{
		double a = Hydro.Et0Hargreaves(10, 20, 45, 180);
		double b = Hydro.Et0Hargreaves(8, 22, 45, 180);
		double c = Hydro.Et0Hargreaves(15, 25, 45, 180);
		Assert.True(b > a);
		Assert.True(c > a);
		Assert.InRange(a, 2.5, 6.0);
		Assert.Equal(0.0, Hydro.Et0Hargreaves(-30, -25, 85, 355), 6);
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(100, 84)]
	[InlineData(250, 150)]
	[InlineData(300, 155)]
	public void Effective_rain_follows_the_scs_formula(double rain, double expect)
	{
		Assert.Equal(expect, Hydro.EffectiveRain(rain), 9);
	}

	[Fact]
	public void Effective_rain_is_continuous_at_250_and_monotone()
	{
		Assert.Equal(Hydro.EffectiveRain(250), Hydro.EffectiveRain(250.0001), 2);
		double prev = -1;
		for (double r = 0; r <= 600; r += 10)
		{
			double e = Hydro.EffectiveRain(r);
			Assert.True(e >= prev);
			Assert.True(e <= r + 1e-9);
			prev = e;
		}
	}

	[Theory]
	[InlineData(IrrigationSystem.None, 0.0)]
	[InlineData(IrrigationSystem.Hose, 0.60)]
	[InlineData(IrrigationSystem.Sprinkler, 0.75)]
	[InlineData(IrrigationSystem.Smart, 0.85)]
	[InlineData(IrrigationSystem.Drip, 0.90)]
	public void System_efficiencies(IrrigationSystem s, double e)
	{
		Assert.Equal(e, Hydro.Efficiency(s));
	}
}

public class GrassTests
{
	public static IEnumerable<object[]> Ids()
	{
		return GrassLibrary.All.Select((GrassSpecies g) => new object[] { g.Id });
	}

	[Fact]
	public void Table_has_cool_and_warm_season_grasses()
	{
		Assert.True(GrassLibrary.All.Count >= 14);
		Assert.True(GrassLibrary.All.Count((GrassSpecies g) => g.Season == GrassSeason.Cool) >= 5);
		Assert.True(GrassLibrary.All.Count((GrassSpecies g) => g.Season == GrassSeason.Warm) >= 6);
		Assert.Equal(GrassLibrary.All.Count, GrassLibrary.All.Select((GrassSpecies g) => g.Id).Distinct().Count());
	}

	[Theory]
	[MemberData(nameof(Ids))]
	public void Grass_row_is_consistent(string id)
	{
		GrassSpecies g = GrassLibrary.Get(id);
		Assert.True(g.MowMinMm >= 5 && g.MowMinMm < g.MowMaxMm && g.MowMaxMm <= 150);
		Assert.True(g.OptLow < g.OptHigh);
		Assert.InRange(g.Drought, 0, 1);
		Assert.InRange(g.Shade, 0, 1);
		Assert.InRange(g.Traffic, 0, 1);
		Assert.InRange(g.Kc, 0.3, 1.1);
		Assert.InRange(g.PeakGrowthMmWeek, 5, 60);
		Assert.True(g.SeedGramsPerM2 >= 0 && g.SeedGramsPerM2 <= 60);
		Assert.True(g.NameEn.Length > 2 && g.NameFr.Length > 2);
		foreach (string z in g.Zones)
		{
			Assert.True(Koppen.IsValid(z));
		}
		if (g.Season == GrassSeason.Warm)
		{
			Assert.True(g.OptLow >= 20);
		}
		else
		{
			Assert.True(g.OptHigh <= 26);
		}
	}

	[Fact]
	public void For_zone_returns_suitable_grasses_first()
	{
		List<GrassSpecies> cfb = GrassLibrary.ForZone("Cfb");
		Assert.NotEmpty(cfb);
		Assert.Contains("Cfb", cfb[0].Zones);
		Assert.Equal(GrassLibrary.All.Count, GrassLibrary.ForZone("").Count);
		Assert.NotEmpty(GrassLibrary.ForZone("Af"));
		Assert.All(GrassLibrary.ForZone("Af").Take(3), (GrassSpecies g) => Assert.Equal(GrassSeason.Warm, g.Season));
	}

	[Theory]
	[InlineData("Cfb")]
	[InlineData("Af")]
	[InlineData("BSk")]
	[InlineData("Dfb")]
	[InlineData("Csa")]
	[InlineData("Cfa")]
	[InlineData("Aw")]
	[InlineData("ET")]
	[InlineData("")]
	public void Default_mix_is_valid_for_every_zone(string zone)
	{
		LawnMix m = LawnMix.DefaultFor(zone);
		Assert.Null(m.Validate());
		Assert.InRange(m.Parts.Count, 1, 3);
	}

	[Fact]
	public void Mix_validation_covers_every_error()
	{
		Assert.Contains("empty", new LawnMix().Validate());
		Assert.Contains("unknown grass", new LawnMix().Add("nothing", 100).Validate());
		Assert.Contains("twice", new LawnMix().Add("lolium-perenne", 50).Add("Lolium perenne", 50).Validate());
		Assert.Contains("negative", new LawnMix().Add("lolium-perenne", -10).Add("festuca-rubra", 110).Validate());
		Assert.Contains("add up to 90", new LawnMix().Add("lolium-perenne", 50).Add("festuca-rubra", 40).Validate());
		Assert.Null(new LawnMix().Add("lolium-perenne", 33.33).Add("festuca-rubra", 33.33).Add("poa-pratensis", 33.34).Validate());
	}

	[Fact]
	public void Normalised_mix_adds_up_to_100()
	{
		LawnMix m = new LawnMix().Add("lolium-perenne", 2).Add("festuca-rubra", 1);
		LawnMix n = m.Normalised();
		Assert.Equal(100.0, n.Parts.Sum((LawnMix.Part p) => p.Percent), 9);
		Assert.Equal(200.0 / 3.0, n.Parts[0].Percent, 9);
		LawnMix z = new LawnMix().Add("lolium-perenne", 0).Add("festuca-rubra", 0).Normalised();
		Assert.Equal(50.0, z.Parts[0].Percent);
	}

	[Fact]
	public void Mix_text_roundtrip_is_culture_invariant()
	{
		System.Globalization.CultureInfo old = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			LawnMix m = new LawnMix().Add("lolium-perenne", 62.5).Add("festuca-rubra", 37.5);
			Assert.Equal("lolium-perenne:62.5;festuca-rubra:37.5", m.ToText());
			LawnMix back = LawnMix.FromText(m.ToText());
			Assert.Equal(62.5, back.Parts[0].Percent);
			Assert.Throws<FormatException>(() => LawnMix.FromText("garbage"));
			Assert.Empty(LawnMix.FromText("").Parts);
		}
		finally
		{
			System.Globalization.CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Weighted_properties_use_the_shares()
	{
		LawnMix m = new LawnMix().Add("lolium-perenne", 75).Add("festuca-rubra", 25);
		Assert.Equal(0.75 * GrassLibrary.Get("lolium-perenne").Kc + 0.25 * GrassLibrary.Get("festuca-rubra").Kc, m.Weighted((GrassSpecies g) => g.Kc), 9);
		Rgb c = m.MeanColour();
		Assert.InRange(c.G, 100, 200);
	}
}

public class LawnCareTests
{
	private static LawnPlan Plan(string zone, double lat, IrrigationSystem irr = IrrigationSystem.None, double target = 1.0, string grass = "lolium-perenne", double mow = 40)
	{
		CareSettings care = new CareSettings();
		care.Irrigation = irr;
		care.IrrigationTarget = target;
		care.MowHeightMm = mow;
		return LawnCare.Plan(LawnMix.Single(grass), ClimatePresets.ForZone(zone, lat), care);
	}

	[Fact]
	public void Plan_has_twelve_consistent_months()
	{
		LawnPlan p = Plan("Cfb", 50);
		Assert.Equal(12, p.Months.Count);
		foreach (LawnMonth m in p.Months)
		{
			Assert.InRange(m.Greenness, 0, 1);
			Assert.InRange(m.WaterFactor, 0, 1);
			Assert.InRange(m.TempFactor, 0, 1);
			Assert.True(m.Et0Mm >= 0 && m.EtcMm >= 0 && m.EffectiveRainMm >= 0);
			Assert.True(m.EffectiveRainMm <= m.EtcMm + 1e-9);
			Assert.True(m.GrowthMm >= 0 && m.MowingsPerMonth >= 0);
		}
		Assert.Equal(Enumerable.Range(1, 12), p.Months.Select((LawnMonth m) => m.Month));
	}

	[Fact]
	public void Summer_needs_more_water_and_mowing_than_winter_in_the_north_and_the_reverse_in_the_south()
	{
		LawnPlan n = Plan("Cfb", 50);
		Assert.True(n.Months[6].EtcMm > 3 * n.Months[0].EtcMm);
		Assert.True(n.Months[5].MowingsPerMonth > n.Months[0].MowingsPerMonth);
		LawnPlan s = Plan("Cfb", -35);
		Assert.True(s.Months[0].EtcMm > 3 * s.Months[6].EtcMm);
	}

	[Fact]
	public void No_irrigation_means_no_water_drawn()
	{
		LawnPlan p = Plan("BSk", 40);
		Assert.Equal(0.0, p.AnnualIrrigationGrossMm);
		Assert.All(p.Months, (LawnMonth m) => Assert.Equal(0.0, m.IrrigationNetMm));
	}

	[Fact]
	public void Irrigation_gross_equals_net_over_efficiency_and_raises_greenness()
	{
		LawnPlan dry = Plan("BSk", 40);
		LawnPlan wet = Plan("BSk", 40, IrrigationSystem.Sprinkler, 1.0);
		for (int m = 0; m < 12; m++)
		{
			Assert.Equal(wet.Months[m].IrrigationNetMm / 0.75, wet.Months[m].IrrigationGrossMm, 9);
			Assert.True(wet.Months[m].Greenness >= dry.Months[m].Greenness - 1e-12);
		}
		Assert.True(wet.AnnualIrrigationGrossMm > 100);
		Assert.True(wet.Months[6].Greenness > dry.Months[6].Greenness + 0.1);
	}

	[Fact]
	public void Better_systems_use_less_water_for_the_same_result()
	{
		double hose = Plan("BSk", 40, IrrigationSystem.Hose, 1).AnnualIrrigationGrossMm;
		double spr = Plan("BSk", 40, IrrigationSystem.Sprinkler, 1).AnnualIrrigationGrossMm;
		double smart = Plan("BSk", 40, IrrigationSystem.Smart, 1).AnnualIrrigationGrossMm;
		double drip = Plan("BSk", 40, IrrigationSystem.Drip, 1).AnnualIrrigationGrossMm;
		Assert.True(hose > spr && spr > smart && smart > drip);
	}

	[Fact]
	public void Irrigation_target_scales_the_water_linearly()
	{
		double full = Plan("BSk", 40, IrrigationSystem.Drip, 1.0).AnnualIrrigationGrossMm;
		double half = Plan("BSk", 40, IrrigationSystem.Drip, 0.5).AnnualIrrigationGrossMm;
		Assert.Equal(full / 2, half, 6);
	}

	[Fact]
	public void Drought_tolerant_grass_stays_greener_without_water()
	{
		LawnPlan fine = Plan("BSk", 40, IrrigationSystem.None, 1, "agrostis-capillaris");
		LawnPlan buffalo = Plan("BSk", 40, IrrigationSystem.None, 1, "buchloe-dactyloides");
		Assert.True(buffalo.Months[6].WaterFactor > fine.Months[6].WaterFactor);
	}

	[Fact]
	public void Warm_season_grass_is_dormant_in_a_cold_winter_and_cool_grass_in_a_hot_summer()
	{
		LawnPlan bermuda = Plan("Dfb", 52, IrrigationSystem.None, 1, "cynodon-dactylon");
		Assert.True(bermuda.Months[0].TempFactor < 0.01);
		Assert.True(bermuda.Months[6].TempFactor > 0.0);
		LawnPlan poa = Plan("BWh", 25, IrrigationSystem.None, 1, "poa-pratensis");
		Assert.True(poa.Months[6].TempFactor < 0.35, "July factor " + poa.Months[6].TempFactor);
	}

	[Fact]
	public void Mowings_follow_the_one_third_rule()
	{
		CareSettings a = new CareSettings { MowHeightMm = 30 };
		CareSettings b = new CareSettings { MowHeightMm = 60 };
		LawnMix mix = LawnMix.Single("lolium-perenne");
		MonthlyClimate c = ClimatePresets.ForZone("Cfb", 50);
		LawnPlan pa = LawnCare.Plan(mix, c, a);
		LawnPlan pb = LawnCare.Plan(mix, c, b);
		Assert.InRange(pa.AnnualMowings / pb.AnnualMowings, 1.9, 2.1);
		Assert.InRange(pa.AnnualMowings, 15, 90);
	}

	[Fact]
	public void Taller_grass_needs_slightly_more_water()
	{
		Assert.True(Plan("Cfa", 40, IrrigationSystem.None, 1, "festuca-arundinacea", 90).AnnualDeficitMm > Plan("Cfa", 40, IrrigationSystem.None, 1, "festuca-arundinacea", 30).AnnualDeficitMm);
	}

	[Fact]
	public void Hot_wet_tropics_need_no_irrigation_in_a_normal_year()
	{
		LawnPlan p = Plan("Af", 1, IrrigationSystem.Sprinkler, 1, "axonopus-fissifolius");
		Assert.True(p.AnnualDeficitMm < 80, "deficit " + p.AnnualDeficitMm);
	}

	[Fact]
	public void Annual_water_volume_scales_with_area()
	{
		LawnPlan p = Plan("BSk", 40, IrrigationSystem.Sprinkler, 1);
		Assert.Equal(p.AnnualIrrigationGrossMm * 0.5, p.AnnualWaterM3(500), 9);
	}

	[Fact]
	public void Greenness_on_a_date_interpolates_between_months()
	{
		LawnPlan p = Plan("Cfb", 50);
		double jan = LawnCare.GreennessOn(p, new DateTime(2025, 1, 15));
		double jul = LawnCare.GreennessOn(p, new DateTime(2025, 7, 15));
		Assert.Equal(p.Months[0].Greenness, jan, 6);
		Assert.Equal(p.Months[6].Greenness, jul, 6);
		double mid = LawnCare.GreennessOn(p, new DateTime(2025, 1, 31));
		Assert.InRange(mid, Math.Min(p.Months[0].Greenness, p.Months[1].Greenness) - 1e-9, Math.Max(p.Months[0].Greenness, p.Months[1].Greenness) + 1e-9);
		double wrap = LawnCare.GreennessOn(p, new DateTime(2025, 12, 31));
		Assert.InRange(wrap, 0, 1);
		double prev = LawnCare.GreennessOn(p, new DateTime(2025, 1, 1));
		for (int d = 1; d < 365; d++)
		{
			double g = LawnCare.GreennessOn(p, new DateTime(2025, 1, 1).AddDays(d));
			Assert.True(Math.Abs(g - prev) < 0.06, "jump at day " + d);
			prev = g;
		}
	}

	[Fact]
	public void Invalid_inputs_are_rejected()
	{
		Assert.Throws<ArgumentException>(() => LawnCare.Plan(new LawnMix(), ClimatePresets.ForZone("Cfb", 50), new CareSettings()));
		MonthlyClimate bad = ClimatePresets.ForZone("Cfb", 50);
		bad.TmaxC[3] = bad.TminC[3] - 5;
		Assert.Throws<ArgumentException>(() => LawnCare.Plan(LawnMix.Single("lolium-perenne"), bad, new CareSettings()));
		MonthlyClimate nan = ClimatePresets.ForZone("Cfb", 50);
		nan.PrecipMm[0] = double.NaN;
		Assert.NotNull(nan.Validate());
		MonthlyClimate lat = ClimatePresets.ForZone("Cfb", 50);
		lat.Latitude = 95;
		Assert.NotNull(lat.Validate());
		MonthlyClimate shortC = new MonthlyClimate { TminC = new double[11], TmaxC = new double[12], PrecipMm = new double[12] };
		Assert.NotNull(shortC.Validate());
	}

	[Theory]
	[InlineData("lolium-perenne", 15, 24)]
	[InlineData("cynodon-dactylon", 25, 35)]
	public void Temperature_factor_is_one_inside_the_optimum_and_falls_off_outside(string id, double lo, double hi)
	{
		GrassSpecies g = GrassLibrary.Get(id);
		Assert.Equal(1.0, LawnCare.TempFactor(g, (lo + hi) / 2));
		Assert.Equal(1.0, LawnCare.TempFactor(g, lo));
		Assert.Equal(1.0, LawnCare.TempFactor(g, hi));
		Assert.True(LawnCare.TempFactor(g, lo - 5) < 1.0);
		Assert.True(LawnCare.TempFactor(g, hi + 5) < 1.0);
		Assert.Equal(0.0, LawnCare.TempFactor(g, lo - 30));
		Assert.Equal(0.0, LawnCare.TempFactor(g, hi + 30));
	}
}
