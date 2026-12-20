using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Render;
using Terra.UI;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>The repository's source rules, applied to the Render module's own files only: comments never swallow code, option names are letters and digits, prompts accept Enter and have no English literal, units come from one table, heavy work runs on worker threads, no object is added without a stamp, the library works on .NET Framework 4.8 and is culture independent, the dialog scrolls and fits a small screen.</summary>
[Collection("Localization")]
public class RenderGuardTests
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

	private static IEnumerable<string> Files(string dir, Func<string, bool> pick = null)
	{
		return Directory.GetFiles(Path.Combine(Root(), dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/") && (pick == null || pick(Path.GetFileName(f)))).OrderBy(f => f, StringComparer.Ordinal);
	}

	private static IEnumerable<string> LibraryFiles() => Files("src/Terra.Render/Terra.Render");

	private static IEnumerable<string> RhinoFiles()
	{
		foreach (string f in Files("src/Terra.Rhino/Terra.RhinoRender")) yield return f;
		foreach (string f in Files("src/Terra.Plugin/Terra.Plugin", n => n.StartsWith("Render", StringComparison.Ordinal))) yield return f;
		foreach (string f in Files("src/Terra.UI/Terra.UI", n => n == "RenderDialog.cs")) yield return f;
	}

	private static IEnumerable<string> AllFiles() => LibraryFiles().Concat(RhinoFiles());

	private static string StripStrings(string line)
	{
		return Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
	}

	[Fact]
	public void CommentSwallow_NoStatementHidesBehindADoubleSlash()
	{
		int checkedLines = 0;
		foreach (string f in AllFiles())
		{
			foreach (string raw in File.ReadAllLines(f))
			{
				string line = StripStrings(raw);
				int i = line.IndexOf("//", StringComparison.Ordinal);
				if (i < 0) continue;
				string code = line.Substring(0, i).Trim();
				string comment = line.Substring(i + 2);
				checkedLines++;
				if (comment.TrimStart().StartsWith("/", StringComparison.Ordinal)) continue;
				Assert.False(Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$"), "code inside a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				if (code.Length > 0)
				{
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), "an unfinished statement before a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				}
			}
		}
		Assert.True(checkedLines > 20);
	}

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		var optionCall = new Regex(@"\.AddOption(?:Toggle|Double|Integer|List)?\(\s*([^,;)]+)");
		int calls = 0;
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			foreach (Match m in optionCall.Matches(text))
			{
				string arg = m.Groups[1].Value.Trim();
				calls++;
				Assert.True(arg.StartsWith("Pair(") || arg.StartsWith("OptionPair.") || arg.StartsWith("new Rhino.UI.LocalizeStringPair(") || arg.StartsWith("new LocalizeStringPair(") || arg.StartsWith("Terra"), "an option without a localised label in " + Path.GetFileName(f) + ": " + arg);
			}
			foreach (Match m in Regex.Matches(text, "new (?:Rhino\\.UI\\.)?LocalizeStringPair\\(\\s*\"([^\"]*)\"\\s*,"))
			{
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
			}
		}
		Assert.True(calls >= 5, "option calls found: " + calls);
	}

	[Fact]
	public void AcceptNothing_EveryPromptThatOffersEnterAcceptsIt()
	{
		int prompts = 0;
		foreach (string f in RhinoFiles())
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				if (Regex.IsMatch(lines[i], @"new (Rhino\.Input\.Custom\.)?(GetOption|GetString|GetObject|GetNumber|GetPoint)\(\)"))
				{
					prompts++;
					string window = string.Join("\n", lines.Skip(i).Take(14));
					Assert.True(window.Contains(".AcceptNothing(true)"), "a prompt without AcceptNothing(true) in " + Path.GetFileName(f) + " line " + (i + 1));
				}
			}
		}
		Assert.True(prompts >= 3, "prompts: " + prompts);
	}

	[Fact]
	public void NoEnglishLiteralInAPromptOrAMessageLine()
	{
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, "SetCommandPrompt\\(\\s*\"[^\"]"), "literal prompt in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "RhinoApp\\.WriteLine\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "Say\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "Text = \"[A-Z][a-z]+ "), "literal label text in " + Path.GetFileName(f));
		}
	}

	[Fact]
	public void ModelUnitScale_UnitsComeFromTheOneTable()
	{
		foreach (string f in AllFiles())
		{
			Assert.DoesNotContain("RhinoMath.UnitScale", File.ReadAllText(f));
			Assert.DoesNotContain("ModelUnitSystem", File.ReadAllText(f));
		}
		string scene = File.ReadAllText(Path.Combine(Root(), "src/Terra.Rhino/Terra.RhinoRender/RhinoRenderScene.cs"));
		Assert.Contains("RhinoUnits.UnitsPerMetre(doc", scene);
	}

	[Fact]
	public void BackgroundWork_HeavyStepsRunInsideTheWorkerAndProgressIsNotCreatedThere()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/RenderActions.cs"));
		Assert.DoesNotContain("new Progress<", text);
		Assert.DoesNotContain("ctx.Step", text);
		int heavyCalls = 0;
		foreach (string heavy in new[] { "RenderPipeline.RenderImage(", "AnimationRunner.Run(", "SceneExporter.Export(", "LodPlanner.Plan(" })
		{
			foreach (int at in AllIndexes(text, heavy))
			{
				heavyCalls++;
				int open = text.LastIndexOf("SunWork.Run(", at, StringComparison.Ordinal);
				Assert.True(open >= 0, heavy + " outside a worker");
				int close = text.IndexOf("out bool cancelled", open, StringComparison.Ordinal);
				Assert.True(close > at, heavy + " is not inside the SunWork.Run lambda");
				// what the worker runs touches nothing of Rhino
				string body = text.Substring(open, close - open);
				Assert.DoesNotContain("doc.", body);
				Assert.DoesNotContain("RhinoApp.", body);
				Assert.DoesNotContain("RhinoRenderScene.", body);
			}
		}
		Assert.True(heavyCalls >= 4);
		// the scene is collected on the command thread, before the worker starts
		Assert.True(text.IndexOf("RhinoRenderScene.Collect(", StringComparison.Ordinal) < text.IndexOf("SunWork.Run(", StringComparison.Ordinal));
		string work = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/SunWork.cs"));
		Assert.Contains("Task.Run", work);
		Assert.Contains("EscapeKeyPressed", work);
		Assert.True(work.IndexOf("new Sink()", StringComparison.Ordinal) < work.IndexOf("Task.Run", StringComparison.Ordinal));
		// the library never touches Rhino or the UI
		foreach (string f in LibraryFiles())
		{
			string t = File.ReadAllText(f);
			Assert.DoesNotContain("using Rhino", t);
			Assert.DoesNotContain("using Eto", t);
			Assert.DoesNotContain("Progress<", t);
		}
	}

	private static IEnumerable<int> AllIndexes(string text, string what)
	{
		int i = 0;
		while ((i = text.IndexOf(what, i, StringComparison.Ordinal)) >= 0)
		{
			yield return i;
			i += what.Length;
		}
	}

	[Fact]
	public void StampKeys_ThisModuleAddsNothingToTheDocumentSoItNeedsNoStamp()
	{
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, @"doc\.Objects\.Add\w*\("), "an object added in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, @"doc\.Objects\.(Delete|Replace|Modify)\w*\("), "an object changed in " + Path.GetFileName(f));
		}
		// the one document change is the look, inside an undo record
		string actions = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/RenderActions.cs"));
		Assert.Contains("UndoRecord.Begin(", actions);
		Assert.Contains("EndUndoRecord(", actions);
	}

	[Fact]
	public void Net48_TheLibraryUsesOnlyApisThatExistOnNetFramework()
	{
		var banned = new[] { "Math.Clamp(", "double.IsFinite(", "float.IsFinite(", "CreateTempSubdirectory", "Math.Cbrt(", "Math.FusedMultiplyAdd", "stackalloc", "Span<", "ReadOnlySpan<", ".AsSpan(", "Enumerable.Chunk(", "[^1]", "..^", "new(", "init;", "required ", "File.ReadAllBytesAsync", "Path.GetRelativePath(" };
		foreach (string f in LibraryFiles())
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = StripStrings(line);
				int c = code.IndexOf("//", StringComparison.Ordinal);
				if (c >= 0) code = code.Substring(0, c);
				foreach (string b in banned)
				{
					Assert.False(code.Contains(b), b + " in " + Path.GetFileName(f) + ": " + line.Trim());
				}
			}
		}
		string proj = File.ReadAllText(Path.Combine(Root(), "src/Terra.Render/Terra.Render.csproj"));
		Assert.Contains("$(TerraLibTargets)", proj);
	}

	[Fact]
	public void InvariantCulture_NumbersAreFormattedAndParsedWithoutTheComputerCulture()
	{
		foreach (string f in LibraryFiles())
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = line;
				int c = StripStrings(line).IndexOf("//", StringComparison.Ordinal);
				if (c >= 0) code = code.Substring(0, c);
				if (Regex.IsMatch(code, @"\.ToString\(\s*""[^""]+""\s*\)") && !code.Contains("Invariant"))
				{
					Assert.True(false, "a formatted ToString without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				if (Regex.IsMatch(code, @"\b(int|double|long)\.(Parse|TryParse)\(") && !code.Contains("Invariant"))
				{
					Assert.True(false, "a parse without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				Assert.False(code.Contains("string.Format(") && !code.Contains("Invariant"), "string.Format without a culture in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"\.ToLower\(\)|\.ToUpper\(\)"), "culture-dependent case change in " + Path.GetFileName(f));
				Assert.False(code.Contains("new Regex(") && !code.Contains("CultureInvariant"), "a Regex without CultureInvariant in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"DateTime\.(Parse|TryParse)\(") && !code.Contains("Invariant"), "a date parse without a culture in " + Path.GetFileName(f));
			}
		}
	}

	[Fact]
	public void Deterministic_OutputBytesDoNotDependOnTheInterfaceLanguageOrTheComputerCulture()
	{
		bool before = Localization.French;
		var culture = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			RenderScene a = RenderExportTests.SampleScene();
			Localization.French = false;
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
			byte[] g1 = GltfWriter.Build(a, new GltfOptions { Binary = true }).Glb;
			string u1 = UsdWriter.Build(a, new UsdOptions(), false).Usda;
			RenderScene b = RenderExportTests.SampleScene();
			Localization.French = true;
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			byte[] g2 = GltfWriter.Build(b, new GltfOptions { Binary = true }).Glb;
			string u2 = UsdWriter.Build(b, new UsdOptions(), false).Usda;
			Assert.Equal(g1, g2);
			Assert.Equal(u1, u2);
			Assert.DoesNotContain("0,5", u2);
			Assert.Equal(RenderMessages.W1087(-3.5).Text, RenderMessages.W1087(-3.5).Text);
			Assert.Contains("3.5", RenderMessages.W1087(-3.5).Text);
		}
		finally
		{
			Localization.French = before;
			System.Globalization.CultureInfo.CurrentCulture = culture;
		}
	}

	[Fact]
	public void UiLayout_DialogScrollsHasBackAndExitAndFitsASmallScreenAtLargeText()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.UI/Terra.UI/RenderDialog.cs"));
		Assert.Contains("FormLayout.Scroll(", text);
		Assert.Contains("render.ui.back", text);
		Assert.Contains("render.ui.exit", text);
		Assert.Contains("AbortButton", text);
		Assert.Contains("WindowPlacement.Compute(", text);
		Assert.Contains("Resizable = true", text);
		Assert.DoesNotContain("Resizable = false", text);
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, 600, 420, 800, 640);
		Assert.True(r.Width <= 1366 / 1.5 && r.Height <= 768 / 1.5);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 1366 / 1.5 + 1 && r.Y + r.Height <= 768 / 1.5 + 1);
		WindowPlacement.Rect big = WindowPlacement.Compute(null, 0, 0, 3840, 2160, 600, 420, 800, 640);
		Assert.Equal(800, big.Width);
		Assert.Equal(640, big.Height);
		Assert.Equal(3, Regex.Matches(text, "FormLayout\\.Scroll\\(").Count);
	}

	[Fact]
	public void PluginAssemblyIdentity_CommandsAreRegisteredByEnglishName()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/RenderCommandBase.cs"));
		foreach (string n in new[] { "TerrainRenderImage", "TerrainRenderAnimation", "TerrainExportScene", "TerrainLook", "TerrainLodView" })
		{
			Assert.Contains("EnglishName => \"" + n + "\"", text);
			Assert.Matches("^Terrain[A-Z][A-Za-z]+$", n);
			Assert.Contains("class " + n + " : RenderCommandBase", text);
		}
		// no other command of the plug-in uses one of these names
		foreach (string f in Files("src/Terra.Plugin/Terra.Plugin", n => !n.StartsWith("Render", StringComparison.Ordinal)))
		{
			string t = File.ReadAllText(f);
			Assert.DoesNotContain("EnglishName => \"TerrainRenderImage\"", t);
			Assert.DoesNotContain("EnglishName => \"TerrainLook\"", t);
		}
	}

	[Fact]
	public void TheLibraryReferencesOnlyTheModulesItUsesAndNoRhino()
	{
		string[] refs = typeof(SceneBuilder).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
		Assert.DoesNotContain(refs, r => r.StartsWith("Rhino", StringComparison.Ordinal) || r.StartsWith("Eto", StringComparison.Ordinal));
		foreach (string needed in new[] { "Terra.Core", "Terra.Sun", "Terra.Materials", "Terra.Flora", "Terra.City", "Terra.Figures" })
		{
			Assert.Contains(needed, refs);
		}
		Assert.DoesNotContain("Terra.UI", refs);
		Assert.DoesNotContain("Terra.Plugin", refs);
		Assert.DoesNotContain("Terra.Rhino", refs);
	}

	[Fact]
	public void NoNetworkIsUsedAnywhereInTheModule()
	{
		foreach (string f in AllFiles())
		{
			string t = File.ReadAllText(f);
			Assert.DoesNotContain("HttpClient", t);
			Assert.DoesNotContain("WebRequest", t);
			Assert.DoesNotContain("System.Net.Sockets", t);
			Assert.DoesNotContain("http://", t);
		}
	}
}
