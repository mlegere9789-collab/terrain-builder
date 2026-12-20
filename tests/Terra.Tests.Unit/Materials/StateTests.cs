using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class StampAndHistoryTests
{
	[Fact]
	public void StampRoundTripsMaterialStyleAndPlan()
	{
		Mesh w = Mesh.Wall(0, 0, 9, 0, 0, 3);
		MaterialStyle st = new MaterialStyle { Scale = 1.5, RotationDeg = 30, Tint = "#2E5E9E", TintStrength = 0.4, RoughnessShift = -0.1, Relief = 2.0, Size = 512, Seed = 9, VaryPerObject = false };
		MaterialPlacement p = MaterialService.Prepare(w.P, w.T, new MaterialRequest { MaterialId = "brick-red", Style = st, ObjectKey = "k", UnitsPerMetre = 3.28084 });
		Dictionary<string, string> d = p.Stamp;
		Assert.All(d.Keys, k => Assert.StartsWith("Terra.Material.", k));
		PbrMaterial m;
		MaterialStyle s2;
		MappingPlan plan;
		Assert.True(MaterialStamp.TryRead(k => d.ContainsKey(k) ? d[k] : null, out m, out s2, out plan));
		Assert.Equal("brick-red", m.Id);
		Assert.Equal(1.5, s2.Scale);
		Assert.Equal("#2E5E9E", s2.Tint);
		Assert.Equal(512, s2.Size);
		Assert.False(s2.VaryPerObject);
		Assert.NotNull(plan);
		Assert.Equal(p.Plan.WidthUnits, plan.WidthUnits, 12);
		Assert.Equal(p.Plan.Origin.X, plan.Origin.X, 12);
		Assert.Equal(p.Plan.U.Y, plan.U.Y, 12);
		Assert.Equal(p.Plan.Kind, plan.Kind);
		Assert.Equal(p.Plan.Orientation, plan.Orientation);
		// every uv is the same through the stored plan
		double u1, v1, u2, v2;
		p.Plan.Uv(4, 0, 2, 0, -1, 0, out u1, out v1);
		plan.Uv(4, 0, 2, 0, -1, 0, out u2, out v2);
		Assert.Equal(u1, u2, 12);
		Assert.Equal(v1, v2, 12);
	}

	[Fact]
	public void DamagedOrForeignStampsAreRejectedSafely()
	{
		PbrMaterial m;
		MaterialStyle s;
		MappingPlan p;
		Assert.False(MaterialStamp.TryRead(k => null, out m, out s, out p));
		Assert.False(MaterialStamp.TryRead(k => k == MaterialStamp.KeyId ? "no-such-material" : null, out m, out s, out p));
		Dictionary<string, string> bad = new Dictionary<string, string>
		{
			{ MaterialStamp.KeyId, "brick-red" },
			{ MaterialStamp.KeyStyle, "{not json" },
			{ MaterialStamp.KeyPlan, "Planar;1,2;x;y;z;1;1;Wall" }
		};
		Assert.True(MaterialStamp.TryRead(k => bad.ContainsKey(k) ? bad[k] : null, out m, out s, out p));
		Assert.Equal("brick-red", m.Id);
		Assert.Equal(1.0, s.Scale);
		Assert.Null(p);
		bad[MaterialStamp.KeyPlan] = "Planar;0,0,0;1,0,0;0,0,1;0,-1,0;0;1;Wall";
		MaterialStamp.TryRead(k => bad.ContainsKey(k) ? bad[k] : null, out m, out s, out p);
		Assert.Null(p);
		bad[MaterialStamp.KeyStyle] = "{\"Scale\": 1e9, \"Size\": 7}";
		MaterialStamp.TryRead(k => bad.ContainsKey(k) ? bad[k] : null, out m, out s, out p);
		Assert.Equal(20.0, s.Scale);
		Assert.Equal(256, s.Size);
	}

	[Fact]
	public void PreviousMaterialRoundTripsAndRejectsGarbage()
	{
		PreviousMaterial p = new PreviousMaterial { HadTerraMaterial = true, TerraId = "roof-slate", TerraStyle = "{}", TerraPlan = "x", MaterialIndex = 4, MaterialSource = 1, HadMapping = true, Name = "Old paint" };
		PreviousMaterial q;
		Assert.True(PreviousMaterial.TryParse(p.Serialize(), out q));
		Assert.Equal("roof-slate", q.TerraId);
		Assert.Equal(4, q.MaterialIndex);
		Assert.Equal("Old paint", q.Name);
		Assert.True(q.HadMapping);
		Assert.False(PreviousMaterial.TryParse("", out q));
		Assert.False(PreviousMaterial.TryParse("{{{", out q));
		Assert.False(PreviousMaterial.TryParse(new string('x', 9000), out q));
		Assert.False(PreviousMaterial.TryParse(null, out q));
	}

	[Fact]
	public void HistoryUndoRedoAndCapacity()
	{
		MaterialHistory h = new MaterialHistory(3);
		Assert.False(h.CanUndo);
		Assert.Null(h.Undo());
		Assert.Null(h.Redo());
		Func<string, MaterialHistory.Entry> e = n => new MaterialHistory.Entry(n, new[] { new MaterialHistory.Change("k" + n, "b" + n, "a" + n) });
		h.Push(e("1"));
		h.Push(e("2"));
		h.Push(e("3"));
		h.Push(e("4"));
		Assert.Equal(3, h.UndoCount);
		Assert.Equal("4", h.Undo().Label);
		Assert.True(h.CanRedo);
		Assert.Equal("4", h.Redo().Label);
		Assert.Equal("4", h.Undo().Label);
		h.Push(e("5"));
		Assert.False(h.CanRedo, "a new change clears redo");
		Assert.Equal("5", h.Undo().Label);
		Assert.Equal("3", h.Undo().Label);
		Assert.Equal("2", h.Undo().Label);
		Assert.Null(h.Undo());
		h.Push(new MaterialHistory.Entry("empty", new MaterialHistory.Change[0]));
		Assert.False(h.CanUndo, "empty entries are ignored");
		h.Push(e("6"));
		h.Clear();
		Assert.False(h.CanUndo);
		Assert.Equal(1, new MaterialHistory(0).Capacity);
	}
}

public class PackTests
{
	[Fact]
	public void PngRoundTripsPixelsExactly()
	{
		BakedMaterial b = Data.Bake("brick-red");
		byte[] png = b.AlbedoPng();
		Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.Take(8).ToArray());
		var dec = PngDecoder.Decode(png);
		Assert.Equal(b.Size, dec.w);
		Assert.Equal(b.Size, dec.h);
		Assert.Equal(b.Albedo, dec.rgb);
		var nrm = PngDecoder.Decode(b.NormalPng());
		Assert.Equal(b.Normal, nrm.rgb);
		Assert.Contains("Terra.Material", System.Text.Encoding.Latin1.GetString(png));
		Assert.Contains("CC0", System.Text.Encoding.Latin1.GetString(png));
	}

	[Fact]
	public void GreyPngsAreSmallerThanColourAndDecode()
	{
		BakedMaterial b = Data.Bake("brick-red");
		byte[] grey = b.RoughnessPng();
		Assert.True(grey.Length < b.AlbedoPng().Length);
		Assert.Equal((byte)0, grey[25]);
		var dec = PngDecoder.Decode(grey);
		Assert.Equal(b.Size, dec.w);
		for (int i = 0; i < b.Size * b.Size; i += 211)
		{
			Assert.Equal(b.Roughness[i], dec.rgb[i * 3]);
		}
	}

	[Fact]
	public void PngEncoderValidatesInput()
	{
		Assert.Throws<ArgumentException>(() => Png.Encode(new byte[5], 2, 2, 3));
		Assert.Throws<ArgumentOutOfRangeException>(() => Png.Encode(new byte[4], 2, 2, 2));
		Assert.Throws<ArgumentOutOfRangeException>(() => Png.Encode(new byte[0], 0, 2, 1));
		byte[] rgba = Png.Encode(new byte[2 * 2 * 4], 2, 2, 4);
		Assert.Equal(6, rgba[25]);
	}

	[Fact]
	public void PackWritesImagesAndGltfDescription()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-pack-" + Guid.NewGuid().ToString("N"));
		try
		{
			BakedMaterial b = Data.Bake("glass-blue");
			IReadOnlyList<string> files = PbrPack.Write(b, dir);
			Assert.Equal(5, files.Count);
			Assert.All(files, f => Assert.True(File.Exists(f), f));
			Assert.Contains(files, f => f.EndsWith("glass-blue_albedo.png"));
			Assert.Contains(files, f => f.EndsWith("glass-blue_normal.png"));
			Assert.Contains(files, f => f.EndsWith("glass-blue_roughness.png"));
			Assert.Contains(files, f => f.EndsWith("glass-blue_height.png"));
			using (JsonDocument j = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "glass-blue.material.json"))))
			{
				JsonElement root = j.RootElement;
				Assert.Equal("glass-blue", root.GetProperty("name").GetString());
				Assert.Equal("BLEND", root.GetProperty("alphaMode").GetString());
				Assert.Equal(0.0, root.GetProperty("pbrMetallicRoughness").GetProperty("metallicFactor").GetDouble());
				Assert.Equal(1.52, root.GetProperty("extensions").GetProperty("KHR_materials_ior").GetProperty("ior").GetDouble());
				Assert.Equal(0.72, root.GetProperty("extensions").GetProperty("KHR_materials_transmission").GetProperty("transmissionFactor").GetDouble());
				Assert.Equal("glass-blue_albedo.png", root.GetProperty("pbrMetallicRoughness").GetProperty("baseColorTexture").GetProperty("uri").GetString());
				Assert.Equal(2.0, root.GetProperty("extras").GetProperty("tileWidthMetres").GetDouble());
			}
			BakedMaterial steel = Data.Bake("steel-brushed");
			string json = PbrPack.ToGltfMaterialJson(steel);
			using (JsonDocument j = JsonDocument.Parse(json))
			{
				Assert.Equal("OPAQUE", j.RootElement.GetProperty("alphaMode").GetString());
				Assert.Equal(1.0, j.RootElement.GetProperty("pbrMetallicRoughness").GetProperty("metallicFactor").GetDouble());
				Assert.False(j.RootElement.GetProperty("extensions").TryGetProperty("KHR_materials_transmission", out JsonElement ignored));
			}
			// overwriting is allowed and repeatable
			Assert.Equal(5, PbrPack.Write(b, dir).Count);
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
	public void SwatchesAreLitAndShowTransparency()
	{
		BakedMaterial brick = Data.Bake("brick-red");
		byte[] sw = SwatchRenderer.RenderRgb(brick, 128);
		Assert.Equal(128 * 128 * 3, sw.Length);
		Assert.True(sw.Max() > 150 && sw.Min() < 90);
		Assert.Equal(sw, SwatchRenderer.RenderRgb(brick, 128));
		byte[] glass = SwatchRenderer.RenderRgb(Data.Bake("glass-clear"), 64);
		// the checkerboard behind the glass shows through: two clearly different brightness levels
		Assert.True(glass.Max() - glass.Min() > 40);
		Assert.Equal(137, SwatchRenderer.RenderPng(brick, 64)[0]);
		Assert.Equal(16 * 16 * 3, SwatchRenderer.RenderRgb(brick, 1).Length);
	}
}
