using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Render;
using Xunit;
using Cy = Terra.City;
using Fl = Terra.Flora;
using Fg = Terra.Figures;

namespace Terra.Tests.RenderTests;

/// <summary>Place, sun, snow, seasons, materials and the scene builders (city, trees, figures), cameras and levels of detail.</summary>
public class RenderSceneTests
{
	private static PlaceRequest At(double lat, double lon, string tz, string when, double elev = 0.0)
	{
		return new PlaceRequest { Latitude = lat, Longitude = lon, ElevationM = elev, TimeZone = tz, Local = DateTime.ParseExact(when, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) };
	}

	[Fact]
	public void SunPlacementFollowsThePlaceAndNorthForAnyPartOfTheWorld()
	{
		// Nairobi at the March equinox, local solar noon is about 12:25: the sun is nearly overhead
		SunPlacing nai = SunPlacing.Compute(At(-1.29, 36.82, "Africa/Nairobi", "2026-03-20 12:25"));
		Assert.True(nai.Ok);
		Assert.True(nai.Position.ElevationGeometric > 85.0);
		Assert.True(nai.Direction.Z > 0.99);
		// Bern at the June solstice at 13:30 summer time: high in the south (scene -Y when north is +Y)
		SunPlacing bern = SunPlacing.Compute(At(46.95, 7.45, "Europe/Zurich", "2026-06-21 13:30"));
		Assert.InRange(bern.Position.ElevationGeometric, 60.0, 67.0);
		Assert.True(bern.Direction.Y < -0.2 && Math.Abs(bern.Direction.X) < 0.5);
		// the same moment with the scene turned so that true north is +X: the sun is then towards -X
		PlaceRequest turned = At(46.95, 7.45, "Europe/Zurich", "2026-06-21 13:30");
		turned.NorthAngleDeg = -90.0;
		SunPlacing t = SunPlacing.Compute(turned);
		Assert.True(t.Direction.X < -0.2 && Math.Abs(t.Direction.Y) < 0.5);
		// southern hemisphere: Valparaiso at the December solstice, the sun is in the north (+Y)
		SunPlacing valpo = SunPlacing.Compute(At(-33.05, -71.6, "America/Santiago", "2026-12-21 14:30"));
		Assert.True(valpo.Direction.Y > 0.1 && valpo.Position.ElevationGeometric > 70.0);
		// east and west: Kyoto in the morning the sun is in the east (+X)
		SunPlacing kyoto = SunPlacing.Compute(At(35.01, 135.77, "Asia/Tokyo", "2026-04-10 08:00"));
		Assert.True(kyoto.Direction.X > 0.3);
		SunPlacing austin = SunPlacing.Compute(At(30.27, -97.74, "America/Chicago", "2026-09-22 17:30"));
		Assert.True(austin.Direction.X < -0.3);
	}

	[Fact]
	public void ApplyPutsTheSunTheSkyAndThePlaceRecordIntoTheScene()
	{
		RenderScene s = new RenderScene();
		PlaceRequest p = At(35.01, 135.77, "Asia/Tokyo", "2026-04-10 15:00");
		p.Turbidity = 4.0;
		p.CloudCover = 0.3;
		SunPlacing r = SunPlacing.Apply(s, p);
		Assert.True(r.Ok);
		Assert.Equal(4.0, s.Sky.Turbidity);
		Assert.Equal(0.3, s.Sky.CloudCover);
		Assert.Equal("Asia/Tokyo", s.Place.TimeZone);
		Assert.Equal(35.01, s.Place.Latitude, 6);
		Assert.Equal(r.Position.ElevationGeometric, s.Place.SunElevationDeg, 6);
		Assert.Equal(1.0, s.SunDirection.Length, 9);
		Assert.Empty(r.Messages.Where(m => m.Code == "W1087"));
	}

	[Fact]
	public void TheSunBelowTheHorizonWarnsAndAnInvalidPlaceOrYearBlocks()
	{
		RenderScene s = new RenderScene();
		SunPlacing night = SunPlacing.Apply(s, At(69.65, 18.96, "Europe/Oslo", "2026-12-21 12:00"));
		Assert.Contains(night.Messages, m => m.Code == "W1087");
		Assert.True(s.Place.SunElevationDeg < -0.8);
		SunPlacing bad = SunPlacing.Compute(new PlaceRequest { Latitude = 95.0, Longitude = 0.0 });
		Assert.False(bad.Ok);
		Assert.Contains(bad.Messages, m => m.Code == "E1104");
		PlaceRequest oldYear = At(0, 0, "UTC", "2026-01-01 00:00");
		oldYear.Local = new DateTime(7000 > 6000 ? 6001 : 1, 1, 1);
		Assert.Contains(SunPlacing.Compute(oldYear).Messages, m => m.Code == "E1108");
	}

	[Theory]
	[InlineData(61.2, 0.0, 15, true)]
	[InlineData(61.2, 0.0, 196, false)]
	[InlineData(-54.8, 20.0, 196, true)]
	[InlineData(-54.8, 20.0, 15, false)]
	[InlineData(-33.05, 10.0, 355, false)]
	[InlineData(-1.29, 1700.0, 100, false)]
	[InlineData(-3.07, 5800.0, 60, true)]
	[InlineData(47.0, 3000.0, 200, false)]
	[InlineData(47.0, 4200.0, 200, true)]
	public void SnowCoverFollowsLatitudeSeasonAndHeight(double lat, double elev, int doy, bool snowy)
	{
		DateTime d = new DateTime(2026, 1, 1).AddDays(doy - 1);
		double c = SnowClimate.Cover(lat, elev, d);
		if (snowy)
		{
			Assert.True(c > 0.5, "cover " + c);
		}
		else
		{
			Assert.True(c < 0.3, "cover " + c);
		}
		Assert.InRange(c, 0.0, 1.0);
	}

	[Fact]
	public void TemperatureHasTheRightSwingAndLapseRate()
	{
		Assert.Equal(27.0, SnowClimate.MeanSeaLevelC(0.0), 0);
		Assert.True(SnowClimate.MeanSeaLevelC(60.0) < 0.0);
		Assert.True(SnowClimate.Swing(60.0) > SnowClimate.Swing(10.0));
		double sea = SnowClimate.TemperatureC(45.0, 0.0, 100);
		Assert.Equal(sea - 6.5, SnowClimate.TemperatureC(45.0, 1000.0, 100), 6);
		// warmest in the north in July, in the south in January
		Assert.True(SnowClimate.TemperatureC(50.0, 0, 200) > SnowClimate.TemperatureC(50.0, 0, 20));
		Assert.True(SnowClimate.TemperatureC(-50.0, 0, 20) > SnowClimate.TemperatureC(-50.0, 0, 200));
	}

	[Fact]
	public void SnowStaysOnFlatGroundAndRoofsAndNotOnWallsFiguresOrWater()
	{
		RenderScene s = new RenderScene();
		SunPlacing.Apply(s, At(61.2, 10.4, "Europe/Oslo", "2026-01-15 12:00"));
		int g = s.AddMaterial(new SceneMaterial());
		SceneMesh box = Prims.Box("house", new V3(0, 0, 0), new V3(10, 8, 6), g, SceneKind.Building);
		s.AddObject(box);
		s.AddObject(Prims.Quad("ground", -50, -50, 50, 50, 0, g, SceneKind.Terrain));
		SceneMesh fig = Prims.Sphere("fig", new V3(20, 0, 1), 0.5, 6, 8, g, SceneKind.Figure);
		SceneMesh water = Prims.Quad("pond", 30, 30, 40, 40, 0, g, SceneKind.Water);
		s.AddObject(fig);
		s.AddObject(water);
		double cover = SeasonLook.ApplySnow(s, true);
		Assert.True(cover > 0.8);
		float[] sn = s.Meshes[0].Snow;
		float[] nrm = s.Meshes[0].EnsureNormals();
		for (int i = 0; i < s.Meshes[0].VertexCount; i++)
		{
			if (nrm[3 * i + 2] > 0.99f)
			{
				Assert.True(sn[i] > 0.8f, "roof vertex");
			}
			else if (Math.Abs(nrm[3 * i + 2]) < 0.01f)
			{
				Assert.Equal(0f, sn[i]);
			}
		}
		Assert.NotNull(s.Meshes[1].Snow);
		Assert.Null(s.Meshes[2].Snow);
		Assert.Null(s.Meshes[3].Snow);
		SeasonLook.ApplySnow(s, false);
		Assert.All(s.Meshes, m => Assert.Null(m.Snow));
		// in Valparaiso in December there is none
		RenderScene w = new RenderScene();
		SunPlacing.Apply(w, At(-33.05, -71.6, "America/Santiago", "2026-12-21 12:00"));
		w.AddMaterial(new SceneMaterial());
		w.AddObject(Prims.Quad("ground", -50, -50, 50, 50, 0, 0, SceneKind.Terrain));
		SeasonLook.ApplySnow(w, true);
		Assert.Null(w.Meshes[0].Snow);
	}

	[Fact]
	public void SnowWhitensTheRenderedGroundAndRoof()
	{
		RenderScene s = RenderTestKit.Scene(new SkySettings(), new V3(0.3, 0.2, 0.9));
		int m = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.05, 0.15, 0.03), Roughness = 0.9, Ior = 1.0 });
		SceneMesh ground = Prims.Quad("g", -20, -20, 20, 20, 0, m, SceneKind.Terrain);
		s.AddObject(ground);
		s.Camera = new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, 0, 30), Target = V3.Zero, Up = new V3(0, 1, 0), OrthoHeight = 20 };
		RenderResult plain = RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 8, 1));
		ground.Snow = Enumerable.Repeat(1f, 4).ToArray();
		RenderResult white = RenderTestKit.Render(s, RenderTestKit.Linear(16, 16, 8, 1));
		Assert.True(RenderTestKit.CentreMean(white, 0.5, 2) > 8.0 * RenderTestKit.CentreMean(plain, 0.5, 2));
		// white, not grey-green: all three channels are within 10 percent of each other
		Assert.InRange(RenderTestKit.CentreMean(white, 0.5, 2) / RenderTestKit.CentreMean(white, 0.5, 0), 0.9, 1.1);
	}

	[Fact]
	public void GrassGreennessFollowsTheSeasonsOfBothHemispheres()
	{
		Assert.True(SeasonLook.Greenness(46.95, new DateTime(2026, 7, 10)) > 0.95);
		Assert.True(SeasonLook.Greenness(46.95, new DateTime(2026, 1, 10)) < 0.05);
		Assert.True(SeasonLook.Greenness(-33.05, new DateTime(2026, 1, 10)) > 0.95);
		Assert.True(SeasonLook.Greenness(-33.05, new DateTime(2026, 7, 10)) < 0.05);
		Assert.Equal(1.0, SeasonLook.Greenness(-1.29, new DateTime(2026, 1, 10)));
		Assert.Equal(1.0, SeasonLook.Greenness(5.0, new DateTime(2026, 7, 10)));
		Col lush = SeasonLook.GrassTint(46.95, new DateTime(2026, 7, 10));
		Col dormant = SeasonLook.GrassTint(46.95, new DateTime(2026, 1, 10));
		Assert.True(dormant.B < lush.B && dormant.R > dormant.B);
	}

	[Fact]
	public void SeasonalGroundMaterialsAreTintedAndOthersAreNot()
	{
		RenderScene s = new RenderScene();
		SunPlacing.Apply(s, At(46.95, 7.45, "Europe/Zurich", "2026-01-10 12:00"));
		int grass = s.AddMaterial(new SceneMaterial { BaseColor = Col.White, SeasonalGround = true });
		int brick = s.AddMaterial(new SceneMaterial { BaseColor = Col.White });
		Assert.Equal(1, SeasonLook.ApplyGrassTint(s));
		Assert.True(s.Materials[grass].BaseColor.B < 0.8);
		Assert.Equal(1.0, s.Materials[brick].BaseColor.B);
	}

	[Fact]
	public void LibraryMaterialsBecomeSceneMaterialsWithTexturesAndPhysicalValues()
	{
		RenderScene s = new RenderScene();
		MaterialBank bank = new MaterialBank(s) { TextureSize = 64 };
		int brick = bank.FromLibrary("brick-red");
		int glass = bank.FromLibrary("glass-clear");
		int steel = bank.FromLibrary("steel-brushed");
		int water = bank.FromLibrary("water-calm");
		Assert.Equal(brick, bank.FromLibrary("brick-red"));
		SceneMaterial b = s.Materials[brick];
		Assert.True(b.AlbedoTexture >= 0 && b.NormalTexture >= 0 && b.RoughnessTexture >= 0);
		Assert.Equal(64, s.Textures[b.AlbedoTexture].Width);
		Assert.Equal(3, s.Textures[b.AlbedoTexture].Channels);
		Assert.True(s.Textures[b.AlbedoTexture].Srgb && !s.Textures[b.NormalTexture].Srgb);
		Assert.Equal("brick-red", b.TerraId);
		Assert.True(s.Materials[glass].Transmission >= 0.9 && s.Materials[glass].Thin && !s.Materials[glass].CanSnow);
		Assert.True(s.Materials[steel].Metallic > 0.5);
		Assert.True(s.Materials[water].Transmission > 0.0 || !s.Materials[water].CanSnow);
		Assert.Throws<KeyNotFoundException>(() => bank.FromLibrary("no-such-material"));
		RenderScene f = new RenderScene();
		MaterialBank flat = new MaterialBank(f) { UseTextures = false };
		int fb = flat.FromLibrary("brick-red");
		Assert.Equal(-1, f.Materials[fb].AlbedoTexture);
		Assert.Empty(f.Textures);
		Assert.True(f.Materials[fb].BaseColor.R > f.Materials[fb].BaseColor.B);
	}

	[Fact]
	public void BakedMaterialsAreSharedAcrossBanksThroughTheCache()
	{
		// a private store: other tests bake through the process-wide one at the same time
		MaterialBank.BakeStore store = new MaterialBank.BakeStore();
		RenderScene a = new RenderScene(), b = new RenderScene();
		new MaterialBank(a) { TextureSize = 256, Store = store }.FromLibrary("roof-slate");
		int n = store.Count;
		Assert.Equal(1, n);
		new MaterialBank(b) { TextureSize = 256, Store = store }.FromLibrary("roof-slate");
		Assert.Equal(n, store.Count);
		Assert.Same(a.Textures[0].Data, b.Textures[0].Data);
		RenderScene c = new RenderScene();
		new MaterialBank(c) { TextureSize = 64, Store = store }.FromLibrary("roof-slate");
		Assert.Equal(n, store.Count);
		Assert.Equal(64, c.Textures[0].Width);
		Assert.Equal(64 * 64 * 3, c.Textures[0].Data.Length);
		new MaterialBank(c) { TextureSize = 512, Store = store }.FromLibrary("roof-slate");
		Assert.Equal(n + 1, store.Count);
		store.Clear();
		Assert.Equal(0, store.Count);
	}

	private static Cy.CityModel OneHouse(Cy.RoofType roof, double w = 12, double d = 9, double h = 9)
	{
		Cy.CityModel m = new Cy.CityModel { Name = "t" };
		Cy.Polygon fp = new Cy.Polygon(new[] { new Cy.Pt(0, 0), new Cy.Pt(w, 0), new Cy.Pt(w, d), new Cy.Pt(0, d) });
		Cy.RoofSpec rs = roof == Cy.RoofType.Flat ? Cy.RoofSpec.Flat(h, "parametric") : Cy.RoofFactory.Make(roof, fp, h, 30.0);
		m.Objects.Add(new Cy.CityObject { Id = "B1", Kind = Cy.CityKind.Building, Footprint = fp, BaseZ = 0, Roof = rs });
		return m;
	}

	[Fact]
	public void CityObjectsBecomeBuildingsWithWallsRoofsAndWindows()
	{
		RenderScene s = new RenderScene();
		SceneBuilder b = new SceneBuilder(s, 32, true);
		Assert.Equal(1, b.AddCity(OneHouse(Cy.RoofType.Gable), new CityLook { Windows = true }));
		SceneMesh m = s.Meshes[0];
		Assert.Equal(SceneKind.Building, m.Kind);
		Assert.True(m.TriangleCount > 12);
		Assert.Contains(s.Materials, x => x.Name == "window-glass");
		Assert.Contains(s.Materials, x => x.Name.StartsWith("roof-", StringComparison.Ordinal));
		m.Bounds(out V3 lo, out V3 hi);
		Assert.Equal(0.0, lo.Z, 3);
		Assert.InRange(hi.Z, 9.0, 14.0);
		Assert.InRange(hi.X - lo.X, 12.0, 12.2);
		RenderScene n = new RenderScene();
		new SceneBuilder(n, 32, true).AddCity(OneHouse(Cy.RoofType.Gable), new CityLook { Windows = false });
		Assert.True(n.Meshes[0].TriangleCount < m.TriangleCount);
		Assert.DoesNotContain(n.Materials, x => x.Name == "window-glass");
		// floors are dropped: nothing in the mesh faces straight down
		float[] nr = n.Meshes[0].ComputeNormals();
		int[] idx = n.Meshes[0].Indices;
		for (int t = 0; t < n.Meshes[0].TriangleCount; t++)
		{
			V3 a = new V3(n.Meshes[0].Pos[3 * idx[3 * t]], n.Meshes[0].Pos[3 * idx[3 * t] + 1], n.Meshes[0].Pos[3 * idx[3 * t] + 2]);
			V3 bb = new V3(n.Meshes[0].Pos[3 * idx[3 * t + 1]], n.Meshes[0].Pos[3 * idx[3 * t + 1] + 1], n.Meshes[0].Pos[3 * idx[3 * t + 1] + 2]);
			V3 c = new V3(n.Meshes[0].Pos[3 * idx[3 * t + 2]], n.Meshes[0].Pos[3 * idx[3 * t + 2] + 1], n.Meshes[0].Pos[3 * idx[3 * t + 2] + 2]);
			Assert.True(V3.Cross(bb - a, c - a).Unit().Z > -0.99);
		}
	}

	[Fact]
	public void FlatAndSlopedRoofsGetDifferentMaterialsAndTheSameIdGivesTheSameLook()
	{
		RenderScene a = new RenderScene(), b = new RenderScene();
		new SceneBuilder(a, 16, false).AddCity(OneHouse(Cy.RoofType.Flat), new CityLook { Windows = false });
		new SceneBuilder(b, 16, false).AddCity(OneHouse(Cy.RoofType.Flat), new CityLook { Windows = false });
		Assert.Equal(a.Materials.Select(m => m.Name), b.Materials.Select(m => m.Name));
		Assert.Contains(a.Materials, m => CityLook.FlatRoofChoices.Contains(m.Name));
		RenderScene c = new RenderScene();
		new SceneBuilder(c, 16, false).AddCity(OneHouse(Cy.RoofType.Hip), new CityLook { Windows = false, Walls = "brick-red", Roofs = "roof-slate" });
		Assert.Contains(c.Materials, m => m.Name == "brick-red");
		Assert.Contains(c.Materials, m => m.Name == "roof-slate");
	}

	[Fact]
	public void TreesShareOneMeshPerLookAndWinterTreesLoseTheirLeaves()
	{
		RenderScene s = new RenderScene();
		SceneBuilder b = new SceneBuilder(s, 16, false);
		Fl.TreeSpec summer = new Fl.TreeSpec { SpeciesId = "quercus-robur", Height = 10, Seed = 2, Lod = Fl.TreeLod.Low, Date = new DateTime(2026, 7, 15), Latitude = 47 };
		b.AddTree(summer, 0, 0, 0);
		b.AddTree(summer, 10, 0, 0, 90.0);
		Assert.Single(s.Meshes);
		Assert.Equal(2, s.Instances.Count);
		Fl.TreeSpec winter = summer.Clone();
		winter.Date = new DateTime(2026, 1, 15);
		b.AddTree(winter, 20, 0, 0);
		Assert.Equal(2, s.Meshes.Count);
		Func<SceneMesh, int> leaves = m => m.TriMaterial.Count(i => s.Materials[i].Cutout != CutoutKind.None);
		Assert.True(leaves(s.Meshes[0]) > 20);
		Assert.True(leaves(s.Meshes[1]) < leaves(s.Meshes[0]) / 4);
		Assert.Equal(SceneKind.Tree, s.Meshes[0].Kind);
		Assert.Contains(s.Materials, m => m.Cutout == CutoutKind.BroadLeaf && m.DiffuseTransmission > 0.0);
		// the instance with a rotation moves the crown but keeps the height
		s.Bounds(out V3 lo, out V3 hi);
		Assert.InRange(hi.Z - lo.Z, 9.5, 10.5);
	}

	[Fact]
	public void FiguresKeepTheirColourAtlasAndHeightAndShareOneMesh()
	{
		Fg.PersonFigure p = Fg.PersonBuilder.Build(new FigurePersonOptions { Age = 35, HeightCm = 180 }, FigureDetail.Low);
		RenderScene s = new RenderScene();
		SceneBuilder b = new SceneBuilder(s, 16, true);
		int mesh = b.FigureMesh(p.Mesh, "person");
		SceneInstance i1 = b.AddFigure(mesh, 5, 5, 2, 90.0);
		SceneInstance i2 = b.AddFigure(mesh, 9, 5, 2, 0.0, 1.0);
		Assert.Single(s.Meshes);
		Assert.Equal(SceneKind.Figure, s.Meshes[0].Kind);
		Assert.True(s.Textures.Count == 1 && s.Textures[0].Channels == 4 && s.Textures[0].Srgb);
		Assert.All(s.Materials, m => Assert.False(m.CanSnow));
		Assert.Contains(s.Materials, m => m.Name == "figure-Skin" && m.Sheen > 0.0);
		s.Bounds(out V3 lo, out V3 hi);
		Assert.Equal(2.0, lo.Z, 2);
		Assert.InRange(hi.Z - lo.Z, 1.7, 1.95);
		Assert.NotSame(i1.Transform, i2.Transform);
	}

	[Fact]
	public void MeshesWithLibraryMaterialsGetMetricUvsAndTerrainIsMapped()
	{
		RenderScene s = new RenderScene();
		SceneBuilder b = new SceneBuilder(s, 32, true);
		b.AddTerrain("t", 0, 0, 10.0, 4, 4, (x, y) => 0.1 * x, "grass-lawn");
		SceneMesh m = s.Meshes[0];
		Assert.NotNull(m.Uv);
		Assert.Equal(m.VertexCount * 2, m.Uv.Length);
		// the uv spans many tiles over 40 metres (a tile of grass is about a metre)
		Assert.True(m.Uv.Max() - m.Uv.Min() > 10.0f);
		Assert.Equal(SceneKind.Terrain, m.Kind);
		b.AddGroundPlane(-1.0, 5000.0);
		Assert.True(s.Meshes[1].Backdrop);
		s.Bounds(out V3 lo, out V3 hi);
		Assert.InRange(hi.X, 39.9, 40.1);
	}

	[Fact]
	public void CamerasFrameTheSceneForEveryView()
	{
		RenderScene s = new RenderScene();
		int m = s.AddMaterial(new SceneMaterial());
		s.AddObject(Prims.Box("a", new V3(-50, -50, 0), new V3(50, 50, 20), m));
		foreach (ViewKind v in Enum.GetValues(typeof(ViewKind)))
		{
			RenderCamera c = CameraPlanner.Frame(s, v);
			Assert.Null(c.Problem());
			if (v == ViewKind.Panorama)
			{
				Assert.Equal(CameraKind.Panorama, c.Kind);
				Assert.Equal(1.7, c.Eye.Z, 6);
			}
		}
		RenderCamera top = CameraPlanner.Frame(s, ViewKind.Top);
		Assert.True(top.Eye.Z > 100.0 && Math.Abs(top.Eye.X) < 1e-9);
		RenderCamera street = CameraPlanner.Frame(s, ViewKind.Street);
		Assert.Equal(1.7, street.Eye.Z, 6);
		Assert.True(new V3(street.Eye.X, street.Eye.Y, 0).Length > 40.0);
		// aerial: the centre of the box is in the middle of the picture and the whole box fits the field of view
		RenderCamera aerial = CameraPlanner.Frame(s, ViewKind.Aerial, 225.0);
		Assert.True(aerial.Eye.X < 0 && aerial.Eye.Y < 0 && aerial.Eye.Z > 20);
		V3 fwd = (aerial.Target - aerial.Eye).Unit();
		foreach (V3 corner in new[] { new V3(-50, -50, 0), new V3(50, 50, 20), new V3(50, -50, 20), new V3(-50, 50, 0) })
		{
			V3 d = (corner - aerial.Eye).Unit();
			Assert.True(Math.Acos(V3.Dot(fwd, d)) < aerial.FovDeg * 0.5 * Rm.DegToRad * 1.05, "corner outside the picture");
		}
		// north turned: the aerial camera stays on the south-west side of the true scene
		s.NorthAngleDeg = 90.0;
		RenderCamera turned = CameraPlanner.Frame(s, ViewKind.Aerial, 225.0);
		Assert.True(turned.Eye.X > 0 && turned.Eye.Y < 0, "north is -X, so south-west is +X, -Y");
	}

	[Fact]
	public void OrbitKeepsDistanceAndHeightAndReturnsAfterAFullTurn()
	{
		RenderCamera c = new RenderCamera { Eye = new V3(30, 0, 12), Target = new V3(0, 0, 2) };
		RenderCamera o = CameraPlanner.Orbit(c, 90.0);
		Assert.Equal((c.Eye - c.Target).Length, (o.Eye - o.Target).Length, 9);
		Assert.Equal(c.Eye.Z, o.Eye.Z, 9);
		Assert.Equal(0.0, o.Eye.X, 9);
		Assert.Equal(30.0, o.Eye.Y, 9);
		RenderCamera full = CameraPlanner.Orbit(c, 360.0);
		Assert.Equal(c.Eye.X, full.Eye.X, 9);
		Assert.Equal(c.Eye.Y, full.Eye.Y, 9);
	}

	[Fact]
	public void BadCamerasAreReported()
	{
		Assert.NotNull(new RenderCamera { Eye = V3.Zero, Target = V3.Zero }.Problem());
		Assert.NotNull(new RenderCamera { Eye = new V3(0, 0, 5), Target = V3.Zero, Up = V3.UnitZ }.Problem());
		Assert.NotNull(new RenderCamera { Eye = new V3(0, -5, 0), Target = V3.Zero, FovDeg = 0.5 }.Problem());
		Assert.NotNull(new RenderCamera { Eye = new V3(double.NaN, 0, 1), Target = V3.Zero }.Problem());
		Assert.NotNull(new RenderCamera { Kind = CameraKind.Orthographic, Eye = new V3(0, -5, 0), Target = V3.Zero, OrthoHeight = 0 }.Problem());
		Assert.Null(new RenderCamera { Kind = CameraKind.Panorama, Eye = new V3(0, 0, 2), Target = new V3(0, 0, 2) }.Problem());
	}

	private static RenderScene Forest()
	{
		RenderScene s = new RenderScene { Camera = new RenderCamera { Eye = new V3(0, -80, 40), Target = V3.Zero } };
		SceneBuilder b = new SceneBuilder(s, 16, false);
		b.AddTerrain("t", -200, -200, 5.0, 80, 80, (x, y) => 0.0, "grass-lawn");
		Fl.TreeSpec spec = new Fl.TreeSpec { SpeciesId = "quercus-robur", Height = 12, Seed = 1, Lod = Fl.TreeLod.High, Date = new DateTime(2026, 7, 1), Latitude = 47 };
		for (int i = 0; i < 40; i++)
		{
			b.AddTree(spec, -150 + i * 7.5, (i % 5) * 20 - 40 + i * 3, 0);
		}
		for (int i = 0; i < 4; i++)
		{
			b.AddTree(spec, -60 + i * 40, 900, 0);
		}
		return s;
	}

	[Fact]
	public void LevelOfDetailDependsOnDistanceAndShrinksTheSceneToTheBudget()
	{
		RenderScene s = Forest();
		LodResult full = LodPlanner.Plan(s, long.MaxValue, 1.0, true);
		Assert.Equal(full.TrianglesBefore, full.TrianglesAfter);
		Assert.All(full.Rows, r => Assert.Equal(0, r.Level));
		LodResult byDistance = LodPlanner.Plan(s, long.MaxValue);
		Assert.True(byDistance.TrianglesAfter < full.TrianglesAfter);
		var trees = byDistance.Rows.Where(r => r.Kind == SceneKind.Tree).OrderBy(r => r.Distance).ToList();
		Assert.True(trees.First().Level <= trees.Last().Level, "nearer trees never get a coarser level than farther ones");
		Assert.True(trees.Last().Level >= 2);
		Assert.Equal(0, byDistance.Rows.First(r => r.Kind == SceneKind.Terrain).Level);
		Assert.False(byDistance.BudgetForced);
		long budget = byDistance.TrianglesAfter / 2;
		LodResult forced = LodPlanner.Plan(s, budget);
		Assert.True(forced.BudgetForced);
		Assert.True(forced.TrianglesAfter <= Math.Max(budget, forced.TrianglesBefore / 40) || forced.OverBudget);
		Assert.True(forced.TrianglesAfter < byDistance.TrianglesAfter);
		Assert.Equal(s.Instances.Count, forced.Scene.Instances.Count);
		// every mesh of the result is a valid mesh
		foreach (SceneMesh m in forced.Scene.Meshes)
		{
			Assert.All(m.Indices, i => Assert.InRange(i, 0, m.VertexCount - 1));
			Assert.Equal(m.TriangleCount, m.TriMaterial.Length);
		}
	}

	[Fact]
	public void ClusteringKeepsTheShapeAndProxiesAreSmall()
	{
		SceneMesh sphere = Prims.Sphere("s", V3.Zero, 5.0, 40, 80, 0);
		SceneMesh coarse = MeshSimplifier.Cluster(sphere, 1.0);
		Assert.True(coarse.TriangleCount < sphere.TriangleCount / 5 && coarse.TriangleCount > 10);
		sphere.Bounds(out V3 a, out V3 b);
		coarse.Bounds(out V3 c, out V3 d);
		Assert.True((b - a).Length - (d - c).Length < 2.5);
		Assert.Equal(sphere.TriangleCount, MeshSimplifier.Cluster(sphere, 0.0).TriangleCount);
		RenderScene s = new RenderScene();
		SceneBuilder sb = new SceneBuilder(s, 16, false);
		sb.AddTree(new Fl.TreeSpec { SpeciesId = "quercus-robur", Height = 14, Lod = Fl.TreeLod.High, Date = new DateTime(2026, 7, 1), Latitude = 47 }, 0, 0, 0);
		SceneMesh tree = s.Meshes[0];
		SceneMesh proxy = MeshSimplifier.Proxy(tree, 0, 1);
		Assert.True(proxy.TriangleCount < 400 && proxy.TriangleCount > 20);
		Assert.Equal(3, proxy.Lod);
		tree.Bounds(out V3 t0, out V3 t1);
		proxy.Bounds(out V3 p0, out V3 p1);
		Assert.InRange(p1.Z - p0.Z, (t1.Z - t0.Z) * 0.7, (t1.Z - t0.Z) * 1.3);
		SceneMesh houseProxy = MeshSimplifier.Proxy(Prims.Box("h", new V3(0, 0, 0), new V3(5, 5, 5), 0, SceneKind.Building), 0, 0);
		Assert.Equal(12, houseProxy.TriangleCount);
	}

	[Fact]
	public void AutoExposureShowsWhiteAtMiddayDimmerAtDuskAndDarkAtNight()
	{
		Func<double, double, double> white = (el, cloud) =>
		{
			SkyModel sky = new SkyModel(new V3(Math.Cos(el * Rm.DegToRad), 0, Math.Sin(el * Rm.DegToRad)), new SkySettings { CloudCover = cloud });
			// a white horizontal surface has radiance E/pi
			double e = sky.SunIrradiance.Luma * Math.Max(0, sky.SunDirection.Z) + sky.SkyIrradianceHorizontal.Luma;
			return e / Rm.Pi * Tone.AutoExposure(sky, 0.0);
		};
		Assert.InRange(white(60, 0.0), 0.85, 1.0);
		Assert.InRange(white(30, 0.0), 0.5, 0.95);
		Assert.InRange(white(60, 1.0), 0.5, 0.95);
		Assert.InRange(white(-6, 0.0), 0.01, 0.2);
		Assert.True(white(-20, 0.0) < 0.05);
		Assert.True(white(60, 0.0) > white(5, 0.0) && white(5, 0.0) > white(-6, 0.0) && white(-6, 0.0) > white(-20, 0.0));
		SkyModel s = new SkyModel(V3.UnitZ, new SkySettings());
		Assert.Equal(2.0 * Tone.AutoExposure(s, 0.0), Tone.AutoExposure(s, 1.0), 9);
	}

	[Fact]
	public void MatrixOfPlacesAnySunAnywhere()
	{
		int n = 0;
		foreach (Cy.PlaceFixture p in Cy.CityFixtures.Places)
		{
			var ll = Terra.Geodesy.ModelCrs.ToLonLat(p.Crs, p.OriginE, p.OriginN);
			PlaceRequest r = new PlaceRequest { Latitude = ll.Lat, Longitude = ll.Lon, Local = new DateTime(2026, 6, 21, 12, 0, 0) };
			RenderScene s = new RenderScene();
			SunPlacing sp = SunPlacing.Apply(s, r);
			Assert.True(sp.Ok, p.Name);
			Assert.True(Math.Abs(Math.Abs(s.Place.Latitude) - Math.Abs(ll.Lat)) < 1e-9);
			Assert.True(s.SunDirection.IsFinite && Math.Abs(s.SunDirection.Length - 1.0) < 1e-9, p.Name);
			// at the June solstice the noon sun is high in the north hemisphere and lower in the south
			Assert.True(ll.Lat >= 0 ? s.Place.SunElevationDeg > 25.0 : s.Place.SunElevationDeg > 0.0, p.Name);
			SkyModel sky = s.BuildSky();
			Assert.True(sky.HorizontalIrradianceLuma > 50.0, p.Name);
			n++;
		}
		Assert.Equal(21, n);
	}
}
