using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.AnyPlace;

/// <summary>Guards for the module: localisation, command source rules, documents, provenance, traceability.</summary>
[Collection("Localization")]
public class AnyPlaceGuardTests
{
	private static string Src(params string[] parts)
	{
		return PlaceMatrixTests.RepoFile(new[] { "src" }.Concat(parts).ToArray());
	}

	private static readonly string[] ModuleKeyPrefixes = { "place.", "cmd.locate.", "cmd.prov.", "kind.", "panel.a.providers", "panel.t.providers", "crs.none" };

	private static readonly string[] OptionKeys = { "opt.onlineSearch", "opt.onlineData", "opt.yes", "opt.no", "opt.kind", "opt.provider", "opt.find", "opt.download", "opt.folder", "opt.open", "opt.autoZone", "opt.typeCode", "opt.cancel" };

	private static IEnumerable<string> ModuleKeys()
	{
		return Localization.Keys.Where(k => ModuleKeyPrefixes.Any(p => k.StartsWith(p, StringComparison.Ordinal)) || OptionKeys.Contains(k));
	}

	[Fact]
	public void EveryModuleStringExistsInEnglishAndFrenchWithTheSamePlaceholders()
	{
		List<string> keys = ModuleKeys().ToList();
		Assert.True(keys.Count >= 65, keys.Count.ToString());
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string k in keys)
		{
			Assert.True(en.ContainsKey(k) && fr.ContainsKey(k), k);
			Assert.NotEmpty(en[k]);
			Assert.NotEmpty(fr[k]);
			string[] a = Regex.Matches(en[k], @"\{\d+\}").Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
			string[] b = Regex.Matches(fr[k], @"\{\d+\}").Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
			Assert.True(a.SequenceEqual(b), k + " placeholders differ");
		}
		Assert.True(Localization.Complete);
		// a French sentence differs from the English one (single words and codes may be the same)
		int same = keys.Count(k => en[k] == fr[k] && en[k].Contains(' '));
		Assert.True(same == 0, string.Join(", ", keys.Where(k => en[k] == fr[k] && en[k].Contains(' '))));
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsInBothLanguages()
	{
		Assert.Equal(OptionKeys.Length, ModuleKeys().Count(k => OptionKeys.Contains(k)));
		foreach (string k in ModuleKeys().Where(k => k.StartsWith("opt.", StringComparison.Ordinal) || k.StartsWith("kind.", StringComparison.Ordinal)))
		{
			foreach (string t in new[] { Localization.Table("en")[k], Localization.Table("fr")[k] })
			{
				if (k.StartsWith("kind.", StringComparison.Ordinal) || k == "opt.yes" || k == "opt.no")
				{
					continue; // values shown beside an option, not option names
				}
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", t);
			}
		}
	}

	[Fact]
	public void PanelMnemonicsAreUniqueInBothLanguages()
	{
		foreach (bool fr in new[] { false, true })
		{
			bool before = Localization.French;
			try
			{
				Localization.French = fr;
				List<char> marks = PanelActions.All.Select(a => char.ToLowerInvariant(PanelActions.MnemonicOf(a.Label))).Where(c => c != '\0').ToList();
				Assert.Equal(marks.Count, marks.Distinct().Count());
				Assert.Contains(PanelActions.All, a => a.Id == "providers" && a.Command == "TerrainProviders" && a.Group == "data");
				foreach (PanelAction a in PanelActions.All)
				{
					Assert.NotEqual(a.LabelKey, a.Label);
					Assert.NotEqual(a.TipKey, a.Tip);
				}
			}
			finally
			{
				Localization.French = before;
			}
		}
	}

	[Fact]
	public void EveryMessageOfTheModuleIsTranslatedAndDocumented()
	{
		string doc = File.ReadAllText(PlaceMatrixTests.RepoFile("docs", "MESSAGE_CODES.md"), Encoding.UTF8);
		Msg[] all =
		{
			AnyPlaceMessages.E1040("x"), AnyPlaceMessages.E1041("x"), AnyPlaceMessages.W1042(2, "x"), AnyPlaceMessages.E1043("LiDAR", "x"), AnyPlaceMessages.W1044("host"),
			AnyPlaceMessages.E1045("p", "why"), AnyPlaceMessages.W1046("detail"), AnyPlaceMessages.I1047("EPSG:32631", "31U"), AnyPlaceMessages.E1048("f", "why"), AnyPlaceMessages.W1049("p", "l"),
			PolicyMessages.I1120("EPSG:32631", "x")
		};
		bool before = Localization.French;
		try
		{
			foreach (Msg m in all)
			{
				Assert.Contains(m.Code, doc);
				Assert.StartsWith(m.Code.Substring(0, 1), m.Code);
				Localization.French = false;
				string en = m.ToString();
				Localization.French = true;
				string fr = m.ToString();
				Assert.NotEqual(en, fr);
				Assert.Contains("[" + m.Code + " ", fr);
				Assert.DoesNotContain("BLOCK]", fr);
				Assert.DoesNotContain("WARN]", fr);
			}
		}
		finally
		{
			Localization.French = before;
		}
		// the codes follow the allocation: 1040-1049 for this module
		foreach (Msg m in all.Take(10))
		{
			int n = int.Parse(m.Code.Substring(1));
			Assert.InRange(n, 1040, 1049);
		}
	}

	[Fact]
	public void CommandAndPanelSourceHasNoLiteralEnglishAndFollowsTheInputRules()
	{
		string[] files =
		{
			Src("Terra.Plugin", "Terra.Plugin", "TerrainLocate.cs"), Src("Terra.Plugin", "Terra.Plugin", "TerrainProviders.cs"), Src("Terra.UI", "Terra.UI", "PlaceBox.cs"), Src("Terra.Plugin", "Terra.Plugin", "PanelPlaceHost.cs")
		};
		Regex literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
		foreach (string f in files)
		{
			string text = string.Join("\n", File.ReadAllLines(f, Encoding.UTF8).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
			foreach (Match m in literal.Matches(text))
			{
				string s = m.Groups[1].Value;
				// two words of three letters or more in a row is a sentence; keys, formats and code words have none
				Assert.False(Regex.IsMatch(s, "[A-Za-z]{3,}\\s+[A-Za-z]{3,}"), Path.GetFileName(f) + " has a literal English text: \"" + s + "\"");
			}
			// every Get* object that can end with Enter says so
			foreach (Match m in Regex.Matches(text, "new (GetString|GetOption|GetNumber|GetInteger)\\(\\)"))
			{
				int after = m.Index;
				int next = text.IndexOf("Get", after + 25, StringComparison.Ordinal);
				string window = text.Substring(after, Math.Min(900, text.Length - after));
				Assert.Contains("AcceptNothing(", window);
			}
			// option names are letters and digits
			foreach (Match m in Regex.Matches(text, "new LocalizeStringPair\\(\"([^\"]*)\""))
			{
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
			}
			// the standing rules of the build: no raw unit scale call, no work on a UI thread object from a worker
			Assert.DoesNotContain("RhinoMath.UnitScale", text);
			Assert.DoesNotContain("new Progress<", text);
		}
	}

	[Fact]
	public void ModuleLibrariesAreCultureSafeAndFramework48Safe()
	{
		foreach (string dir in new[] { Src("Terra.AnyPlace"), Src("Terra.Install") })
		{
			foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).Where(x => !x.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !x.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
			{
				string t = File.ReadAllText(f, Encoding.UTF8);
				string n = Path.GetFileName(f);
				Assert.False(Regex.IsMatch(t, @"Math\.Clamp\("), n + " uses Math.Clamp");
				Assert.False(Regex.IsMatch(t, @"double\.IsFinite\("), n + " uses double.IsFinite");
				Assert.False(Regex.IsMatch(t, @"\[\^?\d*\.\.\^?\d*\]"), n + " uses a range operator");
				Assert.False(t.Contains("CreateTempSubdirectory"), n + " uses CreateTempSubdirectory");
				// numbers are formatted and parsed with the invariant culture
				foreach (Match m in Regex.Matches(t, @"\.ToString\(\s*""[A-Za-z0-9#.,]+""\s*\)"))
				{
					int lineStart = t.LastIndexOf('\n', m.Index) + 1;
					string line = t.Substring(lineStart, t.IndexOf('\n', m.Index) - lineStart);
					// ToString("00")-style calls on ints and doubles must name a culture on the same line
					Assert.True(line.Contains("CultureInfo") || line.Contains("Inv") || line.Contains("DateTime") || line.Contains("Enum") || line.Contains("Guid"), n + ": " + line.Trim());
				}
				foreach (Match m in Regex.Matches(t, @"(?<![\w.])(double|int|long)\.Parse\([^;]*\);"))
				{
					Assert.True(m.Value.Contains("CultureInfo") || m.Value.Contains("Inv") || m.Value.Contains("NumberStyles"), n + ": " + m.Value);
				}
				foreach (Match m in Regex.Matches(t, @"new Regex\([^;]*\);"))
				{
					Assert.True(m.Value.Contains("CultureInvariant") || m.Value.Contains("Ro)") || m.Value.Contains("Ro,") || m.Value.Contains("RegexOptions"), n + ": " + m.Value);
				}
			}
		}
	}

	[Fact]
	public void ManualCoversTheModuleInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.Contains("{#any-place}", md);
			foreach (string cmd in new[] { "`TerrainLocate`", "`TerrainProviders`", "`TerrainPanel`", "`TerrainReport`" })
			{
				Assert.Contains("| " + cmd + " |", md);
			}
			Assert.Contains("E201", md);
			Assert.Contains("yak install terrain-builder", md);
			Assert.Contains("terra package install", md);
			Assert.DoesNotContain("Lambert-93 (EPSG:2154) is built in", md);
			Assert.DoesNotContain("Le Lambert-93 (EPSG:2154) est intégré", md);
		}
		Assert.Equal("any-place", Manual.Topics["TerrainLocate"]);
		Assert.Equal("any-place", Manual.Topics["TerrainProviders"]);
		int n = Gazetteer.Count;
		Assert.InRange(n, 6_500_000, 8_500_000); // the manual says "about 7 million" (5.3 million before the GeoNames villages of Who's On First)
	}

	[Fact]
	public void EveryBundledDataFileMatchesItsRecordedHash()
	{
		string prov = File.ReadAllText(PlaceMatrixTests.RepoFile("docs", "PROVENANCE.md"), Encoding.UTF8);
		foreach (string file in new[] { "providers.json", "countries.txt", "places.bin", "placegrid.bin", "country_outlines.json.gz", "region_outlines.json.gz" })
		{
			string path = Src("Terra.AnyPlace", "Data", file);
			string hash;
			using (SHA256 sha = SHA256.Create())
			{
				hash = TileDownloader.Hex(sha.ComputeHash(File.ReadAllBytes(path)));
			}
			Assert.True(prov.Contains(file) && prov.Contains(hash), file + " is not recorded with its current SHA-256 (" + hash + ") in docs/PROVENANCE.md");
		}
		Assert.Contains("Natural Earth", prov);
		Assert.Contains("public domain", prov, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void NoticesNameTheThirdPartyDataAndTheOpenLocationCodeAlgorithm()
	{
		string n = File.ReadAllText(PlaceMatrixTests.RepoFile("docs", "THIRD-PARTY-NOTICES.AnyPlace.md"), Encoding.UTF8);
		foreach (string must in new[] { "Natural Earth", "Open Location Code", "Apache", "OpenStreetMap", "Copernicus", "swisstopo", "Geobasis NRW", "Scottish", "USGS", "Natural Resources Canada", "LINZ", "PDOK" })
		{
			Assert.Contains(must, n);
		}
	}

	[Fact]
	public void TraceabilityRowsNameTestsThatExist()
	{
		using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(PlaceMatrixTests.RepoFile("docs", "traceability_expansion.json"), Encoding.UTF8)))
		{
			Assembly asm = typeof(AnyPlaceGuardTests).Assembly;
			int mine = 0;
			foreach (JsonElement row in doc.RootElement.GetProperty("rows").EnumerateArray())
			{
				string module = row.GetProperty("module").GetString();
				if (module != "A1" && module != "M1.0.1")
				{
					continue;
				}
				mine++;
				string id = row.GetProperty("id").GetString();
				Assert.Matches("^F(A1|M101)-\\d\\d$", id);
				Assert.NotEmpty(row.GetProperty("feature").GetString());
				JsonElement tests = row.GetProperty("tests");
				Assert.True(tests.GetArrayLength() >= 1, id);
				foreach (JsonElement t in tests.EnumerateArray())
				{
					string full = t.GetString();
					int dot = full.LastIndexOf('.');
					Type type = asm.GetType(full.Substring(0, dot));
					Assert.True(type != null, id + ": class not found for " + full);
					Assert.True(type.GetMethod(full.Substring(dot + 1)) != null, id + ": test not found " + full);
				}
			}
			Assert.True(mine >= 25, "rows: " + mine);
		}
	}

	[Fact]
	public void EveryTestOfTheModuleIsNamedByARow()
	{
		HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
		using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(PlaceMatrixTests.RepoFile("docs", "traceability_expansion.json"), Encoding.UTF8)))
		{
			foreach (JsonElement row in doc.RootElement.GetProperty("rows").EnumerateArray())
			{
				foreach (JsonElement t in row.GetProperty("tests").EnumerateArray())
				{
					named.Add(t.GetString());
				}
			}
		}
		Assembly asm = typeof(AnyPlaceGuardTests).Assembly;
		List<string> missing = new List<string>();
		foreach (Type type in asm.GetTypes().Where(t => t.Namespace == "Terra.Tests.AnyPlace" || t.Namespace == "Terra.Tests.Install"))
		{
			foreach (MethodInfo m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
			{
				if (m.GetCustomAttributes(typeof(FactAttribute), true).Length > 0 || m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0)
				{
					string full = type.FullName + "." + m.Name;
					if (!named.Contains(full))
					{
						missing.Add(full);
					}
				}
			}
		}
		Assert.True(missing.Count == 0, "tests no feature row names: " + string.Join(", ", missing));
	}
}
