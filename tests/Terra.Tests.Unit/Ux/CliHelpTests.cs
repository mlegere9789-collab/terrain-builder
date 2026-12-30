using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>F12: terra help lists every command with a summary and its usage, a wrong command line gives a clean message with the usage (never a stack trace), and the language flag is the same everywhere.</summary>
[Collection("Localization")]
public sealed class CliHelpTests
{
	private static (int code, string output, string error) RunTerra(params string[] args)
	{
		lock (Terra.Tests.FixM.ConsoleGate.Lock)
		{
			TextWriter oldOut = Console.Out;
			TextWriter oldErr = Console.Error;
			bool oldFrench = Localization.French;
			StringWriter o = new StringWriter();
			StringWriter e = new StringWriter();
			try
			{
				Console.SetOut(o);
				Console.SetError(e);
				Localization.French = false;
				int code = global::Cli.Run(args);
				return (code, o.ToString(), e.ToString());
			}
			finally
			{
				Console.SetOut(oldOut);
				Console.SetError(oldErr);
				Localization.French = oldFrench;
			}
		}
	}

	private static bool LooksLikeStackTrace(string text)
	{
		return Regex.IsMatch(text, @"^\s+at \S+\(", RegexOptions.Multiline) || text.Contains("Unhandled exception") || text.Contains("System.IndexOutOfRange");
	}

	[Fact]
	public void EveryVerbOfTheDispatcherIsInTheHelpTableAndTheTableHasNoOtherVerb()
	{
		string src = File.ReadAllText(Path.Combine(RepoRoot.Path, "src/Terra.Cli/Cli.cs"));
		int from = src.IndexOf("private static int RunVerb", StringComparison.Ordinal);
		src = src.Substring(from, src.IndexOf("default:", from, StringComparison.Ordinal) - from);
		var dispatched = Regex.Matches(src, "case \"([a-z][a-z0-9-]*)\":").Select(m => m.Groups[1].Value)
			.Concat(global::Terra.Pipeline.DerivedCommands.Commands).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToList();
		var listed = CliHelp.Verbs.Select(v => v.Name).OrderBy(v => v, StringComparer.Ordinal).ToList();
		Assert.Equal(dispatched, listed);
		Assert.Equal(listed.Count, listed.Distinct().Count());
	}

	[Fact]
	public void HelpListsEveryCommandWithASummaryInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			var r = RunTerra("help", "--lang", lang);
			Assert.Equal(0, r.code);
			foreach (CliVerb v in CliHelp.Verbs)
			{
				Assert.Contains(v.Name, r.output);
			}
			bool was = Localization.French;
			try
			{
				Localization.French = lang == "fr";
				foreach (CliVerb v in CliHelp.Verbs)
				{
					string s = CliHelp.Summary(v.Name);
					Assert.True(s.Length > 10 && !s.StartsWith("cli.verb."), v.Name + ": " + lang);
					Assert.Contains(s, r.output);
				}
			}
			finally
			{
				Localization.French = was;
			}
		}
		Assert.NotEqual(RunTerra("help", "--lang", "fr").output, RunTerra("help", "--lang", "en").output);
	}

	[Fact]
	public void EveryCommandHasUsageLinesStartingWithItsName()
	{
		foreach (CliVerb v in CliHelp.Verbs)
		{
			Assert.NotEmpty(v.Usage);
			Assert.All(v.Usage, u => Assert.StartsWith("terra " + v.Name, u));
			var r = RunTerra("help", v.Name);
			Assert.Equal(0, r.code);
			Assert.Contains(CliHelp.ExpandNotes(v.Usage[0]), r.output);   // the prose of a usage line is a note of the string table (QC12-12)
			var r2 = RunTerra(v.Name, "--help");
			Assert.Equal(0, r2.code);
			Assert.Equal(r.output, r2.output);
		}
	}

	[Theory]
	[InlineData("--help")]
	[InlineData("-h")]
	[InlineData("help")]
	public void NoCommandAndHelpFlagsPrintTheListAndSucceed(string flag)
	{
		var r = RunTerra(flag);
		Assert.Equal(0, r.code);
		Assert.Contains("place", r.output);
		Assert.Contains("Terrain Builder", r.output);
		Assert.Empty(r.error);
		Assert.Equal(RunTerra().output, r.output);
	}

	[Fact]
	public void VersionIsPrintedFromTheOneVersionSource()
	{
		var r = RunTerra("--version");
		Assert.Equal(0, r.code);
		Assert.Equal("terra " + ProductInfo.Version + Environment.NewLine, r.output);
		Assert.Matches(@"^\d+\.\d+\.\d+$", ProductInfo.Version);
	}

	[Theory]
	[InlineData("build")]
	[InlineData("export")]
	[InlineData("report")]
	[InlineData("rebuild-compare")]
	[InlineData("estimate")]
	public void ACommandWithoutItsFileGivesACleanMessageAndTheUsage(string verb)
	{
		var r = RunTerra(verb);
		Assert.Equal(2, r.code);
		Assert.Contains("terra " + verb, r.error);
		Assert.Contains("Usage:", r.error);
		Assert.Contains(CliHelp.Find(verb).Usage[0], r.error);
		Assert.False(LooksLikeStackTrace(r.error), r.error);
	}

	[Fact]
	public void AMissingFileAndABadNumberGiveACleanMessageNotAStackTrace()
	{
		string missing = Path.Combine(Path.GetTempPath(), "terra-no-such-" + Guid.NewGuid().ToString("N") + ".terrajob");
		var r = RunTerra("build", missing);
		Assert.Equal(2, r.code);
		Assert.Contains("not found", r.error);
		Assert.False(LooksLikeStackTrace(r.error), r.error);
		var n = RunTerra("golden", "--tile-nodes", "many");
		Assert.Equal(2, n.code);
		Assert.Contains("terra golden", n.error);
		Assert.False(LooksLikeStackTrace(n.error), n.error);
	}

	[Fact]
	public void AnUnknownCommandSaysSoAndSuggestsTheClosestOne()
	{
		var r = RunTerra("bild");
		Assert.Equal(2, r.code);
		Assert.Contains("\"bild\"", r.error);
		Assert.Contains("terra help", r.error);
		var h = RunTerra("help", "bild");
		Assert.Equal(2, h.code);
		Assert.Contains("build", h.output);
	}

	[Fact]
	public void TheDebugFlagKeepsTheTechnicalDetails()
	{
		Assert.ThrowsAny<Exception>(() => RunTerra("--debug", "build"));
	}

	[Fact]
	public void OneLanguageFlagWorksForEveryCommandAndFrenchIsAnAlias()
	{
		var viaLang = RunTerra("help", "--lang", "fr");
		var viaEquals = RunTerra("help", "--lang=fr");
		var viaFrench = RunTerra("help", "--french");
		Assert.Equal(viaLang.output, viaEquals.output);
		Assert.Equal(viaLang.output, viaFrench.output);
		Assert.Contains("Utilisation", viaLang.output);
		var bad = RunTerra("help", "--lang", "xx");
		Assert.Equal(2, bad.code);
		Assert.Contains("--lang en", bad.error);
	}

	[Fact]
	public void TheLanguageFlagIsGivenToEachCommandInTheSpellingItsParserReads()
	{
		bool was = Localization.French;
		try
		{
			SpellingChecks();
		}
		finally
		{
			Localization.French = was;
		}
	}

	private static void SpellingChecks()
	{
		// city and env read --french; the commands with a --lang parser read --lang; the others read neither and must not get a stray word
		string[] city = CliHelp.NormaliseLanguage(new[] { "city", "a.laz", "--lang", "fr" }, out bool? f1, out string e1);
		Assert.Equal(new[] { "city", "a.laz", "--french" }, city);
		Assert.True(f1);
		string[] env = CliHelp.NormaliseLanguage(new[] { "env", "--french", "--lat", "1" }, out bool? f2, out _);
		Assert.Equal(new[] { "env", "--lat", "1", "--french" }, env);
		string[] site = CliHelp.NormaliseLanguage(new[] { "report", "--site", "--lang", "fr" }, out _, out _);
		Assert.Contains("--french", site);
		string[] place = CliHelp.NormaliseLanguage(new[] { "place", "Valparaiso", "--french" }, out _, out _);
		Assert.Equal(new[] { "place", "Valparaiso", "--lang", "fr" }, place);
		string[] audit = CliHelp.NormaliseLanguage(new[] { "audit", "a.tif", "--lang", "fr" }, out bool? f3, out _);
		Assert.Equal(new[] { "audit", "a.tif" }, audit);
		Assert.True(f3);
		string[] nolang = CliHelp.NormaliseLanguage(new[] { "audit", "a.tif" }, out bool? f4, out _);
		Assert.Equal(new[] { "audit", "a.tif" }, nolang);
		Assert.Null(f4);
		Assert.Null(CliHelp.NormaliseLanguage(new[] { "place", "--lang", "de" }, out _, out string err));
		Assert.Contains("de", err);
	}

	[Fact]
	public void TheSourceNoLongerPointsToTheSourceCode()
	{
		string src = File.ReadAllText(Path.Combine(RepoRoot.Path, "src/Terra.Cli/Cli.cs"));
		Assert.DoesNotContain("see source headers", src);
		Assert.DoesNotContain("TinCommands.cs lists", src);
	}
}

/// <summary>The repository root, found from the test assembly's folder.</summary>
internal static class RepoRoot
{
	public static string Path
	{
		get
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !File.Exists(System.IO.Path.Combine(d, "Terrain.sln")))
			{
				d = System.IO.Path.GetDirectoryName(d);
			}
			return d ?? throw new InvalidOperationException("Terrain.sln not found above " + AppContext.BaseDirectory);
		}
	}
}

/// <summary>The traceability rows of the user-experience fixes name tests that exist.</summary>
[Xunit.Collection("Localization")]
public sealed class UxTraceabilityTests
{
	[Fact]
	public void EveryUxFixRowNamesRealTestsAndEveryUxTestIsNamedByARow()
	{
		using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot.Path, "docs/traceability_expansion.json")));
		var rows = doc.RootElement.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("id").GetString().StartsWith("FUX-", StringComparison.Ordinal)).ToList();
		Assert.True(rows.Count >= 11);
		var named = new HashSet<string>();
		System.Reflection.Assembly asm = typeof(UxTraceabilityTests).Assembly;
		foreach (var row in rows)
		{
			var tests = row.GetProperty("tests").EnumerateArray().Select(t => t.GetString()).ToList();
			Assert.NotEmpty(tests);
			foreach (string t in tests)
			{
				int dot = t.LastIndexOf('.');
				Type type = asm.GetType(t.Substring(0, dot));
				Assert.True(type != null, t);
				Assert.True(type.GetMethod(t.Substring(dot + 1)) != null, t);
				named.Add(t);
			}
		}
		foreach (Type type in asm.GetTypes().Where(x => x.Namespace == "Terra.Tests.Ux" && x != typeof(UxTraceabilityTests)))
		{
			foreach (var m in type.GetMethods().Where(x => x.GetCustomAttributes(typeof(FactAttribute), false).Length + x.GetCustomAttributes(typeof(TheoryAttribute), false).Length > 0))
			{
				Assert.True(named.Contains(type.FullName + "." + m.Name), type.FullName + "." + m.Name + " is not named by a FUX row");
			}
		}
	}
}
