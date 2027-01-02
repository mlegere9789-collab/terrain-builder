using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAN;

/// <summary>AN-3: a star field when the sun is well below the horizon and there is no cloud.</summary>
public class AnStarTests
{
	private static V3 Dir(double elevationDeg)
	{
		return new V3(Math.Cos(elevationDeg * Rm.DegToRad), 0, Math.Sin(elevationDeg * Rm.DegToRad));
	}

	/// <summary>The number of directions of a fine fan above 20 degrees that are far brighter than the sky around them.</summary>
	private static int BrightPoints(SkyModel sky)
	{
		List<double> v = new List<double>();
		const int n = 200000;
		for (int i = 0; i < n; i++)
		{
			double z = 0.35 + 0.6 * ((i + 0.5) / n), az = i * 2.399963229728653;
			double r = Math.Sqrt(1 - z * z);
			V3 d = new V3(r * Math.Cos(az), r * Math.Sin(az), z);
			if (V3.Dot(d, sky.SunDirection) < 0.999)
			{
				v.Add(sky.RadianceWithSun(d).G);
			}
		}
		List<double> sorted = v.OrderBy(x => x).ToList();
		double median = sorted[sorted.Count / 2];
		return v.Count(x => x > 8.0 * median);
	}

	[Fact]
	public void TheNightSkyHasBrightPoints()
	{
		int b = BrightPoints(new SkyModel(Dir(-30), new SkySettings()));
		Assert.InRange(b, 50, 4000);
	}

	[Fact]
	public void TwilightOvercastAndDayHaveNone()
	{
		Assert.Equal(0, BrightPoints(new SkyModel(Dir(-3), new SkySettings())));
		Assert.Equal(0, BrightPoints(new SkyModel(Dir(-30), new SkySettings { CloudCover = 1.0 })));
		Assert.Equal(0, BrightPoints(new SkyModel(Dir(40), new SkySettings())));
	}

	[Fact]
	public void TheStarsStayPutAndDoNotFollowTheCloudSeed()
	{
		SkyModel a = new SkyModel(Dir(-30), new SkySettings());
		SkyModel b = new SkyModel(Dir(-30), new SkySettings { CloudSeed = 99 });
		for (int i = 0; i < 20000; i++)
		{
			double z = 0.2 + 0.7 * ((i + 0.5) / 20000.0), az = i * 2.399963229728653;
			double r = Math.Sqrt(1 - z * z);
			V3 d = new V3(r * Math.Cos(az), r * Math.Sin(az), z);
			Assert.Equal(a.RadianceWithSun(d).G, b.RadianceWithSun(d).G);
		}
	}

	[Fact]
	public void WithTheMoonTheStarsFollowTheRealSunAndDimWithAFullMoon()
	{
		Func<double, double, SkyModel> moon = (sunElevation, lit) => new SkyModel(Dir(40), new SkySettings { Moon = true, MoonSunDirection = Dir(sunElevation), MoonIlluminatedFraction = lit, MoonPhaseAngleDeg = Math.Acos(2 * lit - 1) / Rm.DegToRad });
		Assert.True(BrightPoints(moon(-30, 0.1)) > 0);
		Assert.Equal(0, BrightPoints(moon(30, 0.5)));
		// a full moon washes out the faint stars
		Assert.True(BrightPoints(moon(-30, 1.0)) < BrightPoints(moon(-30, 0.1)));
	}

	[Fact]
	public void ARenderedNightShowsPointsOfLight()
	{
		RenderScene s = RenderTestKit.Scene(new SkySettings(), Dir(-30));
		s.Camera = new RenderCamera { Eye = V3.Zero, Target = new V3(0, 10, 12), Up = V3.UnitZ, FovDeg = 40 };
		RenderSettings rs = RenderTestKit.Linear(320, 240, 4, 1);
		rs.AutoExposure = true;
		rs.ToneMap = ToneMapKind.Filmic;
		byte[] px = RenderTestKit.Render(s, rs).ToSrgb8();
		int[] green = px.Where((v, i) => i % 3 == 1).Select(v => (int)v).OrderBy(v => v).ToArray();
		int median = green[green.Length / 2];
		int bright = green.Count(v => v > median + 60);
		Assert.InRange(bright, 5, green.Length / 50);
	}
}
