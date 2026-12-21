using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>Fix round U records: the message codes, the catalogue texts in both languages, the manual, the list of intended differences against 1.0.0 and the round document.</summary>
public sealed class FixUDocsTests
{
	private static string Doc(string rel) => File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar)));

	[Fact]
	public void TheNewMessageCodes_AreListedStayInsideTheirRange_AndHaveBothLanguages()
	{
		string codes = Doc("docs/MESSAGE_CODES.md");
		foreach (string c in new[] { "E1280", "E1281", "E1282" })
		{
			Assert.Contains("| " + c + " |", codes);
			foreach (string lang in new[] { "en", "fr" })
			{
				var t = Localization.Table(lang);
				Assert.True(t.ContainsKey("msg." + c + ".text") && t["msg." + c + ".text"].Length > 10, c + " " + lang);
				Assert.True(t.ContainsKey("msg." + c + ".fix") && t["msg." + c + ".fix"].Length > 10, c + " fix " + lang);
			}
		}
		Assert.Contains("## 1280-1299: command-line options", codes);
		// every code the round made is in 1280 to 1299
		string src = Doc("src/Terra.Core/Terra.Core/CliUsageMessages.cs");
		foreach (Match m in Regex.Matches(src, "\"([EWI])(\\d{4})\""))
		{
			Assert.InRange(int.Parse(m.Groups[2].Value), 1280, 1299);
		}
		// E202 has its three texts, in both languages, and none of them names a country
		foreach (string lang in new[] { "en", "fr" })
		{
			var t = Localization.Table(lang);
			foreach (string suffix in new[] { "", "#2", "#3" })
			{
				Assert.True(t.ContainsKey("msg.E202.text" + suffix), lang + " E202" + suffix);
				Assert.True(t.ContainsKey("msg.E202.en" + suffix));
				Assert.True(t.ContainsKey("msg.E202.fix" + suffix));
				Assert.DoesNotContain("IGN", t["msg.E202.text" + suffix]);
				Assert.DoesNotContain("Cors", t["msg.E202.text" + suffix] + t["msg.E202.fix" + suffix]);
			}
		}
		Assert.DoesNotContain("IGN69 and IGN78C", codes);
	}

	[Fact]
	public void TheManualSaysThatAnUnknownOptionIsRefusedAndWhereTheAuditSheetGoes_InBothLanguages()
	{
		string en = Doc("src/Terra.Core/Terra.Manual.Manual.en.md");
		string fr = Doc("src/Terra.Core/Terra.Manual.Manual.fr.md");
		Assert.Contains("E1280", en);
		Assert.Contains("terra-audit-<name of the data>.html", en);
		Assert.Contains("E1280", fr);
		Assert.Contains("terra-audit-<nom des données>.html", fr);
	}

	[Fact]
	public void TheRoundDocument_NamesEveryFindingOfTheAudit_AndTheDifferencesAgainst100AreListed()
	{
		string round = Doc("docs/FIXU.md");
		foreach (string id in new[] { "M-1", "M-2", "m-1", "m-2", "m-4", "m-5", "m-6", "m-7", "m-8", "m-9" })
		{
			Assert.Contains(id, round);
		}
		string diffs = Doc("tests/Terra.Tests.Differential/IntentionalDiffs.md");
		Assert.Contains("Fix round U", diffs);
		foreach (string what in new[] { "terra audit", "E1210", "E202", "contours", "E1281", "curvature" })
		{
			Assert.Contains(what, diffs.Substring(diffs.IndexOf("Fix round U", StringComparison.Ordinal)));
		}
	}

	[Fact]
	public void TheTraceabilityRowsOfTheRound_ExistAndEveryTestOfTheRoundIsNamedByOne()
	{
		string json = Doc("docs/traceability_expansion.json");
		int rows = Regex.Matches(json, "\"id\": \"FFIXU-\\d\\d\"").Count;
		Assert.True(rows >= 10, "rows: " + rows);
		string folder = Path.Combine(RepoRoot.Path, "tests", "Terra.Tests.Unit", "FixU");
		foreach (string f in Directory.GetFiles(folder, "*Tests.cs"))
		{
			string text = File.ReadAllText(f);
			string cls = Regex.Matches(text, @"public (?:sealed )?class (\w+)").Cast<Match>().First().Groups[1].Value;
			foreach (Match m in Regex.Matches(text, @"public void (\w+)\("))
			{
				string cn = Regex.Matches(text.Substring(0, m.Index), @"public (?:sealed )?class (\w+)").Cast<Match>().Last().Groups[1].Value;
				Assert.True(json.Contains("Terra.Tests.FixU." + cn + "." + m.Groups[1].Value + "\""), cn + "." + m.Groups[1].Value + " is not named by a row of docs/traceability_expansion.json");
			}
		}
	}
}
