using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>F4, F8, F9, F10, F13, F17, F18: the manual, the release notes and the strings say what the product is and does today; every count in them is computed here, never typed from memory.</summary>
[Collection("Localization")]
public sealed class ManualNotesAndStringsTests
{
	private static string Read(string rel)
	{
		return File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar)));
	}

	private static string Fmt(int n)
	{
		return n.ToString("N0", CultureInfo.InvariantCulture);
	}

	// ---- F8: counts computed ------------------------------------------------------------------------------

	[Fact]
	public void TheCountsOfTheSettingsInTheManualAreComputedFromTheCatalogue()
	{
		string raw = Read("src/Terra.Core/Terra.Manual.Manual.en.md");
		string rawFr = Read("src/Terra.Core/Terra.Manual.Manual.fr.md");
		Assert.DoesNotMatch(@"\b264 settings", raw);
		Assert.DoesNotMatch(@"\b83 settings", raw);
		Assert.DoesNotMatch(@"\b264 réglages", rawFr);
		Assert.DoesNotMatch(@"les 83 réglages", rawFr);
		Assert.Contains("{{count.settings}} settings", raw);
		Assert.Contains("{{count.style}} settings", raw);
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.DoesNotContain("{{count.", md);
			string all = SettingsCatalog.All.Count.ToString(CultureInfo.InvariantCulture);
			string style = SettingsCatalog.ForSection(ModelSection.Style).Count().ToString(CultureInfo.InvariantCulture);
			Assert.Contains(all + (lang == "en" ? " settings" : " réglages"), md);
			Assert.Contains(style + (lang == "en" ? " settings" : " réglages"), md);
		}
		// every number written next to the word "settings" in the manual comes from a placeholder, not from memory
		foreach (Match m in Regex.Matches(raw, @"(\d{2,}[\d,]*) settings"))
		{
			Assert.Fail("a typed count of settings in the manual: " + m.Value);
		}
	}

	[Fact]
	public void TheCountsInTheReleaseNotesAreComputedFromTheModules()
	{
		string en = ReleaseNotes.Text;
		string fr = ReleaseNotes.TextFor("fr");
		Terra.AnyPlace.Provider[] providers = ProviderRegistry.All.ToArray();
		int countries = providers.SelectMany(p => p.Countries).Where(c => c != "XX").Distinct(StringComparer.Ordinal).Count();
		Assert.Contains(providers.Length + " providers in " + countries + " countries", en);
		Assert.Contains(providers.Length + " fournisseurs dans " + countries + " pays", fr);
		int materials = Terra.Materials.MaterialLibrary.All.Count;
		Assert.Contains(materials + " physically based materials", en);
		Assert.Contains(materials + " matériaux physiques", fr);
		int skies = Terra.Materials.SkyLibrary.All.Count;
		Assert.Contains(skies + " skies", en);
		Assert.Contains(skies + " ciels", fr);
		Assert.Contains(Terra.Flora.SpeciesLibrary.All.Count + " tree species", en);
		Assert.Contains(Terra.Flora.SpeciesLibrary.All.Count + " espèces d'arbres", fr);
		Assert.Contains(Terra.Flora.GrassLibrary.All.Count + " grasses", en);
		Assert.Contains(Terra.Flora.GrassLibrary.All.Count + " graminées", fr);
		int plants = Terra.Plants.PlantLibrary.Count;
		Assert.InRange(plants, 3250, 3750);
		Assert.Contains("about 3,500 plants", en);
		Assert.Contains("environ 3 500 plantes", fr);
		var paths = SettingsCatalog.All.Select(s => s.Path).ToList();
		foreach ((string prefix, int n, string enWord, string frWord) in new[] { ("Sun.", paths.Count(p => p.StartsWith("Sun.", StringComparison.Ordinal)), "new settings `Sun.*`", "nouveaux réglages `Sun.*`"), ("Env.", paths.Count(p => p.StartsWith("Env.", StringComparison.Ordinal)), "new settings `Env.*`", "nouveaux réglages `Env.*`"), ("Intent.", paths.Count(p => p.StartsWith("Intent.", StringComparison.Ordinal)), "new settings `Intent.*`", "nouveaux réglages `Intent.*`") })
		{
			Assert.Contains(n + " " + enWord, en);
			Assert.Contains(n + " " + frWord, fr);
		}
		int place = paths.Count(p => p.StartsWith("Place.", StringComparison.Ordinal));
		Assert.Equal(8, place);
		Assert.Contains("Eight new settings under `Place`", en);
		Assert.Contains("Huit nouveaux réglages sous `Place`", fr);
		int materialSettings = paths.Count(p => p.StartsWith("Materials.", StringComparison.Ordinal));
		Assert.Contains(materialSettings + " new settings under Colours and shading > Materials and sky", en);
		Assert.Contains(materialSettings + " nouveaux réglages sous Couleurs et ombrage > Matériaux et ciel", fr);
		Assert.Contains(Terra.Plants.PlantsSettingsCatalog.All.Count + " new settings (Garden planner)", en);
		Assert.Contains(Terra.Plants.PlantsSettingsCatalog.All.Count + " nouveaux réglages (Planificateur de jardin)", fr);
	}

	// ---- F9: release notes ---------------------------------------------------------------------------------

	[Fact]
	public void TheReleaseNotesAreSectionedByVersionInBothLanguagesAndTheCommandShowsThem()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			var sections = ReleaseNotes.Sections(lang);
			Assert.True(sections.Count >= 10, lang + ": " + sections.Count);
			Assert.All(sections, s => Assert.Matches(@"^\d+\.\d+\.\d+", s.Key));
			var versions = ReleaseNotes.Versions(lang);
			Assert.Equal(new[] { ProductInfo.Version, "1.0.1", "1.0.0" }, versions.ToArray());
			Assert.Contains("TerrainRenderImage", ReleaseNotes.ForVersion("1.0.1", lang));
			Assert.Contains("TerrainCity", ReleaseNotes.ForVersion("1.0.1", lang));
			Assert.Contains("Where?", ReleaseNotes.ForVersion(ProductInfo.Version, "en").Replace("Où ?", "Where?"));
			Assert.DoesNotContain("TerrainCity", ReleaseNotes.ForVersion("1.0.0", lang));
			Assert.DoesNotContain("TerrainRenderImage", ReleaseNotes.ForVersion("1.0.0", lang));
		}
		// the same sections in the same order in both languages
		Assert.Equal(ReleaseNotes.Sections("en").Select(s => ReleaseNotes.VersionOf(s.Key)), ReleaseNotes.Sections("fr").Select(s => ReleaseNotes.VersionOf(s.Key)));
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainReleaseNotes.cs");
		Assert.DoesNotContain("\"1.0.0\"", cmd);
		Assert.Contains("ProductVersion.Short", cmd);
		Assert.Contains("ReleaseNotes.Versions(", cmd);
	}

	[Fact]
	public void OneVersionSourceIsUsedWhereTheUserSeesTheVersion()
	{
		string props = Read("Directory.Build.props");
		string v = Regex.Match(props, @"<Version>([^<]+)</Version>").Groups[1].Value;
		Assert.Equal(v, ProductInfo.Version);
		foreach (string f in new[] { "TerrainAbout.cs", "Help.cs", "TerrainSelfTest.cs", "TerraPlugin.cs", "TerrainReleaseNotes.cs" })
		{
			string text = Read("src/Terra.Plugin/Terra.Plugin/" + f);
			Assert.DoesNotContain("\"1.0.0\"", text);
			Assert.DoesNotContain("working title", text);
		}
		Assert.DoesNotContain("working title", Read("src/Terra.Plugin/Properties/AssemblyInfo.cs"));
		Assert.DoesNotContain("working title", Read("src/Terra.Install/TerrainManifest.cs"));
	}

	// ---- F4, F10, F13, F18: the manual ------------------------------------------------------------------------

	[Fact]
	public void TheIntentChapterSaysWhatTheCodeDoes()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Read("src/Terra.Intent/Terra.Intent.Manual." + lang + ".md");
			Assert.DoesNotMatch(@"not built yet|pas encore construits", md);
			Assert.Contains("TerrainReport", md);
			Assert.Contains("TerrainGarden", md);
		}
		string notes = ReleaseNotes.Text + ReleaseNotes.TextFor("fr");
		Assert.DoesNotContain("modules still being built", notes);
		Assert.DoesNotContain("pas encore disponible", ReleaseNotes.TextFor("fr"));
		// the host really opens those windows
		// the macros are in TerrainMacros (the words layer) and the host runs them with ScriptLauncher.Defer
		string host = Read("src/Terra.Plugin/Terra.Plugin/IntentHosts.cs") + Read("src/Terra.Intent/OpsTerrain.cs");
		Assert.Contains("_TerrainReport", host);
		Assert.Contains("_TerrainGarden", host);
		Assert.Contains("_TerrainRenderImage", host);
	}

	[Fact]
	public void TheCommandsTableIsOneTableAndListsEveryCommandOfThePluginInBothLanguages()
	{
		string src = Path.Combine(RepoRoot.Path, "src/Terra.Plugin/Terra.Plugin");
		var commands = Directory.GetFiles(src, "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), "EnglishName => \"(Terrain\\w*)\"").Cast<Match>().Select(m => m.Groups[1].Value)).Distinct().ToList();
		Assert.True(commands.Count >= 65, "commands: " + commands.Count);
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Read("src/Terra.Core/Terra.Manual.Manual." + lang + ".md");
			int at = md.IndexOf("{#commands}", StringComparison.Ordinal);
			int end = md.IndexOf("\n## ", at, StringComparison.Ordinal);
			string section = md.Substring(at, end - at);
			var listed = Regex.Matches(section, @"^\| `(Terrain\w*)`", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
			foreach (string c in commands)
			{
				Assert.True(listed.Contains(c) || Regex.IsMatch(section, @"`" + c + @"`"), lang + ": " + c + " is not in the Commands section");
			}
			// the rows of the Sun commands are in the table, not stranded after the materials limits
			Assert.Contains("| `TerrainSun` |", section);
			Assert.Contains("| `TerrainSunSeries` |", section);
			string rest = md.Substring(end);
			Assert.DoesNotMatch(@"(?m)^\| `TerrainSun(Study|Series)?` \|", rest);
			// developer tools sit in their own small table
			Assert.Contains("{#commands-tools}", section);
			Assert.DoesNotMatch(@"(?m)^\| `TerrainKnownAnswer` \|", section.Substring(0, section.IndexOf("{#commands-tools}", StringComparison.Ordinal)));
		}
	}

	[Fact]
	public void TheFrenchManualUsesTheDecimalCommaForNumbersAndKeepsVersionNumbers()
	{
		string fr = Regex.Replace(Read("src/Terra.Core/Terra.Manual.Manual.fr.md"), "`[^`]*`", "");
		var bad = new List<string>();
		foreach (Match m in Regex.Matches(fr, @"(?<![\w.])\d+\.\d+(?![\w.])"))
		{
			string before = fr.Substring(Math.Max(0, m.Index - 14), Math.Min(14, m.Index));
			if (!Regex.IsMatch(before, @"(LAS|Etalab|CC0|CityJSON|glTF|formats?|à|\d\.\d[-–])\s*$"))
			{
				bad.Add(before + m.Value);
			}
		}
		Assert.True(bad.Count == 0, "decimal points in the French manual: " + string.Join(" | ", bad));
		foreach (string f in Directory.GetFiles(Path.Combine(RepoRoot.Path, "src"), "Terra.*.Manual.fr.md", SearchOption.AllDirectories).Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)))
		{
			string t = Regex.Replace(File.ReadAllText(f), "`[^`]*`", "");
			Assert.DoesNotMatch(@"(?<![\w.])\d+\.\d+ (m|cm|mm|km|%)\b", t);
		}
	}

	[Fact]
	public void TheTroubleshootingChapterCoversTheFirstMessagesAndEveryCodeItNamesExists()
	{
		var en = Localization.Table("en");
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Read("src/Terra.Core/Terra.Manual.Manual." + lang + ".md");
			int at = md.IndexOf("{#troubleshooting-messages}", StringComparison.Ordinal);
			Assert.True(at > 0);
			int end = md.IndexOf("{#troubleshooting-more}", at, StringComparison.Ordinal);
			string table = md.Substring(at, end - at);
			var codes = Regex.Matches(table, @"(?m)^\| ([EWI]\d+(?: / [EWI]\d+)?) \|").Cast<Match>().SelectMany(m => m.Groups[1].Value.Split('/')).Select(c => c.Trim()).ToList();
			Assert.True(codes.Count >= 25, lang + ": " + codes.Count);
			foreach (string code in codes)
			{
				Assert.True(en.ContainsKey("msg." + code + ".text") || en.ContainsKey("msg." + code + ".en"), code + " is not a message of the product");
			}
			foreach (string must in new[] { "E201", "E1040", "E1050", "E1051", "W1046", "W1087", "E1099", "Place.Crs" })
			{
				Assert.Contains(must, table);
			}
			Assert.Contains("TerrainAbout", table);
			Assert.Contains(".terrajob", table);
		}
	}

	// ---- F17: plurals, terms, labels -----------------------------------------------------------------------------

	[Theory]
	[InlineData("1 file(s)", false, "1 file")]
	[InlineData("3 file(s)", false, "3 files")]
	[InlineData("0 file(s)", false, "0 files")]
	[InlineData("0 fichier(s)", true, "0 fichier")]
	[InlineData("1,5 fichier(s)", true, "1,5 fichier")]
	[InlineData("2 fichier(s)", true, "2 fichiers")]
	[InlineData("1,234 file(s)", false, "1,234 files")]
	[InlineData("5 matériau(x)", true, "5 matériaux")]
	[InlineData("1 matériau(x)", true, "1 matériau")]
	[InlineData("The photo(s) do not overlap", false, "The photos do not overlap")]
	[InlineData("2 files, 1 tile(s), 4 seam(s)", false, "2 files, 1 tile, 4 seams")]
	public void PluralsFollowTheNearestNumber(string text, bool french, string expected)
	{
		Assert.Equal(expected, Plurals.Resolve(text, french));
	}

	[Fact]
	public void NoMessageOrStringShowsAnUnresolvedPluralMark()
	{
		bool was = Localization.French;
		try
		{
			foreach (bool french in new[] { false, true })
			{
				Localization.French = french;
				foreach (string key in Localization.Keys.Where(k => !k.StartsWith("msg.", StringComparison.Ordinal) || k.EndsWith(".text", StringComparison.Ordinal)))
				{
					string t = Localization.T(key);
					if (!Plurals.HasMark(t)) continue;
					int n = Regex.Matches(t, @"\{(\d+)").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(-1).Max() + 1;
					foreach (int value in new[] { 1, 5 })
					{
						object[] args = Enumerable.Repeat((object)value, Math.Max(n, 1)).ToArray();
						string shown = Localization.F(key, args);
						Assert.DoesNotContain("(s)", shown);
						Assert.DoesNotContain("(x)", shown);
					}
				}
			}
		}
		finally
		{
			Localization.French = was;
		}
		// a message from the code is settled when it is shown
		Msg m2 = new Msg("I1090", Severity.Info, "Scene exported: 1 file(s), 3 triangle(s), 1 material(s).", "", "");
		Localization.French = false;
		Assert.Contains("1 file, 3 triangles, 1 material.", m2.ToString());
		Localization.French = true;
		try
		{
			Assert.Contains("1 fichier, 3 triangles, 1 matériau.", m2.ToString());
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void EveryMovedCommandTextFormatsInBothLanguages()
	{
		bool was = Localization.French;
		int formatted = 0;
		try
		{
			foreach (bool french in new[] { false, true })
			{
				Localization.French = french;
				foreach (string key in Localization.Keys.Where(k => k.StartsWith("cmd.", StringComparison.Ordinal)))
				{
					string template = Localization.T(key);
					int n = Regex.Matches(template.Replace("{{", "").Replace("}}", ""), @"\{(\d+)").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(-1).Max() + 1;
					object[] args = Enumerable.Range(0, n).Select(i => (object)(i + 1.5)).ToArray();
					string shown = Localization.F(key, args);
					Assert.DoesNotContain("{0", shown.Replace("{{", ""));
					formatted++;
				}
			}
		}
		finally
		{
			Localization.French = was;
		}
		Assert.True(formatted > 500, "formatted: " + formatted);
	}

	[Fact]
	public void FrenchSaysPlugInWhereEnglishDoesAndTheLabelsExplainTheErrorBound()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string key in en.Keys.Where(k => !k.EndsWith(".en") && !k.Contains(".fixen")))
		{
			if (en[key].Contains("plug-in"))
			{
				Assert.False(Regex.IsMatch(fr[key], @"\b[Ll]e module\b|\b[Dd]u module\b|\bce module\b"), key + ": " + fr[key]);
			}
		}
		foreach (string key in new[] { "maxerr", "err.mode", "err.percent", "zones.err" })
		{
			Assert.DoesNotMatch(@"\be\b", en[key]);
			Assert.DoesNotMatch(@"\be\b", fr[key]);
		}
		foreach (string key in new[] { "opt.Surface.FaceBudget", "opt.Texture.TextureFormat", "opt.Texture.MaxTotalPixels", "opt.Origin.RotationDeg" })
		{
			Assert.NotEqual(en[key], fr[key]);
		}
	}
}
