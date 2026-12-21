using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Terra.Render;
using Terra.Tests.FixG;
using Terra.Tests.RenderTests;
using Terra.Tests.FixL;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M3: a second glTF export into the same folder rewrote scene.bin (and the textures) and silently broke the first .gltf.</summary>
[Collection("WorkingFolder")]
public class FixRExportTests
{
	private static string Hash(string path)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
		}
	}

	private static void CheckGltfIsSelfConsistent(string gltf)
	{
		using (JsonDocument d = JsonDocument.Parse(File.ReadAllText(gltf)))
		{
			JsonElement buf = d.RootElement.GetProperty("buffers")[0];
			string uri = Uri.UnescapeDataString(buf.GetProperty("uri").GetString());
			string bin = Path.Combine(Path.GetDirectoryName(gltf), uri.Replace('/', Path.DirectorySeparatorChar));
			Assert.True(File.Exists(bin), gltf + " points at a missing " + uri);
			Assert.Equal(buf.GetProperty("byteLength").GetInt64(), new FileInfo(bin).Length);
			if (d.RootElement.TryGetProperty("images", out JsonElement images))
			{
				foreach (JsonElement img in images.EnumerateArray())
				{
					string p = Path.Combine(Path.GetDirectoryName(gltf), Uri.UnescapeDataString(img.GetProperty("uri").GetString()).Replace('/', Path.DirectorySeparatorChar));
					Assert.True(File.Exists(p), gltf + " points at a missing image " + p);
				}
			}
		}
	}

	[Fact]
	public void TwoGltfExportsIntoOneFolderNeverShareOrOverwriteEachOthersData()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixr-export-" + Guid.NewGuid().ToString("N"));
		try
		{
			RenderScene a = RenderExportTests.SampleScene(true, true);
			RenderScene b = RenderExportTests.SampleScene(false, false);
			SceneExporter.Result ra = SceneExporter.Export(a, "gltf", Path.Combine(dir, "first.gltf"), false, 0);
			Assert.True(ra.Ok, string.Join(";", ra.Messages));
			Dictionary<string, string> before = ra.Files.ToDictionary(f => f, Hash);
			SceneExporter.Result rb = SceneExporter.Export(b, "gltf", Path.Combine(dir, "second.gltf"), false, 0);
			Assert.True(rb.Ok, string.Join(";", rb.Messages));
			foreach (KeyValuePair<string, string> kv in before)
			{
				Assert.True(File.Exists(kv.Key), kv.Key + " is gone");
				Assert.Equal(kv.Value, Hash(kv.Key));
			}
			Assert.Empty(ra.Files.Intersect(rb.Files));
			Assert.Contains(ra.Files, f => Path.GetFileName(f) == "first.bin");
			Assert.Contains(rb.Files, f => Path.GetFileName(f) == "second.bin");
			Assert.False(File.Exists(Path.Combine(dir, "scene.bin")));
			CheckGltfIsSelfConsistent(Path.Combine(dir, "first.gltf"));
			CheckGltfIsSelfConsistent(Path.Combine(dir, "second.gltf"));
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void UsdaExportsAndGltfExportsOfTheSameNameDoNotShareTextureFolders()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixr-export-" + Guid.NewGuid().ToString("N"));
		try
		{
			RenderScene a = RenderExportTests.SampleScene(true, true);
			RenderScene b = RenderExportTests.SampleScene(false, false);
			SceneExporter.Result g = SceneExporter.Export(a, "gltf", Path.Combine(dir, "site.gltf"), false, 0);
			SceneExporter.Result u = SceneExporter.Export(b, "usda", Path.Combine(dir, "site.usda"), false, 0);
			SceneExporter.Result u2 = SceneExporter.Export(a, "usda", Path.Combine(dir, "other.usda"), false, 0);
			Assert.True(g.Ok && u.Ok && u2.Ok);
			Assert.Empty(g.Files.Intersect(u.Files));
			Assert.Empty(u.Files.Intersect(u2.Files));
			string usda = File.ReadAllText(Path.Combine(dir, "site.usda"));
			foreach (string f in u.Files.Where(f => f.EndsWith(".png", StringComparison.Ordinal)))
			{
				Assert.Contains(Path.GetFileName(f), usda);
			}
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void TheCommandLineExportKeepsAnEarlierGltfValidWhenAnotherPlaceIsExportedToTheSameFolder()
	{
		string dir = FixLKit.NewFolder("fixr-m3");
		try
		{
			var one = FixLKit.Run(dir, "render", "export", "--out", "a.gltf", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Equal(0, one.Code);
			string before = Hash(Path.Combine(dir, "a.gltf")) + Hash(Path.Combine(dir, "a.bin"));
			var two = FixLKit.Run(dir, "render", "export", "--out", "b.gltf", "--lat", "-33.05", "--lon", "-71.62", "--quality", "draft");
			Assert.Equal(0, two.Code);
			Assert.Equal(before, Hash(Path.Combine(dir, "a.gltf")) + Hash(Path.Combine(dir, "a.bin")));
			CheckGltfIsSelfConsistent(Path.Combine(dir, "a.gltf"));
			CheckGltfIsSelfConsistent(Path.Combine(dir, "b.gltf"));
			Assert.NotEqual(Hash(Path.Combine(dir, "a.bin")), Hash(Path.Combine(dir, "b.bin")));
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void AFileNameWithSpacesAndAccentsGivesAnEscapedBufferUri()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixr-export-" + Guid.NewGuid().ToString("N"));
		try
		{
			SceneExporter.Result r = SceneExporter.Export(RenderExportTests.SampleScene(false, false), "gltf", Path.Combine(dir, "Valparaíso site 1.gltf"), false, 0);
			Assert.True(r.Ok);
			string json = File.ReadAllText(r.Files[0]);
			Assert.DoesNotContain("\"uri\":\"Valparaíso site 1.bin\"", json);
			Assert.Contains("Valpara%C3%ADso%20site%201.bin", json);
			CheckGltfIsSelfConsistent(r.Files[0]);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}
}
