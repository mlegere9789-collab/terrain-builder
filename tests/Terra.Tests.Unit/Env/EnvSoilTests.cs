using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvSoilTests
{
	[Fact]
	public void EveryPointOfTheTextureTriangleHasExactlyOneOfTheTwelveClasses()
	{
		HashSet<string> seen = new HashSet<string>();
		int points = 0;
		for (int sand = 0; sand <= 100; sand++)
		{
			for (int clay = 0; sand + clay <= 100; clay++)
			{
				int silt = 100 - sand - clay;
				string t = SoilAnalysis.Texture(sand, silt, clay);
				Assert.True(SoilAnalysis.Textures.Contains(t), "no class for sand " + sand + " silt " + silt + " clay " + clay + ": '" + t + "'");
				seen.Add(t);
				points++;
			}
		}
		Assert.Equal(5151, points);
		Assert.Equal(12, seen.Count);
	}

	[Theory]
	[InlineData(92, 5, 3, "sand")]
	[InlineData(85, 8, 7, "loamy-sand")]
	[InlineData(65, 25, 10, "sandy-loam")]
	[InlineData(40, 40, 20, "loam")]
	[InlineData(20, 65, 15, "silt-loam")]
	[InlineData(5, 90, 5, "silt")]
	[InlineData(60, 10, 30, "sandy-clay-loam")]
	[InlineData(35, 30, 35, "clay-loam")]
	[InlineData(10, 55, 35, "silty-clay-loam")]
	[InlineData(50, 5, 45, "sandy-clay")]
	[InlineData(10, 45, 45, "silty-clay")]
	[InlineData(20, 20, 60, "clay")]
	public void TheClassIsTheOneOfTheUsdaTriangleAtItsCentre(double sand, double silt, double clay, string expected)
	{
		Assert.Equal(expected, SoilAnalysis.Texture(sand, silt, clay));
	}

	[Fact]
	public void TheSizesAreScaledToAddToOneHundred()
	{
		Assert.Equal(SoilAnalysis.Texture(40, 40, 20), SoilAnalysis.Texture(80, 80, 40));
		Assert.Equal(SoilAnalysis.Texture(40, 40, 20), SoilAnalysis.Texture(39, 39, 19.5));
	}

	[Theory]
	[InlineData(double.NaN, 1, 1)]
	[InlineData(1, double.NaN, 1)]
	[InlineData(1, 1, double.NaN)]
	[InlineData(-1, 1, 1)]
	[InlineData(0, 0, 0)]
	public void MissingOrImpossibleSizesGiveNoClass(double a, double b, double c)
	{
		Assert.Equal("", SoilAnalysis.Texture(a, b, c));
	}

	[Theory]
	[InlineData(3.0, "ultra-acid")]
	[InlineData(3.49, "ultra-acid")]
	[InlineData(3.5, "extremely-acid")]
	[InlineData(4.49, "extremely-acid")]
	[InlineData(4.5, "very-strongly-acid")]
	[InlineData(5.09, "very-strongly-acid")]
	[InlineData(5.1, "strongly-acid")]
	[InlineData(5.59, "strongly-acid")]
	[InlineData(5.6, "moderately-acid")]
	[InlineData(6.09, "moderately-acid")]
	[InlineData(6.1, "slightly-acid")]
	[InlineData(6.59, "slightly-acid")]
	[InlineData(6.6, "neutral")]
	[InlineData(7.0, "neutral")]
	[InlineData(7.39, "neutral")]
	[InlineData(7.4, "slightly-alkaline")]
	[InlineData(7.89, "slightly-alkaline")]
	[InlineData(7.9, "moderately-alkaline")]
	[InlineData(8.49, "moderately-alkaline")]
	[InlineData(8.5, "strongly-alkaline")]
	[InlineData(9.09, "strongly-alkaline")]
	[InlineData(9.1, "very-strongly-alkaline")]
	[InlineData(11.0, "very-strongly-alkaline")]
	public void TheAcidityClassesAreThoseOfTheUsdaSoilReactionTable(double ph, string cls)
	{
		Assert.Equal(cls, SoilAnalysis.PhClassOf(ph));
	}

	[Theory]
	[InlineData(0, "very-low")]
	[InlineData(4.99, "very-low")]
	[InlineData(5, "low")]
	[InlineData(9.99, "low")]
	[InlineData(10, "moderate")]
	[InlineData(19.99, "moderate")]
	[InlineData(20, "high")]
	[InlineData(39.99, "high")]
	[InlineData(40, "very-high")]
	[InlineData(300, "very-high")]
	public void TheOrganicCarbonClasses(double g, string cls)
	{
		Assert.Equal(cls, SoilAnalysis.CarbonClassOf(g));
		Assert.Equal("", SoilAnalysis.CarbonClassOf(double.NaN));
		Assert.Equal("", SoilAnalysis.PhClassOf(double.NaN));
	}

	[Fact]
	public void EveryTextureHasADrainageClassAndAHydrologicGroup()
	{
		foreach (string t in SoilAnalysis.Textures)
		{
			Assert.Contains(SoilAnalysis.DrainageOf(t), new[] { "excessive", "good", "moderate", "poor" });
			Assert.Contains(SoilAnalysis.HydrologicGroupOf(t), new[] { "A", "B", "C", "D" });
		}
		Assert.Equal("", SoilAnalysis.DrainageOf(""));
		Assert.Equal("", SoilAnalysis.HydrologicGroupOf("nonsense"));
	}

	[Fact]
	public void DrainageGetsSlowerAsTheSoilGetsFiner()
	{
		Assert.Equal("excessive", SoilAnalysis.DrainageOf("sand"));
		Assert.Equal("poor", SoilAnalysis.DrainageOf("clay"));
		Assert.Equal("A", SoilAnalysis.HydrologicGroupOf("sand"));
		Assert.Equal("D", SoilAnalysis.HydrologicGroupOf("clay"));
		Assert.Equal("B", SoilAnalysis.HydrologicGroupOf("loam"));
		Assert.Equal("C", SoilAnalysis.HydrologicGroupOf("sandy-clay-loam"));
	}

	public static IEnumerable<object[]> Places()
	{
		return Fx.Places.Select(p => new object[] { p.Name });
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheSummaryOfAFixtureGivesBackWhatWasPutInIt(string name)
	{
		FixturePlace p = Fx.Find(name);
		SoilSummary s = SoilAnalysis.Summarise(EnvApis.ParseSoil(Fx.SoilJson(p)));
		Assert.False(s.Empty);
		Assert.Equal(p.SandPct, s.SandPct, 4);
		Assert.Equal(p.SiltPct, s.SiltPct, 4);
		Assert.Equal(p.ClayPct, s.ClayPct, 4);
		Assert.Equal(p.Ph, s.Ph, 4);
		Assert.Equal(p.Soc, s.OrganicCarbonGkg, 4);
		Assert.Equal(1.35, s.BulkDensity, 1);
		Assert.True(s.SizesConsistent);
		Assert.Equal(SoilAnalysis.Texture(p.SandPct, p.SiltPct, p.ClayPct), s.Texture);
		Assert.NotEqual("", s.Texture);
		Assert.Equal(SoilAnalysis.PhClassOf(s.Ph), s.PhClass);
		Assert.Equal(SoilAnalysis.DrainageOf(s.Texture), s.Drainage);
	}

	[Fact]
	public void ASoilMapThatIsEmptyHereGivesAnEmptySummary()
	{
		SoilSummary s = SoilAnalysis.Summarise(EnvApis.ParseSoil(Fx.SoilJson(Fx.Find("Bern"), true)));
		Assert.True(s.Empty);
		Assert.Equal("", s.Texture);
		Assert.True(SoilAnalysis.Summarise(null).Empty);
	}

	[Fact]
	public void SizesThatDoNotAddUpAreFlagged()
	{
		SoilProfile p = new SoilProfile();
		foreach (string n in new[] { "sand", "silt", "clay" })
		{
			SoilProperty sp = new SoilProperty { Name = n };
			sp.Layers.Add(new SoilLayer { TopCm = 0, BottomCm = 30, Value = n == "sand" ? 20 : 10 });
			p.Properties.Add(sp);
		}
		SoilSummary s = SoilAnalysis.Summarise(p);
		Assert.False(s.SizesConsistent);
		Assert.NotEqual("", s.Texture);
	}
}
