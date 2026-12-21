using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixV;

/// <summary>
/// QC12-06: every label that a guide quotes between asterisks is the label of the interface in the language of the guide (or is on the reviewed list of things that are not ours:
/// Rhino's and the operating system's own labels, words the tester types, texts composed in code), and the French guides name no English option and quote no English message.
/// The match rules are the same for the four guides (RHINO_VERIFICATION and START_HERE, in English and in French); the reviewed list is tests/Terra.Tests.Unit/FixV/GuideLabelReview.txt.
/// </summary>
public sealed class FixVGuideLabelTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	private static readonly string[] Docs = { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md", "docs/START_HERE.md", "docs/START_HERE.fr.md" };

	internal static string Norm(string s)
	{
		s = s.Replace('\u00a0', ' ').Replace('\u202f', ' ').Replace('\u2019', '\'').Replace("«", "").Replace("»", "").Replace("\\n", " ");
		s = Regex.Replace(s, "\\s+", " ", RegexOptions.CultureInvariant).Trim().ToLowerInvariant().TrimEnd('.', ':', '\u2026', ' ');
		s = Regex.Replace(s, "\\.\\.\\.$", "", RegexOptions.CultureInvariant).TrimEnd();
		return s;
	}

	private sealed class Pools
	{
		public HashSet<string> Exact = new HashSet<string>();
		public List<string> Values = new List<string>();      // normalised
		public List<string> Literals = new List<string>();    // normalised string literals of the source (messages composed in code)
		public HashSet<string> Tokens = new HashSet<string>();
		public List<Regex> Templates = new List<Regex>();
		public HashSet<string> Headings = new HashSet<string>();
	}

	private static readonly Dictionary<string, Pools> Cache = new Dictionary<string, Pools>();

	private static IEnumerable<string> SourceLiterals()
	{
		string src = Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src");
		foreach (string f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
		{
			string p = f.Replace('\\', '/');
			if (p.Contains("/obj/") || p.Contains("/bin/"))
			{
				continue;
			}
			string t = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(t, "\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"", RegexOptions.CultureInvariant))
			{
				yield return m.Groups[1].Value.Replace("\\\"", "\"");
			}
		}
	}

	private static Pools Build(string lang)
	{
		lock (Cache)
		{
			if (Cache.TryGetValue(lang, out Pools done))
			{
				return done;
			}
			List<string> all = new List<string>();
			foreach (string l in lang == "en" ? new[] { "en", "fr" } : new[] { "fr" })   // the English guide also quotes what a French Rhino shows
			{
				all.AddRange(Localization.Table(l).Values);
				string root = Terra.Tests.FixK.KTestKit.Root;
				foreach (string cat in Directory.GetFiles(Path.Combine(root, "src"), "*SettingsCatalog.json", SearchOption.AllDirectories))
				{
					if (cat.Contains("/obj/") || cat.Contains("/bin/")) { continue; }
					using JsonDocument d = JsonDocument.Parse(File.ReadAllText(cat));
					foreach (JsonElement s in d.RootElement.GetProperty("settings").EnumerateArray())
					{
						all.Add(s.GetProperty(l).GetProperty("label").GetString());
					}
				}
			}
			foreach (string psv in Directory.GetFiles(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src"), "*.psv", SearchOption.AllDirectories))
			{
				foreach (string line in File.ReadAllLines(psv))
				{
					if (line.StartsWith("#", StringComparison.Ordinal)) { continue; }
					all.AddRange(line.Split('|').Where(c => c.Length >= 3));
				}
			}
			foreach (Terra.Materials.PbrMaterial m in Terra.Materials.MaterialLibrary.All)
			{
				all.Add(m.NameEn);
				all.Add(m.NameFr);
			}
			using (JsonDocument pd = JsonDocument.Parse(File.ReadAllText(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src", "Terra.AnyPlace", "Data", "providers.json"))))
			{
				foreach (JsonElement p in pd.RootElement.GetProperty("providers").EnumerateArray())
				{
					foreach (string key in new[] { "name", "nameFr" })
					{
						if (p.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String) { all.Add(v.GetString()); }
					}
				}
			}
			foreach (string l in new[] { "en", "fr" })
			{
				foreach (string h in File.ReadAllLines(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src", "Terra.Core", "Terra.Manual.Manual." + l + ".md")))
				{
					if (h.StartsWith("#", StringComparison.Ordinal)) { all.Add(h.TrimStart('#').Trim()); }
				}
			}
			List<string> literals = SourceLiterals().ToList();
			Pools pools = new Pools();
			foreach (string v in all)
			{
				if (string.IsNullOrWhiteSpace(v)) { continue; }
				string n = Norm(v);
				pools.Exact.Add(n);
				pools.Values.Add(n);
				if (Regex.IsMatch(v, "^[A-Za-z0-9]+$", RegexOptions.CultureInvariant)) { pools.Tokens.Add(v.ToLowerInvariant()); }
			}
			foreach (string v in literals.Concat(all))
			{
				string lit = Regex.Replace(v, "\\{\\d+[^}]*\\}", "", RegexOptions.CultureInvariant).Trim();
				if (v.Contains('{') && lit.Length >= 8)
				{
					string p = Regex.Replace(Regex.Escape(Norm(v)), "\\\\\\{\\d+[^}]*\\}", ".+?", RegexOptions.CultureInvariant);
					try { pools.Templates.Add(new Regex("^" + p, RegexOptions.CultureInvariant)); } catch (ArgumentException) { }
				}
			}
			foreach (string v in literals)
			{
				if (v.Length >= 2) { pools.Literals.Add(Norm(v)); }
				if (Regex.IsMatch(v, "^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)) { pools.Tokens.Add(v.ToLowerInvariant()); }
			}
			Cache[lang] = pools;
			return pools;
		}
	}

	/// <summary>The italic spans of a guide that no rule explains.</summary>
	internal static List<string> Unexplained(string doc, string lang)
	{
		Pools p = Build(lang);
		string text = Read(doc);
		HashSet<string> heads = new HashSet<string>(Regex.Matches(text, "^#+ (.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant).Cast<Match>().Select(m => Norm(m.Groups[1].Value)));
		HashSet<string> spans = new HashSet<string>(Regex.Matches(text, "(?<![\\*\\w])\\*([^\\*\\n]{2,90}?)\\*(?![\\*\\w])", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Groups[1].Value));
		HashSet<string> literalSet = new HashSet<string>(p.Literals);
		List<string> miss = new List<string>();
		foreach (string span in spans.OrderBy(s => s, StringComparer.Ordinal))
		{
			string n = Norm(span);
			string wild = Regex.Replace(n, "(?<![a-z0-9])[nx](?![a-z0-9])|<[^>]*>", "0", RegexOptions.CultureInvariant);
			bool ok = false;
			foreach (string x in new[] { n, Regex.Replace(n, "^\\d+ ", "", RegexOptions.CultureInvariant) })
			{
				if (p.Exact.Contains(x) || heads.Contains(x) || literalSet.Contains(x)) { ok = true; break; }
				if (Regex.IsMatch(x, "^[a-z0-9._-]+$", RegexOptions.CultureInvariant) && p.Tokens.Contains(x)) { ok = true; break; }
				if (x.Contains(' ') && TemplateMatches(p, x, wild, n)) { ok = true; break; }
				if (x.Split(' ').Length >= 3 && (p.Values.Any(v => v.Contains(x)) || p.Literals.Any(v => v.Contains(x)))) { ok = true; break; }
				if (x.Length >= 5 && p.Values.Any(v => v.StartsWith(x, StringComparison.Ordinal))) { ok = true; break; }
			}
			if (!ok) { miss.Add(span); }
		}
		return miss;
	}

	private static bool TemplateMatches(Pools p, string x, string wild, string n)
	{
		string probe = wild != n ? wild : x;
		foreach (Regex r in p.Templates)
		{
			Match m = r.Match(probe);
			if (m.Success && (wild != n || m.Length == probe.Length))
			{
				return true;
			}
		}
		return false;
	}

	private static Dictionary<string, List<(string Text, string Category)>> Review()
	{
		Dictionary<string, List<(string, string)>> map = new Dictionary<string, List<(string, string)>>();
		foreach (string line in Read("tests/Terra.Tests.Unit/FixV/GuideLabelReview.txt").Split('\n'))
		{
			string l = line.TrimEnd('\r');
			if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) { continue; }
			string[] c = l.Split('|');
			Assert.True(c.Length == 4 && c[3].Trim().Length >= 8, "a line of GuideLabelReview.txt needs doc|text|category|why: " + l);
			if (!map.TryGetValue(c[0], out List<(string, string)> list)) { map[c[0]] = list = new List<(string, string)>(); }
			list.Add((c[1], c[2]));
		}
		return map;
	}

	[Theory]
	[InlineData("docs/RHINO_VERIFICATION.md", "en")]
	[InlineData("docs/RHINO_VERIFICATION.fr.md", "fr")]
	[InlineData("docs/START_HERE.md", "en")]
	[InlineData("docs/START_HERE.fr.md", "fr")]
	public void EveryLabelQuotedInAGuideIsALabelOfTheInterfaceInThatLanguageOrIsOnTheReviewedList(string doc, string lang)
	{
		List<string> miss = Unexplained(doc, lang);
		Dictionary<string, List<(string Text, string Category)>> review = Review();
		HashSet<string> allowed = new HashSet<string>((review.TryGetValue(doc, out var l) ? l.Select(x => x.Text) : Enumerable.Empty<string>()).Select(Norm));
		HashSet<string> seen = new HashSet<string>(miss.Select(Norm));
		List<string> bad = miss.Where(m => !allowed.Contains(Norm(m))).ToList();
		Assert.True(bad.Count == 0, doc + ": these quoted labels are not in the string tables, the settings, the data names or the source, and are not on the reviewed list (fix the guide, or review them into tests/Terra.Tests.Unit/FixV/GuideLabelReview.txt with a reason): " + string.Join(" ; ", bad));
		List<string> stale = allowed.Where(a => !seen.Contains(a)).ToList();
		Assert.True(stale.Count == 0, doc + ": the reviewed list holds entries that are no longer needed (the label now exists, or the guide no longer quotes it): " + string.Join(" ; ", stale));
	}

	[Fact]
	public void TheThirteenFrenchLabelsOfTheAuditAreNoLongerInTheFrenchGuideAndTheOneEnglishSlipIsGone()
	{
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		foreach (string wrong in new[] { "*Plus tard*", "*Ne convient pas à ce climat*", "*Montrer la neige*", "*Debout en file*", "*Marchant dans une direction*", "*Se rassemblant autour du centre*", "*À hauteur de rue*", "*Plan de l'année*", "*Bord libre*", "*Peindre des textures sur la figure*", "*Ce que veut dire aller en ligne*", "*Ce que signifient les hauteurs de la source*", "*La même graine aléatoire*" })
		{
			Assert.DoesNotContain(wrong, fr);
		}
		Assert.DoesNotContain("*Same random seed*", Read("docs/RHINO_VERIFICATION.md"));
	}

	[Fact]
	public void TheFrenchGuidesQuoteNoEnglishMessageOfTheProductExceptWhereTheReportOrAnEnglishRhinoIsMeant()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		// English by design in a French guide: what an English Rhino shows (said so in the sentence), the self-test banner that the guide gives with its French form, the brand
		string[] allowed = { "Sun and shadows", "Site data and report", "City (buildings)", "Trees, lawns and garden", "People and animals", "Pictures and 3D scenes", "SELF-TEST PASSED", "Terrain Builder", "Code signing:" };
		List<string> found = new List<string>();
		foreach (string doc in new[] { "docs/RHINO_VERIFICATION.fr.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(doc);
			foreach (KeyValuePair<string, string> kv in en)
			{
				if (kv.Key.EndsWith(".en", StringComparison.Ordinal) || kv.Key.Contains(".fixen")) { continue; }
				string v = kv.Value;
				IEnumerable<string> chunks = v.Contains('{') ? Regex.Split(v, "\\{\\d+[^}]*\\}").Select(c => c.Trim()).Where(c => c.Length >= 12) : new[] { v };
				foreach (string c in chunks)
				{
					if (c.Length < 12 || !c.Contains(' ') && !allowed.Contains(c)) { continue; }
					if (!text.Contains(c, StringComparison.Ordinal)) { continue; }
					if (fr.TryGetValue(kv.Key, out string f) && f == v) { continue; }
					if (allowed.Any(a => c == a || c.Contains(a) || a.Contains(c))) { continue; }
					found.Add(doc + ": " + kv.Key + ": " + c);
				}
			}
		}
		Assert.True(found.Count == 0, "English message text quoted in a French guide: " + string.Join(" ; ", found.Distinct()));
	}

	[Fact]
	public void TheFrenchGuidesNameTheFrenchOptionNamesNotTheEnglishOnes()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		// an English option name between backticks or asterisks may stay only where the sentence is about the output of a command and not about the list of options (reviewed one by one)
		HashSet<string> reviewed = new HashSet<string>(StringComparer.Ordinal) { "RHINO_VERIFICATION.fr.md|`Area`" };
		List<string> bad = new List<string>();
		foreach (string doc in new[] { "docs/RHINO_VERIFICATION.fr.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(doc);
			foreach (KeyValuePair<string, string> kv in en.Where(k => k.Key.StartsWith("cmd.opt.", StringComparison.Ordinal)))
			{
				string e = kv.Value;
				if (!Regex.IsMatch(e, "^[A-Za-z0-9]+$", RegexOptions.CultureInvariant) || fr[kv.Key] == e) { continue; }
				foreach (string q in new[] { "`" + e + "`", "*" + e + "*" })
				{
					if (text.Contains(q, StringComparison.Ordinal) && !reviewed.Contains(Path.GetFileName(doc) + "|" + q))
					{
						bad.Add(Path.GetFileName(doc) + " " + q + " -> " + fr[kv.Key]);
					}
				}
			}
		}
		Assert.True(bad.Count == 0, "the French guide names the English option; a French Rhino lists the French name (typing the English name also works, CO-19): " + string.Join(" ; ", bad));
	}

	/// <summary>Names in code spans of the guides that are Rhino's own commands and properties, a name the tester types, or a part of a user-text key; reviewed one by one.</summary>
	private static readonly string[] NotOurNames =
	{
		"BlockManager", "Box", "Dir", "Distance", "DocumentProperties", "EarthAnchorPoint", "Explode", "ExtrudeCrv", "Insert", "IsClosed", "IsSolid", "IsValid", "PackageManager", "PlanarSrf", "PlugInManager",
		"PointsOn", "Properties", "Rotate", "RunScript", "SelAll", "SetDotNetRuntime", "ShrinkWrap",   // Rhino's own commands, properties and object states
		"BaseZ",                                                                                         // the last part of the user-text key Terra.City.BaseZ
		"JourDeLEtude", "Longyearbyen", "Plaid", "What"                                                   // a name the tester types (a settings name made of French words, a place, a pattern word, a word of a sentence)
	};

	[Theory]
	[InlineData("docs/RHINO_VERIFICATION.md")]
	[InlineData("docs/RHINO_VERIFICATION.fr.md")]
	public void EveryNameInCodeOfAGuideIsAnOptionCommandOrValueOfTheProductOrIsOnTheReviewedListOfOthers(string doc)
	{
		HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
		foreach (string l in new[] { "en", "fr" })
		{
			foreach (string v in Localization.Table(l).Values)
			{
				if (Regex.IsMatch(v, "^[A-Za-z0-9]+$", RegexOptions.CultureInvariant)) { known.Add(v); }
			}
		}
		foreach (string f in Directory.GetFiles(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src"), "*.cs", SearchOption.AllDirectories))
		{
			string p = f.Replace('\\', '/');
			if (p.Contains("/obj/") || p.Contains("/bin/")) { continue; }
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, "\"([A-Za-z][A-Za-z0-9._-]{1,60})\"", RegexOptions.CultureInvariant)) { known.Add(m.Groups[1].Value); }
			foreach (Match m in Regex.Matches(text, "class (Terrain\\w+)", RegexOptions.CultureInvariant)) { known.Add(m.Groups[1].Value); }
		}
		List<string> unknown = new List<string>();
		foreach (string name in Regex.Matches(Read(doc), "`-?_?([A-Z][A-Za-z0-9]*[a-z][A-Za-z0-9]*)`", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Groups[1].Value).Distinct())
		{
			if (!known.Contains(name) && !NotOurNames.Contains(name)) { unknown.Add(name); }
		}
		Assert.True(unknown.Count == 0, doc + ": names in code that are not an option, command or value of the product and not on the reviewed list: " + string.Join(", ", unknown));
	}

	[Fact]
	public void EveryCommandOptionOrSettingNamedInAGuideExistsInTheProduct()
	{
		// command names: every `TerrainXxx` / `terra verb` in the guides is a command of the plug-in or a verb of the tool
		string commands = string.Join("\n", Directory.GetFiles(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src", "Terra.Plugin"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/")).Select(File.ReadAllText));
		HashSet<string> known = new HashSet<string>(Regex.Matches(commands, "class (Terrain\\w+)\\b", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Groups[1].Value));
		known.Add("TerrainBuilder");
		known.Add("TerrainFlora");
		known.Add("TerrainFigureTextures");
		List<string> unknown = new List<string>();
		foreach (string doc in Docs)
		{
			foreach (Match m in Regex.Matches(Read(doc), "`-?_?(Terrain[A-Za-z0-9]+)", RegexOptions.CultureInvariant))
			{
				string name = m.Groups[1].Value;
				if (!known.Contains(name)) { unknown.Add(Path.GetFileName(doc) + ": " + name); }
			}
		}
		Assert.True(unknown.Count == 0, "commands named in a guide that the plug-in does not have: " + string.Join(", ", unknown.Distinct()));
		// settings: every `Section.Name` path that looks like a setting and starts with a known section exists in a catalogue
		HashSet<string> settings = new HashSet<string>(StringComparer.Ordinal);
		foreach (string cat in Directory.GetFiles(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src"), "*SettingsCatalog.json", SearchOption.AllDirectories))
		{
			if (cat.Contains("/obj/") || cat.Contains("/bin/")) { continue; }
			using JsonDocument d = JsonDocument.Parse(File.ReadAllText(cat));
			foreach (JsonElement s in d.RootElement.GetProperty("settings").EnumerateArray()) { settings.Add(s.GetProperty("path").GetString()); }
		}
		HashSet<string> sections = new HashSet<string>(settings.Select(s => s.Split('.')[0]));
		List<string> missing = new List<string>();
		foreach (string doc in Docs)
		{
			foreach (Match m in Regex.Matches(Read(doc), "`([A-Z][A-Za-z]+(?:\\.[A-Z][A-Za-z0-9]+)+)(?:=[^`]*)?`", RegexOptions.CultureInvariant))
			{
				string path = m.Groups[1].Value;
				if (sections.Contains(path.Split('.')[0]) && !settings.Contains(path) && !settings.Any(s => s.StartsWith(path + ".", StringComparison.Ordinal)))
				{
					missing.Add(Path.GetFileName(doc) + ": " + path);
				}
			}
		}
		Assert.True(missing.Count == 0, "setting paths named in a guide that no catalogue has: " + string.Join(", ", missing.Distinct()));
	}
}
