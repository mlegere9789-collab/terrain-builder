using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureTraceabilityTests
{
	private static List<JsonElement> Rows()
	{
		using (JsonDocument doc = JsonDocument.Parse(Kit.Source("docs/traceability_expansion.json")))
		{
			return doc.RootElement.GetProperty("rows").EnumerateArray().Select(e => e.Clone()).Where(e => e.GetProperty("id").GetString().StartsWith("FFIG-", StringComparison.Ordinal)).ToList();
		}
	}

	[Fact]
	public void EveryFigureRowNamesRealTests()
	{
		List<JsonElement> rows = Rows();
		Assert.True(rows.Count >= 36, "rows: " + rows.Count);
		Assert.Equal(rows.Count, rows.Select(r => r.GetProperty("id").GetString()).Distinct().Count());
		System.Reflection.Assembly asm = typeof(FigureTraceabilityTests).Assembly;
		int named = 0;
		foreach (JsonElement r in rows)
		{
			string id = r.GetProperty("id").GetString();
			Assert.Equal("M-FIGURES", r.GetProperty("module").GetString());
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
	public void EveryFigureTestClassIsTraced()
	{
		HashSet<string> used = new HashSet<string>(Rows().SelectMany(r => r.GetProperty("tests").EnumerateArray().Select(t => t.GetString().Substring(0, t.GetString().LastIndexOf('.')))));
		foreach (Type t in typeof(FigureTraceabilityTests).Assembly.GetTypes().Where(x => x.Namespace == "Terra.Tests.Figures" && x.IsPublic && x.GetMethods().Any(m => m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0)))
		{
			Assert.True(used.Contains(t.FullName), t.Name + " is not named by any traceability row");
		}
	}

	[Fact]
	public void EveryCommandAndMessageCodeIsCovered()
	{
		string json = Kit.Source("docs/traceability_expansion.json");
		foreach (string c in new[] { "TerrainFigure", "TerrainCrowd", "TerrainFigureEdit" })
		{
			Assert.Contains(c, json);
		}
		string doc = Kit.Source("docs/MESSAGE_CODES.md");
		foreach (string code in new[] { "E1320", "E1321", "E1322", "E1323", "E1324", "W1330", "W1331", "W1332", "W1333", "W1334", "I1335", "I1336" })
		{
			Assert.Contains(code, doc);
		}
		// every public test of the module is named by a row
		HashSet<string> used = new HashSet<string>(Rows().SelectMany(r => r.GetProperty("tests").EnumerateArray().Select(t => t.GetString())));
		List<string> unnamed = new List<string>();
		foreach (Type t in typeof(FigureTraceabilityTests).Assembly.GetTypes().Where(x => x.Namespace == "Terra.Tests.Figures" && x.IsPublic))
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
	}
}
