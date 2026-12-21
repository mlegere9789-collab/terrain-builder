using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Env;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>
/// QC-8 M7: the hardiness zone estimated from the Koppen class alone was up to 4 zones off while docs/PLANTS.md said "about one zone". The estimate is now stated with its real error range,
/// a plant is excluded for cold from an estimate only when it is more than that range too tender, and a site report (measured climate) is used when there is one.
/// </summary>
public class FixRPlantsTests
{
	private static SiteBrief Site(ISiteClimate c, string region)
	{
		return new SiteBrief { Climate = c, Region = region };
	}

	[Fact]
	public void AnEstimatedClimateDoesNotExcludeAPlantThatIsTwoZonesTooTenderButAMeasuredOneStillDoes()
	{
		KoppenPresetClimate preset = new KoppenPresetClimate("Cfb", 52.0, 5.1);
		int zone = SiteClimates.ZoneOf(preset);
		PlantSpecies two = PlantLibrary.All.First(s => s.ZoneMin == zone + 2 && s.Koppen.Contains("Cfb"));
		PlantFit estimated = PlantAdvisor.Rate(two, Site(preset, "EUR"));
		Assert.False(estimated.Excluded, "two zones is inside the error of an estimate");
		Assert.True(estimated.NeedsWinterProtection);
		Assert.Contains(estimated.Notes, n => n.Key == "plants.fit.cold.estimated");
		MeasuredClimate measured = new MeasuredClimate(preset.Monthly, preset.ExtremeMinC, 5.1);
		Assert.Equal(zone, SiteClimates.ZoneOf(measured));
		Assert.True(PlantAdvisor.Rate(two, Site(measured, "EUR")).Excluded);
		PlantSpecies three = PlantLibrary.All.First(s => s.ZoneMin == zone + 3);
		Assert.True(PlantAdvisor.Rate(three, Site(preset, "EUR")).Excluded, "three zones too tender is outside the error");
	}
}
