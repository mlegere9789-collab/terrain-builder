using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvHazardsTests
{
	[Theory]
	[InlineData(0, 0, 0, 0, 0)]
	[InlineData(0, 0, 90, 0, 10007.54)]
	[InlineData(0, 0, 0, 90, 10007.54)]
	[InlineData(0, 0, 0, 180, 20015.09)]
	[InlineData(52.09, 5.12, 52.09, 5.12, 0)]
	[InlineData(35.0, 179.5, 35.0, -179.5, 91.1)]
	[InlineData(-33.04, -71.62, -33.45, -70.66, 100.4)]
	[InlineData(90, 0, -90, 0, 20015.09)]
	public void TheDistanceIsTheGreatCircleOnTheMeanEarth(double la1, double lo1, double la2, double lo2, double km)
	{
		Assert.InRange(Math.Abs(HazardAnalysis.DistanceKm(la1, lo1, la2, lo2) - km), 0, km * 0.01 + 0.2);
		Assert.Equal(HazardAnalysis.DistanceKm(la1, lo1, la2, lo2), HazardAnalysis.DistanceKm(la2, lo2, la1, lo1), 9);
	}

	[Fact]
	public void TheDistanceCrossesTheAntimeridianTheShortWay()
	{
		Assert.True(HazardAnalysis.DistanceKm(-17.7, 178.0, -17.7, -179.9) < 250);
	}

	private static QuakeEvent Q(double mag, double lat, double lon, int day = 1)
	{
		return new QuakeEvent { Magnitude = mag, Latitude = lat, Longitude = lon, TimeUtc = new DateTime(2010, 1, day, 0, 0, 0, DateTimeKind.Utc), Place = "x" };
	}

	[Fact]
	public void TheSummaryKeepsOnlyEventsInsideTheRadiusAndAboveTheMagnitude()
	{
		EnvPlace p = new EnvPlace { Latitude = 35, Longitude = 135 };
		List<QuakeEvent> list = new List<QuakeEvent> { Q(5.0, 35.2, 135), Q(6.2, 35, 135.5), Q(4.4, 35, 135.1), Q(7.1, 40, 135), Q(4.5, 35, 135.9) };
		SeismicSummary s = HazardAnalysis.Seismic(p, list, 100, 4.5, 30, false);
		Assert.Equal(3, s.Count);
		Assert.Equal(6.2, s.MaxMagnitude);
		Assert.Equal(6.2, s.Strongest.Magnitude);
		Assert.Equal(1, s.Count6);
		Assert.Equal(0, s.Count7);
		Assert.Equal(5.0, s.Nearest.Magnitude);
		Assert.InRange(s.Nearest.DistanceKm, 21, 23);
		Assert.All(list, q => Assert.True(q.DistanceKm >= 0));
	}

	[Fact]
	public void ThePickOfTheStrongestAndTheNearestIsDeterministicOnTies()
	{
		EnvPlace p = new EnvPlace { Latitude = 0, Longitude = 0 };
		List<QuakeEvent> a = new List<QuakeEvent> { Q(6, 0.1, 0, 3), Q(6, 0, 0.1, 1), Q(6, 0.1, 0, 2) };
		List<QuakeEvent> b = new List<QuakeEvent>(a.AsEnumerable().Reverse());
		SeismicSummary s1 = HazardAnalysis.Seismic(p, a, 100, 4.5, 30, false);
		SeismicSummary s2 = HazardAnalysis.Seismic(p, b, 100, 4.5, 30, false);
		Assert.Equal(s1.Strongest.TimeUtc, s2.Strongest.TimeUtc);
		Assert.Equal(s1.Nearest.TimeUtc, s2.Nearest.TimeUtc);
	}

	[Fact]
	public void NoEventsMeansNoMaximum()
	{
		SeismicSummary s = HazardAnalysis.Seismic(new EnvPlace { Latitude = 1, Longitude = 1 }, new List<QuakeEvent>(), 100, 4.5, 30, false);
		Assert.Equal(0, s.Count);
		Assert.True(double.IsNaN(s.MaxMagnitude));
		Assert.Null(s.Strongest);
		Assert.Equal(HazardLevel.None, HazardAnalysis.SeismicLevel(s));
	}

	[Theory]
	[InlineData(0, 0.0, HazardLevel.None)]
	[InlineData(1, 4.5, HazardLevel.Low)]
	[InlineData(19, 5.9, HazardLevel.Low)]
	[InlineData(20, 4.6, HazardLevel.Moderate)]
	[InlineData(3, 6.0, HazardLevel.Moderate)]
	[InlineData(99, 6.9, HazardLevel.Moderate)]
	[InlineData(100, 5.0, HazardLevel.High)]
	[InlineData(2, 7.0, HazardLevel.High)]
	[InlineData(1, 9.1, HazardLevel.High)]
	public void TheSeismicLevelFollowsCountAndMagnitude(int count, double max, HazardLevel level)
	{
		SeismicSummary s = new SeismicSummary { Count = count, MaxMagnitude = count == 0 ? double.NaN : max };
		Assert.Equal(level, HazardAnalysis.SeismicLevel(s));
	}

	[Theory]
	[InlineData(double.NaN, HazardLevel.None)]
	[InlineData(0.0, HazardLevel.None)]
	[InlineData(0.99, HazardLevel.None)]
	[InlineData(1.0, HazardLevel.Low)]
	[InlineData(9.99, HazardLevel.Low)]
	[InlineData(10.0, HazardLevel.Moderate)]
	[InlineData(29.99, HazardLevel.Moderate)]
	[InlineData(30.0, HazardLevel.High)]
	[InlineData(120.0, HazardLevel.High)]
	public void TheHeatLevel(double days, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.HeatLevel(days));
	}

	[Theory]
	[InlineData(double.NaN, -5, HazardLevel.None)]
	[InlineData(0.5, -30, HazardLevel.None)]
	[InlineData(1, -9.9, HazardLevel.Low)]
	[InlineData(40, -5, HazardLevel.Low)]
	[InlineData(40, -10, HazardLevel.Moderate)]
	[InlineData(100, -24.9, HazardLevel.Moderate)]
	[InlineData(100, -25, HazardLevel.High)]
	[InlineData(200, -40, HazardLevel.High)]
	public void TheColdLevel(double frostDays, double annualMin, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.ColdLevel(frostDays, annualMin));
	}

	[Theory]
	[InlineData(double.NaN, HazardLevel.None)]
	[InlineData(39.9, HazardLevel.None)]
	[InlineData(40, HazardLevel.Low)]
	[InlineData(74.9, HazardLevel.Low)]
	[InlineData(75, HazardLevel.Moderate)]
	[InlineData(149.9, HazardLevel.Moderate)]
	[InlineData(150, HazardLevel.High)]
	[InlineData(400, HazardLevel.High)]
	public void TheRainLevel(double mm, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.RainLevel(mm));
	}

	[Theory]
	[InlineData(double.NaN, HazardLevel.None)]
	[InlineData(17.1, HazardLevel.None)]
	[InlineData(17.2, HazardLevel.Low)]
	[InlineData(24.4, HazardLevel.Low)]
	[InlineData(24.5, HazardLevel.Moderate)]
	[InlineData(32.6, HazardLevel.Moderate)]
	[InlineData(32.7, HazardLevel.High)]
	[InlineData(60, HazardLevel.High)]
	public void TheWindLevel(double gust, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.WindLevel(gust));
	}

	[Theory]
	[InlineData(0, HazardLevel.None)]
	[InlineData(2, HazardLevel.None)]
	[InlineData(3, HazardLevel.Low)]
	[InlineData(4, HazardLevel.Low)]
	[InlineData(5, HazardLevel.Moderate)]
	[InlineData(7, HazardLevel.Moderate)]
	[InlineData(8, HazardLevel.High)]
	[InlineData(12, HazardLevel.High)]
	public void TheDroughtLevel(int dryMonths, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.DroughtLevel(dryMonths));
	}

	[Theory]
	[InlineData(double.NaN, HazardLevel.None)]
	[InlineData(-3, HazardLevel.Moderate)]
	[InlineData(5, HazardLevel.Moderate)]
	[InlineData(5.1, HazardLevel.Low)]
	[InlineData(10, HazardLevel.Low)]
	[InlineData(10.1, HazardLevel.None)]
	[InlineData(1661, HazardLevel.None)]
	public void ALowSiteIsWorthCheckingButNeverMoreThanModerate(double elevation, HazardLevel level)
	{
		Assert.Equal(level, HazardAnalysis.LowlandLevel(elevation));
		Assert.True(HazardAnalysis.LowlandLevel(elevation) <= HazardLevel.Moderate);
	}

	[Fact]
	public void WithNoDataEveryHazardIsListedAsNotAssessed_ExceptTheOnesTheElevationAnswers()
	{
		List<HazardItem> items = HazardAnalysis.Assess(null, null, double.NaN);
		Assert.Equal(new[] { "seismic", "heat", "cold", "rain", "wind", "drought", "lowland" }, items.Select(i => i.Id));
		Assert.All(items, i => Assert.False(i.Assessed));
		List<HazardItem> withElev = HazardAnalysis.Assess(null, null, 3.0);
		Assert.True(withElev.Single(i => i.Id == "lowland").Assessed);
		Assert.Equal(HazardLevel.Moderate, withElev.Single(i => i.Id == "lowland").Level);
		Assert.Equal(6, withElev.Count(i => !i.Assessed));
	}

	[Fact]
	public void WithClimateAndQuakesEverythingIsAssessedAndCarriesItsFigures()
	{
		FixturePlace p = Fx.Find("Cairo");
		ClimateNormals c = ClimateAnalysis.Compute(EnvApis.ParseArchive(Fx.ArchiveJson(p, 2016, 2025)), p.Lat, 18);
		SeismicSummary s = HazardAnalysis.Seismic(new EnvPlace { Latitude = p.Lat, Longitude = p.Lon }, EnvApis.ParseQuakes(Fx.QuakeJson(p, 8, 6.1)), 100, 4.5, 30, false);
		List<HazardItem> items = HazardAnalysis.Assess(s, c, p.ElevationM);
		Assert.All(items, i => Assert.True(i.Assessed, i.Id));
		HazardItem q = items.Single(i => i.Id == "seismic");
		Assert.Equal(HazardLevel.Moderate, q.Level);
		Assert.Equal("8", q.Facts[0]);
		Assert.Equal(6, q.Facts.Count);
		Assert.Equal("usgs-earthquakes", q.Basis);
		Assert.Equal("derived", items.Single(i => i.Id == "lowland").Basis);
		Assert.Equal(HazardAnalysis.DroughtLevel(c.PrecipMm.Count(v => v < 30)), items.Single(i => i.Id == "drought").Level);
		Assert.Equal(HazardAnalysis.WindLevel(c.Gustiest.Value), items.Single(i => i.Id == "wind").Level);
		Assert.Equal(HazardAnalysis.HeatLevel(c.HotDays35), items.Single(i => i.Id == "heat").Level);
		Assert.Equal(HazardAnalysis.RainLevel(c.Wettest.Value), items.Single(i => i.Id == "rain").Level);
		Assert.All(items.SelectMany(i => i.Facts), f => Assert.DoesNotContain(",", f));
	}

	[Fact]
	public void ADesertIsDryAndAColdSiteHasFrost()
	{
		FixturePlace cairo = Fx.Find("Cairo");
		ClimateNormals dry = ClimateAnalysis.Compute(EnvApis.ParseArchive(Fx.ArchiveJson(cairo, 2016, 2025)), cairo.Lat, 18);
		Assert.Equal(HazardLevel.High, HazardAnalysis.Assess(null, dry, 20).Single(i => i.Id == "drought").Level);
		FixturePlace ub = Fx.Find("Ulaanbaatar");
		ClimateNormals cold = ClimateAnalysis.Compute(EnvApis.ParseArchive(Fx.ArchiveJson(ub, 2016, 2025)), ub.Lat, 18);
		HazardItem h = HazardAnalysis.Assess(null, cold, 1350).Single(i => i.Id == "cold");
		Assert.Equal(HazardLevel.High, h.Level);
		Assert.True(cold.AnnualMinMeanC <= -25.0);
		FixturePlace bern = Fx.Find("Bern");
		ClimateNormals mild = ClimateAnalysis.Compute(EnvApis.ParseArchive(Fx.ArchiveJson(bern, 2016, 2025)), bern.Lat, 18);
		Assert.Equal(HazardLevel.Low, HazardAnalysis.Assess(null, mild, 540).Single(i => i.Id == "cold").Level);
	}
}
