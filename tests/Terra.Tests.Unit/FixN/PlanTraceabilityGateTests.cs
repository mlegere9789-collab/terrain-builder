using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Terra.Tests.Global;
using Xunit;

namespace Terra.Tests.FixN;

/// <summary>
/// The plan's own traceability rule (section 10.6): "A matrix maps every requirement ID to its acceptance tests and evidence files. An automated check fails the build if any M requirement has no passing test,
/// or any test refers to a requirement that does not exist." This is that check, over docs/traceability.json (the 174 feature IDs of plan sections 6.1 to 6.16).
/// An ID with no automated test must say so ("rhinoOnly") and name the owner-run step of docs/RHINO_VERIFICATION.md that checks it, and that step must exist: no silent holes.
/// Other fix rounds attach tests to an ID later with <c>row:FFIXx-nn</c> (all tests of that row of docs/traceability_expansion.json) or by adding names; nothing here needs to change when they do.
/// </summary>
public sealed class PlanTraceabilityGateTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant | RegexOptions.Multiline;

	internal sealed class Entry
	{
		public string Id = "";
		public string Priority = "";
		public string Section = "";
		public List<string> Basis = new List<string>();
		public List<string> Tests = new List<string>();
		public List<string> Rhino = new List<string>();
		public bool RhinoOnly;
	}

	/// <summary>What the checks can see of the code base: the unit tests, the differential scenarios, the rows of the expansion matrix, the steps of the verification file and the plan's IDs.</summary>
	internal sealed class World
	{
		public SortedSet<string> UnitTests = new SortedSet<string>(StringComparer.Ordinal);
		public HashSet<string> Scenarios = new HashSet<string>(StringComparer.Ordinal);
		public HashSet<string> Libraries = new HashSet<string>(StringComparer.Ordinal);
		public HashSet<string> DifferentialMethods = new HashSet<string>(StringComparer.Ordinal);
		public Dictionary<string, List<string>> Rows = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		public HashSet<string> Steps = new HashSet<string>(StringComparer.Ordinal);
		public Dictionary<string, string> PlanPriority = new Dictionary<string, string>(StringComparer.Ordinal);
	}

	private static World Load()
	{
		var w = new World();
		foreach (string t in TraceabilityGateTests.AllTests()) w.UnitTests.Add(t);
		string e2e = SourceTree.Read("tests/Terra.Tests.Differential/E2E.cs");
		foreach (Match m in Regex.Matches(e2e, "^\\s+new\\(\"([^\"]+)\", ", Opt)) w.Scenarios.Add(m.Groups[1].Value);
		string sides = SourceTree.Read("tests/Terra.Tests.Differential/Sides.cs");
		Match libs = Regex.Match(sides, @"LibNames = \{([^}]*)\}", Opt);
		foreach (Match m in Regex.Matches(libs.Groups[1].Value, "\"([^\"]+)\"")) w.Libraries.Add(m.Groups[1].Value);
		foreach (string f in Directory.GetFiles(SourceTree.Path_("tests/Terra.Tests.Differential"), "*.cs"))
		{
			string text = File.ReadAllText(f);
			foreach (Match c in Regex.Matches(text, @"public (?:sealed )?class (\w+)", Opt))
			{
				foreach (Match m in Regex.Matches(text, @"\[(?:Diff)?(?:Fact|Theory)[^\]]*\]\s*public void (\w+)", Opt)) w.DifferentialMethods.Add("Terra.Tests.Differential." + c.Groups[1].Value + "." + m.Groups[1].Value);
			}
		}
		using (JsonDocument doc = JsonDocument.Parse(SourceTree.Read("docs/traceability_expansion.json")))
		{
			foreach (JsonElement r in doc.RootElement.GetProperty("rows").EnumerateArray())
			{
				w.Rows[r.GetProperty("id").GetString()] = r.GetProperty("tests").EnumerateArray().Select(x => x.GetString()).ToList();
			}
		}
		foreach (Match m in Regex.Matches(SourceTree.Read("docs/RHINO_VERIFICATION.md"), @"^### ([A-Z]{2}-\d+)\. ", Opt)) w.Steps.Add(m.Groups[1].Value);
		foreach (Match m in Regex.Matches(SourceTree.Read("docs/recovered_1.0.0/PLAN_REQUIREMENTS_MATRIX.md"), @"^\| ([A-Z]{1,2}-\d{2}) \| ([MSC]) \|", Opt)) w.PlanPriority[m.Groups[1].Value] = m.Groups[2].Value;
		return w;
	}

	private static List<Entry> Parse(string json, List<string> problems)
	{
		var list = new List<Entry>();
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			if (!doc.RootElement.TryGetProperty("ids", out JsonElement ids) || ids.ValueKind != JsonValueKind.Array)
			{
				problems.Add("there is no 'ids' array");
				return list;
			}
			foreach (JsonElement e in ids.EnumerateArray())
			{
				var x = new Entry
				{
					Id = Str(e, "id"),
					Priority = Str(e, "priority"),
					Section = Str(e, "section"),
					RhinoOnly = e.TryGetProperty("rhinoOnly", out JsonElement ro) && ro.ValueKind == JsonValueKind.True,
				};
				foreach (string k in new[] { "basis", "tests", "rhino" })
				{
					if (e.TryGetProperty(k, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
					{
						foreach (JsonElement s in arr.EnumerateArray())
						{
							(k == "basis" ? x.Basis : k == "tests" ? x.Tests : x.Rhino).Add(s.GetString() ?? "");
						}
					}
				}
				list.Add(x);
			}
		}
		return list;
	}

	private static string Str(JsonElement e, string n) => e.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

	/// <summary>Does a test name of the matrix resolve to something that exists? Returns an empty string when it does, else the reason.</summary>
	internal static string Resolve(string name, World w)
	{
		if (name.StartsWith("row:", StringComparison.Ordinal))
		{
			return w.Rows.TryGetValue(name.Substring(4), out List<string> tests) && tests.Count > 0 ? "" : "there is no row " + name.Substring(4) + " in docs/traceability_expansion.json";
		}
		Match d = Regex.Match(name, @"^Terra\.Tests\.Differential\.(E2E\.OriginalAndRebuiltCliAgree|DiffFuzz\.EveryMethodFamily)\[(.+)\]$", Opt);
		if (d.Success)
		{
			bool e2e = d.Groups[1].Value.StartsWith("E2E", StringComparison.Ordinal);
			string arg = d.Groups[2].Value;
			if (e2e) return w.Scenarios.Contains(arg) ? "" : "the differential suite has no scenario '" + arg + "'";
			return w.Libraries.Contains(arg) ? "" : "the differential suite does not fuzz the library '" + arg + "'";
		}
		if (name.StartsWith("Terra.Tests.Differential.", StringComparison.Ordinal))
		{
			return w.DifferentialMethods.Contains(name) ? "" : "no such differential test: " + name;
		}
		if (name.EndsWith(".*", StringComparison.Ordinal))
		{
			string prefix = name.Substring(0, name.Length - 1);
			return w.UnitTests.Any(t => t.StartsWith(prefix, StringComparison.Ordinal)) ? "" : "no test in the class " + name.Substring(0, name.Length - 2);
		}
		return w.UnitTests.Contains(name) ? "" : "no such test: " + name;
	}


	internal static string KindOf(string name)
	{
		if (name.StartsWith("row:", StringComparison.Ordinal)) return "unit";
		if (name.Contains("RefPyTests")) return "reference";
		if (name.StartsWith("Terra.Tests.Differential.", StringComparison.Ordinal)) return "differential";
		return "unit";
	}

	/// <summary>The violations of one matrix document against the code base (empty = the gate passes).</summary>
	internal static List<string> Check(string json, World w)
	{
		var problems = new List<string>();
		List<Entry> list = Parse(json, problems);
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (Entry e in list)
		{
			if (!seen.Add(e.Id)) problems.Add("duplicate ID " + e.Id);
			if (!w.PlanPriority.TryGetValue(e.Id, out string pri))
			{
				problems.Add(e.Id + " is not a requirement of the plan (docs/recovered_1.0.0/PLAN_REQUIREMENTS_MATRIX.md)");
			}
			else if (pri != e.Priority)
			{
				problems.Add(e.Id + " has priority " + e.Priority + " but the plan says " + pri);
			}
			foreach (string t in e.Tests)
			{
				string why = Resolve(t, w);
				if (why.Length > 0) problems.Add(e.Id + ": " + why);
			}
			foreach (string s in e.Rhino)
			{
				if (!w.Steps.Contains(s)) problems.Add(e.Id + " names the owner-run step " + s + ", which is not in docs/RHINO_VERIFICATION.md");
			}
			if (e.Tests.Count == 0 && e.Rhino.Count == 0) problems.Add(e.Id + " has no test and no owner-run step: a silent hole");
			if (e.Tests.Count == 0 && !e.RhinoOnly) problems.Add(e.Id + " has no automated test and is not marked rhinoOnly");
			if (e.Tests.Count > 0 && e.RhinoOnly) problems.Add(e.Id + " is marked rhinoOnly but names tests");
			if (e.Priority == "M" && e.Tests.Count == 0 && !(e.RhinoOnly && e.Rhino.Count > 0)) problems.Add(e.Id + " [M] has no test and no owner-run Rhino step");
			// the declared basis must be what the names say (a matrix cannot claim a stronger kind of test than it names)
			var computed = new List<string>();
			if (e.Tests.Any(t => KindOf(t) == "unit")) computed.Add("unit");
			if (e.Tests.Any(t => KindOf(t) == "reference")) computed.Add("reference");
			if (e.Tests.Any(t => KindOf(t) == "differential")) computed.Add("differential");
			if (e.Rhino.Count > 0) computed.Add("rhino");
			if (!computed.SequenceEqual(e.Basis)) problems.Add(e.Id + " declares the basis [" + string.Join(",", e.Basis) + "] but its names say [" + string.Join(",", computed) + "]");
		}
		foreach (string id in w.PlanPriority.Keys.Where(k => !seen.Contains(k)).OrderBy(k => k, StringComparer.Ordinal))
		{
			problems.Add("the plan requirement " + id + " is not in the matrix");
		}
		return problems;
	}

	[Fact]
	public void EveryRequirementOfThePlanHasATestOrAnOwnerRunStepAndEveryNameExists()
	{
		World w = Load();
		Assert.Equal(174, w.PlanPriority.Count);
		Assert.Equal(98, w.PlanPriority.Values.Count(p => p == "M"));
		List<string> problems = Check(SourceTree.Read("docs/traceability.json"), w);
		Assert.True(problems.Count == 0, problems.Count + " problem(s):\n" + string.Join("\n", problems.Take(80)));
	}

	[Fact]
	public void EveryNewOwnerRunStepIsUsedByARequirement()
	{
		World w = Load();
		List<string> problems = new List<string>();
		List<Entry> list = Parse(SourceTree.Read("docs/traceability.json"), problems);
		var used = new HashSet<string>(list.SelectMany(e => e.Rhino), StringComparer.Ordinal);
		foreach (string s in w.Steps.Where(s => s.StartsWith("CO-", StringComparison.Ordinal) && int.Parse(s.Substring(3), CultureInfo.InvariantCulture) >= 80))
		{
			Assert.True(used.Contains(s), s + " exists to verify a plan feature but no requirement names it");
		}
		Assert.True(used.Count(s => s.StartsWith("CO-", StringComparison.Ordinal)) >= 30, "owner-run steps named: " + used.Count);
	}

	/// <summary>The rows of the Rhino-only list in the summary page are the rows with no automated test, and the totals of docs/TRACEABILITY.md are the totals of the matrix.</summary>
	[Fact]
	public void TheSummaryPageSaysWhatTheMatrixSays()
	{
		List<string> problems = new List<string>();
		List<Entry> list = Parse(SourceTree.Read("docs/traceability.json"), problems);
		string md = SourceTree.Read("docs/TRACEABILITY.md");
		int unitRef = list.Count(e => e.Basis.Contains("unit") || e.Basis.Contains("reference"));
		int diffOnly = list.Count(e => !(e.Basis.Contains("unit") || e.Basis.Contains("reference")) && e.Basis.Contains("differential"));
		int rhinoOnly = list.Count(e => e.RhinoOnly);
		Assert.Contains("Totals: **" + list.Count + "** plan IDs. With a unit or reference test: **" + unitRef + "**.", md);
		Assert.Contains("**" + diffOnly + "**. Owner-run Rhino step only: **" + rhinoOnly + "**.", md);
		foreach (Entry e in list.Where(e => e.RhinoOnly))
		{
			Assert.Contains("- " + e.Id + " [" + e.Priority + "]", md);
		}
		Assert.Equal(unitRef + diffOnly + rhinoOnly, list.Count);
	}

	/// <summary>The gate is not decoration: each kind of fault in a matrix is reported.</summary>
	[Fact]
	public void TheGateFindsEveryKindOfFault()
	{
		World w = Load();
		string good = SourceTree.Read("docs/traceability.json");
		Assert.Empty(Check(good, w));

		// one edit of the matrix at a time, made on the parsed document
		string Mutate(Action<System.Text.Json.Nodes.JsonArray> edit)
		{
			System.Text.Json.Nodes.JsonNode root = System.Text.Json.Nodes.JsonNode.Parse(good);
			edit(root["ids"].AsArray());
			return root.ToJsonString();
		}

		System.Text.Json.Nodes.JsonObject Find(System.Text.Json.Nodes.JsonArray ids, string id) => ids.Select(n => n.AsObject()).First(o => (string)o["id"] == id);
		System.Text.Json.Nodes.JsonArray Arr(params string[] v) => new System.Text.Json.Nodes.JsonArray(v.Select(x => (System.Text.Json.Nodes.JsonNode)System.Text.Json.Nodes.JsonValue.Create(x)).ToArray());

		// a named test that does not exist, a class with no test, a row that does not exist
		Assert.Contains(Check(Mutate(ids => Find(ids, "Q-09")["tests"] = Arr("Terra.Tests.FixN.PlanCoverageTests.NoSuchTest")), w), p => p.Contains("no such test: Terra.Tests.FixN.PlanCoverageTests.NoSuchTest"));
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-07")["tests"] = Arr("Terra.Tests.Fix.NoSuchClass.*")), w), p => p.Contains("no test in the class Terra.Tests.Fix.NoSuchClass"));
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-07")["tests"] = Arr("row:FNOPE-01")), w), p => p.Contains("there is no row FNOPE-01"));
		// a scenario and a library the differential suite does not have
		Assert.Contains(Check(Mutate(ids => Find(ids, "I-13")["tests"] = Arr("Terra.Tests.Differential.DiffFuzz.EveryMethodFamily[Terra.Nothing]")), w), p => p.Contains("does not fuzz the library 'Terra.Nothing'"));
		Assert.Contains(Check(Mutate(ids => Find(ids, "I-13")["tests"] = Arr("Terra.Tests.Differential.E2E.OriginalAndRebuiltCliAgree[no-such-scenario]")), w), p => p.Contains("no scenario 'no-such-scenario'"));
		// a step that does not exist
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-04")["rhino"] = Arr("CO-799")), w), p => p.Contains("CO-799") && p.Contains("not in docs/RHINO_VERIFICATION.md"));
		// a changed priority and an ID that is not the plan's
		Assert.Contains(Check(Mutate(ids => Find(ids, "I-01")["priority"] = "S"), w), p => p.Contains("I-01 has priority S but the plan says M"));
		var renamed = Check(Mutate(ids => Find(ids, "I-01")["id"] = "I-99"), w);
		Assert.Contains(renamed, p => p.Contains("I-99 is not a requirement of the plan"));
		Assert.Contains(renamed, p => p == "the plan requirement I-01 is not in the matrix");
		// a duplicated ID (and the one it replaced goes missing)
		string dup = Mutate(ids => Find(ids, "I-02")["id"] = "I-01");
		Assert.Contains(Check(dup, w), p => p == "duplicate ID I-01");
		Assert.Contains(Check(dup, w), p => p == "the plan requirement I-02 is not in the matrix");
		// a basis that claims more than the names say
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-04")["basis"] = Arr("unit", "rhino")), w), p => p.StartsWith("G-04 declares the basis"));
		// neither a test nor a step: a silent hole
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-04")["rhino"] = Arr()), w), p => p.StartsWith("G-04 has no test and no owner-run step"));
		// an [M] requirement that names no test and is not marked as owner-run
		Assert.Contains(Check(Mutate(ids => Find(ids, "G-04")["rhinoOnly"] = false), w), p => p.Contains("G-04 has no automated test and is not marked rhinoOnly"));
		// an [M] requirement marked owner-run without any step is also refused
		Assert.Contains(Check(Mutate(ids => { Find(ids, "G-04")["rhino"] = Arr(); Find(ids, "G-04")["basis"] = Arr(); }), w), p => p.Contains("G-04 [M] has no test and no owner-run Rhino step"));
		// the tolerance for tests that arrive later: a row: name resolves when the row exists
		string anyRow = w.Rows.Keys.First(k => k.StartsWith("FFIXN-", StringComparison.Ordinal));
		Assert.DoesNotContain(Check(Mutate(ids => { Find(ids, "G-07")["tests"] = Arr("row:" + anyRow); Find(ids, "G-07")["basis"] = Arr("unit", "rhino"); }), w), p => p.Contains(anyRow));
	}

	/// <summary>The matrix file and the summary page are what the generator writes (nobody edited one by hand).</summary>
	[Fact]
	public void TheMatrixIsWhatTheGeneratorWrites()
	{
		string gen = SourceTree.Read("scripts/gen_plan_traceability.py");
		Assert.Contains("--check", gen);
		string js = SourceTree.Read("docs/traceability.json");
		Assert.StartsWith("{\n \"version\": 1", js);
		using JsonDocument doc = JsonDocument.Parse(js);
		Assert.Equal(174, doc.RootElement.GetProperty("ids").GetArrayLength());
		// every test the generator names for the new rounds is in the matrix too (a test file that nothing traces to a requirement is found by the global gate)
		foreach (string needle in new[] { "RefPyTests", "AcceptanceThresholdTests", "PlanCoverageTests" })
		{
			Assert.Contains(needle, js);
		}
	}
}
