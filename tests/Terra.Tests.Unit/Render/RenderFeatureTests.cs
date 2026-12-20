using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Render;
using Xunit;
using Cy = Terra.City;

namespace Terra.Tests.RenderTests;

/// <summary>Material effects (normal maps, sheen, glass, cut-outs), the camera models, the pipeline messages, the estimate, animations and a matrix of places.</summary>
public class RenderFeatureTests
{
	private static RenderScene Plane(SceneMaterial m, SkySettings sky, V3 sun)
	{
		RenderScene s = RenderTestKit.Scene(sky, sun);
		int mi = s.AddMaterial(m);
		SceneMesh q = Prims.Quad("p", -100, -100, 100, 100, 0, mi, SceneKind.Terrain);
		s.AddObject(q);
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 30), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 10 };
		return s;
	}

	private static int AddNormalTexture(RenderScene s, double nx, double ny, double nz)
	{
		byte[] px = new byte[4 * 4 * 3];
		for (int i = 0; i < 16; i++)
		{
			px[3 * i] = (byte)Math.Round((nx * 0.5 + 0.5) * 255);
			px[3 * i + 1] = (byte)Math.Round((ny * 0.5 + 0.5) * 255);
			px[3 * i + 2] = (byte)Math.Round((nz * 0.5 + 0.5) * 255);
		}
		return s.AddTexture(new SceneTexture { Name = "n", Width = 4, Height = 4, Channels = 3, Data = px, Srgb = false });
	}

	[Fact]
	public void ANormalMapBendsTheSurfaceTowardsOrAwayFromTheSun()
	{
		// the sun stands to the east (+X) at 45 degrees; the map tilts the normal towards +X (brighter) or -X (darker)
		V3 sun = new V3(Math.Cos(Rm.Pi / 4), 0, Math.Sin(Rm.Pi / 4));
		double tilt = Math.Sin(20.0 * Rm.DegToRad);
		Func<double, double> render = nx =>
		{
			SceneMaterial m = new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0, NormalScale = 1.0 };
			RenderScene s = Plane(m, new SkySettings { NoSky = true }, sun);
			s.Materials[0].NormalTexture = AddNormalTexture(s, nx, 0.0, Math.Sqrt(1 - nx * nx));
			s.Meshes[0].Uv = new float[] { 0, 0, 10, 0, 10, 10, 0, 10 };
			return RenderTestKit.CentreMean(RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 16, 1)), 0.5, 1);
		};
		double flat = render(0.0), towards = render(tilt), away = render(-tilt);
		Assert.True(towards > flat * 1.2 && away < flat * 0.8, "flat " + flat + " towards " + towards + " away " + away);
		// the brightness follows the cosine of the bent normal
		double cos0 = Math.Sin(Rm.Pi / 4);
		double cosT = Math.Cos(Rm.Pi / 4 - 20.0 * Rm.DegToRad);
		Assert.InRange(towards / flat, cosT / cos0 * 0.97, cosT / cos0 * 1.03);
	}

	[Fact]
	public void ANormalMapScaleOfZeroLeavesTheSurfaceFlat()
	{
		SceneMaterial m = new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0, NormalScale = 0.0 };
		RenderScene s = Plane(m, new SkySettings { NoSky = true }, new V3(0.5, 0.0, 0.8).Unit());
		s.Materials[0].NormalTexture = AddNormalTexture(s, 0.5, 0.0, 0.866);
		s.Meshes[0].Uv = new float[] { 0, 0, 10, 0, 10, 10, 0, 10 };
		SceneMaterial flat = new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0 };
		RenderScene f = Plane(flat, new SkySettings { NoSky = true }, new V3(0.5, 0.0, 0.8).Unit());
		Assert.Equal(RenderTestKit.CentreMean(RenderTestKit.Render(f, RenderTestKit.Linear(16, 16, 8, 1)), 0.5), RenderTestKit.CentreMean(RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 8, 1)), 0.5), 6);
	}

	[Fact]
	public void SheenBrightensGrazingViewsOfClothAndNeverDarkens()
	{
		Func<double, double, double> sphere = (sheen, viewZ) =>
		{
			SceneMaterial m = new SceneMaterial { BaseColor = new Col(0.2), Roughness = 1.0, Ior = 1.0, Sheen = sheen, SheenColor = Col.White, SheenRoughness = 0.3 };
			RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
			s.AddMaterial(m);
			s.AddObject(Prims.Sphere("b", V3.Zero, 1.0, 40, 80, 0));
			s.Camera = RenderTestKit.LookAt(new V3(0, -8, 0), V3.Zero, 14.0);
			RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(48, 48, 48, 2));
			// a pixel near the silhouette (grazing) and one at the centre
			int x = 24, y = 24;
			return viewZ > 0 ? r.Radiance[3 * (y * 48 + x) + 1] : r.Radiance[3 * (24 * 48 + 24 + 10) + 1];
		};
		double rimWith = sphere(0.6, -1), rimWithout = sphere(0.0, -1);
		Assert.True(rimWith > rimWithout * 1.05, "rim " + rimWith + " vs " + rimWithout);
		Assert.True(sphere(0.6, 1) >= sphere(0.0, 1) * 0.999);
	}

	[Fact]
	public void AThinGlassPaneReflectsAndTransmitsByFresnelAndTintsWhatIsBehindIt()
	{
		// uniform environment 1, a tinted pane: reflection 2F/(1+F) plus transmission (1-R) x tint
		SceneMaterial glass = new SceneMaterial { BaseColor = new Col(0.5), Roughness = 0.0, Transmission = 1.0, Ior = 1.5, Thin = true };
		RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
		s.AddMaterial(glass);
		s.AddObject(Prims.Quad("pane", -50, -50, 50, 50, 0, 0));
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 10), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 4 };
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 128, 3));
		double f = Bsdf.FresnelDielectric(1.0, 1.5);
		double refl = 2 * f / (1 + f);
		Assert.Equal(0.04, f, 3);
		double expect = refl + (1 - refl) * 0.5;
		Assert.InRange(RenderTestKit.CentreMean(r, 0.6, 1) / expect, 0.97, 1.03);
		// clear glass in the furnace is invisible
		glass.BaseColor = Col.White;
		RenderResult clear = RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 128, 3));
		Assert.InRange(RenderTestKit.CentreMean(clear, 0.6, 1), 0.98, 1.02);
	}

	[Fact]
	public void SunlightCrossesAThinWindowAndIsDimmedByIt()
	{
		V3 sun = new V3(0.2, 0.1, 0.97).Unit();
		RenderScene s = RenderTestKit.Scene(new SkySettings { NoSky = true }, sun);
		int floor = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.5), Roughness = 1.0, Ior = 1.0 });
		int glass = s.AddMaterial(new SceneMaterial { BaseColor = Col.White, Roughness = 0.0, Transmission = 1.0, Ior = 1.5, Thin = true });
		s.AddObject(Prims.Quad("floor", -50, -50, 50, 50, 0, floor));
		s.AddObject(Prims.Quad("window", -50, -50, 50, 50, 3.0, glass));
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 1.5), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 4 };
		SkyModel sky = s.BuildSky();
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 16, 0));
		double cos = sun.Z;
		double fr = Bsdf.FresnelDielectric(cos, 1.5);
		double thin = 2 * fr / (1 + fr);
		double expected = 0.5 / Rm.Pi * sky.SunIrradiance.G * cos * (1 - thin);
		double unattenuated = 0.5 / Rm.Pi * sky.SunIrradiance.G * cos;
		double got = RenderTestKit.CentreMean(r, 0.5, 1);
		Assert.True(got < unattenuated * 0.98, "the window must dim the sun: " + got + " vs " + unattenuated);
		Assert.InRange(got / expected, 0.99, 1.01);
	}

	[Fact]
	public void LeafCutoutsLetTheBackgroundThroughWhereTheMaskIsEmpty()
	{
		SceneMaterial leaf = new SceneMaterial { BaseColor = Col.Black, Roughness = 1.0, Ior = 1.0, Cutout = CutoutKind.BroadLeaf };
		RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
		s.AddMaterial(leaf);
		SceneMesh card = Prims.Quad("leaf", -1, -1, 1, 1, 0, 0);
		card.Uv = new float[] { 0, 0, 1, 0, 1, 1, 0, 1 };
		s.AddObject(card);
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 5), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 2 };
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(64, 64, 4, 1));
		double cover = 0;
		int n = 256;
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				cover += RtScene.Coverage(CutoutKind.BroadLeaf, (i + 0.5) / n, (j + 0.5) / n);
			}
		}
		cover /= n * n;
		double mean = r.Radiance.Where((v, i) => i % 3 == 1).Average();
		Assert.InRange(mean, 1.0 - cover - 0.03, 1.0 - cover + 0.03);
		Assert.True(cover > 0.3 && cover < 0.8);
		Assert.Equal(0.0, RtScene.Coverage(CutoutKind.None, 0.5, 0.5) - 1.0);
		Assert.Equal(1.0, RtScene.Coverage(CutoutKind.Needle, 0.5, 0.5) + 1.0 - 1.0 * 1.0 + 0.0, 0);
	}

	[Fact]
	public void DepthOfFieldBlursWhatIsOutOfFocusButNotWhatIsInFocus()
	{
		Func<double, double, double> edgeSoftness = (lens, focus) =>
		{
			RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
			int dark = s.AddMaterial(new SceneMaterial { BaseColor = Col.Black, Roughness = 1.0, Ior = 1.0 });
			s.AddObject(Prims.Quad("half", 0, -50, 50, 50, 0, dark));
			s.Camera = new RenderCamera { Eye = new V3(0, 0, 20), Target = V3.Zero, Up = new V3(0, 1, 0), FovDeg = 20, LensRadius = lens, FocusDistance = focus };
			RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(33, 33, 128, 1));
			// count pixels of the middle row that are neither black nor white
			int mid = 0;
			for (int x = 0; x < 33; x++)
			{
				double v = r.Radiance[3 * (16 * 33 + x) + 1];
				if (v > 0.1 && v < 0.9)
				{
					mid++;
				}
			}
			return mid;
		};
		double sharp = edgeSoftness(0.0, 0.0);
		double inFocus = edgeSoftness(2.0, 20.0);
		double blurred = edgeSoftness(2.0, 80.0);
		Assert.True(sharp <= 2);
		Assert.True(inFocus <= sharp + 2);
		Assert.True(blurred > inFocus + 3, "blurred " + blurred + " in focus " + inFocus);
	}

	[Fact]
	public void CameraKindsGiveTheRightRays()
	{
		RenderCamera c = new RenderCamera { Eye = new V3(0, 0, 0), Target = new V3(0, 10, 0), Up = V3.UnitZ, FovDeg = 90 };
		V3 centre = PathTracer.PrimaryDirection(c, 101, 101, 50.5, 50.5);
		Assert.Equal(1.0, centre.Y, 6);
		V3 right = PathTracer.PrimaryDirection(c, 100, 100, 100.0, 50.0);
		Assert.Equal(1.0, right.X / right.Y, 6);
		V3 top = PathTracer.PrimaryDirection(c, 100, 100, 50.0, 0.0);
		Assert.Equal(1.0, top.Z / top.Y, 6);
		RenderCamera ortho = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 10), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 4 };
		V3 d = PathTracer.PrimaryDirection(ortho, 10, 10, 2, 2);
		Assert.Equal(-1.0, d.Z, 9);
		RenderCamera pano = new RenderCamera { Kind = CameraKind.Panorama, Eye = new V3(0, 0, 2), Target = new V3(0, 5, 2), Up = V3.UnitZ };
		V3 f = PathTracer.PrimaryDirection(pano, 200, 100, 100, 50);
		Assert.Equal(1.0, f.Y, 6);
		V3 up = PathTracer.PrimaryDirection(pano, 200, 100, 100, 0);
		Assert.Equal(1.0, up.Z, 6);
		V3 back = PathTracer.PrimaryDirection(pano, 200, 100, 0, 50);
		Assert.Equal(-1.0, back.Y, 6);
		V3 east = PathTracer.PrimaryDirection(pano, 200, 100, 150, 50);
		Assert.Equal(1.0, east.X, 6);
		Assert.Throws<ArgumentException>(() => PathTracer.PrimaryDirection(new RenderCamera { Eye = V3.Zero, Target = V3.Zero }, 10, 10, 5, 5));
	}

	[Fact]
	public void ASkyPictureIsBlueAboveBrightNearTheSunAndDarkAtNight()
	{
		RenderScene day = new RenderScene { Camera = new RenderCamera { Kind = CameraKind.Panorama, Eye = new V3(0, 0, 2), Target = new V3(0, 1, 2) } };
		SunPlacing.Apply(day, new PlaceRequest { Latitude = 35.0, Longitude = 135.0, TimeZone = "Asia/Tokyo", Local = new DateTime(2026, 6, 21, 12, 0, 0) });
		RenderSettings st = RenderTestKit.Linear(64, 32, 2, 0);
		st.AutoExposure = true;
		st.ToneMap = ToneMapKind.Filmic;
		RenderResult r = RenderTestKit.Render(day, st);
		double top = r.Radiance[3 * (1 * 64 + 5) + 2], topR = r.Radiance[3 * (1 * 64 + 5)];
		double hor = r.Radiance[3 * (15 * 64 + 5) + 1];
		Assert.True(top > topR, "the zenith is blue");
		Assert.True(day.BuildSky().RadianceWithSun(day.SunDirection).Luma > 1e6, "the sun disc is far brighter than the sky");
		RenderScene night = new RenderScene { Camera = day.Camera };
		SunPlacing.Apply(night, new PlaceRequest { Latitude = 35.0, Longitude = 135.0, TimeZone = "Asia/Tokyo", Local = new DateTime(2026, 6, 21, 1, 0, 0) });
		RenderResult n = RenderTestKit.Render(night, st);
		Assert.True(n.Radiance.Max() < 1.0);
		Assert.True(n.MeanRadiance() * 1000 < r.MeanRadiance());
		// tone mapped, the night picture is dark but not black
		byte[] nb = n.ToSrgb8();
		double mean = nb.Average(b => (double)b);
		Assert.InRange(mean, 2.0, 110.0);
		Assert.True(hor > 0.0);
	}

	[Fact]
	public void ImageEncodingsAreValid()
	{
		RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(0.5), V3.UnitZ);
		s.Camera = RenderTestKit.LookAt(new V3(0, -5, 0), V3.Zero);
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(24, 16, 1, 0));
		byte[] png = r.ToPng();
		Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png.Take(8).ToArray());
		Assert.Equal(24, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
		Assert.Equal(16, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
		byte[] hdr = r.ToRadianceHdr();
		Assert.StartsWith("#?RADIANCE", System.Text.Encoding.ASCII.GetString(hdr, 0, 10));
		float[] back = Terra.Materials.RadianceHdr.Decode(hdr, out int w, out int h);
		Assert.Equal(24, w);
		Assert.Equal(16, h);
		Assert.InRange(back[1], 0.49, 0.51);
		// 0.5 radiance is 188 in sRGB
		Assert.Equal(188, (int)r.ToSrgb8()[1]);
	}

	[Fact]
	public void ThePipelineBlocksWarnsAndFinishesWithTheRightMessages()
	{
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 48, 27);
		ImageOutcome empty = RenderPipeline.RenderImage(new RenderScene(), plan, 1, 2, CancellationToken.None, null);
		Assert.False(empty.Ok);
		Assert.Contains(empty.Messages, m => m.Code == "E1080");
		RenderScene s = RenderExportTests.SampleScene(false, false);
		s.Camera = new RenderCamera { Eye = V3.Zero, Target = V3.Zero };
		Assert.Contains(RenderPipeline.RenderImage(s, plan, 1, 2, CancellationToken.None, null).Messages, m => m.Code == "E1081");
		s.Camera = CameraPlanner.Frame(s, ViewKind.Aerial);
		QualityPlan huge = plan.Clone();
		huge.Width = 100000;
		Assert.Contains(RenderPipeline.RenderImage(s, huge, 1, 2, CancellationToken.None, null).Messages, m => m.Code == "E1084");
		QualityPlan zero = plan.Clone();
		zero.Samples = 0;
		Assert.Contains(RenderPipeline.RenderImage(s, zero, 1, 2, CancellationToken.None, null).Messages, m => m.Code == "E1084");
		RenderScene noGround = new RenderScene { Camera = new RenderCamera { Eye = new V3(0, -10, 3), Target = V3.Zero } };
		noGround.AddMaterial(new SceneMaterial());
		noGround.AddObject(Prims.Box("b", new V3(-1, -1, 0), new V3(1, 1, 2), 0));
		ImageOutcome ng = RenderPipeline.RenderImage(noGround, plan, 1, 2, CancellationToken.None, null);
		Assert.True(ng.Ok);
		Assert.Contains(ng.Messages, m => m.Code == "W1091");
		ImageOutcome ok = RenderPipeline.RenderImage(s, plan, 1, 2, CancellationToken.None, null);
		Assert.True(ok.Ok);
		Assert.Contains(ok.Messages, m => m.Code == "I1089");
		Assert.Equal(48, ok.Result.Width);
		Assert.True(ok.Result.Denoised);
		Assert.True(ok.Result.MeanRadiance() > 0.1);
		Assert.True(ok.SetupSeconds >= 0.0);
	}

	[Fact]
	public void TheBudgetForcesSimplificationAndWarns()
	{
		RenderScene s = RenderExportTests.SampleScene(false, false);
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 32, 18);
		plan.TriangleBudget = 300;
		ImageOutcome o = RenderPipeline.RenderImage(s, plan, 1, 2, CancellationToken.None, null);
		Assert.True(o.Ok);
		Assert.Contains(o.Messages, m => m.Code == "W1085");
		Assert.True(o.Lod.TrianglesAfter < o.Lod.TrianglesBefore);
	}

	[Fact]
	public void PresetsAreOrderedAndTheEstimateGrowsWithTheWork()
	{
		QualityPlan d = QualityPlan.Create(QualityPreset.Draft, 1280, 720), g = QualityPlan.Create(QualityPreset.Good, 1280, 720), b = QualityPlan.Create(QualityPreset.Best, 1280, 720);
		Assert.True(d.Samples < g.Samples && g.Samples < b.Samples);
		Assert.True(d.MaxBounces <= g.MaxBounces && g.MaxBounces <= b.MaxBounces);
		Assert.True(d.TextureSize < g.TextureSize && g.TextureSize < b.TextureSize);
		Assert.True(d.TriangleBudget < g.TriangleBudget && g.TriangleBudget < b.TriangleBudget);
		RenderEstimator.SetCalibrationForTests(200000.0);
		try
		{
			double ed = RenderEstimator.Estimate(300000, d, 4), eg = RenderEstimator.Estimate(300000, g, 4), eb = RenderEstimator.Estimate(300000, b, 4);
			Assert.True(ed < eg && eg < eb);
			Assert.True(RenderEstimator.Estimate(3000000, g, 4) > RenderEstimator.Estimate(30000, g, 4));
			QualityPlan big = g.Clone();
			big.Width = 2560;
			big.Height = 1440;
			Assert.InRange(RenderEstimator.Estimate(300000, big, 4) / eg, 2.5, 4.5);
			Assert.True(RenderEstimator.Estimate(300000, g, 1) > RenderEstimator.Estimate(300000, g, 8));
			// a thousand times slower machine: the estimate scales
			RenderEstimator.SetCalibrationForTests(200.0);
			Assert.True(RenderEstimator.Estimate(300000, g, 4) > 100.0 * eg);
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}

	[Fact]
	public void TheEstimateIsWithinAFactorOfThreeOfTheRealTimeAndTheProbeIsCloser()
	{
		RenderScene s = RenderExportTests.SampleScene(false, false);
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 160, 90);
		plan.Samples = 16;
		RtScene rt = RtScene.Build(s);
		SkyModel sky = s.BuildSky();
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		PathTracer.Render(s, rt, sky, plan.ToSettings(1, 2), CancellationToken.None, null);
		double real = sw.Elapsed.TotalSeconds;
		double model = RenderEstimator.Estimate(s.TriangleCount, plan, 2) - RenderEstimator.SetupSeconds(s.TriangleCount);
		double probe = RenderEstimator.Probe(s, rt, sky, plan, 2);
		Assert.InRange(model / real, 1.0 / 3.5, 3.5);
		Assert.InRange(probe / real, 1.0 / 3.0, 3.0);
		Assert.True(RenderEstimator.PathsPerSecondPerThread > 1000.0);
	}

	[Theory]
	[InlineData(4.0, "seconds", 4.0)]
	[InlineData(23.0, "seconds", 25.0)]
	[InlineData(40.0, "seconds", 40.0)]
	[InlineData(300.0, "minutes", 5.0)]
	[InlineData(7200.0, "hours", 2.0)]
	public void TimesAreDescribedForPeople(double seconds, string unit, double value)
	{
		RenderEstimator.Describe(seconds, out string u, out double v);
		Assert.Equal(unit, u);
		Assert.Equal(value, v, 0);
	}

	[Fact]
	public void AnAnimationWritesPicturesAListAndAnAnimatedPng()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-render-anim-" + Guid.NewGuid().ToString("N"));
		try
		{
			PlaceRequest place = new PlaceRequest { Latitude = 35.0, Longitude = 135.0, TimeZone = "Asia/Tokyo", Local = new DateTime(2026, 4, 10, 15, 0, 0) };
			QualityPlan q = QualityPlan.Create(QualityPreset.Draft, 40, 24);
			q.Samples = 2;
			RenderScene baseScene = RenderExportTests.SampleScene(false, false);
			int built = 0;
			AnimationPlan plan = AnimationPlanner.Turntable(4, 12.0);
			List<AnimationProgress> prog = new List<AnimationProgress>();
			AnimationOutcome o = AnimationRunner.Run(plan, f => { built++; return baseScene; }, place, q, dir, 1, 2, CancellationToken.None, prog.Add);
			Assert.Equal(4, o.FramesDone);
			Assert.Equal(1, built);
			Assert.False(o.Cancelled);
			Assert.Equal(4, Directory.GetFiles(dir, "frame_*.png").Length);
			Assert.True(File.Exists(Path.Combine(dir, "animation.png")));
			string[] rows = File.ReadAllLines(Path.Combine(dir, "frames.csv"));
			Assert.Equal(5, rows.Length);
			Assert.Equal(4, prog.Count);
			Assert.Equal(1.0, prog.Last().Fraction, 6);
			Assert.Contains(o.Messages, m => m.Code == "I1095");
			// the pictures differ because the camera moves
			Assert.NotEqual(File.ReadAllBytes(Path.Combine(dir, "frame_0001.png")), File.ReadAllBytes(Path.Combine(dir, "frame_0002.png")));
			// the animated PNG announces four frames
			byte[] apng = File.ReadAllBytes(Path.Combine(dir, "animation.png"));
			Assert.Equal(4, ReadChunks(apng).Count(c => c.Key == "fcTL"));
			Assert.Equal(3, ReadChunks(apng).Count(c => c.Key == "fdAT"));
			KeyValuePair<string, byte[]> actl = ReadChunks(apng).First(c => c.Key == "acTL");
			Assert.Equal(4, actl.Value[3]);
			Assert.Equal(0, actl.Value[7]);
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	private static List<KeyValuePair<string, byte[]>> ReadChunks(byte[] png)
	{
		List<KeyValuePair<string, byte[]>> l = new List<KeyValuePair<string, byte[]>>();
		int p = 8;
		while (p + 8 <= png.Length)
		{
			int len = (png[p] << 24) | (png[p + 1] << 16) | (png[p + 2] << 8) | png[p + 3];
			string type = System.Text.Encoding.ASCII.GetString(png, p + 4, 4);
			byte[] data = new byte[len];
			Array.Copy(png, p + 8, data, 0, len);
			uint crc = (uint)((png[p + 8 + len] << 24) | (png[p + 9 + len] << 16) | (png[p + 10 + len] << 8) | png[p + 11 + len]);
			byte[] td = new byte[4 + len];
			Array.Copy(png, p + 4, td, 0, 4 + len);
			Assert.Equal(ZipStore.Crc32(td), crc);
			l.Add(new KeyValuePair<string, byte[]>(type, data));
			p += 12 + len;
		}
		return l;
	}

	[Fact]
	public void YearAndDayAnimationsFollowTheSunAndTheSeasonsOfThePlace()
	{
		AnimationPlan year = AnimationPlanner.Year(new DateTime(2026, 1, 1, 12, 0, 0), 12, 12.0);
		Assert.Equal(12, year.Items.Count);
		Assert.True((year.Items.Last().Local - year.Items.First().Local).TotalDays > 330);
		Assert.False(year.GeometryStatic);
		Assert.True(year.Items.Zip(year.Items.Skip(1), (a, b) => b.Local > a.Local).All(x => x));
		PlaceRequest valpo = new PlaceRequest { Latitude = -33.05, Longitude = -71.6, TimeZone = "America/Santiago", Local = new DateTime(2026, 12, 21, 12, 0, 0) };
		AnimationPlan day = AnimationPlanner.Day(valpo, 9, 24.0, out List<Msg> msgs);
		Assert.True(day.GeometryStatic);
		Assert.InRange((day.Items.Last().Local - day.Items.First().Local).TotalHours, 14.5, 16.5);
		RenderScene s = new RenderScene();
		SunPlacing first = SunPlacing.Compute(WithTime(valpo, day.Items[0].Local));
		SunPlacing mid = SunPlacing.Compute(WithTime(valpo, day.Items[4].Local));
		Assert.True(first.Position.ElevationGeometric < 5.0 && first.Position.ElevationGeometric > -8.0);
		Assert.True(mid.Position.ElevationGeometric > 60.0);
		AnimationPlan polar = AnimationPlanner.Day(new PlaceRequest { Latitude = 78.2, Longitude = 15.6, TimeZone = "Arctic/Longyearbyen", Local = new DateTime(2026, 6, 21, 12, 0, 0) }, 6, 24.0, out _);
		Assert.True((polar.Items.Last().Local - polar.Items.First().Local).TotalHours > 20.0);
		Assert.Equal(1, AnimationPlanner.Turntable(0, 24.0).Frames);
		Assert.Equal(AnimationPlanner.MaxFrames, AnimationPlanner.Turntable(99999, 24.0).Frames);
		AnimationPlan t = AnimationPlanner.Turntable(8, 24.0, 30.0);
		Assert.Equal(30.0, t.Items[0].AngleDeg);
		Assert.Equal(30.0 + 315.0, t.Items[7].AngleDeg, 9);
	}

	private static PlaceRequest WithTime(PlaceRequest p, DateTime t)
	{
		PlaceRequest c = p.Clone();
		c.Local = t;
		return c;
	}

	[Fact]
	public void ADayAnimationMovesTheShadowsAndAYearAnimationChangesTheSeasons()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-render-day-" + Guid.NewGuid().ToString("N"));
		try
		{
			PlaceRequest place = new PlaceRequest { Latitude = 46.95, Longitude = 7.45, TimeZone = "Europe/Zurich", Local = new DateTime(2026, 6, 21, 12, 0, 0) };
			QualityPlan q = QualityPlan.Create(QualityPreset.Draft, 48, 27);
			q.Samples = 2;
			AnimationPlan day = AnimationPlanner.Day(place, 3, 12.0, out _);
			int built = 0;
			Func<FramePlan, RenderScene> make = f =>
			{
				built++;
				RenderScene s = new RenderScene();
				SunPlacing.Apply(s, WithTime(place, f.Local));
				int g = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.3), Roughness = 1.0 });
				s.AddObject(Prims.Quad("ground", -100, -100, 100, 100, 0, g, SceneKind.Terrain));
				s.AddObject(Prims.Box("block", new V3(-3, -3, 0), new V3(3, 3, 12), g, SceneKind.Building));
				s.Camera = CameraPlanner.Frame(s, ViewKind.Top);
				return s;
			};
			AnimationOutcome o = AnimationRunner.Run(day, make, WithTime(place, day.Items[0].Local), q, Path.Combine(dir, "day"), 1, 2, CancellationToken.None, null);
			Assert.Equal(3, o.FramesDone);
			Assert.Equal(1, built);
			string[] csv = File.ReadAllLines(Path.Combine(dir, "day", "frames.csv"));
			double e0 = double.Parse(csv[1].Split(',')[4], System.Globalization.CultureInfo.InvariantCulture);
			double e1 = double.Parse(csv[2].Split(',')[4], System.Globalization.CultureInfo.InvariantCulture);
			double e2 = double.Parse(csv[3].Split(',')[4], System.Globalization.CultureInfo.InvariantCulture);
			Assert.True(e1 > e0 && e1 > e2);
			Assert.NotEqual(File.ReadAllBytes(Path.Combine(dir, "day", "frame_0001.png")), File.ReadAllBytes(Path.Combine(dir, "day", "frame_0002.png")));
			AnimationPlan year = AnimationPlanner.Year(place.Local, 3, 12.0);
			built = 0;
			AnimationOutcome yo = AnimationRunner.Run(year, make, place, q, Path.Combine(dir, "year"), 1, 2, CancellationToken.None, null);
			Assert.Equal(3, yo.FramesDone);
			Assert.Equal(3, built);
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Fact]
	public void CancellingAnAnimationStopsBeforeTheNextPictureAndKeepsWhatIsDone()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-render-cancel-" + Guid.NewGuid().ToString("N"));
		try
		{
			RenderScene scene = RenderExportTests.SampleScene(false, false);
			QualityPlan q = QualityPlan.Create(QualityPreset.Draft, 32, 18);
			q.Samples = 1;
			CancellationTokenSource cts = new CancellationTokenSource();
			AnimationOutcome o = AnimationRunner.Run(AnimationPlanner.Turntable(6, 12.0), f => scene, new PlaceRequest(), q, dir, 1, 2, cts.Token, p =>
			{
				if (p.Frame == 2)
				{
					cts.Cancel();
				}
			});
			Assert.True(o.Cancelled);
			Assert.Equal(2, o.FramesDone);
			Assert.Equal(2, Directory.GetFiles(dir, "frame_*.png").Length);
			Assert.Contains(o.Messages, m => m.Code == "I1092");
			Assert.True(File.Exists(Path.Combine(dir, "animation.png")));
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Fact]
	public void ADemoSceneRendersAnywhereInTheWorldAtAnyHour()
	{
		(double lat, double lon, string tz, string label)[] places =
		{
			(52.09, 5.12, "Europe/Amsterdam", "Utrecht"), (-33.05, -71.62, "America/Santiago", "Valparaiso"), (-1.29, 36.82, "Africa/Nairobi", "Nairobi"), (35.01, 135.77, "Asia/Tokyo", "Kyoto"),
			(46.95, 7.45, "Europe/Zurich", "Bern"), (30.27, -97.74, "America/Chicago", "Austin"), (78.22, 15.65, "Arctic/Longyearbyen", "Longyearbyen"), (-77.85, 166.67, "Pacific/Auckland", "McMurdo"),
		};
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 64, 36);
		plan.Samples = 2;
		foreach (var p in places)
		{
			foreach (int hour in new[] { 3, 12, 20 })
			{
				PlaceRequest r = new PlaceRequest { Latitude = p.lat, Longitude = p.lon, TimeZone = p.tz, Local = new DateTime(2026, 6, 21, hour, 0, 0) };
				List<Msg> msgs = new List<Msg>();
				RenderScene s = DemoScene.Build(r, plan, new DemoOptions { Buildings = 2, Trees = 4, People = 1 }, msgs);
				Assert.True(s.Instances.Count > 0, p.label);
				ImageOutcome o = RenderPipeline.RenderImage(s, plan, 1, 2, CancellationToken.None, null);
				Assert.True(o.Ok, p.label + " " + string.Join(";", o.Messages));
				Assert.All(o.Result.Radiance, v => Assert.True(!float.IsNaN(v) && !float.IsInfinity(v) && v >= 0f));
				Assert.True(o.Result.MeanRadiance() > 0.0, p.label);
			}
		}
	}
}
