using System.Linq;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAM;

/// <summary>Lane AM: the two eye positions, and the flare of a picture given as light.</summary>
public sealed class AmRigTests
{
	[Fact]
	public void TheEyesStandHalfTheDistanceToEachSideAndKeepTheTarget()
	{
		// looking north, Z up: the right of the viewer is east (+X)
		RenderCamera c = RenderTestKit.LookAt(new V3(0, -10, 2), new V3(0, 0, 2));
		var (left, right) = StereoRig.Eyes(c, 0.064);
		Assert.Equal(-0.032, left.Eye.X, 9);
		Assert.Equal(0.032, right.Eye.X, 9);
		Assert.Equal(c.Target, left.Target);
		Assert.Equal(c.Target, right.Target);
		Assert.Equal(c.Eye.Y, left.Eye.Y, 9);
		Assert.Equal(0.0, c.Eye.X, 9);
		// a panorama takes only its direction from the target (here one metre away): its eyes look in parallel
		c.Kind = CameraKind.Panorama;
		(left, _) = StereoRig.Eyes(c, 0.064);
		Assert.Equal(-0.032, left.Target.X, 9);
	}

	[Fact]
	public void AWallInFrontOfTheSunHidesTheFlare()
	{
		V3 sun = new V3(0, 1, 0.1).Unit();
		RenderScene s = RenderTestKit.Scene(new SkySettings(), sun);
		int m = s.AddMaterial(RenderTestKit.Mat(0.5, 0.5, 0.5));
		s.AddObject(Prims.HeightField("ground", -50, -50, 5, 20, 20, (x, y) => 0.0, m));
		s.Camera = RenderTestKit.LookAt(new V3(0, -10, 2), new V3(0, 0, 2), 50.0);
		Assert.NotNull(LensFlare.Locate(s, RtScene.Build(s), s.BuildSky(), 96, 54));
		// a wall north of the camera, high enough to cover the sun
		s.AddObject(Prims.HeightField("wall", -50, 5, 100, 1, 1, (x, y) => (y - 5) * 0.5, m));
		Assert.Null(LensFlare.Locate(s, RtScene.Build(s), s.BuildSky(), 96, 54));
	}

	[Fact]
	public void ADarkPictureWithoutSunInItIsUnchanged()
	{
		float[] dark = Enumerable.Repeat(0.01f, 32 * 18 * 3).ToArray();
		Assert.Equal(dark, new PictureEffects { Flare = true }.Apply(dark, 32, 18, 1.0));
	}
}
