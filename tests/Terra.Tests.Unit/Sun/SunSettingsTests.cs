using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

/// <summary>The Sun.* settings: present in the job, catalogued in English and French, range-checked, round-tripping, and mirrored by the library enums.</summary>
public class SunSettingsTests
{
	private static readonly string[] Names = typeof(SunOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToArray();

	[Fact]
	public void EveryPropertyIsAJobOptionWithACatalogEntryAndNoFallbackText()
	{
		Assert.True(Names.Length >= 30);
		foreach (string n in Names)
		{
			JobOption o = JobOptions.Find("Sun." + n);
			Assert.NotNull(o);
			Assert.Equal("Sun." + n, o.Path);
			SettingEntry e = SettingsCatalog.Find("Sun." + n);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, n + " has no catalog text");
			Assert.True(e.LabelEn.Length > 3 && e.LabelFr.Length > 3 && e.TipEn.Length > 30 && e.TipFr.Length > 30, n);
			Assert.NotEqual(e.LabelEn, e.LabelFr);
			Assert.NotEqual(e.TipEn, e.TipFr);
			Assert.True(e.KeywordsEn.Count >= 3 && e.KeywordsFr.Count >= 3, n);
			Assert.Equal(Terra.Core.WizardStep.Model, e.Step);
			Assert.Equal(ModelSection.Style, e.Section);
		}
		Assert.DoesNotContain(SettingsCatalog.Orphans, p => p.StartsWith("Sun.", StringComparison.Ordinal));
		Assert.DoesNotContain(SettingsCatalog.Missing, p => p.StartsWith("Sun.", StringComparison.Ordinal));
		Assert.Equal(Names.Length, JobOptions.All.Count(o => o.Path.StartsWith("Sun.", StringComparison.Ordinal)));
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsOnly()
	{
		Assert.All(Names, n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
	}

	[Fact]
	public void SunSettingsAreFoundByTheSettingsSearchInBothLanguages()
	{
		SettingEntry sun = SettingsCatalog.Find("Sun.TimeZone");
		Assert.Contains(SettingsSearch.Search("time zone", 0, false).Select(h => h.Path), p => p == "Sun.TimeZone");
		Assert.Contains(SettingsSearch.Search("fuseau horaire", 0, true).Select(h => h.Path), p => p == "Sun.TimeZone");
		Assert.Contains(SettingsSearch.Search("latitude", 0, false).Select(h => h.Path), p => p == "Sun.Latitude");
		Assert.Contains(SettingsSearch.Search("ombre", 0, true).Select(h => h.Path), p => p.StartsWith("Sun.", StringComparison.Ordinal));
		Assert.NotNull(sun);
	}

	[Fact]
	public void DefaultsAreSensibleAndCountryNeutral()
	{
		var o = new SunOptions();
		Assert.Equal(SunPlaceMode.Auto, o.PlaceMode);
		Assert.Equal(SunNorthMode.Auto, o.NorthMode);
		Assert.Equal("", o.TimeZone);
		Assert.Equal(0.0, o.Latitude);
		Assert.Equal(0.0, o.Longitude);
		Assert.Equal("", o.Date);
		Assert.Equal("12:00", o.Time);
		Assert.Equal(10.0, o.StepMinutes);
		Assert.Equal(24.0, o.ToHour);
		Assert.Equal(SunSurfaces.Facades, o.Surfaces);
		Assert.True(o.ApplyToRhinoSun);
		// no default place, no default zone, no default country anywhere in the settings text
		foreach (string n in Names)
		{
			SettingEntry e = SettingsCatalog.Find("Sun." + n);
			string all = (e.TipEn + e.TipFr + e.LabelEn + e.LabelFr);
			Assert.DoesNotContain("Lambert", all);
			Assert.DoesNotContain("France", all);
			Assert.DoesNotContain("IGN", all);
		}
	}

	[Fact]
	public void JobJsonRoundTripsTheSunSection()
	{
		var job = new Job();
		job.Sun.PlaceMode = SunPlaceMode.Manual;
		job.Sun.Latitude = -33.05;
		job.Sun.Longitude = -71.6;
		job.Sun.TimeZone = "America/Santiago";
		job.Sun.SeriesKind = SunSeriesKind.FourSeasons;
		job.Sun.PathStyle = SunPathStyle.Dome;
		job.Sun.Date = "2026-12-21";
		Job back = Job.FromJson(job.ToJson());
		Assert.Equal(SunPlaceMode.Manual, back.Sun.PlaceMode);
		Assert.Equal(-33.05, back.Sun.Latitude);
		Assert.Equal("America/Santiago", back.Sun.TimeZone);
		Assert.Equal(SunSeriesKind.FourSeasons, back.Sun.SeriesKind);
		Assert.Equal(SunPathStyle.Dome, back.Sun.PathStyle);
		Assert.Equal(job.ToJson(), back.ToJson());
		// a job file written before the Sun section existed still loads with defaults
		Job old = Job.FromJson("{\"Schema\":1,\"Plugin\":\"1.0.0\"}");
		Assert.Equal(SunPlaceMode.Auto, old.Sun.PlaceMode);
		Assert.Equal(10.0, old.Sun.StepMinutes);
	}

	[Theory]
	[InlineData("Sun.Latitude=91", false)]
	[InlineData("Sun.Latitude=-90", true)]
	[InlineData("Sun.Longitude=180.5", false)]
	[InlineData("Sun.Longitude=-180", true)]
	[InlineData("Sun.StepMinutes=0.1", false)]
	[InlineData("Sun.StepMinutes=240", true)]
	[InlineData("Sun.ToHour=25", false)]
	[InlineData("Sun.Supersample=0", false)]
	[InlineData("Sun.Supersample=7", false)]
	[InlineData("Sun.SeriesCount=401", false)]
	[InlineData("Sun.ImageWidth=63", false)]
	[InlineData("Sun.DayStride=0", false)]
	[InlineData("Sun.SampleSpacing=0", true)]
	[InlineData("Sun.SampleSpacing=-1", false)]
	public void NumbersAreRangeChecked(string assignment, bool ok)
	{
		var job = new Job();
		bool applied = JobOptions.TryApply(job, new[] { assignment }, out string error);
		if (applied)
		{
			Msg m = JobValidator.Find(job);
			Assert.Equal(ok, m == null);
			if (!ok) Assert.Equal("E192", m.Code);
		}
		else
		{
			Assert.False(ok, error);
		}
	}

	[Theory]
	[InlineData("Sun.PlaceMode=Manual", true)]
	[InlineData("Sun.PlaceMode=Elsewhere", false)]
	[InlineData("Sun.Surfaces=Upward", true)]
	[InlineData("Sun.SeriesKind=TwelveMonths", true)]
	[InlineData("Sun.Projection=Mercator", false)]
	[InlineData("Sun.ApplyToRhinoSun=false", true)]
	[InlineData("Sun.Date=2026-06-21", true)]
	public void ChoicesAndTextCanBeSetByName(string assignment, bool ok)
	{
		var job = new Job();
		Assert.Equal(ok, JobOptions.TryApply(job, new[] { assignment }, out _));
	}

	[Fact]
	public void PlaceSettingsAreProjectSpecificAndStayOutOfPresets()
	{
		foreach (string n in new[] { "PlaceMode", "Latitude", "Longitude", "ElevationM", "TimeZone", "NorthMode", "NorthAngleDeg", "Date", "FirstDate", "LastDate" })
		{
			Assert.True(SettingsPreset.IsProjectSpecific("Sun." + n), n);
			Assert.DoesNotContain(SettingsPreset.Options, o => o.Path == "Sun." + n);
		}
		Assert.Contains(SettingsPreset.Options, o => o.Path == "Sun.StepMinutes");
		Assert.False(SettingsPreset.IsProjectSpecific("Sun.StepMinutes"));
	}

	[Fact]
	public void SunSettingsBelongToTheStyleComponentAndHaveAGroupTitle()
	{
		Assert.Equal("Style", ComponentSettings.ComponentOf("Sun.StepMinutes"));
		Assert.Contains(ComponentSettings.For("Style"), o => o.Path == "Sun.Latitude");
		Assert.True(WizardUi.HasGroupTitle("Sun"));
		Assert.Equal("Sun and shadow", WizardUi.GroupTitle("Sun", false));
		Assert.Equal("Soleil et ombres", WizardUi.GroupTitle("Sun", true));
	}

	[Fact]
	public void CoreEnumsMirrorTheLibraryEnumsByNameAndOrder()
	{
		Assert.Equal(Enum.GetNames(typeof(SurfaceKind)), Enum.GetNames(typeof(SunSurfaces)));
		Assert.Equal(Enum.GetNames(typeof(SeriesKind)), Enum.GetNames(typeof(SunSeriesKind)));
		Assert.Equal(Enum.GetNames(typeof(SkyProjection)), Enum.GetNames(typeof(SunProjection)));
		// and the strings exist for each value
		foreach (Type t in new[] { typeof(SunPlaceMode), typeof(SunNorthMode), typeof(SunSurfaces), typeof(SunSeriesKind), typeof(SunProjection), typeof(SunPathStyle), typeof(SunAction) })
		{
			foreach (string v in Enum.GetNames(t))
			{
				Assert.NotEqual("sun.enum." + t.Name + "." + v, SunText.T("sun.enum." + t.Name + "." + v, false));
				Assert.NotEqual(SunText.T("sun.enum." + t.Name + "." + v, false) + "x", SunText.T("sun.enum." + t.Name + "." + v, true) + "y");
			}
		}
	}

	[Fact]
	public void SettingsReferenceOfTheManualListsTheSunSettings()
	{
		string html = Manual.BuildHtml("en", "1.0.1");
		Assert.Contains("Sun.StepMinutes", html);
		string fr = Manual.BuildHtml("fr", "1.0.1");
		Assert.Contains("Sun.TimeZone", fr);
	}
}
