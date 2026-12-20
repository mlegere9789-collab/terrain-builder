using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-7: the provenance file of an export is sent to colleagues, to a printer, to a client. It named the folders of the person's own computer (the path of every source file, twice: in the list of sources and in the copy of the job).
/// It now records the file name and its hash, in a neutral relative form; the files written next to it hold no absolute path either.
/// </summary>
[Collection("WorkingFolder")]
public sealed class ProvenancePathTests
{
	private static bool IsRooted(string s) => s.StartsWith("/", System.StringComparison.Ordinal) || s.StartsWith("\\\\", System.StringComparison.Ordinal) || (s.Length > 2 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/'));

	private static void CollectStrings(JsonElement e, System.Collections.Generic.List<string> into)
	{
		switch (e.ValueKind)
		{
		case JsonValueKind.String: into.Add(e.GetString()); break;
		case JsonValueKind.Array: foreach (JsonElement x in e.EnumerateArray()) { CollectStrings(x, into); } break;
		case JsonValueKind.Object: foreach (JsonProperty p in e.EnumerateObject()) { CollectStrings(p.Value, into); } break;
		}
	}

	[Fact]
	public void TheProvenanceOfAnExportNamesNoFolderOfTheComputer()
	{
		string dir = KTestKit.NewFolder("prov");
		try
		{
			string sub = Path.Combine(dir, "données", "client A");
			Directory.CreateDirectory(sub);
			KTestKit.WriteTile(sub, "tile.asc", 420000.0, 7210000.0);
			// the job names its source by the full path, as a job made in the wizard does
			string absolute = System.Text.Json.JsonSerializer.Serialize(Path.Combine(sub, "tile.asc")).Trim('"');
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText(absolute, "EPSG:32735", 420000.0, 7210000.0));
			var r = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "obj", "--out", "out");
			Assert.True(r.Code == 0, r.Out + r.Err);
			string prov = Path.Combine(dir, "out", "Terrain.obj.provenance.json");
			string text = File.ReadAllText(prov);
			string full = Path.GetFullPath(dir);
			Assert.DoesNotContain(full, text);
			Assert.DoesNotContain(full.Replace("\\", "\\\\"), text);
			Assert.DoesNotContain(Path.GetFileName(dir), text);
			using JsonDocument doc = JsonDocument.Parse(text);
			var strings = new System.Collections.Generic.List<string>();
			CollectStrings(doc.RootElement, strings);
			Assert.DoesNotContain(strings, IsRooted);
			// the source is still identified: its name (relative form) and its hash
			JsonElement src = doc.RootElement.GetProperty("sources")[0];
			Assert.Equal("tile.asc", src.GetProperty("path").GetString());
			Assert.Matches("^[0-9a-f]{64}$", src.GetProperty("sha256").GetString());
			Assert.Equal("tile.asc", doc.RootElement.GetProperty("job").GetProperty("Sources")[0].GetProperty("Path").GetString());
			// no file written next to it holds the folder either
			foreach (string f in Directory.GetFiles(Path.Combine(dir, "out")).Where(f => !f.EndsWith(".pdf") && !f.EndsWith(".obj")))
			{
				Assert.DoesNotContain(full, File.ReadAllText(f));
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TwoSourcesWithTheSameNameStayDistinguishableWithoutTheirFolders()
	{
		string dir = KTestKit.NewFolder("prov2");
		try
		{
			foreach (string d in new[] { "north", "south" }) { Directory.CreateDirectory(Path.Combine(dir, d)); }
			KTestKit.WriteTile(Path.Combine(dir, "north"), "dem.asc", 420000.0, 7210000.0);
			KTestKit.WriteTile(Path.Combine(dir, "south"), "dem.asc", 420000.0, 7210000.0 - 120.0);
			string north = System.Text.Json.JsonSerializer.Serialize(Path.Combine(dir, "north", "dem.asc"));
			string south = System.Text.Json.JsonSerializer.Serialize(Path.Combine(dir, "south", "dem.asc"));
			string job = "{\"Sources\":[{\"Path\":" + north + "},{\"Path\":" + south + "}],\"Place\":{\"Crs\":\"EPSG:32735\"},\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":420010,\"YMin\":7209890,\"XMax\":420100,\"YMax\":7210100},\"AcknowledgeAllWarnings\":true}";
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), job);
			var r = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "obj", "--out", "out");
			Assert.True(r.Code == 0, r.Out + r.Err);
			using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "out", "Terrain.obj.provenance.json")));
			var names = doc.RootElement.GetProperty("sources").EnumerateArray().Select(s => s.GetProperty("path").GetString()).ToList();
			Assert.Equal(2, names.Distinct().Count());
			Assert.All(names, n => Assert.False(IsRooted(n)));
			Assert.Equal(new[] { "north/dem.asc", "south/dem.asc" }, names.OrderBy(n => n, System.StringComparer.Ordinal).ToArray());
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheProvenanceOfAnExportMadeInsideRhinoIsPortableToo()
	{
		Terra.Core.Job job = new Terra.Core.Job();
		string abs = Path.Combine(Path.GetTempPath(), "mes données", "t.tif");
		job.Sources.Add(new Terra.Core.JobSource { Path = abs, Sha256 = new string('a', 64) });
		string json = Terra.Pipeline.RhinoExportReport.ProvenanceJson(job, new Terra.Core.ModelTransform(), new Terra.Pipeline.RhinoExportPart[0], "3dm", "Rhino", false, "PASS", "");
		Assert.DoesNotContain(Path.GetFullPath(Path.GetTempPath()).TrimEnd('/', '\\'), json);
		Assert.Contains("\"path\": \"t.tif\"", json);
		Assert.Contains(new string('a', 64), json);
	}
}
