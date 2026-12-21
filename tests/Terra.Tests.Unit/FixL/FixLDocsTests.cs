using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Render;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixL;

/// <summary>Fix round L, findings S3 (the Rhino verification guide in French, TerrainManual), 5 (the extension of --out decides the scene format) and 6 (the recovered 1.0.0 feature status says it is not the status of this tree).</summary>
[Collection("WorkingFolder")]
public sealed class FixLDocsTests
{
	private static string Read(string rel) => File.ReadAllText(IntentEval.Source(rel), Encoding.UTF8).Replace('\u00a0', ' ');   // the French guides use no-break spaces before : ; ? ! (fix round V); these tests look for the words, not for the kind of space

	private static SortedSet<string> RegisteredCommands()
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal) { "TerrainMaterial", "TerrainSky" };
		foreach (string dir in new[] { "src/Terra.Plugin/Terra.Plugin", "src/Terra.Rhino" })
		{
			foreach (string f in Directory.GetFiles(IntentEval.Source(dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)))
			{
				foreach (Match m in Regex.Matches(File.ReadAllText(f), "EnglishName\\s*=>\\s*\"([A-Za-z]+)\""))
				{
					set.Add(m.Groups[1].Value);
				}
			}
		}
		return set;
	}

	// ---- finding 5 -----------------------------------------------------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData("scene.glb", "glb")]
	[InlineData("scene.GLB", "glb")]
	[InlineData("out/scene.gltf", "gltf")]
	[InlineData("a.usdz", "usdz")]
	[InlineData("a.usda", "usda")]
	[InlineData("noextension", "gltf")]
	[InlineData("odd.xyz", "gltf")]
	public void TheExtensionOfTheFileNameDecidesTheSceneFormatWhenNoFormatIsGiven(string path, string expected)
	{
		string format = SceneExporter.ChooseFormat("", path, out bool fromExtension);
		Assert.Equal(expected, format);
		Assert.Equal(SceneExporter.FormatOfPath(path) != null, fromExtension);
		// an explicit --format always wins
		Assert.Equal("usdz", SceneExporter.ChooseFormat("USDZ", path, out bool explicitFlag));
		Assert.False(explicitFlag);
		Assert.Null(SceneExporter.FormatOfPath(null));
	}

	[Fact]
	public void RenderExportWritesWhatTheExtensionAsksForAndSaysSo()
	{
		string dir = FixLKit.NewFolder("rex");
		try
		{
			var glb = FixLKit.Run(dir, "render", "export", "--out", "scene.glb", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Equal(0, glb.Code);
			Assert.True(File.Exists(Path.Combine(dir, "scene.glb")), glb.Out + glb.Err);
			Assert.False(File.Exists(Path.Combine(dir, "scene.gltf")));
			Assert.False(File.Exists(Path.Combine(dir, "scene.bin")));
			Assert.Contains("scene.glb", glb.Out);
			Assert.Contains("glb", glb.Out);
			Assert.Equal((byte)'g', File.ReadAllBytes(Path.Combine(dir, "scene.glb"))[0]);
			var gltf = FixLKit.Run(dir, "render", "export", "--out", "b.gltf", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Equal(0, gltf.Code);
			Assert.True(File.Exists(Path.Combine(dir, "b.gltf")));
			var none = FixLKit.Run(dir, "render", "export", "--out", "c", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Equal(0, none.Code);
			Assert.True(File.Exists(Path.Combine(dir, "c.gltf")));
			Assert.DoesNotContain("file name ends in", none.Out);
			var forced = FixLKit.Run(dir, "render", "export", "--out", "d.gltf", "--format", "glb", "--lat", "47.37", "--lon", "8.54", "--quality", "draft");
			Assert.Equal(0, forced.Code);
			Assert.True(File.Exists(Path.Combine(dir, "d.glb")));
			var fr = FixLKit.Run(dir, "render", "export", "--out", "e.usdz", "--lat", "47.37", "--lon", "8.54", "--quality", "draft", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.True(File.Exists(Path.Combine(dir, "e.usdz")));
			Assert.Contains("Le nom du fichier se termine par .usdz", fr.Out);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	// ---- finding 6 -----------------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheRecoveredFeatureStatusSaysAtTheTopThatItIsNotTheStatusOfThisTree()
	{
		string md = Read("docs/recovered_1.0.0/FEATURE_STATUS.md");
		string head = md.Substring(0, Math.Min(md.Length, 1800));
		Assert.StartsWith("> **READ THIS FIRST.", md);
		Assert.Contains("recovered document of version 1.0.0", head);
		Assert.Contains("not the status of this tree", head);
		Assert.Contains("are not in this repository", head);
		Assert.Contains("docs/traceability_expansion.json", head);
		Assert.Contains("TraceabilityGate", head);
		Assert.Contains("tests/Terra.Tests.Differential", head);
		string list = Read("docs/PACKAGE_DOCS.txt");
		Assert.Contains("internal: recovered_1.0.0/FEATURE_STATUS.md", list);
		Assert.DoesNotContain("ship: recovered_1.0.0/FEATURE_STATUS.md", list);
		// the banner comes before the legend whose "T = tested" it corrects
		Assert.True(md.IndexOf("READ THIS FIRST", StringComparison.Ordinal) < md.IndexOf("**T** implemented", StringComparison.Ordinal));
	}

	// ---- finding S3 ----------------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TerrainManualIsARegisteredCommandThatRunsTheSameAsTerrainHelpAndIsDocumented()
	{
		Assert.Contains("TerrainManual", RegisteredCommands());
		string help = Read("src/Terra.Plugin/Terra.Plugin/TerrainHelp.cs");
		Assert.Contains("class TerrainManual : TerraCommand", help);
		Assert.Contains("return TerrainHelp.Open();", help);
		Assert.Equal("start-here", Manual.Topics["TerrainManual"]);
		Assert.Contains("`TerrainManual`", Read("src/Terra.Core/Terra.Manual.Manual.en.md"));
		Assert.Contains("`TerrainManual`", Read("src/Terra.Core/Terra.Manual.Manual.fr.md"));
		Assert.Contains("`TerrainManual`", Read("docs/START_HERE.md"));
		Assert.Contains("`TerrainManual`", Read("docs/START_HERE.fr.md"));
	}

	[Fact]
	public void EveryTerrainNameInTheShippedDocumentsAndManualsIsARegisteredCommand()
	{
		SortedSet<string> commands = RegisteredCommands();
		// the product name, and the names of folders and materials that the guides mention (the temporary folders of the leaf and figure textures are TerrainFlora and TerrainFigureTextures, and TerrainReader.cs, the name of a source file in INTENT.md)
		string[] notCommands = { "TerrainBuilder", "TerrainFlora", "TerrainFigureTextures", "TerrainReader" };
		List<string> files = new List<string> { "docs/START_HERE.md", "docs/START_HERE.fr.md", "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md", "src/Terra.Core/Terra.Manual.Manual.en.md", "src/Terra.Core/Terra.Manual.Manual.fr.md" };
		foreach (string line in Read("docs/PACKAGE_DOCS.txt").Split('\n').Where(l => l.StartsWith("ship: ", StringComparison.Ordinal)))
		{
			files.Add("docs/" + line.Substring(6).Trim());
		}
		foreach (string f in Directory.GetFiles(IntentEval.Source("src"), "Terra.*.Manual.*.md", SearchOption.AllDirectories))
		{
			files.Add(f.Substring(IntentEval.Source("").Length).Replace('\\', '/').TrimStart('/'));
		}
		int checkedNames = 0;
		foreach (string rel in files.Distinct())
		{
			string text = Read(rel);
			foreach (Match m in Regex.Matches(text, @"\bTerrain[A-Z][A-Za-z]+\b"))
			{
				string name = m.Value;
				if (notCommands.Contains(name))
				{
					continue;
				}
				checkedNames++;
				Assert.True(commands.Contains(name), rel + " names `" + name + "`, which is not a registered command");
			}
		}
		Assert.True(checkedNames > 400, "names checked: " + checkedNames);
	}

	private static List<(string Id, string Title, string Body)> Steps(string doc)
	{
		List<(string, string, string)> list = new List<(string, string, string)>();
		MatchCollection ms = Regex.Matches(doc, @"^### ([A-Z]{2}-\d+)\. (.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
		for (int i = 0; i < ms.Count; i++)
		{
			int start = ms[i].Index + ms[i].Length;
			int end = i + 1 < ms.Count ? ms[i + 1].Index : doc.Length;
			string body = doc.Substring(start, end - start);
			int h = body.IndexOf("\n## ", StringComparison.Ordinal);
			if (h >= 0)
			{
				body = body.Substring(0, h);
			}
			list.Add((ms[i].Groups[1].Value, ms[i].Groups[2].Value, body));
		}
		return list;
	}

	private static List<string> CommandNames(string text) => Regex.Matches(text, @"\bTerrain[A-Z][A-Za-z]+\b").Cast<Match>().Select(m => m.Value).Where(n => n != "TerrainBuilder").Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();

	[Fact]
	public void TheFrenchVerificationGuideHasTheSameStepsInTheSameOrderWithTheSameCommandsAndShape()
	{
		string en = Read("docs/RHINO_VERIFICATION.md");
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		var enSteps = Steps(en);
		var frSteps = Steps(fr);
		Assert.True(enSteps.Count >= 261, "English steps: " + enSteps.Count);
		Assert.Equal(enSteps.Select(s => s.Id).ToList(), frSteps.Select(s => s.Id).ToList());
		Assert.Single(Regex.Matches(fr, @"^# ", RegexOptions.Multiline));
		Assert.Equal(Regex.Matches(en, @"^## ", RegexOptions.Multiline).Count, Regex.Matches(fr, @"^## ", RegexOptions.Multiline).Count);
		for (int i = 0; i < enSteps.Count; i++)
		{
			var (id, titleFr, body) = frSteps[i];
			Assert.Equal(1, Regex.Matches(body, @"\*\*Faire et attendre :\*\* \S").Count);
			Match send = Regex.Match(body, @"\*\*Renvoyer :\*\* (\S.*)");
			Assert.True(send.Success && send.Groups[1].Value.Length >= 5, id + " does not say what to send back");
			Assert.True(body.IndexOf("**Faire et attendre :**", StringComparison.Ordinal) < body.IndexOf("**Renvoyer :**", StringComparison.Ordinal), id);
			Assert.DoesNotContain("**Do and expect:**", body);
			Assert.DoesNotContain("**Send back:**", body);
			Assert.Equal(CommandNames(enSteps[i].Body), CommandNames(body));
			Assert.NotEqual(enSteps[i].Title, titleFr);
			// the numbers of minutes and the step ids named inside a step are the same
			Assert.Equal(Regex.Matches(enSteps[i].Body, @"\b(CO|AP|FL|MA|SU|CY|FG|IN|PL|EV|RN)-\d+\b").Cast<Match>().Select(m => m.Value).OrderBy(x => x).ToList(), Regex.Matches(body, @"\b(CO|AP|FL|MA|SU|CY|FG|IN|PL|EV|RN)-\d+\b").Cast<Match>().Select(m => m.Value).OrderBy(x => x).ToList());
		}
		// the smoke test table and the results sheet are there with the same ten steps
		Assert.Equal(Regex.Matches(en, @"^\| ([A-Z]{2}-\d+) \|", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).Take(10).ToList(), Regex.Matches(fr, @"^\| ([A-Z]{2}-\d+) \|", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).Take(10).ToList());
		Assert.Contains("Feuille de résultats", fr);
		Assert.Contains("RhinoCommon 8.0.23304.9001", fr);
		// no whole English sentence is left of the fixed words of the guide
		foreach (string english in new[] { "Do and expect", "Send back", "Results sheet", "How to use this file", "Before you start", "The smoke test" })
		{
			Assert.DoesNotContain(english, fr);
		}
		// the same step ids are the ones the French guide to start names
		string startFr = Read("docs/START_HERE.fr.md");
		Assert.Contains("docs/RHINO_VERIFICATION.fr.md", startFr);
		Assert.Contains("docs/RHINO_VERIFICATION.fr.md", Read("docs/START_HERE.md"));
	}

	[Fact]
	public void TheFrenchVerificationGuideIsListedInThePackageDocumentsAndCopiedByThePackageScript()
	{
		string list = Read("docs/PACKAGE_DOCS.txt");
		Assert.Contains("ship: RHINO_VERIFICATION.fr.md", list);
		Assert.Contains("ship: RHINO_VERIFICATION.md", list);
		string script = Read("scripts/package.sh");
		Assert.Contains("RHINO_VERIFICATION.fr.md", string.Join(" ", Terra.Install.PackageContents.Docs));   // package check-folder requires it in the folder
		Assert.Contains("package check-folder", script);
		string readme = Read("src/Terra.Cli/PackageDocs.cs");
		Assert.Contains("RHINO_VERIFICATION.fr.md", readme);
		Assert.True(File.Exists(IntentEval.Source("docs/RHINO_VERIFICATION.fr.md")));
	}

	[Fact]
	public void TheNewVerificationStepsOfThisRoundAreInBothGuides()
	{
		foreach (string rel in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string doc = Read(rel);
			var ids = Steps(doc).Select(s => s.Id).ToList();
			foreach (string id in new[] { "CO-63", "CO-64", "CO-65", "CO-66" })
			{
				Assert.Contains(id, ids);
			}
			Assert.Contains("TerrainManual", doc);
			var panel = Steps(doc).Single(s => s.Id == "CO-63").Body;
			Assert.Contains("TerrainCity", panel);
			Assert.Contains("TerrainRenderImage", panel);
			var words = Steps(doc).Single(s => s.Id == "CO-65").Body;
			Assert.Contains("TerrainDo", words);
		}
	}

	[Fact]
	public void TheMessageCodesOfThisRoundAreDocumentedAndInTheirRange()
	{
		string doc = Read("docs/MESSAGE_CODES.md");
		foreach (string code in new[] { "I1170" })
		{
			Assert.Contains(code, doc);
			Assert.InRange(int.Parse(code.Substring(1)), 1170, 1189);
		}
		Msg m = RenderMessages.I1170("glb", ".glb");
		Assert.Equal("I1170", m.Code);
		bool before = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Contains("ends in .glb, so the scene is written as glb", m.ToString());
			Localization.French = true;
			Assert.Contains("se termine par .glb", m.ToString());
		}
		finally
		{
			Localization.French = before;
		}
	}
}
