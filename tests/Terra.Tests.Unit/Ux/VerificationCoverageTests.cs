using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// R4 and R5: every command of the plug-in has a numbered step in docs/RHINO_VERIFICATION.md (so a tester is never told "no step yet"), the guides say which step checks which command,
/// and no step relies on a test file that is not in the package (the Autzen sample lives in tests/data only): the steps say plainly that the tester supplies the data.
/// </summary>
public sealed class VerificationCoverageTests
{
	private static readonly string Doc = File.ReadAllText(Path.Combine(RepoRoot.Path, "docs/RHINO_VERIFICATION.md"));

	private sealed record Step(string Id, string Title, string Body);

	private static List<Step> Steps()
	{
		var list = new List<Step>();
		MatchCollection ms = Regex.Matches(Doc, @"^### ([A-Z]{2}-\d+)\. (.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
		for (int i = 0; i < ms.Count; i++)
		{
			int start = ms[i].Index + ms[i].Length;
			int end = i + 1 < ms.Count ? ms[i + 1].Index : Doc.Length;
			string body = Doc.Substring(start, end - start);
			int h = body.IndexOf("\n## ", StringComparison.Ordinal);
			if (h >= 0) body = body.Substring(0, h);
			list.Add(new Step(ms[i].Groups[1].Value, ms[i].Groups[2].Value, body));
		}
		return list;
	}

	/// <summary>The English names of the commands of the plug-in, read from the source (the Rhino layer is not compiled by the tests).</summary>
	internal static SortedSet<string> Commands()
	{
		var set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string file in SourceTree.Files("src/Terra.Plugin"))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(file), "EnglishName\\s*(?:=>|\\{\\s*get\\s*\\{\\s*return)\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant))
			{
				set.Add(m.Groups[1].Value);
			}
		}
		return set;
	}

	[Fact]
	public void EveryCommandOfThePlugInIsNamedByAStepOfTheVerificationFile()
	{
		var commands = Commands();
		Assert.True(commands.Count >= 70, "commands: " + commands.Count);
		var steps = Steps();
		var missing = new List<string>();
		foreach (string c in commands)
		{
			if (!steps.Any(s => Regex.IsMatch(s.Title + "\n" + s.Body, @"(?<![A-Za-z0-9])" + Regex.Escape(c) + @"(?![A-Za-z0-9])")))
			{
				missing.Add(c);
			}
		}
		Assert.True(missing.Count == 0, missing.Count + " command(s) have no verification step: " + string.Join(", ", missing));
	}

	[Fact]
	public void TheFourteenCommandsThatHadNoStepNowHaveOneOfTheirOwnWhoseTitleNamesThem()
	{
		string[] formerlyWithoutAStep = { "TerrainOrigin", "TerrainHeights", "TerrainZones", "TerrainBreakLines", "TerrainFootprint", "TerrainCompare", "TerrainDeviation", "TerrainRecolor", "TerrainRampEditor", "TerrainRampCheck", "TerrainColourVision", "TerrainLock", "TerrainUnlock", "TerrainDownload" };
		Assert.Equal(14, formerlyWithoutAStep.Length);
		var steps = Steps();
		var ids = new List<int>();
		foreach (string c in formerlyWithoutAStep)
		{
			Step own = steps.SingleOrDefault(s => s.Title.Contains("`" + c + "`", StringComparison.Ordinal));
			Assert.True(own != null, c + " has no step with its name in the title");
			Assert.StartsWith("CO-", own.Id);
			ids.Add(int.Parse(own.Id.Substring(3), System.Globalization.CultureInfo.InvariantCulture));
			// the shape of every other step: what to do and expect, what to send back, nothing else
			Assert.Equal(1, Regex.Matches(own.Body, @"\*\*Do and expect:\*\* \S").Count);
			Assert.Matches(@"\*\*Send back:\*\* \S.{4,}", own.Body);
			Assert.Contains("`" + c + "`", own.Body);
			// English only, like the others: no French sentence inside
			Assert.DoesNotMatch(@"\b(Choisissez|Sélectionnez|Cliquez|résultat)\b", own.Body);
		}
		// one numbering, no gaps: the steps of the core section run from 1 without a hole
		var co = steps.Where(s => s.Id.StartsWith("CO-", StringComparison.Ordinal)).Select(s => int.Parse(s.Id.Substring(3), System.Globalization.CultureInfo.InvariantCulture)).ToList();
		// (the steps CO-80 and above were added for the plan features that had none, see docs/traceability.json: they form a second block, also without a hole)
		// (the steps CO-90 and above, fix round S, are a third block)
		var first = co.Where(n => n < 80).ToList();
		var second = co.Where(n => n >= 80 && n < 90).ToList();
		var third = co.Where(n => n >= 90).ToList();
		Assert.Equal(Enumerable.Range(1, first.Count), first);
		Assert.Equal(Enumerable.Range(80, second.Count), second);
		Assert.Equal(Enumerable.Range(90, third.Count), third);
		Assert.True(co.Count >= 53, "core steps: " + co.Count);
	}

	[Theory]
	[InlineData("docs/START_HERE.md")]
	[InlineData("docs/START_HERE.fr.md")]
	public void TheGuidesDoNotSayNoStepYetAndNameTheStepsOfTheCommandsThatHadNone(string rel)
	{
		string md = File.ReadAllText(Path.Combine(RepoRoot.Path, rel));
		Assert.DoesNotContain("no step yet", md, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("pas encore d'étape", md, StringComparison.OrdinalIgnoreCase);
		// the row of the commands that had no step cites the steps now
		Match row = Regex.Match(md, @"^\|[^\n]*`TerrainOrigin`[^\n]*$", RegexOptions.Multiline);
		Assert.True(row.Success);
		Assert.Matches(@"CO-31 (to|à) CO-43", row.Value);
		// and the download helper cites its own step
		Match dl = Regex.Match(md, @"^\|[^\n]*`TerrainDownload`[^\n]*$", RegexOptions.Multiline);
		Assert.True(dl.Success);
		Assert.Contains("CO-44", dl.Value);
		// every step named in a row of the jobs table exists
		var known = Steps().Select(s => s.Id).ToHashSet();
		foreach (Match m in Regex.Matches(row.Value + dl.Value, @"\bCO-\d+\b"))
		{
			Assert.Contains(m.Value, known);
		}
	}

	[Fact]
	public void NoStepSendsTheTesterToATestFileThatIsNotInThePackage()
	{
		// the Autzen sample is in tests/data only and is not shipped: no step names it, no step names a file under tests/
		Assert.DoesNotContain("Autzen", Doc, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("autzen_trim", Doc, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("tests/data", Doc);
		foreach (string rel in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string md = File.ReadAllText(Path.Combine(RepoRoot.Path, rel));
			Assert.DoesNotContain("Autzen", md, StringComparison.OrdinalIgnoreCase);
			Assert.DoesNotContain("tests/data", md);
		}
		// the city steps say who supplies the file, in the introduction of the section and where a coordinate system is typed
		var steps = Steps();
		string cityIntro = Doc.Substring(Doc.IndexOf("## The city:", StringComparison.Ordinal));
		cityIntro = cityIntro.Substring(0, cityIntro.IndexOf("### CY-1.", StringComparison.Ordinal));
		Assert.Contains("you supply the file", cityIntro);
		Assert.Contains("ships no LAS or LAZ sample", cityIntro);
		string crsStep = steps.Single(s => s.Id == "CY-3").Body;
		Assert.Contains("your own file's supplier states", crsStep);
		Assert.DoesNotContain("EPSG:2992", crsStep);
		// what the package does contain for a first build is named: the tutorial's sample (TerrainTutorial), which is never described as test data of the city
		Assert.True(File.Exists(Path.Combine(RepoRoot.Path, "src/Terra.Plugin/Terra.Tutorial.E-1027_MNT_300m.tif")));
		Assert.Contains("TerrainTutorial", Doc);
		// the test file itself is recorded with its licence, so a maintainer who wants to ship it knows the terms
		string prov = File.ReadAllText(Path.Combine(RepoRoot.Path, "docs/PROVENANCE.md"));
		Assert.Contains("autzen_trim.las", prov);
		Assert.Contains("not shipped in the package", prov);
	}
}
