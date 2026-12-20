using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Fix;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.Residuals;

/// <summary>
/// R7: TerrainProviders and TerrainLocate build every option name and label through OptionPair.Of with a string-table label (English and French), and the literal-English guard has no exception for either file.
/// (The finding was reported against an older state of the two files; this keeps them as they are now.)
/// </summary>
[Collection("Localization")]
public sealed class ProvidersLocateOptionTests
{
	private static readonly string[] Files = { "src/Terra.Plugin/Terra.Plugin/TerrainProviders.cs", "src/Terra.Plugin/Terra.Plugin/TerrainLocate.cs" };

	[Fact]
	public void EveryOptionOfTheTwoCommandsIsAnOptionPairWithAStringTableLabelInBothLanguages()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		int options = 0, toggles = 0;
		foreach (string rel in Files)
		{
			string code = LiteralEnglishGuardTests.StripComments(SourceTree.Read(rel));
			foreach (Match m in Regex.Matches(code, @"\.AddOption(?:Toggle|List|Integer|Double)?\("))
			{
				string args = LiteralEnglishGuardTests.ArgsOf(code, m.Index + m.Length - 1);
				options++;
				Assert.Matches(@"^\s*OptionPair\.Of\(\s*""[A-Za-z][A-Za-z0-9]*""\s*,\s*Loc\.T\(""[a-zA-Z.]+""\)\s*\)", args);
				// no literal text of its own besides the scripting name
				Assert.Empty(LiteralEnglishGuardTests.EnglishLiterals(args));
			}
			foreach (Match m in Regex.Matches(code, @"new OptionToggle\("))
			{
				string args = LiteralEnglishGuardTests.ArgsOf(code, m.Index + m.Length - 1);
				toggles++;
				Assert.Contains("Loc.T(\"opt.no\")", args);
				Assert.Contains("Loc.T(\"opt.yes\")", args);
			}
			foreach (Match m in Regex.Matches(code, @"OptionPair\.Of\(\s*""([A-Za-z][A-Za-z0-9]*)""\s*,\s*Loc\.T\(""([a-zA-Z.]+)""\)"))
			{
				string key = m.Groups[2].Value;
				Assert.True(en.ContainsKey(key) && en[key].Length > 0, "English label " + key);
				Assert.True(fr.ContainsKey(key) && fr[key].Length > 0, "French label " + key);
				Assert.True(OptionNames.IsValid(OptionNames.Compact(en[key], m.Groups[1].Value)), key);
				Assert.True(OptionNames.IsValid(OptionNames.Compact(fr[key], m.Groups[1].Value)), key);
			}
		}
		Assert.True(options >= 11, "options in the two commands: " + options);
		Assert.True(toggles >= 3, "toggles in the two commands: " + toggles);
	}

	[Fact]
	public void TheLiteralEnglishGuardHasNoExceptionForEitherCommandAndFindsNothingInThem()
	{
		string guard = File.ReadAllText(Path.Combine(RepoRoot.Path, "tests/Terra.Tests.Unit/Ux/LiteralEnglishGuardTests.cs"));
		Assert.DoesNotContain("TerrainProviders", guard);
		Assert.DoesNotContain("TerrainLocate", guard);
		Assert.DoesNotContain("Exceptions", guard, StringComparison.OrdinalIgnoreCase);
		var calls = LiteralEnglishGuardTests.Calls().Where(c => c.File.EndsWith("/TerrainProviders.cs", StringComparison.Ordinal) || c.File.EndsWith("/TerrainLocate.cs", StringComparison.Ordinal)).ToList();
		Assert.True(calls.Count >= 40, "prompts, messages and options of the two commands: " + calls.Count);
		foreach (var c in calls)
		{
			Assert.Empty(LiteralEnglishGuardTests.EnglishLiterals(c.Args));
		}
		// the labels are real words in both languages, not the option names
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string key in new[] { "opt.yes", "opt.no", "opt.kind", "opt.provider", "opt.find", "opt.download", "opt.open", "opt.onlineData", "opt.onlineSearch", "opt.autoZone", "opt.typeCode" })
		{
			Assert.True(en.ContainsKey(key) && fr.ContainsKey(key), key);
		}
		Assert.Equal("Oui", fr["opt.yes"]);
		Assert.Equal("Non", fr["opt.no"]);
	}
}
