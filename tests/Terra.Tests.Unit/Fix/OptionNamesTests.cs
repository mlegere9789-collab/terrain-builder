using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 M-1: Rhino drops a command-line option whose name holds anything but letters and digits. Both halves of every option name (English and localised) must be valid, for every GetOption in every module.</summary>
public class OptionNamesTests
{
	[Theory]
	[InlineData("Move the Rhino sun", "MoveTheRhinoSun")]
	[InlineData("Latitude (degrees north)", "LatitudeDegreesNorth")]
	[InlineData("Distance between measuring points", "DistanceBetweenMeasuringPoints")]
	[InlineData("Jour de l'étude", "JourDeLÉtude")]
	[InlineData("Où le lieu est-il trouvé ?", "OùLeLieuEstIlTrouvé")]
	[InlineData("Hauteur (m)", "HauteurM")]
	[InlineData("Px1024", "Px1024")]
	[InlineData("OnlineData", "OnlineData")]
	[InlineData("a.b-c d", "ABCD")]
	[InlineData("新しい 場所", "新しい場所")]
	public void Compact_keepsLettersAndDigitsAndJoinsTheWords(string label, string expected)
	{
		string c = OptionNames.Compact(label);
		Assert.Equal(expected, c);
		Assert.True(OptionNames.IsValid(c));
		Assert.Equal(c, OptionNames.Compact(c)); // idempotent
	}

	[Fact]
	public void Compact_neverReturnsAnInvalidOrEmptyName()
	{
		Assert.Equal("Option", OptionNames.Compact(""));
		Assert.Equal("Option", OptionNames.Compact(null));
		Assert.Equal("Option", OptionNames.Compact("… ?!"));
		Assert.Equal("Place", OptionNames.Compact("…", "Place"));
		Assert.Equal("MyPlace", OptionNames.Compact("...", "my place"));
		foreach (string s in new[] { " ", "-", "()", "\t", "é è", "a b" })
		{
			Assert.True(OptionNames.IsValid(OptionNames.Compact(s)), s);
		}
		Assert.False(OptionNames.IsValid("Move the sun"));
		Assert.False(OptionNames.IsValid(""));
		Assert.False(OptionNames.IsValid("Jour de l'étude"));
	}

	private static readonly string[] Families = { "cmd.opt.", "sun.opt.", "render.opt.", "env.opt.", "mat.opt.", "fig.cmd.opt.", "flora.opt.", "plants.opt.", "intent.opt.", "opt." };

	[Fact]
	public void EveryOptionLabelOfTheCatalogsBecomesAValidNameInBothLanguages_andStaysUniqueInsideItsMenu()
	{
		int checkedKeys = 0;
		foreach (string lang in new[] { "en", "fr" })
		{
			var table = Localization.Table(lang);
			foreach (string family in Families)
			{
				var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				foreach (var kv in table.Where(kv => kv.Key.StartsWith(family, StringComparison.Ordinal) && kv.Key.IndexOf('.', family.Length) < 0))
				{
					string name = OptionNames.Compact(kv.Value, kv.Key.Substring(family.Length));
					Assert.True(OptionNames.IsValid(name), lang + " " + kv.Key + " => '" + name + "'");
					checkedKeys++;
					if (seen.TryGetValue(name, out string other))
					{
						Assert.True(false, lang + ": " + kv.Key + " and " + other + " give the same option name '" + name + "'");
					}
					seen[name] = kv.Key;
				}
			}
		}
		Assert.True(checkedKeys > 150, "option labels checked: " + checkedKeys);
	}

	[Fact]
	public void The_sun_env_and_render_catalogs_really_held_names_that_Rhino_would_have_dropped()
	{
		// the audit's counts: this documents why the compacting is needed (fails if someone 'fixes' the catalog text instead and drops the compacting)
		int invalid = 0;
		foreach (string prefix in new[] { "cmd.opt.", "sun.opt.", "render.opt.", "env.opt." })
		{
			invalid += Localization.Table("en").Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal)).Count(kv => !OptionNames.IsValid(kv.Value));
		}
		Assert.True(invalid > 50, "labels with spaces or punctuation: " + invalid);
	}

	private static IEnumerable<(string file, string text)> Code() => SourceTree.RhinoLayer().Select(f => (f, SourceTree.Code(f)));

	[Fact]
	public void NoCodeBuildsAnOptionPairByHand_everyPairGoesThroughOptionPair()
	{
		int pairs = 0;
		foreach ((string file, string text) in Code())
		{
			if (SourceTree.Name(file) == "OptionPair.cs") continue;
			Assert.False(Regex.IsMatch(text, @"new\s+(Rhino\.UI\.)?LocalizeStringPair\s*\("), "a hand-made LocalizeStringPair (no name compacting) in " + SourceTree.Name(file));
			pairs += Regex.Matches(text, @"OptionPair\.Of\(").Count;
		}
		Assert.True(pairs > 30, "OptionPair.Of calls: " + pairs);
	}

	[Fact]
	public void EveryScriptedOptionNameInTheRhinoLayerIsLettersAndDigits_orComesFromAKnownSafeBuilder()
	{
		var call = new Regex(@"\.AddOption(?:Toggle|Double|Integer|List)?\(\s*([^,;]+)", RegexOptions.CultureInvariant);
		string[] safeStarts = { "OptionPair.", "Pair(", "Opt(", "FloraCommon.Opt(", "MatOpt.Pair(", "CmdOpt.Pair(", "CmdOpt.List(", "SafeName(", "e.Name", "name", "\"" };
		int calls = 0;
		var bad = new List<string>();
		foreach ((string file, string text) in Code())
		{
			if (SourceTree.Name(file) == "OptionPair.cs") continue;
			foreach (Match m in call.Matches(text))
			{
				string arg = m.Groups[1].Value.Trim();
				calls++;
				if (arg.StartsWith("\"", StringComparison.Ordinal))
				{
					Match lit = Regex.Match(arg, "^\"([^\"]*)\"");
					if (!lit.Success || !Regex.IsMatch(lit.Groups[1].Value, "^[A-Za-z][A-Za-z0-9]*$")) bad.Add(SourceTree.Name(file) + ": " + arg);
				}
				else if (Regex.IsMatch(arg, "^[\\w.]+ \\? \"[A-Za-z][A-Za-z0-9]*\" : \"[A-Za-z][A-Za-z0-9]*\"\\)?$"))
				{
					// a choice between two valid literal names
				}
				else if (!safeStarts.Any(s => arg.StartsWith(s, StringComparison.Ordinal)) && !Regex.IsMatch(arg, @"^\(\(?GetBaseClass\)"))
				{
					bad.Add(SourceTree.Name(file) + ": " + arg);
				}
			}
		}
		Assert.True(calls > 150, "calls: " + calls);
		Assert.True(bad.Count == 0, "option names that may be invalid:\n" + string.Join("\n", bad));
	}

	[Fact]
	public void EveryEnglishNameOfAnOptionPairIsValid_andEveryLabelKeyExistsInBothLanguages()
	{
		var pair = new Regex(@"OptionPair\.Of\(\s*""([^""]+)""\s*,\s*Loc\.T\(\s*""([^""]+)""\s*\)", RegexOptions.CultureInvariant);
		int n = 0;
		foreach ((string file, string text) in Code())
		{
			foreach (Match m in pair.Matches(text))
			{
				n++;
				Assert.True(OptionNames.IsValid(m.Groups[1].Value), SourceTree.Name(file) + ": " + m.Groups[1].Value);
				foreach (string lang in new[] { "en", "fr" })
				{
					Assert.True(Terra.Core.Localization.Table(lang).ContainsKey(m.Groups[2].Value), lang + " lacks " + m.Groups[2].Value);
					Assert.True(OptionNames.IsValid(OptionNames.Compact(Terra.Core.Localization.Table(lang)[m.Groups[2].Value], m.Groups[1].Value)));
				}
			}
		}
		Assert.True(n >= 15, "pairs: " + n);
	}

	[Fact]
	public void TheOptionMenusAndActionPickersFailLoudlyWhenRhinoRefusesAnOption()
	{
		foreach (string f in new[] { "SunOptionMenu", "EnvOptionMenu", "RenderOptionMenu", "SunCommandBase", "RenderCommandBase", "TerrainReport", "TerrainEnvCache" })
		{
			string text = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/" + f + ".cs"));
			foreach (Match m in Regex.Matches(text, @"(?<!\w)(\w+)\.AddOption(Toggle|Double|Integer|List)?\("))
			{
				string before = text.Substring(Math.Max(0, m.Index - 40), Math.Min(40, m.Index));
				Assert.Contains("OptionPair.Added(", before + text.Substring(m.Index, 0));
			}
		}
	}
}
