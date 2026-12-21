using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Render;
using Xunit;
using Cy = Terra.City;
using Fl = Terra.Flora;
using Fg = Terra.Figures;

namespace Terra.Tests.RenderTests;

/// <summary>The glTF, USD and USDZ writers and the independent checkers that read the files back.</summary>
public class RenderExportTests
{
	internal static RenderScene SampleScene(bool snow = true, bool figure = true)
	{
		RenderScene s = new RenderScene { Name = "Export sample" };
		SunPlacing.Apply(s, new PlaceRequest { Latitude = 61.2, Longitude = 10.4, TimeZone = "Europe/Oslo", Local = new DateTime(2026, 1, 15, 12, 30, 0) });
		SceneBuilder b = new SceneBuilder(s, 32, true);
		b.AddTerrain("terrain", -40, -40, 8.0, 10, 10, (x, y) => 0.05 * x + 0.5 * Math.Sin(y * 0.1), "grass-lawn");
		Cy.CityModel m = new Cy.CityModel();
		Cy.Polygon fp = new Cy.Polygon(new[] { new Cy.Pt(0, 0), new Cy.Pt(12, 0), new Cy.Pt(12, 9), new Cy.Pt(0, 9) });
		m.Objects.Add(new Cy.CityObject { Id = "B1", Kind = Cy.CityKind.Building, Footprint = fp, BaseZ = 0, Roof = Cy.RoofFactory.Make(Cy.RoofType.Gable, fp, 8.0, 30.0) });
		b.AddCity(m, new CityLook { Windows = true });
		Fl.TreeSpec t = new Fl.TreeSpec { SpeciesId = "quercus-robur", Height = 8, Seed = 3, Lod = Fl.TreeLod.Low, Date = new DateTime(2026, 7, 10), Latitude = 47.0 };
		b.AddTree(t, 20, 10, 1.0);
		b.AddTree(t, -15, 18, 0.5, 120.0);
		Fl.TreeSpec bare = t.Clone();
		bare.Date = s.Place.Local.Date;
		bare.Latitude = 61.2;
		b.AddTree(bare, 30, -20, 0.5);
		if (figure)
		{
			Fg.PersonFigure p = Fg.PersonBuilder.Build(new FigurePersonOptions { Age = 30 }, FigureDetail.Low);
			b.AddFigure(b.FigureMesh(p.Mesh, "person"), 8, -6, 0.0, 45.0);
		}
		if (snow)
		{
			SeasonLook.ApplySnow(s, true);
		}
		s.Camera = CameraPlanner.Frame(s, ViewKind.Aerial);
		return s;
	}

	[Fact]
	public void GltfOfAScenePassesItsOwnCheckInBothForms()
	{
		RenderScene s = SampleScene();
		GltfResult g = GltfWriter.Build(s, new GltfOptions());
		Assert.Null(GltfCheck.Check(g, false));
		GltfResult b = GltfWriter.Build(s, new GltfOptions { Binary = true });
		Assert.Null(GltfCheck.Check(b, true));
		Assert.Null(GltfCheck.CheckGlb(b.Glb, out string json, out byte[] bin));
		Assert.True(json.Contains("\"bufferView\""));
		Assert.True(bin.Length > g.Buffer.Length, "the images travel inside the binary");
		Assert.True(g.Images.Count > 0 && g.Images.Keys.All(k => k.StartsWith("textures/")));
		Assert.True(g.Triangles > 0);
	}

	[Fact]
	public void GltfStructureMatchesTheScene()
	{
		RenderScene s = SampleScene();
		GltfResult g = GltfWriter.Build(s, new GltfOptions());
		using (JsonDocument d = JsonDocument.Parse(g.Json))
		{
			JsonElement r = d.RootElement;
			Assert.Equal("2.0", r.GetProperty("asset").GetProperty("version").GetString());
			int instances = s.Instances.Count;
			int cameraAndSun = 2;
			Assert.Equal(instances + cameraAndSun, r.GetProperty("nodes").GetArrayLength());
			Assert.Equal(s.Meshes.Count, r.GetProperty("meshes").GetArrayLength());
			Assert.True(r.GetProperty("materials").GetArrayLength() >= s.Materials.Count);
			Assert.Equal(1, r.GetProperty("cameras").GetArrayLength());
			JsonElement light = r.GetProperty("extensions").GetProperty("KHR_lights_punctual").GetProperty("lights")[0];
			Assert.Equal("directional", light.GetProperty("type").GetString());
			Assert.True(light.GetProperty("intensity").GetDouble() > 1000.0);
			Assert.Contains("KHR_lights_punctual", r.GetProperty("extensionsUsed").EnumerateArray().Select(x => x.GetString()));
			JsonElement terra = r.GetProperty("asset").GetProperty("extras").GetProperty("terra");
			Assert.Equal(61.2, terra.GetProperty("latitude").GetDouble(), 6);
			Assert.Equal("Europe/Oslo", terra.GetProperty("timeZone").GetString());
			Assert.Equal(s.Place.SunElevationDeg, terra.GetProperty("sunElevationDeg").GetDouble(), 3);
			// the two trees share one mesh: exactly one node pair uses the same mesh index
			var meshUse = r.GetProperty("nodes").EnumerateArray().Where(n => n.TryGetProperty("mesh", out _)).GroupBy(n => n.GetProperty("mesh").GetInt32()).ToList();
			Assert.Contains(meshUse, grp => grp.Count() == 2);
			// materials: snow versions exist and are white
			var snow = r.GetProperty("materials").EnumerateArray().Where(m => m.GetProperty("name").GetString().EndsWith("+snow")).ToList();
			Assert.NotEmpty(snow);
			Assert.True(snow[0].GetProperty("pbrMetallicRoughness").GetProperty("baseColorFactor")[0].GetDouble() > 0.7);
			// leaves are cut-outs, windows glass is smooth
			Assert.Contains(r.GetProperty("materials").EnumerateArray(), m => m.TryGetProperty("alphaMode", out var am) && am.GetString() == "MASK");
			Assert.Contains(r.GetProperty("materials").EnumerateArray(), m => m.GetProperty("name").GetString() == "window-glass" && m.GetProperty("pbrMetallicRoughness").GetProperty("roughnessFactor").GetDouble() < 0.05);
		}
	}

	[Fact]
	public void SceneZUpBecomesGltfYUpWithoutMirroring()
	{
		RenderScene s = new RenderScene();
		s.AddMaterial(new SceneMaterial());
		SceneMesh tri = SceneMesh.Create("t", SceneKind.Other, new float[] { 1, 2, 3, 4, 2, 3, 1, 6, 3 }, new[] { 0, 1, 2 }, 0);
		s.AddObject(tri);
		GltfResult g = GltfWriter.Build(s, new GltfOptions { IncludeSun = false, IncludeCamera = false });
		using (JsonDocument d = JsonDocument.Parse(g.Json))
		{
			JsonElement acc = d.RootElement.GetProperty("accessors")[0];
			Assert.Equal(1.0, acc.GetProperty("min")[0].GetDouble());
			Assert.Equal(3.0, acc.GetProperty("min")[1].GetDouble());
			Assert.Equal(-6.0, acc.GetProperty("min")[2].GetDouble());
			Assert.Equal(4.0, acc.GetProperty("max")[0].GetDouble());
			Assert.Equal(3.0, acc.GetProperty("max")[1].GetDouble());
			Assert.Equal(-2.0, acc.GetProperty("max")[2].GetDouble());
		}
		// first vertex in the buffer: (1, 3, -2)
		Assert.Equal(1f, BitConverter.ToSingle(g.Buffer, 0));
		Assert.Equal(3f, BitConverter.ToSingle(g.Buffer, 4));
		Assert.Equal(-2f, BitConverter.ToSingle(g.Buffer, 8));
		// a translation of (10, 20, 30) becomes (10, 30, -20) in column-major order
		double[] m = GltfWriter.NodeMatrix(Mat4.Translation(10, 20, 30));
		Assert.Equal(10.0, m[12], 9);
		Assert.Equal(30.0, m[13], 9);
		Assert.Equal(-20.0, m[14], 9);
		Assert.Equal(1.0, m[0] * m[5] * m[10], 9);
		// a rotation about the scene's vertical axis is a rotation about glTF's Y axis with the same handedness: det +1
		double[] r = GltfWriter.NodeMatrix(Mat4.RotationZ(Math.PI / 2));
		double det = r[0] * (r[5] * r[10] - r[9] * r[6]) - r[4] * (r[1] * r[10] - r[9] * r[2]) + r[8] * (r[1] * r[6] - r[5] * r[2]);
		Assert.Equal(1.0, det, 9);
	}

	[Fact]
	public void TheSunNodeShinesFromTheSunTowardsTheSceneAndTheCameraLooksAtItsTarget()
	{
		V3 sun = new V3(0.3, -0.5, 0.8).Unit();
		double[] q = GltfWriter.SunRotation(sun);
		V3 shine = Rotate(q, new V3(0, 0, -1));
		V3 want = -GltfWriter.ToY(sun);
		Assert.Equal(want.X, shine.X, 6);
		Assert.Equal(want.Y, shine.Y, 6);
		Assert.Equal(want.Z, shine.Z, 6);
		RenderCamera c = new RenderCamera { Eye = new V3(10, -20, 8), Target = new V3(1, 2, 3), Up = V3.UnitZ };
		GltfWriter.CameraPose(c, out double[] cq, out V3 pos);
		V3 look = Rotate(cq, new V3(0, 0, -1));
		V3 expect = (GltfWriter.ToY(c.Target) - GltfWriter.ToY(c.Eye)).Unit();
		Assert.Equal(expect.X, look.X, 6);
		Assert.Equal(expect.Y, look.Y, 6);
		Assert.Equal(expect.Z, look.Z, 6);
		V3 up = Rotate(cq, new V3(0, 1, 0));
		Assert.True(up.Y > 0.5);
		Assert.Equal(0.0, V3.Dot(up, look), 6);
	}

	private static V3 Rotate(double[] q, V3 v)
	{
		double x = q[0], y = q[1], z = q[2], w = q[3];
		V3 u = new V3(x, y, z);
		return v * (w * w - V3.Dot(u, u)) + u * (2.0 * V3.Dot(u, v)) + V3.Cross(u, v) * (2.0 * w);
	}

	[Fact]
	public void OutputIsByteForByteReproducible()
	{
		RenderScene a = SampleScene(), b = SampleScene();
		Assert.Equal(GltfWriter.Build(a, new GltfOptions { Binary = true }).Glb, GltfWriter.Build(b, new GltfOptions { Binary = true }).Glb);
		UsdWriter.BuildPackage(a, new UsdOptions(), out UsdResult ra);
		UsdWriter.BuildPackage(b, new UsdOptions(), out UsdResult rb);
		Assert.Equal(ra.Usda, rb.Usda);
		Assert.Equal(UsdWriter.BuildPackage(a, new UsdOptions(), out _), UsdWriter.BuildPackage(b, new UsdOptions(), out _));
	}

	[Fact]
	public void TheGltfCheckerCatchesDamage()
	{
		RenderScene s = SampleScene(false, false);
		GltfResult g = GltfWriter.Build(s, new GltfOptions());
		Assert.Null(GltfCheck.Check(g.Json, g.Buffer, g.Images, false));
		Func<string, string, string> broken = (from, to) =>
		{
			Assert.Contains(from, g.Json);
			return GltfCheck.Check(g.Json.Replace(from, to), g.Buffer, g.Images, false);
		};
		Assert.NotNull(broken("\"version\":\"2.0\"", "\"version\":\"1.0\""));
		Assert.NotNull(broken("\"material\":0,", "\"material\":999,"));
		Assert.NotNull(broken("\"mesh\":0", "\"mesh\":99"));
		Assert.NotNull(broken("\"mode\":4", "\"mode\":4,\"indices\":999999"));
		Assert.NotNull(GltfCheck.Check(g.Json, g.Buffer.Take(g.Buffer.Length - 4).ToArray(), g.Images, false));
		byte[] bad = (byte[])g.Buffer.Clone();
		BitConverter.GetBytes(float.NaN).CopyTo(bad, 0);
		Assert.NotNull(GltfCheck.Check(g.Json, bad, g.Images, false));
		Assert.NotNull(GltfCheck.Check(g.Json, g.Buffer, new Dictionary<string, byte[]>(), false));
		Assert.NotNull(GltfCheck.Check("{not json", g.Buffer, g.Images, false));
		Assert.NotNull(GltfCheck.Check(g.Json.Replace(",\"uri\":\"scene.bin\"", ""), g.Buffer, g.Images, false));
		// a position that moves outside the stated min and max
		byte[] moved = (byte[])g.Buffer.Clone();
		BitConverter.GetBytes(12345.0f).CopyTo(moved, 0);
		Assert.NotNull(GltfCheck.Check(g.Json, moved, g.Images, false));
		GltfResult glb = GltfWriter.Build(s, new GltfOptions { Binary = true });
		byte[] cut = glb.Glb.Take(glb.Glb.Length - 8).ToArray();
		Assert.NotNull(GltfCheck.CheckGlb(cut, out _, out _));
		byte[] magic = (byte[])glb.Glb.Clone();
		magic[0] = 0;
		Assert.NotNull(GltfCheck.CheckGlb(magic, out _, out _));
	}

	[Fact]
	public void LargeMeshesUseWideIndicesAndStillPassTheCheck()
	{
		RenderScene s = new RenderScene();
		s.AddMaterial(new SceneMaterial());
		s.AddObject(Prims.HeightField("big", 0, 0, 1.0, 300, 300, (x, y) => Math.Sin(x * 0.1), 0));
		GltfResult g = GltfWriter.Build(s, new GltfOptions { IncludeSun = false, IncludeCamera = false });
		Assert.Null(GltfCheck.Check(g, false));
		Assert.Contains("\"componentType\":5125", g.Json);
		RenderScene small = new RenderScene();
		small.AddMaterial(new SceneMaterial());
		small.AddObject(Prims.Box("b", V3.Zero, new V3(1, 1, 1), 0));
		Assert.Contains("\"componentType\":5123", GltfWriter.Build(small, new GltfOptions()).Json);
	}

	[Fact]
	public void MaterialsCarryTheirPhysicalPropertiesIntoGltf()
	{
		RenderScene s = new RenderScene();
		s.AddMaterial(new SceneMaterial { Name = "glass", BaseColor = new Col(0.9, 1, 0.95), Roughness = 0.05, Transmission = 0.9, Ior = 1.45, Thin = true });
		s.AddMaterial(new SceneMaterial { Name = "cloth", BaseColor = new Col(0.4, 0.1, 0.1), Roughness = 0.9, Sheen = 0.5, SheenColor = new Col(1, 0.8, 0.8), SheenRoughness = 0.4 });
		s.AddMaterial(new SceneMaterial { Name = "lamp", BaseColor = Col.Black, Emission = new Col(40, 30, 10) });
		s.AddMaterial(new SceneMaterial { Name = "gold", BaseColor = new Col(1, 0.7, 0.2), Metallic = 1.0, Roughness = 0.3 });
		for (int i = 0; i < 4; i++)
		{
			s.AddObject(Prims.Box("b" + i, new V3(i * 2, 0, 0), new V3(i * 2 + 1, 1, 1), i));
		}
		GltfResult g = GltfWriter.Build(s, new GltfOptions());
		Assert.Null(GltfCheck.Check(g, false));
		using (JsonDocument d = JsonDocument.Parse(g.Json))
		{
			JsonElement[] mats = d.RootElement.GetProperty("materials").EnumerateArray().ToArray();
			JsonElement glass = mats[0].GetProperty("extensions");
			Assert.Equal(0.9, glass.GetProperty("KHR_materials_transmission").GetProperty("transmissionFactor").GetDouble(), 6);
			Assert.Equal(1.45, glass.GetProperty("KHR_materials_ior").GetProperty("ior").GetDouble(), 6);
			Assert.Equal(0.4, mats[1].GetProperty("extensions").GetProperty("KHR_materials_sheen").GetProperty("sheenRoughnessFactor").GetDouble(), 6);
			Assert.True(mats[2].TryGetProperty("emissiveFactor", out _));
			Assert.Equal(40.0, mats[2].GetProperty("extensions").GetProperty("KHR_materials_emissive_strength").GetProperty("emissiveStrength").GetDouble(), 3);
			Assert.Equal(1.0, mats[3].GetProperty("pbrMetallicRoughness").GetProperty("metallicFactor").GetDouble());
			Assert.Equal(0.3, mats[3].GetProperty("pbrMetallicRoughness").GetProperty("roughnessFactor").GetDouble(), 6);
		}
	}

	[Fact]
	public void TexturesBecomePngsWithAComposedMetallicRoughnessMap()
	{
		RenderScene s = SampleScene(false, false);
		ExportAssets a = ExportAssets.Build(s);
		Assert.All(a.Images, kv => Assert.True(kv.Value[0] == 0x89 && kv.Value[1] == 0x50));
		string mr = a.Images.Keys.First(k => k.EndsWith("_metallicroughness.png"));
		Assert.Contains(a.Images.Keys, k => k.EndsWith("_albedo.png"));
		Assert.Contains(a.Images.Keys, k => k.EndsWith("_normal.png"));
		Assert.Contains(a.Images.Keys, k => k.Contains("leaf-"));
		// the composed map: red 255, green = roughness texture, blue = metallic factor (0 for the grass)
		ExportMaterial grass = a.Materials.First(m => m.RoughnessFile != null && m.Material.Metallic == 0.0);
		Assert.NotNull(grass.RoughnessFile);
		Assert.True(a.Images.ContainsKey(grass.RoughnessFile));
	}

	[Fact]
	public void UsdaOfAScenePassesItsCheckAndAgreesWithTheGltf()
	{
		RenderScene s = SampleScene();
		UsdResult r = UsdWriter.Build(s, new UsdOptions(), true);
		Assert.Null(UsdCheck.Check(r.Usda, r.Images.Keys));
		Assert.StartsWith("#usda 1.0", r.Usda);
		Assert.Contains("upAxis = \"Z\"", r.Usda);
		Assert.Contains("metersPerUnit = 1", r.Usda);
		Assert.Contains("def DistantLight \"Sun\"", r.Usda);
		Assert.Contains("def Camera \"Camera\"", r.Usda);
		Assert.Contains("UsdPreviewSurface", r.Usda);
		Assert.Contains("GeomSubset", r.Usda);
		Assert.Contains("instanceable = true", r.Usda);
		GltfResult g = GltfWriter.Build(s, new GltfOptions());
		Assert.Equal(g.Triangles, r.Triangles);
		Assert.Equal(s.Instances.Count, System.Text.RegularExpressions.Regex.Matches(r.Usda, "instanceable = true").Count);
		Assert.True(r.Materials >= s.Materials.Count);
	}

	[Fact]
	public void TheUsdCheckerCatchesDamage()
	{
		RenderScene s = SampleScene(false, false);
		UsdResult r = UsdWriter.Build(s, new UsdOptions(), true);
		Assert.Null(UsdCheck.Check(r.Usda, r.Images.Keys));
		Assert.NotNull(UsdCheck.Check(r.Usda.Replace("#usda 1.0", "#usdx"), r.Images.Keys));
		Assert.NotNull(UsdCheck.Check(r.Usda + "}", r.Images.Keys));
		Assert.NotNull(UsdCheck.Check(r.Usda, new string[0]));
		Assert.NotNull(UsdCheck.Check(r.Usda.Replace("</World/Materials/m0_", "</World/Materials/zz_"), r.Images.Keys));
		string firstIdx = System.Text.RegularExpressions.Regex.Match(r.Usda, @"int\[\] faceVertexIndices = \[(\d+)").Value;
		Assert.NotNull(UsdCheck.Check(r.Usda.Replace(firstIdx, "int[] faceVertexIndices = [9999999"), r.Images.Keys));
		Assert.NotNull(UsdCheck.Check(r.Usda.Replace("def Xform \"World\"", "def Xform \"Wurld\""), r.Images.Keys));
	}

	[Fact]
	public void UsdzIsAStoredAlignedPackageWithTheSceneFirstAndDetectsCorruption()
	{
		RenderScene s = SampleScene();
		byte[] zip = UsdWriter.BuildPackage(s, new UsdOptions(), out UsdResult r);
		Assert.Null(UsdCheck.CheckPackage(zip));
		List<KeyValuePair<string, byte[]>> files = ZipStore.Read(zip, true);
		Assert.Equal("scene.usda", files[0].Key);
		Assert.Equal(1 + r.Images.Count, files.Count);
		Assert.Equal(Encoding.UTF8.GetBytes(r.Usda), files[0].Value);
		Assert.All(files.Skip(1), f => Assert.Equal(r.Images[f.Key], f.Value));
		Assert.Equal(0x04034B50u, BitConverter.ToUInt32(zip, 0));
		byte[] bad = (byte[])zip.Clone();
		bad[200] ^= 0x5A;
		Assert.NotNull(UsdCheck.CheckPackage(bad));
		Assert.NotNull(UsdCheck.CheckPackage(zip.Take(zip.Length - 10).ToArray()));
		// a package whose first file is not the scene is refused
		List<KeyValuePair<string, byte[]>> wrong = new List<KeyValuePair<string, byte[]>> { new KeyValuePair<string, byte[]>("a.png", new byte[] { 1, 2, 3 }), files[0] };
		Assert.NotNull(UsdCheck.CheckPackage(ZipStore.Write(wrong, true)));
		Assert.Throws<InvalidDataException>(() => ZipStore.Read(ZipStore.Write(wrong, false), true));
	}

	[Fact]
	public void ZipStoreMatchesTheKnownCrcAndRoundTripsFilesOfAnySize()
	{
		Assert.Equal(0xCBF43926u, ZipStore.Crc32(Encoding.ASCII.GetBytes("123456789")));
		List<KeyValuePair<string, byte[]>> files = new List<KeyValuePair<string, byte[]>>();
		Random rnd = new Random(5);
		foreach (int n in new[] { 0, 1, 63, 64, 65, 1000 })
		{
			byte[] b = new byte[n];
			rnd.NextBytes(b);
			files.Add(new KeyValuePair<string, byte[]>("f" + n + ".bin", b));
		}
		foreach (bool align in new[] { false, true })
		{
			List<KeyValuePair<string, byte[]>> back = ZipStore.Read(ZipStore.Write(files, align), align);
			Assert.Equal(files.Select(f => f.Key), back.Select(f => f.Key));
			for (int i = 0; i < files.Count; i++)
			{
				Assert.Equal(files[i].Value, back[i].Value);
			}
		}
	}

	[Fact]
	public void WritingToDiskGivesTheFilesTheyPromiseAndTheExtensionFollowsTheFormat()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-render-export-" + Guid.NewGuid().ToString("N"));
		try
		{
			RenderScene s = SampleScene();
			SceneExporter.Result g = SceneExporter.Export(s, "gltf", Path.Combine(dir, "a", "scene"), false, 0);
			Assert.True(g.Ok, string.Join(";", g.Messages));
			Assert.EndsWith(".gltf", g.Files[0]);
			Assert.Contains(g.Files, f => f.EndsWith("scene.bin"));
			Assert.Contains(g.Files, f => f.Contains("scene_textures"));
			Assert.All(g.Files, f => Assert.True(File.Exists(f)));
			SceneExporter.Result b = SceneExporter.Export(s, "glb", Path.Combine(dir, "b.gltf"), false, 0);
			Assert.True(b.Ok);
			Assert.EndsWith(".glb", b.Files[0]);
			Assert.Single(b.Files);
			SceneExporter.Result ua = SceneExporter.Export(s, "usda", Path.Combine(dir, "c"), false, 0);
			Assert.True(ua.Ok);
			Assert.EndsWith(".usda", ua.Files[0]);
			Assert.Null(UsdCheck.Check(File.ReadAllText(ua.Files[0]), Directory.GetFiles(Path.Combine(dir, "c_usd_textures"), "*.png").Select(f => "c_usd_textures/" + Path.GetFileName(f))));
			SceneExporter.Result uz = SceneExporter.Export(s, "usdz", Path.Combine(dir, "d"), false, 0);
			Assert.True(uz.Ok);
			Assert.Null(UsdCheck.CheckPackage(File.ReadAllBytes(uz.Files[0])));
			Assert.Contains(uz.Messages, m => m.Code == "I1090");
			Assert.Null(GltfCheck.CheckGlb(File.ReadAllBytes(b.Files[0]), out _, out _));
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
	public void ExportReportsUnknownFormatsEmptyScenesAndUnwritablePaths()
	{
		RenderScene s = SampleScene(false, false);
		Assert.Contains(SceneExporter.Export(s, "fbx", "x", false, 0).Messages, m => m.Code == "E1082");
		Assert.Contains(SceneExporter.Export(new RenderScene(), "glb", "x", false, 0).Messages, m => m.Code == "E1080");
		string file = Path.Combine(Path.GetTempPath(), "terra-render-blocker-" + Guid.NewGuid().ToString("N"));
		File.WriteAllText(file, "x");
		try
		{
			SceneExporter.Result r = SceneExporter.Export(s, "glb", Path.Combine(file, "sub", "a.glb"), false, 0);
			Assert.False(r.Ok);
			Assert.Contains(r.Messages, m => m.Code == "E1094");
		}
		finally
		{
			File.Delete(file);
		}
	}

	[Fact]
	public void LodExportWritesFewerTrianglesWhenAsked()
	{
		RenderScene s = SampleScene(false, false);
		for (int i = 0; i < 3; i++)
		{
			// far trees at a high level of detail: the simplified export reduces them
			new SceneBuilder(s, 16, false).AddTree(new Fl.TreeSpec { SpeciesId = "quercus-robur", Height = 12, Seed = (ulong)(10 + i), Lod = Fl.TreeLod.High, Date = new DateTime(2026, 7, 1), Latitude = 47 }, 400 + i * 30, 900, 0);
		}
		string dir = Path.Combine(Path.GetTempPath(), "terra-render-lod-" + Guid.NewGuid().ToString("N"));
		try
		{
			SceneExporter.Result full = SceneExporter.Export(s, "glb", Path.Combine(dir, "full.glb"), false, long.MaxValue);
			SceneExporter.Result lod = SceneExporter.Export(s, "glb", Path.Combine(dir, "lod.glb"), true, 1000);
			Assert.True(full.Ok && lod.Ok);
			Assert.True(lod.Triangles < full.Triangles);
			Assert.Contains(lod.Messages, m => m.Code == "W1085");
			Assert.True(new FileInfo(lod.Files[0]).Length < new FileInfo(full.Files[0]).Length);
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
	public void AnimationTracksAreWrittenAsKeyedCameraAndSunMotion()
	{
		RenderScene s = SampleScene(false, false);
		PlaceRequest place = new PlaceRequest { Latitude = 61.2, Longitude = 10.4, TimeZone = "Europe/Oslo", Local = new DateTime(2026, 6, 21, 12, 0, 0) };
		AnimationPlan turn = AnimationPlanner.Turntable(12, 24.0);
		GltfOptions go = new GltfOptions();
		AnimationPlanner.ToKeys(s, turn, place, go.CameraPath, go.SunPath);
		Assert.Equal(12, go.CameraPath.Count);
		Assert.Empty(go.SunPath);
		GltfResult g = GltfWriter.Build(s, go);
		Assert.Null(GltfCheck.Check(g, false));
		using (JsonDocument d = JsonDocument.Parse(g.Json))
		{
			JsonElement an = d.RootElement.GetProperty("animations")[0];
			Assert.Equal(2, an.GetProperty("channels").GetArrayLength());
			Assert.Equal(new[] { "translation", "rotation" }, an.GetProperty("channels").EnumerateArray().Select(c => c.GetProperty("target").GetProperty("path").GetString()).ToArray());
		}
		// the camera stays at the same distance on every key
		double dist0 = (go.CameraPath[0].Camera.Eye - go.CameraPath[0].Camera.Target).Length;
		Assert.All(go.CameraPath, k => Assert.Equal(dist0, (k.Camera.Eye - k.Camera.Target).Length, 6));
		AnimationPlan day = AnimationPlanner.Day(place, 10, 24.0, out _);
		GltfOptions gs = new GltfOptions();
		AnimationPlanner.ToKeys(s, day, place, gs.CameraPath, gs.SunPath);
		Assert.Equal(10, gs.SunPath.Count);
		Assert.Empty(gs.CameraPath);
		GltfResult gr = GltfWriter.Build(s, gs);
		Assert.Null(GltfCheck.Check(gr, false));
		// the sun climbs and falls: its height is highest in the middle of the day
		double[] zs = gs.SunPath.Select(k => k.Direction.Z).ToArray();
		int imax = Array.IndexOf(zs, zs.Max());
		Assert.InRange(imax, 3, 6);
		UsdOptions uo = new UsdOptions();
		uo.CameraPath.AddRange(go.CameraPath);
		uo.SunPath.AddRange(gs.SunPath);
		UsdResult ur = UsdWriter.Build(s, uo, true);
		Assert.Null(UsdCheck.Check(ur.Usda, ur.Images.Keys));
		Assert.Contains("xformOp:transform.timeSamples", ur.Usda);
		Assert.Contains("timeCodesPerSecond = 24", ur.Usda);
	}
}
