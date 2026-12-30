using System;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Render;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>ADD6 / ADD3 (fix agent O): the one-click realistic view chooses the light for any place and date, and the options of the sun series and the live window are wired.</summary>
[Xunit.Collection("Localization")]
public sealed class RealisticPresetTests
{
	private static SunSite Site(double lat, double lon, string zone)
	{
		return SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = lat, Longitude = lon, TimeZone = zone, NorthMode = SunNorthMode.Manual } });
	}

	[Theory]
	[InlineData(-33.05, -71.62, "America/Santiago", 2026, 12, 21)]     // Valparaiso, southern summer
	[InlineData(52.09, 5.12, "Europe/Amsterdam", 2026, 6, 21)]          // Utrecht, northern summer
	[InlineData(52.09, 5.12, "Europe/Amsterdam", 2026, 12, 21)]         // Utrecht in winter: the sun never reaches 40 degrees
	[InlineData(-1.29, 36.82, "Africa/Nairobi", 2026, 3, 21)]           // Nairobi at the equinox: the sun passes overhead
	[InlineData(35.01, 135.77, "Asia/Tokyo", 2026, 9, 22)]              // Kyoto
	[InlineData(30.27, -97.74, "America/Chicago", 2026, 3, 1)]          // Austin
	[InlineData(-77.85, 166.67, "Pacific/Auckland", 2026, 12, 21)]      // McMurdo: midnight sun, never 40 degrees
	public void TheLightIsTheAfternoonSunNear40DegreesWhereTheSunGetsThatHighOtherwiseTheHighest(double lat, double lon, string zone, int y, int m, int d)
	{
		SunSite site = Site(lat, lon, zone);
		Assert.True(site.Ok);
		RealisticLight light = RealisticPreset.PickLight(site, new DateTime(y, m, d));
		Assert.True(light.SunIsUp);
		Assert.Equal(new DateTime(y, m, d), light.Local.Date);
		// the highest the sun gets that day, found independently on a one-minute grid
		double highest = double.MinValue;
		for (int mi = 0; mi < 24 * 60; mi++)
		{
			highest = Math.Max(highest, Solar.At(site.Observer, site.Zone.ToUnix(new DateTime(y, m, d).AddMinutes(mi))).Elevation);
		}
		if (highest > RealisticPreset.TargetElevationDeg + 1.0)
		{
			Assert.InRange(light.ElevationDeg, RealisticPreset.TargetElevationDeg - 1.0, RealisticPreset.TargetElevationDeg + 1.0);
			// in the afternoon: after the moment of the highest sun
			DateTime noon = default;
			double best = double.MinValue;
			for (int mi = 0; mi < 24 * 60; mi++)
			{
				DateTime t = new DateTime(y, m, d).AddMinutes(mi);
				double e = Solar.At(site.Observer, site.Zone.ToUnix(t)).Elevation;
				if (e > best) { best = e; noon = t; }
			}
			Assert.True(light.Local >= noon, light.Local + " before " + noon);
		}
		else
		{
			Assert.InRange(light.ElevationDeg, highest - 0.6, highest + 0.01);
		}
	}

	[Theory]
	[InlineData(78.22, 15.65, "Arctic/Longyearbyen", 2026, 12, 21)]     // polar night
	[InlineData(-77.85, 166.67, "Pacific/Auckland", 2026, 6, 21)]        // Antarctic winter
	[InlineData(69.65, 18.96, "Europe/Oslo", 2026, 12, 21)]              // Tromso
	public void InThePolarNightTheAnswerSaysTheSunDoesNotRiseAndChoosesTheHighestMoment(double lat, double lon, string zone, int y, int m, int d)
	{
		SunSite site = Site(lat, lon, zone);
		RealisticLight light = RealisticPreset.PickLight(site, new DateTime(y, m, d));
		Assert.False(light.SunIsUp);
		Assert.True(light.ElevationDeg <= 0.0);
		// solar noon, not midnight
		Assert.InRange(light.Local.Hour, 9, 15);
	}

	[Fact]
	public void TheOptionsOfThePresetAreCleanSkyAutomaticExposureTexturesAndSeasons()
	{
		RenderOptions o = new RenderOptions { Quality = RenderQuality.Draft, Textures = false, Denoise = false, GroundPlane = false, Snow = false, SeasonalGrass = false, Turbidity = 7.0, CloudCover = 0.8, ExposureEv = 2.0, LensRadiusM = 0.3, View = RenderView.Top, ImageWidth = 777, Seed = 42 };
		RealisticPreset.Apply(o);
		Assert.Equal(RenderQuality.Good, o.Quality);
		Assert.True(o.Textures && o.Denoise && o.GroundPlane && o.Snow && o.SeasonalGrass);
		Assert.Equal(2.5, o.Turbidity);
		Assert.Equal(0.0, o.CloudCover);
		Assert.Equal(0.0, o.ExposureEv);
		Assert.Equal(0.0, o.LensRadiusM);
		Assert.Equal(RenderView.Current, o.View);
		// what is the person's own stays: the picture size and the seed
		Assert.Equal(777, o.ImageWidth);
		Assert.Equal(42, o.Seed);
	}

	[Fact]
	public void TheSeriesCanBeMadeByTheTerraRendererAndTheLiveWindowAndRealisticViewAreWiredInBothLanguages()
	{
		Assert.Equal(SunSeriesRenderer.Rhino, new SunOptions().SeriesRenderer);
		foreach (SunSeriesKind k in Enum.GetValues(typeof(SunSeriesKind)))
		{
			Assert.Contains("SeriesRenderer", SunWizardModel.SeriesFieldsFor(k));
		}
		SettingEntry e = SettingsCatalog.All.First(x => x.Path == "Sun.SeriesRenderer");
		foreach (bool fr in new[] { false, true })
		{
			bool old = Localization.French;
			Localization.French = fr;
			try
			{
				Assert.NotEmpty(e.Label());
				Assert.Contains(fr ? "processeur" : "processor", e.Tip());
				Assert.NotEqual("", Localization.T("sun.enum.SunSeriesRenderer.Terra"));
				foreach (RenderAction a in new[] { RenderAction.Live, RenderAction.Realistic })
				{
					Assert.NotEqual("", Localization.T("render.enum.RenderAction." + a));
					Assert.NotEmpty(RenderWizardModel.CommonFields(a));
				}
			}
			finally { Localization.French = old; }
		}
		string actions = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/SunActions.cs");
		Assert.Contains("SunSeriesRenderer.Terra", actions);
		Assert.Contains("terra.Make(", actions);
		string host = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/LiveRender.cs");
		Assert.Contains("ILiveSource", host);
		Assert.Contains("RhinoRenderScene.CameraOf", host);
		string window = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.UI/Terra.UI/LiveRenderWindow.cs");
		Assert.Contains("Keys.Escape", window);
		Assert.Contains("ProgressiveSession", window);
		Assert.Contains("live.back", window);
		Assert.Contains("live.exit", window);
		string cmds = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/RenderCommandBase.cs");
		Assert.Contains("class TerrainRenderLive", cmds);
		Assert.Contains("class TerrainRealistic", cmds);
	}
}
