using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

/// <summary>The repository's source rules applied to the natural-language module's own files.</summary>
public class IntentGuardTests
{
	private static string Root => Path.GetDirectoryName(IntentEval.Source("Terrain.sln"));

	private static IEnumerable<string> LibraryFiles() => Directory.GetFiles(Path.Combine(Root, "src", "Terra.Intent"), "*.cs", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal);

	private static IEnumerable<string> RhinoFiles()
	{
		yield return Path.Combine(Root, "src/Terra.Rhino/Terra.RhinoBuild/RhinoIntent.cs");
		yield return Path.Combine(Root, "src/Terra.Plugin/Terra.Plugin/TerrainDo.cs");
		yield return Path.Combine(Root, "src/Terra.Plugin/Terra.Plugin/IntentHosts.cs");
		yield return Path.Combine(Root, "src/Terra.UI/Terra.UI/IntentDialog.cs");
	}

	private static string StripStrings(string line) => Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");

	[Fact]
	public void CommentSwallow_NoStatementHidesBehindADoubleSlash()
	{
		int lines = 0;
		foreach (string f in LibraryFiles().Concat(RhinoFiles()))
		{
			foreach (string raw in File.ReadAllLines(f))
			{
				string line = StripStrings(raw);
				int i = line.IndexOf("//", StringComparison.Ordinal);
				if (i < 0)
				{
					continue;
				}
				string code = line.Substring(0, i).Trim();
				string comment = line.Substring(i + 2);
				lines++;
				if (comment.TrimStart().StartsWith("/", StringComparison.Ordinal))
				{
					continue;
				}
				Assert.False(Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$"), "code inside a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				if (code.Length > 0)
				{
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), "unfinished statement before a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				}
			}
		}
		Assert.True(lines > 20, "comment lines: " + lines);
	}

	[Fact]
	public void TheLibraryHasNoRhinoOrUiDependencyAndIsInvariantCulture()
	{
		string[] refs = typeof(IntentEngine).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
		Assert.DoesNotContain(refs, n => n.StartsWith("Rhino", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Eto", StringComparison.OrdinalIgnoreCase) || n == "Grasshopper");
		foreach (string f in LibraryFiles())
		{
			string name = Path.GetFileName(f);
			string[] lines = File.ReadAllLines(f);
			for (int n = 0; n < lines.Length; n++)
			{
				string l = StripStrings(lines[n]).Trim();
				string raw = lines[n];
				string where = name + ":" + (n + 1);
				if (l.StartsWith("///", StringComparison.Ordinal) || l.StartsWith("//", StringComparison.Ordinal))
				{
					continue;
				}
				Assert.False(Regex.IsMatch(raw, @"\.ToString\(""[^""]*""\)"), "format without culture in " + where + ": " + raw.Trim());
				if (Regex.IsMatch(raw, @"\b(double|int|long)\.(Parse|TryParse)\(") && !raw.Contains("CultureInfo") && !raw.Contains("NumberStyles") && !raw.Contains("Inv"))
				{
					Assert.Fail("parse without culture in " + where);
				}
				Assert.False(raw.Contains("Math.Clamp(") || raw.Contains("double.IsFinite(") || raw.Contains("double.IsNaN(Math") && false, "API missing on .NET Framework in " + where);
				Assert.False(Regex.IsMatch(l, @"\[\s*\^?\d*\s*\.\.\s*\^?\d*\s*\]"), "range operator in " + where);
				Assert.False(raw.Contains("CreateTempSubdirectory"), where);
				Assert.False(Regex.IsMatch(l, @"\bRegex\.(Match|IsMatch|Replace|Split|Matches)\(") && !raw.Contains("CultureInvariant") && !raw.Contains("Rx."), "regex without CultureInvariant in " + where);
				Assert.False(Regex.IsMatch(l, @"new Regex\(") && !raw.Contains("CultureInvariant") && !raw.Contains("R(@") , "regex without CultureInvariant in " + where);
				Assert.False(Regex.IsMatch(l, @"\bstring\.Format\(") && !raw.Contains("CultureInfo"), "string.Format without culture in " + where);
				Assert.False(Regex.IsMatch(l, @"\b(init;|record )"), "init/record need a polyfill on net48: " + where);
				Assert.False(Regex.IsMatch(l, @"\.To(Lower|Upper)\(\)"), "culture-dependent case change in " + where);
				Assert.False(Regex.IsMatch(l, @"\.(StartsWith|EndsWith|IndexOf)\(""[^""]*""\)"), "culture-dependent string search in " + where + ": " + raw.Trim());
			}
		}
	}

	[Fact]
	public void NoCountryOrPlaceIsBuiltIntoTheLibrary()
	{
		foreach (string f in LibraryFiles().Where(x => !x.EndsWith("Examples.cs", StringComparison.Ordinal) && !x.EndsWith("Llm.cs", StringComparison.Ordinal)))
		{
			string text = File.ReadAllText(f);
			foreach (string bad in new[] { "France", "Lambert", "EPSG:2154", "IGN", "swisstopo", "\"FR\"", "\"CH\"" })
			{
				Assert.DoesNotContain(bad, text);
			}
		}
		Assert.True(double.IsNaN(new IntentContext().Latitude));
		Assert.True(double.IsNaN(new IntentContext().Longitude));
	}

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		Regex pair = new Regex(@"(?:new LocalizeStringPair|OptionPair\.Of)\(""([^""]+)"",\s*Loc\.T\(""([^""]+)""\)\)", RegexOptions.CultureInvariant);
		int n = 0;
		foreach (string f in RhinoFiles())
		{
			foreach (Match m in pair.Matches(File.ReadAllText(f)))
			{
				n++;
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
				Assert.True(Localization.Table("en").ContainsKey(m.Groups[2].Value), m.Groups[2].Value);
				Assert.True(Localization.Table("fr").ContainsKey(m.Groups[2].Value), m.Groups[2].Value);
				Assert.Matches("^[A-Za-z0-9 ]+$", Localization.Table("fr")[m.Groups[2].Value]);
				Assert.Matches("^[A-Za-z0-9 ]+$", Localization.Table("en")[m.Groups[2].Value]);
			}
		}
		Assert.True(n >= 2, "option calls found: " + n);
	}

	[Fact]
	public void AcceptNothing_EveryGetThatOffersEnterAcceptsIt()
	{
		int gets = 0;
		foreach (string f in RhinoFiles().Where(x => !x.EndsWith("RhinoIntent.cs", StringComparison.Ordinal)))
		{
			string text = File.ReadAllText(f);
			int created = Regex.Matches(text, @"new (GetObject|GetOption|GetPoint|GetString|GetNumber)\(\)").Count;
			int accepted = Regex.Matches(text, @"\.AcceptNothing\(true\)").Count;
			gets += created;
			Assert.True(accepted >= created, Path.GetFileName(f) + ": " + created + " prompts, " + accepted + " AcceptNothing(true)");
		}
		Assert.True(gets >= 3);
	}

	[Fact]
	public void ModelUnitScale_NoRawUnitScaleOutsideRhinoUnits()
	{
		foreach (string f in RhinoFiles().Concat(LibraryFiles()))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("RhinoMath.UnitScale", text);
			Assert.DoesNotContain("ModelUnitSystem", text);
		}
		Assert.Contains("RhinoUnits.ModelUnitsPerMetre", File.ReadAllText(RhinoFiles().First(f => f.EndsWith("RhinoIntent.cs", StringComparison.Ordinal))));
	}

	[Fact]
	public void Localisation_NoLiteralEnglishPromptsInCommandCodeAndEveryKeyExists()
	{
		Regex key = new Regex(@"Loc\.(?:T|F)\(""([^""]+)""(?!\s*\+)", RegexOptions.CultureInvariant);
		int keys = 0;
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, @"SetCommandPrompt\(\s*""[A-Za-z]"), Path.GetFileName(f) + " has a literal prompt");
			Assert.False(Regex.IsMatch(text, @"RhinoApp\.WriteLine\(\s*""[A-Za-z]"), Path.GetFileName(f) + " writes a literal English line");
			Assert.False(Regex.IsMatch(text, @"new (Label|Button|CheckBox)\s*\{[^}]*Text = ""[A-Za-z]"), Path.GetFileName(f) + " has a literal English control text");
			foreach (Match m in key.Matches(text))
			{
				keys++;
				Assert.True(Localization.Table("en").ContainsKey(m.Groups[1].Value), "missing EN key " + m.Groups[1].Value + " in " + Path.GetFileName(f));
				Assert.True(Localization.Table("fr").ContainsKey(m.Groups[1].Value), "missing FR key " + m.Groups[1].Value + " in " + Path.GetFileName(f));
			}
		}
		Assert.True(keys > 35, "keys referenced: " + keys);
		Assert.Contains(Localization.Table("en").Keys, k => k.StartsWith("intent.ui.confidence.", StringComparison.Ordinal));
		foreach (string k in new[] { "intent.ui.confidence.high", "intent.ui.confidence.medium", "intent.ui.confidence.low" })
		{
			Assert.True(Localization.Table("fr").ContainsKey(k));
		}
	}

	[Fact]
	public void TheDialogHasBackExitScrollBarsAndFitsA1366x768ScreenAt150Percent()
	{
		string dlg = File.ReadAllText(RhinoFiles().First(f => f.EndsWith("IntentDialog.cs", StringComparison.Ordinal)));
		Assert.Contains("Scrollable", dlg);
		Assert.Contains("intent.ui.back", dlg);
		Assert.Contains("intent.ui.exit", dlg);
		Assert.Contains("WindowPlacement.Compute", dlg);
		Assert.Contains("Resizable = true", dlg);
		Assert.Contains("Expander", dlg);
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, 600, 460, 860, 700);
		Assert.True(r.X + r.Width <= 910 && r.Y + r.Height <= 512, "window " + r.Width + "x" + r.Height + " does not fit");
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		WindowPlacement.Rect big = WindowPlacement.Compute(null, 0, 0, 2560, 1440, 600, 460, 860, 700);
		Assert.Equal(860, big.Width);
		Assert.Equal(700, big.Height);
	}

	[Fact]
	public void BackgroundWork_NothingSlowRunsOnTheWindowThreadAndRhinoIsNeverTouchedFromAWorker()
	{
		foreach (string f in RhinoFiles().Concat(LibraryFiles()))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("new Progress<", text);
			Assert.DoesNotContain("ctx.Step", text);
		}
		string dlg = File.ReadAllText(RhinoFiles().First(f => f.EndsWith("IntentDialog.cs", StringComparison.Ordinal)));
		int task = dlg.IndexOf("Task.Run(", StringComparison.Ordinal);
		Assert.True(task > 0, "the online helper must be asked on a worker thread");
		Assert.Contains("AsyncInvoke", dlg);
		Assert.Contains("_model.Context()", dlg.Substring(0, task));
		string inside = dlg.Substring(task, dlg.IndexOf("AsyncInvoke", task, StringComparison.Ordinal) - task);
		Assert.DoesNotContain("Rhino", inside);
		Assert.DoesNotContain("_model.Context()", inside);
		string command = File.ReadAllText(RhinoFiles().First(f => f.EndsWith("TerrainDo.cs", StringComparison.Ordinal)));
		Assert.DoesNotContain("Task.Run", command);
	}

	[Fact]
	public void TheCommandIsDocumentedInBothLanguagesAndTheHelpTopicExists()
	{
		string en = Manual.Markdown("en"), fr = Manual.Markdown("fr");
		Assert.Contains("`TerrainDo`", en);
		Assert.Contains("`TerrainDo`", fr);
		Assert.Equal("natural-language", Manual.Topics["TerrainDo"]);
		Match m = Regex.Match(File.ReadAllText(RhinoFiles().First(f => f.EndsWith("TerrainDo.cs", StringComparison.Ordinal))), @"EnglishName => ""(Terrain[A-Za-z]+)""");
		Assert.True(m.Success);
		Assert.Equal("TerrainDo", m.Groups[1].Value);
		foreach (string must in new[] { "Utrecht", "Valpara", "Nairobi", "Kyoto", "Bern", "Austin", "rotate the selected part to line up with the other parts of the fence", "TERRAIN_LLM_API_KEY" })
		{
			Assert.Contains(must, en);
		}
		foreach (string must in new[] { "Utrecht", "Valpara", "Nairobi", "Kyoto", "Berne", "Austin", "pour l'aligner avec les autres pièces de la clôture", "TERRAIN_LLM_API_KEY" })
		{
			Assert.Contains(must, fr);
		}
	}

	[Fact]
	public void RhinoVerificationStepsExistForTheIntentModule()
	{
		string doc = File.ReadAllText(Path.Combine(Root, "docs/RHINO_VERIFICATION.md"));
		int i = doc.IndexOf("## Say it in words", StringComparison.Ordinal);
		Assert.True(i >= 0, "docs/RHINO_VERIFICATION.md has no Say it in words section");
		string section = doc.Substring(i);
		int next = section.IndexOf("\n## ", 5, StringComparison.Ordinal);
		if (next > 0)
		{
			section = section.Substring(0, next);
		}
		Assert.True(Regex.Matches(section, @"^### IN-\d+\.", RegexOptions.Multiline | RegexOptions.CultureInvariant).Count >= 14);
		foreach (string must in new[] { "TerrainDo", "small-screen test", "Undo", "RotateToPeers", "language model", "French" })
		{
			Assert.Contains(must, section);
		}
	}

	[Fact]
	public void TheMessageCodesAreDocumented()
	{
		string doc = File.ReadAllText(Path.Combine(Root, "docs/MESSAGE_CODES.md"));
		foreach (string code in IntentMessages.Codes)
		{
			Assert.Contains(code, doc);
		}
		Assert.Contains("1110-1119", doc);
	}

	[Fact]
	public void TheOperationsAreDocumentedAndEveryExpectedStubIsListed()
	{
		string doc = File.ReadAllText(Path.Combine(Root, "docs/INTENT.md"));
		foreach (IntentOperation op in OperationRegistry.CreateDefault().All)
		{
			Assert.Contains("`" + op.Id + "`", doc);
		}
		foreach (string stub in BuiltinOperations.ExpectedStubIds)
		{
			Assert.Contains("`" + stub + "`", doc);
		}
		Assert.Contains("IIntentModule", doc);
	}
}
