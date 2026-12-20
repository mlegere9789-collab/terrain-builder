using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-2 (the .yak and the .rhi carry the LICENSE; what the two formats share is said honestly) and m-6 (only user-facing documents ship: the recovered 1.0.0 audit and QC logs do not).
/// </summary>
[Collection("WorkingFolder")]
public sealed class PackageLicenseAndDocsTests
{
	private static string FakeBuild(string dir)
	{
		string build = Path.Combine(dir, "build");
		foreach (string rt in new[] { "net48", "net7.0", "net8.0" })
		{
			Directory.CreateDirectory(Path.Combine(build, rt));
			byte[] pe = new byte[3000];
			new Random(rt.Length).NextBytes(pe);
			pe[0] = (byte)'M';
			pe[1] = (byte)'Z';
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), pe);
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.Gh.gha"), pe);
		}
		return build;
	}

	[Fact]
	public void TheYakAndTheRhiContainTheLicenseFileOfTheRepositoryByteForByte()
	{
		string dir = KTestKit.NewFolder("lic");
		try
		{
			string build = FakeBuild(dir);
			string license = Path.Combine(KTestKit.Root, "LICENSE");
			string outDir = Path.Combine(dir, "out");
			Directory.CreateDirectory(outDir);
			var r = KTestKit.RunTerra(dir, "package", "build", "--build-dir", build, "--out", outDir, "--version", "1.0.1", "--license", license);
			Assert.True(r.Code == 0, r.Out + r.Err);
			foreach (string pattern in new[] { "*.yak", "*.rhi" })
			{
				string packed = Directory.GetFiles(outDir, pattern).Single();
				using ZipArchive zip = ZipFile.OpenRead(packed);
				ZipArchiveEntry e = zip.GetEntry("LICENSE");
				Assert.True(e != null, "LICENSE is not at the root of " + Path.GetFileName(packed));
				using Stream s = e.Open();
				using MemoryStream ms = new MemoryStream();
				s.CopyTo(ms);
				Assert.Equal(File.ReadAllBytes(license), ms.ToArray());
				// it is listed in the checksums like every other file
				ZipArchiveEntry sums = zip.GetEntry("SHA256SUMS");
				using StreamReader sr = new StreamReader(sums.Open(), Encoding.UTF8);
				Assert.Contains("  LICENSE\n", sr.ReadToEnd());
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void APackageWithoutALicenseFileIsRefusedByTheBuildAndByTheCheck()
	{
		string dir = KTestKit.NewFolder("nolic");
		try
		{
			string build = FakeBuild(dir);
			string outDir = Path.Combine(dir, "out");
			Directory.CreateDirectory(outDir);
			// no --license and no LICENSE in the build folder
			var r = KTestKit.RunTerra(dir, "package", "build", "--build-dir", build, "--out", outDir, "--version", "1.0.1");
			Assert.NotEqual(0, r.Code);
			Assert.Contains("P14", r.Out + r.Err);
			var c = KTestKit.RunTerra(dir, "package", "check", Directory.GetFiles(outDir, "*.yak").Single());
			Assert.NotEqual(0, c.Code);
			Assert.Contains("P14", c.Out + c.Err);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheLicenseOfTheBuildFolderIsTakenWhenNoneIsNamed()
	{
		string dir = KTestKit.NewFolder("lic2");
		try
		{
			string build = FakeBuild(dir);
			File.Copy(Path.Combine(KTestKit.Root, "LICENSE"), Path.Combine(build, "LICENSE"));
			string outDir = Path.Combine(dir, "out");
			Directory.CreateDirectory(outDir);
			var r = KTestKit.RunTerra(dir, "package", "build", "--build-dir", build, "--out", outDir, "--version", "1.0.1");
			Assert.True(r.Code == 0, r.Out + r.Err);
			using ZipArchive zip = ZipFile.OpenRead(Directory.GetFiles(outDir, "*.rhi").Single());
			Assert.NotNull(zip.GetEntry("LICENSE"));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheManifestLicenseFieldPointsAtTheLicenseFileInThePackage()
	{
		string dir = KTestKit.NewFolder("man");
		try
		{
			var r = KTestKit.RunTerra(dir, "package", "manifest", "--version", "1.0.1");
			Assert.Equal(0, r.Code);
			Match m = Regex.Match(r.Out, @"^license:\s*(.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
			Assert.True(m.Success, r.Out);
			Assert.Contains("LICENSE", m.Groups[1].Value);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ThePackageDocsSayWhatTheRhiAndTheYakShareAndWhatIsNotVerified()
	{
		// the two files are written with one layout by design (a zip with manifest.yml, SHA256SUMS, the three runtime folders): the texts the person reads say so and say that Rhino's installer was not tried
		foreach (string rel in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md", "docs/RHINO_VERIFICATION.md" })
		{
			string text = KTestKit.ReadRepo(rel);
			Assert.Matches(rel.EndsWith(".fr.md", StringComparison.Ordinal) ? "(?is)\\.rhi.{0,600}m[eê]me (contenu|disposition|structure)" : "(?is)\\.rhi.{0,600}same (layout|content|files)", text);
		}
		string dir = KTestKit.NewFolder("docs");
		try
		{
			var r = KTestKit.RunTerra(dir, "package", "docs", "--out", dir, "--version", "1.0.1");
			Assert.Equal(0, r.Code);
			string readme = File.ReadAllText(Path.Combine(dir, "README.md"));
			Assert.Matches("(?is)\\.rhi.{0,500}same (layout|content|files)", readme);
			string readmeFr = File.ReadAllText(Path.Combine(dir, "README.fr.md"));
			Assert.Matches("(?is)\\.rhi.{0,500}m[eê]me (contenu|disposition|structure)", readmeFr);
		}
		finally { Directory.Delete(dir, true); }
	}

	// ------------------------------------------------------------------------------------------------ m-6

	private static readonly string[] InternalLogs =
	{
		"AUDIT_AND_QC_LOG.md", "FEATURE_STATUS.md", "PLAN_CONFLICTS.md", "AUDIT_OF_USER_ZIP.md", "PLAN_REQUIREMENTS_MATRIX.md", "MUTATION_PASS2.md", "R15_SIMPLIFICATION.md", "FUZZING.md", "SCALABILITY.md",
		"AUDIT_FIX_AUD1_FIXD.md", "QC1_FIX_H.md", "TESTING.md", "INTENT_HELDOUT.md", "NEUTRALITY_REVIEW.md",
	};

	private static (List<string> Ship, List<string> Internal) ReadList()
	{
		string text = KTestKit.ReadRepo("docs/PACKAGE_DOCS.txt");
		List<string> ship = new List<string>();
		List<string> inner = new List<string>();
		foreach (string raw in text.Split('\n'))
		{
			string line = raw.Trim();
			if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) { continue; }
			Match m = Regex.Match(line, @"^(ship|internal):\s+(\S+)(\s+-\s+.+)?$", RegexOptions.CultureInvariant);
			Assert.True(m.Success, "line not understood: " + line);
			if (m.Groups[1].Value == "internal")
			{
				Assert.True(m.Groups[3].Success, "an internal document needs a one-line reason: " + line);
			}
			(m.Groups[1].Value == "ship" ? ship : inner).Add(m.Groups[2].Value);
		}
		return (ship, inner);
	}

	[Fact]
	public void EveryDocumentIsClassifiedAsShippedOrInternalAndTheInternalLogsDoNotShip()
	{
		var (ship, inner) = ReadList();
		Assert.DoesNotContain(ship, s => ship.Count(x => x == s) > 1);
		foreach (string log in InternalLogs)
		{
			Assert.DoesNotContain(ship, s => Path.GetFileName(s) == log);
			Assert.Contains(inner, s => Path.GetFileName(s) == log);
		}
		string docs = Path.Combine(KTestKit.Root, "docs");
		var all = Directory.GetFiles(docs, "*.md", SearchOption.TopDirectoryOnly).Select(f => Path.GetFileName(f))
			.Concat(Directory.GetFiles(Path.Combine(docs, "recovered_1.0.0"), "*.md").Select(f => "recovered_1.0.0/" + Path.GetFileName(f)))
			.Concat(Directory.GetFiles(Path.Combine(docs, "recovered_1.0.0", "integration"), "*.md").Select(f => "recovered_1.0.0/integration/" + Path.GetFileName(f)))
			.ToList();
		foreach (string f in all)
		{
			Assert.True(ship.Contains(f) || inner.Contains(f), f + " is neither 'ship:' nor 'internal:' in docs/PACKAGE_DOCS.txt");
		}
		foreach (string f in ship.Concat(inner))
		{
			Assert.True(File.Exists(Path.Combine(docs, f.Replace('/', Path.DirectorySeparatorChar))), "listed but missing: " + f);
		}
		Assert.Contains("RHINO_VERIFICATION.md", ship);
		Assert.Contains("MESSAGE_CODES.md", ship);
		Assert.Contains("PROVIDER-NOTICES.md", ship);
	}

	[Fact]
	public void ThePackageScriptCopiesOnlyTheListedDocuments()
	{
		string sh = KTestKit.ReadRepo("scripts/package.sh");
		Assert.Contains("docs/PACKAGE_DOCS.txt", sh);
		Assert.DoesNotContain("cp docs/*.md", sh);
		Assert.DoesNotContain("\"$R\"/*.md", sh);
		Assert.Contains("--license", sh);
		// nothing that ships names one of the internal logs as a link target
		var (ship, _) = ReadList();
		string docs = Path.Combine(KTestKit.Root, "docs");
		foreach (string s in ship.Where(x => x.EndsWith(".md", StringComparison.Ordinal)))
		{
			string text = File.ReadAllText(Path.Combine(docs, s.Replace('/', Path.DirectorySeparatorChar)));
			foreach (string log in InternalLogs.Where(l => l != "NEUTRALITY_REVIEW.md" && l != "TESTING.md"))
			{
				Assert.False(text.Contains("](" + log + ")") || text.Contains("](docs/" + log + ")"), s + " links to the internal document " + log);
			}
		}
	}
}
