using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terra.Core;
using Terra.Render;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>The Render.* settings: part of the job, catalogued in English and French, range-checked, round-tripping, mirrored by the library enums; and the dialog model that uses them.</summary>
public class RenderSettingsTests
{
	private static readonly string[] Names = typeof(RenderOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToArray();

	[Fact]
	public void EveryPropertyIsAJobOptionWithACatalogEntryAndNoFallbackText()
	{
		Assert.True(Names.Length >= 28);
		foreach (string n in Names)
		{
			JobOption o = JobOptions.Find("Render." + n);
			Assert.NotNull(o);
			Assert.Equal("Render." + n, o.Path);
			SettingEntry e = SettingsCatalog.Find("Render." + n);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, n + " has no catalog text");
			Assert.True(e.LabelEn.Length > 3 && e.LabelFr.Length > 3 && e.TipEn.Length > 30 && e.TipFr.Length > 30, n);
			Assert.NotEqual(e.LabelEn, e.LabelFr);
			Assert.NotEqual(e.TipEn, e.TipFr);
			Assert.True(e.KeywordsEn.Count >= 3 && e.KeywordsFr.Count >= 3, n);
			Assert.Equal(ModelSection.Style, e.Section);
		}
		Assert.DoesNotContain(SettingsCatalog.Orphans, p => p.StartsWith("Render.", StringComparison.Ordinal));
		Assert.DoesNotContain(SettingsCatalog.Missing, p => p.StartsWith("Render.", StringComparison.Ordinal));
		Assert.Equal(Names.Length, JobOptions.All.Count(o => o.Path.StartsWith("Render.", StringComparison.Ordinal)));
		Assert.Equal("Style", ComponentSettings.ComponentOf("Render.Quality"));
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsOnlyAndEveryEnumValueToo()
	{
		Assert.All(Names, n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
		foreach (Type t in new[] { typeof(RenderQuality), typeof(RenderView), typeof(RenderAnimation), typeof(RenderExportFormat), typeof(RenderLookMode), typeof(RenderAction) })
		{
			Assert.All(Enum.GetNames(t), n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
		}
	}

	[Fact]
	public void SettingsAreFoundByTheSearchInBothLanguages()
	{
		Assert.Contains(SettingsSearch.Search("snow", 0, false).Select(h => h.Path), p => p == "Render.Snow");
		Assert.Contains(SettingsSearch.Search("neige", 0, true).Select(h => h.Path), p => p == "Render.Snow");
		Assert.Contains(SettingsSearch.Search("quality", 0, false).Select(h => h.Path), p => p == "Render.Quality");
		Assert.Contains(SettingsSearch.Search("qualité", 0, true).Select(h => h.Path), p => p == "Render.Quality");
		Assert.Contains(SettingsSearch.Search("glb", 0, false).Select(h => h.Path), p => p == "Render.ExportFormat");
		Assert.Contains(SettingsSearch.Search("flou", 0, true).Select(h => h.Path), p => p == "Render.LensRadiusM");
	}

	[Fact]
	public void DefaultsAreSensibleAndCountryNeutral()
	{
		RenderOptions o = new RenderOptions();
		Assert.Equal(RenderQuality.Good, o.Quality);
		Assert.Equal(RenderView.Current, o.View);
		Assert.Equal(1280, o.ImageWidth);
		Assert.Equal(0, o.ImageHeight);
		Assert.True(o.Snow && o.SeasonalGrass && o.Textures && o.Denoise && o.GroundPlane && o.OpenWhenDone);
		Assert.Equal("", o.OutputFolder);
		Assert.Equal(2.5, o.Turbidity);
		Assert.Equal(0.0, o.CloudCover);
		foreach (string n in Names)
		{
			SettingEntry e = SettingsCatalog.Find("Render." + n);
			string all = e.TipEn + e.TipFr + e.LabelEn + e.LabelFr;
			Assert.DoesNotContain("Lambert", all);
			Assert.DoesNotContain("IGN", all);
		}
	}

	[Fact]
	public void JobJsonRoundTripsTheRenderSection()
	{
		Job job = new Job();
		job.Render.Quality = RenderQuality.Best;
		job.Render.View = RenderView.Street;
		job.Render.AnimationKind = RenderAnimation.Year;
		job.Render.ExportFormat = RenderExportFormat.Usdz;
		job.Render.CloudCover = 0.4;
		job.Render.OutputFolder = "/tmp/pictures";
		job.Render.LookMode = RenderLookMode.Raytraced;
		Job back = Job.FromJson(job.ToJson());
		Assert.Equal(RenderQuality.Best, back.Render.Quality);
		Assert.Equal(RenderView.Street, back.Render.View);
		Assert.Equal(RenderAnimation.Year, back.Render.AnimationKind);
		Assert.Equal(RenderExportFormat.Usdz, back.Render.ExportFormat);
		Assert.Equal(0.4, back.Render.CloudCover);
		Assert.Equal("/tmp/pictures", back.Render.OutputFolder);
		Assert.Equal(job.ToJson(), back.ToJson());
		Job old = Job.FromJson("{\"Schema\":1,\"Plugin\":\"1.0.0\"}");
		Assert.Equal(RenderQuality.Good, old.Render.Quality);
		Assert.Equal(1280, old.Render.ImageWidth);
	}

	[Theory]
	[InlineData("Render.ImageWidth=15", false)]
	[InlineData("Render.ImageWidth=16384", true)]
	[InlineData("Render.ImageWidth=16385", false)]
	[InlineData("Render.ImageHeight=0", true)]
	[InlineData("Render.ImageHeight=10", false)]
	[InlineData("Render.Turbidity=1.5", false)]
	[InlineData("Render.Turbidity=10", true)]
	[InlineData("Render.CloudCover=1.01", false)]
	[InlineData("Render.CloudCover=-0.1", false)]
	[InlineData("Render.ExposureEv=9", false)]
	[InlineData("Render.ExposureEv=-8", true)]
	[InlineData("Render.AnimationFrames=0", false)]
	[InlineData("Render.AnimationFrames=1200", true)]
	[InlineData("Render.AnimationFps=121", false)]
	[InlineData("Render.TriangleBudgetMillions=0", true)]
	[InlineData("Render.TriangleBudgetMillions=61", false)]
	[InlineData("Render.TriangleBudgetMillions=0.01", false)]
	[InlineData("Render.LensRadiusM=-1", false)]
	[InlineData("Render.ViewAzimuthDeg=361", false)]
	[InlineData("Render.Threads=-1", false)]
	public void NumbersAreRangeChecked(string assignment, bool ok)
	{
		Job job = new Job();
		bool applied = JobOptions.TryApply(job, new[] { assignment }, out string error);
		if (applied)
		{
			Msg m = JobValidator.Find(job);
			Assert.Equal(ok, m == null);
			if (!ok)
			{
				Assert.Equal("E192", m.Code);
			}
		}
		else
		{
			Assert.False(ok, error);
		}
	}

	[Theory]
	[InlineData("Render.Quality=Best", true)]
	[InlineData("Render.Quality=Perfect", false)]
	[InlineData("Render.View=Panorama", true)]
	[InlineData("Render.View=Fisheye", false)]
	[InlineData("Render.AnimationKind=Day", true)]
	[InlineData("Render.ExportFormat=Usda", true)]
	[InlineData("Render.ExportFormat=Fbx", false)]
	[InlineData("Render.LookMode=Raytraced", true)]
	[InlineData("Render.Snow=false", true)]
	[InlineData("Render.Snow=maybe", false)]
	public void ListsAndSwitchesAreChecked(string assignment, bool ok)
	{
		Job job = new Job();
		Assert.Equal(ok, JobOptions.TryApply(job, new[] { assignment }, out _));
	}

	[Fact]
	public void LibraryEnumsMirrorTheSettingsEnums()
	{
		Assert.Equal(Enum.GetNames(typeof(RenderQuality)), Enum.GetNames(typeof(QualityPreset)));
		Assert.Equal(Enum.GetNames(typeof(RenderAnimation)), Enum.GetNames(typeof(AnimationKind)));
		Assert.Equal(Enum.GetNames(typeof(RenderView)).Skip(1), Enum.GetNames(typeof(ViewKind)));
		Assert.Equal(Enum.GetNames(typeof(RenderExportFormat)).Select(n => n.ToLowerInvariant()).OrderBy(x => x), SceneExporter.Formats.OrderBy(x => x));
		Assert.Equal(Enum.GetNames(typeof(RenderAction)), new[] { "Image", "Animation", "Export", "Look", "LodView" });
		Assert.Equal(ViewKind.Street, RenderSetup.ViewOf(RenderView.Street));
		Assert.Null(RenderSetup.ViewOf(RenderView.Current));
		Assert.Equal(QualityPreset.Best, RenderSetup.PresetOf(RenderQuality.Best));
	}

	[Fact]
	public void PlansFollowTheSettings()
	{
		RenderOptions o = new RenderOptions { Quality = RenderQuality.Draft, ImageWidth = 1000, Denoise = false, Textures = false, TriangleBudgetMillions = 0.5 };
		QualityPlan p = RenderSetup.PlanOf(o, 2.0);
		Assert.Equal(1000, p.Width);
		Assert.Equal(500, p.Height);
		Assert.False(p.Denoise);
		Assert.Equal(0, p.TextureSize);
		Assert.Equal(500000L, p.TriangleBudget);
		o.ImageHeight = 300;
		Assert.Equal(300, RenderSetup.PlanOf(o, 2.0).Height);
		o.ImageWidth = 100000;
		Assert.Equal(16384, RenderSetup.PlanOf(o, 2.0).Width);
		Assert.Equal(QualityPlan.Create(QualityPreset.Good, 640, 360).Samples, RenderSetup.PlanOf(new RenderOptions { ImageWidth = 640 }, 16.0 / 9.0).Samples);
	}

	[Fact]
	public void PlaceAndTimeComeFromTheSunSettings()
	{
		SiteInputs site = new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = -1.29, Longitude = 36.82, TimeZone = "Africa/Nairobi", NorthMode = SunNorthMode.Manual, NorthAngleDeg = 20, Date = "2026-03-20", Time = "12:25" } };
		Msg bad = RenderSetup.ResolvePlace(site, new RenderOptions { Turbidity = 4, CloudCover = 0.2 }, new DateTime(2026, 1, 1), out PlaceRequest place, out List<Msg> notes);
		Assert.Null(bad);
		Assert.Equal(-1.29, place.Latitude, 6);
		Assert.Equal("Africa/Nairobi", place.TimeZone);
		Assert.Equal(20.0, place.NorthAngleDeg, 6);
		Assert.Equal(new DateTime(2026, 3, 20, 12, 25, 0), place.Local);
		Assert.Equal(4.0, place.Turbidity);
		Assert.Equal(0.2, place.CloudCover);
		site.Options.Latitude = 123;
		Assert.Equal("E1104", RenderSetup.ResolvePlace(site, new RenderOptions(), new DateTime(2026, 1, 1), out _, out _).Code);
		site.Options.Latitude = 10;
		site.Options.Date = "someday";
		Assert.Equal("E1105", RenderSetup.ResolvePlace(site, new RenderOptions(), new DateTime(2026, 1, 1), out _, out _).Code);
	}

	[Fact]
	public void TheLookTakesSunSkyAndSnowFromThePlaceAndMoment()
	{
		SunSite oslo = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 59.91, Longitude = 10.75, TimeZone = "Europe/Oslo", NorthMode = SunNorthMode.Manual } });
		DateTime winter = new DateTime(2026, 1, 15, 12, 0, 0);
		LookPlan lw = LookPlan.Build(oslo, winter, new RenderOptions { Turbidity = 3, CloudCover = 0.5 });
		Assert.True(lw.SnowCover > 0.5);
		Assert.True(lw.Sky.GroundAlbedo > 0.5);
		Assert.Equal(0.5, lw.Sky.CloudCover);
		Assert.Equal(3.0, lw.Sky.Turbidity);
		Assert.True(lw.SunIsUp && lw.Sun.Altitude > 3.0 && lw.Sun.Altitude < 12.0);
		Assert.InRange(lw.Sky.SunAzimuthDeg, 150.0, 210.0);
		Assert.Equal(lw.Sun.Altitude, lw.Sky.SunElevationDeg, 1);
		LookPlan ls = LookPlan.Build(oslo, new DateTime(2026, 7, 15, 12, 0, 0), new RenderOptions());
		Assert.Equal(0.0, ls.SnowCover);
		Assert.True(ls.Sky.GroundAlbedo < 0.3);
		Assert.True(ls.Sun.Altitude > 45.0);
		LookPlan off = LookPlan.Build(oslo, winter, new RenderOptions { Snow = false });
		Assert.Equal(0.0, off.SnowCover);
		LookPlan night = LookPlan.Build(oslo, new DateTime(2026, 1, 15, 2, 0, 0), new RenderOptions());
		Assert.False(night.SunIsUp);
	}

	[Fact]
	public void TheWizardWalksThreePagesBackAndForthAndValidatesEachPage()
	{
		SunOptions sun = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 35.0, Longitude = 135.0, TimeZone = "Asia/Tokyo", Date = "2026-04-10", Time = "09:00" };
		RenderWizardModel m = new RenderWizardModel(new RenderOptions(), sun) { Today = new DateTime(2026, 1, 1) };
		Assert.Equal(RenderPage.PlaceAndTime, m.Page);
		Assert.False(m.CanBack);
		Assert.Equal("render.ui.next", m.NextKey);
		Assert.True(m.TryNext(out bool fin) && !fin);
		Assert.Equal(RenderPage.Action, m.Page);
		Assert.True(m.CanBack);
		m.Back();
		Assert.Equal(RenderPage.PlaceAndTime, m.Page);
		sun.Latitude = 100;
		Assert.False(m.TryNext(out _));
		Assert.Equal("E1104", m.Problem.Code);
		sun.Latitude = 35;
		sun.TimeZone = "Mars/Olympus";
		Assert.False(m.TryNext(out _));
		Assert.Equal("E1105", m.Problem.Code);
		sun.TimeZone = "";
		sun.Date = "10 Smarch";
		Assert.False(m.TryNext(out _));
		sun.Date = "2026-04-10";
		Assert.True(m.TryNext(out _));
		m.Action = RenderAction.Animation;
		Assert.True(m.TryNext(out _));
		Assert.Equal(RenderPage.Details, m.Page);
		Assert.Equal("render.ui.run.animation", m.NextKey);
		m.Options.ImageWidth = 100000;
		Assert.False(m.TryNext(out _));
		Assert.Equal("E1084", m.Problem.Code);
		m.Options.ImageWidth = 800;
		Assert.True(m.TryNext(out bool finished) && finished);
		Assert.Equal(RenderPage.Details, m.Page);
		m.Action = RenderAction.Export;
		m.Options.ExportAnimation = true;
		m.Options.AnimationFrames = 1;
		Assert.False(m.TryNext(out _));
		m.Options.AnimationFrames = 24;
		Assert.True(m.TryNext(out finished) && finished);
	}

	[Fact]
	public void EveryActionHasCommonAndAdvancedFieldsThatAreRealSettingsWithoutOverlap()
	{
		foreach (RenderAction a in Enum.GetValues(typeof(RenderAction)))
		{
			IReadOnlyList<string> common = RenderWizardModel.CommonFields(a), adv = RenderWizardModel.AdvancedFields(a);
			Assert.NotEmpty(common);
			Assert.Empty(common.Intersect(adv));
			Assert.Equal(common.Count, common.Distinct().Count());
			foreach (string f in common.Concat(adv))
			{
				Assert.Contains(f, Names);
				Assert.NotNull(SettingsCatalog.Find("Render." + f));
			}
		}
		foreach (string f in RenderWizardModel.PlaceAndTimeFields)
		{
			Assert.NotNull(SettingsCatalog.Find("Sun." + f));
		}
		// every setting is reachable from at least one action
		HashSet<string> reach = new HashSet<string>();
		foreach (RenderAction a in Enum.GetValues(typeof(RenderAction)))
		{
			foreach (string f in RenderWizardModel.CommonFields(a).Concat(RenderWizardModel.AdvancedFields(a)))
			{
				reach.Add(f);
			}
		}
		Assert.Empty(Names.Where(n => !reach.Contains(n)));
	}

	[Fact]
	public void TheEstimateInTheWizardGrowsWithQualityAndFrames()
	{
		RenderEstimator.SetCalibrationForTests(300000.0);
		try
		{
			RenderWizardModel m = new RenderWizardModel(new RenderOptions(), new SunOptions()) { SceneTriangles = 200000 };
			m.Options.Quality = RenderQuality.Draft;
			double d = m.EstimateSeconds();
			m.Options.Quality = RenderQuality.Best;
			double b = m.EstimateSeconds();
			Assert.True(b > 10.0 * d);
			m.Action = RenderAction.Animation;
			m.Options.AnimationFrames = 10;
			double a = m.EstimateSeconds();
			Assert.InRange(a / b, 9.0, 11.0);
			m.EstimatePhrase(out string key, out string value);
			Assert.StartsWith("render.time.", key);
			Assert.True(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture) > 0.0);
			Assert.NotEmpty(RenderWizardModel.WidthChoices);
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}
}
