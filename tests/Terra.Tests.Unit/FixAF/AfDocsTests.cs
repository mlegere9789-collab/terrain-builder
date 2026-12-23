using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixAF;

/// <summary>AF-4: the round is recorded (the document with its findings, the owner step in both languages, the rows of the traceability file).</summary>
public sealed class AfDocsTests
{
	private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoFiles.Root, rel.Replace('/', Path.DirectorySeparatorChar)));

	[Fact]
	public void TheRoundDocumentNamesEveryFindingAndSaysNothingWasRunInRhino()
	{
		string doc = Read("docs/FIXAF.md");
		for (int i = 1; i <= 12; i++)
		{
			Assert.Contains("AF-" + i.ToString("D2", System.Globalization.CultureInfo.InvariantCulture), doc);
		}
		Assert.Contains("compiled, not run", doc);
		Assert.Contains("CO-104", doc);
		Assert.Contains("t1_af_before.log", doc);
	}

	[Fact]
	public void TheOwnerStepCo104_ExistsInBothLanguages_AsFragments()
	{
		string en = Read("docs/fragments/fixaf/RHINO_VERIFICATION.CO-104.md");
		string fr = Read("docs/fragments/fixaf/RHINO_VERIFICATION.CO-104.fr.md");
		Assert.Contains("### CO-104.", en);
		Assert.Contains("### CO-104.", fr);
		Assert.Contains("**Send back:**", en);
		Assert.Contains("**Renvoyer :**", fr);
	}

	[Fact]
	public void TheTraceabilityRowsOfTheRound_NameEveryTestOfTheRound()
	{
		using JsonDocument doc = JsonDocument.Parse(Read("docs/traceability_expansion.json"));
		string[] named = doc.RootElement.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("id").GetString()!.StartsWith("FFIXAF-", StringComparison.Ordinal))
			.SelectMany(r => r.GetProperty("tests").EnumerateArray().Select(t => t.GetString()!)).ToArray();
		Assert.True(named.Length >= 28);
		string src = string.Concat(Directory.GetFiles(Path.Combine(RepoFiles.Root, "tests", "Terra.Tests.Unit", "FixAF"), "Af*Tests.cs").Select(File.ReadAllText));
		foreach (string n in named)
		{
			Assert.Contains(" " + n.Substring(n.LastIndexOf('.') + 1) + "(", src);
		}
	}
}
