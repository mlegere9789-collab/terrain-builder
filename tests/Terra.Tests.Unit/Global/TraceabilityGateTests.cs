using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// One gate over docs/traceability_expansion.json: every row names tests that really exist, every Fact and Theory of the suite is named by at least one row, and ids are unique.
/// The file has one array, <c>rows</c> (the Sun module's older <c>items</c> were migrated into it with the ids F2-xx).
/// </summary>
public class TraceabilityGateTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant;

	/// <summary>The other test projects of the repository (property, golden-dataset and Rhino-layer tests). They are separate assemblies, so their tests are found in their source files (a file-scoped namespace, then each class, then each method that follows a Fact or Theory attribute).</summary>
	private static readonly string[] OtherTestProjects = { "Terra.Tests.Property", "Terra.Tests.Golden", "Terra.Tests.Rhino" };

	/// <summary>Every test of the other test projects as Namespace.Class.Method, read from their sources.</summary>
	internal static SortedSet<string> OtherProjectTests()
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string project in OtherTestProjects)
		{
			string dir = Repo.Full("tests/" + project);
			if (!Directory.Exists(dir))
			{
				continue;
			}
			foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
			{
				if (file.Contains(System.IO.Path.DirectorySeparatorChar + "obj" + System.IO.Path.DirectorySeparatorChar) || file.Contains(System.IO.Path.DirectorySeparatorChar + "bin" + System.IO.Path.DirectorySeparatorChar))
				{
					continue;
				}
				string text = File.ReadAllText(file);
				Match ns = Regex.Match(text, @"^namespace\s+([\w.]+)\s*;", RegexOptions.Multiline | RegexOptions.CultureInvariant);
				if (!ns.Success)
				{
					continue;
				}
				string cls = null;
				bool pending = false;
				foreach (string raw in text.Split('\n'))
				{
					string line = raw.Trim();
					Match c = Regex.Match(line, @"^(?:public|internal)\s+(?:sealed\s+|static\s+|abstract\s+)*class\s+(\w+)", RegexOptions.CultureInvariant);
					if (c.Success)
					{
						cls = c.Groups[1].Value;
						pending = false;
						continue;
					}
					if (line.StartsWith("[Fact", StringComparison.Ordinal) || line.StartsWith("[Theory", StringComparison.Ordinal) || (line.StartsWith("[", StringComparison.Ordinal) && (line.Contains("Fact]") || line.Contains("Fact,") || line.Contains("Theory]") || line.Contains("Theory,"))))
					{
						pending = true;
						continue;
					}
					if (pending)
					{
						Match m = Regex.Match(line, @"^public\s+(?:async\s+)?(?:void|Task)\s+(\w+)\s*\(", RegexOptions.CultureInvariant);
						if (m.Success && cls != null)
						{
							set.Add(ns.Groups[1].Value + "." + cls + "." + m.Groups[1].Value);
							pending = false;
						}
						else if (!line.StartsWith("[", StringComparison.Ordinal) && line.Length > 0)
						{
							pending = false;
						}
					}
				}
			}
		}
		return set;
	}

	/// <summary>Every public test method of the suite as Namespace.Class.Method (nested classes use +), the tests of the other test projects included.</summary>
	internal static SortedSet<string> AllTests()
	{
		SortedSet<string> all = new SortedSet<string>(StringComparer.Ordinal);
		all.UnionWith(OtherProjectTests());
		foreach (Type t in typeof(TraceabilityGateTests).Assembly.GetTypes())
		{
			if (t.Namespace == null || !t.Namespace.StartsWith("Terra.Tests", StringComparison.Ordinal))
			{
				continue;
			}
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
			{
				if (m.GetCustomAttributes(inherit: true).Any(a => a is FactAttribute))
				{
					all.Add(t.FullName + "." + m.Name);
				}
			}
		}
		return all;
	}

	internal sealed class Row
	{
		public string Id = "";
		public string Module = "";
		public string Feature = "";
		public List<string> Tests = new List<string>();
	}

	/// <summary>The violations of one traceability document against the tests that exist.</summary>
	internal static List<string> Check(string json, ISet<string> existing, IEnumerable<string> mustBeTraced, IEnumerable<string> exempt)
	{
		List<string> problems = new List<string>();
		using JsonDocument doc = JsonDocument.Parse(json);
		JsonElement root = doc.RootElement;
		if (root.TryGetProperty("items", out _))
		{
			problems.Add("the legacy 'items' array is still there: migrate it into 'rows'");
		}
		if (!root.TryGetProperty("rows", out JsonElement rowsEl) || rowsEl.ValueKind != JsonValueKind.Array)
		{
			problems.Add("there is no 'rows' array");
			return problems;
		}
		HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
		HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
		foreach (JsonElement r in rowsEl.EnumerateArray())
		{
			string id = r.TryGetProperty("id", out JsonElement i) ? i.GetString() ?? "" : "";
			if (!Regex.IsMatch(id, @"^F[A-Z0-9]+-\d{2,3}$", Opt))
			{
				problems.Add("bad row id '" + id + "'");
			}
			if (!ids.Add(id))
			{
				problems.Add("duplicate row id " + id);
			}
			if (!r.TryGetProperty("module", out JsonElement mo) || (mo.GetString() ?? "").Length == 0)
			{
				problems.Add(id + " has no module");
			}
			if (!r.TryGetProperty("feature", out JsonElement fe) || (fe.GetString() ?? "").Trim().Length < 15)
			{
				problems.Add(id + " has no feature text (at least 15 characters)");
			}
			if (!r.TryGetProperty("tests", out JsonElement te) || te.ValueKind != JsonValueKind.Array || te.GetArrayLength() == 0)
			{
				problems.Add(id + " names no test");
				continue;
			}
			foreach (JsonElement t in te.EnumerateArray())
			{
				string name = t.GetString() ?? "";
				if (!existing.Contains(name))
				{
					problems.Add(id + " names a test that does not exist: " + name);
				}
				named.Add(name);
			}
		}
		HashSet<string> ex = new HashSet<string>(exempt, StringComparer.Ordinal);
		foreach (string t in mustBeTraced)
		{
			if (!named.Contains(t) && !ex.Contains(t))
			{
				problems.Add("a test that no row names: " + t);
			}
		}
		return problems;
	}

	/// <summary>Tests that are infrastructure, not features, and need no row. Kept empty on purpose: add a row instead.</summary>
	private static readonly string[] Exempt = Array.Empty<string>();

	[Fact]
	public void EveryRowNamesRealTestsAndEveryTestIsTraced()
	{
		SortedSet<string> all = AllTests();
		Assert.True(all.Count > 1500, "tests found: " + all.Count);
		List<string> problems = Check(Repo.Read("docs/traceability_expansion.json"), all, all, Exempt);
		Assert.True(problems.Count == 0, problems.Count + " problem(s):\n" + string.Join("\n", problems.Take(Environment.GetEnvironmentVariable("TERRA_GUARD_ALL") == "1" ? int.MaxValue : 60)));
	}

	[Fact]
	public void TheGateFindsTheFourKindsOfProblem()
	{
		SortedSet<string> existing = new SortedSet<string>(StringComparer.Ordinal) { "T.A.One", "T.A.Two", "T.A.Three" };
		string good = "{\"rows\":[{\"id\":\"FX-01\",\"module\":\"M\",\"feature\":\"a feature long enough\",\"tests\":[\"T.A.One\",\"T.A.Two\",\"T.A.Three\"]}]}";
		Assert.Empty(Check(good, existing, existing, Exempt));
		string dup = "{\"rows\":[{\"id\":\"FX-01\",\"module\":\"M\",\"feature\":\"a feature long enough\",\"tests\":[\"T.A.One\"]},{\"id\":\"FX-01\",\"module\":\"M\",\"feature\":\"another long enough\",\"tests\":[\"T.A.Two\",\"T.A.Three\"]}]}";
		Assert.Contains(Check(dup, existing, existing, Exempt), p => p.StartsWith("duplicate row id", StringComparison.Ordinal));
		string ghost = "{\"rows\":[{\"id\":\"FX-01\",\"module\":\"M\",\"feature\":\"a feature long enough\",\"tests\":[\"T.A.One\",\"T.A.Two\",\"T.A.Three\",\"T.A.Nope\"]}]}";
		Assert.Contains(Check(ghost, existing, existing, Exempt), p => p.Contains("does not exist: T.A.Nope"));
		string untraced = "{\"rows\":[{\"id\":\"FX-01\",\"module\":\"M\",\"feature\":\"a feature long enough\",\"tests\":[\"T.A.One\",\"T.A.Two\"]}]}";
		Assert.Contains(Check(untraced, existing, existing, Exempt), p => p == "a test that no row names: T.A.Three");
		Assert.Empty(Check(untraced, existing, existing, new[] { "T.A.Three" }));
		string legacy = "{\"rows\":[],\"items\":[]}";
		Assert.Contains(Check(legacy, existing, new string[0], Exempt), p => p.Contains("legacy 'items'"));
		string noTests = "{\"rows\":[{\"id\":\"FX-02\",\"module\":\"M\",\"feature\":\"a feature long enough\",\"tests\":[]}]}";
		Assert.Contains(Check(noTests, existing, new string[0], Exempt), p => p.Contains("names no test"));
	}

	[Fact]
	public void RowsOfEveryModuleExistAndIdsFollowTheirModule()
	{
		using JsonDocument doc = JsonDocument.Parse(Repo.Read("docs/traceability_expansion.json"));
		Dictionary<string, int> byModule = new Dictionary<string, int>();
		foreach (JsonElement r in doc.RootElement.GetProperty("rows").EnumerateArray())
		{
			string m = r.GetProperty("module").GetString();
			byModule[m] = byModule.TryGetValue(m, out int n) ? n + 1 : 1;
		}
		foreach (string want in new[] { "M1-CITY", "M-MATERIALS", "M3 Env", "M-FLORA", "M-FIGURES", "M5-PLANTS", "M6 Render", "A1", "M2 Sun" })
		{
			Assert.True(byModule.ContainsKey(want), "no row for the module " + want);
		}
		Assert.True(byModule.Values.Sum() > 300, "rows: " + byModule.Values.Sum());
	}
}
