using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Install;
using Terra.Tests.Fix;
using Terra.Tests.FixN;
using Xunit;

namespace Terra.Tests.FixW;

/// <summary>
/// The guides of the release and install path (fix round W): what Windows may show for a downloaded zip, how to check the checksums on Windows, the two Rhino risks with an owner step, the signing set-up that a
/// non-expert on Windows can follow, the workflow that signs on GitHub (every secret and variable it reads is documented), no figure that the build can contradict, and no internal id in a shipped document.
/// </summary>
public sealed class FixWDocsTests
{
	// the French parts use no-break spaces before : ; ? ! and inside « »: compared as plain spaces
	private static string Doc(string rel) => SourceTree.Read(rel).Replace('\u00a0', ' ').Replace('\u202f', ' ');

	// ------------------------------------------------------------------ the Windows dialogs (QC9-03), the checksums (QC9-01), the two Rhino risks (QC9-10)

	[Fact]
	public void TheGuidesSayWhatWindowsMayShowForADownloadedZip_InBothLanguages_AndThatNobodySawIt()
	{
		string en = Doc("docs/START_HERE.md"), fr = Doc("docs/START_HERE.fr.md"), ac = Doc("docs/APP_CONTROL.md");
		foreach (string must in new[] { "Mark of the Web", "SmartScreen", "Windows protected your PC", "Unblock", "Properties", "Extract all", "Unblock-File", "_PackageManager", "Smart App Control", "CO-96", "never seen any of these dialogs" })
		{
			Assert.Contains(must, en);
		}
		foreach (string must in new[] { "Mark of the Web", "SmartScreen", "Windows a protégé votre ordinateur", "Débloquer", "Propriétés", "Extraire tout", "Unblock-File", "_PackageManager", "Smart App Control", "CO-96", "n'ont jamais vu aucune de ces fenêtres" })
		{
			Assert.Contains(must, fr);
		}
		Assert.Contains("A downloaded zip: the mark Windows puts on it, SmartScreen, and what a signature changes", ac);
		Assert.Contains("Un zip téléchargé : la marque que Windows y met, SmartScreen, et ce que change une signature", ac);
		Assert.Contains("Nobody who wrote this has seen these dialogs", ac);
		Assert.Contains("Aucun auteur n'a vu ces fenêtres", ac);
		// the guide says what a signature does not change
		Assert.Contains("can still get the SmartScreen question for a while", en);
		Assert.Contains("peut encore recevoir la question de SmartScreen pendant un temps", fr);
		// SmartScreen is not named only in the error text of the loader any more
		Assert.Contains("SmartScreen", Doc("docs/SIGNING_SETUP.md"));
	}

	[Fact]
	public void TheGuidesTellAWindowsUserHowToCheckTheChecksums_AndWhatTheCheckCannotDo()
	{
		foreach (string guide in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string t = Doc(guide);
			foreach (string must in new[] { "Get-FileHash -Algorithm SHA256", "certutil -hashfile", "SHA256SUMS", "package check-folder", "--sums-sha256", "sha256sum" })
			{
				Assert.Contains(must, t);
			}
		}
		Assert.Contains("only shows that the folder is complete and consistent", Doc("docs/START_HERE.md"));
		Assert.Contains("montre seulement que le dossier est complet et cohérent", Doc("docs/START_HERE.fr.md"));
	}

	[Fact]
	public void TheTwoRhinoRisksAreNamedInTheGuidesAndHaveOwnerSteps_InBothLanguages()
	{
		foreach (var (guide, step) in new[] { ("docs/START_HERE.md", "docs/RHINO_VERIFICATION.md"), ("docs/START_HERE.fr.md", "docs/RHINO_VERIFICATION.fr.md") })
		{
			string t = Doc(guide);
			Assert.Contains("4.8", t);
			Assert.Contains("CO-97", t);
			Assert.Contains("yak install", t);
			Assert.Contains("GUID", t);
			Assert.Contains("net8.0", t);
			string v = Doc(step);
			Assert.Contains("### CO-96.", v);
			Assert.Contains("### CO-97.", v);
			foreach (string id in new[] { "CO-96", "CO-97" })
			{
				string block = v.Substring(v.IndexOf("### " + id + ".", StringComparison.Ordinal));
				int next = block.IndexOf("\n### ", 3, StringComparison.Ordinal);
				if (next > 0) block = block.Substring(0, next);
				Assert.True(block.Contains("**Do and expect:**") || block.Contains("**Faire et attendre :**"), id);
				Assert.True(block.Contains("**Send back:**") || block.Contains("**Renvoyer :**"), id);
			}
		}
		// the one numbering rule of the steps allows them: block 90 to 99
		Assert.Contains("CO-90 up to CO-99", SourceTree.Read("tests/Shared/VerificationStepBlocks.cs"));
	}

	[Fact]
	public void TheAppControlPage_NoLongerWritesNumbersThatTheBuildCanContradict()
	{
		string t = Doc("docs/APP_CONTROL.md");
		Assert.DoesNotMatch(@"\d+ managed assemblies", t);
		Assert.DoesNotMatch(@"\d+ assemblages gérés", t);
		Assert.Contains("note F10", t);
		// and the check still prints the numbers it measured
		string src = SourceTree.Read("src/Terra.Install/OfflineFolderChecker.cs");
		Assert.Contains("managed assemblies (", src);
		Assert.Contains("compressed, decompressed into memory", src);
	}

	// ------------------------------------------------------------------ the signing set-up (QC9-04)

	[Fact]
	public void TheSigningSetUp_GivesANonExpertTheRoutes_InBothLanguages_WithTheSameSections()
	{
		string t = Doc("docs/SIGNING_SETUP.md");
		var en = Regex.Matches(t.Substring(0, t.IndexOf("# Signer Terrain Builder", StringComparison.Ordinal)), @"^## (\d+)\.", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
		var fr = Regex.Matches(t.Substring(t.IndexOf("# Signer Terrain Builder", StringComparison.Ordinal)), @"^## (\d+)\.", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
		Assert.Equal(new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11" }, en);
		Assert.Equal(en, fr);
		string[] enSub = Regex.Matches(t.Substring(0, t.IndexOf("# Signer Terrain Builder", StringComparison.Ordinal)), @"^### (4\.\d)", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
		string[] frSub = Regex.Matches(t.Substring(t.IndexOf("# Signer Terrain Builder", StringComparison.Ordinal)), @"^### (4\.\d)", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
		Assert.Equal(enSub, frSub);
		Assert.Equal(6, enSub.Length);
		// the recommendation and the three people
		foreach (string must in new[] { "Route A (recommended)", "If an assistant builds the package for you", "Route C: building on your own Windows PC", "Which route is practical for whom", "New repository secret", "Run workflow", "Publish release", "Draft" })
		{
			Assert.Contains(must, t);
		}
		foreach (string must in new[] { "Voie A (recommandée)", "Si un assistant fabrique le paquet pour vous", "Voie C : fabriquer sur votre propre PC Windows", "Quelle voie convient à qui", "New repository secret", "Run workflow", "Publish release", "brouillon" })
		{
			Assert.Contains(must, t);
		}
		// the certificate options in plain words, with costs said to be approximate and unverified, and availability said to change
		Assert.Contains("approximate; not verified by the authors; prices change", t);
		Assert.Contains("approximatif ; non vérifié par les auteurs ; les prix changent", t);
		Assert.Contains("has changed more than once and still changes", t);
		Assert.Contains("a changé plus d'une fois et change encore", t);
		foreach (string must in new[] { "Artifact Signing", "DigiCert", "Sectigo", "SSL.com", "cloud signing", "hardware token", "self-signed" })
		{
			Assert.Contains(must, t);
		}
	}

	[Fact]
	public void TheBuildPrerequisitesAreListed_AndWslIsNoLongerARoute()
	{
		string t = Doc("docs/SIGNING_SETUP.md");
		foreach (string must in new[] { "Git for Windows", ".NET 8 SDK", "Python 3.8 or newer", "Microsoft Store", "Java 11 or newer", "signtool.exe", "Not needed: `zip`, `unzip`, `sha256sum`, WSL", "package.ps1", "Never run on Windows" })
		{
			Assert.Contains(must, t);
		}
		foreach (string must in new[] { "Git for Windows", "SDK .NET 8", "Python 3.8 ou plus récent", "Microsoft Store", "Java 11 ou plus récent", "signtool.exe", "Pas nécessaires : `zip`, `unzip`, `sha256sum`, WSL", "package.ps1" })
		{
			Assert.Contains(must, t);
		}
		Assert.Contains("**WSL is not a route.**", t);
		Assert.Contains("**WSL n'est pas une voie.**", t);
		Assert.DoesNotContain("WSL, or Git Bash with `zip` and `sha256sum`", t);
		Assert.DoesNotContain("(WSL, ou Git Bash avec `zip` et `sha256sum`)", t);
		// the pinned jar is given with its address and its checksum
		Assert.Contains("https://github.com/ebourg/jsign/releases/download/7.1/jsign-7.1.jar", t);
		Assert.Contains("cfb48b07fdd2ee199bfc9e71d8dccdde67a799c4793602e446c7a101be62b3c4", t);
		Assert.Contains("cfb48b07fdd2ee199bfc9e71d8dccdde67a799c4793602e446c7a101be62b3c4", Doc(".github/workflows/release.yml"));
		// what was never run on Windows is said
		Assert.Contains("**Not tested:** anything on Windows", t);
		Assert.Contains("**Non testé :** tout ce qui se passe sous Windows", t);
	}

	[Fact]
	public void EverySecretAndVariableTheWorkflowReads_IsDocumentedInTheSigningSetUp()
	{
		string yml = Doc(".github/workflows/release.yml");
		string doc = Doc("docs/SIGNING_SETUP.md");
		var secrets = Regex.Matches(yml, @"secrets\.([A-Z0-9_]+)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
		var vars = Regex.Matches(yml, @"vars\.([A-Z0-9_]+)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
		Assert.True(secrets.Count >= 8 && vars.Count >= 10, secrets.Count + " secrets, " + vars.Count + " variables");
		foreach (string n in secrets.Concat(vars))
		{
			Assert.True(doc.Split(new[] { "# Signer Terrain Builder" }, StringSplitOptions.None)[0].Contains("`" + n + "`"), n + " is read by the workflow and is not named in the English part of docs/SIGNING_SETUP.md");
			Assert.True(doc.Split(new[] { "# Signer Terrain Builder" }, StringSplitOptions.None)[1].Contains("`" + n + "`"), n + " is read by the workflow and is not named in the French part of docs/SIGNING_SETUP.md");
		}
		// the routes of the workflow are the routes of the guide
		foreach (string route in new[] { "pfx", "artifact-signing", "azure-keyvault", "cloud", "signtool", "sign-tool" })
		{
			Assert.Contains("SIGN_ROUTE", yml);
			Assert.Contains("| `" + route + "` |", doc);
			Assert.True(yml.Contains("'" + route + "'") || yml.Contains("\n            " + route + ")"), route + " is not a route of the workflow");
		}
	}

	[Fact]
	public void TheWorkflow_PinsEveryAction_KeepsSecretsOutOfTheShellText_AndGivesWriteAccessToTheReleaseJobOnly()
	{
		string yml = Doc(".github/workflows/release.yml");
		foreach (Match m in Regex.Matches(yml, @"uses:\s*(\S+)"))
		{
			Assert.Matches(@"^[\w.-]+/[\w.-]+@[0-9a-f]{40}$", m.Groups[1].Value);
		}
		// a secret is only ever an env: value (the shell text never holds ${{ secrets...}})
		bool inRun = false;
		foreach (string line in yml.Replace("\r", "").Split('\n'))
		{
			if (Regex.IsMatch(line, @"^\s*run:\s*\|")) { inRun = true; continue; }
			if (inRun && line.Length > 0 && !line.StartsWith("          ", StringComparison.Ordinal) && !line.StartsWith("            ", StringComparison.Ordinal)) inRun = false;
			if (inRun) Assert.DoesNotContain("${{", line);
		}
		Assert.DoesNotContain("pull_request", yml);
		Assert.DoesNotContain("persist-credentials: true", yml);
		Assert.Equal(1, Regex.Matches(yml, @"contents:\s*write").Count);
		Assert.True(yml.IndexOf("contents: write", StringComparison.Ordinal) > yml.IndexOf("  release:", StringComparison.Ordinal));
		Assert.Contains("scripts/package.sh --check-signing", yml);
		Assert.Contains("scripts/package.sh --release --manifest-url \"$MANIFEST_URL\" --require-signed", yml);
		Assert.True(yml.IndexOf("--check-signing", StringComparison.Ordinal) < yml.IndexOf("--release --manifest-url", StringComparison.Ordinal));
		// the prerequisites are installed by the workflow itself
		foreach (string must in new[] { "actions/setup-dotnet@", "actions/setup-python@", "actions/setup-java@", "8.0.x", "10.0.x", "dotnet tool install --global --prerelease sign", "Import-PfxCertificate", "gh release create", "--draft" })
		{
			Assert.Contains(must, yml);
		}
		// the Windows job asks Windows
		foreach (string must in new[] { "Get-AuthenticodeSignature", "Get-FileHash", "Expand-Archive", "package check-folder", "--sums-sha256", "runs-on: windows-latest" })
		{
			Assert.Contains(must, yml);
		}
		// it stops before the build when something is missing, saying what
		Assert.Contains("Nothing was built.", yml);
		Assert.Contains("Set the secret TERRA_SIGN_STOREPASS", yml);
	}

	[ToolFact("actionlint")]
	public void TheWorkflowPassesActionlint_AndItsShellStepsPassShellcheckWhenThatIsInstalled()
	{
		string exe = ToolFactAttribute.Find("actionlint");
		var args = new List<string>();
		if (ToolFactAttribute.Find("shellcheck") != null)
		{
			args.Add("-shellcheck=" + ToolFactAttribute.Find("shellcheck"));
		}
		args.Add(SourceTree.Path_(".github/workflows/release.yml"));
		var r = FixWScriptTests.Run(exe, args);
		Assert.True(r.code == 0, r.output);
	}

	[ToolFact("shellcheck")]
	public void TheScriptsAreShellcheckClean()
	{
		var r = FixWScriptTests.Run(ToolFactAttribute.Find("shellcheck"), new[] { "-S", "warning", SourceTree.Path_("scripts/package.sh"), SourceTree.Path_("scripts/sign_binaries.sh"), SourceTree.Path_("scripts/test-signing.sh"), SourceTree.Path_("scripts/test-workflow.sh"), SourceTree.Path_("scripts/lib/find_python.sh") });
		Assert.True(r.code == 0, r.output);
	}

	[Fact]
	public void TheWindowsEntryPoint_ChecksItsPrerequisitesAndNamesWhereToGetEach_AndNeverUsesTheWslBash()
	{
		string ps = Doc("scripts/package.ps1");
		foreach (string must in new[] { "Git for Windows", "dotnet --list-sdks", "python.org", "Microsoft Store", "Java", "signtool", "bin\\bash.exe", "System32", "scripts/package.sh", "never been run", "-CheckSigning", "-RequireSigned", "-ManifestUrl" })
		{
			Assert.Contains(must, ps);
		}
		Assert.DoesNotContain("SystemRoot", ps); Assert.DoesNotContain("windir", ps);
		Assert.Contains("NOT the \"bash.exe\" of C:\\Windows\\System32: that one starts WSL", ps);
	}

	// ------------------------------------------------------------------ no internal id in a shipped document (QC9-09)

	[Fact]
	public void NoShippedDocumentCarriesAnInternalId_AFindingNumber_OrTheNameOfAFixRound()
	{
		var ship = Doc("docs/PACKAGE_DOCS.txt").Replace("\r", "").Split('\n').Where(l => l.StartsWith("ship:", StringComparison.Ordinal)).Select(l => l.Substring(5).Trim()).ToList();
		Assert.True(ship.Count > 25);
		var patterns = new[] { @"\bQC-?\d+", @"\bQC\d+-\d+", @"\bAUD-?\d", @"[Ff]ix round [A-Z]\b", @"\b[Ff]ix round\b", @"\bFix[A-Z]\b", @"\bFIX[A-Z]\b", @"\bFFIX", @"\b[Ff]ix-round\b" };
		var found = new List<string>();
		foreach (string f in ship)
		{
			string text = Doc("docs/" + f);
			foreach (string p in patterns)
			{
				foreach (Match m in Regex.Matches(text, p))
				{
					found.Add(f + ": " + m.Value);
				}
			}
		}
		Assert.True(found.Count == 0, "internal ids in shipped documents: " + string.Join("; ", found.Take(25)));
	}

	[Fact]
	public void ThePackageTextsGeneratedForTheRoot_ReadmeAndManifest_CarryNoInternalIdEither()
	{
		string sh = Doc("scripts/package.sh");
		// the stale-text guard of package.sh: the generated texts are produced from the product, not copied from a record
		Assert.Contains("README.md README.fr.md manifest.yml manual.en.html manual.fr.html START_HERE.md START_HERE.fr.md", sh);
		var ids = new[] { @"\bQC-?\d+", @"\bAUD-?\d", @"[Ff]ix round [A-Z]\b" };
		foreach (string f in new[] { "src/Terra.Core/Terra.Manual.Manual.en.md", "src/Terra.Core/Terra.Manual.Manual.fr.md" })
		{
			foreach (string p in ids)
			{
				Assert.DoesNotMatch(p, Doc(f));
			}
		}
	}
}

/// <summary>A fact that needs a command-line tool (actionlint, shellcheck) that is on the PATH or in ~/go/bin; skipped with the reason when it is not.</summary>
public sealed class ToolFactAttribute : FactAttribute
{
	public ToolFactAttribute(string tool)
	{
		if (Find(tool) == null)
		{
			Skip = "skipped: " + tool + " is not installed (go install github.com/rhysd/actionlint/cmd/actionlint@v1.7.7, pip install shellcheck-py)";
		}
	}

	public static string Find(string tool)
	{
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		foreach (string c in new[] { tool, Path.Combine(home, "go", "bin", tool) })
		{
			if (FixWScriptTests.Run(c, new[] { tool == "shellcheck" ? "--version" : "-version" }).code == 0)
			{
				return c;
			}
		}
		return null;
	}
}
