using System;
using System.Text.Json;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

/// <summary>The NREL SPA implementation against pvlib's (independent Python) implementation of the same algorithm.</summary>
public class SpaTests
{
	[Fact]
	public void MatchesPvlibToOneHundredMillionthOfADegree()
	{
		using JsonDocument doc = SunTestData.Load("spa_pvlib.json");
		int n = 0;
		double worstAz = 0, worstEl = 0, worstEot = 0;
		foreach (JsonElement c in doc.RootElement.GetProperty("cases").EnumerateArray())
		{
			SpaResult r = Spa.Compute(c.D("unix"), c.D("lat"), c.D("lon"), c.D("elev"), c.D("pressureHPa"), c.D("tempC"), c.D("deltaT"), c.D("refract"));
			double dAz = Math.Abs(AngleDiff(r.Azimuth, c.D("azimuth")));
			double dEl = Math.Abs(r.ElevationApparent - c.D("elevation"));
			double dEg = Math.Abs(r.ElevationGeometric - c.D("elevationGeometric"));
			double dEot = Math.Abs(r.EquationOfTimeMinutes - c.D("eot"));
			double dZ = Math.Abs(r.ZenithApparent - c.D("zenith"));
			double dR = Math.Abs(r.DistanceAu - c.D("distanceAu"));
			Assert.True(dAz < 1e-8, $"azimuth differs by {dAz} at {c}");
			Assert.True(dEl < 1e-8, $"elevation differs by {dEl} at {c}");
			Assert.True(dEg < 1e-8, $"geometric elevation differs by {dEg}");
			Assert.True(dZ < 1e-8);
			Assert.True(dEot < 1e-8, $"equation of time differs by {dEot}");
			Assert.True(dR < 1e-10, $"distance differs by {dR}");
			worstAz = Math.Max(worstAz, dAz);
			worstEl = Math.Max(worstEl, dEl);
			worstEot = Math.Max(worstEot, dEot);
			n++;
		}
		Assert.True(n >= 400, "fixtures: " + n);
	}

	internal static double AngleDiff(double a, double b)
	{
		double d = (a - b) % 360.0;
		if (d > 180) d -= 360;
		if (d < -180) d += 360;
		return d;
	}

	[Fact]
	public void DeltaTMatchesPvlibPolynomials()
	{
		using JsonDocument doc = SunTestData.Load("spa_pvlib.json");
		int n = 0;
		foreach (JsonElement c in doc.RootElement.GetProperty("deltat").EnumerateArray())
		{
			double expected = c.D("deltaT");
			double got = DeltaT.ForYearMonth(c.GetProperty("year").GetInt32(), c.GetProperty("month").GetInt32());
			Assert.True(Math.Abs(got - expected) < 1e-9 * Math.Max(1.0, Math.Abs(expected)), $"{c}: {got} vs {expected}");
			n++;
		}
		Assert.True(n > 400);
	}

	[Fact]
	public void KnownEphemerisValues()
	{
		// NREL SPA reference example (Reda & Andreas 2004, appendix A.5): 2003-10-17 12:30:30 at -7 h, 39.742476 N, -105.1786 E,
		// elevation 1830.14 m, pressure 820 mbar, temperature 11 C, Delta T 67 s: azimuth 194.34024 deg, zenith 50.11162 deg.
		var local = new DateTime(2003, 10, 17, 12, 30, 30, DateTimeKind.Utc);
		double unix = SunTime.ToUnixExact(local.AddHours(7));
		SpaResult r = Spa.Compute(unix, 39.742476, -105.1786, 1830.14, 820.0, 11.0, 67.0);
		Assert.Equal(194.34024, r.Azimuth, 4);
		Assert.Equal(50.11162, r.ZenithApparent, 4);
		Assert.Equal(2452930.312847, r.JulianDay, 5);
	}

	[Fact]
	public void SunriseSunsetAlgorithmOfThePaperAgreesWithRootFindingWithinSeconds()
	{
		using JsonDocument doc = SunTestData.Load("spa_pvlib.json");
		int n = 0;
		foreach (JsonElement c in doc.RootElement.GetProperty("sunrise").EnumerateArray())
		{
			double lat = c.D("lat"), lon = c.D("lon"), day = c.D("unixDay");
			// pvlib's transit/sunrise/sunset are computed for the UTC day; find ours near the pvlib instant
			var o = new Observer(lat, lon);
			double sr = c.D("sunrise"), ss = c.D("sunset"), tr = c.D("transit");
			double dt = c.D("deltaT");
			var rise = SunEvents.Crossings(o, sr - 3600, sr + 3600, SunEvents.SunriseElevationDeg, dt);
			Assert.NotEmpty(rise);
			double bestRise = double.MaxValue;
			foreach (var x in rise) bestRise = Math.Min(bestRise, Math.Abs(x.unix - sr));
			Assert.True(bestRise < 150.0, $"sunrise {bestRise} s from pvlib at {lat},{lon}");
			var set = SunEvents.Crossings(o, ss - 3600, ss + 3600, SunEvents.SunriseElevationDeg, dt);
			double bestSet = double.MaxValue;
			foreach (var x in set) bestSet = Math.Min(bestSet, Math.Abs(x.unix - ss));
			Assert.True(bestSet < 150.0, $"sunset {bestSet} s from pvlib at {lat},{lon}");
			var trs = SunEvents.Transits(o, tr - 3600, tr + 3600, dt);
			double bestTr = double.MaxValue;
			foreach (var x in trs) if (x.upper) bestTr = Math.Min(bestTr, Math.Abs(x.unix - tr));
			Assert.True(bestTr < 150.0, $"transit {bestTr} s from pvlib");
			n++;
		}
		Assert.True(n > 90);
	}
}
