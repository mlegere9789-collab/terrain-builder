using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvClimateTests
{
	private static ClimateNormals Normals(FixturePlace p, int first = 2016, int last = 2025, double baseT = 18.0, Func<DateTime, int, bool> missing = null)
	{
		ClimateDaily d = EnvApis.ParseArchive(Fx.ArchiveJson(p, first, last, missing));
		return ClimateAnalysis.Compute(d, p.Lat, baseT);
	}

	private static readonly Dictionary<string, ClimateNormals> Cache = new Dictionary<string, ClimateNormals>();

	private static ClimateNormals Of(string name)
	{
		lock (Cache)
		{
			if (!Cache.TryGetValue(name, out ClimateNormals n))
			{
				n = Normals(Fx.Find(name));
				Cache[name] = n;
			}
			return n;
		}
	}

	public static IEnumerable<object[]> Places()
	{
		return Fx.Places.Select(p => new object[] { p.Name });
	}

	// ---------------------------------------------------------------- the matrix: every place of the fixtures (labelled test cases, none is a default)
	[Theory]
	[MemberData(nameof(Places))]
	public void TheKoppenClassIsTheOneTheFixtureWasBuiltFor(string name)
	{
		FixturePlace p = Fx.Find(name);
		Assert.Equal(p.ExpectedKoppen, Of(name).Koppen);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheMonthlyMeanTemperatureFollowsTheAnalyticCurve(string name)
	{
		FixturePlace p = Fx.Find(name);
		ClimateNormals c = Of(name);
		for (int m = 0; m < 12; m++)
		{
			double expected = Enumerable.Range(1, DateTime.DaysInMonth(2021, m + 1)).Average(day => Enumerable.Range(2016, 10).Average(y => p.Tmean(new DateTime(y, m + 1, Math.Min(day, DateTime.DaysInMonth(y, m + 1))))));
			Assert.InRange(Math.Abs(expected - c.TmeanC[m]), 0.0, 0.12);
			Assert.Equal(c.TmeanC[m] + p.Diurnal / 2.0, c.TmaxC[m], 1);
			Assert.Equal(c.TmeanC[m] - p.Diurnal / 2.0, c.TminC[m], 1);
		}
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheAnnualRainIsTheFixturesAnnualRain(string name)
	{
		FixturePlace p = Fx.Find(name);
		ClimateNormals c = Of(name);
		Assert.InRange(Math.Abs(p.AnnualRain - c.PrecipAnnualMm), 0.0, 12.0);
		Assert.Equal(c.PrecipMm.Sum(), c.PrecipAnnualMm, 6);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheWarmestMonthIsInSummerOfTheHemisphereOfThePlace(string name)
	{
		FixturePlace p = Fx.Find(name);
		ClimateNormals c = Of(name);
		int warm = Array.IndexOf(c.TmeanC, c.TmeanC.Max());
		if (p.AmpT < 3)
		{
			return;
		}
		if (p.South)
		{
			Assert.True(warm == 11 || warm == 0 || warm == 1, name + " warmest month " + warm);
		}
		else
		{
			Assert.InRange(warm, 5, 7);
		}
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheWindRoseSumsToOneAndPointsWhereTheFixtureBlowsFrom(string name)
	{
		FixturePlace p = Fx.Find(name);
		ClimateNormals c = Of(name);
		Assert.Equal(1.0, c.WindRose.Sum(), 9);
		Assert.Equal(ClimateAnalysis.SectorOf(p.WindFromDeg), c.PrevailingSector);
		Assert.True(c.WindRose.All(v => v >= 0));
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheHardinessZoneMatchesTheYearlyMinimum(string name)
	{
		ClimateNormals c = Of(name);
		Assert.Equal(ClimateAnalysis.HardinessZone(c.AnnualMinMeanC), c.HardinessZone);
		Assert.Matches("^(1[0-3]|[1-9])[ab]$", c.HardinessZone);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void EveryDerivedNumberIsFiniteAndSensible(string name)
	{
		ClimateNormals c = Of(name);
		Assert.Equal(2016, c.FirstYear);
		Assert.Equal(2025, c.LastYear);
		Assert.Equal(10, c.Years);
		Assert.All(c.TmeanC.Concat(c.PrecipMm).Concat(c.WetDays).Concat(c.WindMs).Concat(c.SolarKwhM2Day).Concat(c.HeatingDegreeDays).Concat(c.CoolingDegreeDays), v => Assert.False(double.IsNaN(v) || double.IsInfinity(v)));
		Assert.InRange(c.FrostDays, 0, 366);
		Assert.InRange(c.GrowingDays, 0, 366);
		Assert.True(c.HotDays35 <= c.HotDays30);
		Assert.True(c.IceDays <= c.FrostDays);
		Assert.True(c.Hottest.Value >= c.TmaxC.Max());
		Assert.True(c.Coldest.Value <= c.TminC.Min());
		Assert.Matches("^20(1[6-9]|2[0-5])-\\d\\d-\\d\\d$", c.Hottest.Date);
	}

	// ---------------------------------------------------------------- counts checked by brute force on the same series
	[Fact]
	public void DegreeDaysAndCountsEqualABruteForceOnTheDailySeries()
	{
		FixturePlace p = Fx.Find("Austin");
		ClimateDaily d = EnvApis.ParseArchive(Fx.ArchiveJson(p, 2016, 2025));
		ClimateNormals c = ClimateAnalysis.Compute(d, p.Lat, 18.0);
		double hdd = 0, cdd = 0; int frost = 0, h30 = 0, h35 = 0, grow = 0, heavy20 = 0;
		for (int i = 0; i < d.Count; i++)
		{
			double tm = (d.TmaxC[i] + d.TminC[i]) / 2.0;
			hdd += Math.Max(0, 18.0 - tm);
			cdd += Math.Max(0, tm - 18.0);
			if (d.TminC[i] < 0) frost++;
			if (d.TmaxC[i] >= 30) h30++;
			if (d.TmaxC[i] >= 35) h35++;
			if (tm >= 5) grow++;
			if (d.PrecipMm[i] >= 20) heavy20++;
		}
		Assert.Equal(hdd / 10.0, c.HeatingDegreeDaysYear, 0);
		Assert.Equal(cdd / 10.0, c.CoolingDegreeDaysYear, 0);
		Assert.Equal(frost / 10.0, c.FrostDays, 6);
		Assert.Equal(h30 / 10.0, c.HotDays30, 6);
		Assert.Equal(h35 / 10.0, c.HotDays35, 6);
		Assert.Equal(grow / 10.0, c.GrowingDays, 6);
		Assert.Equal(heavy20 / 10.0, c.HeavyRainDays20, 6);
	}

	[Theory]
	[InlineData(15.5)]
	[InlineData(18.0)]
	[InlineData(18.3)]
	[InlineData(22.0)]
	public void TheBaseTemperatureMovesHeatingAndCoolingAgainstEachOther(double baseT)
	{
		FixturePlace p = Fx.Find("Utrecht");
		ClimateNormals c = Normals(p, 2020, 2022, baseT);
		ClimateNormals c0 = Normals(p, 2020, 2022, 18.0);
		Assert.Equal(baseT, c.BaseTempC);
		if (baseT > 18.0) { Assert.True(c.HeatingDegreeDaysYear > c0.HeatingDegreeDaysYear); Assert.True(c.CoolingDegreeDaysYear <= c0.CoolingDegreeDaysYear); }
		if (baseT < 18.0) { Assert.True(c.HeatingDegreeDaysYear < c0.HeatingDegreeDaysYear); Assert.True(c.CoolingDegreeDaysYear >= c0.CoolingDegreeDaysYear); }
		Assert.InRange(Math.Abs(c.HeatingDegreeDaysYear - c.CoolingDegreeDaysYear - c.TmeanC.Zip(Enumerable.Range(1, 12), (t, m) => (baseT - t) * (m == 2 ? 28.25 : DateTime.DaysInMonth(2001, m))).Sum()), 0.0, 3.5);
	}

	[Fact]
	public void TheExtremesCarryTheirDates()
	{
		FixturePlace p = Fx.Find("Cairo");
		ClimateDaily d = EnvApis.ParseArchive(Fx.ArchiveJson(p, 2016, 2025));
		ClimateNormals c = ClimateAnalysis.Compute(d, p.Lat, 18);
		int iMax = Array.IndexOf(d.TmaxC, d.TmaxC.Max());
		Assert.Equal(d.TmaxC.Max(), c.Hottest.Value);
		Assert.True(d.Dates.Where((x, i) => d.TmaxC[i] == c.Hottest.Value).Select(x => x.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Contains(c.Hottest.Date));
		Assert.Equal(d.PrecipMm.Max(), c.Wettest.Value);
		Assert.Equal(d.GustMaxMs.Max(), c.Gustiest.Value);
		Assert.Equal(d.TminC.Min(), c.Coldest.Value);
		Assert.True(iMax >= 0);
	}

	[Fact]
	public void SolarEnergyIsMegajoulesConvertedToKilowattHours()
	{
		FixturePlace p = Fx.Find("Kyoto");
		ClimateDaily d = EnvApis.ParseArchive(Fx.ArchiveJson(p, 2016, 2025));
		ClimateNormals c = ClimateAnalysis.Compute(d, p.Lat, 18);
		double julyMj = d.Dates.Select((x, i) => (x, i)).Where(t => t.x.Month == 7).Average(t => d.RadiationMj[t.i]);
		Assert.Equal(julyMj / 3.6, c.SolarKwhM2Day[6], 6);
		Assert.Equal(Enumerable.Range(1, 12).Sum(m => c.SolarKwhM2Day[m - 1] * (m == 2 ? 28.25 : DateTime.DaysInMonth(2001, m))), c.SolarKwhM2Year, 6);
	}

	// ---------------------------------------------------------------- missing data
	[Fact]
	public void AMonthWithTooFewDaysIsLeftOut_AndWithItTheClimateZone()
	{
		FixturePlace p = Fx.Find("Bern");
		// every March has its temperatures missing
		ClimateNormals c = Normals(p, 2018, 2022, 18, (d, salt) => (salt == 1 || salt == 2) && d.Month == 3);
		Assert.True(double.IsNaN(c.TmeanC[2]));
		Assert.False(double.IsNaN(c.TmeanC[3]));
		Assert.Equal("", c.Koppen);
		Assert.True(double.IsNaN(c.MeanTempC));
		Assert.True(double.IsNaN(c.HeatingDegreeDaysYear));
		Assert.False(c.Complete);
		Assert.False(double.IsNaN(c.PrecipAnnualMm));
	}

	[Fact]
	public void ScatteredGapsUnderTenPercentStillCount()
	{
		FixturePlace p = Fx.Find("Bern");
		ClimateNormals clean = Normals(p, 2018, 2022);
		ClimateNormals gaps = Normals(p, 2018, 2022, 18, (d, salt) => salt == 1 && d.Day == 13);
		for (int m = 0; m < 12; m++)
		{
			Assert.InRange(Math.Abs(clean.TmaxC[m] - gaps.TmaxC[m]), 0.0, 0.1);
		}
		Assert.Equal(clean.Koppen, gaps.Koppen);
	}

	[Fact]
	public void AYearWithTooManyGapsIsNotCountedInTheYearlyFigures()
	{
		FixturePlace p = Fx.Find("Utrecht");
		ClimateNormals c = Normals(p, 2018, 2022, 18, (d, salt) => (salt == 1 || salt == 2) && d.Year == 2020 && d.Month <= 3);
		Assert.Equal(4, c.Years);
	}

	[Fact]
	public void AnEmptySeriesGivesAnEmptyResult()
	{
		ClimateNormals c = ClimateAnalysis.Compute(new ClimateDaily(), 10, 18);
		Assert.Equal("", c.Koppen);
		Assert.Equal(0, c.Years);
		Assert.True(double.IsNaN(c.MeanTempC));
	}

	[Fact]
	public void ASingleYearWorks()
	{
		ClimateNormals c = Normals(Fx.Find("Perth"), 2024, 2024);
		Assert.Equal(1, c.Years);
		Assert.Equal("Csa", c.Koppen);
	}

	// ---------------------------------------------------------------- the pieces
	// USDA bands in degrees Fahrenheit: 1a is -60 to -55, 1b -55 to -50, ... 9a is 20 to 25, 9b 25 to 30, 10a 30 to 35, 13b 65 to 70 (and above)
	[Theory]
	[InlineData(-80.0, "1a")]
	[InlineData(-60.0, "1a")]
	[InlineData(-55.01, "1a")]
	[InlineData(-55.0, "1b")]
	[InlineData(-50.01, "1b")]
	[InlineData(-50.0, "2a")]
	[InlineData(-45.0, "2b")]
	[InlineData(-40.0, "3a")]
	[InlineData(-10.0, "6a")]
	[InlineData(0.0, "7a")]
	[InlineData(5.0, "7b")]
	[InlineData(10.0, "8a")]
	[InlineData(19.99, "8b")]
	[InlineData(20.0, "9a")]
	[InlineData(24.99, "9a")]
	[InlineData(25.0, "9b")]
	[InlineData(30.0, "10a")]
	[InlineData(35.0, "10b")]
	[InlineData(40.0, "11a")]
	[InlineData(55.0, "12b")]
	[InlineData(60.0, "13a")]
	[InlineData(65.0, "13b")]
	[InlineData(69.99, "13b")]
	[InlineData(70.0, "13b")]
	[InlineData(120.0, "13b")]
	public void TheHardinessZonesAreTheUsdaBandsOfFiveDegreesFahrenheit(double fahrenheit, string zone)
	{
		Assert.Equal(zone, ClimateAnalysis.HardinessZone((fahrenheit - 32.0) * 5.0 / 9.0));
	}

	[Fact]
	public void TheHardinessBoundariesAreMonotonic()
	{
		string last = "";
		int lastNum = 0;
		for (double c = -60; c <= 30; c += 0.25)
		{
			string z = ClimateAnalysis.HardinessZone(c);
			int num = int.Parse(z.Substring(0, z.Length - 1)) * 2 + (z.EndsWith("b") ? 1 : 0);
			Assert.True(num >= lastNum, c + " " + z + " after " + last);
			last = z;
			lastNum = num;
		}
		Assert.Equal("", ClimateAnalysis.HardinessZone(double.NaN));
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(11.24, 0)]
	[InlineData(11.26, 1)]
	[InlineData(22.5, 1)]
	[InlineData(45, 2)]
	[InlineData(90, 4)]
	[InlineData(180, 8)]
	[InlineData(270, 12)]
	[InlineData(348.74, 15)]
	[InlineData(348.76, 0)]
	[InlineData(359.99, 0)]
	[InlineData(360, 0)]
	[InlineData(-90, 12)]
	[InlineData(450, 4)]
	public void TheSectorOfADirectionIsOfSixteen(double deg, int sector)
	{
		Assert.Equal(sector, ClimateAnalysis.SectorOf(deg));
	}

	[Fact]
	public void TheSectorNamesAreSixteenAndStartAtNorth()
	{
		Assert.Equal(16, ClimateAnalysis.Sectors16.Length);
		Assert.Equal("N", ClimateAnalysis.Sectors16[0]);
		Assert.Equal("E", ClimateAnalysis.Sectors16[4]);
		Assert.Equal("S", ClimateAnalysis.Sectors16[8]);
		Assert.Equal("W", ClimateAnalysis.Sectors16[12]);
	}

	[Fact]
	public void TheSeasonsFlipInTheSouthernHemisphere()
	{
		ClimateNormals n = Of("Valparaiso");
		ClimateNormals s = Of("Utrecht");
		Assert.True(n.TmeanC[0] > n.TmeanC[6]);
		Assert.True(s.TmeanC[0] < s.TmeanC[6]);
	}
}
