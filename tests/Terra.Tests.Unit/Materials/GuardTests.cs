using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

/// <summary>Source-level guards for the files of the material module (the repository-wide guards are in the foundation tests).</summary>
public class GuardTests
{
	private static readonly string[] Own =
	{
		"src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs",
		"src/Terra.Rhino/Terra.RhinoBuild/RhinoMaterials.cs",
		"src/Terra.Rhino/Terra.RhinoBuild/RhinoUnits.cs",
		"src/Terra.UI/Terra.UI/MaterialDialog.cs"
	};

	private static IEnumerable<string> LibraryFiles()
	{
		return Directory.GetFiles(Path.Combine(Repo.Root, "src", "Terra.Materials", "Terra.Materials"), "*.cs");
	}

	[Fact]
	public void NoStatementIsSwallowedByALineComment()
	{
		foreach (string f in Own.Select(o => Path.Combine(Repo.Root, o)).Concat(LibraryFiles()))
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i];
				int c = IndexOfComment(line);
				if (c < 0)
				{
					continue;
				}
				string comment = line.Substring(c);
				Assert.False(Regex.IsMatch(comment, @";\s*\S+.*;|\{\s*\S+.*\}|\)\s*;\s*$"), f + ":" + (i + 1) + " a comment holds what looks like code: " + comment);
				if (c > 0 && line.Substring(0, c).Trim().Length > 0)
				{
					string code = line.Substring(0, c).TrimEnd();
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), f + ":" + (i + 1) + " code before a comment does not end cleanly: " + code);
				}
			}
		}
	}

	private static int IndexOfComment(string line)
	{
		bool inString = false;
		for (int i = 0; i < line.Length - 1; i++)
		{
			char ch = line[i];
			if (ch == '"' && (i == 0 || line[i - 1] != '\\'))
			{
				inString = !inString;
			}
			if (!inString && ch == '/' && line[i + 1] == '/')
			{
				return i;
			}
		}
		return -1;
	}

	[Fact]
	public void EveryGetObjectGetOptionAndGetStringOfferingEnterAcceptsNothing()
	{
		string src = Repo.Read("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs");
		Regex decl = new Regex(@"(?<var>\w+) = new Get(Object|Option|String)\(\);");
		MatchCollection ms = decl.Matches(src);
		Assert.True(ms.Count >= 8, "found " + ms.Count);
		foreach (Match m in ms)
		{
			string v = m.Groups["var"].Value;
			string after = src.Substring(m.Index, Math.Min(900, src.Length - m.Index));
			Assert.True(after.Contains(v + ".AcceptNothing(true)"), "AcceptNothing(true) missing for " + v + " near: " + after.Substring(0, 80));
		}
	}

	[Fact]
	public void PromptsAreCatalogKeysNotEnglishLiterals()
	{
		foreach (string f in Own.Where(o => o.Contains("Terrain") || o.Contains("Dialog")))
		{
			string src = Repo.Read(f);
			Assert.DoesNotMatch("SetCommandPrompt\\(\"", src);
			Assert.DoesNotMatch("WriteLine\\(\"[A-Za-z]", src);
			Assert.DoesNotMatch("Title = \"", src);
			Assert.DoesNotMatch("Text = \"[A-Za-z]", src);
			Assert.DoesNotMatch("ToolTip = \"", src);
			Assert.DoesNotMatch("BeginUndoRecord\\(\"", src);
		}
	}

	[Fact]
	public void OnlyRhinoUnitsConvertsUnits()
	{
		foreach (string f in Own.Where(o => !o.EndsWith("RhinoUnits.cs")))
		{
			Assert.DoesNotContain("UnitScale", Repo.Read(f));
			Assert.DoesNotContain("ModelUnitSystem", Repo.Read(f));
		}
		Assert.Contains("RhinoMath.UnitScale", Repo.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoUnits.cs"));
		Assert.Contains("RhinoUnits.UnitsPerMetre", Repo.Read("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs"));
	}

	[Fact]
	public void HeavyBakingRunsOnTheWorkerAndProgressIsNeverMadeOnIt()
	{
		string cmd = Repo.Read("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs");
		foreach (Match m in Regex.Matches(cmd, @"(RhinoMaterials\.Bake|SkyBaker\.Bake|TextureBaker\.Bake)\("))
		{
			int lineStart = cmd.LastIndexOf('\n', m.Index) + 1;
			string line = cmd.Substring(lineStart, cmd.IndexOf('\n', m.Index) - lineStart);
			Assert.Contains("NativeStage.Run(", line);
			Assert.Contains("ctx => ", line);
		}
		foreach (string f in Own)
		{
			string src = Repo.Read(f);
			Assert.DoesNotContain("new Progress<", src);
			Assert.DoesNotContain("ctx.Step(", src);
			Assert.DoesNotContain("Task.Run", src);
			Assert.DoesNotContain("ThreadPool", src);
		}
		// the library only uses the thread pool for pure array work
		foreach (string f in LibraryFiles())
		{
			string src = File.ReadAllText(f);
			Assert.DoesNotContain("Progress<", src);
			Assert.DoesNotContain("using Rhino", src);
			Assert.DoesNotContain("Eto.", src);
		}
	}

	[Fact]
	public void TheLibraryIsRhinoIndependentAndNetFrameworkSafe()
	{
		string csproj = Repo.Read("src/Terra.Materials/Terra.Materials.csproj");
		Assert.DoesNotContain("RhinoCommon", csproj);
		Assert.DoesNotContain("Eto", csproj);
		Assert.Contains("$(TerraLibTargets)", csproj);
		string[] banned = { "Math.Clamp(", "double.IsFinite(", "float.IsFinite(", "CreateTempSubdirectory", ".Contains('", ".StartsWith('", ".EndsWith('", "Enum.GetValues<", "Enum.Parse<", ".TryAdd(", "ZLibStream", "string.Create(", "Random.Shared", "HashCode.Combine", "stackalloc" };
		foreach (string f in LibraryFiles())
		{
			string src = File.ReadAllText(f);
			foreach (string b in banned)
			{
				Assert.False(src.Contains(b), Path.GetFileName(f) + " uses " + b + ", missing on .NET Framework");
			}
			Assert.DoesNotMatch(@"\[\^\d+\]", src);
			Assert.DoesNotMatch(@"\[\d*\.\.\d*\]", src);
			Assert.DoesNotMatch(@"\.Split\('[^']+',\s*[A-Za-z]", src);
			// numbers are always written and read with the invariant culture
			foreach (Match m in Regex.Matches(src, @"\.ToString\(""[^""]*""\)"))
			{
				Assert.Fail(Path.GetFileName(f) + " formats a number without a culture: " + m.Value);
			}
			Assert.DoesNotMatch(@"double\.Parse\((?![^)]*CultureInfo)", src);
			Assert.DoesNotMatch(@"int\.Parse\((?![^)]*CultureInfo)", src);
			Assert.DoesNotContain("DateTime.Now", src);
			Assert.DoesNotContain("new Random(", src);
		}
	}

	[Fact]
	public void RegexesAreCultureInvariant()
	{
		foreach (string f in LibraryFiles())
		{
			string src = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(src, @"Regex\.(IsMatch|Match|Matches|Replace)\([^;]*;"))
			{
				Assert.Contains("RegexOptions.CultureInvariant", m.Value);
			}
		}
	}

	[Fact]
	public void TheWindowScrollsResizesAndHasClose()
	{
		string src = Repo.Read("src/Terra.UI/Terra.UI/MaterialDialog.cs");
		Assert.Contains("Scrollable", src);
		Assert.Contains("Resizable = true", src);
		Assert.Contains("MinimumSize", src);
		Assert.Contains("DialogModel.WindowSize(", src);
		Assert.Contains("mat.dlg.close", src);
		Assert.Contains("mat.dlg.apply", src);
		Assert.Contains("mat.dlg.undo", src);
		Assert.Contains("mat.dlg.pick", src);
		Assert.Contains("Slider", src);
		Assert.Contains("DropDown", src);
		Assert.Contains("DefaultButton", src);
		Assert.Contains("ToolTip", src);
	}

	[Fact]
	public void TheCommandsAreRegisteredAndCompiledIn()
	{
		string src = Repo.Read("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs");
		Assert.Contains("class TerrainMaterial : TerraCommand", src);
		Assert.Contains("class TerrainSky : TerraCommand", src);
		Assert.Contains("\"TerrainMaterial\"", src);
		Assert.Contains("\"TerrainSky\"", src);
		string sln = Repo.Read("Terrain.sln");
		Assert.Contains("Terra.Materials", sln);
		foreach (string proj in new[] { "src/Terra.Rhino/Terra.Rhino.csproj", "src/Terra.Plugin/Terra.Plugin.csproj", "src/Terra.UI/Terra.UI.csproj" })
		{
			Assert.Contains("Terra.Materials.csproj", Repo.Read(proj));
		}
	}

	[Fact]
	public void NoCityOrCountryIsHardCodedInTheModule()
	{
		string[] banned = { "Lambert", "IGN", "France", "Paris", "RGF93", "EPSG:2154", "Lyon" };
		foreach (string f in Own.Concat(LibraryFiles().Select(x => x.Substring(Repo.Root.Length + 1))))
		{
			string src = Repo.Read(f);
			foreach (string b in banned)
			{
				Assert.False(src.Contains(b), f + " mentions " + b);
			}
		}
	}
}

public class DocumentationTests
{
	[Fact]
	public void BothManualsDocumentTheCommandsAndEveryMaterialAndSky()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.Contains("`TerrainMaterial`", md);
			Assert.Contains("`TerrainSky`", md);
			Assert.Contains("{#materials}", md);
			foreach (PbrMaterial m in MaterialLibrary.All)
			{
				Assert.Contains("`" + m.Id + "`", md);
				Assert.Contains(lang == "fr" ? m.NameFr : m.NameEn, md);
			}
			foreach (SkySpec s in SkyLibrary.All)
			{
				Assert.Contains("`" + s.Id + "`", md);
				Assert.Contains(lang == "fr" ? s.NameFr : s.NameEn, md);
			}
			foreach (string anchor in new[] { "materials-quick", "materials-window", "materials-uv", "materials-undo", "materials-sky", "materials-commands", "materials-examples", "materials-library", "materials-skies", "materials-limits" })
			{
				Assert.Contains("{#" + anchor + "}", md);
			}
		}
		Assert.Equal("materials", Manual.Topics["TerrainMaterial"]);
		Assert.Equal("materials", Manual.Topics["TerrainSky"]);
	}

	[Fact]
	public void ManualExamplesRotateOverCountries()
	{
		string md = Manual.Markdown("en");
		string[] places = { "Utrecht", "Valparaíso", "Nairobi", "Kyoto", "Bern", "Austin" };
		string section = md.Substring(md.IndexOf("{#materials}", StringComparison.Ordinal));
		section = section.Substring(0, section.IndexOf("\n## ", StringComparison.Ordinal));
		foreach (string p in places)
		{
			Assert.Contains(p, section);
		}
		Assert.DoesNotContain("Lyon", section);
		Assert.DoesNotContain("Lambert", section);
	}

	[Fact]
	public void ManualHeadingsAreTheSameInBothLanguages()
	{
		Func<string, string[]> anchors = lang => Regex.Matches(Manual.Markdown(lang), @"\{#(materials[a-z-]*)\}", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
		Assert.Equal(anchors("en"), anchors("fr"));
	}

	[Fact]
	public void ProvenanceRecordsTheGeneratedAssets()
	{
		string doc = Repo.Read("docs/PROVENANCE.md");
		Assert.Contains("Terra.Materials", doc);
		Assert.Contains("CC0", doc);
		Assert.Contains("Preetham", doc);
		Assert.Contains("SHA-256", doc);
		// the SHA-256 column lists the pixel fingerprint of every material in the library
		Assert.True(doc.Split('\n').Count(l => l.StartsWith("| `")) >= MaterialLibrary.All.Count);
	}

	[Fact]
	public void VerificationStepsForRhinoExist()
	{
		string doc = Repo.Read("docs/RHINO_VERIFICATION.md");
		int start = doc.IndexOf("## Materials and sky", StringComparison.Ordinal);
		Assert.True(start >= 0);
		string section = doc.Substring(start);
		Match nextHeading = Regex.Match(section.Substring(5), @"\n#{1,2} ", RegexOptions.CultureInvariant);
		if (nextHeading.Success)
		{
			section = section.Substring(0, nextHeading.Index + 5);
		}
		MatchCollection steps = Regex.Matches(section, @"^### MA-(\d+)\. ", RegexOptions.Multiline | RegexOptions.CultureInvariant);
		Assert.True(steps.Count >= 12, "steps " + steps.Count);
		for (int i = 0; i < steps.Count; i++)
		{
			Assert.Equal(i + 1, int.Parse(steps[i].Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
		}
		foreach (string must in new[] { "TerrainMaterial", "TerrainSky", "Undo", "embedded", "north", "send back", "units" })
		{
			Assert.Contains(must, section, StringComparison.OrdinalIgnoreCase);
		}
	}
}

public class TraceabilityTests
{
	[Fact]
	public void EveryFeatureRowNamesRealTests()
	{
		using (JsonDocument j = JsonDocument.Parse(Repo.Read("docs/traceability_expansion.json")))
		{
			JsonElement rows = j.RootElement.GetProperty("rows");
			System.Reflection.Assembly asm = typeof(TraceabilityTests).Assembly;
			int mine = 0;
			HashSet<string> ids = new HashSet<string>();
			foreach (JsonElement row in rows.EnumerateArray())
			{
				string id = row.GetProperty("id").GetString();
				Assert.True(ids.Add(id), "duplicate id " + id);
				if (!id.StartsWith("FMAT-", StringComparison.Ordinal))
				{
					continue;
				}
				mine++;
				Assert.Equal("M-MATERIALS", row.GetProperty("module").GetString());
				Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("feature").GetString()));
				JsonElement tests = row.GetProperty("tests");
				Assert.True(tests.GetArrayLength() >= 1, id);
				foreach (JsonElement t in tests.EnumerateArray())
				{
					string name = t.GetString();
					int dot = name.LastIndexOf('.');
					Type type = asm.GetType(name.Substring(0, dot));
					Assert.True(type != null, id + ": no test class " + name.Substring(0, dot));
					Assert.True(type.GetMethod(name.Substring(dot + 1)) != null, id + ": no test " + name);
				}
			}
			Assert.True(mine >= 30, "rows " + mine);
		}
	}

	[Fact]
	public void EveryPublicTestMethodOfTheModuleIsReferencedOrIsAHelper()
	{
		// every test class of the module is named by at least one traceability row
		using (JsonDocument j = JsonDocument.Parse(Repo.Read("docs/traceability_expansion.json")))
		{
			string all = j.RootElement.GetRawText();
			foreach (Type t in typeof(TraceabilityTests).Assembly.GetTypes().Where(t => t.Namespace == "Terra.Tests.Materials" && t.IsPublic && t.GetMethods().Any(m => m.GetCustomAttributes(typeof(FactAttribute), false).Length + m.GetCustomAttributes(typeof(TheoryAttribute), false).Length > 0)))
			{
				Assert.True(all.Contains("Terra.Tests.Materials." + t.Name + "."), t.Name + " is not named by any traceability row");
			}
		}
	}
}
