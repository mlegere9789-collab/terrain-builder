using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Render;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>The documents of the module exist and say what the code does: manual chapter in both languages, every command documented, Rhino verification steps, message codes, provenance and notices, the module document, and the traceability file names real tests. Each check reads only the Render part of a shared document.</summary>
[Xunit.Collection("Localization")]
public class RenderDocsTests
{
	private static string Root()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d ?? throw new InvalidOperationException("repository root not found");
	}

	private static readonly string[] Commands = { "TerrainRenderImage", "TerrainRenderAnimation", "TerrainExportScene", "TerrainLook", "TerrainLodView" };

	/// <summary>The chapter {#render} of the combined manual.</summary>
	private static string Chapter(string lang)
	{
		string md = Manual.Markdown(lang);
		int start = md.IndexOf("{#render}", StringComparison.Ordinal);
		Assert.True(start >= 0, "chapter missing in " + lang);
		int end = md.IndexOf("\n## ", start, StringComparison.Ordinal);
		return end < 0 ? md.Substring(start) : md.Substring(start, end - start);
	}

	[Fact]
	public void ManualHasTheRenderChapterInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			string html = Manual.BuildHtml(lang, "1.0.1");
			Assert.Contains("id=\"render\"", html);
			var heads = Manual.Headings(md);
			Assert.Equal(heads.Select(h => h.Slug).Count(), heads.Select(h => h.Slug).Distinct().Count());
			string chapter = Chapter(lang);
			Assert.True(chapter.Length > 7000, "chapter length " + chapter.Length);
			foreach (string c in Commands)
			{
				Assert.Contains(c, chapter);
			}
			foreach (string place in new[] { "Utrecht", "Valparaiso", "Nairobi", "Kyoto", "Bern", "Austin" })
			{
				Assert.Contains(lang == "fr" && place == "Bern" ? "Berne" : place, chapter);
			}
			foreach (string word in lang == "en" ? new[] { "Draft", "Good", "Best", "Esc", "GLB", "USDZ", "snow", "terra render", "cannot do" } : new[] { "Brouillon", "Bon", "Excellent", "Échap", "GLB", "USDZ", "neige", "terra render", "ne sait pas faire" })
			{
				Assert.Contains(word, chapter);
			}
			Assert.DoesNotContain("TODO", chapter);
		}
	}

	[Fact]
	public void EveryCommandIsInTheCommandTableInBothLanguagesAndMappedToTheChapter()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			foreach (string c in Commands)
			{
				Assert.Matches("(?m)^\\| `" + c + "` \\| .{10,}\\|$", md);
				Assert.Equal("render", Manual.Topics[c]);
			}
		}
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/RenderCommandBase.cs"));
		foreach (string c in Commands)
		{
			Assert.Contains("\"" + c + "\"", text);
		}
		// the settings catalogue names every command option the chapter talks about
		foreach (string setting in new[] { "Render.Quality", "Render.Snow", "Render.ExportFormat", "Render.AnimationKind", "Render.LookMode" })
		{
			Assert.NotNull(SettingsCatalog.Find(setting));
		}
	}

	[Fact]
	public void RhinoVerificationStepsNameEveryCommandAndCoverTheFeatures()
	{
		string doc = File.ReadAllText(Path.Combine(Root(), "docs/RHINO_VERIFICATION.md"));
		int at = doc.IndexOf("## Pictures and scenes", StringComparison.Ordinal);
		Assert.True(at >= 0);
		string section = doc.Substring(at);
		int next = section.IndexOf("\n## ", 5, StringComparison.Ordinal);
		if (next > 0)
		{
			section = section.Substring(0, next);
		}
		foreach (string c in Commands)
		{
			Assert.Contains(c, section);
		}
		int steps = Regex.Matches(section, "(?m)^### RN-\\d+\\.").Count;
		Assert.True(steps >= 24, "steps: " + steps);
		foreach (string word in new[] { "Esc", "French", "small-screen test", "Undo", "Send back", "Valparaiso", "Oslo", "Nairobi", "millimetres", "GLB", "USDZ", "Blender", "Quick Look", "Raytraced", "TerrainLodView", "turntable", "A year", "A day", "never run", "W1085", "E1099" })
		{
			Assert.Contains(word, section);
		}
		Assert.True(Regex.Matches(section, "\\*Send back:\\*").Count >= 15);
	}

	[Fact]
	public void MessageCodesAndProvenanceAreRecorded()
	{
		string all = File.ReadAllText(Path.Combine(Root(), "docs/MESSAGE_CODES.md"));
		int at = all.IndexOf("## 1080-1099", StringComparison.Ordinal);
		Assert.True(at >= 0);
		string codes = all.Substring(at);
		foreach ((string code, Severity sev, string text, string fix) t in RenderMessages.Templates)
		{
			Assert.Contains("| " + t.code + " |", codes);
		}
		string prov = File.ReadAllText(Path.Combine(Root(), "docs/PROVENANCE.md"));
		string notices = File.ReadAllText(Path.Combine(Root(), "docs/THIRD-PARTY-NOTICES.md"));
		string data = File.ReadAllText(Path.Combine(Root(), "src/Terra.Render/Terra.Render/Terra.Render.hosek_rgb.txt"));
		Match m = Regex.Match(data, "source header sha256 ([0-9a-f]{64})");
		Assert.True(m.Success);
		Assert.Contains(m.Groups[1].Value, prov);
		Assert.Contains("https://", prov);
		Assert.Contains("3-clause BSD", prov);
		Assert.Contains("hosek_rgb.txt", prov);
		Assert.Contains("Hosek", notices);
		Assert.Contains("BSD-3-Clause", notices);
		Assert.Contains("Redistribution and use in source and binary forms", notices);
		Assert.Contains("THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS", notices);
		Assert.True(new FileInfo(Path.Combine(Root(), "src/Terra.Render/Terra.Render/Terra.Render.hosek_rgb.txt")).Length < 100000, "the sky data stays small");
		string notes = File.ReadAllText(Path.Combine(Root(), "src/Terra.Core/Terra.RELEASE_NOTES.md"));
		Assert.Contains("TerrainRenderImage", notes);
		// the data file holds exactly the tables the library expects
		Assert.Equal(6, data.Split('\n').Count(l => l.StartsWith("cfg ") || l.StartsWith("rad ")));
	}

	[Fact]
	public void TheModuleDocumentSaysWhatTheCodeDoesAndWhatItCannotDo()
	{
		string doc = File.ReadAllText(Path.Combine(Root(), "docs/RENDER.md"));
		foreach (string w in new[] { "Hosek-Wilkie", "path", "BVH".Length > 0 ? "bounding volume hierarchy" : "", "GGX", "Fresnel", "glTF", "USDZ", "APNG", "Limits (honest)", "Level of detail", "Seasons and snow", "white furnace", "Haurwitz", "Meinel", "TerrainRenderImage", "terra render" })
		{
			Assert.Contains(w, doc);
		}
		foreach (string cls in new[] { "RenderPipeline", "SceneBuilder", "SkyModel", "RtScene", "PathTracer", "GltfWriter", "UsdWriter", "LodPlanner", "AnimationRunner", "SnowClimate", "RenderCommandLine", "RhinoRenderScene" })
		{
			Assert.Contains(cls, doc);
		}
		// every public type the document names exists
		Assembly lib = typeof(SceneBuilder).Assembly;
		foreach (string cls in new[] { "RenderPipeline", "SceneBuilder", "SkyModel", "RtScene", "PathTracer", "GltfWriter", "UsdWriter", "LodPlanner", "AnimationRunner", "SnowClimate", "RenderCommandLine", "SeasonLook", "MeshSimplifier", "Denoiser", "ZipStore", "UsdCheck", "GltfCheck", "LookPlan", "SunPlacing", "MaterialBank" })
		{
			Assert.NotNull(lib.GetType("Terra.Render." + cls));
		}
	}

	[Fact]
	public void TraceabilityRowsNameRealTestsAndCoverEveryTest()
	{
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "docs/traceability_expansion.json")));
		var all = new HashSet<string>();
		foreach (Type t in typeof(RenderDocsTests).Assembly.GetTypes().Where(t => t.Namespace == "Terra.Tests.RenderTests"))
		{
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
			{
				if (m.GetCustomAttributes().Any(a => a is FactAttribute))
				{
					all.Add(t.FullName + "." + m.Name);
				}
			}
		}
		Assert.True(all.Count >= 120, "tests: " + all.Count);
		var named = new HashSet<string>();
		var ids = new HashSet<string>();
		foreach (JsonElement row in doc.RootElement.GetProperty("rows").EnumerateArray())
		{
			string id = row.GetProperty("id").GetString();
			if (!id.StartsWith("FM6-", StringComparison.Ordinal))
			{
				continue;
			}
			Assert.Matches("^FM6-\\d\\d$", id);
			Assert.True(ids.Add(id), "duplicate id " + id);
			Assert.Equal("M6 Render", row.GetProperty("module").GetString());
			Assert.True(row.GetProperty("feature").GetString().Length > 30);
			JsonElement tests = row.GetProperty("tests");
			Assert.True(tests.GetArrayLength() >= 1, id);
			foreach (JsonElement t in tests.EnumerateArray())
			{
				string name = t.GetString();
				Assert.True(all.Contains(name), id + " names a test that does not exist: " + name);
				named.Add(name);
			}
		}
		Assert.True(ids.Count >= 25);
		var untraced = all.Where(n => !named.Contains(n)).ToList();
		Assert.True(untraced.Count == 0, "tests not traced to a feature: " + string.Join(", ", untraced));
		// no other module's row id range is used by this module
		Assert.DoesNotContain(doc.RootElement.GetProperty("rows").EnumerateArray(), r => r.GetProperty("id").GetString().StartsWith("FM6-", StringComparison.Ordinal) && r.GetProperty("module").GetString() != "M6 Render");
	}
}
