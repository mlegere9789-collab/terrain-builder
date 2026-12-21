using System;
using System.IO;
using Terra.Env;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M7: the stated error of the estimate, the measured record of the file used first, and the honest manual.</summary>
public class FixRPlantsMeasuredTests
{
	[Fact]
	public void TheEstimateStatesItsErrorAndAMeasuredOrExplicitZoneHasNone()
	{
		ISiteClimate preset = new KoppenPresetClimate("Cwb", -1.29, 36.82);
		Assert.Equal(2, SiteClimates.ZoneUncertainty(preset));
		Assert.Equal(0, SiteClimates.ZoneUncertainty(new ExplicitZoneClimate(10, "Cwb", -1.29, 36.82)));
		Assert.Equal(0, SiteClimates.ZoneUncertainty(new MeasuredClimate(((KoppenPresetClimate)preset).Monthly, 4.8, 36.82)));
	}

	[Fact]
	public void ASiteReportOfTheDocumentIsUsedBeforeTheKoppenEstimate()
	{
		// Valparaiso: the class preset gives zone 9, the measured 10-year record (average annual minimum 4.77 C) gives zone 11
		KoppenPresetClimate preset = new KoppenPresetClimate("Csb", -33.05, -71.62);
		Assert.True(SiteClimates.ZoneOf(preset) <= 9);
		PlantsSettings s = new PlantsSettings();
		PlantsSite.Resolved r = PlantsSite.Resolve(s, -33.05, -71.62, preset.Monthly, 4.77);
		Assert.True(r.Climate.IsMeasured);
		Assert.Equal(11, SiteClimates.ZoneOf(r.Climate));
		Assert.Equal(0, SiteClimates.ZoneUncertainty(r.Climate));
		Assert.False(r.Assumed);
		PlantsSite.Resolved e = PlantsSite.Resolve(s, -33.05, -71.62);
		Assert.False(e.Climate.IsMeasured);
		Assert.True(Math.Abs(SiteClimates.ZoneOf(r.Climate) - SiteClimates.ZoneOf(e.Climate)) <= 2 + 0, "the measured record is inside the stated error of the estimate for Valparaiso");
	}

	[Fact]
	public void TheDocumentSummaryKeepsTheMeasuredAnnualMinimumForTheOtherTools()
	{
		EnvDocSummary a = new EnvDocSummary { Name = "Valparaiso", Latitude = -33.05, Longitude = -71.62, HardinessZone = "11a", ExtremeMinC = 4.77 };
		EnvDocSummary b = EnvDocSummary.FromJson(a.ToJson());
		Assert.Equal(4.77, b.ExtremeMinC, 6);
		Assert.Equal("11a", b.HardinessZone);
		EnvDocSummary old = EnvDocSummary.FromJson("{\"format\":1,\"name\":\"X\",\"latitude\":1,\"longitude\":2,\"hardinessZone\":\"9b\"}");
		Assert.True(double.IsNaN(old.ExtremeMinC));
	}

	[Fact]
	public void ThePlantsManualNoLongerClaimsOneZoneAndStatesTheRealRange()
	{
		string text = File.ReadAllText(Path.Combine(AppContextRoot(), "docs", "PLANTS.md"));
		Assert.DoesNotContain("to about one zone", text);
		Assert.Contains("two zones", text);
		Assert.Contains("site report", text);
		Assert.Contains("Valparaiso", text);
	}

	private static string AppContextRoot()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d;
	}
}
