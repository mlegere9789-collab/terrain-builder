using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m11 and m12: no latitude is assumed by the flora and plants libraries, and the season model is right across the equator: southern hemisphere reversed, no temperate leaf-off calendar near the equator (the assumption is reported), a dry season only from rainfall that is given.</summary>
[Collection("Localization")]
public sealed class SeasonLatitudeTests
{
	// labelled test-matrix cases (name, latitude)
	public static IEnumerable<object[]> Places()
	{
		yield return new object[] { "Nairobi", -1.29 };
		yield return new object[] { "Quito", -0.18 };
		yield return new object[] { "Singapore", 1.35 };
		yield return new object[] { "Valparaiso", -33.05 };
		yield return new object[] { "Utrecht", 52.09 };
		yield return new object[] { "Austin", 30.27 };
	}

	private static LeafState Oak(double lat, int month, MonthlyClimate climate = null)
	{
		return Seasons.StateOn(SpeciesLibrary.Get("quercus-robur"), new DateTime(2025, month, 15), lat, climate);
	}

	// illustrative monthly rainfall (mm, January to December), rounded from published normals: the numbers only need the right shape
	private static MonthlyClimate Rain(string zone, double lat, params double[] mm)
	{
		return new MonthlyClimate { TminC = Enumerable.Repeat(12.0, 12).ToArray(), TmaxC = Enumerable.Repeat(24.0, 12).ToArray(), PrecipMm = mm, Latitude = lat, Zone = zone };
	}

	[Theory]
	[InlineData("Nairobi", -1.29)]
	[InlineData("Quito", -0.18)]
	[InlineData("Singapore", 1.35)]
	public void AtTheEquatorATemperateDeciduousTreeIsInLeafInEveryMonthAndTheAssumptionIsRecorded(string place, double lat)
	{
		for (int m = 1; m <= 12; m++)
		{
			LeafState s = Oak(lat, m);
			Assert.True(s.Density == 1.0, place + " month " + m + " density " + s.Density);
			Assert.Equal(LeafPhase.Full, s.Phase);
			Assert.Equal(SeasonBasis.TropicalAllYear, s.Basis);
		}
	}

	[Fact]
	public void SouthOfTheEquatorTheSeasonsAreThoseOfTheSouthernHemisphereAndAreInAntiphaseWithTheNorth()
	{
		// Valparaiso (south) and Utrecht (north): bare in their own winters, full in their own summers
		Assert.True(Oak(-33.05, 7).Density <= 0.05, "Valparaiso July " + Oak(-33.05, 7).Density);
		Assert.True(Oak(-33.05, 1).Density == 1.0);
		Assert.True(Oak(52.09, 1).Density <= 0.05, "Utrecht January " + Oak(52.09, 1).Density);
		Assert.True(Oak(52.09, 7).Density == 1.0);
		// Austin (30 degrees north): bare in January, full in July, never mistaken for the tropics
		Assert.True(Oak(30.27, 1).Density <= 0.05);
		Assert.True(Oak(30.27, 7).Density == 1.0);
		Assert.Equal(SeasonBasis.Temperate, Oak(30.27, 7).Basis);
		Assert.Equal(SeasonBasis.Temperate, Oak(-33.05, 7).Basis);
		// six months apart the same leaf state: the southern calendar is the northern one shifted by half a year
		for (int m = 1; m <= 12; m++)
		{
			int other = (m + 5) % 12 + 1;
			double north = Oak(40.0, m).Density;
			double south = Oak(-40.0, other).Density;
			Assert.True(Math.Abs(north - south) < 0.2, "month " + m + " north " + north + " south(" + other + ") " + south);
		}
	}

	[Fact]
	public void MovingAModelAcrossTheEquatorChangesNothingAndNothingJumpsWithLatitude()
	{
		for (int m = 1; m <= 12; m++)
		{
			Assert.Equal(Oak(0.0001, m).Density, Oak(-0.0001, m).Density, 9);
			Assert.Equal(Oak(0.0001, m).Flower, Oak(-0.0001, m).Flower, 9);
			Assert.Equal(Oak(0.0001, m).Fruit, Oak(-0.0001, m).Fruit, 9);
			Assert.Equal(Oak(0.0001, m).Phase, Oak(-0.0001, m).Phase);
			// a step of half a degree anywhere between -25 and 25 degrees moves the state by a small amount only
			double prev = Oak(-25.0, m).Density;
			for (double lat = -24.5; lat <= 25.0; lat += 0.5)
			{
				double now = Oak(lat, m).Density;
				Assert.True(Math.Abs(now - prev) < 0.13, "month " + m + " lat " + lat + ": " + prev + " -> " + now);
				prev = now;
			}
		}
		// every species, every month, a metre of latitude: no jump over the equator
		foreach (TreeSpecies sp in SpeciesLibrary.All)
		{
			for (int m = 1; m <= 12; m++)
			{
				LeafState a = Seasons.StateOn(sp, new DateTime(2025, m, 15), 0.00001);
				LeafState b = Seasons.StateOn(sp, new DateTime(2025, m, 15), -0.00001);
				Assert.True(Math.Abs(a.Density - b.Density) < 1e-6, sp.Id + " " + m);
				Assert.True(Math.Abs(a.Flower - b.Flower) < 1e-6, sp.Id + " flower " + m);
			}
		}
	}

	[Fact]
	public void ADrySeasonComesOnlyFromRainfallThatIsGiven()
	{
		MonthlyClimate nairobi = Rain("Cwb", -1.29, 64, 56, 94, 211, 158, 35, 18, 21, 31, 55, 150, 96);
		MonthlyClimate quito = Rain("Cfb", -0.18, 120, 135, 165, 175, 130, 55, 25, 25, 70, 125, 140, 130);
		MonthlyClimate singapore = Rain("Af", 1.35, 243, 160, 170, 170, 170, 140, 150, 145, 145, 170, 250, 320);
		Assert.True(Oak(-1.29, 7, nairobi).Density < 0.2, "Nairobi July " + Oak(-1.29, 7, nairobi).Density);
		Assert.True(Oak(-1.29, 4, nairobi).Density == 1.0, "Nairobi April");
		Assert.Equal(SeasonBasis.TropicalDrySeason, Oak(-1.29, 7, nairobi).Basis);
		Assert.True(Oak(-0.18, 7, quito).Density < 0.2, "Quito July " + Oak(-0.18, 7, quito).Density);
		Assert.True(Oak(-0.18, 3, quito).Density == 1.0);
		for (int m = 1; m <= 12; m++)
		{
			Assert.True(Oak(1.35, m, singapore).Density == 1.0, "Singapore month " + m);
		}
		// the dry months of the data, not a calendar: shifting the rain by half a year shifts the leaf-off with it
		MonthlyClimate shifted = Rain("Cwb", -1.29, nairobi.PrecipMm.Skip(6).Concat(nairobi.PrecipMm.Take(6)).ToArray());
		Assert.True(Oak(-1.29, 1, shifted).Density < 0.2, "shifted January");
		Assert.True(Oak(-1.29, 7, shifted).Density == 1.0 || Oak(-1.29, 7, shifted).Density > 0.7);
		// a semi-evergreen tree keeps more of its crown, an evergreen all of it
		TreeSpecies semi = SpeciesLibrary.All.First(s => s.Phen == Phenology.SemiEvergreen);
		TreeSpecies ever = SpeciesLibrary.All.First(s => s.Phen == Phenology.Evergreen);
		double semiJul = Seasons.StateOn(semi, new DateTime(2025, 7, 15), -1.29, nairobi).Density;
		Assert.InRange(semiJul, 0.5, 0.7);
		Assert.Equal(1.0, Seasons.StateOn(ever, new DateTime(2025, 7, 15), -1.29, nairobi).Density);
	}

	[Fact]
	public void ATreeWithItsOwnDrySeasonKeepsItAwayFromTheEquatorAndIsInLeafAtTheEquatorWithoutRain()
	{
		TreeSpecies teak = SpeciesLibrary.Get("tectona-grandis");
		double min12 = Enumerable.Range(1, 12).Min(m => Seasons.StateOn(teak, new DateTime(2025, m, 15), 12.0).Density);
		Assert.True(min12 < 0.2, "teak at 12 degrees keeps its dry season: " + min12);
		for (int m = 1; m <= 12; m++)
		{
			Assert.Equal(1.0, Seasons.StateOn(teak, new DateTime(2025, m, 15), 0.0).Density);
		}
		// in the southern hemisphere the same dry season is half a year apart
		double northJan = Seasons.StateOn(teak, new DateTime(2025, 1, 20), 15.0).Density;
		double southJul = Seasons.StateOn(teak, new DateTime(2025, 7, 20), -15.0).Density;
		Assert.True(Math.Abs(northJan - southJul) < 0.15, northJan + " vs " + southJul);
	}

	[Fact]
	public void ThePlantsModuleUsesTheSameModelSoTheTwoModulesAgree()
	{
		PlantSpecies oak = PlantLibrary.All.First(p => p.FloraId == "quercus-robur");
		ISiteClimate singapore = new KoppenPresetClimate("Af", 1.35);
		ISiteClimate utrecht = new KoppenPresetClimate("Cfb", 52.09);
		ISiteClimate valparaiso = new KoppenPresetClimate("Csb", -33.05);
		for (int m = 1; m <= 12; m++)
		{
			Assert.True(PlantSeasons.StateOn(oak, singapore, new DateTime(2025, m, 15)).Density == 1.0, "Singapore " + m);
		}
		Assert.True(PlantSeasons.StateOn(oak, utrecht, new DateTime(2025, 1, 15)).Density <= 0.05);
		Assert.True(PlantSeasons.StateOn(oak, valparaiso, new DateTime(2025, 7, 15)).Density <= 0.05);
		Assert.True(PlantSeasons.StateOn(oak, valparaiso, new DateTime(2025, 1, 15)).Density == 1.0);
	}

	[Fact]
	public void TheBlockPlannerSaysWhichCalendarItUsedWhenItIsNotTheTemperateOne()
	{
		List<PlantRequest> reqs = new List<PlantRequest> { new PlantRequest { SpeciesId = "quercus-robur", Height = 12.0 } };
		BlockPlan tropics = BlockPlanner.Plan(reqs, new BlockSettings { Latitude = 1.35, Date = new DateTime(2025, 1, 15) });
		Msg m1 = Assert.Single(tropics.Messages);
		Assert.Equal("I1406", m1.Code);
		Assert.Contains("1.35", m1.Text);
		BlockPlan rainy = BlockPlanner.Plan(reqs, new BlockSettings { Latitude = -1.29, Date = new DateTime(2025, 7, 15), Climate = Rain("Cwb", -1.29, 64, 56, 94, 211, 158, 35, 18, 21, 31, 55, 150, 96) });
		Assert.Equal("I1407", Assert.Single(rainy.Messages).Code);
		BlockPlan cold = BlockPlanner.Plan(reqs, new BlockSettings { Latitude = 52.09, Date = new DateTime(2025, 1, 15) });
		Assert.Empty(cold.Messages);
		bool was = Localization.French;
		try
		{
			Localization.French = true;
			Assert.Contains("garde ses feuilles toute l'année", m1.ToString());
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void NoLatitudeIsAssumedAnyMore()
	{
		Assert.True(double.IsNaN(new TreeSpec().Latitude));
		Assert.True(double.IsNaN(new BlockSettings().Latitude));
		Assert.True(double.IsNaN(new LawnSpec().Latitude));
		Assert.True(double.IsNaN(new PlantingInput().Latitude));
		Assert.True(double.IsNaN(new PlantGenSpec().Latitude));
		TerraException tree = Assert.Throws<TerraException>(() => TreeGenerator.Generate(new TreeSpec { Height = 8 }));
		Assert.Equal("E1405", tree.Msg.Code);
		TerraException blocks = Assert.Throws<TerraException>(() => BlockPlanner.Plan(new[] { new PlantRequest { SpeciesId = "quercus-robur", Height = 8 } }, new BlockSettings()));
		Assert.Equal("E1405", blocks.Msg.Code);
		TerraException lawn = Assert.Throws<TerraException>(() => LawnBuilder.Build(new LawnSpec { Outer = new List<Vec2> { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) }, Mix = LawnMix.Single("lolium-perenne"), MaxEdge = 3 }));
		Assert.Equal("E1405", lawn.Msg.Code);
		// a forced state, or a zone given for the lawn, needs no latitude
		TreeGenerator.Generate(new TreeSpec { Height = 8, StateOverride = Seasons.StateOn(SpeciesLibrary.Get("quercus-robur"), new DateTime(2025, 7, 1), 50), Lod = TreeLod.Proxy });
		Assert.NotNull(LawnBuilder.Build(new LawnSpec { Outer = new List<Vec2> { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) }, Mix = LawnMix.Single("lolium-perenne"), MaxEdge = 3, Zone = "Cfb" }));
		Assert.Throws<ArgumentOutOfRangeException>(() => Seasons.StateOn(SpeciesLibrary.Get("quercus-robur"), new DateTime(2025, 7, 1), double.NaN));
		Assert.Throws<ArgumentOutOfRangeException>(() => Seasons.StateOn(SpeciesLibrary.Get("quercus-robur"), new DateTime(2025, 7, 1), 91.0));
		// the plants module: a climate class is needed or a latitude
		Assert.Equal("E1340", Assert.Throws<TerraException>(() => new KoppenPresetClimate("", double.NaN)).Msg.Code);
		Assert.Equal("E1340", Assert.Throws<TerraException>(() => new ExplicitZoneClimate(8, "", double.NaN)).Msg.Code);
		Assert.NotNull(new KoppenPresetClimate("Cfb", double.NaN));
		Assert.Equal("", FloraSite.Zone("", double.NaN));
		// in French too
		bool was = Localization.French;
		try
		{
			Localization.French = true;
			Assert.Contains("latitude du site n'est pas connue", tree.Msg.ToString());
			Assert.Contains("latitude du site n'est pas connue", PlantsMessages.NoLatitude().ToString());
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void TheSourcesNoLongerHoldADefaultLatitude()
	{
		string root = Terra.Tests.Ux.RepoRoot.Path;
		foreach (string f in new[] { "src/Terra.Flora/Terra.Flora/TreeGenerator.cs", "src/Terra.Flora/Terra.Flora/Lawn.cs", "src/Terra.Flora/Terra.Flora/Blocks.cs", "src/Terra.Flora/Terra.Flora/Planting.cs", "src/Terra.Plants/Terra.Plants/PlantMesh.cs", "src/Terra.Plants/Terra.Plants/SiteClimate.cs", "src/Terra.Flora/Terra.Flora/Units.cs" })
		{
			string text = System.IO.File.ReadAllText(System.IO.Path.Combine(root, f));
			Assert.DoesNotContain("Latitude = 47.0", text);
			Assert.DoesNotContain("Latitude = 45.0", text);
			Assert.DoesNotContain(": 45.0)", text);
		}
	}
}
