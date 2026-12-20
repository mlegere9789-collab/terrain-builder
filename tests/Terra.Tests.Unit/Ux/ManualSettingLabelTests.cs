using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// R3: the manual quotes a setting by the label the product shows. The troubleshooting table once said "Treat warnings as" while the catalogue (and so the settings search and the wizard) says "What a warning does".
/// Now the manual writes <c>*{{label:Audit.WarnPolicy}}*</c>, which is replaced by the catalogue label of the language of the manual, so the two cannot differ;
/// <c>{{text:key}}</c> does the same for the text of a window control that has a string-table key. These tests keep it that way, in English and in French, for the core manual and every module chapter.
/// </summary>
[Collection("Localization")]
public sealed class ManualSettingLabelTests
{
	/// <summary>"*Label* (setting `Path`)" (the label, up to 60 characters of words, then the path) and "setting *Label*, `Path`".</summary>
	private static readonly Regex LabelThenPath = new Regex(@"\*([^*\n]+)\*[^*\n|]{0,60}?\((?:setting|réglage) `([A-Za-z0-9_.]+)`\)", RegexOptions.CultureInvariant);

	private static readonly Regex SettingThenLabel = new Regex(@"(?:setting|réglage) \*([^*\n]+)\*,\s*`([A-Za-z0-9_.]+)`", RegexOptions.CultureInvariant);

	private static IEnumerable<(string Path, string Label, bool Raw)> Quotes(string text)
	{
		foreach (Match m in LabelThenPath.Matches(text)) yield return (m.Groups[2].Value, m.Groups[1].Value, false);
		foreach (Match m in SettingThenLabel.Matches(text)) yield return (m.Groups[2].Value, m.Groups[1].Value, false);
	}

	private static IEnumerable<(string File, string Lang, string Text)> RawManuals()
	{
		string src = Path.Combine(RepoRoot.Path, "src");
		foreach (string f in Directory.GetFiles(src, "*.Manual.*.md", SearchOption.AllDirectories))
		{
			if (f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
			string name = Path.GetFileName(f);
			string lang = name.EndsWith(".fr.md", StringComparison.Ordinal) ? "fr" : "en";
			yield return (Path.GetRelativePath(RepoRoot.Path, f).Replace('\\', '/'), lang, File.ReadAllText(f));
		}
	}

	[Theory]
	[InlineData("en")]
	[InlineData("fr")]
	public void EverySettingLabelTheManualQuotesIsTheLabelOfTheCatalogue(string lang)
	{
		string md = Manual.Markdown(lang);
		int quotes = 0;
		var problems = new List<string>();
		foreach (var (path, label, _) in Quotes(md))
		{
			quotes++;
			SettingEntry entry = SettingsCatalog.Find(path);
			if (entry == null) { problems.Add("the manual names the setting " + path + " which is not in the catalogue"); continue; }
			string expected = lang == "fr" ? entry.LabelFr : entry.LabelEn;
			if (label != expected) problems.Add(path + ": the manual says \"" + label + "\", the catalogue says \"" + expected + "\"");
		}
		Assert.True(quotes >= 4, "quoted setting labels found: " + quotes);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void TheWarningPolicyIsCalledWhatTheCatalogueCallsIt()
	{
		string en = Manual.Markdown("en");
		string fr = Manual.Markdown("fr");
		Assert.Contains("*What a warning does* (setting `Audit.WarnPolicy`)", en);
		Assert.Contains("*Effet d'un avertissement* (réglage `Audit.WarnPolicy`)", fr);
		Assert.DoesNotContain("Treat warnings as", en);
		Assert.DoesNotContain("Traiter les avertissements comme", fr);
		Assert.Equal("What a warning does", SettingsCatalog.Find("Audit.WarnPolicy").LabelEn);
		Assert.Equal("Effet d'un avertissement", SettingsCatalog.Find("Audit.WarnPolicy").LabelFr);
	}

	[Fact]
	public void TheManualSourcesUsePlaceholdersForEveryQuotedSettingLabelAndNoPlaceholderIsLeftOver()
	{
		int sources = 0, placeholders = 0;
		var problems = new List<string>();
		foreach (var (file, lang, text) in RawManuals())
		{
			sources++;
			foreach (var (path, label, _) in Quotes(text))
			{
				if (!Regex.IsMatch(label, @"^\{\{(label|text):[A-Za-z0-9_.]+\}\}$"))
					problems.Add(file + ": the label of " + path + " is typed (\"" + label + "\"); write it as {{label:" + path + "}}");
				else if (label != "{{label:" + path + "}}")
					problems.Add(file + ": the placeholder " + label + " is not the label of " + path);
				else
					placeholders++;
			}
		}
		Assert.True(sources >= 8, "manual sources: " + sources);
		Assert.True(placeholders >= 8, "label placeholders in the sources: " + placeholders);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.DoesNotContain("{{label:", md);
			Assert.DoesNotContain("{{text:", md);
			Assert.DoesNotContain("{{count.", md);
			Assert.DoesNotContain("{{network-statement}}", md);
		}
	}

	[Fact]
	public void EveryPlaceholderTheSourcesUseNamesAnExistingSettingOrString()
	{
		int n = 0;
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (var (file, lang, text) in RawManuals())
		{
			foreach (Match m in Regex.Matches(text, @"\{\{(label|text):([A-Za-z0-9_.]+)\}\}"))
			{
				n++;
				string name = m.Groups[2].Value;
				if (m.Groups[1].Value == "label")
				{
					SettingEntry e = SettingsCatalog.Find(name);
					Assert.True(e != null, file + ": no setting " + name);
					Assert.True(e.LabelEn.Length > 0 && e.LabelFr.Length > 0, name + ": label in both languages");
				}
				else
				{
					Assert.True(en.ContainsKey(name) && en[name].Length > 0, file + ": no English string " + name);
					Assert.True(fr.ContainsKey(name) && fr[name].Length > 0, file + ": no French string " + name);
				}
			}
		}
		Assert.True(n >= 8, "placeholders: " + n);
	}

	[Fact]
	public void LabelsReplacesTheTokensInTheLanguageOfTheManualAndLeavesUnknownOnesAlone()
	{
		Assert.Equal("a *What a warning does* b", Manual.Labels("a *{{label:Audit.WarnPolicy}}* b", "en"));
		Assert.Equal("a *Effet d'un avertissement* b", Manual.Labels("a *{{label:Audit.WarnPolicy}}* b", "fr"));
		Assert.Equal(Localization.Table("en")["env.opt.OnlineConsent"], Manual.Labels("{{text:env.opt.OnlineConsent}}", "en"));
		Assert.Equal(Localization.Table("fr")["env.opt.OnlineConsent"], Manual.Labels("{{text:env.opt.OnlineConsent}}", "fr"));
		Assert.Equal("{{label:No.Such}} {{text:no.such}}", Manual.Labels("{{label:No.Such}} {{text:no.such}}", "en"));
		Assert.Equal("nothing to do", Manual.Labels("nothing to do", "en"));
		// the guard itself sees a typed label, in either order
		Assert.Single(Quotes("see *Treat warnings as* (setting `Audit.WarnPolicy`)"));
		Assert.Single(Quotes("(setting *Zoom to the result after a build*, `Document.ZoomAfterBuild`, on by default)"));
		Assert.Empty(Quotes("a *note* about `Audit.WarnPolicy` with no setting words"));
	}
}
