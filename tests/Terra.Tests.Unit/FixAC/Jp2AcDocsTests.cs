using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixAC;

/// <summary>The record of fix round AC (docs/FIXAC.md) with its budget table, its traceability rows, the owner step CO-103 in both guides and the shipped list of documents.</summary>
public sealed class Jp2AcDocsTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	[Fact]
	public void TheRoundDocumentHasTheBudgetTableWithItsMachineLoadAndTheHonestLimits()
	{
		string doc = Read("docs/FIXAC.md");
		foreach (string must in new[] { "AC-1", "AC-2", "AC-3", "AC-4", "592,010 x 369,697", "load average", "one tile, no precincts, 64 x 64", "one tile, no precincts, 32 x 32", "precincts of 256 x 256", "1,024 tiles", "bytes per code-block", "CO-103", "Residual risks", "never ran in Rhino" })
		{
			Assert.Contains(must, doc, StringComparison.OrdinalIgnoreCase);
		}
		Assert.Matches(@"\| R1: ", doc);
		Assert.Matches(@"\| R2: ", doc);
		Assert.Matches(@"\| R3: ", doc);
		Assert.Matches(@"\| R4: ", doc);
		Assert.Contains("internal: FIXAC.md", Read("docs/PACKAGE_DOCS.txt"));
		Assert.True(File.Exists(SourceTree.Path_("docs/FIXAC_MEASURED.txt")), "the raw output of the measurement is kept");
	}

	[Fact]
	public void TheTraceabilityRowsNameEveryTestOfTheRound()
	{
		string json = Read("docs/traceability_expansion.json");
		Assert.True(Regex.Matches(json, "\"id\": \"FFIXAC-\\d\\d\"").Count >= 9);
		string folder = SourceTree.Path_("tests/Terra.Tests.Unit/FixAC");
		int named = 0;
		foreach (string f in Directory.GetFiles(folder, "*Tests.cs"))
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, @"\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\(", RegexOptions.CultureInvariant))
			{
				string cn = Regex.Matches(text.Substring(0, m.Index), @"public (?:sealed )?class (\w+)", RegexOptions.CultureInvariant).Cast<Match>().Last().Groups[1].Value;
				Assert.True(json.Contains("Terra.Tests.FixAC." + cn + "." + m.Groups[1].Value + "\""), cn + "." + m.Groups[1].Value + " is not named by a row of docs/traceability_expansion.json");
				named++;
			}
		}
		Assert.True(named >= 16, "tests of the round: " + named);
	}

	[Fact]
	public void TheOwnerStepCo103ExistsInBothGuidesAndAsksForTheExactNumbers()
	{
		foreach ((string f, string send) in new[] { ("docs/RHINO_VERIFICATION.md", "**Send back:**"), ("docs/RHINO_VERIFICATION.fr.md", "**Renvoyer :**") })
		{
			string t = Read(f);
			int i = t.IndexOf("### CO-103. ", StringComparison.Ordinal);
			Assert.True(i > 0, f + " has CO-103");
			string step = t.Substring(i).Replace((char)0x00a0, (char)0x20);
			Assert.Contains(send, step);
			foreach (string must in new[] { "4 %", "30 %", "100 %", "Esc", "jp2index" })
			{
				if (must == "Esc") Assert.True(step.Contains("Esc") || step.Contains("Échap"), f);
				else if (must == "jp2index") Assert.Contains("jp2index", step);
				else Assert.Contains(must, step);
			}
		}
		Assert.Contains("CO-103", Read("docs/TRACEABILITY.md"));
	}
}
