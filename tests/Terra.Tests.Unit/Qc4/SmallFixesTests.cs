using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>QC-4 m-2, m-3, m-6, m-7, m-10, m-11: the small findings, each with a test that fails when it comes back.</summary>
[Collection("Localization")]
public sealed class SmallFixesTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	// ---- m-6
	[Fact]
	public void EscAtTheTutorialOfferEndsTheCommandAndKeepsTheOfferForNextTime()
	{
		var esc = FirstRun.AfterOffer(FirstRun.OfferAnswer.Cancelled);
		Assert.False(esc.OpenWizard);
		Assert.False(esc.StartTutorial);
		Assert.False(esc.MarkOffered);
		var later = FirstRun.AfterOffer(FirstRun.OfferAnswer.Later);
		Assert.True(later.OpenWizard && later.MarkOffered && !later.StartTutorial);
		var run = FirstRun.AfterOffer(FirstRun.OfferAnswer.RunTutorial);
		Assert.True(run.StartTutorial && run.MarkOffered && !run.OpenWizard);
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/Terrain.cs");
		Assert.Contains("FirstRun.AfterOffer(answer)", cmd);
		// the flag is stored only from the outcome, not before the question is asked
		int ask = cmd.IndexOf("tutorial.offer", StringComparison.Ordinal);
		int flag = cmd.IndexOf("SetBool(\"tutorialOffered\", true)", StringComparison.Ordinal);
		Assert.True(ask > 0 && flag > ask, "the offered flag is set after the question");
		Assert.Equal(1, Regex.Matches(cmd, "SetBool\\(\"tutorialOffered\"").Count);
	}

	// ---- m-7
	[Fact]
	public void NoLiveProgressLineIsWrittenWithACarriageReturnIntoTheCommandHistory()
	{
		var bad = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
		{
			string code = SourceTree.Code(f);
			foreach (Match m in Regex.Matches(code, @"CommandLineOut[^\n]*Write\(\s*""\\r"))
			{
				bad.Add(Path.GetFileName(f) + ": " + m.Value.Trim());
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
		foreach (string f in new[] { "src/Terra.Plugin/Terra.Plugin/BuildRunner.cs", "src/Terra.Plugin/Terra.Plugin/TerrainDownload.cs", "src/Terra.Rhino/Terra.RhinoBuild/NativeStage.cs" })
		{
			Assert.Contains("RhinoApp.SetCommandPrompt(", Read(f));
		}
	}

	// ---- m-2, m-3, m-10
	[Fact]
	public void TheAboutTextsAreHonestAboutEtoTheServerAndTheNetworkList()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (var t in new[] { en, fr })
		{
			Assert.Contains("Eto (BSD-3-Clause)", t["cmd.TerrainAbout.3"]);
			Assert.DoesNotContain("and Eto (McNeel", t["cmd.TerrainAbout.3"]);
			Assert.DoesNotContain("et Eto (McNeel", t["cmd.TerrainAbout.3"]);
			Assert.DoesNotContain("allow-remote", t["cmd.TerrainAbout.2"]);
			Assert.DoesNotContain("127.0.0.1", t["cmd.TerrainAbout.2"]);
		}
		Assert.Contains("BSD-3-Clause", Read("docs/THIRD-PARTY-NOTICES.md"));
		// START_HERE says what TerrainAbout really prints: a summary, the full list is in the manual
		foreach (string g in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(g);
			Assert.DoesNotMatch(@"(is printed by|est affichée par) `TerrainAbout`", text);
		}
		Assert.Contains("NetworkStatement.Short(", Read("src/Terra.Plugin/Terra.Plugin/TerrainAbout.cs"));
	}

	[Fact]
	public void BeginnerTextNamesNoRawSettingPathAndNoNotImplementedSentence()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		var paths = JobOptions.All.Select(o => o.Path).Where(p => p.Contains('.') && p.Length > 8).Distinct().ToList();
		var problems = new List<string>();
		foreach (var (lang, table) in new[] { ("en", en), ("fr", fr) })
		{
			foreach (var kv in table.Where(k => k.Key.StartsWith("cmd.", StringComparison.Ordinal)))
			{
				// the commands that exist to talk about setting names
				if (kv.Key.StartsWith("cmd.TerrainSet.", StringComparison.Ordinal) || kv.Key.StartsWith("cmd.JobOptionPrompt.", StringComparison.Ordinal)) continue;
				// the one message that tells a macro writer which setting to give (a window cannot open in a script)
				if (kv.Key == "cmd.TerrainRampEditor.1") continue;
				foreach (string p in paths)
				{
					if (kv.Value.Contains(p, StringComparison.Ordinal)) problems.Add(lang + " " + kv.Key + ": " + p);
				}
				if (kv.Value.IndexOf("not implemented", StringComparison.OrdinalIgnoreCase) >= 0 || kv.Value.IndexOf("non implémenté", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					problems.Add(lang + " " + kv.Key + ": says 'not implemented'");
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems.Take(30)));
		// the search tip is English in the English table and French in the French one
		Assert.DoesNotContain("ombrage", en["search.tip"]);
		Assert.Contains("ombrage", fr["search.tip"]);
	}

	// ---- m-11
	[Fact]
	public void TheVerificationStepsCanBeFollowedLiterally()
	{
		string v = Read("docs/RHINO_VERIFICATION.md");
		Assert.DoesNotContain("600 x 450", v);
		Assert.Contains(WindowPlacement.MinWidth + " x " + WindowPlacement.MinHeight, v);
		Assert.DoesNotContain("`SetLanguage`", v);
		Assert.DoesNotContain("Units > Earth anchor point", Read("docs/START_HERE.md"));
		Assert.DoesNotContain("Units > Earth anchor point", v);
		// the language paths: Windows, Mac, and the plug-in's own option
		Assert.Contains("Windows: *Tools > Options > Appearance > Language*", v);
		Assert.Contains("on a Mac use the *Language* entry of *Rhino > Settings*", v);
		Assert.Contains("*Language* and then *French*", v);
	}
}
