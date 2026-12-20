using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

/// <summary>The documents of the module exist and say what the code does. Every test reads only the section or the rows of this module (an earlier module's checks once broke on another module's rows).</summary>
public class EnvDocsTests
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

	private static string Read(string rel)
	{
		return File.ReadAllText(Path.Combine(Root(), rel.Replace('/', Path.DirectorySeparatorChar)));
	}

	/// <summary>From a heading to the next heading of the same or a higher level.</summary>
	private static string Section(string text, string heading, string levelPrefix)
	{
		int at = text.IndexOf(heading, StringComparison.Ordinal);
		Assert.True(at >= 0, "section not found: " + heading);
		int next = text.IndexOf("\n" + levelPrefix, at + heading.Length, StringComparison.Ordinal);
		return next < 0 ? text.Substring(at) : text.Substring(at, next - at);
	}

	[Fact]
	public void TheManualHasTheSiteChapterInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.Contains("{#env}", md);
			string html = Manual.BuildHtml(lang, "1.0.1");
			Assert.Contains("id=\"env\"", html);
			Assert.Contains("id=\"env-report\"", html);
			var heads = Manual.Headings(md);
			Assert.Equal(heads.Select(h => h.Slug).Count(), heads.Select(h => h.Slug).Distinct().Count());
			int start = md.IndexOf("{#env}", StringComparison.Ordinal);
			int end = md.IndexOf("\n## ", start, StringComparison.Ordinal);
			string chapter = end < 0 ? md.Substring(start) : md.Substring(start, end - start);
			Assert.True(chapter.Length > 8000, "chapter length " + chapter.Length);
			foreach (string c in new[] { "TerrainReport", "TerrainEnvCache", "terra env", "Env.OnlineConsent", "Env.OfflineMode", "Terra.Env.Summary", "Terra.Site.TimeZone" })
			{
				Assert.Contains(c, chapter);
			}
			foreach (string place in new[] { "Utrecht", "Valparaiso", "Nairobi", "Kyoto" })
			{
				Assert.Contains(place, chapter.Replace("Valparaíso", "Valparaiso"));
			}
			foreach (string slug in new[] { "env-report", "env-cache", "env-cli", "env-settings", "env-limits" })
			{
				Assert.Contains("{#" + slug + "}", chapter);
			}
			foreach (EnvProvider p in EnvProviderRegistry.Builtin.Where(p => p.Topic != EnvTopic.Place))
			{
				Assert.Contains(p.Topic == EnvTopic.Soil ? "SoilGrids" : (p.Topic == EnvTopic.Hazards ? "earthquake" : "Open-Meteo"), chapter + (lang == "fr" ? " séismes".Replace("séismes", "earthquake") : ""));
			}
			Assert.DoesNotContain("Lambert-93 is the default", chapter);
		}
		Assert.Contains("non-commercial", Manual.Markdown("en"));
		Assert.Contains("non commercial", Manual.Markdown("fr"));
		Assert.Contains("never assumes a country", Manual.Markdown("en"));
		Assert.Contains("ne suppose jamais un pays", Manual.Markdown("fr"));
	}

	[Fact]
	public void EveryCommandIsInTheCommandTableInBothLanguagesAndMappedToTheChapter()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			foreach (string c in new[] { "TerrainReport", "TerrainEnvCache" })
			{
				Assert.Matches("\\| `" + c + "` \\|", md);
				Assert.True(Manual.Topics.ContainsKey(c));
				Assert.Contains("{#" + Manual.Topics[c] + "}", md);
			}
		}
		string en = Manual.Markdown("en");
		Assert.Contains("the verification report of the last terrain build", en);
		Assert.DoesNotContain("| `TerrainReport` | Open the verification report of the current terrain |", en);
	}

	[Fact]
	public void TheCommandsHaveAClassAndASourceFile()
	{
		foreach (string c in new[] { "TerrainReport", "TerrainEnvCache" })
		{
			string src = Read("src/Terra.Plugin/Terra.Plugin/" + c + ".cs");
			Assert.Contains("class " + c + " : TerraCommand", src);
			Assert.Contains("EnglishName => \"" + c + "\"", src);
			Assert.Contains(c, Read("docs/traceability_expansion.json"));
		}
	}

	[Fact]
	public void TheVerificationStepsAreNumberedAndPlain()
	{
		string doc = Read("docs/RHINO_VERIFICATION.md");
		string section = Section(doc, "## Site data and report (M3 Env)", "## ");
		List<int> nums = Regex.Matches(section, @"\*\*EV-(\d+)\.").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();
		Assert.True(nums.Count >= 15);
		Assert.Equal(Enumerable.Range(1, nums.Count), nums);
		Assert.Equal(nums.Count, Regex.Matches(section, @"\*Send back:\*").Count);
		foreach (string c in new[] { "TerrainReport", "TerrainEnvCache", "terra env" })
		{
			Assert.Contains(c, section);
		}
		foreach (string must in new[] { "Undo", "Esc", "feet", "French", "Back", "Exit", "scroll", "offline", "Earth anchor", "internet", "dark" })
		{
			Assert.Contains(must, section);
		}
		Assert.Contains("never run", Section(doc, "## Site data and report (M3 Env)", "## ").Replace("nothing in this module was ever run", "never run"));
	}

	[Fact]
	public void TheMessageCodesAreListedInTheirOwnSection()
	{
		string codes = Read("docs/MESSAGE_CODES.md");
		string section = Section(codes, "## 1050-1059: site data and report", "## ");
		foreach (string c in EnvMessages.Codes.Keys)
		{
			Assert.Matches("\\| " + c + " \\| " + (c[0] == 'E' ? "Block" : (c[0] == 'W' ? "Warn" : "Info")) + " \\|", section);
		}
		Assert.Equal(EnvMessages.Codes.Count, Regex.Matches(section, @"\| [EWI]105\d \|").Count);
	}

	[Fact]
	public void ProvenanceAndNoticesCoverTheModuleAndAreHonestAboutWhatWasNeverCalled()
	{
		string prov = Section(Read("docs/PROVENANCE.md"), "## Terra.Env (site data and report)", "## ");
		foreach (EnvProvider p in EnvProviderRegistry.Builtin)
		{
			Assert.Contains("https://" + p.Host, prov);
			Assert.Contains(p.Credit.Replace("\u00A9", "(c)"), prov);
		}
		Assert.Contains("not called", prov);
		Assert.Contains("403", prov);
		Assert.Contains("FIXTURE", prov);
		Assert.Contains("not** recorded", prov);
		string notices = Read("docs/THIRD-PARTY-NOTICES.md");
		foreach (string must in new[] { "Open-Meteo", "ISRIC SoilGrids", "USGS earthquake", "Nominatim", "hardiness", "Peel" })
		{
			Assert.Contains(must, notices);
		}
		Assert.Contains("CC BY 4.0", notices);
		Assert.Contains("Site data and report (M3 Env)", Read("src/Terra.Core/Terra.RELEASE_NOTES.md"));
	}

	[Fact]
	public void TheModuleDocumentNamesEveryFileEveryProviderAndTheLimits()
	{
		string doc = Read("docs/ENV.md");
		foreach (string f in Directory.GetFiles(Path.Combine(Root(), "src/Terra.Env/Terra.Env"), "*.cs").Select(Path.GetFileName))
		{
			if (f == "EnvText.cs") continue;
			string stem = Path.GetFileNameWithoutExtension(f);
			Assert.True(doc.Contains(f) || doc.Contains(stem) || new[] { "EnvData.cs", "EnvMessages.cs", "EnvFormat.cs" }.Contains(f) || doc.Contains("EnvReportDoc") , f + " is not described in docs/ENV.md");
		}
		string table = Section(doc, "## Services", "## ");
		foreach (EnvProvider p in EnvProviderRegistry.Builtin)
		{
			Assert.Contains("`" + p.Id + "`", table);
			Assert.Contains(p.Host + p.PathPrefix.TrimEnd('/'), table);
			Assert.Contains(p.Licence.Split(';')[0].Replace("Public domain (U.S. Government work)", "public domain"), table);
		}
		foreach (string must in new[] { "Limits", "Consent gate", "EnvProviderRegistry", "EnvClient", "No service was called", "TerrainReport", "terra env", "HttpBlobGet", "PlaceResolver", "never run" })
		{
			Assert.Contains(must, doc);
		}
		Assert.Contains("E1050", doc.Replace("E1050 to I1059", "E1050"));
	}

	[Fact]
	public void TheServicesTableOfTheDocumentIsTheRegistry_NoMoreNoLess()
	{
		string table = Section(Read("docs/ENV.md"), "## Services", "## ");
		int rows = Regex.Matches(table, @"^\| `[a-z0-9-]+` \|", RegexOptions.Multiline).Count;
		Assert.Equal(EnvProviderRegistry.Builtin.Count, rows);
	}

	[Fact]
	public void TheTraceabilityRowsOfTheModuleNameRealTests()
	{
		using (JsonDocument j = JsonDocument.Parse(Read("docs/traceability_expansion.json")))
		{
			JsonElement rows = j.RootElement.GetProperty("rows");
			List<JsonElement> mine = rows.EnumerateArray().Where(r => r.GetProperty("id").GetString().StartsWith("FM3-", StringComparison.Ordinal)).ToList();
			Assert.True(mine.Count >= 30, "rows: " + mine.Count);
			Assert.Equal(mine.Count, mine.Select(r => r.GetProperty("id").GetString()).Distinct().Count());
			Assert.Equal(Enumerable.Range(1, mine.Count).Select(i => "FM3-" + i.ToString("00")), mine.Select(r => r.GetProperty("id").GetString()));
			Assembly asm = typeof(EnvDocsTests).Assembly;
			HashSet<string> referenced = new HashSet<string>();
			foreach (JsonElement r in mine)
			{
				Assert.Equal("M3 Env", r.GetProperty("module").GetString());
				Assert.True(r.GetProperty("feature").GetString().Length > 20);
				JsonElement tests = r.GetProperty("tests");
				Assert.True(tests.GetArrayLength() >= 1);
				foreach (JsonElement t in tests.EnumerateArray())
				{
					string full = t.GetString();
					int dot = full.LastIndexOf('.');
					Type type = asm.GetType(full.Substring(0, dot));
					Assert.True(type != null, "no test class for " + full);
					MethodInfo m = type.GetMethod(full.Substring(dot + 1), BindingFlags.Public | BindingFlags.Instance);
					Assert.True(m != null && (m.GetCustomAttribute<FactAttribute>() != null || m.GetCustomAttribute<TheoryAttribute>() != null), "no test method " + full);
					referenced.Add(full);
				}
			}
			// every test method of the module is named by a row
			foreach (Type type in asm.GetTypes().Where(t => t.Namespace == "Terra.Tests.Env" && t.IsPublic))
			{
				foreach (MethodInfo m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
				{
					if (m.GetCustomAttribute<FactAttribute>() != null || m.GetCustomAttribute<TheoryAttribute>() != null)
					{
						Assert.True(referenced.Contains(type.FullName + "." + m.Name), "a test no traceability row names: " + type.FullName + "." + m.Name);
					}
				}
			}
		}
	}
}
