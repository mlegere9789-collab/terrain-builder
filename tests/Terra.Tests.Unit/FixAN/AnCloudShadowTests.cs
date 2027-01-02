using System;
using System.Linq;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAN;

/// <summary>AN-2: the drawn clouds shade the ground from the sun.</summary>
public class AnCloudShadowTests
{
	private static RenderResult Ground(double clouds, int cloudSeed = 1)
	{
		V3 sun = new V3(0.3, 0.2, 0.9).Unit();
		RenderScene s = RenderTestKit.Scene(new SkySettings { NoSky = true, Clouds = clouds, CloudSeed = cloudSeed }, sun);
		int floor = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0 });
		s.AddObject(Prims.Quad("floor", -20000, -20000, 20000, 20000, 0, floor));
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 100), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 12000 };
		return RenderTestKit.Render(s, RenderTestKit.Linear(64, 64, 1, 0));
	}

	private static float[] Green(RenderResult r)
	{
		return r.Radiance.Where((v, i) => i % 3 == 1).ToArray();
	}

	[Fact]
	public void GroundUnderACloudIsDarkerThanGroundInAGap()
	{
		float[] clear = Green(Ground(0.0));
		float[] cloudy = Green(Ground(0.5));
		float lit = clear[0];
		int shaded = cloudy.Count(v => v < 0.5f * lit);
		int open = cloudy.Count(v => v > 0.99f * lit);
		Assert.True(shaded > cloudy.Length / 20, "shaded " + shaded);
		Assert.True(open > cloudy.Length / 20, "open " + open);
		// the sun disc is sampled at random, so the lit value varies by a few thousandths
		Assert.True(cloudy.Max() <= clear.Max() * 1.001f, "a cloud never brightens the sunlit ground");
	}

	[Fact]
	public void TheShadowsAreTheSameEveryTimeAndFollowTheSeed()
	{
		Assert.Equal(Ground(0.5).Radiance, Ground(0.5).Radiance);
		Assert.NotEqual(Ground(0.5).Radiance, Ground(0.5, 2).Radiance);
	}

	[Fact]
	public void SeenFromTheOriginTheShadowAgreesWithTheCloudDrawnAtTheSun()
	{
		bool some = false;
		for (int seed = 1; seed <= 20; seed++)
		{
			V3 sun = new V3(0.3, 0.2, 0.9).Unit();
			SkyModel sky = new SkyModel(sun, new SkySettings { Clouds = 0.5, CloudSeed = seed });
			Assert.Equal(1.0 - 0.9 * sky.CloudAlpha(sun), sky.CloudShadow(V3.Zero), 12);
			// every point of one sun ray has the same shadow
			Assert.Equal(sky.CloudShadow(V3.Zero), sky.CloudShadow(sun * 40.0), 9);
			some |= sky.CloudShadow(V3.Zero) < 0.5;
		}
		Assert.True(some);
		Assert.Equal(1.0, new SkyModel(V3.UnitZ, new SkySettings()).CloudShadow(new V3(123, 456, 7)));
	}
}
