using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Render;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m1: --moon lights the picture from the real Moon of that place and moment (position and phase), a night with the moon up is lit, a night with the moon down is dark and says so, and the disc has its phase.</summary>
[Collection("Localization")]
public sealed class RenderMoonTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-moon-" + Guid.NewGuid().ToString("N"));

	public RenderMoonTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	// labelled test-matrix places (name, latitude, longitude, zone)
	public static IEnumerable<object[]> Places()
	{
		yield return new object[] { "Utrecht", 52.09, 5.12, "Europe/Amsterdam" };
		yield return new object[] { "Valparaiso", -33.05, -71.62, "America/Santiago" };
		yield return new object[] { "Nairobi", -1.29, 36.82, "Africa/Nairobi" };
	}

	/// <summary>A local time of the year 2026 at which the sun is well down and the moon is up (<paramref name="moonUp"/>) or down, with a lit share of the disc of at least <paramref name="minLit"/>.</summary>
	private static DateTime Night(double lat, double lon, string zone, bool moonUp, double minLit)
	{
		Observer o = new Observer(lat, lon);
		ZoneInfo z = TimeZoneDb.Find(zone);
		DateTime local = new DateTime(2026, 1, 1, 0, 0, 0);
		for (int i = 0; i < 365 * 48; i++)
		{
			DateTime t = local.AddMinutes(30 * i);
			double unix = z.ToUnix(t);
			SunPosition s = Solar.At(o, unix);
			if (s.ElevationGeometric > -25.0)
			{
				continue;
			}
			MoonPosition m = Lunar.At(o, unix);
			if (moonUp ? (m.ElevationGeometric > 35.0 && m.IlluminatedFraction >= minLit) : (m.ElevationGeometric < -10.0))
			{
				return t;
			}
		}
		throw new InvalidOperationException("no such night in 2026");
	}

	private static PlaceRequest Request(double lat, double lon, string zone, DateTime local, bool moon)
	{
		return new PlaceRequest { Latitude = lat, Longitude = lon, TimeZone = zone, Local = local, Moon = moon };
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheLightComesFromTheDirectionOfTheMoonNotOfTheSun(string place, double lat, double lon, string zone)
	{
		DateTime t = Night(lat, lon, zone, true, 0.85);
		SunPlacing withMoon = SunPlacing.Compute(Request(lat, lon, zone, t, true));
		SunPlacing withSun = SunPlacing.Compute(Request(lat, lon, zone, t, false));
		Assert.True(withMoon.Ok && withSun.Ok);
		Assert.NotNull(withMoon.Moon);
		Assert.Null(withSun.Moon);
		// the light direction is the moon's: its height is the moon's elevation, and it is not the sun's direction
		Assert.Equal(Math.Sin(withMoon.Moon.ElevationGeometric * Math.PI / 180.0), withMoon.Direction.Z, 6);
		Assert.True(withMoon.Direction.Z > 0.5, place + ": moon height " + withMoon.Direction.Z);
		Assert.True(withSun.Direction.Z < 0, place + ": sun is down");
		double dot = V3.Dot(withMoon.Direction, withMoon.SunDirectionVector);
		double separation = Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) * 180.0 / Math.PI;
		Assert.InRange(separation, withMoon.Moon.ElongationDeg - 1.3, withMoon.Moon.ElongationDeg + 1.3);
		// the sky is given the moon, its phase and where the sun is, so that the disc can be drawn with its phase
		RenderScene scene = new RenderScene();
		SunPlacing.Apply(scene, Request(lat, lon, zone, t, true));
		Assert.Equal(withMoon.Direction.Z, scene.SunDirection.Z, 9);
		Assert.True(scene.Sky.Moon);
		Assert.InRange(scene.Sky.MoonIlluminatedFraction, 0.85, 1.0);
		Assert.True(scene.Place.MoonElevationDeg > 35.0);
		Assert.InRange(scene.Place.MoonIlluminatedFraction, 0.85, 1.0);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void ANightWithTheMoonUpIsLitAndANightWithTheMoonDownIsDarkAndSaysSo(string place, double lat, double lon, string zone)
	{
		DateTime up = Night(lat, lon, zone, true, 0.9);
		DateTime down = Night(lat, lon, zone, false, 0.0);
		double Mean(DateTime when, bool moon, out List<Msg> msgs)
		{
			List<Msg> m = new List<Msg>();
			QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 48, 27);
			plan.Denoise = false;
			RenderScene scene = SceneSource.Build(SourceKind.Demo, "", Request(lat, lon, zone, when, moon), plan, ViewKind.Aerial, 215.0, false, 1, m);
			ImageOutcome r = RenderPipeline.RenderImage(scene, plan, 1, 2, CancellationToken.None, null);
			Assert.True(r.Ok, place);
			m.AddRange(r.Messages);
			msgs = m;
			double s = 0;
			float[] rad = r.Result.Radiance;
			for (int i = 0; i < rad.Length; i++)
			{
				s += rad[i] * r.Result.ExposureScale;
			}
			return s / rad.Length;
		}
		double litMoon = Mean(up, true, out List<Msg> m1);
		double litNoMoon = Mean(up, false, out List<Msg> m2);
		double darkMoon = Mean(down, true, out List<Msg> m3);
		Assert.DoesNotContain(m1, m => m.Code == "W1087" || m.Code == "W1158");
		Assert.Contains(m3, m => m.Code == "W1158");
		Assert.DoesNotContain(m3, m => m.Code == "W1087");
		Assert.Contains(m2, m => m.Code == "W1087");
		Assert.True(litMoon > 0.0 && !double.IsNaN(litMoon));
		// the picture lit by the moon differs from the plain night and from the picture with the moon down: it holds the light of the moon
		Assert.NotEqual(litNoMoon, litMoon);
		Assert.True(litMoon > 2.0 * darkMoon, place + ": moonlit " + litMoon + " but moon down " + darkMoon);
	}

	[Fact]
	public void ThePhaseDecidesHowMuchLightTheMoonGives()
	{
		SkySettings full = new SkySettings { Moon = true, MoonPhaseAngleDeg = 0.0, MoonIlluminatedFraction = 1.0 };
		SkySettings quarter = new SkySettings { Moon = true, MoonPhaseAngleDeg = 90.0, MoonIlluminatedFraction = 0.5 };
		SkySettings crescent = new SkySettings { Moon = true, MoonPhaseAngleDeg = 150.0, MoonIlluminatedFraction = 0.067 };
		V3 high = new V3(0.0, 0.5, 0.8660254).Unit();
		double eFull = new SkyModel(high, full).SunIrradiance.Luma;
		double eQuarter = new SkyModel(high, quarter).SunIrradiance.Luma;
		double eCrescent = new SkyModel(high, crescent).SunIrradiance.Luma;
		Assert.True(eFull > eQuarter * 8.0 && eFull < eQuarter * 16.0, "full / quarter = " + eFull / eQuarter);
		Assert.True(eQuarter > eCrescent * 3.0);
		// near the horizon the same moon gives less: it shines through more air
		double eLow = new SkyModel(new V3(0.0, 0.9848, 0.1736).Unit(), full).SunIrradiance.Luma;
		Assert.True(eLow < eFull * 0.8 && eLow > eFull * 0.1, "low / high = " + eLow / eFull);
		// below the horizon: no light at all
		Assert.True(new SkyModel(new V3(0.0, 0.98, -0.2).Unit(), full).SunIrradiance.IsBlack);
		// the sun below the horizon in the old code also gave no moon: now the moon decides, not the sun
		Assert.True(new SkyModel(new V3(0.0, 0.8, 0.6).Unit(), full).HasSun);
	}

	[Fact]
	public void TheDiscShowsItsPhaseTheLitEdgeFacesTheSun()
	{
		V3 moon = new V3(0.0, 0.6, 0.8).Unit();
		V3 sunEast = new V3(1.0, 0.0, 0.0);
		SkySettings quarter = new SkySettings { Moon = true, MoonPhaseAngleDeg = 90.0, MoonIlluminatedFraction = 0.5, MoonSunDirection = sunEast };
		SkyModel q = new SkyModel(moon, quarter);
		moon.Basis(out V3 t, out V3 b);
		// the point of the disc on the side of the sun
		V3 toward = (sunEast - moon * V3.Dot(sunEast, moon)).Unit();
		double r = SkyModel.SunAngularRadius * 0.8;
		V3 lit = (moon + toward * Math.Tan(r)).Unit();
		V3 dark = (moon - toward * Math.Tan(r)).Unit();
		Assert.True(q.InSunDisc(lit), "the edge towards the sun is lit at first quarter");
		Assert.False(q.InSunDisc(dark), "the far edge is dark");
		Assert.True(q.InSunDisc(moon), "the middle line is on the terminator, the centre is lit");
		// full moon: both edges lit; new moon (almost): nothing of the disc
		SkyModel f = new SkyModel(moon, new SkySettings { Moon = true, MoonPhaseAngleDeg = 0.0, MoonIlluminatedFraction = 1.0, MoonSunDirection = -moon });
		Assert.True(f.InSunDisc(lit) && f.InSunDisc(dark));
		SkyModel n = new SkyModel(moon, new SkySettings { Moon = true, MoonPhaseAngleDeg = 179.0, MoonIlluminatedFraction = 0.0001, MoonSunDirection = sunEast });
		Assert.False(n.InSunDisc(dark));
		// the light disc of the sun is untouched
		SkyModel sun = new SkyModel(moon, new SkySettings());
		Assert.True(sun.InSunDisc(lit) && sun.InSunDisc(dark));
	}

	[Fact]
	public void TheCommandLinePrintsWhereTheMoonIsAndHowMuchOfItIsLit()
	{
		DateTime t = Night(52.09, 5.12, "Europe/Amsterdam", true, 0.9);
		StringWriter o = new StringWriter(), e = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render", "image", "--demo", "--lat", "52.09", "--lon", "5.12", "--tz", "Europe/Amsterdam", "--date", t.ToString("yyyy-MM-dd"), "--time", t.ToString("HH:mm"), "--moon", "--quality", "draft", "--width", "48", "--threads", "2", "--out", Path.Combine(_dir, "m.png") }, o, e);
		Assert.True(rc == 0, o.ToString() + e.ToString());
		Assert.Matches(@"Moon: azimuth \d+, elevation [-\d.]+ degrees, \d+ percent of the disc lit\.", o.ToString());
		Assert.DoesNotContain("W1087", o.ToString());
		StringWriter o2 = new StringWriter(), e2 = new StringWriter();
		rc = RenderCommandLine.Run(new[] { "render", "image", "--french", "--demo", "--lat", "52.09", "--lon", "5.12", "--tz", "Europe/Amsterdam", "--date", t.ToString("yyyy-MM-dd"), "--time", t.ToString("HH:mm"), "--moon", "--quality", "draft", "--width", "48", "--threads", "2", "--out", Path.Combine(_dir, "m2.png") }, o2, e2);
		Assert.Equal(0, rc);
		Assert.Contains("Lune : azimut", o2.ToString());
	}
}
