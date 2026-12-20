using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// R1 (global guard): one string-table key is one message. When the texts of the Rhino layer were moved into the string table, two different 1.0.0 texts once shared a key, so one call site printed the other's text
/// (cmd.BuildRunner.2, cmd.TerrainSection.2, cmd.TerrainVerify.2, cmd.TerrainProbe.3, cmd.TerrainOrigin.1/2, cmd.TerrainSettings.1/2 ...). This guard scans the whole Rhino layer
/// (Terra.Plugin, Terra.Rhino, Terra.UI, Terra.Gh) and fails when
///  - a key is used at two call sites with a different number of arguments or a different kind (Loc.T against Loc.F),
///  - a Loc.F call passes a different number of arguments than the {n} placeholders of the English text,
///  - a Loc.T call names a text that has placeholders (they would be printed as "{0}"),
///  - one key is used both as a command prompt (SetCommandPrompt) and as a message (RhinoApp.Write/WriteLine): the two are never the same text,
///  - the French text has other placeholders than the English text.
/// </summary>
[Collection("Localization")]
public sealed class StringKeyUseGuardTests
{
	/// <summary>One use of a string key: where, which helper (T or F), how many format arguments, and the kind of call it sits in (prompt, message, other).</summary>
	internal sealed record KeyUse(string File, int Line, string Helper, int Args, string Role);

	private static readonly Regex KeyCall = new Regex(@"\b(?:Terra\.Core\.)?(?:Loc|Localization|FloraText|PlantsText)\.([TF])\(\s*""([^""]+)""\s*(?=[,)])", RegexOptions.CultureInvariant);

	private static readonly Regex PromptCall = new Regex(@"\.SetCommandPrompt\(", RegexOptions.CultureInvariant);

	private static readonly Regex MessageCall = new Regex(@"RhinoApp\.Write(?:Line)?\(", RegexOptions.CultureInvariant);

	/// <summary>The number of top-level arguments of the call that opens at s[open]; -1 when an argument is a whole array (new object[] ...), whose length the text cannot tell.</summary>
	private static int ArgCount(string s, int open)
	{
		string inner = LiteralEnglishGuardTests.ArgsOf(s, open);
		if (inner.Trim().Length == 0) return 0;
		int depth = 0, count = 1;
		for (int i = 0; i < inner.Length; i++)
		{
			if (LiteralEnglishGuardTests.StringStart(inner, i)) { i = LiteralEnglishGuardTests.StringEnd(inner, i) - 1; continue; }
			char c = inner[i];
			if (c == '\'') { i++; while (i < inner.Length && inner[i] != '\'') i += inner[i] == '\\' ? 2 : 1; continue; }
			if (c == '(' || c == '[' || c == '{') depth++;
			else if (c == ')' || c == ']' || c == '}') depth--;
			else if (c == ',' && depth == 0) count++;
		}
		return count;
	}

	/// <summary>Every use of a literal string key in the given sources: key -> uses.</summary>
	internal static Dictionary<string, List<KeyUse>> Uses(IEnumerable<(string File, string Source)> sources)
	{
		var map = new Dictionary<string, List<KeyUse>>(StringComparer.Ordinal);
		foreach (var (file, source) in sources)
		{
			string s = LiteralEnglishGuardTests.StripComments(source);
			// the spans of the prompt calls and the message calls, to tell the role of each key
			var prompts = new List<(int A, int B)>();
			var messages = new List<(int A, int B)>();
			foreach (Match m in PromptCall.Matches(s)) prompts.Add((m.Index, m.Index + m.Length + LiteralEnglishGuardTests.ArgsOf(s, m.Index + m.Length - 1).Length));
			foreach (Match m in MessageCall.Matches(s)) messages.Add((m.Index, m.Index + m.Length + LiteralEnglishGuardTests.ArgsOf(s, m.Index + m.Length - 1).Length));
			foreach (Match m in KeyCall.Matches(s))
			{
				string helper = m.Groups[1].Value;
				string key = m.Groups[2].Value;
				int open = s.IndexOf('(', m.Index);
				int total = ArgCount(s, open);
				int args = total < 0 ? -1 : total - 1;
				if (total >= 2 && Regex.IsMatch(LiteralEnglishGuardTests.ArgsOf(s, open).Substring(LiteralEnglishGuardTests.ArgsOf(s, open).IndexOf(',') + 1), @"^\s*new\s+(?:object|string)\s*\[")) args = -1;
				string role = prompts.Any(p => m.Index > p.A && m.Index < p.B) ? "prompt" : messages.Any(p => m.Index > p.A && m.Index < p.B) ? "message" : "other";
				int line = s.Take(m.Index).Count(ch => ch == '\n') + 1;
				if (!map.TryGetValue(key, out var list)) map[key] = list = new List<KeyUse>();
				list.Add(new KeyUse(file, line, helper, args, role));
			}
		}
		return map;
	}

	private static int PlaceholderCount(string text)
	{
		// {{ and }} are literal braces
		string t = text.Replace("{{", "").Replace("}}", "");
		var idx = Regex.Matches(t, @"\{(\d+)").Cast<Match>().Select(x => int.Parse(x.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
		return idx.Count == 0 ? 0 : idx.Max() + 1;
	}

	/// <summary>The problems of the key uses against the English and French tables (empty when the keys are used consistently).</summary>
	internal static List<string> Problems(Dictionary<string, List<KeyUse>> uses, IReadOnlyDictionary<string, string> en, IReadOnlyDictionary<string, string> fr)
	{
		var problems = new List<string>();
		foreach (var kv in uses.OrderBy(k => k.Key, StringComparer.Ordinal))
		{
			string key = kv.Key;
			List<KeyUse> list = kv.Value;
			string Where(KeyUse u) => u.File + ":" + u.Line;
			if (!en.TryGetValue(key, out string text)) continue; // a missing key is the business of the other guard
			int placeholders = PlaceholderCount(text);
			foreach (KeyUse u in list)
			{
				if (u.Helper == "T" && placeholders > 0)
					problems.Add(key + " at " + Where(u) + ": Loc.T names a text with " + placeholders + " placeholder(s); the text would be printed with {0} in it (use Loc.F)");
				if (u.Helper == "F" && u.Args >= 0 && u.Args != placeholders)
					problems.Add(key + " at " + Where(u) + ": Loc.F passes " + u.Args + " argument(s), the English text \"" + Shorten(text) + "\" has " + placeholders + " placeholder(s)");
			}
			if (fr.TryGetValue(key, out string frText) && PlaceholderCount(frText) != placeholders)
				problems.Add(key + ": the French text has " + PlaceholderCount(frText) + " placeholder(s), the English text " + placeholders);
			var known = list.Where(u => u.Args >= 0).ToList();
			if (known.Select(u => u.Helper + u.Args).Distinct().Count() > 1)
				problems.Add(key + " is used with different arguments at " + string.Join(" and ", known.Select(u => Where(u) + " (Loc." + u.Helper + ", " + u.Args + " arg)")) + ": two messages share one key");
			if (list.Any(u => u.Role == "prompt") && list.Any(u => u.Role == "message"))
				problems.Add(key + " is used as a command prompt at " + Where(list.First(u => u.Role == "prompt")) + " and as a message at " + Where(list.First(u => u.Role == "message")) + ": two messages share one key");
		}
		return problems;
	}

	private static string Shorten(string s) => s.Length > 60 ? s.Substring(0, 60) + "..." : s;

	private static IEnumerable<(string File, string Source)> RhinoLayer()
	{
		foreach (string f in LiteralEnglishGuardTests.Files())
		{
			yield return (Path.GetRelativePath(RepoRoot.Path, f).Replace('\\', '/'), File.ReadAllText(f));
		}
	}

	[Fact]
	public void NoStringKeyOfTheRhinoLayerIsSharedByTwoDifferentMessages()
	{
		var uses = Uses(RhinoLayer());
		Assert.True(uses.Count > 700, "keys used: " + uses.Count);
		Assert.True(uses.Values.Sum(l => l.Count) > 1000, "key uses: " + uses.Values.Sum(l => l.Count));
		var problems = Problems(uses, Localization.Table("en"), Localization.Table("fr"));
		Assert.True(problems.Count == 0, problems.Count + " string key(s) used inconsistently:\n" + string.Join("\n", problems.Take(40)));
	}

	[Fact]
	public void TheFourCollidingKeysAndTheirSiblingsNowHaveOneTextEach()
	{
		// the second message of each collision has its own key now, in English and in French, and the call site uses it
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		var uses = Uses(RhinoLayer());
		string[] split = { "cmd.BuildRunner.grouped", "cmd.BuildRunner.groupedLocked", "cmd.TerrainSection.start", "cmd.TerrainSection.startNext", "cmd.TerrainVerify.keysOk", "cmd.TerrainVerify.keysMissing",
			"cmd.TerrainProbe.node", "cmd.TerrainProbe.nonode", "cmd.TerrainProbe.unreadable", "cmd.TerrainOrigin.default", "cmd.TerrainOrigin.stored", "cmd.TerrainSettings.redacted", "cmd.TerrainSettings.fullPaths" };
		foreach (string key in split)
		{
			Assert.True(en.ContainsKey(key) && en[key].Length > 0, "English text of " + key);
			Assert.True(fr.ContainsKey(key) && fr[key].Length > 0 && fr[key] != en[key], "French text of " + key);
			Assert.True(uses.ContainsKey(key) && uses[key].Count == 1, key + " is used at exactly one call site");
		}
		// the first texts of the four colliding keys are still there and are used where their text fits
		Assert.Equal("Terrain build cancelled; the document was not changed.", en["cmd.BuildRunner.2"]);
		Assert.Equal("Section end", en["cmd.TerrainSection.2"]);
		Assert.Equal("None of the selected objects is a terrain built by this plug-in.", en["cmd.TerrainVerify.2"]);
		Assert.StartsWith("Rhino ({0:F4}", en["cmd.TerrainProbe.3"]);
		Assert.All(uses["cmd.BuildRunner.2"], u => Assert.Equal(0, u.Args));
		Assert.All(uses["cmd.TerrainSection.2"], u => Assert.Equal(0, u.Args));
		Assert.All(uses["cmd.TerrainVerify.2"], u => Assert.Equal(0, u.Args));
		Assert.All(uses["cmd.TerrainProbe.3"], u => Assert.Equal(11, u.Args));
	}

	[Fact]
	public void TheGuardFailsOnTheFourOriginalCollisionsAndOnOtherMisuse()
	{
		var en = new Dictionary<string, string>
		{
			["cmd.A.2"] = "Build cancelled.",            // the cancel message ...
			["cmd.B.1"] = "Select the curve",
			["cmd.C.3"] = "Rhino ({0:F4}, {1:F4}) -> {2}",
			["cmd.D.1"] = "Zone guessed: {0}",
			["cmd.E.1"] = "Two {0} and {1}",
		};
		var fr = new Dictionary<string, string>(en);
		(string, string) Src(string body) => ("X.cs", "class X { void M() { " + body + " } }");

		// 1. the same key with no argument at one site and one argument at the other (BuildRunner.2)
		var p1 = Problems(Uses(new[] { Src("RhinoApp.WriteLine(Loc.T(\"cmd.A.2\")); RhinoApp.WriteLine(x ? Loc.F(\"cmd.A.1\", n) : Loc.F(\"cmd.A.2\", n));") }), en, fr);
		Assert.Contains(p1, p => p.Contains("cmd.A.2") && p.Contains("Loc.F passes 1 argument"));
		Assert.Contains(p1, p => p.Contains("cmd.A.2") && p.Contains("two messages share one key"));
		// 2. a prompt and a message sharing one key (TerrainVerify.1, TerrainOrigin.1, TerrainSettings.1)
		var p2 = Problems(Uses(new[] { Src("g.SetCommandPrompt(Loc.T(\"cmd.B.1\")); RhinoApp.WriteLine(Loc.T(\"cmd.B.1\"));") }), en, fr);
		Assert.Single(p2);
		Assert.Contains("command prompt", p2[0]);
		// 3. a text with 11 placeholders' worth of arguments printed through T (TerrainProbe.3)
		var p3 = Problems(Uses(new[] { Src("RhinoApp.WriteLine(Loc.T(\"cmd.C.3\"));") }), en, fr);
		Assert.Single(p3);
		Assert.Contains("Loc.T names a text with 3 placeholder(s)", p3[0]);
		// 4. wrong argument count against the placeholders
		var p4 = Problems(Uses(new[] { Src("RhinoApp.WriteLine(Loc.F(\"cmd.E.1\", a));") }), en, fr);
		Assert.Single(p4);
		Assert.Contains("passes 1 argument(s), the English text \"Two {0} and {1}\" has 2", p4[0]);
		// 5. what is right passes: arguments counted at the top level only, nested calls and strings with commas do not count
		var ok = Problems(Uses(new[] { Src("RhinoApp.WriteLine(Loc.F(\"cmd.E.1\", Foo(a, b), \"x, y\")); RhinoApp.WriteLine(Loc.T(\"cmd.B.1\")); g.SetCommandPrompt(x ? Loc.T(\"cmd.D.1x\") : Loc.F(\"cmd.D.1\", new[] { 1, 2 }[0]));") }), en, fr);
		Assert.Empty(ok);
		// 6. a French text with other placeholders
		var frBad = new Dictionary<string, string>(en) { ["cmd.D.1"] = "Zone : {0} {1}" };
		Assert.Single(Problems(Uses(new[] { Src("Loc.F(\"cmd.D.1\", a);") }), en, frBad), p => p.Contains("French"));
		// 7. other helpers and a comment: FloraText.F counts, a commented-out call does not
		Assert.Single(Problems(Uses(new[] { Src("// Loc.T(\"cmd.C.3\")\n FloraText.F(\"cmd.D.1\", a, b);") }), en, fr));
	}
}
