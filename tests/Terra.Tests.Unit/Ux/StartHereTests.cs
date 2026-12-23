using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Env;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// The START HERE / Easy Guide (docs/START_HERE.md and docs/START_HERE.fr.md): every step id, command, setting path, message code, host and provider it names exists in the product;
/// the English and French guides have the same structure; no country is claimed as a default; the guide is honest about Rhino; and it ships at the package root and is the first topic of the manual.
/// </summary>
[Collection("Localization")]
public sealed class StartHereTests
{
	private static readonly string[] Langs = { "en", "fr" };

	private static string Read(string rel)
	{
		return File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar))).Replace('\u00a0', ' ');   // the French guides use no-break spaces before : ; ? ! (fix round V); these tests look for the words, not for the kind of space
	}

	private static string Guide(string lang)
	{
		return Read(lang == "fr" ? "docs/START_HERE.fr.md" : "docs/START_HERE.md");
	}

	private static List<(int Level, string Text)> Headings(string md)
	{
		return Regex.Matches(md, @"^(#{1,6}) (.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant).Cast<Match>().Select(m => (m.Groups[1].Length, m.Groups[2].Value)).ToList();
	}

	private static List<string> CodeTokens(string md)
	{
		return Regex.Matches(md, @"`([^`\r\n]+)`").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
	}

	private const string StepPattern = @"\b(CO|AP|FL|MA|SU|CY|FG|IN|PL|EV|RN)-(\d+)\b";

	private static List<string> StepIds(string md)
	{
		return Regex.Matches(md, StepPattern, RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Value).ToList();
	}

	private static HashSet<string> VerificationSteps()
	{
		return new HashSet<string>(Regex.Matches(Read("docs/RHINO_VERIFICATION.md"), @"^### ([A-Z]{2}-\d+)\. ", RegexOptions.Multiline | RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Groups[1].Value));
	}

	/// <summary>The commands of the Rhino layer, read from the source of the plug-in (the plug-in project is not compiled by the test project).</summary>
	private static SortedSet<string> PluginCommands()
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string file in SourceTree.Files("src/Terra.Plugin"))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(file), "EnglishName\\s*(?:=>|\\{\\s*get\\s*\\{\\s*return)\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant))
			{
				set.Add(m.Groups[1].Value);
			}
		}
		return set;
	}

	private static List<string> CommandTokens(string md)
	{
		return CodeTokens(md).Select(t => Regex.Match(t, @"^-?_?(Terrain[A-Za-z]*)$", RegexOptions.CultureInvariant)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
	}

	private static List<string> SettingTokens(string md)
	{
		return CodeTokens(md).Select(t => Regex.Match(t, @"^([A-Z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)+)(?:=.*)?$", RegexOptions.CultureInvariant)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
	}

	private static List<string> CodesIn(string md)
	{
		return Regex.Matches(md, @"\b[EWI]\d{3,4}\b", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Value).ToList();
	}

	// ---- both languages say the same thing ----------------------------------------------------------------------

	[Fact]
	public void BothGuidesExistWithTheSameHeadingsStepsCommandsCodesAndTables()
	{
		string en = Guide("en");
		string fr = Guide("fr");
		var he = Headings(en);
		var hf = Headings(fr);
		Assert.True(he.Count >= 25, "headings: " + he.Count);
		Assert.Equal(he.Count, hf.Count);
		Assert.Equal(he.Select(h => h.Level), hf.Select(h => h.Level));
		Assert.Single(he.Where(h => h.Level == 1));
		Assert.Equal(15, he.Count(h => h.Level == 2));
		for (int i = 1; i <= 15; i++)
		{
			Assert.StartsWith(i.ToString(CultureInfo.InvariantCulture) + ". ", he.Where(h => h.Level == 2).ElementAt(i - 1).Text);
			Assert.StartsWith(i.ToString(CultureInfo.InvariantCulture) + ". ", hf.Where(h => h.Level == 2).ElementAt(i - 1).Text);
		}
		Assert.Equal(StepIds(en).OrderBy(x => x, StringComparer.Ordinal), StepIds(fr).OrderBy(x => x, StringComparer.Ordinal));
		Assert.Equal(CommandTokens(en).OrderBy(x => x, StringComparer.Ordinal), CommandTokens(fr).OrderBy(x => x, StringComparer.Ordinal));
		Assert.Equal(CodesIn(en).OrderBy(x => x, StringComparer.Ordinal), CodesIn(fr).OrderBy(x => x, StringComparer.Ordinal));
		Assert.Equal(SettingTokens(en).Distinct().OrderBy(x => x, StringComparer.Ordinal), SettingTokens(fr).Distinct().OrderBy(x => x, StringComparer.Ordinal));
		Assert.Equal(en.Split('\n').Count(l => l.StartsWith("|", StringComparison.Ordinal)), fr.Split('\n').Count(l => l.StartsWith("|", StringComparison.Ordinal)));
		// the guides name each other, and the two master documents they rely on, by the same paths
		Assert.Contains("START_HERE.fr.md", en);
		Assert.Contains("START_HERE.md", fr);
		foreach (string g in new[] { en, fr })
		{
			Assert.Contains("docs/RHINO_VERIFICATION.md", g);
			Assert.Contains("docs/APP_CONTROL.md", g);
			Assert.DoesNotContain("{{", g);
			Assert.DoesNotMatch(@"\]\((?!#)", g); // the manual viewer shows only in-page links: no file links
		}
	}

	// ---- steps of the verification file ---------------------------------------------------------------------------

	[Fact]
	public void EveryStepIdNamedByTheGuideExistsInTheVerificationFileAndRangesRunUpwards()
	{
		HashSet<string> steps = VerificationSteps();
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			List<string> ids = StepIds(md);
			Assert.True(ids.Distinct().Count() >= 50, lang + ": " + ids.Distinct().Count());
			foreach (string id in ids.Distinct())
			{
				Assert.True(steps.Contains(id), lang + ": " + id + " is not a step of docs/RHINO_VERIFICATION.md");
			}
			foreach (Match r in Regex.Matches(md, StepPattern + @" (?:to|à) " + StepPattern, RegexOptions.CultureInvariant))
			{
				Assert.Equal(r.Groups[1].Value, r.Groups[3].Value);
				Assert.True(int.Parse(r.Groups[2].Value, CultureInfo.InvariantCulture) < int.Parse(r.Groups[4].Value, CultureInfo.InvariantCulture), r.Value);
			}
			foreach (string must in new[] { "CO-1", "CO-2", "CO-3", "CO-5", "CO-7", "CO-8", "CO-9", "CO-10", "CO-14", "CO-17", "CO-20", "CO-21", "CO-22", "CO-23", "CO-26", "AP-5", "SU-8" })
			{
				Assert.Contains(must, ids);
			}
		}
	}

	[Fact]
	public void TheDoesRhinoLoadThePlugInStepIsThereAndPointsAtTheAppControlSteps()
	{
		string ver = Read("docs/RHINO_VERIFICATION.md");
		Assert.Contains("### CO-20. Does Rhino load the plug-in?", ver);
		Assert.Contains(Headings(Guide("en")), h => h.Level == 3 && h.Text.EndsWith(" Does Rhino load the plug-in?", StringComparison.Ordinal));
		Assert.Contains(Headings(Guide("fr")), h => h.Level == 3 && h.Text.EndsWith(" Rhino charge-t-il le plug-in ?", StringComparison.Ordinal));
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			int at = md.IndexOf("TerrainAbout", StringComparison.Ordinal);
			Assert.True(at > 0);
			Assert.Matches(@"CO-20\b[^\n]*\n?[^\n]*CO-21[^\n]*CO-22[^\n]*CO-23|CO-20[^\n]*CO-21[^\n]*CO-22[^\n]*CO-23", md.Replace("\r", ""));
			Assert.Contains("TerrainDiagnose", md);
			// the three ways of installing are all there
			Assert.Contains("_PackageManager", md);
			Assert.Contains("_PlugInManager", md);
			Assert.Contains(".rhi", md);
			Assert.Contains(".yak", md);
			Assert.Contains("TerrainBuilder.rhp", md);
		}
	}

	[Fact]
	public void TheTesterSectionNamesTheSmokeTestOfTheVerificationFileInItsOrder()
	{
		string ver = Read("docs/RHINO_VERIFICATION.md");
		int from = ver.IndexOf("## The smoke test", StringComparison.Ordinal);
		int to = ver.IndexOf("## Results sheet", StringComparison.Ordinal);
		Assert.True(from > 0 && to > from);
		List<string> smoke = Regex.Matches(ver.Substring(from, to - from), @"^\| ([A-Z]{2}-\d+) \|", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
		Assert.Equal(10, smoke.Count);
		Assert.Contains("about 40 minutes", ver);
		foreach (string lang in Langs)
		{
			string md = Guide(lang).Replace("\r", "");
			int h = md.IndexOf("### 13.2", StringComparison.Ordinal);
			Assert.True(h > 0, lang);
			Match item = Regex.Match(md.Substring(h), @"^1\. .*$", RegexOptions.Multiline);
			Assert.True(item.Success, lang);
			Assert.Equal(smoke, StepIds(item.Value));
			Assert.Contains("40", item.Value);
			// the guide sends testers to the results sheet and to the "Send back" lines instead of copying them
			Assert.Contains("Send back", md);
			Assert.Contains(lang == "en" ? "results sheet" : "feuille de résultats", md);
		}
	}

	// ---- commands, settings, messages -----------------------------------------------------------------------------

	[Fact]
	public void EveryCommandNamedExistsAndEveryCommandOfThePlugInIsNamedByTheGuide()
	{
		SortedSet<string> commands = PluginCommands();
		Assert.True(commands.Count >= 70, "commands read from the source: " + commands.Count);
		Assert.Contains("Terrain", commands);
		Assert.Contains("TerrainAbout", commands);
		Assert.Contains("TerrainMaterial", commands); // the two commands whose name is a property with a body
		Assert.Contains("TerrainSky", commands);
		foreach (string lang in Langs)
		{
			List<string> named = CommandTokens(Guide(lang));
			foreach (string c in named.Distinct())
			{
				Assert.True(commands.Contains(c), lang + ": `" + c + "` is not a command of the plug-in");
			}
			// nothing can be added to the plug-in without the guide being told about it (the guide is the map of the commands)
			foreach (string c in commands)
			{
				Assert.True(named.Contains(c), lang + ": the command " + c + " is not named in the guide");
			}
		}
		// the four commands for the people who build the plug-in are called as such, and are the ones the manual calls developer tools
		string manual = Read("src/Terra.Core/Terra.Manual.Manual.en.md");
		string tools = manual.Substring(manual.IndexOf("{#commands-tools}", StringComparison.Ordinal));
		foreach (string c in new[] { "TerrainSpike", "TerrainKnownAnswer", "TerrainBenchmark", "TerrainRebuildCompare" })
		{
			Assert.Contains(c, tools);
			foreach (string lang in Langs)
			{
				string md = Guide(lang);
				Match line = Regex.Match(md, @"^\*\*[^\n]*TerrainSpike[^\n]*$", RegexOptions.Multiline);
				Assert.True(line.Success, lang);
				Assert.Contains(c, line.Value);
			}
		}
		foreach (string lang in Langs)
		{
			Match line = Regex.Match(Guide(lang), @"^\*\*[^\n]*TerrainSpike[^\n]*$", RegexOptions.Multiline);
			Assert.Equal(4, CommandTokens(line.Value).Distinct().Count());
		}
	}

	[Fact]
	public void TheGuideNamesTheNetworkAndHelpCommandsAndTheAboutBoxPrintsTheNetworkStatement()
	{
		string about = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainAbout.cs");
		Assert.Contains("NetworkStatement.Short", about);
		string manual = Read("src/Terra.Core/Terra.Manual.Manual.en.md");
		Assert.Contains("{{network-statement}}", manual);
		string manualFr = Read("src/Terra.Core/Terra.Manual.Manual.fr.md");
		Assert.Contains("{{network-statement}}", manualFr);
		// the guide says that both print it, and the manual puts it at the end of the troubleshooting chapter
		Assert.True(manual.IndexOf("{{network-statement}}", StringComparison.Ordinal) > manual.IndexOf("{#troubleshooting-more}", StringComparison.Ordinal));
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			Assert.Contains("TerrainAbout", md);
			Assert.Contains("TerrainHelp", md);
		}
	}

	[Fact]
	public void EverySettingPathNamedExistsAndEveryLabelQuotedIsTheLabelOfTheCatalogue()
	{
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			List<string> paths = SettingTokens(md).Distinct().ToList();
			foreach (string required in new[] { "Place.Crs", "Env.OnlineConsent", "Env.OfflineMode", "Intent.LlmEnabled", "Intent.LlmEndpoint", "City.OnlineConsent", "Audit.WarnPolicy", "Surface.MaxError" })
			{
				Assert.Contains(required, paths);
			}
			foreach (string path in paths)
			{
				Assert.True(SettingsCatalog.Find(path) != null, lang + ": `" + path + "` is not a setting");
			}
			foreach (string path in new[] { "Place.Crs", "Audit.WarnPolicy", "Env.OfflineMode", "Intent.LlmEnabled", "City.OnlineConsent" })
			{
				SettingEntry e = SettingsCatalog.Find(path);
				string label = lang == "fr" ? e.LabelFr : e.LabelEn;
				Assert.True(md.Contains("*" + label + "*"), lang + ": the label of " + path + " is not quoted as it is in the catalogue: " + label);
			}
		}
		// "hundreds of settings" (part 10) is true
		Assert.True(SettingsCatalog.All.Count >= 200);
		Assert.Contains("hundreds", Guide("en"));
		Assert.Contains("centaines", Guide("fr"));
	}

	[Fact]
	public void EveryMessageCodeNamedIsAMessageOfTheProductAndTheTableHasTwentyFive()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			foreach (string code in CodesIn(md).Distinct())
			{
				Assert.True(en.ContainsKey("msg." + code + ".text"), lang + ": " + code + " is not a message of the product (English)");
				Assert.True(fr.ContainsKey("msg." + code + ".text"), lang + ": " + code + " has no French text");
			}
			int at = md.IndexOf("| Code |", StringComparison.Ordinal);
			Assert.True(at > 0, lang);
			var rows = md.Substring(at).Split('\n').Skip(2).TakeWhile(l => l.StartsWith("|", StringComparison.Ordinal)).ToList();
			Assert.Equal(25, rows.Count);
			Assert.Equal(25, rows.Select(r => Regex.Match(r, @"^\| ([EWI]\d+) \|").Groups[1].Value).Distinct().Count());
			foreach (string must in new[] { "E201", "E203", "E150", "E140", "W120", "W302", "W305", "E1040", "E1050", "E1051", "W1046", "W1087", "E1099", "E402" })
			{
				Assert.Contains("| " + must + " |", md);
			}
			Assert.Contains("25", md);
		}
	}

	[Fact]
	public void TheSelfTestAndTheOtherWordsTheGuideQuotesAreTheOnesTheProductPrints()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		// the last line of TerrainSelfTest when everything passes comes from its own key (it once printed the first line's format by mistake)
		Assert.Equal("SELF-TEST PASSED", en["cmd.TerrainSelfTest.3"]);
		Assert.Equal("AUTO-TEST RÉUSSI", fr["cmd.TerrainSelfTest.3"]);
		string src = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainSelfTest.cs");
		Assert.Contains("Passed ? Terra.Core.Localization.T(\"cmd.TerrainSelfTest.3\")", src);
		Assert.DoesNotContain("Passed ? Terra.Core.Localization.T(\"cmd.TerrainSelfTest.1\")", src);
		Assert.DoesNotMatch(@"\{\d", en["cmd.TerrainSelfTest.3"]);
		Assert.Contains("SELF-TEST PASSED", Guide("en"));
		Assert.Contains("AUTO-TEST RÉUSSI", Guide("fr"));
		Assert.Equal("VERIFIED", en["panel.badge.verified"]);
		Assert.Equal("VÉRIFIÉ", fr["panel.badge.verified"]);
		// every button or list name written in italics in the guide is the product's own text in that language
		string[] labels =
		{
			"Where?", "Online place search", "Online data", "Reset to recommended", "Fill the gaps (recommended)", "Keep them as holes", "Lower the detail",
			"Add folder...", "Add files...", "Preview", "Build", "Exit", "Cancel", "Find", "Download", "Log"
		};
		foreach (string label in labels)
		{
			var keys = en.Where(kv => !kv.Key.StartsWith("msg.", StringComparison.Ordinal) && kv.Value == label).Select(kv => kv.Key).ToList();
			Assert.True(keys.Count > 0, label + " is not a text of the product");
			Assert.Contains("*" + label + "*", Guide("en"));
			Assert.True(keys.Any(k => fr.ContainsKey(k) && Guide("fr").Contains("*" + fr[k] + "*")), "the French guide does not quote the French text of " + label + " (" + string.Join(" / ", keys.Where(fr.ContainsKey).Select(k => fr[k])) + ")");
		}
		// the three levels of the wizard
		Assert.Contains("Beginner", en["level.tip"]);
		Assert.Contains("Débutant", fr["level.tip"]);
		Assert.Contains("**Beginner**, **Standard**, **Expert**", Guide("en"));
		Assert.Contains("**Débutant**, **Standard**, **Expert**", Guide("fr"));
	}

	[Fact]
	public void TheExamplePlacesTheGuideTypesAreUnderstoodOfflineByThePlaceParser()
	{
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			string say = md.Split('\n').First(l => l.StartsWith(lang == "en" ? "- **Say where.**" : "- **Dire où.**", StringComparison.Ordinal));
			var typed = CodeTokens(say).Where(t => !Regex.IsMatch(t, @"^-?_?Terrain")).ToList();
			Assert.True(typed.Count >= 8, lang + ": " + typed.Count);
			foreach (string t in typed)
			{
				PlaceFix fix;
				Msg error;
				Assert.True(PlaceParser.TryParse(t, out fix, out error), lang + ": the example `" + t + "` is not understood: " + (error == null ? "" : error.Code));
			}
			foreach (string t in new[] { "Bern, Switzerland", "46.95, 7.45" })
			{
				PlaceFix fix;
				Msg error;
				Assert.Contains("`" + t + "`", md);
				Assert.True(PlaceParser.TryParse(t, out fix, out error), t);
			}
		}
	}

	// ---- no country is claimed ----------------------------------------------------------------------------------------

	[Fact]
	public void NoCountryOrCoordinateSystemIsClaimedAsADefaultAndTheExamplesGoRoundTheWorld()
	{
		string[] countries =
		{
			"France", "Netherlands", "Pays-Bas", "Chile", "Chili", "Kenya", "Japan", "Japon", "Switzerland", "Suisse", "United States", "États-Unis", "Germany", "Allemagne",
			"Spain", "Espagne", "Italy", "Italie", "Australia", "Australie", "Canada", "Brazil", "Brésil", "India", "Inde", "China", "Chine", "Mexico", "Mexique", "Norway", "Norvège"
		};
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			foreach (string sentence in Regex.Split(md.Replace("\r", ""), @"(?<=[.!?;|])\s+|\n"))
			{
				if (!Regex.IsMatch(sentence, @"\b(default|defaults|assume|assumed|assumes|par défaut|suppose|supposé|présumé)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
				{
					continue;
				}
				if (Regex.IsMatch(sentence, @"\b(never|not|jamais|pas|ne)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
				{
					continue;
				}
				foreach (string c in countries)
				{
					Assert.False(sentence.Contains(c), lang + ": a default is claimed for " + c + ": " + sentence);
				}
			}
			foreach (string bad in new[] { "Lambert", "RGF93", "IGN69", "EPSG:2154", "RAF20", "Etalab" })
			{
				Assert.DoesNotContain(bad, md);
			}
			// the six places of the examples
			string[] cities = { "Utrecht", "Valparaíso", "Nairobi", "Kyoto", lang == "fr" ? "Berne" : "Bern", "Austin" };
			Assert.Equal(6, cities.Count(city => md.Contains(city)));
			Assert.Contains(lang == "en" ? "never assumes a country" : "ne suppose jamais un pays", md);
			Assert.Contains("E201", md);
			// the one national source that is named as such (IGN France) is in the list of what is online, with the code's own words: metropolitan France only, a labelled special case
			Assert.Contains("data.geopf.fr", md);
		}
	}

	// ---- what is online, taken from the code ----------------------------------------------------------------------

	[Fact]
	public void TheNetworkPartNamesOnlyHostsOfTheCodeAndEveryHostOfTheSwitchesAndTheDefaultsAreOff()
	{
		var allHosts = NetworkStatement.AllHosts();
		string fullEn = NetworkStatement.Full(false);
		string fullFr = NetworkStatement.Full(true);
		var providerUrls = new HashSet<string>(StringComparer.Ordinal);
		foreach (Provider p in ProviderRegistry.All)
		{
			foreach (string u in new[] { p.Homepage, p.LicenceUrl, p.Endpoint })
			{
				if (!string.IsNullOrEmpty(u))
				{
					providerUrls.Add(u);
				}
			}
		}
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			// full addresses (the free sources of part 13) are the registry's own
			foreach (Match u in Regex.Matches(md, @"https?://[^\s)`,]+"))
			{
				Assert.True(providerUrls.Contains(u.Value.TrimEnd('.', ':')), lang + ": the address " + u.Value + " is not in the provider registry");
			}
			string noUrls = Regex.Replace(md, @"https?://[^\s)`,]+", "");
			foreach (Match h in Regex.Matches(noUrls, @"\b[a-z0-9][a-z0-9-]*(?:\.[a-z0-9-]+)*\.(?:com|org|fr|net|gov|io)\b", RegexOptions.CultureInvariant))
			{
				Assert.True(allHosts.Contains(h.Value), lang + ": " + h.Value + " is not a host of the plug-in");
				Assert.True(fullEn.Contains(h.Value) || h.Value == "api.anthropic.com" || h.Value == "data.geopf.fr", h.Value);
			}
			// the places that can go online are all named, with the hosts the registries hold
			Assert.Contains(NetworkStatement.PlaceSearchHost(), md);
			Assert.Contains(NetworkStatement.LlmHost(), md);
			Assert.Contains(NetworkStatement.IgnHost(), md);
			foreach (EnvProvider p in EnvProviderRegistry.All().Where(x => x.Host != NetworkStatement.PlaceSearchHost()))
			{
				Assert.Contains(p.Host, md);
			}
			Assert.Contains(lang == "en" ? "no telemetry" : "aucune télémétrie", md);
		}
		Assert.Contains(NetworkStatement.IgnHost(), fullEn);
		Assert.Contains(NetworkStatement.IgnHost(), fullFr);
		Assert.Contains("metropolitan France", Guide("en"));
		Assert.Contains("France métropolitaine", Guide("fr"));
		// every one of the switches is off in a new profile (the guide says "off by default")
		Assert.False(new EnvOptions().OnlineConsent);
		Assert.False(new EnvOptions().OfflineMode);
		Assert.False(new CityOptions().OnlineConsent);
		Assert.False(new IntentOptions().LlmEnabled);
		Assert.Equal("https://api.anthropic.com/v1/messages", new IntentOptions().LlmEndpoint);
		string stripped = Read("src/Terra.Core/Terra.Core/NetworkGate.cs");
		Assert.Contains("ignored.Add(\"Env.OnlineConsent\")", stripped);
		Assert.Contains("ignored.Add(\"City.OnlineConsent\")", stripped);
	}

	[Fact]
	public void TheFreeSourcesTheTesterPartNamesAreProvidersOfTheRegistryWithTheirOwnAddress()
	{
		string[] names =
		{
			"USGS 3DEP LiDAR point clouds (EPT on AWS)",
			"OpenTopography point clouds (research LiDAR surveys)",
			"swisstopo swissSURFACE3D point cloud",
			"AHN point clouds (AHN4/AHN5)",
			"IGN LiDAR HD point clouds",
			"Australia ELVIS (Geoscience Australia elevation: LiDAR, DEM)",
			"Shizuoka prefecture LiDAR point clouds",
			"Copernicus DEM GLO-30 (30 m, world)"
		};
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			string section = md.Substring(md.IndexOf("### 13.1", StringComparison.Ordinal));
			section = section.Substring(0, section.IndexOf("### 13.2", StringComparison.Ordinal));
			foreach (string name in names)
			{
				Provider p = ProviderRegistry.All.FirstOrDefault(x => x.Name == name || x.Name.StartsWith(name, StringComparison.Ordinal));
				Assert.True(p != null, name + " is not in the provider registry");
				Assert.Contains(name.Replace(" (30 m, world)", ""), section);
				if (!name.StartsWith("Copernicus", StringComparison.Ordinal))
				{
					Assert.True(section.Contains(p.Homepage), lang + ": the registry address of " + name + " is " + p.Homepage);
				}
				Assert.Contains(name.StartsWith("Copernicus", StringComparison.Ordinal) ? "Dem" : "Lidar", p.Kinds);
			}
			// the only dependable thing the guide claims about these sources is that the registry names them
			Assert.Contains(lang == "en" ? "we did not check" : "nous n'avons pas vérifié", section);
			Assert.Contains("LAS", section);
			Assert.Contains("COPC", section);
		}
		// the world-wide fallback exists and is a Dem
		Provider copernicus = ProviderRegistry.All.First(x => x.Id == "xx-copernicus-glo30");
		Assert.True(copernicus.IsWorldWide);
	}

	// ---- honesty --------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheGuideSaysFirstAndPlainlyThatTheRhinoLayerWasNeverRunAndThatTestersAreTheFirst()
	{
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			var h2 = Headings(md).Where(h => h.Level == 2).ToList();
			Assert.StartsWith("1. ", h2[0].Text);
			string part1 = md.Substring(md.IndexOf("## 1. ", StringComparison.Ordinal));
			part1 = part1.Substring(0, part1.IndexOf("## 2. ", StringComparison.Ordinal));
			if (lang == "en")
			{
				Assert.Contains("have never run it inside Rhino", part1);
				Assert.Contains("you are the first person to run the Rhino layer", part1);
				Assert.Contains("Neither has been tried by us", part1);
				Assert.Contains("not signed", part1);
				Assert.Contains("RhinoCommon 8.0.23304.9001", part1);
			}
			else
			{
				Assert.Contains("ne l'ont jamais exécutée dans Rhino", part1);
				Assert.Contains("vous êtes la première personne à exécuter la couche Rhino", part1);
				Assert.Contains("Nous n'avons essayé ni l'un ni l'autre", part1);
				Assert.Contains("pas signés", part1);
				Assert.Contains("RhinoCommon 8.0.23304.9001", part1);
			}
			// what the verification file itself says, in the same words about the same build
			Assert.Contains("RhinoCommon 8.0.23304.9001", Read("docs/RHINO_VERIFICATION.md"));
			Assert.Contains("never run by the builder", Read("docs/RHINO_VERIFICATION.md"));
		}
	}

	[Fact]
	public void TheGuideShowsNoSourceFileNamesInternalTagsPlanReferencesOrUnverifiedNumbers()
	{
		foreach (string lang in Langs)
		{
			string md = Guide(lang);
			Assert.DoesNotMatch(@"\.cs\b", md);
			foreach (string tag in new[] { "src/", "tests/", "M-FLORA", "M4-INTENT", "M-FIGURES", "Phase-2", "the plan's", "TODO", "TBD", "FIXME" })
			{
				Assert.DoesNotContain(tag, md);
			}
			// no version number is written into the guide: TerrainAbout prints it (it would drift). The one exception is part 4.9, the steps for the update from one named version to the next (fix round AG):
			// its two version numbers are the point of that part, and the guard of AgDocsTests names them.
			int update = md.IndexOf("### 4.9 ", StringComparison.Ordinal);
			Assert.True(update > 0, lang + ": part 4.9 (the update) is missing");
			int updateEnd = md.IndexOf("\n## 5. ", update, StringComparison.Ordinal);
			Assert.True(updateEnd > update, lang + ": part 4.9 does not end before part 5");
			string withoutUpdate = md.Remove(update, updateEnd - update);
			Assert.DoesNotMatch(@"\b1\.[0-9]\.[0-9]\b", withoutUpdate.Replace("RhinoCommon 8.0.23304.9001", ""));
			// every .md path it names exists
			foreach (Match m in Regex.Matches(md, @"`((?:docs/)?[A-Za-z_.]+\.md)`"))
			{
				string rel = m.Groups[1].Value;
				if (rel.StartsWith("START_HERE", StringComparison.Ordinal))
				{
					rel = "docs/" + rel;
				}
				Assert.True(File.Exists(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar))), lang + ": " + m.Groups[1].Value + " does not exist");
			}
		}
	}

	// ---- the package and the manual -----------------------------------------------------------------------------------

	[Fact]
	public void ThePackageScriptCopiesTheGuideToThePackageRootBeforeTheChecksumsAndTheYakAndRhiAreBuiltWithIt()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		Assert.Contains("START_HERE.md", sh);
		Assert.Contains("START_HERE.fr.md", sh);
		int copy = sh.IndexOf("START_HERE.md", StringComparison.Ordinal);
		int sums = sh.IndexOf("pytool sums \"$OUT\"", StringComparison.Ordinal);
		int build = sh.IndexOf("package build", StringComparison.Ordinal);
		Assert.True(copy > 0 && sums > copy && build > sums, "the guide must be in the folder before its checksums are made and before the packages are built");
		Assert.Contains("cp \"docs/$g\" \"$OUT\"/", sh);
		Assert.Contains("--start-here \"$OUT\"", sh);
		Assert.True(File.Exists(Path.Combine(RepoRoot.Path, "docs", "START_HERE.md")));
		Assert.True(File.Exists(Path.Combine(RepoRoot.Path, "docs", "START_HERE.fr.md")));
	}

	private static (int code, string output) RunTerra(params string[] args)
	{
		lock (Terra.Tests.FixM.ConsoleGate.Lock)
		{
			TextWriter oldOut = Console.Out;
			TextWriter oldErr = Console.Error;
			bool oldFrench = Localization.French;
			StringWriter o = new StringWriter();
			try
			{
				Console.SetOut(o);
				Console.SetError(o);
				Localization.French = false;
				int code = global::Cli.Run(args);
				return (code, o.ToString());
			}
			finally
			{
				Console.SetOut(oldOut);
				Console.SetError(oldErr);
				Localization.French = oldFrench;
			}
		}
	}

	[Fact]
	public void TheYakAndTheRhiCarryTheGuideAtTheirRootWhenTheCommandLineIsToldWhereItIs()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-starthere-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			string build = Path.Combine(dir, "build");
			foreach (string rt in new[] { "net48", "net7.0", "net8.0" })
			{
				Directory.CreateDirectory(Path.Combine(build, rt));
				byte[] pe = new byte[3000];
				new Random(rt.Length).NextBytes(pe);
				pe[0] = (byte)'M';
				pe[1] = (byte)'Z';
				File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), pe);
				File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.Gh.gha"), pe);
			}
			string guides = Path.Combine(dir, "guides");
			Directory.CreateDirectory(guides);
			File.Copy(Path.Combine(RepoRoot.Path, "docs", "START_HERE.md"), Path.Combine(guides, "START_HERE.md"));
			File.Copy(Path.Combine(RepoRoot.Path, "docs", "START_HERE.fr.md"), Path.Combine(guides, "START_HERE.fr.md"));
			string with = Path.Combine(dir, "with");
			string without = Path.Combine(dir, "without");
			Directory.CreateDirectory(with);
			Directory.CreateDirectory(without);
			RunTerra("package", "build", "--build-dir", build, "--out", with, "--version", "1.0.1", "--start-here", guides);
			RunTerra("package", "build", "--build-dir", build, "--out", without, "--version", "1.0.1");
			foreach (string pattern in new[] { "*.yak", "*.rhi" })
			{
				string packed = Directory.GetFiles(with, pattern).Single();
				using (ZipArchive zip = ZipFile.OpenRead(packed))
				{
					foreach (string g in new[] { "START_HERE.md", "START_HERE.fr.md" })
					{
						ZipArchiveEntry e = zip.GetEntry(g);
						Assert.True(e != null, g + " is not at the root of " + Path.GetFileName(packed));
						using (Stream s = e.Open())
						using (MemoryStream ms = new MemoryStream())
						{
							s.CopyTo(ms);
							Assert.Equal(File.ReadAllBytes(Path.Combine(guides, g)), ms.ToArray());
						}
					}
				}
				using (ZipArchive zip = ZipFile.OpenRead(Directory.GetFiles(without, pattern).Single()))
				{
					Assert.Null(zip.GetEntry("START_HERE.md"));
				}
			}
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Fact]
	public void TheManualOpensOnStartHereAndTheHelpTopicsPointAtIt()
	{
		Assert.Equal("start-here", Manual.Topics["start-here"]);
		Assert.Equal("start-here", Manual.Topics["TerrainHelp"]);
		foreach (string lang in Langs)
		{
			string raw = Read("src/Terra.Core/Terra.Manual.Manual." + lang + ".md");
			var h2 = Manual.Headings(raw).Where(h => h.Level == 2).ToList();
			Assert.Equal("start-here", h2[0].Slug);
			Assert.Equal("quick-start", h2[1].Slug);
			Assert.Contains("START_HERE.md", raw);
			Assert.Contains("START_HERE.fr.md", raw);
			Assert.Contains("docs/RHINO_VERIFICATION.md", raw);
			string html = Manual.BuildHtml(lang, "test");
			Assert.True(html.IndexOf("<a href=\"#start-here\">", StringComparison.Ordinal) > 0);
			Assert.True(html.IndexOf("<a href=\"#start-here\">", StringComparison.Ordinal) < html.IndexOf("<a href=\"#quick-start\">", StringComparison.Ordinal));
			Assert.Contains("id=\"start-here\"", html);
			// the commands the manual section names exist
			string section = raw.Substring(raw.IndexOf("{#start-here}", StringComparison.Ordinal));
			section = section.Substring(0, section.IndexOf("{#quick-start}", StringComparison.Ordinal));
			var commands = PluginCommands();
			foreach (string c in CommandTokens(section))
			{
				Assert.True(commands.Contains(c), c);
			}
		}
		// the Help command opens the manual with the topic given, or at its top, which is the Start here section
		string help = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/Help.cs");
		Assert.Contains("Manual.Topics.TryGetValue", help);
		Assert.Contains("Manual.BuildHtml", help);
	}
}
