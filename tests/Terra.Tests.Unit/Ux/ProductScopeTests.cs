using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// R2: the first things a person reads (the opening of the manual and of the guides, the About lines, the plug-in and package descriptions) say what the product is: a terrain builder for any place on Earth with LiDAR.
/// They never present one provider or one country (IGN, France, Lambert-93) as its scope. A chapter or a line that is labelled as an example or as France only may name them (the tests below only look at the intro level).
/// </summary>
[Collection("Localization")]
public sealed class ProductScopeTests
{
	/// <summary>The words that make a text national.</summary>
	private static readonly Regex National = new Regex(@"\bIGN\b|\bFrance\b|Lambert|IGN69|RGF93|Géoplateforme|Geoplateforme|\bLiDAR HD\b", RegexOptions.CultureInvariant);

	internal static bool PresentsANationalScope(string text) => National.IsMatch(text);

	private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar)));

	/// <summary>The paragraph that follows the first heading of a markdown text.</summary>
	internal static string FirstParagraph(string markdown)
	{
		string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
		int i = 0;
		while (i < lines.Length && !lines[i].StartsWith("# ", StringComparison.Ordinal)) i++;
		i++;
		while (i < lines.Length && lines[i].Trim().Length == 0) i++;
		var para = new List<string>();
		while (i < lines.Length && lines[i].Trim().Length > 0) para.Add(lines[i++]);
		return string.Join(" ", para);
	}

	/// <summary>The text of a second-level section of a markdown manual, from its heading to the next heading of that level.</summary>
	internal static string Section(string markdown, string id)
	{
		int at = markdown.IndexOf("{#" + id + "}", StringComparison.Ordinal);
		Assert.True(at >= 0, "section " + id);
		int end = markdown.IndexOf("\n## ", at, StringComparison.Ordinal);
		return markdown.Substring(at, (end < 0 ? markdown.Length : end) - at);
	}

	[Fact]
	public void TheManualOpensWithAnyPlaceOnEarthAndNamesNoProviderAsItsScope()
	{
		string en = FirstParagraph(Manual.Markdown("en"));
		string fr = FirstParagraph(Manual.Markdown("fr"));
		Assert.Contains("LiDAR point clouds", en);
		Assert.Contains("of any place on Earth", en);
		Assert.Contains("nuages de points LiDAR", fr);
		Assert.Contains("n'importe quel lieu de la Terre", fr);
		// IGN may be named, but only as one optional provider among others
		Assert.Contains("one optional data provider among others", en);
		Assert.Contains("fournisseur de données facultatif parmi d'autres", fr);
		Assert.DoesNotContain("turns IGN", en);
		Assert.DoesNotContain("IGN LiDAR HD elevation tiles", en);
		Assert.DoesNotContain("dalles d'altitude IGN", fr);
		// ... and the sentence that says what the product builds names no national grid or height system
		string firstSentenceEn = en.Substring(0, en.IndexOf(". ", StringComparison.Ordinal));
		string firstSentenceFr = fr.Substring(0, fr.IndexOf(" : ", StringComparison.Ordinal));
		Assert.False(PresentsANationalScope(firstSentenceEn), firstSentenceEn);
		Assert.False(PresentsANationalScope(firstSentenceFr), firstSentenceFr);
	}

	[Theory]
	[InlineData("en")]
	[InlineData("fr")]
	public void TheIntroLevelPartsOfTheManualNameNoCountryOrProvider(string lang)
	{
		string md = Manual.Markdown(lang);
		// the opening paragraph (checked above for what it says), the Start here section, the Quick start section, the Any place on Earth chapter's first paragraph
		foreach (string id in new[] { "start-here", "quick-start" })
		{
			string section = Section(md, id);
			Assert.False(PresentsANationalScope(section), id + " (" + lang + "): " + National.Match(section).Value);
		}
		// the credits chapter says the credit is the one of the data you load; the IGN credit is named as the credit of the tutorial's example tile
		string credits = Section(md, "credits");
		string first = credits.Split((char)10).Skip(1).First(l => l.Trim().Length > 0 && !l.StartsWith("##", StringComparison.Ordinal));
		Assert.DoesNotMatch(@"^(Elevation data: IGN|Données d'altitude : IGN)", first);
		Assert.Contains(lang == "fr" ? "dalle d'exemple du tutoriel" : "example tile of the tutorial", first);
		// the command table names no national system in the description of a command that works anywhere
		foreach (string line in md.Split('\n').Where(l => l.StartsWith("| `TerrainHeights` |", StringComparison.Ordinal) || l.StartsWith("| `TerrainProbe` |", StringComparison.Ordinal)))
		{
			Assert.False(PresentsANationalScope(line), line);
		}
		// TerrainProbe reports in the coordinate system of the model, not in a national grid
		Assert.DoesNotMatch(@"`TerrainProbe` (reports|indique)[^\n]*(Lambert|IGN69)", md);
	}

	[Fact]
	public void TheDescriptionsOfThePackageAndThePlugInAreForAnyPlaceOnEarth()
	{
		string description = Terra.Install.TerrainManifest.For("1.2.0").Description;
		Assert.Contains("for any place on Earth", description);
		Assert.False(PresentsANationalScope(description), description);
		// the manifest and the readme that ship at the root of the offline package
		string manifest = Read("docs/recovered_1.0.0/manifest.yml");
		string manifestDescription = manifest.Substring(manifest.IndexOf("description:", StringComparison.Ordinal), manifest.IndexOf("url:", StringComparison.Ordinal) - manifest.IndexOf("description:", StringComparison.Ordinal));
		Assert.Contains("for any place on Earth", manifestDescription);
		Assert.False(PresentsANationalScope(manifestDescription), manifestDescription);
		string keywords = manifest.Substring(manifest.IndexOf("keywords:", StringComparison.Ordinal));
		Assert.DoesNotContain("- ign", keywords);
		string readme = FirstParagraph(Read("docs/recovered_1.0.0/README.md"));
		Assert.Contains("any place on Earth", readme);
		Assert.False(PresentsANationalScope(readme), readme);
		// the Grasshopper components' description and the About lines
		Assert.False(PresentsANationalScope(Read("src/Terra.Gh/Terra.Gh/TerraGhInfo.cs")));
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string key in en.Keys.Where(k => k.StartsWith("cmd.TerrainAbout.", StringComparison.Ordinal)))
		{
			Assert.False(PresentsANationalScope(en[key]), key + ": " + en[key]);
			Assert.False(PresentsANationalScope(fr[key]), key + ": " + fr[key]);
		}
		Assert.False(PresentsANationalScope(Read("src/Terra.Plugin/Properties/AssemblyInfo.cs")));
	}

	[Fact]
	public void TheFirstParagraphOfEveryGuideInDocsNamesNoCountryOrProviderAsTheScope()
	{
		int files = 0;
		foreach (string f in Directory.GetFiles(Path.Combine(RepoRoot.Path, "docs"), "*.md", SearchOption.TopDirectoryOnly))
		{
			files++;
			string first = FirstParagraph(File.ReadAllText(f));
			Assert.False(PresentsANationalScope(first), Path.GetFileName(f) + ": " + first);
		}
		Assert.True(files >= 20, "docs/*.md: " + files);
		// the easy guides name the national helper only in the rows that say it is optional and for France only
		foreach (string rel in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(rel);
			foreach (string line in text.Split('\n').Where(l => National.IsMatch(l) && l.StartsWith("|", StringComparison.Ordinal)))
			{
				Assert.Matches(@"France|Frankreich|métropolitaine", line);
			}
		}
	}

	[Fact]
	public void TheDetectorFindsANationalScopeAndLetsAnyPlaceTextsThrough()
	{
		Assert.True(PresentsANationalScope("Terrain Builder turns IGN LiDAR HD elevation tiles into terrain"));
		Assert.True(PresentsANationalScope("coordinates in Lambert-93"));
		Assert.True(PresentsANationalScope("the altitude IGN69"));
		Assert.False(PresentsANationalScope("builds terrain from LiDAR point clouds of any place on Earth, in English and French"));
		Assert.Equal("Intro line one and two.", FirstParagraph("# Title\n\nIntro line one\nand two.\n\n## Next"));
	}
}
