using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAJ;

/// <summary>Fix round AJ: white balance, bloom, vignette, fog, procedural clouds, and the command line and settings of depth of field.</summary>
public class AjPictureTests
{
	private static RenderScene Grey(double level = 0.18)
	{
		return RenderTestKit.Scene(RenderTestKit.Furnace(level), V3.UnitZ);
	}

	private static byte[] Srgb(RenderScene s, int w = 41, int h = 41)
	{
		s.Camera = RenderTestKit.LookAt(new V3(0, -10, 0), V3.Zero);
		return RenderTestKit.Render(s, RenderTestKit.Linear(w, h, 1)).ToSrgb8();
	}

	private static int At(byte[] p, int w, int x, int y, int channel) => p[3 * (y * w + x) + channel];

	private static double Linear(int srgb)
	{
		double c = srgb / 255.0;
		return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
	}

	[Fact]
	public void WhiteBalanceMakesGreyBlueForAWarmReferenceAndWarmForACoolOne()
	{
		byte[] plain = Srgb(Grey());
		Assert.Equal(At(plain, 41, 20, 20, 0), At(plain, 41, 20, 20, 2));
		RenderScene warmLight = Grey();
		warmLight.Effects.WhiteBalanceK = 3000;
		byte[] a = Srgb(warmLight);
		Assert.True(At(a, 41, 20, 20, 2) > At(a, 41, 20, 20, 0) + 20, "3000 K must give a blue cast");
		RenderScene coolLight = Grey();
		coolLight.Effects.WhiteBalanceK = 12000;
		byte[] b = Srgb(coolLight);
		Assert.True(At(b, 41, 20, 20, 0) > At(b, 41, 20, 20, 2) + 10, "12000 K must give a warm cast");
		RenderScene neutral = Grey();
		neutral.Effects.WhiteBalanceK = 6500;
		Assert.Equal(plain, Srgb(neutral));
	}

	[Fact]
	public void VignetteDarkensTheCornersAndKeepsTheMiddle()
	{
		byte[] plain = Srgb(Grey(0.5));
		RenderScene s = Grey(0.5);
		s.Effects.Vignette = 0.8;
		byte[] v = Srgb(s);
		Assert.Equal(At(plain, 41, 20, 20, 1), At(v, 41, 20, 20, 1));
		double corner = Linear(At(v, 41, 0, 0, 1)), middle = Linear(At(v, 41, 20, 20, 1));
		// at a corner r is almost 1, so the light left is 1 - 0.8 x r x r
		double r2 = Math.Pow(20.0 / 20.5, 2);
		Assert.Equal(1.0 - 0.8 * r2, corner / middle, 1);
	}

	[Fact]
	public void BloomSpreadsLightAroundABrightPixelAndLeavesADarkPictureAlone()
	{
		RenderResult r = new RenderResult { Width = 101, Height = 101, Radiance = new float[101 * 101 * 3], ExposureScale = 1.0, ToneMap = ToneMapKind.Linear };
		int c = 3 * (50 * 101 + 50);
		r.Radiance[c] = r.Radiance[c + 1] = r.Radiance[c + 2] = 500f;
		byte[] plain = r.ToSrgb8();
		Assert.Equal(0, At(plain, 101, 53, 50, 1));
		r.Effects = new PictureEffects { Bloom = 0.5 };
		byte[] glow = r.ToSrgb8();
		Assert.True(At(glow, 101, 53, 50, 1) > 20, "near: " + At(glow, 101, 53, 50, 1));
		Assert.True(At(glow, 101, 53, 50, 1) >= At(glow, 101, 70, 50, 1));
		Assert.Equal(At(glow, 101, 53, 50, 1), At(glow, 101, 47, 50, 1));
		Array.Clear(r.Radiance, 0, r.Radiance.Length);
		for (int i = 0; i < r.Radiance.Length; i++)
		{
			r.Radiance[i] = 0.5f;
		}
		byte[] below = r.ToSrgb8();
		r.Effects = null;
		Assert.Equal(r.ToSrgb8(), below);
	}

	[Fact]
	public void FogHidesADistantBlackWallByTheAmountOfTheVisibility()
	{
		Func<double, double, double> wall = (visibility, distance) =>
		{
			RenderScene s = RenderTestKit.Scene(new SkySettings { Turbidity = 3, NoSun = true, FogVisibilityM = visibility }, V3.UnitZ);
			int black = s.AddMaterial(new SceneMaterial { BaseColor = Col.Black, Roughness = 1.0, Ior = 1.0 });
			// a wall that faces the camera, which stands two metres above the lowest point of the scene (the foot of the wall)
			s.AddObject(Prims.Box("wall", new V3(-400, distance, -12), new V3(400, distance + 1, 400), black));
			s.Camera = RenderTestKit.LookAt(new V3(0, 0, -10), new V3(0, distance, -10), 1.2);
			return RenderTestKit.CentreMean(RenderTestKit.Render(s, RenderTestKit.Linear(9, 9, 4, 1)), 0.3);
		};
		Assert.Equal(0.0, wall(0, 100), 6);
		double near = wall(1000, 100), far = wall(1000, 500), thick = wall(100, 500);
		double sky = thick; // 98 percent and more of fog
		Assert.True(near > 0.0 && far > near);
		Assert.Equal(1.0 - Math.Exp(-3.912 * 100 / 1000), near / sky, 2);
		Assert.Equal(1.0 - Math.Exp(-3.912 * 500 / 1000), far / sky, 2);
	}

	[Fact]
	public void CloudsBreakUpTheSkyTheSameWayEveryTimeAndOnlyWhenAsked()
	{
		V3 sun = new V3(0.3, 0.4, 0.8);
		SkyModel clear = new SkyModel(sun, new SkySettings());
		SkyModel none = new SkyModel(sun, new SkySettings { Clouds = 0.0, CloudSeed = 9 });
		SkyModel some = new SkyModel(sun, new SkySettings { Clouds = 0.5 });
		SkyModel again = new SkyModel(sun, new SkySettings { Clouds = 0.5 });
		SkyModel other = new SkyModel(sun, new SkySettings { Clouds = 0.5, CloudSeed = 2 });
		int covered = 0, differs = 0, n = 0;
		for (int i = 0; i < 400; i++)
		{
			double az = i * 2.399963, z = 0.15 + 0.8 * ((i + 0.5) / 400.0);
			V3 d = new V3(Math.Cos(az) * Math.Sqrt(1 - z * z), Math.Sin(az) * Math.Sqrt(1 - z * z), z);
			Assert.Equal(clear.Radiance(d).G, none.Radiance(d).G);
			Assert.Equal(some.Radiance(d).G, again.Radiance(d).G);
			n++;
			if (Math.Abs(some.Radiance(d).G - clear.Radiance(d).G) > 0.05 * clear.Radiance(d).G)
			{
				covered++;
			}
			if (Math.Abs(some.Radiance(d).G - other.Radiance(d).G) > 0.05 * clear.Radiance(d).G)
			{
				differs++;
			}
		}
		Assert.InRange(covered / (double)n, 0.2, 0.8);
		Assert.True(differs > n / 10, "another seed gives other clouds: " + differs);
		// below the horizon there are no clouds
		Assert.Equal(clear.Radiance(new V3(0, 1, -0.5).Unit()).G, some.Radiance(new V3(0, 1, -0.5).Unit()).G);
	}

	[Fact]
	public void TheSettingsReachTheSceneTheCameraAndTheSky()
	{
		RenderOptions o = new RenderOptions { LensRadiusM = 0.4, FocusDistanceM = 33, WhiteBalanceK = 4000, Bloom = 0.3, Vignette = 0.2, FogVisibilityM = 900, Clouds = 0.6, Seed = 5, ExposureEv = 1.5 };
		RenderScene s = new RenderScene();
		RenderSetup.ApplyPicture(o, s);
		Assert.Equal(0.4, s.Camera.LensRadius);
		Assert.Equal(33.0, s.Camera.FocusDistance);
		Assert.Equal(1.5, s.ExposureEv);
		Assert.Equal(4000.0, s.Effects.WhiteBalanceK);
		Assert.Equal(0.3, s.Effects.Bloom);
		Assert.Equal(0.2, s.Effects.Vignette);
		PlaceRequest p = RenderSetup.PlaceOf(Terra.Sun.SunSiteResolver.Resolve(new Terra.Sun.SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 10, Longitude = 20, NorthMode = SunNorthMode.Manual } }), new DateTime(2026, 6, 1, 12, 0, 0), o);
		Assert.Equal(900.0, p.FogVisibilityM);
		Assert.Equal(0.6, p.Clouds);
		Assert.Equal(5, p.CloudSeed);
	}

	[Fact]
	public void AChangeOfTheLensRedrawsAndAChangeOfTheWeatherStartsAgain()
	{
		RenderScene s = Grey();
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 64, 48);
		ProgressiveState before = ProgressiveState.Of(s, plan, 0);
		s.Effects.Vignette = 0.5;
		Assert.Equal(ProgressiveChange.DisplayOnly, ProgressiveRules.Compare(before, ProgressiveState.Of(s, plan, 0)));
		s.Sky.FogVisibilityM = 500;
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(before, ProgressiveState.Of(s, plan, 0)));
	}

	private static (int Code, string Out, byte[] Png) Cli(params string[] extra)
	{
		string file = Path.Combine(Path.GetTempPath(), "aj-" + Guid.NewGuid().ToString("N") + ".png");
		string[] args = new[] { "image", "--demo", "--lat", "35", "--lon", "135", "--tz", "UTC+09:00", "--date", "2026-06-21", "--time", "15:00", "--quality", "draft", "--width", "64", "--height", "48", "--threads", "2", "--out", file }.Concat(extra).ToArray();
		StringWriter o = new StringWriter(), e = new StringWriter();
		int code = RenderCommandLine.Run(args, o, e);
		byte[] png = File.Exists(file) ? File.ReadAllBytes(file) : null;
		File.Delete(file);
		return (code, o.ToString() + e.ToString(), png);
	}

	[Theory]
	[InlineData("--aperture", "3")]
	[InlineData("--white-balance", "3000")]
	[InlineData("--bloom", "1")]
	[InlineData("--vignette", "0.9")]
	[InlineData("--fog", "150")]
	[InlineData("--clouds", "0.7")]
	[InlineData("--tonemap", "linear")]
	public void TheCommandLineOptionChangesThePicture(string option, string value)
	{
		// bloom and clouds need the sky in the picture
		string[] view = option == "--bloom" ? new[] { "--view", "street", "--exposure", "2" } : new[] { "--view", "street" };
		var plain = Cli(view);
		var changed = Cli(view.Concat(new[] { option, value }).ToArray());
		if (option == "--aperture")
		{
			plain = Cli();
			changed = Cli("--aperture", value, "--focus", "3");
		}
		Assert.True(plain.Code == 0, plain.Out);
		Assert.True(changed.Code == 0, changed.Out);
		Assert.NotEqual(plain.Png, changed.Png);
	}

	[Theory]
	[InlineData("--aperture", "11")]
	[InlineData("--focus", "-1")]
	[InlineData("--white-balance", "500")]
	[InlineData("--bloom", "2")]
	[InlineData("--vignette", "-0.5")]
	[InlineData("--fog", "-3")]
	[InlineData("--clouds", "1.5")]
	public void ValuesOutOfRangeAreRefusedWithE1225(string option, string value)
	{
		var r = Cli(option, value);
		Assert.Equal(3, r.Code);
		Assert.Contains("E1225", r.Out);
		Assert.Contains(option, r.Out);
	}

	[Fact]
	public void TheTerraProgramAcceptsTheNewOptions()
	{
		string vocabulary = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src", "Terra.Cli", "CliOptionVocabulary.cs"));
		foreach (string o in new[] { "--aperture", "--focus", "--white-balance", "--bloom", "--vignette", "--fog", "--clouds", "--tonemap" })
		{
			Assert.Contains("\"" + o + "\"", vocabulary);
		}
	}

	[Fact]
	public void TheUsageTextNamesTheNewOptions()
	{
		string usage = Localization.Table("en")["render.cli.usage"];
		foreach (string o in new[] { "--aperture", "--focus", "--white-balance", "--bloom", "--vignette", "--fog", "--clouds", "--tonemap" })
		{
			Assert.Contains(o, usage);
		}
	}
}
