using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Terra.Tests.Intent;

public class IntentTraceabilityTests
{
	private static List<JsonElement> Rows()
	{
		using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(IntentEval.Source("docs/traceability_expansion.json"))))
		{
			return doc.RootElement.GetProperty("rows").EnumerateArray().Select(e => e.Clone()).Where(e => e.GetProperty("id").GetString().StartsWith("FM4-", StringComparison.Ordinal)).ToList();
		}
	}

	[Fact]
	public void EveryIntentRowNamesRealTests()
	{
		List<JsonElement> rows = Rows();
		Assert.True(rows.Count >= 16, "rows: " + rows.Count);
		Assert.Equal(rows.Count, rows.Select(r => r.GetProperty("id").GetString()).Distinct().Count());
		System.Reflection.Assembly asm = typeof(IntentTraceabilityTests).Assembly;
		int named = 0;
		foreach (JsonElement r in rows)
		{
			string id = r.GetProperty("id").GetString();
			Assert.Equal("M4-INTENT", r.GetProperty("module").GetString());
			Assert.True(r.GetProperty("feature").GetString().Length > 30, id);
			JsonElement tests = r.GetProperty("tests");
			Assert.True(tests.GetArrayLength() >= 2, id + " names too few tests");
			foreach (JsonElement t in tests.EnumerateArray())
			{
				string name = t.GetString();
				int dot = name.LastIndexOf('.');
				Type type = asm.GetType(name.Substring(0, dot));
				Assert.True(type != null, id + ": no test class " + name);
				System.Reflection.MethodInfo m = type.GetMethod(name.Substring(dot + 1));
				Assert.True(m != null, id + ": no test method " + name);
				Assert.True(m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0, id + ": " + name + " is not a test");
				named++;
			}
		}
		Assert.True(named >= 120, "tests named: " + named);
	}

	[Fact]
	public void EveryIntentTestIsNamedByARowAndTheCommandAndCodesAreCovered()
	{
		HashSet<string> used = new HashSet<string>(Rows().SelectMany(r => r.GetProperty("tests").EnumerateArray().Select(t => t.GetString())));
		List<string> unnamed = new List<string>();
		foreach (Type t in typeof(IntentTraceabilityTests).Assembly.GetTypes().Where(x => x.Namespace == "Terra.Tests.Intent" && x.IsPublic && x != typeof(IntentTraceabilityTests)))
		{
			foreach (System.Reflection.MethodInfo m in t.GetMethods().Where(x => x.DeclaringType == t && x.GetCustomAttributes(typeof(FactAttribute), true).Length + x.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0))
			{
				if (!used.Contains(t.FullName + "." + m.Name))
				{
					unnamed.Add(t.Name + "." + m.Name);
				}
			}
		}
		Assert.True(unnamed.Count == 0, "tests that no row names: " + string.Join(", ", unnamed));
		string json = File.ReadAllText(IntentEval.Source("docs/traceability_expansion.json"));
		Assert.Contains("TerrainDo", File.ReadAllText(IntentEval.Source("docs/INTENT.md")));
		string codes = File.ReadAllText(IntentEval.Source("docs/MESSAGE_CODES.md"));
		foreach (string code in Terra.Intent.IntentMessages.Codes)
		{
			Assert.Contains(code, codes);
		}
		Assert.Contains("M4-INTENT", json);
	}
}
