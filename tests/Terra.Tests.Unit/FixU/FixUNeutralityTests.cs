using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-1: the 1.0.0 words "IGN69", "IGN78C", "Corsica" reached users of every country through a generic message, and the neutrality guard did not see them (its word list matches whole words, so "IGN69" slipped through).
/// Two guards: the message catalogue (no generic message names a national agency, system or territory) and the C# source (the French height words only in the files that are labelled for them).
/// </summary>
public sealed class FixUNeutralityTests
{
	/// <summary>The messages that are about a service of one country and say so: they appear only when that service is used (the IGN download and imagery of the data finder), or when the data name themselves.</summary>
	private static readonly Dictionary<string, string> LabelledCodes = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["E620"] = "IGN imagery service (France only)", ["E621"] = "IGN imagery service (France only)", ["E622"] = "IGN imagery cache (France only)", ["E629"] = "IGN imagery request in Lambert-93 (France only)",
		["I628"] = "IGN imagery summary (France only)", ["W626"] = "IGN orthophotograph coverage (France only)", ["E1124"] = "the IGN service needs a named coordinate system (France only)",
		["E1125"] = "the IGN service covers metropolitan France only", ["I607"] = "the credit line of IGN data, written only when the data are IGN data",
		["W395"] = "two files that are the same tile of the IGN grid: raised only for files whose names parse as IGN tile names",
	};

	private static readonly Regex Named = new Regex(@"\bIGN\w*|Etalab|RGF93|\bNGF|RAF\d+|RAC\d+|Lambert|Corsic|Corse\b|mainland|France|French", RegexOptions.CultureInvariant);

	[Fact]
	public void NoGenericMessageOfTheCatalogue_NamesANationalAgencySystemOrTerritory()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		List<string> offenders = new List<string>();
		foreach (KeyValuePair<string, string> kv in en)
		{
			Match m = Regex.Match(kv.Key, @"^msg\.([EWI]\d+)\.(en|text|fixen|fix)(#\d+)?$", RegexOptions.CultureInvariant);
			if (!m.Success || LabelledCodes.ContainsKey(m.Groups[1].Value))
			{
				continue;
			}
			if (Named.IsMatch(kv.Value))
			{
				offenders.Add(kv.Key + ": " + kv.Value);
			}
		}
		Assert.True(offenders.Count == 0, "a generic message names a country, agency or system:\n" + string.Join("\n", offenders));
	}

	[Fact]
	public void TheLabelledCodes_AreReallyInTheCatalogue_SoTheListCannotGoStale()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		foreach (string code in LabelledCodes.Keys)
		{
			Assert.True(en.Keys.Any(k => k.StartsWith("msg." + code + ".", StringComparison.Ordinal)), code);
		}
	}

	/// <summary>Where the French height words may stand, and why. A file not listed here may not use them.</summary>
	private static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["src/Terra.Core/Terra.Core/AnnotationText.cs"] = "the label of heights that the data themselves state as IGN69 (EPSG:5720)",
		["src/Terra.Core/Terra.Core/DatumNotes.cs"] = "the notes of the French height systems, chosen by IsFrenchDatum from the stated systems; the English and French texts are labelled",
		["src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegionData.cs"] = "the outline of Corsica for the national model that ships (RAC23)",
		["src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegions.cs"] = "which national model of the shipped ones serves a place",
		["src/Terra.Geodesy/Terra.Geodesy/HeightMethods.cs"] = "the registry of the height methods: RAF20 and RAC23 are listed as grids of France that ship, next to the world geoid",
		["src/Terra.Geodesy/Terra.Geodesy/HeightModels.cs"] = "the shipped grids and what the error text says ships",
		["src/Terra.Geodesy/Terra.Geodesy/HeightGrid.cs"] = "the file names of the shipped grids",
		["src/Terra.Geodesy/Terra.Geodesy/HeightHandling.cs"] = "the 'no grid that ships' text lists what does ship",
		["src/Terra.Geodesy/Terra.Geodesy/CrsParser.cs"] = "names a person may type for a system (IGN69, L93+IGN69), recognised wherever they are typed",
		["src/Terra.IO/Terra.IO/IgnNameParser.cs"] = "the recogniser of IGN tile names",
		["src/Terra.Audit/Terra.Audit/Auditor.cs"] = "the audit lines that apply only to tiles whose names are IGN names",
		["src/Terra.Plugin/Terra.Plugin/SelfTest.cs"] = "the self-test of the shipped RAF20 conversion",
		["src/Terra.Cli/CrsCli.cs"] = "the help of terra crs names the short names it understands",
		["src/Terra.Cli/Cli.cs"] = "the names of the synthetic tiles of terra golden (labelled synthetic, not IGN data)",
		["src/Terra.Pipeline/Terra.Pipeline/ScalingBench.cs"] = "the names of the synthetic tiles of the scaling benchmark",
	};

	private static readonly Regex Words = new Regex(@"IGN69|IGN78|Corsic|Corse\b|RAF20|RAC23", RegexOptions.CultureInvariant);

	[Fact]
	public void TheFrenchHeightWords_AreOnlyInTheFilesLabelledForThem()
	{
		string root = RepoRoot.Path;
		List<string> offenders = new List<string>();
		foreach (string f in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
		{
			string rel = f.Substring(root.Length + 1).Replace('\\', '/');
			if (rel.Contains("/obj/") || rel.Contains("/bin/") || Allowed.ContainsKey(rel))
			{
				continue;
			}
			string text = File.ReadAllText(f);
			Match m = Words.Match(text);
			if (m.Success)
			{
				offenders.Add(rel + ": " + m.Value);
			}
		}
		Assert.True(offenders.Count == 0, "a French height word outside the labelled files (add the file to the list with a reason only if the text applies to that country alone):\n" + string.Join("\n", offenders));
	}

	[Fact]
	public void TheWordsGuard_SeesTheTextThatWasInMessagesCs_AtBcd4b95()
	{
		// the 1.0.0 line, as it was: the guard must catch it (a whole-word search for "IGN" did not)
		Assert.True(Words.IsMatch("return new Msg(\"E202\", Severity.Block, \"Tiles use different height systems (IGN69 and IGN78C).\", ev, \"Do not mix mainland and Corsican tiles.\");"));
		Assert.True(Named.IsMatch("Tiles use different height systems (IGN69 and IGN78C)."));
		Assert.True(Named.IsMatch("Do not mix mainland and Corsican tiles."));
		Assert.False(Words.IsMatch(File.ReadAllText(Path.Combine(RepoRoot.Path, "src/Terra.Core/Terra.Core/Messages.cs"))));
	}
}
