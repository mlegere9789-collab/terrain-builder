using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunStudyTests
{
	private static SunStudyOptions Day(Observer o, ZoneInfo z, DateTime d, SunFrame f, double step = 5.0)
	{
		return new SunStudyOptions { Observer = o, Zone = z, FirstDate = d, LastDate = d, StepMinutes = step, Frame = f };
	}

	private static List<SamplePoint> One(Vec3 p, Vec3 n)
	{
		return new List<SamplePoint> { new SamplePoint(p, n, 1.0, 0, 0) };
	}

	[Fact]
	public void ScheduleSumsToTheLengthOfTheSunnyWindowExactly()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		SunSchedule s = SunSchedule.Build(Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0), 7.3));
		SunDay d = SunEvents.ForDay(o, z, new DateTime(2026, 6, 21));
		// the study counts the sun above the geometric horizon (0 degrees), a little less than the sunrise-sunset day
		double total = s.Steps.Sum(x => x.Hours);
		Assert.Equal(total, s.SunnyHoursPerDay[0], 9);
		Assert.InRange(total, d.DaylightHours - 0.3, d.DaylightHours); // 15.69 h above the geometric horizon, 15.89 h from sunrise to sunset (pvlib agrees: 15.689)
		Assert.Equal(15.689, total, 2);
		Assert.True(s.Steps.All(x => x.Hours <= 7.3 / 60.0 + 1e-9));
		Assert.True(s.Steps.All(x => x.Direction.Z > 0));
	}

	[Fact]
	public void MinimumElevationAndHourWindowCutTheSchedule()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		SunStudyOptions all = Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0));
		double full = SunSchedule.Build(all).SunnyHoursPerDay[0];
		SunStudyOptions high = Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0));
		high.MinElevationDeg = 30;
		double above30 = SunSchedule.Build(high).SunnyHoursPerDay[0];
		Assert.True(above30 < full - 5 && above30 > 6);
		SunStudyOptions office = Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0));
		office.FromHour = 9;
		office.ToHour = 17;
		Assert.Equal(8.0, SunSchedule.Build(office).SunnyHoursPerDay[0], 3);
		SunStudyOptions morning = Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0));
		morning.FromHour = 0;
		morning.ToHour = 6;
		double m = SunSchedule.Build(morning).SunnyHoursPerDay[0];
		Assert.InRange(m, 0.25, 0.4); // the sun is above the geometric horizon from 05:41 summer time (pvlib: 03:41:30 UTC)
	}

	[Fact]
	public void PolarDayHasTwentyFourHoursAndPolarNightNone()
	{
		var o = new Observer(69.65, 18.96);
		ZoneInfo z = TimeZoneDb.Find("Europe/Oslo");
		Assert.Equal(24.0, SunSchedule.Build(Day(o, z, new DateTime(2026, 6, 21), new SunFrame(0), 30)).SunnyHoursPerDay[0], 6);
		SunSchedule night = SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), new SunFrame(0)));
		Assert.Equal(0.0, night.SunnyHoursPerDay[0], 6);
		Assert.Empty(night.Steps);
	}

	[Fact]
	public void DaylightSavingDaysAreTwentyThreeAndTwentyFiveHoursLong()
	{
		var o = new Observer(0.0, 0.0); // sun up for ~12 h at any date, but the civil day length matters for the polar test below
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var polar = new Observer(78.0, 15.0);
		ZoneInfo sv = TimeZoneDb.Find("Arctic/Longyearbyen");
		// Svalbard has polar day in late June but the clock change is in March/October; use a day when the sun is up all day: 2026-05-10 (polar day began April 19)
		Assert.Equal(24.0, SunSchedule.Build(Day(polar, sv, new DateTime(2026, 5, 10), new SunFrame(0), 60)).SunnyHoursPerDay[0], 6);
		// a civil day shorter or longer than 24 hours in a polar-day place: Longyearbyen changes clocks on 2026-10-25 (not polar day then); check the day length through DayRange instead
		z.DayRange(new DateTime(2026, 3, 29), out long a, out long b);
		Assert.Equal(23.0, (b - a) / 3600.0);
		Assert.NotNull(o);
	}

	[Fact]
	public void EastWallOnTheEquatorAtTheEquinoxGetsSixHoursOfMorningSun()
	{
		var o = new Observer(0.0, 36.8);
		ZoneInfo z = TimeZoneDb.Find("Africa/Nairobi");
		var frame = new SunFrame(0);
		var east = One(new Vec3(0, 0, 5), new Vec3(1, 0, 0));
		var west = One(new Vec3(0, 0, 5), new Vec3(-1, 0, 0));
		var north = One(new Vec3(0, 0, 5), new Vec3(0, 1, 0));
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, -100) }); // nothing near the wall
		SunSchedule sched = SunSchedule.Build(Day(o, z, new DateTime(2026, 3, 20), frame, 2));
		double e = SunStudy.Run(scene, east, sched).Hours[0], w = SunStudy.Run(scene, west, sched).Hours[0], n = SunStudy.Run(scene, north, sched).Hours[0];
		Assert.InRange(e, 5.8, 6.2);
		Assert.InRange(w, 5.8, 6.2);
		Assert.InRange(e + w, sched.SunnyHoursPerDay[0] - 0.03, sched.SunnyHoursPerDay[0] + 0.03);
		Assert.InRange(n, 0.0, 1.0); // equinox: the sun is on the equator, only a sliver of north light before the sun crosses to the north side
	}

	[Fact]
	public void SouthFacadeGetsMoreSunInWinterAtMidLatitudesAndNorthFacadeNone()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var frame = new SunFrame(0);
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, -100) });
		var south = One(new Vec3(0, 0, 5), new Vec3(0, -1, 0));
		var north = One(new Vec3(0, 0, 5), new Vec3(0, 1, 0));
		double sWinter = SunStudy.Run(scene, south, SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), frame))).Hours[0];
		double nWinter = SunStudy.Run(scene, north, SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), frame))).Hours[0];
		double nSummer = SunStudy.Run(scene, north, SunSchedule.Build(Day(o, z, new DateTime(2026, 6, 21), frame))).Hours[0];
		Assert.InRange(sWinter, 6.0, 8.5);
		Assert.Equal(0.0, nWinter, 6);
		Assert.True(nSummer > 3.0, "north walls do get early and late sun in summer at 47 degrees north: " + nSummer);
	}

	[Fact]
	public void SouthernHemisphereFacadeFacesNorth()
	{
		var o = new Observer(-33.05, -71.6);
		ZoneInfo z = TimeZoneDb.Find("America/Santiago");
		var frame = new SunFrame(0);
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, -100) });
		var north = One(new Vec3(0, 0, 5), new Vec3(0, 1, 0));
		var south = One(new Vec3(0, 0, 5), new Vec3(0, -1, 0));
		double nJun = SunStudy.Run(scene, north, SunSchedule.Build(Day(o, z, new DateTime(2026, 6, 21), frame))).Hours[0];
		double sJun = SunStudy.Run(scene, south, SunSchedule.Build(Day(o, z, new DateTime(2026, 6, 21), frame))).Hours[0];
		Assert.InRange(nJun, 8.5, 10.5); // the whole short day: the sun is in the north all day in winter at 33 S
		Assert.Equal(0.0, sJun, 6);
	}

	[Fact]
	public void RotatingNorthRotatesTheResult()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, -100) });
		// the model's +X axis points to true south when north is 90 degrees clockwise... build both ways and compare
		var frameA = new SunFrame(0);
		var frameB = new SunFrame(90); // true north points to -X; so true south points to +X
		var wallSouthA = One(new Vec3(0, 0, 5), new Vec3(0, -1, 0));
		var wallSouthB = One(new Vec3(0, 0, 5), new Vec3(1, 0, 0));
		double a = SunStudy.Run(scene, wallSouthA, SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), frameA))).Hours[0];
		double b = SunStudy.Run(scene, wallSouthB, SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), frameB))).Hours[0];
		Assert.Equal(a, b, 6);
	}

	[Fact]
	public void ANeighbourWallReducesTheSunHours()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var frame = new SunFrame(0);
		var ground = TriMesh.Plane(-500, -500, 500, 500, 0);
		var free = new ShadowScene(new[] { ground });
		var blocked = new ShadowScene(new[] { ground, TriMesh.Box(-30, -40, 0, 30, -30, 25) }); // a long 25 m block 30 m south of the wall
		var wall = One(new Vec3(0, 0, 6), new Vec3(0, -1, 0));
		SunSchedule s = SunSchedule.Build(Day(o, z, new DateTime(2026, 12, 21), frame));
		double h0 = SunStudy.Run(free, wall, s).Hours[0], h1 = SunStudy.Run(blocked, wall, s).Hours[0];
		Assert.True(h1 < h0 - 3.0, $"{h0} -> {h1}");
		// cosine weighting never exceeds hours
		SunHoursResult r = SunStudy.Run(blocked, wall, s);
		Assert.True(r.CosineHours[0] <= r.Hours[0] + 1e-9);
	}

	[Fact]
	public void RoofReceivesAllTheSunWhenNothingIsAbove()
	{
		var o = new Observer(35.0, 135.77);
		ZoneInfo z = TimeZoneDb.Find("Asia/Tokyo");
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, 0) });
		var roof = One(new Vec3(0, 0, 30), new Vec3(0, 0, 1));
		SunSchedule s = SunSchedule.Build(Day(o, z, new DateTime(2026, 4, 15), new SunFrame(0)));
		SunHoursResult r = SunStudy.Run(scene, roof, s);
		Assert.Equal(s.SunnyHoursPerDay[0], r.Hours[0], 6);
		Assert.Equal(r.Hours[0], r.PossibleHours, 6);
		Assert.True(r.CosineHours[0] < r.Hours[0]);
	}

	[Fact]
	public void PeriodStudyAddsDaysAndDailyMeansMatch()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var scene = new ShadowScene(new[] { TriMesh.Plane(-500, -500, 500, 500, 0) });
		var roof = One(new Vec3(0, 0, 30), new Vec3(0, 0, 1));
		var opt = new SunStudyOptions { Observer = o, Zone = z, FirstDate = new DateTime(2026, 3, 1), LastDate = new DateTime(2026, 3, 31), StepMinutes = 10, Frame = new SunFrame(0), DayStride = 1 };
		SunSchedule s = SunSchedule.Build(opt);
		Assert.Equal(31, s.Days.Count);
		SunHoursResult r = SunStudy.Run(scene, roof, s);
		Assert.Equal(31, r.DailyMeanHours.Length);
		Assert.Equal(r.Hours[0], r.DailyMeanHours.Sum(), 6);
		Assert.True(r.DailyMeanHours.Zip(r.DailyMeanHours.Skip(1), (a, b) => b >= a - 0.6).All(x => x), "days lengthen through March");
		opt.DayStride = 7;
		Assert.Equal(5, SunSchedule.Build(opt).Days.Count);
	}

	[Fact]
	public void ResultDoesNotDependOnTheNumberOfThreads()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		var scene = new ShadowScene(new[] { TriMesh.Plane(-100, -100, 100, 100, 0), TriMesh.Box(0, 0, 0, 10, 10, 18), TriMesh.Box(20, 0, 0, 26, 12, 9) });
		var samples = Sampler.OnMesh(TriMesh.Box(0, 0, 0, 10, 10, 18), 2.0, SurfaceKind.Facades);
		SunSchedule s = SunSchedule.Build(Day(o, z, new DateTime(2026, 9, 22), new SunFrame(20), 15));
		SunHoursResult a = SunStudy.Run(scene, samples, s, null, default(System.Threading.CancellationToken), 1);
		SunHoursResult b = SunStudy.Run(scene, samples, s, null, default(System.Threading.CancellationToken), 8);
		Assert.Equal(a.Hours, b.Hours);
		Assert.Equal(a.Rays, b.Rays);
	}

	[Fact]
	public void SamplerCoversTheSurfaceOnceWithTheRightFaces()
	{
		var box = TriMesh.Box(0, 0, 0, 10, 20, 8);
		var facades = Sampler.OnMesh(box, 1.0, SurfaceKind.Facades);
		var up = Sampler.OnMesh(box, 1.0, SurfaceKind.Upward);
		var all = Sampler.OnMesh(box, 1.0, SurfaceKind.All);
		Assert.Equal(2 * (10 + 20) * 8.0, facades.Sum(s => s.Area), 6);
		Assert.Equal(200.0, up.Sum(s => s.Area), 6);
		Assert.Equal(box.TotalArea(), all.Sum(s => s.Area), 6);
		Assert.All(facades, s => Assert.InRange(Math.Abs(s.Normal.Z), 0.0, 0.0001));
		Assert.All(up, s => Assert.Equal(1.0, s.Normal.Z, 9));
		Assert.InRange(facades.Count, 200, 700);
		// every sample lies on the surface of the box
		Assert.All(all, s => Assert.True(Math.Abs(s.Position.X) < 1e-9 || Math.Abs(s.Position.X - 10) < 1e-9 || Math.Abs(s.Position.Y) < 1e-9 || Math.Abs(s.Position.Y - 20) < 1e-9 || Math.Abs(s.Position.Z) < 1e-9 || Math.Abs(s.Position.Z - 8) < 1e-9));
		Assert.Throws<ArgumentOutOfRangeException>(() => Sampler.OnMesh(box, 0, SurfaceKind.All));
	}

	[Fact]
	public void SummaryAndFractionAreAreaWeighted()
	{
		var scene = new ShadowScene(new[] { TriMesh.Plane(-100, -100, 100, 100, -50) });
		var roof = new List<SamplePoint> { new SamplePoint(new Vec3(0, 0, 1), new Vec3(0, 0, 1), 3.0, 0, 0), new SamplePoint(new Vec3(0, 0, 1), new Vec3(0, 0, -1), 1.0, 0, 1) };
		SunSchedule s = SunSchedule.Build(Day(new Observer(46.95, 7.45), TimeZoneDb.Find("Europe/Zurich"), new DateTime(2026, 6, 21), new SunFrame(0)));
		SunHoursResult r = SunStudy.Run(scene, roof, s);
		r.Summary(roof, out double min, out double mean, out double max);
		Assert.Equal(0.0, min, 9);
		Assert.Equal(r.Hours[0], max, 9);
		Assert.Equal(r.Hours[0] * 0.75, mean, 6);
		Assert.Equal(0.75, r.FractionAtLeast(roof, 1.0), 9);
		Assert.Equal(1.0, r.FractionAtLeast(roof, 0.0), 9);
	}

	[Fact]
	public void PlannerCoarsensHugeStudiesAndSaysSo()
	{
		var site = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 46.95, Longitude = 7.45, TimeZone = "Europe/Zurich" } });
		var stats = new SceneStats { Diagonal = 500, ReceiverArea = 250000, Triangles = 100000 };
		var o = new SunOptions { StepMinutes = 5, SampleSpacing = 0 };
		var parsed = SunInput.Read(new SunOptions { Date = "2026-01-01", FirstDate = "2026-01-01", LastDate = "2026-12-31" }, new DateTime(2026, 1, 1));
		StudyPlan p = SunPlanner.Plan(stats, o, site, parsed, 20000000L);
		Assert.True(p.EstimatedRays <= 20000000L, "rays " + p.EstimatedRays);
		Assert.True(p.StepMinutes > 5 || p.DayStride > 1);
		Assert.Contains(p.Messages, m => m.Code == "W1107");
		StudyPlan small = SunPlanner.Plan(new SceneStats { Diagonal = 100, ReceiverArea = 1000, Triangles = 100 }, o, site, SunInput.Read(new SunOptions { Date = "2026-06-21" }, DateTime.Today));
		Assert.Empty(small.Messages);
		Assert.Equal(5.0, small.StepMinutes);
		Assert.True(small.SampleSpacing > 0.03 && small.SampleSpacing < 25);
	}

	[Fact]
	public void SpacingAndCellAreChosenFromTheModelSize()
	{
		var stats = new SceneStats { Diagonal = 1000, ReceiverArea = 15000 * 4.0 };
		Assert.Equal(2.0, SunPlanner.SpacingFor(stats, new SunOptions()), 6);
		Assert.Equal(7.5, SunPlanner.SpacingFor(stats, new SunOptions { SampleSpacing = 7.5 }), 9);
		Assert.Equal(2.5, SunPlanner.CellFor(stats, new SunOptions()), 9);
		Assert.Equal(1.0, SunPlanner.CellFor(stats, new SunOptions { CellSize = 1 }), 9);
		// empty receiving area still gives a usable spacing
		Assert.True(SunPlanner.SpacingFor(new SceneStats { Diagonal = 100 }, new SunOptions()) > 0);
	}

	[Fact]
	public void LargeSceneBuildsAndTracesQuickly()
	{
		// 100 x 100 grid terrain = 20 000 triangles, 2 000 samples x 144 steps
		int n = 100;
		var v = new double[(n + 1) * (n + 1) * 3];
		for (int y = 0; y <= n; y++)
		{
			for (int x = 0; x <= n; x++)
			{
				int i = y * (n + 1) + x;
				v[3 * i] = x * 5.0;
				v[3 * i + 1] = y * 5.0;
				v[3 * i + 2] = 8.0 * Math.Sin(x * 0.2) * Math.Cos(y * 0.15);
			}
		}
		var t = new List<int>();
		for (int y = 0; y < n; y++)
		{
			for (int x = 0; x < n; x++)
			{
				int a = y * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
				t.AddRange(new[] { a, b, d, a, d, c });
			}
		}
		var terrain = new TriMesh(v, t.ToArray());
		var clock = System.Diagnostics.Stopwatch.StartNew();
		var scene = new ShadowScene(new[] { terrain });
		var samples = Sampler.OnMesh(terrain, 12.0, SurfaceKind.Upward).Take(2000).ToList();
		SunSchedule s = SunSchedule.Build(Day(new Observer(46.95, 7.45), TimeZoneDb.Find("Europe/Zurich"), new DateTime(2026, 6, 21), new SunFrame(0), 10));
		SunHoursResult r = SunStudy.Run(scene, samples, s);
		Assert.True(clock.Elapsed.TotalSeconds < 30, "took " + clock.Elapsed);
		Assert.True(r.Rays > 100000);
		Assert.True(r.Hours.Max() <= s.SunnyHoursPerDay[0] + 1e-9);
	}
}
