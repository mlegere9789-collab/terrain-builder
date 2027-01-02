using System;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAN;

/// <summary>AN-1: the sun reaches a surface through a solid block of clear glass (dimmed and tinted), not through an opaque one.</summary>
public class AnGlassSunTests
{
	private static readonly V3 Sun = new V3(0.2, 0.1, 0.97).Unit();

	/// <summary>A floor seen from under a slab (a box) that covers it; <paramref name="lid"/> null = open air.</summary>
	private static RenderResult Room(SceneMaterial lid, int bounces = 0, int spp = 16, int size = 16, double clamp = 8000.0)
	{
		RenderScene s = RenderTestKit.Scene(new SkySettings { NoSky = true }, Sun);
		int floor = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0 });
		s.AddObject(Prims.Quad("floor", -50, -50, 50, 50, 0, floor));
		if (lid != null)
		{
			int m = s.AddMaterial(lid);
			s.AddObject(Prims.Box("lid", new V3(-50, -50, 3.0), new V3(50, 50, 3.5), m));
		}
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 1.5), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 4 };
		RenderSettings rs = RenderTestKit.Linear(size, size, spp, bounces);
		rs.FireflyClamp = clamp;
		return RenderTestKit.Render(s, rs);
	}

	private static SceneMaterial Glass(Col tint, double rough = 0.0)
	{
		return new SceneMaterial { BaseColor = tint, Roughness = rough, Transmission = 1.0, Ior = 1.5, Thin = false };
	}

	private static double Through()
	{
		double f = Bsdf.FresnelDielectric(Sun.Z, 1.5);
		return (1.0 - f) * (1.0 - f);
	}

	[Fact]
	public void ARoomBehindAGlassBoxIsBrighterThanBehindABlackBoxAndDarkerThanOpenAir()
	{
		double open = RenderTestKit.CentreMean(Room(null), 0.5);
		double black = RenderTestKit.CentreMean(Room(new SceneMaterial { BaseColor = Col.Black, Roughness = 1.0, Ior = 1.0 }), 0.5);
		double glass = RenderTestKit.CentreMean(Room(Glass(Col.White)), 0.5);
		Assert.True(glass > black + 0.5 * open, "glass " + glass + " black " + black + " open " + open);
		Assert.True(glass < open * 0.98, "glass " + glass + " open " + open);
		// two faces, each losing its Fresnel reflection
		Assert.InRange(glass / (open * Through()), 0.99, 1.01);
	}

	[Fact]
	public void TintedGlassTintsTheSunOnceAtEachFace()
	{
		RenderResult open = Room(null);
		RenderResult tinted = Room(Glass(new Col(1.0, 0.5, 0.5)));
		double r = RenderTestKit.CentreMean(tinted, 0.5, 0) / RenderTestKit.CentreMean(open, 0.5, 0);
		double g = RenderTestKit.CentreMean(tinted, 0.5, 1) / RenderTestKit.CentreMean(open, 0.5, 1);
		Assert.InRange(r / Through(), 0.99, 1.01);
		Assert.InRange(g / (Through() * 0.25), 0.99, 1.01);
	}

	[Fact]
	public void TheSunThroughGlassIsNotCountedASecondTimeByTheBouncedPath()
	{
		// without a firefly clamp a bounced ray that leaves through the glass into the sun disc would add a second sun
		double open = RenderTestKit.CentreMean(Room(null), 0.5);
		double glass = RenderTestKit.CentreMean(Room(Glass(Col.White), 6, 512, 48, 1e12), 1.0);
		// the few percent above the straight value are light that the glass sends back to the floor
		Assert.InRange(glass / (open * Through()), 0.98, 1.12);
	}

	[Fact]
	public void RoughSolidGlassStillBlocksTheDirectSun()
	{
		Assert.Equal(0.0, RenderTestKit.CentreMean(Room(Glass(Col.White, 0.4)), 0.5), 6);
	}
}
