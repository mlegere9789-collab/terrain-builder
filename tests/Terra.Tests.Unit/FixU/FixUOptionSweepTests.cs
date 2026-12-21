using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Ux;
using Terra.Tests.FixG;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 m-9: every command of "terra help" refuses an option it does not know, with the usage line, and no command makes a file or a folder whose name begins with two hyphens (an option taken for a name).
/// The vocabulary of the options is the one of the source (tools/fixu/gen_cli_vocab.py); the test checks that it is complete.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixUOptionSweepTests
{
	/// <summary>Commands that run for a long time or wait for ever when called with arguments that happen to be valid, or change the person's own settings: they are covered by the unknown-option test only.</summary>
	private static readonly string[] NotSwept = { "serve", "bench", "fuzz", "scale", "prof", "estimate-bench", "fit-estimator", "selftest", "known-answer", "golden", "recent", "package", "refdump" };

	public static IEnumerable<object[]> Verbs() => CliHelp.Verbs.Select(v => new object[] { v.Name });

	[Theory]
	[MemberData(nameof(Verbs))]
	public void EveryCommand_RefusesAnUnknownOption_WithTheUsageLine_AndDoesNothing(string verb)
	{
		string dir = FixUKit.NewDir("sw");
		try
		{
			// the request of "terra do" is free text: it comes first there
			string[] first = (verb == "do") ? new[] { verb, "show the sun", "--no-such-option-zzz" } : new[] { verb, "--no-such-option-zzz" };
			var r = CliHarness.Run(dir, first);
			Assert.Equal(2, r.Code);
			Assert.Contains("[E1280 BLOCK] --no-such-option-zzz is not an option of terra " + verb + ".", r.Err);
			Assert.Contains("Usage:", r.Err);
			Assert.Contains("terra " + verb, r.Err.Substring(r.Err.IndexOf("Usage:", StringComparison.Ordinal)));
			Assert.Empty(Directory.GetFileSystemEntries(dir));
			// after some arguments, and with the value form
			var r2 = CliHarness.Run(dir, verb, "a", "b", "--no-such-option-zzz=1");
			Assert.Equal(2, r2.Code);
			Assert.Contains("E1280", r2.Err);
			Assert.Empty(Directory.GetFileSystemEntries(dir));
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheRefusalIsInFrenchInAFrenchRun_AndTheUsageIsStillTheUsage()
	{
		string dir = FixUKit.NewDir("swfr");
		try
		{
			var r = CliHarness.Run(dir, "build", "--no-such-option-zzz", "--lang", "fr");
			Assert.Equal(2, r.Code);
			Assert.Contains("[E1280 BLOCAGE] --no-such-option-zzz n'est pas une option de terra build.", r.Err);
			Assert.Contains("Utilisation", r.Err);
			Assert.Contains("terra build job.terrajob", r.Err);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Theory]
	[MemberData(nameof(Verbs))]
	public void NoCommand_MakesAFileOrFolderNamedLikeAnOption(string verb)
	{
		if (NotSwept.Contains(verb))
		{
			return;
		}
		string dir = FixUKit.NewDir("sw2");
		try
		{
			string outDir = Path.Combine(dir, "out");
			string[][] vectors =
			{
				new[] { verb, "--out", outDir },
				new[] { verb, "x", "--out", outDir },
				new[] { verb, "x", "y", "--out", outDir },
				new[] { verb, "x", "y", "z", "--out", outDir },
				new[] { verb, "--out", outDir, "--format", "obj" },
				new[] { verb, "list", "--out", outDir },
				new[] { verb, "bake", "x", "--out", outDir },
				new[] { verb, "bake", "grass-lawn", "--size", "64", "--out", outDir },      // a material that exists: the folder is made, from --out
				new[] { verb, "sky", "clear-noon", "--width", "64", "--out", Path.Combine(outDir, "sky.hdr") },
				new[] { verb, "info", "--out", outDir },
			};
			foreach (string[] v in vectors)
			{
				CliHarness.Run(dir, v);
				string bad = Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories).Select(Path.GetFileName).FirstOrDefault(n => n.StartsWith("--", StringComparison.Ordinal));
				Assert.True(bad == null, "terra " + string.Join(" ", v) + " made \"" + bad + "\"");
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void Golden_TakesTheFolderOnlyWhenOneIsGiven()
	{
		string dir = FixUKit.NewDir("gold");
		try
		{
			var r = CliHarness.Run(dir, "golden", "--tile-nodes", "6");
			Assert.Equal(0, r.Code);
			Assert.True(Directory.Exists(Path.Combine(dir, "golden")));
			Assert.False(Directory.Exists(Path.Combine(dir, "--tile-nodes")));
			var r2 = CliHarness.Run(dir, "golden", "tiles-nairobi", "--tile-nodes", "6");
			Assert.Equal(0, r2.Code);
			Assert.True(Directory.Exists(Path.Combine(dir, "tiles-nairobi")));
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void MaterialsBake_AndSky_TakeTheirOutputFromOutOrAFolderNotFromAnOption()
	{
		string dir = FixUKit.NewDir("mat");
		try
		{
			var viaOut = CliHarness.Run(dir, "materials", "bake", "grass-lawn", "--size", "64", "--out", Path.Combine(dir, "textures"));
			Assert.Equal(0, viaOut.Code);
			Assert.True(File.Exists(Path.Combine(dir, "textures", "grass-lawn.material.json")));
			Assert.False(Directory.Exists(Path.Combine(dir, "--out")));
			var positional = CliHarness.Run(dir, "materials", "bake", "grass-lawn", Path.Combine(dir, "pos"), "--size", "64");
			Assert.Equal(0, positional.Code);
			Assert.True(File.Exists(Path.Combine(dir, "pos", "grass-lawn.material.json")));
			var wrong = CliHarness.Run(dir, "materials", "bake", "grass-lawn", "--size", "64");
			Assert.Equal(2, wrong.Code);
			Assert.Contains("E1281", wrong.Err);
			Assert.False(Directory.Exists(Path.Combine(dir, "--size")));
			var sky = CliHarness.Run(dir, "materials", "sky", "clear-noon", "--width", "64", "--out", Path.Combine(dir, "sky.hdr"));
			Assert.Equal(0, sky.Code);
			Assert.True(File.Exists(Path.Combine(dir, "sky.hdr")));
			Assert.False(File.Exists(Path.Combine(dir, "--width")));
			Assert.False(File.Exists(Path.Combine(dir, "--out")));
			Assert.Equal(2, CliHarness.Run(dir, "materials", "sky", "clear-noon", "--width", "64").Code);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheOptionVocabulary_IsTheOptionWordsOfTheSource()
	{
		Regex rx = new Regex(@"(?<![A-Za-z0-9_-])--[a-z][a-z0-9]+(?:-[a-z0-9]+)*", RegexOptions.CultureInvariant);
		HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
		foreach (string f in Directory.EnumerateFiles(Path.Combine(RepoRoot.Path, "src"), "*.cs", SearchOption.AllDirectories))
		{
			if (f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) || Path.GetFileName(f) == "CliOptionVocabulary.cs")
			{
				continue;
			}
			foreach (Match m in rx.Matches(File.ReadAllText(f)))
			{
				found.Add(m.Value);
			}
		}
		HashSet<string> vocab = CliVocabularyWords();
		string missing = string.Join(" ", found.Where(w => !vocab.Contains(w)).OrderBy(w => w, StringComparer.Ordinal));
		string stale = string.Join(" ", vocab.Where(w => !found.Contains(w)).OrderBy(w => w, StringComparer.Ordinal));
		Assert.True(missing.Length == 0 && stale.Length == 0, "run python3 tools/fixu/gen_cli_vocab.py. Missing from the vocabulary: " + missing + ". Not in the source any more: " + stale);
	}

	[Fact]
	public void EveryOptionOfEveryUsageLine_IsInTheVocabulary_AndTheCommonOnesAreAccepted()
	{
		HashSet<string> vocab = CliVocabularyWords();
		foreach (CliVerb v in CliHelp.Verbs)
		{
			foreach (string u in v.Usage)
			{
				foreach (Match m in Regex.Matches(u, @"(?<![A-Za-z0-9_-])--[a-z][a-z0-9]+(?:-[a-z0-9]+)*", RegexOptions.CultureInvariant))
				{
					Assert.True(vocab.Contains(m.Value), "terra " + v.Name + ": " + m.Value);
				}
			}
		}
		foreach (string w in new[] { "--out", "--lang", "--set", "--french", "--interval", "--index", "--online", "--crs" })
		{
			Assert.Contains(w, vocab);
		}
	}

	/// <summary>The words of src/Terra.Cli/CliOptionVocabulary.cs, read from the file (the net48 run of the suite compiles only part of the command-line tool into the test assembly and runs the rest as a process).</summary>
	private static HashSet<string> CliVocabularyWords()
	{
		string text = File.ReadAllText(Path.Combine(RepoRoot.Path, "src", "Terra.Cli", "CliOptionVocabulary.cs"));
		return new HashSet<string>(Regex.Matches(text, "\"(--[a-z][a-z0-9]*(?:-[a-z0-9]+)*)\",").Cast<Match>().Select(m => m.Groups[1].Value), StringComparer.Ordinal);
	}
}
