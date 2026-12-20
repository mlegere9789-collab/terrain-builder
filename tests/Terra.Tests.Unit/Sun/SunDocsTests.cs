using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Sun;

/// <summary>The documents of the module exist and say what the code does: manual chapter in both languages, every command documented, verification steps, message codes, provenance, and the traceability file names real tests.</summary>
public class SunDocsTests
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

	private static readonly string[] Commands = { "TerrainSun", "TerrainSunStudy", "TerrainSunSeries" };

	[Fact]
	public void ManualHasTheSunChapterInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.Contains("{#sun}", md);
			string html = Manual.BuildHtml(lang, "1.0.1");
			Assert.Contains("id=\"sun\"", html);
			var heads = Manual.Headings(md);
			Assert.Equal(heads.Select(h => h.Slug).Count(), heads.Select(h => h.Slug).Distinct().Count());
			int start = md.IndexOf("{#sun}", StringComparison.Ordinal);
			int end = md.IndexOf("\n## ", start, StringComparison.Ordinal);
			string chapter = md.Substring(start, end - start);
			Assert.True(chapter.Length > 5000, "chapter length " + chapter.Length);
			Assert.Contains("TerrainSun", chapter);
			Assert.Contains("TerrainSunStudy", chapter);
			Assert.Contains("TerrainSunSeries", chapter);
			foreach (string place in new[] { "Utrecht", "Valparaiso", "Nairobi", "Kyoto" })
			{
				Assert.Contains(place, chapter);
			}
			Assert.Contains(lang == "en" ? "Picture 3 of 9" : "Image 3 sur 9", chapter);
			// the examples rotate over countries: no single country is the example, and no default place is named
			Assert.DoesNotContain("Lambert-93 is the default", chapter);
		}
		Assert.Contains("Limits, honestly", Manual.Markdown("en"));
		Assert.Contains("Limites, en toute honnêteté", Manual.Markdown("fr"));
	}

	[Fact]
	public void EveryCommandIsInTheCommandTableInBothLanguagesAndMappedToTheChapter()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			foreach (string c in Commands)
			{
				Assert.Matches("(?m)^\\| `" + c + "` \\| .{10,}\\|$", md);
				Assert.Equal("sun", Manual.Topics[c]);
			}
		}
		// the command classes exist with exactly these names
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/SunCommandBase.cs"));
		foreach (string c in Commands)
		{
			Assert.Contains("\"" + c + "\"", text);
		}
	}

	[Fact]
	public void RhinoVerificationStepsNameEveryCommandAndCoverEveryAction()
	{
		string doc = File.ReadAllText(Path.Combine(Root(), "docs/RHINO_VERIFICATION.md"));
		int at = doc.IndexOf("## Sun and shadow", StringComparison.Ordinal);
		Assert.True(at >= 0);
		string section = doc.Substring(at);
		foreach (string c in Commands)
		{
			Assert.Contains(c, section);
		}
		int steps = Regex.Matches(section, "(?m)^### SU-\\d+\\.").Count;
		Assert.True(steps >= 15, "steps: " + steps);
		foreach (string word in new[] { "Set the sun", "Restore", "Sun path", "Shadows", "Sun hours", "Series of pictures", "Esc", "French", "small-screen test", "Undo", "Send back" })
		{
			Assert.Contains(word.Replace("Series of pictures", "series of pictures").Replace("Sun path", "Sun path diagram"), section.Replace("Series of pictures", "series of pictures"));
		}
	}

	[Fact]
	public void MessageCodesAndProvenanceAreRecorded()
	{
		string codes = File.ReadAllText(Path.Combine(Root(), "docs/MESSAGE_CODES.md"));
		foreach (string c in new[] { "W1100", "W1101", "I1102", "I1103", "E1104", "E1105", "W1106", "W1107", "E1108", "E1109" })
		{
			Assert.Contains(c, codes);
		}
		string prov = File.ReadAllText(Path.Combine(Root(), "docs/PROVENANCE.md"));
		string notices = File.ReadAllText(Path.Combine(Root(), "docs/THIRD-PARTY-NOTICES.md"));
		byte[] bin = File.ReadAllBytes(Path.Combine(Root(), "src/Terra.Sun/Terra.Sun/Terra.Sun.tzdata.bin"));
		string sha = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(bin)).Replace("-", "").ToLowerInvariant();
		Assert.Contains(sha, prov);
		Assert.Contains("https://", prov);
		Assert.Contains("public domain", prov);
		Assert.Contains("IANA", notices);
		Assert.Contains("NREL", notices);
		Assert.Contains("BSD-3-Clause", notices);
		Assert.True(bin.Length < 200000, "the bundled zone data stays small");
		Assert.Contains("2026f", TimeZoneNotes());
	}

	private static string TimeZoneNotes()
	{
		return Terra.Sun.TimeZoneDb.Version;
	}

	[Fact]
	public void TraceabilityRowsNameRealTestsAndCoverEveryTest()
	{
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "docs/traceability_expansion.json")));
		var all = new HashSet<string>();
		foreach (Type t in typeof(SunDocsTests).Assembly.GetTypes().Where(t => t.Namespace == "Terra.Tests.Sun"))
		{
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
			{
				if (m.GetCustomAttributes().Any(a => a is FactAttribute))
				{
					all.Add(t.FullName + "." + m.Name);
				}
			}
		}
		Assert.True(all.Count >= 100, "tests: " + all.Count);
		var named = new HashSet<string>();
		var ids = new HashSet<string>();
		foreach (JsonElement item in doc.RootElement.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("module").GetString() == "M2 Sun"))
		{
			string id = item.GetProperty("id").GetString();
			Assert.Matches("^F2-\\d\\d$", id);
			Assert.True(ids.Add(id), "duplicate id " + id);
			Assert.True(item.GetProperty("feature").GetString().Length > 20);
			JsonElement tests = item.GetProperty("tests");
			Assert.True(tests.GetArrayLength() >= 1, id);
			foreach (JsonElement t in tests.EnumerateArray())
			{
				string name = t.GetString();
				Assert.True(all.Contains(name), id + " names a test that does not exist: " + name);
				named.Add(name);
			}
		}
		Assert.True(ids.Count >= 20);
		var untraced = all.Where(n => !named.Contains(n)).ToList();
		Assert.True(untraced.Count == 0, "tests not traced to a feature: " + string.Join(", ", untraced));
	}
}
