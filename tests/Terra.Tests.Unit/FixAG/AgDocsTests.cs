using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixAG;

/// <summary>
/// AG-4: the guides for the owner (docs/RHINO_VERIFICATION.md and .fr.md, docs/START_HERE.md and .fr.md) and the plan matrix (docs/TRACEABILITY.md, docs/traceability.json) say the same thing:
/// every step of the blocks CO-98 to CO-105 exists in both languages and is named in the matrix, the list of blocks is complete, the plain-English walk through the newest steps is in both guides,
/// the matrix page is what the matrix file says, and the update steps from 1.0.1 to 1.0.2 are in the install chapter. Nothing here says anything was run in Rhino or on Windows.
/// </summary>
public sealed class AgDocsTests
{
	private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoFiles.Root, rel.Replace('/', Path.DirectorySeparatorChar)));

	private static string Normal(string s) => Regex.Replace(s, @"\s+", " ");

	[Fact]
	public void AG1_TheListOfBlocksAtTheTopOfBothGuides_NamesTheBlockUpToCo105()
	{
		Assert.Contains("CO-90 to CO-99 and CO-100 to CO-110.", Read("docs/RHINO_VERIFICATION.md"));
		Assert.Contains("CO-90 à CO-99 et CO-100 à CO-110.", Read("docs/RHINO_VERIFICATION.fr.md"));
		Assert.DoesNotContain("CO-100 to CO-103.", Read("docs/RHINO_VERIFICATION.md"));
		Assert.DoesNotContain("CO-100 à CO-103.", Read("docs/RHINO_VERIFICATION.fr.md"));
	}

	[Fact]
	public void AG1_EveryStepFromCo98ToCo105_IsInBothGuides_InOrder_AndCo105IsTheFragmentOfFixAF()
	{
		foreach (string file in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string text = Read(file);
			List<int> numbers = Regex.Matches(text, @"^### CO-(\d+)\. ", RegexOptions.Multiline).Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).Where(n => n >= 98).ToList();
			Assert.Equal(Enumerable.Range(98, 13).ToList(), numbers); // CO-98 to CO-110 (CO-106 came with fix round AH, CO-107 and CO-108 with the Enscape-like picture rounds AJ and AK, CO-109 and CO-110 with AM and AN)
			Assert.Equal(1, Regex.Matches(text, @"^## .*\(CO-104\)\s*$", RegexOptions.Multiline).Count);
		}
		// the step of Fix round AF is in the guides word for word (the fragment stays as the record of the hand-over)
		foreach (string lang in new[] { "", ".fr" })
		{
			string guide = Normal(Read("docs/RHINO_VERIFICATION" + lang + ".md"));
			string fragment = Read("docs/fragments/fixaf/RHINO_VERIFICATION.CO-105" + lang + ".md");
			string step = Normal(fragment.Substring(fragment.IndexOf("### CO-105.", StringComparison.Ordinal))).Trim();
			Assert.Contains(step, guide);
		}
	}

	private static Dictionary<string, List<string>> MatrixFileSteps()
	{
		using JsonDocument doc = JsonDocument.Parse(Read("docs/traceability.json"));
		var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		foreach (JsonElement id in doc.RootElement.GetProperty("ids").EnumerateArray())
		{
			map[id.GetProperty("id").GetString()!] = id.GetProperty("rhino").EnumerateArray().Select(e => e.GetString()!).ToList();
		}
		return map;
	}

	[Fact]
	public void AG1_TheMatrixPageAndTheMatrixFile_NameTheSameOwnerSteps_ForEveryId()
	{
		Dictionary<string, List<string>> file = MatrixFileSteps();
		int rows = 0;
		foreach (Match m in Regex.Matches(Read("docs/TRACEABILITY.md"), @"^\| ([A-Z]{1,2}-\d\d) \| [MSC] \| .*? \| [^|]* \| ([^|]*) \|\s*$", RegexOptions.Multiline))
		{
			rows++;
			string id = m.Groups[1].Value;
			string page = m.Groups[2].Value.Trim() == "-" ? "" : m.Groups[2].Value.Trim();
			Assert.True(file.ContainsKey(id), id + " is on the page but not in the matrix file");
			Assert.True(string.Join(", ", file[id]) == page, id + ": the page says [" + page + "], the matrix file says [" + string.Join(", ", file[id]) + "]");
		}
		Assert.Equal(file.Count, rows);
	}

	[Fact]
	public void AG1_EveryStepFromCo98ToCo105_IsNamedByARowOfTheMatrix_AndRowI01NamesCo105()
	{
		Dictionary<string, List<string>> file = MatrixFileSteps();
		string page = Read("docs/TRACEABILITY.md");
		for (int n = 98; n <= 105; n++)
		{
			string step = "CO-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
			Assert.True(file.Values.Any(v => v.Contains(step)), step + " is named by no row of docs/traceability.json");
			Assert.True(Regex.IsMatch(page, @"\b" + step + @"\b"), step + " is named by no row of docs/TRACEABILITY.md");
		}
		Assert.Contains("CO-105", file["I-01"]);
		Assert.Matches(@"\| I-01 \| M \| Multi-file and folder import \| [^|]* \| CO-7, CO-98, CO-100, CO-105, CO-106 \|", page);
	}

	[Fact]
	public void AG1_TheMatrixGenerator_SaysWhatTheMatrixFileSays_ForTheStepsOfTheNewRounds()
	{
		string gen = Read("scripts/gen_plan_traceability.py");
		Assert.Contains("row(\"I-01\", [E2E(\"golden-audit\", \"audit-tutorial\"), FZ(\"IO\")], [\"CO-7\", \"CO-98\", \"CO-100\", \"CO-105\", \"CO-106\"])", gen);
		Assert.Contains("row(\"G-09\", [U(\"AnyPlace.PlaceParserTests\", \"AnyPlace.PlaceResolverTests\")], [\"AP-2\", \"AP-3\", \"CO-104\"])", gen);
	}

	[Fact]
	public void AG2_TheEasyGuide_WalksThroughTheStepsCo98ToCo105_InPlainWords_InBothLanguages()
	{
		foreach (string file in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(file);
			int at = text.IndexOf("### 13.4 ", StringComparison.Ordinal);
			Assert.True(at > 0, file + " has no section 13.4");
			int end = text.IndexOf("\n## 14. ", at, StringComparison.Ordinal);
			Assert.True(end > at);
			string part = text.Substring(at, end - at);
			for (int n = 98; n <= 105; n++)
			{
				Assert.True(Regex.IsMatch(part, @"\*\*CO-" + n + @"\b"), file + ": section 13.4 does not walk through CO-" + n);
			}
			Assert.True(Regex.Matches(part, @"^\d+\. ", RegexOptions.Multiline).Count >= 24, file + ": too few numbered actions in section 13.4");
			Assert.DoesNotMatch(@"\.cs\b|src/|tests/", part);
		}
	}

	[Fact]
	public void AG3_TheInstallChapter_SaysHowToUpdate102InPlace_HowToCheckTheVersion_AndWhatToRemove()
	{
		string en = Normal(Read("docs/START_HERE.md"));
		Assert.Contains("1.0.1", en);
		Assert.Contains("1.0.2", en);
		Assert.Contains("### 4.9 Updating from 1.0.1 to 1.0.2", en);
		Assert.Contains("Remove an earlier Terrain Builder before installing a different copy; close Rhino before replacing files.", en);
		Assert.Contains("Close Rhino first", en);
		Assert.Contains("existing extracted folder", en);
		Assert.Contains("same plug-in GUID", en);
		Assert.Contains("TerrainAbout", en.Substring(en.IndexOf("### 4.9 ", StringComparison.Ordinal)));
		string fr = Normal(Read("docs/START_HERE.fr.md"));
		Assert.Contains("### 4.9 ", fr);
		Assert.Contains("1.0.1", fr);
		Assert.Contains("1.0.2", fr);
		foreach (string text in new[] { en, fr })
		{
			string part = text.Substring(text.IndexOf("### 4.9 ", StringComparison.Ordinal));
			part = part.Substring(0, part.IndexOf(" ## 5. ", StringComparison.Ordinal));
			Assert.Contains("TerrainAbout", part);
			Assert.DoesNotContain("was tested", part);
			Assert.DoesNotContain("a été testé", part);
		}
	}

	[Fact]
	public void AG4_TheRoundDocument_NamesEveryItem_SaysNothingWasRunInRhino_AndItsRowsAreInTheMatrix()
	{
		string doc = Read("docs/FIXAG.md");
		for (int i = 1; i <= 4; i++)
		{
			Assert.Contains("AG-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), doc);
		}
		Assert.Contains("compiled, not run", doc);
		Assert.Contains("FFIXAG-01", doc);
		string rows = Read("docs/traceability_expansion.json");
		string fragment = Read("docs/fragments/fixag/traceability.json");
		using JsonDocument f = JsonDocument.Parse(fragment);
		foreach (JsonElement row in f.RootElement.GetProperty("rows").EnumerateArray())
		{
			string id = row.GetProperty("id").GetString()!;
			Assert.Contains("\"" + id + "\"", rows);
			foreach (JsonElement t in row.GetProperty("tests").EnumerateArray())
			{
				Assert.StartsWith("Terra.Tests.FixAG.AgDocsTests.", t.GetString());
			}
		}
	}
}
