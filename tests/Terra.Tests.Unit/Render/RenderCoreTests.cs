using System;
using System.Linq;
using System.Threading;
using Terra.Render;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>The sky model and the path tracer against scenes whose answer is known: the Hosek-Wilkie tables, the white furnace, a Lambert plane under the sun, shadows, the energy of the sun disc, determinism.</summary>
public class RenderCoreTests
{
	[Fact]
	public void HosekWilkieTablesHaveTheOriginalShapeAndRadianceMatchesTheReferenceImplementation()
	{
		Assert.Equal(3, HosekWilkie.ConfigTables.Count);
		Assert.All(HosekWilkie.ConfigTables, t => Assert.Equal(1080, t.Length));
		HosekWilkie hw = new HosekWilkie(2.5, 0.2, 60.0 * Rm.DegToRad);
		// values computed independently with the reference algorithm (turbidity 2.5, albedo 0.2, sun 60 degrees high)
		Col a = hw.Radiance(Math.Cos(0.0), Math.Cos(30.0 * Rm.DegToRad));
		Assert.Equal(3.165097, a.R, 3);
		Assert.Equal(5.129069, a.G, 3);
		Assert.Equal(10.302247, a.B, 3);
		Col b = hw.Radiance(Math.Cos(60.0 * Rm.DegToRad), Math.Cos(20.0 * Rm.DegToRad));
		Assert.Equal(10.821791, b.R, 3);
		Assert.Equal(15.353782, b.G, 3);
		Assert.Equal(23.244528, b.B, 3);
		Col c = hw.Radiance(Math.Cos(80.0 * Rm.DegToRad), Math.Cos(100.0 * Rm.DegToRad));
		Assert.Equal(8.531694, c.R, 3);
		Assert.Equal(13.929992, c.G, 3);
		Assert.Equal(22.515211, c.B, 3);
	}

	[Fact]
	public void TheSkyIsBlueNearTheZenithBrightAroundTheSunAndTurbidityBrightensIt()
	{
		V3 sun = new V3(Math.Cos(50.0 * Rm.DegToRad), 0, Math.Sin(50.0 * Rm.DegToRad));
		SkyModel clear = new SkyModel(sun, new SkySettings { Turbidity = 2.0 });
		Col zen = clear.Radiance(V3.UnitZ);
		Assert.True(zen.B > zen.G && zen.G > zen.R);
		Assert.True(clear.Radiance(sun * 1.0).Luma > 2.0 * zen.Luma);
		Assert.True(clear.Radiance(new V3(-1, 0, 0.05).Unit()).Luma > 0.0);
		SkyModel hazy = new SkyModel(sun, new SkySettings { Turbidity = 8.0 });
		Assert.True(hazy.SkyIrradianceHorizontal.Luma > clear.SkyIrradianceHorizontal.Luma);
		Assert.True(hazy.SunIrradiance.Luma < clear.SunIrradiance.Luma);
	}

	[Theory]
	[InlineData(10.0)]
	[InlineData(35.0)]
	[InlineData(60.0)]
	[InlineData(85.0)]
	public void TheSkyDiffuseIrradianceEqualsItsTarget(double elevation)
	{
		V3 sun = new V3(Math.Cos(elevation * Rm.DegToRad), 0, Math.Sin(elevation * Rm.DegToRad));
		SkyModel sky = new SkyModel(sun, new SkySettings { Turbidity = 3.0 });
		double e = 0;
		int nt = 90, np = 180;
		for (int i = 0; i < nt; i++)
		{
			double th = (i + 0.5) / nt * (Rm.Pi / 2);
			for (int j = 0; j < np; j++)
			{
				double ph = (j + 0.5) / np * Rm.TwoPi;
				V3 d = new V3(Math.Sin(th) * Math.Cos(ph), Math.Sin(th) * Math.Sin(ph), Math.Cos(th));
				e += sky.Radiance(d).Luma * Math.Cos(th) * Math.Sin(th) * (Rm.Pi / 2 / nt) * (Rm.TwoPi / np);
			}
		}
		Assert.Equal(SkyModel.DiffuseHorizontal(elevation, 3.0), e, 0);
		Assert.InRange(e / SkyModel.DiffuseHorizontal(elevation, 3.0), 0.97, 1.03);
	}

	[Fact]
	public void SunStrengthFollowsTheElevationAndVanishesBelowTheHorizon()
	{
		double prev = 0;
		foreach (double el in new[] { 2.0, 10.0, 30.0, 60.0 })
		{
			SkyModel s = new SkyModel(new V3(Math.Cos(el * Rm.DegToRad), 0, Math.Sin(el * Rm.DegToRad)), new SkySettings());
			Assert.True(s.SunIrradiance.Luma > prev);
			prev = s.SunIrradiance.Luma;
		}
		Assert.InRange(prev, 800.0, 1000.0);
		SkyModel night = new SkyModel(new V3(Math.Cos(-10 * Rm.DegToRad), 0, Math.Sin(-10 * Rm.DegToRad)), new SkySettings());
		Assert.False(night.HasSun);
		Assert.True(night.SkyIrradianceHorizontal.Luma < 0.01);
		SkyModel overcast = new SkyModel(new V3(0, 0, 1), new SkySettings { CloudCover = 1.0 });
		Assert.True(overcast.SunIrradiance.IsBlack);
		Assert.InRange(overcast.SkyIrradianceHorizontal.Luma, 150.0, 260.0);
	}

	private static RenderScene SphereInFurnace(SceneMaterial m, double radius = 1.0)
	{
		RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
		int mi = s.AddMaterial(m);
		s.AddObject(Prims.Sphere("ball", V3.Zero, radius, 48, 96, mi));
		s.Camera = RenderTestKit.LookAt(new V3(0, -6, 0), V3.Zero, 15.0);
		return s;
	}

	[Fact]
	public void WhiteFurnace_ALambertSphereReturnsItsAlbedo()
	{
		RenderResult r = RenderTestKit.Render(SphereInFurnace(RenderTestKit.Mat(0.5, 0.5, 0.5, 1.0, 0.0, 1.0)), RenderTestKit.Linear(48, 48, 64));
		Assert.InRange(RenderTestKit.CentreMean(r, 0.4), 0.49, 0.51);
		Assert.InRange(RenderTestKit.CentreMean(r, 0.4, 0), 0.49, 0.51);
	}

	[Fact]
	public void WhiteFurnace_ACoatedWhiteSphereReflectsAllLight()
	{
		RenderResult r = RenderTestKit.Render(SphereInFurnace(RenderTestKit.Mat(1, 1, 1, 0.0, 0.0, 1.5)), RenderTestKit.Linear(48, 48, 96));
		Assert.InRange(RenderTestKit.CentreMean(r, 0.4), 0.985, 1.015);
	}

	[Fact]
	public void WhiteFurnace_AMirrorSphereAndARoughMetalSphereNeverCreateEnergy()
	{
		RenderResult mirror = RenderTestKit.Render(SphereInFurnace(RenderTestKit.Mat(1, 1, 1, 0.0, 1.0)), RenderTestKit.Linear(32, 32, 16));
		Assert.InRange(RenderTestKit.CentreMean(mirror, 0.5), 0.995, 1.005);
		RenderResult rough = RenderTestKit.Render(SphereInFurnace(RenderTestKit.Mat(1, 1, 1, 0.4, 1.0)), RenderTestKit.Linear(32, 32, 96));
		double m = RenderTestKit.CentreMean(rough, 0.4);
		Assert.InRange(m, 0.88, 1.01);
	}

	[Fact]
	public void WhiteFurnace_ASolidGlassSphereKeepsEveryRay()
	{
		SceneMaterial glass = RenderTestKit.Mat(1, 1, 1, 0.0, 0.0, 1.5);
		glass.Transmission = 1.0;
		glass.Thin = false;
		RenderResult r = RenderTestKit.Render(SphereInFurnace(glass), RenderTestKit.Linear(32, 32, 64, 24));
		Assert.InRange(RenderTestKit.CentreMean(r, 0.4), 0.97, 1.03);
	}

	[Fact]
	public void WhiteFurnace_ARoughGlassSphereLosesLittleEnergy()
	{
		SceneMaterial glass = RenderTestKit.Mat(1, 1, 1, 0.3, 0.0, 1.5);
		glass.Transmission = 1.0;
		glass.Thin = false;
		RenderResult r = RenderTestKit.Render(SphereInFurnace(glass), RenderTestKit.Linear(32, 32, 128, 24));
		Assert.InRange(RenderTestKit.CentreMean(r, 0.4), 0.85, 1.03);
	}

	[Fact]
	public void WhiteFurnace_AThinLeafLikeSheetConservesEnergyWithDiffuseTransmission()
	{
		RenderScene s = RenderTestKit.Scene(RenderTestKit.Furnace(1.0), V3.UnitZ);
		SceneMaterial leaf = RenderTestKit.Mat(0.6, 0.6, 0.6, 1.0, 0.0, 1.0);
		leaf.DiffuseTransmission = 0.5;
		int mi = s.AddMaterial(leaf);
		s.AddObject(Prims.Quad("sheet", -50, -50, 50, 50, 0.0, mi));
		s.Camera = RenderTestKit.LookAt(new V3(0, 0, 5), V3.Zero, 20.0);
		s.Camera.Up = new V3(0, 1, 0);
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(32, 32, 64));
		// half of the 0.6 is reflected, the other half is the environment below shining through: nothing is lost
		Assert.InRange(RenderTestKit.CentreMean(r, 0.5), 0.59, 0.61);
	}

	private static RenderScene PlaneUnderSun(double albedo, double elevationDeg, out SkyModel sky)
	{
		V3 sun = new V3(Math.Cos(elevationDeg * Rm.DegToRad) * 0.6, Math.Cos(elevationDeg * Rm.DegToRad) * 0.8, Math.Sin(elevationDeg * Rm.DegToRad));
		RenderScene s = RenderTestKit.Scene(new SkySettings { NoSky = true }, sun);
		int mi = s.AddMaterial(RenderTestKit.Mat(albedo, albedo, albedo, 1.0, 0.0, 1.0));
		s.AddObject(Prims.Quad("ground", -500, -500, 500, 500, 0.0, mi));
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 50), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 20 };
		sky = s.BuildSky();
		return s;
	}

	[Theory]
	[InlineData(0.6, 40.0)]
	[InlineData(0.3, 70.0)]
	[InlineData(0.9, 15.0)]
	public void LambertPlaneUnderTheSunHasRadianceAlbedoOverPiTimesIrradiance(double albedo, double elevation)
	{
		RenderScene s = PlaneUnderSun(albedo, elevation, out SkyModel sky);
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(24, 24, 32));
		double expected = albedo / Rm.Pi * sky.SunIrradiance.G * Math.Sin(elevation * Rm.DegToRad);
		Assert.InRange(RenderTestKit.CentreMean(r, 0.5, 1) / expected, 0.995, 1.005);
		double expectedR = albedo / Rm.Pi * sky.SunIrradiance.R * Math.Sin(elevation * Rm.DegToRad);
		Assert.InRange(RenderTestKit.CentreMean(r, 0.5, 0) / expectedR, 0.995, 1.005);
	}

	[Fact]
	public void ABoxCastsAShadowAwayFromTheSunThatIsBlackForDirectLightAndFaintWithBounces()
	{
		RenderScene s = PlaneUnderSun(0.5, 45.0, out SkyModel sky);
		int mi = s.AddMaterial(RenderTestKit.Mat(0.5, 0.5, 0.5, 1.0, 0.0, 1.0));
		s.AddObject(Prims.Box("block", new V3(-1, -1, 0), new V3(1, 1, 4), mi));
		s.Camera.OrthoHeight = 24;
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(48, 48, 16, 0));
		// direct light only: a point 3 m behind the block along the sun's shadow direction is in shadow, a point on the sun side is lit
		V3 away = new V3(-sky.SunDirection.X, -sky.SunDirection.Y, 0).Unit();
		Func<V3, double> pix = p =>
		{
			int x = (int)((p.X / (24.0 * 0.5) + 1.0) * 0.5 * 48), y = (int)((1.0 - (p.Y / (24.0 * 0.5) + 1.0) * 0.5) * 48 + 0.0);
			y = (int)((1.0 - (p.Y / 12.0 + 1.0) * 0.5) * 48);
			return r.Radiance[3 * (y * 48 + x) + 1];
		};
		Assert.True(pix(away * 3.5) < 1e-6, "shadow " + pix(away * 3.5) + " lit " + pix(away * -6.0) + " sun " + sky.SunDirection);
		Assert.True(pix(away * -6.0) > 1.0, "lit");
		RenderResult bounced = RenderTestKit.Render(s, RenderTestKit.Linear(48, 48, 32, 4));
		int sx = (int)((away * 3.5).X / 12.0 * 0.5 * 48 + 24), sy = (int)((1.0 - ((away * 3.5).Y / 12.0 + 1.0) * 0.5) * 48);
		double faint = bounced.Radiance[3 * (sy * 48 + sx) + 1];
		Assert.InRange(faint, 0.0001, 0.12 * pix(away * -6.0));
	}

	[Fact]
	public void TheSunDiscCarriesTheIrradianceOfTheSun()
	{
		V3 sun = new V3(0.3, 0.5, 0.8).Unit();
		RenderScene s = RenderTestKit.Scene(new SkySettings { NoSky = true }, sun);
		s.Camera = new RenderCamera { Eye = V3.Zero, Target = sun * 10.0, FovDeg = 2.0, Up = V3.UnitZ };
		SkyModel sky = s.BuildSky();
		int n = 200;
		RenderSettings st = RenderTestKit.Linear(n, n, 16);
		RenderResult r = RenderTestKit.Render(s, st);
		double tanHalf = Math.Tan(1.0 * Rm.DegToRad);
		double pix = 2.0 * tanHalf / n;
		double e = 0;
		for (int y = 0; y < n; y++)
		{
			for (int x = 0; x < n; x++)
			{
				double u = ((x + 0.5) / n * 2 - 1) * tanHalf, v = ((y + 0.5) / n * 2 - 1) * tanHalf;
				double cos = 1.0 / Math.Sqrt(1.0 + u * u + v * v);
				double dOmega = pix * pix * cos * cos * cos;
				e += r.Radiance[3 * (y * n + x) + 1] * dOmega;
			}
		}
		Assert.InRange(e / sky.SunIrradiance.G, 0.97, 1.03);
	}

	private static bool BruteForce(float[] p, int[] idx, V3 o, V3 d, double tMax, out double best, out int tri)
	{
		best = tMax;
		tri = -1;
		for (int t = 0; t < idx.Length / 3; t++)
		{
			V3 a = new V3(p[3 * idx[3 * t]], p[3 * idx[3 * t] + 1], p[3 * idx[3 * t] + 2]);
			V3 b = new V3(p[3 * idx[3 * t + 1]], p[3 * idx[3 * t + 1] + 1], p[3 * idx[3 * t + 1] + 2]);
			V3 c = new V3(p[3 * idx[3 * t + 2]], p[3 * idx[3 * t + 2] + 1], p[3 * idx[3 * t + 2] + 2]);
			V3 e1 = b - a, e2 = c - a, pv = V3.Cross(d, e2);
			double det = V3.Dot(e1, pv);
			if (Math.Abs(det) < 1e-18)
			{
				continue;
			}
			V3 tv = o - a;
			double u = V3.Dot(tv, pv) / det;
			if (u < 0 || u > 1)
			{
				continue;
			}
			V3 qv = V3.Cross(tv, e1);
			double v = V3.Dot(d, qv) / det;
			if (v < 0 || u + v > 1)
			{
				continue;
			}
			double tt = V3.Dot(e2, qv) / det;
			if (tt > 0 && tt < best)
			{
				best = tt;
				tri = t;
			}
		}
		return tri >= 0;
	}

	[Fact]
	public void TheBvhFindsTheSameNearestHitAsBruteForceOnARandomTriangleSoup()
	{
		Random rnd = new Random(11);
		int n = 3000;
		float[] pos = new float[n * 9];
		int[] idx = new int[n * 3];
		for (int t = 0; t < n; t++)
		{
			double cx = rnd.NextDouble() * 100 - 50, cy = rnd.NextDouble() * 100 - 50, cz = rnd.NextDouble() * 40;
			for (int k = 0; k < 3; k++)
			{
				pos[9 * t + 3 * k] = (float)(cx + rnd.NextDouble() * 6 - 3);
				pos[9 * t + 3 * k + 1] = (float)(cy + rnd.NextDouble() * 6 - 3);
				pos[9 * t + 3 * k + 2] = (float)(cz + rnd.NextDouble() * 6 - 3);
				idx[3 * t + k] = 3 * t + k;
			}
		}
		RenderScene s = new RenderScene();
		s.AddMaterial(new SceneMaterial());
		s.AddObject(SceneMesh.Create("soup", SceneKind.Other, pos, idx, 0));
		RtScene rt = RtScene.Build(s);
		Assert.Equal(n, rt.TriangleCount);
		RtStack st = new RtStack();
		int hits = 0, shadowed = 0;
		for (int i = 0; i < 1500; i++)
		{
			V3 o = new V3(rnd.NextDouble() * 140 - 70, rnd.NextDouble() * 140 - 70, rnd.NextDouble() * 60 - 10);
			V3 d = new V3(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5).Unit();
			bool bf = BruteForce(rt.P, rt.Idx, o, d, 1e9, out double tb, out int tri);
			bool fast = rt.Closest(o, d, 0.0, 1e9, st, out RtHit h);
			Assert.Equal(bf, fast);
			if (bf)
			{
				hits++;
				Assert.Equal(tb, h.T, 5);
				Assert.Equal(tri, h.Tri);
				bool occ = rt.Occluded(o, d, 0.0, tb * 0.5, st);
				Assert.False(occ);
				Assert.True(rt.Occluded(o, d, 0.0, tb * 1.01, st));
				shadowed++;
			}
		}
		Assert.True(hits > 100 && hits < 1500, "rays that hit: " + hits);
		Assert.True(shadowed == hits);
		// the box of the scene encloses everything
		Assert.True(rt.Min.X <= rt.P.Where((v, i) => i % 3 == 0).Min() + 1e-3 && rt.Radius > 10.0);
	}

	[Fact]
	public void SameSeedGivesTheSamePictureForAnyNumberOfThreadsAndOtherSeedsDiffer()
	{
		RenderScene s = SphereInFurnace(RenderTestKit.Mat(0.7, 0.4, 0.2, 0.5, 0.0, 1.5));
		RenderSettings a = RenderTestKit.Linear(32, 32, 8);
		a.Threads = 1;
		RenderSettings b = a.Clone();
		b.Threads = 4;
		RenderSettings c = a.Clone();
		c.Seed = 99;
		RenderResult ra = RenderTestKit.Render(s, a), rb = RenderTestKit.Render(s, b), rc = RenderTestKit.Render(s, c);
		Assert.Equal(ra.ToPng(), rb.ToPng());
		Assert.True(ra.Radiance.SequenceEqual(rb.Radiance));
		Assert.False(ra.Radiance.SequenceEqual(rc.Radiance));
	}

	[Fact]
	public void CancellingStopsTheRender()
	{
		RenderScene s = SphereInFurnace(RenderTestKit.Mat(0.5, 0.5, 0.5));
		RtScene rt = RtScene.Build(s);
		CancellationTokenSource cts = new CancellationTokenSource();
		cts.Cancel();
		Assert.ThrowsAny<OperationCanceledException>(() => PathTracer.Render(s, rt, s.BuildSky(), RenderTestKit.Linear(64, 64, 64), cts.Token, null));
	}

	[Fact]
	public void ProgressReportsEveryBlockAndReachesOne()
	{
		RenderScene s = SphereInFurnace(RenderTestKit.Mat(0.5, 0.5, 0.5));
		RtScene rt = RtScene.Build(s);
		double last = 0;
		int calls = 0;
		PathTracer.Render(s, rt, s.BuildSky(), RenderTestKit.Linear(48, 32, 2), CancellationToken.None, p =>
		{
			lock (this) { calls++; last = Math.Max(last, p.Fraction); }
		});
		Assert.Equal(6, calls);
		Assert.Equal(1.0, last, 6);
	}

	[Fact]
	public void TheDenoiserCalmsNoiseAndKeepsAnAlbedoEdge()
	{
		RenderScene s = RenderTestKit.Scene(new SkySettings(), new V3(0.4, 0.2, 0.9));
		int left = s.AddMaterial(RenderTestKit.Mat(0.8, 0.8, 0.8, 1.0, 0.0, 1.0));
		int right = s.AddMaterial(RenderTestKit.Mat(0.1, 0.1, 0.1, 1.0, 0.0, 1.0));
		SceneMesh a = Prims.Quad("a", -20, -20, 0, 20, 0, left);
		SceneMesh b = Prims.Quad("b", 0, -20, 20, 20, 0, right);
		s.AddObject(a);
		s.AddObject(b);
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 30), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 30 };
		RenderSettings st = RenderTestKit.Linear(48, 48, 2);
		RenderResult noisy = RenderTestKit.Render(s, st);
		st.Denoise = true;
		st.DenoiseStrength = 0.8;
		RenderResult clean = RenderTestKit.Render(s, st);
		Func<RenderResult, double> variance = r =>
		{
			double m = 0, v = 0;
			int n = 0;
			for (int y = 10; y < 38; y++) for (int x = 4; x < 18; x++) { m += r.Radiance[3 * (y * 48 + x) + 1]; n++; }
			m /= n;
			for (int y = 10; y < 38; y++) for (int x = 4; x < 18; x++) { double d = r.Radiance[3 * (y * 48 + x) + 1] - m; v += d * d; }
			return v / n;
		};
		Assert.True(variance(clean) <= variance(noisy) + 1e-12);
		double l = RenderTestKit.CentreMean(clean, 0.1, 1);
		double edgeLeft = clean.Radiance[3 * (24 * 48 + 20) + 1], edgeRight = clean.Radiance[3 * (24 * 48 + 27) + 1];
		Assert.True(edgeLeft > 3.0 * edgeRight, "the edge between the bright and the dark half stays sharp");
		Assert.True(clean.Denoised && !noisy.Denoised);
	}
}
