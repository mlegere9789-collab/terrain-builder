using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// The message codes of the whole plug-in: the allocation table of docs/MESSAGE_CODES.md against the code constants of src/ and the string tables.
/// A code is DEFINED where a message is built from a literal ("new Msg(&quot;E1104&quot;, Severity...", a template tuple, a severity table entry) and USED wherever its literal appears.
/// </summary>
public class MessageCodeAuditTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant;

	/// <summary>Projects that share the legacy numbers 1 to 899 of the recovered 1.0.0 base.</summary>
	private static readonly Regex DefinitionForms = new Regex(@"(?:new\s+Msg\s*\(\s*|\(\s*|\{\s*|\[\s*)""([EWI]\d{3,4})""\s*(?:,\s*Severity\.|\]\s*=\s*Severity\.)", Opt);

	private static readonly Regex AnyCode = new Regex(@"""([EWI]\d{3,4})""", Opt);

	internal sealed class Allocation
	{
		public int First;
		public int Last;
		public List<string> Projects = new List<string>();
	}

	internal sealed class DocModel
	{
		public List<Allocation> Ranges = new List<Allocation>();
		public Dictionary<string, (string Owner, List<string> Others)> Shared = new Dictionary<string, (string, List<string>)>();
		public Dictionary<string, List<(int Line, string Section)>> Rows = new Dictionary<string, List<(int, string)>>();
		public Dictionary<string, string> LegacyText = new Dictionary<string, string>();
	}

	private static readonly Regex Project = new Regex(@"Terra\.[A-Za-z0-9]+", Opt);

	internal static DocModel ParseDoc(string md)
	{
		DocModel m = new DocModel();
		string section = "";
		string[] lines = md.Replace("\r", "").Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			string l = lines[i];
			if (l.StartsWith("## ", StringComparison.Ordinal))
			{
				section = l.Substring(3).Trim();
				continue;
			}
			if (!l.StartsWith("|", StringComparison.Ordinal))
			{
				continue;
			}
			string[] cells = Regex.Split(l.Trim().Trim('|'), @"(?<!\\)\|").Select(c => c.Trim()).ToArray();
			if (cells.Length < 2)
			{
				continue;
			}
			if (section == "Final allocation")
			{
				Match r = Regex.Match(cells[0], @"^(\d+)\s*-\s*(\d+)$", Opt);
				if (r.Success)
				{
					Allocation a = new Allocation { First = int.Parse(r.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), Last = int.Parse(r.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) };
					a.Projects.AddRange(Project.Matches(cells[1]).Cast<Match>().Select(x => x.Value));
					m.Ranges.Add(a);
				}
				continue;
			}
			if (section == "Shared codes")
			{
				if (Regex.IsMatch(cells[0], @"^[EWI]\d{3,4}$", Opt) && cells.Length >= 3)
				{
					m.Shared[cells[0]] = (Project.Match(cells[1]).Value, Project.Matches(cells[2]).Cast<Match>().Select(x => x.Value).ToList());
				}
				continue;
			}
			if (Regex.IsMatch(cells[0], @"^[EWI]\d{3,4}$", Opt))
			{
				if (!m.Rows.TryGetValue(cells[0], out var list))
				{
					m.Rows[cells[0]] = list = new List<(int, string)>();
				}
				list.Add((i + 1, section));
				if (section.StartsWith("1.0.0 base codes", StringComparison.Ordinal) && cells.Length >= 3)
				{
					m.LegacyText[cells[0]] = cells[2].Replace("\\|", "|");
				}
			}
		}
		return m;
	}

	private static DocModel Doc() => ParseDoc(Repo.Read("docs/MESSAGE_CODES.md"));

	private static bool IsReferenceSection(string section) => section.StartsWith("Existing codes", StringComparison.Ordinal);

	private static Dictionary<string, HashSet<string>> Definitions()
	{
		Dictionary<string, HashSet<string>> d = new Dictionary<string, HashSet<string>>();
		foreach (SrcFile f in Repo.Src)
		{
			foreach (Match m in DefinitionForms.Matches(f.Text.Literal))
			{
				string code = m.Groups[1].Value;
				if (!d.TryGetValue(code, out var set))
				{
					d[code] = set = new HashSet<string>();
				}
				set.Add(f.Project);
			}
		}
		return d;
	}

	private static HashSet<string> UsedCodes() => new HashSet<string>(Repo.Src.SelectMany(f => AnyCode.Matches(f.Text.Literal).Cast<Match>().Select(m => m.Groups[1].Value)));

	private static int Number(string code) => int.Parse(code.Substring(1), System.Globalization.CultureInfo.InvariantCulture);

	[Fact]
	public void TheDocumentHasTheAllocationTableAndTheSharedTable()
	{
		DocModel m = Doc();
		Assert.True(m.Ranges.Count >= 12, "ranges: " + m.Ranges.Count);
		foreach (string p in new[] { "Terra.City", "Terra.AnyPlace", "Terra.Env", "Terra.Plants", "Terra.Render", "Terra.Sun", "Terra.Intent", "Terra.Materials", "Terra.Figures", "Terra.Flora" })
		{
			Assert.True(m.Ranges.Any(r => r.Projects.Contains(p)), p + " has no range");
		}
		Assert.Contains("E1104", m.Shared.Keys);
		Assert.Equal("Terra.Sun", m.Shared["E1104"].Owner);
		Assert.Contains("Terra.Render", m.Shared["E1104"].Others);
		Assert.Contains(m.Ranges, r => r.Projects.Contains("Terra.Plants") && r.First >= 1340);
	}

	[Fact]
	public void RangesDoNotOverlapAndEveryProjectNamedExists()
	{
		DocModel m = Doc();
		for (int i = 0; i < m.Ranges.Count; i++)
		{
			Assert.True(m.Ranges[i].First <= m.Ranges[i].Last);
			for (int j = i + 1; j < m.Ranges.Count; j++)
			{
				bool overlap = m.Ranges[i].First <= m.Ranges[j].Last && m.Ranges[j].First <= m.Ranges[i].Last;
				Assert.False(overlap, "ranges overlap: " + m.Ranges[i].First + "-" + m.Ranges[i].Last + " and " + m.Ranges[j].First + "-" + m.Ranges[j].Last);
			}
		}
		HashSet<string> projects = new HashSet<string>(Repo.Projects());
		foreach (string p in m.Ranges.SelectMany(r => r.Projects))
		{
			Assert.True(projects.Contains(p), "the allocation names a project that does not exist: " + p);
		}
	}

	[Fact]
	public void EveryCodeIsDefinedInsideTheRangeOfItsProjectOrIsListedAsShared()
	{
		DocModel m = Doc();
		List<string> problems = new List<string>();
		foreach (var kv in Definitions())
		{
			int n = Number(kv.Key);
			foreach (string project in kv.Value)
			{
				bool inRange = m.Ranges.Any(r => r.Projects.Contains(project) && n >= r.First && n <= r.Last);
				bool shared = m.Shared.TryGetValue(kv.Key, out var s) && (s.Owner == project || s.Others.Contains(project));
				if (!inRange && !shared)
				{
					problems.Add(kv.Key + " is defined by " + project + " outside its range and is not listed as shared");
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void ACodeDefinedByTwoNewModulesIsListedAsSharedWithBothNamed()
	{
		DocModel m = Doc();
		HashSet<string> baseProjects = new HashSet<string>(m.Ranges.First(r => r.First == 1 && r.Last == 899).Projects);
		List<string> problems = new List<string>();
		foreach (var kv in Definitions())
		{
			var modules = kv.Value.Where(p => !baseProjects.Contains(p)).ToList();
			bool crossesBase = kv.Value.Any(p => baseProjects.Contains(p)) && modules.Count > 0;
			if (modules.Count > 1 || crossesBase)
			{
				if (!m.Shared.TryGetValue(kv.Key, out var s))
				{
					problems.Add(kv.Key + " is defined by " + string.Join(", ", kv.Value) + " and is not in the shared table");
				}
				else
				{
					foreach (string p in kv.Value)
					{
						if (s.Owner != p && !s.Others.Contains(p))
						{
							problems.Add(kv.Key + ": " + p + " defines it but the shared table does not name it");
						}
					}
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void EverySharedCodeIsReallyUsedByTheProjectsTheTableNames()
	{
		DocModel m = Doc();
		foreach (var kv in m.Shared)
		{
			string owner = kv.Value.Owner;
			Assert.True(Repo.Project(owner).Any(f => f.Text.Literal.Contains("\"" + kv.Key + "\"")), kv.Key + " is not in the code of its owner " + owner);
			foreach (string other in kv.Value.Others)
			{
				bool uses = Repo.Project(other).Any(f => f.Text.Literal.Contains("\"" + kv.Key + "\"") || f.Text.Literal.Contains("." + kv.Key + "("));
				Assert.True(uses, kv.Key + " is not used by " + other + " (remove it from the shared table)");
			}
		}
	}

	[Fact]
	public void EveryCodeUsedInSourceIsDocumented()
	{
		DocModel m = Doc();
		List<string> missing = UsedCodes().Where(c => !m.Rows.ContainsKey(c)).OrderBy(c => c, StringComparer.Ordinal).ToList();
		Assert.True(missing.Count == 0, "codes used in src/ but not documented in docs/MESSAGE_CODES.md: " + string.Join(", ", missing));
	}

	[Fact]
	public void EveryDocumentedCodeIsUsedInSource()
	{
		DocModel m = Doc();
		HashSet<string> used = UsedCodes();
		List<string> unused = m.Rows.Keys.Where(c => !used.Contains(c)).OrderBy(c => c, StringComparer.Ordinal).ToList();
		Assert.True(unused.Count == 0, "codes documented but used by no source: " + string.Join(", ", unused));
	}

	[Fact]
	public void ACodeIsDocumentedOnceOutsideTheReferenceSections()
	{
		DocModel m = Doc();
		List<string> problems = new List<string>();
		foreach (var kv in m.Rows)
		{
			var defs = kv.Value.Where(r => !IsReferenceSection(r.Section)).ToList();
			if (defs.Count > 1)
			{
				problems.Add(kv.Key + " is documented " + defs.Count + " times: lines " + string.Join(", ", defs.Select(d => d.Line)));
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void EveryCodeHasItsEnglishAndFrenchTextInTheStringTables()
	{
		Dictionary<string, string> en = JsonSerializer.Deserialize<Dictionary<string, string>>(Repo.Read("src/Terra.Core/Terra.Strings.Strings.en.json"));
		Dictionary<string, string> fr = JsonSerializer.Deserialize<Dictionary<string, string>>(Repo.Read("src/Terra.Core/Terra.Strings.Strings.fr.json"));
		List<string> problems = new List<string>();
		foreach (string c in UsedCodes().Where(c => c != "I000"))
		{
			foreach (string part in new[] { "en", "fixen", "text", "fix" })
			{
				string key = "msg." + c + "." + part;
				if (!en.ContainsKey(key) || !fr.ContainsKey(key))
				{
					problems.Add(key + " is missing");
				}
			}
			if (en.TryGetValue("msg." + c + ".text", out string t) && fr.TryGetValue("msg." + c + ".text", out string f) && Regex.IsMatch(t, @"[A-Za-z]{4}", Opt) && t == f && !t.StartsWith("{", StringComparison.Ordinal))
			{
				problems.Add("msg." + c + ".text is not translated");
			}
		}
		foreach (string key in en.Keys.Where(k => Regex.IsMatch(k, @"^msg\.[EWI]\d{3,4}\.", Opt)))
		{
			string c = key.Split('.')[1];
			if (!UsedCodes().Contains(c))
			{
				problems.Add(key + " belongs to a code no source uses");
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems.Take(40)));
	}

	[Fact]
	public void TheLegacySectionAgreesWithTheCatalog()
	{
		DocModel m = Doc();
		Dictionary<string, string> en = JsonSerializer.Deserialize<Dictionary<string, string>>(Repo.Read("src/Terra.Core/Terra.Strings.Strings.en.json"));
		Assert.True(m.LegacyText.Count > 150, "legacy rows: " + m.LegacyText.Count);
		foreach (var kv in m.LegacyText)
		{
			Assert.True(en.TryGetValue("msg." + kv.Key + ".en", out string text), kv.Key + " has no catalog text");
			Assert.Equal(text.Replace("\n", " "), kv.Value);
		}
		foreach (string c in UsedCodes().Where(c => Number(c) < 900 && en.ContainsKey("msg." + c + ".en")))
		{
			Assert.True(m.LegacyText.ContainsKey(c), c + " is missing from the generated legacy section (run scripts/gen_message_codes_doc.py)");
		}
	}

	// ---------------------------------------------------------------------------------- detector self-tests

	[Fact]
	public void TheDocumentParserReadsRangesSharedRowsAndCodeRows()
	{
		string md = "## Final allocation\n| Range | Projects | M |\n|---|---|---|\n| 10-20 | Terra.A, Terra.B | x |\n## Shared codes\n| Code | By | Also |\n|---|---|---|\n| E1115 | Terra.A | Terra.B | why |\n## Some module\n| E1111 | Block | text |\n## Existing codes\n| E1111 | text |\n";
		DocModel m = ParseDoc(md);
		Assert.Single(m.Ranges);
		Assert.Equal(new[] { "Terra.A", "Terra.B" }, m.Ranges[0].Projects.ToArray());
		Assert.Equal("Terra.A", m.Shared["E1115"].Owner);
		Assert.Equal(2, m.Rows["E1111"].Count);
	}

	[Fact]
	public void TheDefinitionFormsAreRecognised()
	{
		string[] defining = { "return new Msg(\"E1104\", Severity.Block, \"x\", \"\", \"\");", "(\"E1080\", Severity.Block, \"t\", \"f\"),", "[\"E900\"] = Severity.Block," };
		foreach (string d in defining)
		{
			Assert.True(DefinitionForms.IsMatch(d), d);
		}
		Assert.False(DefinitionForms.IsMatch("if (m.Code == \"E1104\") return;"));
		Assert.False(DefinitionForms.IsMatch("Assert(\"E1104\")"));
	}
}
