using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Install;
using Terra.Tests.Fix;
using Terra.Tests.FixG;
using Xunit;

namespace Terra.Tests.FixW;

/// <summary>
/// The offline folder is verified by the tool the recipient is told to use: <c>terra package check-folder</c> reads SHA256SUMS.txt (every listed file present with its hash, no unlisted file), requires every
/// file a package holds, and compares the hash of SHA256SUMS.txt itself with a value from outside. These are the mutations of the independent review of the release (a changed checksum file, a deleted
/// checksum file, a deleted licence, a deleted plug-in library, an extra file).
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixWFolderTests
{
	[Fact]
	public void ACompleteFolderWithItsChecksumsPasses_AndPrintsTheHashOfTheChecksumFile()
	{
		string dir = WKit.FullFolder();
		try
		{
			var f = WKit.Check(dir);
			Assert.Empty(WKit.ErrorCodes(f));
			var note = f.Single(x => x.Code == "F20");
			Assert.False(note.Error);
			Assert.Contains(WKit.Sha256(Path.Combine(dir, "SHA256SUMS.txt")), note.Text);
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void AChangedChecksumFile_IsRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			string p = Path.Combine(dir, "SHA256SUMS.txt");
			char[] t = File.ReadAllText(p).ToCharArray();
			t[0] = t[0] == '0' ? '1' : '0';
			File.WriteAllText(p, new string(t));
			var codes = WKit.ErrorCodes(WKit.Check(dir));
			Assert.Contains("F16", codes);
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void ADeletedChecksumFile_IsRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			File.Delete(Path.Combine(dir, "SHA256SUMS.txt"));
			var f = WKit.Check(dir);
			Assert.Contains("F15", WKit.ErrorCodes(f));
			Assert.Contains("F18", WKit.ErrorCodes(f));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void ADeletedLicence_IsRefused_EvenWhenTheListIsMadeToAgree()
	{
		string dir = WKit.FullFolder();
		try
		{
			File.Delete(Path.Combine(dir, "LICENSE"));
			var f = WKit.Check(dir);
			Assert.Contains("F16", WKit.ErrorCodes(f));
			Assert.Contains("F18", WKit.ErrorCodes(f));
			WKit.WriteSums(dir);
			var again = WKit.Check(dir);
			Assert.DoesNotContain("F16", WKit.ErrorCodes(again));
			Assert.Contains(again, x => x.Code == "F18" && x.Text.StartsWith("LICENSE is missing", StringComparison.Ordinal));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void ADeletedPluginLibraryOfOneLayout_IsRefused_EvenWhenAnotherLayoutHoldsTheSameBytes()
	{
		string dir = WKit.FullFolder();
		try
		{
			// the review's case: net7.0/Terra.Sun.dll deleted while net8.0/Terra.Sun.dll is byte for byte the same file
			File.WriteAllBytes(Path.Combine(dir, "net8.0", "Terra.Sun.dll"), File.ReadAllBytes(Path.Combine(dir, "net7.0", "Terra.Sun.dll")));
			File.WriteAllText(Path.Combine(dir, "sbom.cdx.json"), SbomWriter.BuildFromFolder(dir, "1.0.1", WKit.NoticesMarkdown, "8.0.34"));
			WKit.WriteSums(dir);
			Assert.Empty(WKit.ErrorCodes(WKit.Check(dir)));
			File.Delete(Path.Combine(dir, "net7.0", "Terra.Sun.dll"));
			var f = WKit.Check(dir);
			Assert.Contains(f, x => x.Error && x.Code == "F18" && x.Text.StartsWith("net7.0/Terra.Sun.dll", StringComparison.Ordinal));
			Assert.Contains(f, x => x.Error && x.Code == "F16" && x.Text.StartsWith("net7.0/Terra.Sun.dll", StringComparison.Ordinal));
			// and with the list rewritten to match, the required-file rule still stops it
			WKit.WriteSums(dir);
			Assert.Contains(WKit.Check(dir), x => x.Error && x.Code == "F18" && x.Text.StartsWith("net7.0/Terra.Sun.dll", StringComparison.Ordinal));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void AnExtraFile_IsRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			File.WriteAllText(Path.Combine(dir, "extra.txt"), "not part of the package");
			Assert.Contains(WKit.Check(dir), x => x.Error && x.Code == "F17" && x.Text.StartsWith("extra.txt", StringComparison.Ordinal));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void AChangedFile_IsRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			string p = Path.Combine(dir, "docs", "SIGNING_SETUP.md");
			File.AppendAllText(p, "changed");
			Assert.Contains(WKit.Check(dir), x => x.Error && x.Code == "F16" && x.Text.StartsWith("docs/SIGNING_SETUP.md", StringComparison.Ordinal));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void ALineThatIsNotAHashAndAPath_APathThatLeavesTheFolder_AndAListedTwice_AreRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			string p = Path.Combine(dir, "SHA256SUMS.txt");
			string good = File.ReadAllText(p);
			string first = good.Split('\n')[0];
			File.WriteAllText(p, good + "not a checksum line\n");
			Assert.Contains("F15", WKit.ErrorCodes(WKit.Check(dir)));
			File.WriteAllText(p, good + new string('a', 64) + "  ./../evil.dll\n");
			Assert.Contains(WKit.Check(dir), x => x.Error && x.Code == "F15" && x.Text.Contains("leaves the folder"));
			File.WriteAllText(p, good + first + "\n");
			Assert.Contains(WKit.Check(dir), x => x.Error && x.Code == "F15" && x.Text.Contains("twice"));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void ChecksumFilesWrittenOnWindows_CrLf_CapitalLetters_BinaryMarker_NoDotSlash_AreRead()
	{
		string dir = WKit.FullFolder();
		try
		{
			string p = Path.Combine(dir, "SHA256SUMS.txt");
			string text = File.ReadAllText(p);
			string windows = string.Join("\r\n", text.Split('\n').Where(l => l.Length > 0).Select(l => l.Substring(0, 64).ToUpperInvariant() + " *" + l.Substring(68)));
			File.WriteAllText(p, windows + "\r\n");
			Assert.Empty(WKit.ErrorCodes(WKit.Check(dir)));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void TheHashOfTheChecksumFileGivenFromOutside_IsComparedAndTheMismatchRefused()
	{
		string dir = WKit.FullFolder();
		try
		{
			string h = WKit.Sha256(Path.Combine(dir, "SHA256SUMS.txt"));
			var good = WKit.Check(dir, h.ToUpperInvariant());
			Assert.Empty(WKit.ErrorCodes(good));
			Assert.Contains("the published one", good.Single(x => x.Code == "F20").Text);
			var bad = WKit.Check(dir, new string('0', 64));
			Assert.Contains(bad, x => x.Error && x.Code == "F20" && x.Text.Contains(h));
			// both files and list changed together: only the outside value notices
			File.AppendAllText(Path.Combine(dir, "docs", "CITY.md"), "forged");
			WKit.WriteSums(dir);
			Assert.Empty(WKit.ErrorCodes(WKit.Check(dir)));
			Assert.Contains("F20", WKit.ErrorCodes(WKit.Check(dir, h)));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void TheCommandCheckFolder_SaysSoAndStopsWithExitCode2_ForEachMutation()
	{
		string good = WKit.FullFolder();
		string work = CliHarness.NewFolder("w-cli");
		try
		{
			var ok = CliHarness.Run(work, "package", "check-folder", good);
			Assert.True(ok.Code == 0, ok.Out + ok.Err);
			Assert.Contains("every file matches SHA256SUMS.txt", ok.Out);
			var anchored = CliHarness.Run(work, "package", "check-folder", good, "--sums-sha256", WKit.Sha256(Path.Combine(good, "SHA256SUMS.txt")));
			Assert.True(anchored.Code == 0, anchored.Out + anchored.Err);
			Assert.Equal(2, CliHarness.Run(work, "package", "check-folder", good, "--sums-sha256", new string('1', 64)).Code);
			foreach (string mutation in new[] { "sums-first-char", "sums-deleted", "licence-deleted", "plugin-library-deleted", "extra-file" })
			{
				string dir = WKit.FullFolder();
				try
				{
					string sums = Path.Combine(dir, "SHA256SUMS.txt");
					switch (mutation)
					{
						case "sums-first-char": { char[] t = File.ReadAllText(sums).ToCharArray(); t[0] = t[0] == '0' ? '1' : '0'; File.WriteAllText(sums, new string(t)); break; }
						case "sums-deleted": File.Delete(sums); break;
						case "licence-deleted": File.Delete(Path.Combine(dir, "LICENSE")); break;
						case "plugin-library-deleted": File.Delete(Path.Combine(dir, "net7.0", "Terra.Sun.dll")); break;
						case "extra-file": File.WriteAllText(Path.Combine(dir, "extra.txt"), "x"); break;
					}
					var r = CliHarness.Run(work, "package", "check-folder", dir);
					Assert.True(r.Code == 2, mutation + ": " + r.Out + r.Err);
					Assert.Contains("NOT ready to ship", r.Out);
					Assert.Matches(new Regex("ERROR F1[5-8]"), r.Out);
				}
				finally { WKit.Delete(dir); }
			}
		}
		finally { WKit.Delete(good); WKit.Delete(work); }
	}

	[Fact]
	public void TheRequiredPluginAndCliLibraries_AreExactlyTheProjectsOfTheSolution()
	{
		var plugin = WKit.TerraClosure("src/Terra.Plugin/Terra.Plugin.csproj");
		var pluginLibs = plugin.Where(n => n.StartsWith("Terra.", StringComparison.Ordinal)).Select(n => n.Substring(6)).OrderBy(x => x, StringComparer.Ordinal).ToList();
		Assert.Equal(PackageContents.PluginLibraries.OrderBy(x => x, StringComparer.Ordinal).ToList(), pluginLibs);
		var cli = WKit.TerraClosure("src/Terra.Cli/Terra.Cli.csproj").Where(n => n.StartsWith("Terra.", StringComparison.Ordinal)).Select(n => n.Substring(6)).OrderBy(x => x, StringComparer.Ordinal).ToList();
		Assert.Equal(PackageContents.CliLibraries.OrderBy(x => x, StringComparer.Ordinal).ToList(), cli);
		// the Grasshopper components load nothing the plug-in layouts do not carry
		var gh = WKit.TerraClosure("src/Terra.Gh/Terra.Gh.csproj").Where(n => n.StartsWith("Terra.", StringComparison.Ordinal)).Select(n => n.Substring(6)).ToList();
		Assert.Empty(gh.Except(PackageContents.PluginLibraries));
	}

	[Fact]
	public void TheRequiredDocuments_AreExactlyTheShipLinesOfThePackageDocsList()
	{
		var ship = SourceTree.Read("docs/PACKAGE_DOCS.txt").Replace("\r", "").Split('\n').Where(l => l.StartsWith("ship:", StringComparison.Ordinal))
			.Select(l => l.Substring(5).Trim()).Where(f => !f.StartsWith("START_HERE", StringComparison.Ordinal)).Select(f => f.Substring(f.LastIndexOf('/') + 1)).OrderBy(x => x, StringComparer.Ordinal).ToList();
		Assert.Equal(ship, PackageContents.Docs.OrderBy(x => x, StringComparer.Ordinal).ToList());
	}

	[Fact]
	public void ThePluginLayoutsAndTheNet48SupportLibraries_MatchWhatPackageShCopies()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		Assert.Contains("for tfm in net7.0 net48; do", sh);
		Assert.Contains("cp \"$OUT\"/net7.0/* \"$OUT\"/net8.0/", sh);
		string line = Regex.Match(sh, @"for f in (Microsoft\.Bcl\.AsyncInterfaces[^;]*); do").Groups[1].Value;
		Assert.Equal(PackageContents.Net48Support.OrderBy(x => x, StringComparer.Ordinal).ToList(), line.Split(' ').OrderBy(x => x, StringComparer.Ordinal).ToList());
		Assert.Contains("package check-folder", sh);
	}
}
