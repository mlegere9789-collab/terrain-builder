using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Install;
using Xunit;

namespace Terra.Tests.FixT;

/// <summary>Fix round T (QC-10): the scripts, the workflow, the SBOM and the documents say what is true.</summary>
public sealed class FixTDocsTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	[Fact]
	public void TheRegenerationOfTheDifferentialListIsOneScriptThatReadsPrunesAndConfirmsAndEveryFailureNamesIt()
	{
		string sh = Read("scripts/regen_differential.sh");
		foreach (string must in new[] { "TERRA_WRITE_ALLOWLIST=1", "TERRA_DIFF_DUMP", "classify_diffs.py", "--prune", "confirm", "second, unmodified run", "--check", "unclassified", "cp \"$LIST.before\" \"$LIST\"" })
		{
			Assert.Contains(must, sh);
		}
		// the shell reads it without a syntax error
		var p = Process.Start(new ProcessStartInfo("bash", "-n \"" + Path.Combine(Terra.Tests.FixK.KTestKit.Root, "scripts", "regen_differential.sh") + "\"") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false });
		string err = p.StandardError.ReadToEnd();
		p.WaitForExit(20000);
		Assert.True(p.ExitCode == 0, err);
		// the suite says what to run, in each of its three tests and in one place
		string cs = Read("tests/Terra.Tests.Differential/IntentionalDiffs.cs");
		Assert.Contains("RegenerateCommand = \"scripts/regen_differential.sh\"", cs);
		Assert.Contains("THE DIFFERENTIAL SUITE FAILED", cs);
		foreach (string f in new[] { "DiffFuzz.cs", "E2E.cs", "GeodesySweep.cs" })
		{
			Assert.Contains("IntentionalDiffs.Explain(", Read("tests/Terra.Tests.Differential/" + f));
		}
		Assert.Contains("scripts/regen_differential.sh", Read("docs/TESTING.md"));
		Assert.Contains("scripts/regen_differential.sh", Read("tests/Terra.Tests.Differential/IntentionalDiffs.md"));
	}

	[Fact]
	public void TheListOfIntendedDifferencesHasNoLineThatIsStillUnclassified()
	{
		foreach (string l in File.ReadAllLines(Path.Combine(Terra.Tests.FixK.KTestKit.Root, "tests", "Terra.Tests.Differential", "IntentionalDiffs.txt")))
		{
			if (l.StartsWith("#", StringComparison.Ordinal) || l.Trim().Length == 0) { continue; }
			string[] p = l.Split('|');
			Assert.True(p.Length >= 5 && p[4].Trim().Length > 0 && p[4].Trim() != "unclassified", "unclassified line: " + (l.Length > 120 ? l.Substring(0, 120) : l));
		}
	}

	[Fact]
	public void TheReleaseWorkflowGivesEachSecretToOneStepAndPinsEveryActionByCommit()
	{
		string yml = Read(".github/workflows/release.yml");
		// the job's own environment holds no secret
		int env = yml.IndexOf("    env:", StringComparison.Ordinal);
		int steps = yml.IndexOf("    steps:", StringComparison.Ordinal);
		Assert.InRange(env, 0, steps);
		Assert.DoesNotContain("secrets.", yml.Substring(env, steps - env));
		// every action is a full commit
		foreach (Match m in Regex.Matches(yml, @"^\s*-\s*uses:\s*(\S+)", RegexOptions.Multiline | RegexOptions.CultureInvariant))
		{
			Assert.Matches(@"^[\w.-]+/[\w.-]+@[0-9a-f]{40}$", m.Groups[1].Value);
		}
		Assert.Contains("persist-credentials: false", yml);
		Assert.Contains("contents: read", yml);
		// the password, key password and alias reach only the step that builds and signs
		string[] blocks = Regex.Split(yml, @"\n      - ");
		foreach (string b in blocks)
		{
			bool signs = b.StartsWith("name: Build, sign and package", StringComparison.Ordinal);
			foreach (string secret in new[] { "secrets.TERRA_SIGN_STOREPASS", "secrets.TERRA_SIGN_KEYPASS", "secrets.TERRA_SIGN_ALIAS" })
			{
				if (b.Contains(secret + " }}") && !b.Contains("!= ''"))
				{
					Assert.True(signs, "the secret " + secret + " is given to a step that does not sign: " + b.Split('\n')[0]);
				}
			}
			if (b.Contains("secrets.TERRA_SIGN_PFX_BASE64 }}") && !b.Contains("!= ''"))
			{
				Assert.True(b.StartsWith("name: Prepare the key", StringComparison.Ordinal) || b.StartsWith("name: Import the certificate", StringComparison.Ordinal), "the key file is given to a step that does not prepare the key: " + b.Split('\n')[0]);
			}
		}
		// inside that step the dotnet processes run without the secrets
		string pkg = Read("scripts/package.sh");
		Assert.Contains("nosecrets()", pkg);
		foreach (string line in pkg.Split('\n').Where(l => Regex.IsMatch(l, @"^\s*(\[ ""\$NOBUILD"" = 1 \] \|\| )?(nosecrets )?dotnet\b|dotnet ""\$OUT")))
		{
			Assert.Contains("nosecrets", line);
		}
		Assert.DoesNotMatch(@"^dotnet ", pkg.Replace("\r", ""));
		Assert.DoesNotMatch(@"\n\s+dotnet (build|publish|test)", pkg);
	}

	[Fact]
	public void TheSbomSaysWhatItCoversAndWhatItDoesNot()
	{
		var files = new List<KeyValuePair<string, byte[]>>
		{
			new KeyValuePair<string, byte[]>("net48/Terra.Core.dll", new byte[] { (byte)'M', (byte)'Z', 1, 2, 3 }),
			new KeyValuePair<string, byte[]>("README.md", Encoding.UTF8.GetBytes("not a program file")),
			new KeyValuePair<string, byte[]>("terra.cmd", Encoding.UTF8.GetBytes("@echo off")),
		};
		string json = SbomWriter.Build(files, "9.9.9", Read("docs/THIRD-PARTY-NOTICES.md"));
		using JsonDocument doc = JsonDocument.Parse(json);
		JsonElement props = doc.RootElement.GetProperty("metadata").GetProperty("component").GetProperty("properties");
		JsonElement scope = props.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "terra:sbom-scope").GetProperty("value");
		string text = scope.GetString();
		Assert.Equal(SbomWriter.Scope, text);
		foreach (string must in new[] { "program file", "SHA256SUMS", "documentation", "launchers", "debugging symbols", "tutorial rasters", "P05" })
		{
			Assert.Contains(must, text);
		}
		// the text is true: the package builder lists every file of the package in SHA256SUMS.txt, the data files included
		string pkg = Read("scripts/package.sh");
		Assert.Contains("pytool sums \"$OUT\"", pkg);
		Assert.Contains("if rel == SUMS:", Read("scripts/pkgtools.py"));   // every file but the list itself
		// and the files that are not programs are not components
		Assert.DoesNotContain("README.md", json);
		Assert.DoesNotContain("\"name\": \"terra.cmd\"", json);
	}

	[Fact]
	public void TheThresholdDocumentSaysWhatTheSuiteChecksAndWhatTheQuietRunChecks()
	{
		string doc = Read("docs/ACCEPTANCE_THRESHOLDS.md");
		Assert.Contains("fails a stage only above 1.5", doc);
		Assert.Contains("the plan's 1.25 itself is judged only by the benchmark program", doc);
		string test = Read("tests/Terra.Tests.Unit/FixN/AcceptanceThresholdTests.cs");
		Assert.Contains("This test fails a stage only above 1.5", test);
		Assert.DoesNotContain("is not worse than n log n (fitted exponent at most 1.25).</summary>", test);
	}

	[Fact]
	public void TheClaimsOfThePreviousRoundThatTheReviewFoundFalseAreCorrected()
	{
		string q = Read("docs/FIXQ.md");
		Assert.DoesNotContain("`Terra.Tests.Rhino` (structure only) 11, 0 failed.", q);
		Assert.Contains("10 passed and 1 failed", q);
		Assert.Contains("5.14 cm", q);
		Assert.DoesNotContain("open by up to 4.1 cm in Madagascar, exactly as PROJ's", q);
		Assert.Contains("5.14 cm", Read("docs/CRS_NOT_IMPLEMENTED.md"));
	}

	[Fact]
	public void TheOneNumberingRuleOfTheOwnerStepsIsInOnePlaceAndBothProjectsUseIt()
	{
		string shared = Read("tests/Shared/VerificationStepBlocks.cs");
		Assert.Contains("CoBlockStarts = { 1, 80, 90,", shared);
		foreach (string f in new[] { "tests/Terra.Tests.Rhino/RhinoLayerStructureTests.cs", "tests/Terra.Tests.Unit/Ux/VerificationDocTests.cs", "tests/Terra.Tests.Unit/Ux/VerificationCoverageTests.cs" })
		{
			Assert.Contains("VerificationStepBlocks.AssertNoHoles", Read(f));
		}
		foreach (string f in new[] { "tests/Terra.Tests.Rhino/Terra.Tests.Rhino.csproj", "tests/Terra.Tests.Unit/Terra.Tests.Unit.csproj", "tests/Terra.Tests.Net48Assemblies/Terra.Tests.Net48Assemblies.csproj" })
		{
			Assert.Contains("../Shared/VerificationStepBlocks.cs", Read(f));
		}
		// the rule itself: blocks start at 1, 80, 90 ... and none may have a hole
		global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("CO", Enumerable.Range(1, 75).Concat(Enumerable.Range(80, 7)).Concat(Enumerable.Range(90, 6)));
		global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("RN", Enumerable.Range(1, 12));
		Assert.ThrowsAny<Exception>(() => global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("CO", Enumerable.Range(1, 75).Concat(new[] { 80, 81, 83 })));
		Assert.ThrowsAny<Exception>(() => global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("CO", Enumerable.Range(1, 75).Concat(new[] { 81 })));
		Assert.ThrowsAny<Exception>(() => global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("RN", new[] { 1, 2, 4 }));
		Assert.ThrowsAny<Exception>(() => global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles("CO", Enumerable.Range(1, 3).Concat(new[] { 1000 })));
	}

	[Fact]
	public void TheOwnerStepsOfThisRoundAreCo93ToCo95InBothLanguagesAndAskForTheNumbersTheReviewMissed()
	{
		foreach (string file in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string ver = Read(file);
			for (int n = 93; n <= 95; n++)
			{
				Assert.Matches("### CO-" + n + "\\. ", ver);
			}
		}
		string en = Read("docs/RHINO_VERIFICATION.md");
		foreach (string must in new[] { "the sky is **blue**", "not upside down", "seconds Rhino paused", "Esc", "unknown vertical system", "E1261", "Geneva", "current layer", "Back" })
		{
			Assert.Contains(must, en);
		}
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		foreach (string must in new[] { "ciel est **bleu**", "pas à l'envers", "système vertical inconnu", "calque courant", "Genève" })
		{
			Assert.Contains(must, fr);
		}
	}

	[Fact]
	public void TheHeightDocumentSaysTheLandBorderIsExactAndTheShippedNamesAreNeverReplacedByAFile()
	{
		string doc = Read("docs/HEIGHT_GRIDS.md");
		Assert.Contains("exact on a land border and widened by about 5 km", doc);
		Assert.Contains("unknown vertical system", doc);
		Assert.Contains("is ignored", doc);
		Assert.Contains("W1260", doc);
		string codes = Read("docs/MESSAGE_CODES.md");
		Assert.Contains("1260-1279", codes);
		foreach (string c in new[] { "W1260", "E1261", "E1263" })
		{
			Assert.Matches("\\| " + c + " \\| " + (c[0] == 'W' ? "Warn" : "Block") + " \\|", codes);
		}
	}
}
