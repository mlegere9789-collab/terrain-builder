using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunWizardAndResultTests
{
	private static SunWizardModel Model(Action<SunOptions> edit = null)
	{
		var o = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = -1.29, Longitude = 36.82, Date = "2026-09-23", Time = "10:30" };
		edit?.Invoke(o);
		return new SunWizardModel(o) { Today = new DateTime(2026, 12, 20) };
	}

	[Fact]
	public void ThreePagesWithBackAndTheNameOfTheActionOnTheLastButton()
	{
		SunWizardModel m = Model();
		Assert.Equal(SunPage.PlaceAndTime, m.Page);
		Assert.False(m.CanBack);
		Assert.Equal("sun.ui.next", m.NextKey);
		Assert.True(m.TryNext(out bool done));
		Assert.False(done);
		Assert.Equal(SunPage.Action, m.Page);
		Assert.True(m.CanBack);
		m.Action = SunAction.Hours;
		Assert.True(m.TryNext(out done));
		Assert.Equal(SunPage.Details, m.Page);
		Assert.Equal("sun.ui.run.hours", m.NextKey);
		Assert.True(m.TryNext(out done));
		Assert.True(done);
		Assert.Equal(SunPage.Details, m.Page);
		m.Back();
		Assert.Equal(SunPage.Action, m.Page);
		m.Back();
		m.Back();
		Assert.Equal(SunPage.PlaceAndTime, m.Page);
		Assert.False(m.CanBack);
	}

	[Fact]
	public void RestoreFinishesOnThePageOfActions()
	{
		SunWizardModel m = Model();
		m.TryNext(out _);
		m.Action = SunAction.Restore;
		Assert.Equal("sun.ui.run.restore", m.NextKey);
		Assert.True(m.TryNext(out bool done));
		Assert.True(done);
		Assert.Empty(SunWizardModel.DetailFields(SunAction.Restore));
	}

	[Fact]
	public void PagesAreValidatedBeforeMovingOn()
	{
		SunWizardModel bad = Model(o => o.Latitude = 123);
		Assert.False(bad.TryNext(out _));
		Assert.Equal("E1104", bad.Problem.Code);
		Assert.Equal(SunPage.PlaceAndTime, bad.Page);
		SunWizardModel date = Model(o => o.Date = "31 February 2026");
		Assert.False(date.TryNext(out _));
		Assert.Equal("Sun.Date", date.Problem.Evidence);
		SunWizardModel zone = Model(o => o.TimeZone = "Mars/Olympus");
		Assert.False(zone.TryNext(out _));
		Assert.Equal("Sun.TimeZone", zone.Problem.Evidence);
		SunWizardModel time = Model(o => o.Time = "7pm");
		Assert.False(time.TryNext(out _));
		Assert.Equal("Sun.Time", time.Problem.Evidence);
		SunWizardModel ok = Model();
		Assert.True(ok.TryNext(out _));
		Assert.Null(ok.Problem);
		SunWizardModel details = Model(o => { o.FirstDate = "2026-06-21"; o.LastDate = "2026-06-01"; });
		details.TryNext(out _);
		details.TryNext(out _);
		Assert.False(details.TryNext(out _));
		Assert.Equal("Sun.LastDate", details.Problem.Evidence);
		SunWizardModel auto = Model(o => { o.PlaceMode = SunPlaceMode.Auto; o.Latitude = 999; });
		Assert.True(auto.TryNext(out _)); // latitude is ignored while the place is automatic
	}

	[Fact]
	public void EveryActionShowsOnlyTheFieldsItNeeds()
	{
		foreach (SunAction a in Enum.GetValues(typeof(SunAction)))
		{
			foreach (string f in SunWizardModel.DetailFields(a))
			{
				Assert.NotNull(typeof(SunOptions).GetProperty(f));
			}
		}
		Assert.Contains("FirstDate", SunWizardModel.DetailFields(SunAction.Hours));
		Assert.DoesNotContain("FirstDate", SunWizardModel.DetailFields(SunAction.Path));
		Assert.Contains("PathStyle", SunWizardModel.DetailFields(SunAction.Path));
		Assert.Contains("Supersample", SunWizardModel.DetailFields(SunAction.Shadows));
		Assert.Contains("SeriesKind", SunWizardModel.DetailFields(SunAction.Series));
		foreach (string f in SunWizardModel.PlaceAndTimeFields)
		{
			Assert.NotNull(typeof(SunOptions).GetProperty(f));
		}
		Assert.Contains("SeriesCount", SunWizardModel.SeriesFieldsFor(SunSeriesKind.EqualSteps));
		Assert.DoesNotContain("SeriesCount", SunWizardModel.SeriesFieldsFor(SunSeriesKind.DayStory));
		Assert.Contains("SeriesMinutes", SunWizardModel.SeriesFieldsFor(SunSeriesKind.EveryMinutes));
		Assert.Contains("SeriesTimes", SunWizardModel.SeriesFieldsFor(SunSeriesKind.ClockTimes));
		Assert.All(Enum.GetValues(typeof(SunSeriesKind)).Cast<SunSeriesKind>(), k => Assert.Contains("ImageWidth", SunWizardModel.SeriesFieldsFor(k)));
	}

	[Fact]
	public void ManualFieldsAppearOnlyWhenManual()
	{
		SunWizardModel m = Model();
		Assert.True(m.PlaceFieldsVisible);
		Assert.False(m.NorthFieldVisible);
		m.Options.PlaceMode = SunPlaceMode.Auto;
		m.Options.NorthMode = SunNorthMode.Manual;
		Assert.False(m.PlaceFieldsVisible);
		Assert.True(m.NorthFieldVisible);
	}

	[Fact]
	public void LiveSummaryDescribesTheSunInBothLanguagesOrTheProblem()
	{
		SunWizardModel m = Model();
		var site = new SiteInputs { Options = m.Options };
		string en = m.LiveSummary(site, false), fr = m.LiveSummary(site, true);
		Assert.Contains("Sun on 2026-09-23 10:30 in Africa/Nairobi", en);
		Assert.Contains("Soleil le 2026-09-23 10:30 à Africa/Nairobi", fr);
		Assert.Contains("above the horizon", en);
		Assert.Contains("au-dessus de l'horizon", fr);
		Assert.Contains("Sunrise", en);
		Assert.Contains("Lever", fr);
		Assert.Contains("UTC+03:00", en);
		m.Options.Date = "garbage";
		Assert.Contains("E1105", m.LiveSummary(site, false));
		SunWizardModel none = new SunWizardModel(new SunOptions());
		Assert.Contains("E1104", none.LiveSummary(new SiteInputs { Options = none.Options }, false));
	}

	[Fact]
	public void ZoneChoicesPutTheNearestZonesFirstAndListEveryPlaceOnce()
	{
		IReadOnlyList<string> z = SunWizardModel.ZoneChoices(46.95, 7.45);
		Assert.Equal("Europe/Zurich", z[0]);
		Assert.Contains("Europe/Vaduz", z.Take(12));
		Assert.Contains("Europe/Busingen", z.Take(12));
		Assert.Equal(z.Count, z.Distinct().Count());
		Assert.True(z.Count > 350);
		Assert.Contains("Pacific/Auckland", z);
		IReadOnlyList<string> k = SunWizardModel.ZoneChoices(-1.29, 36.82);
		Assert.Equal("Africa/Nairobi", k[0]);
	}

	[Fact]
	public void HostValuesSplitTheZoneIntoStandardTimeAndSaving()
	{
		SunSite zurich = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 46.95, Longitude = 7.45 } });
		long summer = zurich.Zone.ToUnix(new DateTime(2026, 7, 1, 15, 0, 0)), winter = zurich.Zone.ToUnix(new DateTime(2026, 1, 15, 15, 0, 0));
		SunHostValues s = SunHostValues.For(zurich, summer), w = SunHostValues.For(zurich, winter);
		Assert.Equal(1.0, s.ZoneHours);
		Assert.Equal(60, s.DaylightMinutes);
		Assert.Equal(1.0, w.ZoneHours);
		Assert.Equal(0, w.DaylightMinutes);
		Assert.Equal(new DateTime(2026, 7, 1, 15, 0, 0), s.Local);
		Assert.Equal(new DateTime(2026, 7, 1, 13, 0, 0), s.Utc);
		Assert.True(s.SunIsUp);
		Assert.Equal(90.0, s.NorthDeg, 9);
		Assert.InRange(s.Altitude, 50.0, 70.0);
		Assert.InRange(s.Azimuth, 200.0, 260.0);
		Assert.InRange(s.Intensity, 0.7, 1.0);
		SunSite lordHowe = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = -31.55, Longitude = 159.08, TimeZone = "Australia/Lord_Howe" } });
		SunHostValues lh = SunHostValues.For(lordHowe, lordHowe.Zone.ToUnix(new DateTime(2026, 1, 15, 12, 0, 0)));
		Assert.Equal(10.5, lh.ZoneHours);
		Assert.Equal(30, lh.DaylightMinutes);
		SunSite kolkata = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 22.57, Longitude = 88.36, TimeZone = "Asia/Kolkata" } });
		SunHostValues k = SunHostValues.For(kolkata, kolkata.Zone.ToUnix(new DateTime(2026, 5, 1, 12, 0, 0)));
		Assert.Equal(5.5, k.ZoneHours);
		Assert.Equal(0, k.DaylightMinutes);
		SunSite night = zurich;
		Assert.False(SunHostValues.For(night, night.Zone.ToUnix(new DateTime(2026, 7, 1, 2, 0, 0))).SunIsUp);
		Assert.Equal(0.0, SunHostValues.For(night, night.Zone.ToUnix(new DateTime(2026, 7, 1, 2, 0, 0))).Intensity);
	}

	[Fact]
	public void StandardOffsetIsFoundInBothHemispheres()
	{
		ZoneInfo santiago = TimeZoneDb.Find("America/Santiago");
		long jan = santiago.ToUnix(new DateTime(2026, 1, 15, 12, 0, 0)), jul = santiago.ToUnix(new DateTime(2026, 7, 15, 12, 0, 0));
		Assert.Equal(-10800, santiago.OffsetAt(jan));
		Assert.Equal(-14400, santiago.StandardOffsetAt(jan));
		Assert.Equal(-14400, santiago.StandardOffsetAt(jul));
		ZoneInfo dublin = TimeZoneDb.Find("Europe/Dublin");
		Assert.Equal(3600, dublin.OffsetAt(dublin.ToUnix(new DateTime(2026, 7, 15, 12, 0, 0))));
		Assert.Equal(0, dublin.OffsetAt(dublin.ToUnix(new DateTime(2026, 1, 15, 12, 0, 0))));
	}

	[Fact]
	public void HoursPerTriangleAndMeshColoursFollowTheResult()
	{
		var box = TriMesh.Box(0, 0, 0, 10, 10, 8);
		var meshes = new List<TriMesh> { box };
		var samples = Sampler.OnMesh(box, 2.0, SurfaceKind.Facades, 0);
		var hours = samples.Select(s => s.Normal.Y < -0.5 ? 6.0 : (s.Normal.Y > 0.5 ? 0.0 : 3.0)).ToArray();
		double[][] per = SunResultGeometry.HoursPerTriangle(meshes, samples, hours);
		Assert.Single(per);
		int southCount = 0, northCount = 0, nan = 0;
		for (int t = 0; t < box.TriangleCount; t++)
		{
			Vec3 n = box.Normal(t);
			if (double.IsNaN(per[0][t])) { nan++; continue; }
			if (n.Y < -0.5) { Assert.Equal(6.0, per[0][t], 9); southCount++; }
			if (n.Y > 0.5) { Assert.Equal(0.0, per[0][t], 9); northCount++; }
		}
		Assert.Equal(2, southCount);
		Assert.Equal(2, northCount);
		Assert.Equal(4, nan); // top and bottom were not measured
		SunResultGeometry.HoursMesh(box, per[0], 6.0, out double[] v, out int[] tri, out byte[] rgb, out int[] src);
		Assert.Equal(8 * 3, tri.Length);
		Assert.Equal(8, src.Length);
		Assert.Equal(tri.Length * 3, rgb.Length);
		// the colour of the most-sunny faces is the top of the ramp, of the shaded faces the bottom
		SunColors.Ramp(1.0, out byte r1, out byte g1, out byte b1);
		SunColors.Ramp(0.0, out byte r0, out byte g0, out byte b0);
		bool top = false, bottom = false;
		for (int i = 0; i < rgb.Length; i += 3)
		{
			top |= rgb[i] == r1 && rgb[i + 1] == g1 && rgb[i + 2] == b1;
			bottom |= rgb[i] == r0 && rgb[i + 1] == g0 && rgb[i + 2] == b0;
		}
		Assert.True(top && bottom);
	}

	[Fact]
	public void ColourRampIsMonotonicInLuminanceAndTheLegendIsNice()
	{
		double prev = -1;
		for (double t = 0; t <= 1.0001; t += 0.05)
		{
			double l = SunColors.Luminance(t);
			Assert.True(l >= prev - 1e-9, "luminance rises: " + t);
			prev = l;
		}
		Assert.True(SunColors.Luminance(0.0) < 0.05);
		Assert.True(SunColors.Luminance(0.5) > SunColors.Luminance(0.0));
		Assert.Equal(1.0, SunColors.NiceMax(0.3));
		Assert.Equal(5.0, SunColors.NiceMax(3.6));
		Assert.Equal(10.0, SunColors.NiceMax(7.0));
		Assert.Equal(25.0, SunColors.NiceMax(21.0));
		Assert.Equal(50.0, SunColors.NiceMax(26.0));
		Assert.Equal(new[] { 0.0, 2.0, 4.0, 6.0, 8.0, 10.0 }, SunColors.Classes(8.7, 5));
		Assert.Equal("0 - 2 h", SunColors.ClassLabel(0, 2, "h"));
		SunColors.Ramp(-3, out byte a, out _, out _);
		SunColors.Ramp(0, out byte b, out _, out _);
		Assert.Equal(b, a);
		SunColors.Ramp(double.NaN, out byte c, out _, out _);
		Assert.Equal(b, c);
	}

	[Fact]
	public void PatchesCoverOnlyShadowedCellsAndStayOnTheGround()
	{
		var scene = new ShadowScene(new[] { TriMesh.Box(0, 0, 0, 6, 6, 10) });
		var ground = GroundSurface.Plane(0);
		ShadowMap map = ShadowMap.Compute(scene, ground, -10, -10, 30, 30, 1.0, new SunFrame(0).Direction(180, 40), 1);
		SunResultGeometry.ShadowPatches(map, ground, 0.5, 0.05, out double[] v, out int[] t, out byte[] rgb);
		int shadowed = map.Lit.Count(x => x < 0.5f);
		Assert.Equal(shadowed * 4 * 3, v.Length);
		Assert.Equal(shadowed * 6, t.Length);
		Assert.Equal(v.Length, rgb.Length);
		for (int i = 2; i < v.Length; i += 3)
		{
			Assert.Equal(0.05, v[i], 9);
		}
		Assert.All(t, i => Assert.InRange(i, 0, v.Length / 3 - 1));
	}

	[Fact]
	public void ReportsAreWordedInBothLanguages()
	{
		SunSite site = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 35.01, Longitude = 135.77 } });
		DateTime local = new DateTime(2026, 4, 15, 15, 0, 0);
		SunPosition p = Solar.AtLocal(site.Observer, site.Zone, local);
		Assert.Contains("azimuth", SunReport.Position(site, local, p, false));
		Assert.Contains("azimut", SunReport.Position(site, local, p, true));
		Assert.Contains("UTC+09:00", SunReport.Position(site, local, p, false));
		SunDay d = SunEvents.ForDay(site.Observer, site.Zone, new DateTime(2026, 4, 15));
		Assert.Contains("Sunrise", SunReport.Day(d, false));
		Assert.Contains("Lever", SunReport.Day(d, true));
		IReadOnlyList<string> tw = SunReport.Twilight(d, true);
		Assert.Contains(tw, x => x.Contains("Aube civile"));
		Assert.Equal("south-west", SunReport.Compass(225.0, false));
		Assert.Equal("nord-nord-ouest", SunReport.Compass(340.0, true));
		Assert.Equal("north", SunReport.Compass(359.0, false));
		Assert.Equal("north", SunReport.Compass(-5.0, false));
		var polar = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 78.2, Longitude = 15.6, TimeZone = "Arctic/Longyearbyen" } });
		Assert.Contains("Polar day", SunReport.Day(SunEvents.ForDay(polar.Observer, polar.Zone, new DateTime(2026, 6, 21)), false));
		Assert.Contains("Nuit polaire", SunReport.Day(SunEvents.ForDay(polar.Observer, polar.Zone, new DateTime(2026, 12, 21)), true));
	}

	[Fact]
	public void HoursReportCountsClassesThatAddUpToAHundredPercent()
	{
		var scene = new ShadowScene(new[] { TriMesh.Plane(-100, -100, 100, 100, -50) });
		var site = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 46.95, Longitude = 7.45 } });
		var box = TriMesh.Box(0, 0, 0, 10, 10, 10);
		var samples = Sampler.OnMesh(box, 2.0, SurfaceKind.All);
		SunSchedule s = SunSchedule.Build(new SunStudyOptions { Observer = site.Observer, Zone = site.Zone, FirstDate = new DateTime(2026, 6, 21), LastDate = new DateTime(2026, 6, 21), Frame = site.Frame, StepMinutes = 20 });
		SunHoursResult r = SunStudy.Run(new ShadowScene(new[] { box }), samples, s);
		IReadOnlyList<string> lines = SunReport.HoursClasses(r, samples, 1.0, false, 6);
		Assert.Equal(6, lines.Count);
		double total = lines.Sum(l => double.Parse(l.Split(':')[1].Split('%')[0].Trim(), System.Globalization.CultureInfo.InvariantCulture));
		Assert.InRange(total, 99.5, 100.5);
		Assert.Contains("h:", lines[0]);
		string csv = SunReport.DailyCsv(r, s, false);
		Assert.StartsWith("date,hours of sun", csv);
		Assert.Contains("2026-06-21,15.68", csv);
		Assert.StartsWith("date,heures", SunReport.DailyCsv(r, s, true));
		Assert.Contains("Direct sun on the measured faces", SunReport.Hours(r, samples, false));
		Assert.Contains("Soleil direct sur les faces mesurées", SunReport.Hours(r, samples, true));
		Assert.NotNull(scene);
	}
}
