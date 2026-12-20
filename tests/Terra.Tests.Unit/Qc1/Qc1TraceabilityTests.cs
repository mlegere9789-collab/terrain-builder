using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>The traceability rows of the second-audit fixes (module QC1) name tests that exist, and every test of the round is named by a row.</summary>
public sealed class Qc1TraceabilityTests
{
	private static List<(string id, List<string> tests)> Rows()
	{
		using JsonDocument doc = JsonDocument.Parse(SourceTree.Read("docs/traceability_expansion.json"));
		var list = new List<(string, List<string>)>();
		foreach (JsonElement r in doc.RootElement.GetProperty("rows").EnumerateArray())
		{
			if (r.GetProperty("module").GetString() == "QC1")
			{
				list.Add((r.GetProperty("id").GetString(), r.GetProperty("tests").EnumerateArray().Select(t => t.GetString()).ToList()));
			}
		}
		return list;
	}

	private static HashSet<string> RoundTests()
	{
		var set = new HashSet<string>(StringComparer.Ordinal);
		foreach (Type t in typeof(Qc1TraceabilityTests).Assembly.GetTypes().Where(t => t.Namespace == "Terra.Tests.Qc1"))
		{
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
			{
				if (m.GetCustomAttributes().Any(a => a.GetType().Name is "FactAttribute" or "TheoryAttribute"))
				{
					set.Add(t.FullName + "." + m.Name);
				}
			}
		}
		return set;
	}

	[Fact]
	public void EveryQc1RowNamesRealTests()
	{
		HashSet<string> real = RoundTests();
		var rows = Rows();
		Assert.True(rows.Count >= 10, "rows: " + rows.Count);
		foreach ((string id, List<string> tests) in rows)
		{
			Assert.StartsWith("FQC1-", id);
			Assert.NotEmpty(tests);
			foreach (string t in tests)
			{
				Assert.True(real.Contains(t), id + " names a test that does not exist: " + t);
			}
		}
		Assert.Equal(rows.Count, rows.Select(r => r.id).Distinct().Count());
	}

	[Fact]
	public void EveryQc1TestIsCoveredByARow()
	{
		var named = new HashSet<string>(Rows().SelectMany(r => r.tests), StringComparer.Ordinal);
		var missing = RoundTests().Where(t => !named.Contains(t) && !t.StartsWith("Terra.Tests.Qc1.Qc1TraceabilityTests.", StringComparison.Ordinal)).OrderBy(t => t, StringComparer.Ordinal).ToList();
		Assert.True(missing.Count == 0, "tests with no traceability row:\n" + string.Join("\n", missing));
	}
}
