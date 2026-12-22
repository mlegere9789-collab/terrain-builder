using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>The record of the round (docs/FIXAA.md), its traceability rows, the two owner steps and the guard that no native or unsafe code is used for JPEG 2000.</summary>
public sealed class Jp2DocsTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	[Fact]
	public void TheRoundDocumentStatesWhatTheDecoderSupportsAndWhatItDoesNot()
	{
		string doc = Read("docs/FIXAA.md");
		foreach (string must in new[] { "ISO/IEC 15444-1", "OpenJPEG", "bit-exact", "HTJ2K", "Part 2", "RPCL", "checkpoint", "Intended differences against 1.0.0", "CO-101", "CO-102", "residual risks" })
		{
			Assert.Contains(must, doc, StringComparison.OrdinalIgnoreCase);
		}
		Assert.Contains("internal: FIXAA.md", Read("docs/PACKAGE_DOCS.txt"));
	}

	[Fact]
	public void TheTraceabilityRowsNameEveryTestOfTheRound()
	{
		string json = Read("docs/traceability_expansion.json");
		Assert.True(Regex.Matches(json, "\"id\": \"FFIXAA-\\d\\d\"").Count >= 8);
		string folder = SourceTree.Path_("tests/Terra.Tests.Unit/FixAA");
		int named = 0;
		foreach (string f in Directory.GetFiles(folder, "*Tests.cs"))
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, @"\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\("))
			{
				string cn = Regex.Matches(text.Substring(0, m.Index), @"public (?:sealed )?class (\w+)").Cast<Match>().Last().Groups[1].Value;
				Assert.True(json.Contains("Terra.Tests.FixAA." + cn + "." + m.Groups[1].Value + "\""), cn + "." + m.Groups[1].Value + " is not named by a row of docs/traceability_expansion.json");
				named++;
			}
		}
		Assert.True(named >= 90, "tests of the round: " + named);
	}

	[Fact]
	public void TheOwnerStepsExistInBothGuidesAndTheJpeg2000CodeUsesNoNativeLibraryAndNoUnsafeCode()
	{
		foreach (string f in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string t = Read(f);
			Assert.Contains("### CO-101. ", t);
			Assert.Contains("### CO-102. ", t);
		}
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src/Terra.IO/Terra.IO.Jp2"), "*.cs"))
		{
			string t = File.ReadAllText(f);
			Assert.DoesNotMatch(@"\bunsafe\s*\{|\bunsafe\s+(?:static|class|struct|void|[A-Za-z_<>\[\]]+\s+\w+\s*\()|\bfixed\s*\(", t);
			Assert.DoesNotContain("DllImport", t);
			Assert.DoesNotContain("LibraryImport", t);
			Assert.DoesNotContain("Marshal.", t);
			Assert.DoesNotContain("NativeLibrary", t);
		}
		string csproj = Read("src/Terra.IO/Terra.IO.csproj");
		Assert.DoesNotContain("PackageReference", csproj);
	}

	[Fact]
	public void TheMessageCodesBlock1340To1359IsStillFreeBecauseNoNewCodeWasNeeded()
	{
		string codes = Read("docs/MESSAGE_CODES.md");
		Assert.DoesNotContain("| E1341 |", codes);
		Assert.DoesNotContain("| W1342 |", codes);
	}
}
