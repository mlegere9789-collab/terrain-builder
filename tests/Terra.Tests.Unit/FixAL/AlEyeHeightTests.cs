using System;
using System.Linq;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAL;

/// <summary>Lane AL: the street and panorama views put the eye above the terrain under it, not above the lowest point of the scene. Rhino is not involved.</summary>
public sealed class AlEyeHeightTests
{
	/// <summary>The ground: a slope that rises to the north-east, from 0 to 50 metres.</summary>
	private static double Slope(double x, double y) => 0.25 * (x + 50.0) + 0.25 * (y + 50.0);

	private static RenderScene SlopeScene()
	{
		RenderScene s = RenderTestKit.Scene(new SkySettings(), new V3(0.4, 0.3, 0.8));
		int m = s.AddMaterial(RenderTestKit.Mat(0.5, 0.5, 0.5));
		s.AddObject(Prims.HeightField("slope", -50, -50, 5, 20, 20, Slope, m));
		return s;
	}

	[Theory]
	[InlineData(ViewKind.Panorama)]
	[InlineData(ViewKind.Street)]
	public void TheEyeStandsAboveTheGroundUnderIt(ViewKind view)
	{
		// bearing 45: the street camera stands on the high side of the slope
		RenderCamera c = CameraPlanner.Frame(SlopeScene(), view, 45.0);
		double ground = Slope(c.Eye.X, c.Eye.Y);
		Assert.True(Math.Abs(c.Eye.Z - (ground + 1.7)) < 1e-3, "eye " + c.Eye.Z + ", ground " + ground);
		// the panorama looks level; the street view aims above the ground in the middle of the scene
		double aim = view == ViewKind.Panorama ? c.Eye.Z : Slope(c.Target.X, c.Target.Y) + 3.0;
		Assert.True(Math.Abs(c.Target.Z - aim) < 1e-3, "target " + c.Target.Z + ", expected " + aim);
	}

	[Fact]
	public void OffTheTerrainTheEyeKeepsTheOldHeight()
	{
		// bearing 90: the street camera stands beyond the east edge of the terrain
		RenderScene s = SlopeScene();
		RenderCamera c = CameraPlanner.Frame(s, ViewKind.Street, 90.0);
		Assert.True(c.Eye.X > 50.0);
		Assert.Equal(1.7, c.Eye.Z, 6);
	}

	[Theory]
	[InlineData("panorama")]
	[InlineData("street")]
	public void TheDemoPictureIsNotBlack(string view)
	{
		PlaceRequest place = new PlaceRequest { Latitude = 47.37, Longitude = 8.54, TimeZone = "Europe/Zurich", Local = new DateTime(2026, 6, 21, 15, 0, 0) };
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 96, 48);
		ViewKind kind = view == "street" ? ViewKind.Street : ViewKind.Panorama;
		RenderScene scene = SceneSource.Build(SourceKind.Demo, "", place, plan, kind, 215.0, true, 1, new System.Collections.Generic.List<Terra.Core.Msg>());
		ImageOutcome o = RenderPipeline.RenderImage(scene, plan, 1, 2, System.Threading.CancellationToken.None, null);
		Assert.True(o.Ok);
		byte[] px = o.Result.ToSrgb8();
		double mean = px.Average(b => (double)b);
		Assert.True(mean > 40.0, "mean grey level " + mean);
	}
}
