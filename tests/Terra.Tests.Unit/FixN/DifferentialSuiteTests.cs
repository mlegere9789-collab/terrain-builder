using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixN;

/// <summary>
/// M0.e: the differential suite (tests/Terra.Tests.Differential: the recovered 1.0.0 binaries and the rebuilt tree run side by side) is part of Terrain.sln, writes nothing into the repository,
/// and is skipped with a plain message when the original binaries are not there, so that `dotnet test Terrain.sln` works for a developer who has no recovered_binaries_1.0.0 folder.
/// </summary>
public sealed class DifferentialSuiteTests
{
	private readonly ITestOutputHelper _o;

	public DifferentialSuiteTests(ITestOutputHelper o)
	{
		_o = o;
	}

	[Fact]
	public void TheDifferentialSuiteIsPartOfTheSolution()
	{
		string sln = SourceTree.Read("Terrain.sln");
		Assert.Contains("\"Terra.Tests.Differential\", \"tests\\Terra.Tests.Differential\\Terra.Tests.Differential.csproj\"", sln);
		string md = SourceTree.Read("tests/Terra.Tests.Differential/IntentionalDiffs.md");
		Assert.DoesNotContain("is not part of `Terrain.sln`", md);
		foreach (string needle in new[] { "part of `Terrain.sln`", "TERRA_SKIP_DIFFERENTIAL", "TERRA_DIFF_OUT", "TERRA_STRICT=1", "TERRA_WRITE_ALLOWLIST=1", "writes nothing into the repository" })
		{
			Assert.Contains(needle, md);
		}
	}

	/// <summary>Nothing of the suite writes below the repository (tests/out is gone): every output goes through Repo.OutDir, a temporary folder, and every test method is a Diff* attribute that skips when the binaries are missing.</summary>
	[Fact]
	public void TheDifferentialSuiteWritesNothingIntoTheRepositoryAndEveryTestCanSkip()
	{
		string dir = SourceTree.Path_("tests/Terra.Tests.Differential");
		foreach (string f in Directory.GetFiles(dir, "*.cs"))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotMatch("\"tests\",\\s*\"out\"", text);
			Assert.DoesNotContain("tests/out", text);
			foreach (Match m in Regex.Matches(text, @"Path\.Combine\(Repo\.Root,([^)]*)\)"))
			{
				// reads are allowed (the tutorial tile, the allow-list, the staging folder under bin/); a write below the repository root is not
				string arg = m.Groups[1].Value;
				Assert.True(arg.Contains("IntentionalDiffs.txt") || arg.Contains("\"bin\"") || arg.Contains("\"docs\"") || arg.Contains("\"recovered_binaries_1.0.0\"") || arg.Contains("\"src\"") || arg.Contains("\"tests\", \"Terra.Tests.Differential\""), f + ": " + m.Value);
			}
			foreach (Match m in Regex.Matches(text, @"\[(Fact|Theory)\b[^\]]*\]"))
			{
				Assert.Fail(Path.GetFileName(f) + " has a plain " + m.Value + ": use DiffFact or DiffTheory so that the test skips when the original binaries are missing");
			}
		}
		string sides = File.ReadAllText(Path.Combine(dir, "Sides.cs"));
		foreach (string needle in new[] { "WhyUnavailable", "Differential suite skipped: ", "TERRA_SKIP_DIFFERENTIAL", "TERRA_DIFF_OUT", "terra-differential-", "Config" })
		{
			Assert.Contains(needle, sides);
		}
		foreach (string f in new[] { "E2E.cs", "DiffFuzz.cs", "GeodesySweep.cs", "Repro.cs" })
		{
			Assert.Contains("Diff", File.ReadAllText(Path.Combine(dir, f)));
			Assert.Contains("Repo.OutDir", File.ReadAllText(Path.Combine(dir, f)));
		}
		// the normaliser removes what depends on the day and on the folder, so the allow-list holds anywhere
		string cli = File.ReadAllText(Path.Combine(dir, "Cli.cs"));
		foreach (string needle in new[] { "PlainDate", "JobHashJson", "JobHashHtml", "JobHashPdf", "OutFolder", "pos = end + \"endstream\".Length" })
		{
			Assert.Contains(needle, cli);
		}
	}

	/// <summary>Runs the built differential assembly with an original-binaries folder that does not exist: every test of it is skipped with the plain message and nothing fails.</summary>
	[Fact]
	public void WithoutTheOriginalBinariesTheSuiteSkipsWithAPlainMessageAndFailsNothing()
	{
		string cfg = AppContext.BaseDirectory.Replace('\\', '/').Contains("/Release/") ? "Release" : "Debug";
		string dll = Path.Combine(SourceTree.Root(), "tests", "Terra.Tests.Differential", "bin", cfg, "net8.0", "Terra.Tests.Differential.dll");
		if (!File.Exists(dll))
		{
			_o.WriteLine("skipped: the differential assembly is not built in " + cfg + " (" + dll + ")");
			return;
		}
		var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = SourceTree.Root() };
		foreach (string a in new[] { "test", dll, "--logger", "console;verbosity=normal" }) psi.ArgumentList.Add(a);
		psi.Environment["TERRA_ORIG_DIR"] = Path.Combine(Path.GetTempPath(), "terra-no-such-original-" + Guid.NewGuid().ToString("N"));
		psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
		psi.Environment["DOTNET_NOLOGO"] = "1";
		using (var p = Process.Start(psi))
		{
			var so = p.StandardOutput.ReadToEndAsync();
			var se = p.StandardError.ReadToEndAsync();
			Assert.True(p.WaitForExit(240_000), "the nested test run did not finish");
			string text = so.Result + se.Result;
			_o.WriteLine(text);
			Assert.Equal(0, p.ExitCode);
			Assert.Contains("Differential suite skipped: the original 1.0.0 binaries are not there", text);
			Assert.Contains("recovered_binaries_1.0.0", text);
			Assert.Contains("Test Run Successful", text);
			Assert.DoesNotContain("Test Run Failed", text);
			Assert.Matches(@"Skipped:\s+[3-9]", text);
		}
	}
}
