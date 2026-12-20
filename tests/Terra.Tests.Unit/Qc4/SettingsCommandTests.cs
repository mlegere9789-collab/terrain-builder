using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>QC-4 M-1 and m-1: TerrainSettings opens the searchable list of every setting, has a real language option, and every document that tells people what to do in TerrainSettings is true.</summary>
[Collection("Localization")]
public sealed class SettingsCommandTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	[Fact]
	public void TheCommandOpensTheSearchableListWhenTypedAndTheOptionMenuWhenScripted()
	{
		Assert.Equal(SettingsCommandModel.Entry.SearchableList, SettingsCommandModel.Decide(scripted: false));
		Assert.Equal(SettingsCommandModel.Entry.OptionMenu, SettingsCommandModel.Decide(scripted: true));
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainSettings.cs");
		Assert.Contains("SettingsCommandModel.Decide(mode == RunMode.Scripted)", cmd);
		Assert.Contains("new SettingsDialog(", cmd);
		// the wizard's "Show every setting as a list" opens the same window
		Assert.Contains("new SettingsDialog(", Read("src/Terra.UI/Terra.UI/TerrainWizard.cs"));
		// and the window's list filters with the ranked search of the wizard
		Assert.Contains("SettingsCommandModel.MatchingPaths(", Read("src/Terra.UI/Terra.UI/SettingsPanel.cs"));
		Assert.True(SettingsCommandModel.ListHasSearch);
	}

	[Fact]
	public void EveryOptionOfTheMenuIsAddedByTheCommandAndHasALabelInBothLanguages()
	{
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainSettings.cs");
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string name in SettingsCommandModel.MenuOptions)
		{
			Assert.Contains("CmdOpt.Pair(\"" + name + "\")", cmd);
			Assert.True(en.ContainsKey("cmd.opt." + name), "English label of " + name);
			Assert.True(fr.ContainsKey("cmd.opt." + name), "French label of " + name);
			Assert.Matches("^[A-Za-z0-9]+$", fr["cmd.opt." + name]);
		}
		foreach (string v in new[] { "Auto", "English", "French" })
		{
			Assert.True(en.ContainsKey("cmd.opt." + v) && fr.ContainsKey("cmd.opt." + v), v);
		}
	}

	[Fact]
	public void TheLanguageOptionReallyExistsAndChangesTheLanguage()
	{
		Assert.Equal("auto", LanguagePreference.Normalize(null));
		Assert.Equal("auto", LanguagePreference.Normalize("klingon"));
		Assert.Equal("fr", LanguagePreference.Normalize("FR"));
		Assert.Equal("en", LanguagePreference.Normalize(" en "));
		// "auto" follows Rhino; a choice overrides it either way
		Assert.True(LanguagePreference.IsFrench("auto", LanguagePreference.RhinoFrench));
		Assert.False(LanguagePreference.IsFrench("", 1033));
		Assert.True(LanguagePreference.IsFrench("fr", 1033));
		Assert.False(LanguagePreference.IsFrench("en", LanguagePreference.RhinoFrench));
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string c in LanguagePreference.Choices)
		{
			Assert.True(en.ContainsKey(LanguagePreference.LabelKey(c)) && fr.ContainsKey(LanguagePreference.LabelKey(c)), c);
		}
		// the command stores the choice, the plug-in reads it at load and for every command
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainSettings.cs");
		Assert.Contains("TerraPlugin.LanguageSetting", cmd);
		Assert.Contains("TerraPlugin.ApplyLanguage()", cmd);
		string plugin = Read("src/Terra.Plugin/Terra.Plugin/TerraPlugin.cs");
		Assert.Contains("LanguagePreference.IsFrench(stored, AppearanceSettings.LanguageIdentifier)", plugin);
		Assert.Contains("		ApplyLanguage();", plugin);
		Assert.Contains("TerraPlugin.IsFrench", Read("src/Terra.Plugin/Terra.Plugin/Help.cs"));
	}

	/// <summary>The searches the verification steps ask for must find the settings the steps say they find (CO-13, MA, SU, CY, FG, RN).</summary>
	[Theory]
	[InlineData("contour", false, "")]
	[InlineData("brick", false, "Materials.")]
	[InlineData("time zone", false, "Sun.")]
	[InlineData("fuseau", true, "Sun.")]
	[InlineData("latitude", false, "Sun.")]
	[InlineData("ombre", true, "Sun.")]
	[InlineData("grey hair", false, "Figures.")]
	[InlineData("percentile", false, "Figures.")]
	[InlineData("chien", true, "Figures.")]
	[InlineData("densité", true, "Figures.")]
	[InlineData("neige", true, "Render.")]
	[InlineData("snow", false, "Render.")]
	[InlineData("glb", false, "Render.")]
	[InlineData("flou", true, "Render.")]
	public void TheSearchesTheVerificationStepsTypeFindTheSettingsTheyName(string query, bool french, string prefix)
	{
		ISet<string> paths = SettingsCommandModel.MatchingPaths(query, french);
		Assert.NotEmpty(paths);
		if (prefix.Length > 0)
		{
			Assert.Contains(paths, p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
		}
		else
		{
			Assert.Contains(paths, p => p.IndexOf("ontour", StringComparison.OrdinalIgnoreCase) >= 0);
		}
		Assert.Empty(SettingsCommandModel.MatchingPaths("", false));
	}

	[Fact]
	public void TerrainSetAcceptsTheNameAloneAndAsksItsValueSoTheSpaceFormOfTheDocumentsWorks()
	{
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainSet.cs");
		Assert.Contains("JobOptions.Find(text)", cmd);
		Assert.Contains("cmd.TerrainSet.value", cmd);
		Assert.Contains("cmd.TerrainSet.badform", cmd);
		Assert.NotNull(JobOptions.Find("Render.Quality"));
		Assert.NotNull(JobOptions.Find("Materials.PatternScale"));
		foreach (string lang in new[] { "en", "fr" })
		{
			var t = Localization.Table(lang);
			Assert.Contains("{0}", t["cmd.TerrainSet.badform"]);
			Assert.Contains("{2}", t["cmd.TerrainSet.value"]);
		}
	}

	private static IEnumerable<(string File, int Line, string Text)> DocLines()
	{
		var files = new List<string> { "docs/START_HERE.md", "docs/START_HERE.fr.md", "docs/RHINO_VERIFICATION.md", "src/Terra.Core/Terra.Manual.Manual.en.md", "src/Terra.Core/Terra.Manual.Manual.fr.md", "src/Terra.Core/Terra.RELEASE_NOTES.md", "src/Terra.Core/Terra.RELEASE_NOTES.fr.md" };
		files.AddRange(Directory.GetFiles(SourceTree.Path_("docs"), "*.md", SearchOption.TopDirectoryOnly).Select(f => "docs/" + Path.GetFileName(f)));
		foreach (string f in files.Distinct())
		{
			string[] lines = Read(f).Split('\n');
			for (int i = 0; i < lines.Length; i++)
			{
				yield return (f, i + 1, lines[i]);
			}
		}
	}

	[Fact]
	public void EveryDocumentThatSendsTheReaderToTerrainSettingsNamesSomethingThatExists()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string name in SettingsCommandModel.MenuOptions)
		{
			labels.Add(name);
			labels.Add(en["cmd.opt." + name]);
			labels.Add(fr["cmd.opt." + name]);
		}
		labels.Add(en["settings.dlg.more"]);
		labels.Add(fr["settings.dlg.more"]);
		var problems = new List<string>();
		int lines = 0;
		foreach ((string file, int line, string text) in DocLines().Where(l => l.Text.Contains("TerrainSettings")))
		{
			lines++;
			string where = file + ":" + line;
			// a search box: the command opens the list that has one
			if (Regex.IsMatch(text, @"search|recherche|settings list|liste (de tous )?les réglages|liste de tous", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) && !SettingsCommandModel.ListHasSearch)
			{
				problems.Add(where + ": speaks of a search that TerrainSettings does not have");
			}
			// a language: the option exists
			if (Regex.IsMatch(text, @"\b(choose|choisi\w*) (French|le français|le Français)|\bFrench\b.*TerrainSettings|TerrainSettings.*\b(French|French \(|français|Language|Langue)\b", RegexOptions.CultureInvariant) && !SettingsCommandModel.MenuOptions.Contains("Language"))
			{
				problems.Add(where + ": names a language choice that TerrainSettings does not have");
			}
			// every italic word that looks like the name of an option (TextSize, LogLevel ...) is an option of the menu, in English or in the label of French
			foreach (Match m in Regex.Matches(text, @"\*([A-Za-zÀ-ÿ][A-Za-zÀ-ÿ0-9 ,.\-]*)\*", RegexOptions.CultureInvariant))
			{
				string word = m.Groups[1].Value.Trim();
				if (Regex.IsMatch(word, @"^[A-Z][a-z]+([A-Z][a-z]+)+$") && !labels.Contains(word))
				{
					problems.Add(where + ": *" + word + "* is not an option of TerrainSettings");
				}
				if ((word == "Log" || word == "Journal") && !labels.Contains(word))
				{
					problems.Add(where + ": *" + word + "* is not an option of TerrainSettings");
				}
			}
			if (Regex.IsMatch(text, @"TerrainSettings.{0,40}(Log|Journal)", RegexOptions.CultureInvariant))
			{
				Assert.Contains("Log", SettingsCommandModel.MenuOptions);
			}
		}
		Assert.True(lines >= 20, "lines that name TerrainSettings: " + lines);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void NoDocumentGivesTerrainSetAFormTheCommandRefuses()
	{
		var problems = new List<string>();
		int examples = 0;
		foreach ((string file, int line, string text) in DocLines())
		{
			foreach (Match m in Regex.Matches(text, @"`TerrainSet ([A-Za-z][A-Za-z0-9.]*)( ([^`]*))?`", RegexOptions.CultureInvariant))
			{
				string name = m.Groups[1].Value;
				string rest = m.Groups[3].Value;
				if (name.Equals("List", StringComparison.OrdinalIgnoreCase) || name.Equals("Setting", StringComparison.OrdinalIgnoreCase)) continue;
				int eq = name.IndexOf('=');
				examples++;
				if (JobOptions.Find(name) == null)
				{
					problems.Add(file + ":" + line + ": `TerrainSet " + name + "` is not a setting");
				}
			}
			foreach (Match m in Regex.Matches(text, @"`TerrainSet ([A-Za-z][A-Za-z0-9.]*)=([^`]*)`", RegexOptions.CultureInvariant))
			{
				examples++;
				if (JobOptions.Find(m.Groups[1].Value) == null)
				{
					problems.Add(file + ":" + line + ": `TerrainSet " + m.Groups[1].Value + "=...` is not a setting");
				}
			}
		}
		Assert.True(examples >= 6, "TerrainSet examples: " + examples);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}
}
