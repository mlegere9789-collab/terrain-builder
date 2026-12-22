using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Install;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-01, F-04, F-11, F-12, F-13, F-14: a person on Windows, macOS or Linux can start the command-line tool from the offline folder and the guides say how; no shipped file carries the path of
/// the machine that built it; the offline folder is checked before it leaves the machine; the licence, the notices and the Python sample agree with the package layout.
/// </summary>
public sealed class PackageLayoutTests
{
	private static string Repo(string rel) => File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar)), Encoding.UTF8);

	private static readonly string GoodGuide = "Start the tool with terra.exe or terra.cmd; it needs the .NET 8 Runtime.";

	/// <summary>A synthetic offline folder that is fine; the tests then break one thing at a time.</summary>
	private static string GoodFolder()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-offline-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(Path.Combine(dir, "cli"));
		Directory.CreateDirectory(Path.Combine(dir, "docs"));
		File.WriteAllBytes(Path.Combine(dir, "cli", "terra.dll"), new byte[] { (byte)'M', (byte)'Z', 1, 2, 3, 4 });
		File.WriteAllText(Path.Combine(dir, "cli", "terra.runtimeconfig.json"), "{}");
		File.WriteAllText(Path.Combine(dir, "cli", "terra.deps.json"), "{}");
		File.Copy(Path.Combine(RepoRoot.Path, "scripts", "launchers", "terra.cmd"), Path.Combine(dir, "terra.cmd"));
		File.Copy(Path.Combine(RepoRoot.Path, "scripts", "launchers", "terra"), Path.Combine(dir, "terra"));
		File.WriteAllBytes(Path.Combine(dir, "terra.exe"), new byte[] { (byte)'M', (byte)'Z', 9, 9, 9, 9 });
		File.WriteAllText(Path.Combine(dir, "START_HERE.md"), GoodGuide);
		File.WriteAllText(Path.Combine(dir, "START_HERE.fr.md"), GoodGuide);
		File.WriteAllText(Path.Combine(dir, "docs", "RHINO_VERIFICATION.md"), GoodGuide);
		return dir;
	}

	private static List<string> Codes(string dir, params string[] forbidden) => OfflineFolderChecker.Check(dir, forbidden).Where(f => f.Error).Select(f => f.Code).ToList();

	[Fact]
	public void AFolderWithALauncherForEveryOsAndNoBuildPathPasses()
	{
		string dir = GoodFolder();
		try
		{
			// F10 is a note about what the bundle of terra.exe holds (this placeholder is not a bundle): never a problem
			Assert.Empty(OfflineFolderChecker.Check(dir, OfflineFolderChecker.DefaultForbidden("/build/root")).Where(f => f.Error || f.Code != "F10"));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheRealLaunchersRunTheFrameworkDependentToolAndKeepTheirLineEnds()
	{
		string cmd = File.ReadAllText(Path.Combine(RepoRoot.Path, "scripts", "launchers", "terra.cmd"));
		Assert.Contains("dotnet \"%~dp0cli\\terra.dll\" %*", cmd);
		Assert.Contains("\r\n", cmd);
		Assert.Contains(".NET 8", cmd);
		string sh = File.ReadAllText(Path.Combine(RepoRoot.Path, "scripts", "launchers", "terra"));
		Assert.StartsWith("#!/bin/sh\n", sh);
		Assert.DoesNotContain("\r", sh);
		Assert.Contains("exec dotnet \"$here/cli/terra.dll\" \"$@\"", sh);
		Assert.Contains(".NET 8", sh);
		// the shipped launcher must work through a symbolic link on the PATH
		Assert.Contains("readlink", sh);
	}

	[Fact]
	public void AFolderWithoutALauncherForOneOsIsRefused()
	{
		foreach (string missing in new[] { "terra.cmd", "terra", "cli/terra.dll", "terra.exe" })
		{
			string dir = GoodFolder();
			try
			{
				File.Delete(Path.Combine(dir, missing.Replace('/', Path.DirectorySeparatorChar)));
				Assert.Contains("F01", Codes(dir));
			}
			finally { Directory.Delete(dir, true); }
		}
		string no = GoodFolder();
		try
		{
			File.Delete(Path.Combine(no, "terra.exe"));
			Assert.Empty(OfflineFolderChecker.Check(no, new string[0], requireExe: false).Where(f => f.Error));
		}
		finally { Directory.Delete(no, true); }
	}

	[Fact]
	public void ALinuxApphostOrAMacProgramInThePackageIsRefused()
	{
		string dir = GoodFolder();
		try
		{
			File.WriteAllBytes(Path.Combine(dir, "cli", "terra"), new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1, 1, 0 });
			Assert.Contains("F03", Codes(dir));
			File.Delete(Path.Combine(dir, "cli", "terra"));
			File.WriteAllBytes(Path.Combine(dir, "cli", "terra-mac"), new byte[] { 0xCF, 0xFA, 0xED, 0xFE, 7, 0, 0, 1 });
			Assert.Contains("F03", Codes(dir));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ABrokenLauncherIsRefused()
	{
		string dir = GoodFolder();
		try
		{
			File.WriteAllText(Path.Combine(dir, "terra.cmd"), "@echo off\nterra.exe %*\n");
			Assert.Contains("F02", Codes(dir));
			File.Copy(Path.Combine(RepoRoot.Path, "scripts", "launchers", "terra.cmd"), Path.Combine(dir, "terra.cmd"), true);
			File.WriteAllText(Path.Combine(dir, "terra"), "dotnet cli/terra.dll\r\n");
			Assert.Contains("F02", Codes(dir));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AGuideThatDoesNotNameTheEntryOrTheRuntimeIsRefused()
	{
		foreach (string guide in new[] { "START_HERE.md", "START_HERE.fr.md", "docs/RHINO_VERIFICATION.md" })
		{
			foreach (string text in new[] { "Run terra.exe or terra.cmd.", "Run terra.cmd; it needs .NET 8." })
			{
				string dir = GoodFolder();
				try
				{
					File.WriteAllText(Path.Combine(dir, guide.Replace('/', Path.DirectorySeparatorChar)), text);
					Assert.Contains("F04", Codes(dir));
				}
				finally { Directory.Delete(dir, true); }
			}
		}
	}

	[Fact]
	public void AFileThatCarriesTheBuildRootAHomeFolderOrATemporaryFolderIsRefusedInBothTextEncodings()
	{
		string root = "/work/builds/terrain-clone";
		foreach (string token in new[] { root, string.Join("/", "", "home", "user"), string.Join("/", "", "tmp", "") })
		{
			foreach (Encoding enc in new Encoding[] { new UTF8Encoding(false), Encoding.Unicode })
			{
				string dir = GoodFolder();
				try
				{
					byte[] body = enc.GetBytes("prefix " + token + "/obj/Release/net7.0/Terra.Core.pdb suffix");
					byte[] file = new byte[] { (byte)'M', (byte)'Z', 0, 0 }.Concat(body).ToArray();
					File.WriteAllBytes(Path.Combine(dir, "cli", "Terra.Core.dll"), file);
					Assert.Contains("F05", OfflineFolderChecker.Check(dir, OfflineFolderChecker.DefaultForbidden(root)).Where(f => f.Error).Select(f => f.Code));
					Assert.Equal(1, OfflineFolderChecker.Count(file, enc.GetBytes(token)));
				}
				finally { Directory.Delete(dir, true); }
			}
		}
	}

	[Fact]
	public void TheBytePatternSearchCountsEveryNonOverlappingOccurrence()
	{
		byte[] data = Encoding.ASCII.GetBytes("aaabaaab/tmp/x/tmp/");
		Assert.Equal(2, OfflineFolderChecker.Count(data, Encoding.ASCII.GetBytes("/tmp/")));
		Assert.Equal(0, OfflineFolderChecker.Count(data, Encoding.ASCII.GetBytes("zzz")));
		Assert.Equal(0, OfflineFolderChecker.Count(new byte[0], Encoding.ASCII.GetBytes("a")));
		Assert.Equal(2, OfflineFolderChecker.Count(Encoding.ASCII.GetBytes("aaaa"), Encoding.ASCII.GetBytes("aa")));
	}

	[Fact]
	public void ThePackageScriptShipsTheLaunchersNotTheLinuxApphostAndChecksTheFolderBeforeZipping()
	{
		string sh = Repo("scripts/package.sh");
		Assert.Contains("cp scripts/launchers/terra.cmd scripts/launchers/terra \"$OUT\"/", sh);
		Assert.Contains("-r win-x64 --self-contained -p:PublishSingleFile=true", sh);
		Assert.DoesNotContain("cp \"$CLI\"/terra \"$CLI\"/terra.dll", sh);
		Assert.Contains("package check-folder \"$OUT\" --build-root \"$BUILD_ROOT\"", sh);
		Assert.True(sh.IndexOf("package check-folder", StringComparison.Ordinal) < sh.IndexOf("echo \"== packcheck: the zip\"", StringComparison.Ordinal));
		foreach (string f in new[] { "terra.cmd", "cli/terra.dll", "LICENSE" })
		{
			Assert.Contains(f, sh);
		}
		// the entries of the zip all get one fixed time, in UTC (F-11)
		// (the zip is made by scripts/pkgtools.py with Python's zipfile: one fixed time on every entry, no local time involved)
		Assert.Contains("pytool zip dist \"$NAME\" \"dist/$NAME.zip\"", sh);
		string tools = Repo("scripts/pkgtools.py");
		Assert.Contains("FIXED_TIME = (2026, 1, 1, 0, 0, 0)", tools);
		Assert.Contains("zipfile.ZipInfo(name + \"/\" + rel, date_time=FIXED_TIME)", tools);
		string cmd = Repo("scripts/launchers/terra.cmd");
		Assert.DoesNotContain("terra.exe %*", cmd);
	}

	[Fact]
	public void TheGuidesNameHowToStartTheToolOnEveryOsAndTheRuntimeItNeeds()
	{
		foreach (string guide in OfflineFolderChecker.GuidesThatNameTheEntry)
		{
			string text = Repo(guide.StartsWith("START_HERE", StringComparison.Ordinal) ? "docs/" + guide : guide);
			foreach (string need in OfflineFolderChecker.GuideNeeds)
			{
				Assert.Contains(need, text);
			}
		}
		Assert.Contains("./terra", Repo("docs/START_HERE.md"));
		Assert.Contains("./terra", Repo("docs/START_HERE.fr.md"));
		string verification = Repo("docs/RHINO_VERIFICATION.md");
		string co4 = verification.Substring(verification.IndexOf("### CO-4.", StringComparison.Ordinal));
		co4 = co4.Substring(0, co4.IndexOf("### CO-5.", StringComparison.Ordinal));
		Assert.DoesNotContain("the `terra` tool is in the package folder", co4);
		Assert.Contains("terra.exe", co4);
		Assert.Contains("chmod +x terra", co4);
	}

	[Fact]
	public void TheFolderNameInTheGuidesIsTheOneThePackageScriptBuilds()
	{
		string props = Repo("Directory.Build.props");
		string version = Regex.Match(props, "<Version>([^<]+)</Version>").Groups[1].Value;
		string label = Regex.Match(props, "<TerraVersionSuffix>([^<]*)</TerraVersionSuffix>").Groups[1].Value;
		string real = "TerrainBuilder-" + version + label + "-offline";
		Assert.Contains("NAME=TerrainBuilder-${VERSION}${SUFFIX}-offline", Repo("scripts/package.sh"));
		foreach (string guide in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Repo(guide);
			Assert.Contains("TerrainBuilder-<version><label>-offline", text);
			Assert.Contains("-recovered", text);
		}
		Assert.Contains(real, Repo("docs/RHINO_VERIFICATION.md"));
		Assert.DoesNotContain("`TerrainBuilder-<version>-offline`", Repo("docs/START_HERE.md"));
	}

	[Fact]
	public void ThePythonSampleFindsTheLibrariesAndTheTutorialInThePackageLayout()
	{
		string script = Repo("docs/recovered_1.0.0/samples/python/build_example.py");
		Assert.Contains("\"net7.0\"", script);
		Assert.Contains("\"tutorial\", \"Synthetic_UTM35S_metres.tif\"", script);
		Assert.Contains("--where", script);
		Assert.Contains("--where", Repo("docs/recovered_1.0.0/samples/README.md"));
		Assert.Contains("--where \"$OUT\"", Repo("scripts/package.sh"));
		// run it for real on a folder laid out like the package, when Python is on this machine
		string python = new[] { "python3", "python" }.FirstOrDefault(p => RunPython(p, "-c", "print(1)").Code == 0);
		if (python == null)
		{
			return;
		}
		string dir = Path.Combine(Path.GetTempPath(), "terra-sample-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			Directory.CreateDirectory(Path.Combine(dir, "net7.0"));
			Directory.CreateDirectory(Path.Combine(dir, "tutorial"));
			File.WriteAllText(Path.Combine(dir, "net7.0", "Terra.Pipeline.dll"), "x");
			File.WriteAllText(Path.Combine(dir, "tutorial", "Synthetic_UTM35S_metres.tif"), "x");
			var ok = RunPython(python, "-I", Path.Combine(RepoRoot.Path, "docs", "recovered_1.0.0", "samples", "python", "build_example.py"), "--where", dir);
			Assert.Equal(0, ok.Code);
			Assert.Contains(Path.Combine(dir, "net7.0", "Terra.Pipeline.dll"), ok.Out);
			Assert.Contains(Path.Combine(dir, "tutorial", "Synthetic_UTM35S_metres.tif"), ok.Out);
			File.Delete(Path.Combine(dir, "tutorial", "Synthetic_UTM35S_metres.tif"));
			Assert.Equal(1, RunPython(python, "-I", Path.Combine(RepoRoot.Path, "docs", "recovered_1.0.0", "samples", "python", "build_example.py"), "--where", dir).Code);
		}
		finally { Directory.Delete(dir, true); }
	}

	private static (int Code, string Out) RunPython(string python, params string[] args)
	{
		try
		{
			ProcessStartInfo psi = new ProcessStartInfo(python) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
			foreach (string a in args)
			{
				psi.ArgumentList.Add(a);
			}
			using Process p = Process.Start(psi);
			string o = p.StandardOutput.ReadToEnd();
			p.WaitForExit(20000);
			return (p.ExitCode, o);
		}
		catch (System.ComponentModel.Win32Exception)
		{
			return (-1, "");
		}
	}

	// ---- F-04 / F-13: nothing of the build machine inside what is shipped --------------------------------------------------------------------------------

	[Fact]
	public void TheBuildIsDeterministicAndMapsTheRepositoryRoot()
	{
		string props = Repo("Directory.Build.props");
		Assert.Contains("<Deterministic>true</Deterministic>", props);
		Assert.Contains("<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>", props);
		Assert.Contains("<PathMap>$(MSBuildThisFileDirectory)=/_/</PathMap>", props);
		string script = Repo("scripts/repro-check.sh");
		Assert.Contains("clone-a", script);
		Assert.Contains("clone-b", script);
		Assert.Contains("sha256sum", script);
		Assert.Contains("Terra.Core", script);
	}

	[Fact]
	public void NoBuiltTerraAssemblyOrSymbolFileNamesTheDirectoryItWasBuiltIn()
	{
		string root = RepoRoot.Path.Replace('\\', '/').TrimEnd('/');
		string[] forbidden = { root, string.Join("/", "", "home", "user") };
		int scanned = 0;
		foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "Terra.*").Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
		{
			if (Path.GetFileName(file).StartsWith("Terra.Tests", StringComparison.Ordinal))
			{
				continue;
			}
			byte[] data = File.ReadAllBytes(file);
			scanned++;
			foreach (string token in forbidden)
			{
				Assert.True(OfflineFolderChecker.Count(data, Encoding.UTF8.GetBytes(token)) == 0 && OfflineFolderChecker.Count(data, Encoding.Unicode.GetBytes(token)) == 0, Path.GetFileName(file) + " contains " + token);
			}
		}
		Assert.True(scanned >= 15, "assemblies scanned: " + scanned);
	}

	[Fact]
	public void NoShippedDocumentOrSourceNamesAFolderOfTheDevelopmentMachine()
	{
		string[] forbidden = { string.Join("/", "", "tmp", "agents"), string.Join("/", "", "home", "user") };
		foreach (string folder in new[] { "docs", "src", "scripts" })
		{
			foreach (string file in Directory.GetFiles(Path.Combine(RepoRoot.Path, folder), "*", SearchOption.AllDirectories))
			{
				string rel = file.Substring(RepoRoot.Path.Length + 1).Replace('\\', '/');
				if (rel.Contains("/obj/") || rel.Contains("/bin/") || !(rel.EndsWith(".md") || rel.EndsWith(".cs") || rel.EndsWith(".json") || rel.EndsWith(".txt") || rel.EndsWith(".html") || rel.EndsWith(".sh")))
				{
					continue;
				}
				string text = File.ReadAllText(file);
				foreach (string token in forbidden)
				{
					Assert.False(text.Contains(token, StringComparison.Ordinal), rel + " names " + token);
				}
			}
		}
	}

	[Fact]
	public void TheEstimatorFitToolTakesItsTilesFromTheFolderYouNameNotFromADefaultFolderOfAProvider()
	{
		string src = Repo("src/Terra.Cli/TinCli.cs");
		Assert.DoesNotContain("LHD_FXX", src);
		string dir = CliHarness.NewFolder("fit");
		try
		{
			// the folder is required: without one the tool prints its usage and exits 2 instead of reading a folder that only exists on one machine
			var run = CliHarness.Run(dir, "fit-estimator");
			Assert.Equal(2, run.Code);
			Assert.Contains("fit-estimator", run.Err);
		}
		finally { Directory.Delete(dir, true); }
	}

	// ---- F-12: licence and notices --------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheLicenceFileSaysThatTheOwnerHasNotChosenOneAndIsShippedAndTheNoticesPointAtIt()
	{
		string licence = Repo("LICENSE");
		Assert.Contains("All rights reserved. Licence to be chosen by the owner.", licence);
		Assert.Contains("THIRD-PARTY-NOTICES.md", licence);
		Assert.DoesNotContain("MIT License", licence);
		Assert.DoesNotContain("Apache License", licence);
		string notices = Repo("docs/THIRD-PARTY-NOTICES.md");
		Assert.Contains("`LICENSE`: all rights reserved", notices);
		Assert.DoesNotContain("the plug-in's own licence |", notices);
		Assert.Contains("cp LICENSE \"$OUT\"/", Repo("scripts/package.sh"));
	}

	[Fact]
	public void EveryRepositoryPathTheNoticesNameExistsOrIsSaidToBeAbsent()
	{
		string notices = Repo("docs/THIRD-PARTY-NOTICES.md");
		var missing = new List<string>();
		foreach (Match m in Regex.Matches(notices, @"\b(?:src|tools|docs|tests|scripts)/[A-Za-z0-9_./-]*[A-Za-z0-9_](?![*A-Za-z0-9_])"))
		{
			string p = m.Value;
			if (!File.Exists(Path.Combine(RepoRoot.Path, p)) && !Directory.Exists(Path.Combine(RepoRoot.Path, p)))
			{
				missing.Add(p);
			}
		}
		Assert.True(missing.Count == 0, "paths in THIRD-PARTY-NOTICES.md that do not exist: " + string.Join(", ", missing));
	}

	[Fact]
	public void TheNetFrameworkLibraryVersionsInTheNoticesAreTheOnesTheBuildResolves()
	{
		string assets = Path.Combine(RepoRoot.Path, "src", "Terra.Plugin", "obj", "project.assets.json");
		if (!File.Exists(assets))
		{
			return; // not restored yet on this machine
		}
		string json = File.ReadAllText(assets);
		string notices = Repo("docs/THIRD-PARTY-NOTICES.md");
		var versions = new Dictionary<string, string>();
		foreach (string lib in new[] { "System.Memory", "System.Buffers", "System.Numerics.Vectors", "System.Runtime.CompilerServices.Unsafe", "System.Threading.Tasks.Extensions", "System.ValueTuple", "System.Text.Json", "System.Text.Encodings.Web", "Microsoft.Bcl.AsyncInterfaces", "Microsoft.Bcl.HashCode" })
		{
			Match m = Regex.Match(json, "\"" + Regex.Escape(lib) + "/([0-9.]+)\"");
			if (m.Success)
			{
				versions[lib] = m.Groups[1].Value;
			}
		}
		Assert.True(versions.Count >= 9, "libraries found: " + versions.Count);
		Assert.Contains($"| {versions["System.Memory"]} / {versions["System.Buffers"]} / {versions["System.Numerics.Vectors"]} / {versions["System.Runtime.CompilerServices.Unsafe"]} / {versions["System.Threading.Tasks.Extensions"]} / {versions["System.ValueTuple"]} |", notices);
		Assert.Contains($"| {versions["System.Text.Json"]} / {versions["System.Text.Encodings.Web"]} / {versions["Microsoft.Bcl.AsyncInterfaces"]} |", notices);
		Assert.Contains($"| Microsoft.Bcl.HashCode (Microsoft) | {versions["Microsoft.Bcl.HashCode"]} |", notices);
	}
}
