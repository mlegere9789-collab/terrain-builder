using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>FIXZ-90..: the round is recorded (the document, the owner-run steps in both languages, the manual, the provenance of the test data, the rows of the traceability file).</summary>
public sealed class FixZDocsTests
{
	private static string Read(string rel) => RepoFiles.Read(rel).Replace('\u00a0', ' ').Replace('\u202f', ' ');

	[Fact]
	public void TheRoundDocumentNamesEveryFindingAndTheTraceabilityRowsNameEveryTestOfTheRound()
	{
		string doc = Read("docs/FIXZ.md");
		for (int i = 1; i <= 12; i++)
		{
			Assert.Contains("Z-" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture), doc);
		}
		Assert.Contains("what was run and what was not", doc.ToLowerInvariant());
		Assert.Contains("internal: FIXZ.md", Read("docs/PACKAGE_DOCS.txt"));
		string json = Read("docs/traceability_expansion.json");
		Assert.True(Regex.Matches(json, "\"id\": \"FFIXZ-\\d\\d\"").Count >= 12);
		string folder = Path.Combine(RepoFiles.Root, "tests", "Terra.Tests.Unit", "FixZ");
		int named = 0;
		foreach (string f in Directory.GetFiles(folder, "*Tests.cs"))
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, @"\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\("))
			{
				string cn = Regex.Matches(text.Substring(0, m.Index), @"public (?:sealed )?class (\w+)").Cast<Match>().Last().Groups[1].Value;
				Assert.True(json.Contains("Terra.Tests.FixZ." + cn + "." + m.Groups[1].Value + "\""), cn + "." + m.Groups[1].Value + " is not named by a row of docs/traceability_expansion.json");
				named++;
			}
		}
		Assert.True(named >= 30, "tests of the round: " + named);
	}

	[Fact]
	public void TheOwnerRunStepsCo98ToCo100_AreInBothLanguages_WithTheirTwoPartsEach()
	{
		string en = Read("docs/RHINO_VERIFICATION.md");
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		for (int n = 98; n <= 100; n++)
		{
			Assert.Matches("(?m)^### CO-" + n + "\\. ", en);
			Assert.Matches("(?m)^### CO-" + n + "\\. ", fr);
		}
		foreach (string must in new[] { "Skipped: a map layer of polygon outlines", "Details of the check", "Suggest from the data", "What are the heights counted in?", "Use the same for all files", "Keep only the files of this system", "Esc" })
		{
			Assert.Contains(must, en);
		}
		foreach (string must in new[] { "Proposer d'après les données", "Détails de la vérification", "Garder seulement les fichiers de ce système" })
		{
			Assert.Contains(must, fr);
		}
	}

	[Fact]
	public void TheManualAndTheTestDataSaySWhatTheDataListDoes()
	{
		string manual = Read("src/Terra.Core/Terra.Manual.Manual.en.md");
		foreach (string must in new[] { "Every file you add has a line", "Skipped: not elevation data", "Set the coordinate system...", "Suggest from the data", "--vertical-unit usft", "terra crs suggest", "Height unit named by you" })
		{
			Assert.Contains(must, manual);
		}
		string prov = Read("tests/data/PROVENANCE.md");
		foreach (string f in Directory.GetFiles(Path.Combine(RepoFiles.Root, "tests", "data", "lidar_delivery"), "*", SearchOption.AllDirectories).Where(x => !x.Contains(Path.DirectorySeparatorChar + "tools" + Path.DirectorySeparatorChar)))
		{
			Assert.Contains("lidar_delivery/" + Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f), prov);
			string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))).ToLowerInvariant();
			Assert.Contains(sha, prov);
		}
	}
}
