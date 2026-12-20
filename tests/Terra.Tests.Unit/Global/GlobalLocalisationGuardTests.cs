using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>English and French everywhere: the string tables, the keys the code asks for, the settings catalogs.</summary>
public class GlobalLocalisationGuardTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant;

	private static Dictionary<string, string> Table(string lang) => JsonSerializer.Deserialize<Dictionary<string, string>>(Repo.Read("src/Terra.Core/Terra.Strings.Strings." + lang + ".json"));

	internal static List<string> Placeholders(string s) => Regex.Matches(s ?? "", @"\{(\d+)(?:,[-\d]+)?(?::[^}]*)?\}", Opt).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

	/// <summary>The problems of a pair of tables: keys on one side only, empty translations, different placeholders, sentences left in English.</summary>
	internal static List<string> TableProblems(IDictionary<string, string> en, IDictionary<string, string> fr)
	{
		List<string> problems = new List<string>();
		foreach (string k in en.Keys.Except(fr.Keys))
		{
			problems.Add("only in English: " + k);
		}
		foreach (string k in fr.Keys.Except(en.Keys))
		{
			problems.Add("only in French: " + k);
		}
		foreach (string k in en.Keys.Intersect(fr.Keys))
		{
			if (en[k].Length > 0 && fr[k].Trim().Length == 0)
			{
				problems.Add("empty French: " + k);
				continue;
			}
			if (!Placeholders(en[k]).SequenceEqual(Placeholders(fr[k])))
			{
				problems.Add("different placeholders: " + k);
			}
			if (en[k] == fr[k] && !Regex.IsMatch(k, @"^msg\.[EWI]\d+\.(en|fixen)(#\d+)?$", Opt) && Regex.IsMatch(en[k], @"[a-z]{3,} [a-z]{3,} [a-z]{3,}", Opt))
			{
				problems.Add("untranslated sentence: " + k);
			}
		}
		return problems;
	}

	[Fact]
	public void StringTables_EnglishAndFrenchHaveTheSameKeysPlaceholdersAndNoUntranslatedSentence()
	{
		Dictionary<string, string> en = Table("en");
		Dictionary<string, string> fr = Table("fr");
		Assert.True(en.Count > 4000, "keys: " + en.Count);
		List<string> problems = TableProblems(en, fr);
		Assert.True(problems.Count == 0, problems.Count + " problem(s):\n" + string.Join("\n", problems.Take(50)));
	}

	[Fact]
	public void StringTables_DetectorFindsEachKindOfProblem()
	{
		var en = new Dictionary<string, string> { ["a"] = "one {0} two", ["b"] = "only here", ["c"] = "a long untranslated sentence here", ["d"] = "x {0} y {1}", ["e"] = "fine" };
		var fr = new Dictionary<string, string> { ["a"] = "un {0} deux", ["c"] = "a long untranslated sentence here", ["d"] = "x {0}", ["e"] = "", ["f"] = "seul" };
		List<string> p = TableProblems(en, fr);
		Assert.Contains("only in English: b", p);
		Assert.Contains("only in French: f", p);
		Assert.Contains("untranslated sentence: c", p);
		Assert.Contains("different placeholders: d", p);
		Assert.Contains("empty French: e", p);
		Assert.DoesNotContain(p, x => x.EndsWith(": a", StringComparison.Ordinal));
	}

	[Fact]
	public void LocKeys_EveryKeyTheCodeAsksForExistsInBothTables()
	{
		Dictionary<string, string> en = Table("en");
		Dictionary<string, string> fr = Table("fr");
		Regex ask = new Regex(@"\b(?:Loc|Localization|Help)\s*\.\s*(?:T|F)\s*\(\s*""([^""]+)""(\s*\+)?", Opt);
		List<string> missing = new List<string>();
		int asked = 0;
		foreach (SrcFile f in Repo.Src)
		{
			foreach (Match m in ask.Matches(f.Text.Literal))
			{
				asked++;
				string key = m.Groups[1].Value;
				if (m.Groups[2].Success)
				{
					// a prefix: a key built from it must exist for at least one suffix
					Assert.True(en.Keys.Any(k => k.StartsWith(key, StringComparison.Ordinal)), f.Rel + ": no key begins with " + key);
					continue;
				}
				if (!en.ContainsKey(key) || !fr.ContainsKey(key))
				{
					missing.Add(f.Rel + ": " + key);
				}
			}
		}
		Assert.True(asked > 900, "keys asked for: " + asked);
		Assert.True(missing.Count == 0, missing.Count + " missing:\n" + string.Join("\n", missing.Take(40)));
	}

	[Fact]
	public void SettingsCatalogs_EverySettingHasALabelATipAndKeywordsInBothLanguagesAndPathsAreUnique()
	{
		List<string> files = System.IO.Directory.GetFiles(Repo.Full("src"), "*SettingsCatalog.json", System.IO.SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")).ToList();
		Assert.True(files.Count >= 3, "catalogs: " + files.Count);
		HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
		List<string> problems = new List<string>();
		int total = 0;
		foreach (string f in files)
		{
			using JsonDocument doc = JsonDocument.Parse(System.IO.File.ReadAllText(f));
			foreach (JsonElement s in doc.RootElement.GetProperty("settings").EnumerateArray())
			{
				total++;
				string path = s.GetProperty("path").GetString();
				string where = System.IO.Path.GetFileName(f) + " " + path;
				if (!paths.Add(path))
				{
					problems.Add("a setting defined twice: " + path);
				}
				string tier = s.GetProperty("tier").GetString();
				if (tier != "common" && tier != "more" && tier != "advanced")
				{
					problems.Add(where + ": unknown tier " + tier);
				}
				foreach (string lang in new[] { "en", "fr" })
				{
					if (!s.TryGetProperty(lang, out JsonElement e))
					{
						problems.Add(where + ": no " + lang);
						continue;
					}
					if (!e.TryGetProperty("label", out JsonElement l) || (l.GetString() ?? "").Trim().Length == 0) problems.Add(where + ": empty " + lang + " label");
					if (!e.TryGetProperty("tip", out JsonElement t) || (t.GetString() ?? "").Trim().Length < 10) problems.Add(where + ": empty " + lang + " tip");
					if (!e.TryGetProperty("keywords", out JsonElement k) || k.GetArrayLength() == 0) problems.Add(where + ": no " + lang + " keywords");
				}
				if (s.TryGetProperty("en", out JsonElement en) && s.TryGetProperty("fr", out JsonElement fr) && en.TryGetProperty("tip", out JsonElement et) && fr.TryGetProperty("tip", out JsonElement ft) && et.GetString() == ft.GetString())
				{
					problems.Add(where + ": the French tip is the English tip");
				}
			}
		}
		Assert.True(total > 500, "settings: " + total);
		Assert.True(problems.Count == 0, problems.Count + " problem(s):\n" + string.Join("\n", problems.Take(40)));
	}
}
