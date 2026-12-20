using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Figures;

/// <summary>The repository's source rules applied to the figures module's own files.</summary>
public class FigureGuardTests
{
	private static IEnumerable<string> Files(string dir, Func<string, bool> pick = null)
	{
		string root = Kit.RepoRoot();
		return Directory.GetFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/") && (pick == null || pick(Path.GetFileName(f)))).OrderBy(f => f, StringComparer.Ordinal);
	}

	private static IEnumerable<string> LibraryFiles() => Files("src/Terra.Figures");

	private static IEnumerable<string> RhinoFiles()
	{
		foreach (string f in Files("src/Terra.Rhino/Terra.RhinoBuild", n => n == "RhinoFigures.cs")) yield return f;
		foreach (string f in Files("src/Terra.Plugin/Terra.Plugin", n => n.StartsWith("Figure", StringComparison.Ordinal) || n == "TerrainFigure.cs" || n == "TerrainCrowd.cs" || n == "TerrainFigureEdit.cs")) yield return f;
		foreach (string f in Files("src/Terra.UI/Terra.UI", n => n == "FigureDialog.cs")) yield return f;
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
				if (i < 0) continue;
				string code = line.Substring(0, i).Trim();
				string comment = line.Substring(i + 2);
				lines++;
				if (comment.TrimStart().StartsWith("/", StringComparison.Ordinal)) continue;
				Assert.False(Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$"), "code inside a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				if (code.Length > 0)
				{
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), "unfinished statement before a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				}
			}
		}
		Assert.True(lines > 60);
	}

	[Fact]
	public void TheLibraryHasNoRhinoOrUiDependencyAndIsInvariantCulture()
	{
		string[] refs = typeof(Terra.Figures.PersonBuilder).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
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
				if (Regex.IsMatch(raw, @"\.ToString\(""[^""]*""\)"))
				{
					Assert.Fail("format without culture in " + where + ": " + raw.Trim());
				}
				if (Regex.IsMatch(raw, @"\b(double|int|long)\.(Parse|TryParse)\(") && !raw.Contains("CultureInfo") && !raw.Contains("NumberStyles"))
				{
					Assert.Fail("parse without culture in " + where);
				}
				Assert.False(raw.Contains("Math.Clamp(") || raw.Contains("double.IsFinite(") || raw.Contains("double.IsNaN(Math") && false, "API missing on .NET Framework in " + where);
				Assert.False(Regex.IsMatch(l, @"\[\s*\^?\d*\s*\.\.\s*\^?\d*\s*\]"), "range operator in " + where);
				Assert.False(raw.Contains("CreateTempSubdirectory"), where);
				Assert.False(Regex.IsMatch(l, @"\bRegex\.") && !raw.Contains("CultureInvariant"), "regex without CultureInvariant in " + where);
				Assert.False(Regex.IsMatch(l, @"\bstring\.Format\(") && !raw.Contains("CultureInfo"), "string.Format without culture in " + where);
				Assert.False(Regex.IsMatch(l, @"\b(init;|record )"), "init/record need a polyfill on net48: " + where);
			}
		}
	}

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		Regex pair = new Regex(@"Pair\(""([^""]+)"",\s*""([^""]+)""\)", RegexOptions.CultureInvariant);
		int n = 0;
		foreach (string f in RhinoFiles())
		{
			foreach (Match m in pair.Matches(File.ReadAllText(f)))
			{
				n++;
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
				Assert.True(Localization.Table("en").ContainsKey(m.Groups[2].Value), m.Groups[2].Value);
				Assert.True(Localization.Table("fr").ContainsKey(m.Groups[2].Value), m.Groups[2].Value);
				Assert.Matches("^[A-Za-z0-9 ]+$", Localization.Table("fr")[m.Groups[2].Value]); // no accents or punctuation in a macro-visible option label
			}
		}
		Assert.True(n >= 14, "option calls found: " + n);
	}

	[Fact]
	public void AcceptNothing_EveryGetThatOffersEnterAcceptsIt()
	{
		int gets = 0;
		foreach (string f in RhinoFiles().Where(x => !x.EndsWith("RhinoFigures.cs")))
		{
			string text = File.ReadAllText(f);
			int created = Regex.Matches(text, @"new (GetObject|GetOption|GetPoint|GetString|GetNumber)\(\)").Count;
			int accepted = Regex.Matches(text, @"\.AcceptNothing\(true\)").Count;
			gets += created;
			Assert.True(accepted >= created, Path.GetFileName(f) + ": " + created + " prompts, " + accepted + " AcceptNothing(true)");
		}
		Assert.True(gets >= 4);
	}

	[Fact]
	public void ModelUnitScale_NoRawUnitScaleOutsideRhinoUnits()
	{
		foreach (string f in RhinoFiles().Concat(LibraryFiles()))
		{
			Assert.DoesNotContain("RhinoMath.UnitScale", File.ReadAllText(f));
			Assert.DoesNotContain("ModelUnitSystem", File.ReadAllText(f));
		}
		Assert.Contains("RhinoUnits.ModelUnitsPerMetre", File.ReadAllText(RhinoFiles().First(f => f.EndsWith("RhinoFigures.cs"))));
	}

	[Fact]
	public void Localisation_NoLiteralEnglishPromptsInCommandCodeAndEveryKeyExists()
	{
		Regex key = new Regex(@"Loc\.(?:T|F)\(""([^""]+)""(?!\s*\+)", RegexOptions.CultureInvariant);
		Regex dynamicKey = new Regex(@"Loc\.T\(""(fig\.[a-z]+\.)""\s*\+", RegexOptions.CultureInvariant);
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
			foreach (Match m in dynamicKey.Matches(text))
			{
				Assert.Contains(Localization.Table("en").Keys, k => k.StartsWith(m.Groups[1].Value, StringComparison.Ordinal));
			}
		}
		Assert.True(keys > 60, "keys referenced: " + keys);
	}

	[Fact]
	public void TheDialogHasBackExitScrollBarsAndFitsA1366x768ScreenAt150Percent()
	{
		string dlg = File.ReadAllText(RhinoFiles().First(f => f.EndsWith("FigureDialog.cs")));
		Assert.Contains("Scrollable", dlg);
		Assert.Contains("fig.ui.back", dlg);
		Assert.Contains("fig.ui.exit", dlg);
		Assert.Contains("WindowPlacement.Compute", dlg);
		Assert.Contains("Resizable = true", dlg);
		// 1366 x 768 at 150 % text scale leaves 910 x 512 logical pixels
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, 640, 480, 1000, 720);
		Assert.InRange(r.X, 0, 910);
		Assert.InRange(r.Y, 0, 512);
		Assert.True(r.X + r.Width <= 910 && r.Y + r.Height <= 512, "window " + r.Width + "x" + r.Height + " does not fit");
		Assert.True(r.Width <= 0.9 * 910 + 1 && r.Height <= 0.9 * 512 + 1);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		// and on a big screen it opens at its design size
		WindowPlacement.Rect big = WindowPlacement.Compute(null, 0, 0, 2560, 1440, 640, 480, 1000, 720);
		Assert.Equal(1000, big.Width);
		Assert.Equal(720, big.Height);
	}

	[Fact]
	public void BackgroundWork_CrowdFiguresAreBuiltOffTheUiThreadOnStandaloneData()
	{
		string work = File.ReadAllText(RhinoFiles().First(f => f.EndsWith("FigureWork.cs")));
		int bg = work.IndexOf("Background(ct =>", StringComparison.Ordinal);
		int build = work.IndexOf("PersonBuilder.Build(crowd.Variants[i]", StringComparison.Ordinal);
		Assert.True(bg > 0 && build > bg, "PersonBuilder.Build for the crowd must run inside Background");
		Assert.Contains("Task.Run", work);
		Assert.Contains("RhinoApp.EscapeKeyPressed", work);
		foreach (string f in RhinoFiles().Concat(LibraryFiles()))
		{
			Assert.DoesNotContain("new Progress<", File.ReadAllText(f));
			Assert.DoesNotContain("ctx.Step", File.ReadAllText(f));
		}
		// the Rhino calls (block definitions, instances) happen after the worker task returned, never inside it
		string inside = work.Substring(bg, work.IndexOf("return arr.ToList();", bg, StringComparison.Ordinal) - bg);
		Assert.DoesNotContain("doc.", inside);
		Assert.DoesNotContain("RhinoFigures.", inside);
	}

	[Fact]
	public void EveryCommandHasAnEnglishNameAndIsDocumented()
	{
		string en = Manual.Markdown("en"), fr = Manual.Markdown("fr");
		int found = 0;
		foreach (string f in RhinoFiles())
		{
			Match m = Regex.Match(File.ReadAllText(f), @"EnglishName => ""(Terrain[A-Za-z]+)""");
			if (!m.Success) continue;
			found++;
			Assert.Contains("`" + m.Groups[1].Value + "`", en);
			Assert.Contains("`" + m.Groups[1].Value + "`", fr);
		}
		Assert.Equal(3, found);
	}

	[Fact]
	public void RhinoVerificationStepsExistForTheFiguresModule()
	{
		string doc = Kit.Source("docs/RHINO_VERIFICATION.md");
		int i = doc.IndexOf("## People, animals and crowds", StringComparison.Ordinal);
		Assert.True(i >= 0, "docs/RHINO_VERIFICATION.md has no People, animals and crowds section");
		string section = doc.Substring(i);
		int next = section.IndexOf("\n## ", 5, StringComparison.Ordinal);
		if (next > 0) section = section.Substring(0, next);
		Assert.True(Regex.Matches(section, @"^### FG-\d+\.", RegexOptions.Multiline | RegexOptions.CultureInvariant).Count >= 14);
		foreach (string cmd in new[] { "TerrainFigure", "TerrainCrowd", "TerrainFigureEdit" })
		{
			Assert.Contains(cmd, section);
		}
		Assert.Contains("small-screen test", section);
	}
}
