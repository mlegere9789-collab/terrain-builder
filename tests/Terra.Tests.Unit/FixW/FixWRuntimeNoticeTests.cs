using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Install;
using Terra.Tests.Fix;
using Terra.Tests.FixN;
using Xunit;

namespace Terra.Tests.FixW;

/// <summary>A fact that needs the NuGet runtime package of .NET 8 for win-x64 (the one terra.exe is published from); skipped with the reason when it is not in the NuGet cache.</summary>
public sealed class RuntimePackFactAttribute : FactAttribute
{
	public RuntimePackFactAttribute()
	{
		if (WRuntimePack.LibFolder() == null)
		{
			Skip = "skipped: the NuGet package microsoft.netcore.app.runtime.win-x64 is not in the NuGet cache (it is downloaded by `dotnet publish -r win-x64`, which scripts/package.sh runs)";
		}
	}
}

internal static class WRuntimePack
{
	public static string PackFolder()
	{
		string root = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
		if (string.IsNullOrEmpty(root))
		{
			root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
		}
		string dir = Path.Combine(root, "microsoft.netcore.app.runtime.win-x64");
		if (!Directory.Exists(dir))
		{
			return null;
		}
		return Directory.GetDirectories(dir).Where(d => Path.GetFileName(d).StartsWith("8.", StringComparison.Ordinal)).OrderBy(d => d, StringComparer.Ordinal).LastOrDefault();
	}

	public static string LibFolder()
	{
		string p = PackFolder();
		string lib = p == null ? null : Path.Combine(p, "runtimes", "win-x64", "lib", "net8.0");
		return lib != null && Directory.Exists(lib) ? lib : null;
	}
}

/// <summary>
/// The .NET runtime inside terra.exe brings its own third-party licences (zlib, Brotli, Unicode data ...). Its notice file and licence ship with the package, every component of that file has a row in
/// THIRD-PARTY-NOTICES.md, the SBOM points to the file, and every assembly inside terra.exe is either ours or one the runtime's notice covers.
/// </summary>
public sealed class FixWRuntimeNoticeTests
{
	private static string Reviewed => SourceTree.Path_("tools/runtime-notices/8.0.34/THIRD-PARTY-NOTICES.TXT");

	[Fact]
	public void EverySectionOfTheRuntimesNoticeFileHasARowInTheNotices_AndEveryRuntimeRowHasASection()
	{
		var headings = RuntimeNotices.Headings(File.ReadAllText(Reviewed)).Select(RuntimeNotices.RowName).Distinct(StringComparer.Ordinal).ToList();
		Assert.True(headings.Count >= 45, "the notice file of the runtime has " + headings.Count + " sections");
		var rows = SbomWriter.ParseNotices(WKit.NoticesMarkdown).Where(n => n.Use.IndexOf(RuntimeNotices.BundledMarker, StringComparison.Ordinal) >= 0).Select(n => n.Name).ToList();
		Assert.Equal(headings.OrderBy(x => x, StringComparer.Ordinal).ToList(), rows.OrderBy(x => x, StringComparer.Ordinal).ToList());
		foreach (string must in new[] { "Zlib", "Brotli", "Unicode data", "Mono", "xxHash", "musl", "mimalloc" })
		{
			Assert.Contains(must, rows);
		}
	}

	[Py3Fact]
	public void TheRowsAreExactlyWhatTheGeneratorWritesFromTheReviewedNoticeFile()
	{
		string tmp = Path.Combine(Path.GetTempPath(), "terra-w-notices-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".md");
		try
		{
			File.Copy(SourceTree.Path_("docs/THIRD-PARTY-NOTICES.md"), tmp);
			var r = RefPyEnv.Run("python3", new[] { "-I", SourceTree.Path_("scripts/gen_runtime_notice_rows.py"), Reviewed, tmp }, 60);
			Assert.True(r.code == 0, r.output);
			Assert.Equal(File.ReadAllText(SourceTree.Path_("docs/THIRD-PARTY-NOTICES.md")), File.ReadAllText(tmp));
		}
		finally { try { File.Delete(tmp); } catch (IOException) { } }
	}

	[Fact]
	public void TheRuntimeRowNamesTheNoticeFilesAndTheRuleForWhichAssembliesItCovers()
	{
		string row = WKit.NoticesMarkdown.Replace("\r", "").Split('\n').Single(l => l.StartsWith("| .NET 8 runtime and base class libraries", StringComparison.Ordinal));
		foreach (string must in new[] { RuntimeNotices.NoticesFile, RuntimeNotices.LicenseFile, "mscorlib", "netstandard", "WindowsBase", "System.*", "Microsoft.*" })
		{
			Assert.Contains(must, row);
		}
	}

	[Fact]
	public void TheNameRule_CoversTheFrameworkAssembliesAndNotOurOwnOrForeignOnes()
	{
		foreach (string yes in new[] { "System.Private.CoreLib.dll", "System.Text.Json.dll", "Microsoft.CSharp.dll", "mscorlib.dll", "netstandard.dll", "WindowsBase.dll", "System.dll" })
		{
			Assert.True(RuntimeNotices.IsRuntimeAssemblyName(yes), yes);
		}
		foreach (string no in new[] { "Terra.Core.dll", "terra.dll", "Newtonsoft.Json.dll", "Polyfill.dll", "Eto.dll", "RhinoCommon.dll" })
		{
			Assert.False(RuntimeNotices.IsRuntimeAssemblyName(no), no);
		}
	}

	[RuntimePackFact]
	public void EveryAssemblyOfTheRuntimePackThatTerraExeCanHold_IsCoveredByTheNoticeRule()
	{
		string lib = WRuntimePack.LibFolder();
		var names = Directory.GetFiles(lib, "*.dll").Select(Path.GetFileName).ToList();
		Assert.True(names.Count > 100, lib);
		Assert.Empty(names.Where(n => !RuntimeNotices.IsRuntimeAssemblyName(n)).ToList());
		// the runtime package's own notice file is a file of the version this repository reviewed, or its sections still have rows
		string notices = Path.Combine(WRuntimePack.PackFolder(), "THIRD-PARTY-NOTICES.TXT");
		var rows = SbomWriter.ParseNotices(WKit.NoticesMarkdown).Select(n => n.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
		Assert.Empty(RuntimeNotices.Headings(File.ReadAllText(notices)).Select(RuntimeNotices.RowName).Where(h => !rows.Contains(h)).ToList());
	}

	[Fact]
	public void ABundleHoldingAnAssemblyThatIsNeitherOursNorTheRuntimes_IsRefused()
	{
		BundleInfo b = new BundleInfo();
		foreach (string n in new[] { "System.Private.CoreLib.dll", "Terra.Core.dll", "terra.dll", "Microsoft.CSharp.dll", "Newtonsoft.Json.dll" })
		{
			b.AssemblyNames.Add(n);
		}
		var f = RuntimeNotices.CheckBundle(b, null);
		Assert.Equal("Newtonsoft.Json.dll", Assert.Single(f).Text.Split(' ')[4].TrimEnd(','));
		Assert.True(f[0].Error);
		Assert.Equal("F21", f[0].Code);
		// with the exact file list of the runtime package, a System.* name that the package does not have is refused too
		var exact = new HashSet<string>(StringComparer.Ordinal) { "System.Private.CoreLib.dll", "Microsoft.CSharp.dll" };
		b.AssemblyNames.Add("System.Brandnew.dll");
		var f2 = RuntimeNotices.CheckBundle(b, exact);
		Assert.Contains(f2, x => x.Text.Contains("System.Brandnew.dll"));
		Assert.DoesNotContain(f2, x => x.Text.Contains("Terra.Core.dll"));
	}

	[Fact]
	public void TheBundleManifestNamesItsAssemblies()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-w-bundle-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		try
		{
			byte[] sig =
			{
				0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
				0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae
			};
			string path = Path.Combine(dir, "prog.exe");
			using (FileStream fs = new FileStream(path, FileMode.Create))
			using (BinaryWriter w = new BinaryWriter(fs, Encoding.UTF8))
			{
				w.Write(new byte[] { (byte)'M', (byte)'Z' });
				w.Write(new byte[2000]);
				long offsetAt = fs.Position;
				w.Write(0L);
				w.Write(sig);
				w.Write(new byte[100]);
				long header = fs.Position;
				w.Write(6u); w.Write(0u); w.Write(3);
				w.Write((byte)3); w.Write(Encoding.ASCII.GetBytes("id="));
				w.Write(0L); w.Write(0L); w.Write(0L); w.Write(0L); w.Write(0UL);
				foreach (string n in new[] { "System.Private.CoreLib.dll", "Terra.Core.dll", "Foreign.Lib.dll" })
				{
					w.Write(100L); w.Write(1000L); w.Write(500L); w.Write((byte)1);
					w.Write((byte)n.Length); w.Write(Encoding.UTF8.GetBytes(n));
				}
				fs.Position = offsetAt;
				w.Write(header);
			}
			BundleInfo info = SingleFileBundle.Read(path);
			Assert.NotNull(info);
			Assert.Equal(new[] { "System.Private.CoreLib.dll", "Terra.Core.dll", "Foreign.Lib.dll" }, info.AssemblyNames.ToArray());
			Assert.Equal("Foreign.Lib.dll", Assert.Single(RuntimeNotices.CheckBundle(info, null)).Text.Split(' ')[4].TrimEnd(','));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void TheRuntimeNoticeAndLicenceAreRequiredWhenTerraExeIsInThePackage_AndNotOtherwise()
	{
		string dir = WKit.FullFolder();
		string noExe = WKit.FullFolder(withExe: false);
		try
		{
			File.Delete(Path.Combine(dir, RuntimeNotices.NoticesFile));
			File.Delete(Path.Combine(dir, RuntimeNotices.LicenseFile));
			var f = WKit.Check(dir);
			Assert.Contains(f, x => x.Error && x.Code == "F18" && x.Text.StartsWith(RuntimeNotices.NoticesFile, StringComparison.Ordinal));
			Assert.Contains(f, x => x.Error && x.Code == "F18" && x.Text.StartsWith(RuntimeNotices.LicenseFile, StringComparison.Ordinal));
			Assert.False(File.Exists(Path.Combine(noExe, RuntimeNotices.NoticesFile)));
			var g = OfflineFolderChecker.Check(noExe, OfflineFolderChecker.DefaultForbidden(""), false, true, new FolderCheckOptions { RequireChecksums = true });
			Assert.Empty(g.Where(x => x.Error));
		}
		finally { WKit.Delete(dir); WKit.Delete(noExe); }
	}

	[Fact]
	public void ASectionOfTheRuntimesNoticeThatTheNoticesDoNotName_StopsThePackage()
	{
		string dir = WKit.FullFolder();
		try
		{
			string p = Path.Combine(dir, RuntimeNotices.NoticesFile);
			File.AppendAllText(p, "\nLicense notice for Zorblax compression\n--------------------------------------\nSome licence text.\n");
			File.WriteAllText(Path.Combine(dir, "sbom.cdx.json"), SbomWriter.BuildFromFolder(dir, "1.0.1", WKit.NoticesMarkdown, "8.0.34"));
			WKit.WriteSums(dir);
			var f = WKit.Check(dir);
			Assert.Contains(f, x => x.Error && x.Code == "F22" && x.Text.Contains("Zorblax compression"));
			Assert.Equal(new[] { "F22" }, WKit.ErrorCodes(f));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void TheSbomRecordsTheRuntimeNoticeAndItsHash_AndANoticeThatWasChangedIsFound()
	{
		string dir = WKit.FullFolder();
		try
		{
			string sbom = File.ReadAllText(Path.Combine(dir, "sbom.cdx.json"));
			string hash = WKit.Sha256(Path.Combine(dir, RuntimeNotices.NoticesFile));
			Assert.Contains(RuntimeNotices.NoticesFile + " (SHA-256 " + hash + ")", sbom);
			using (var doc = System.Text.Json.JsonDocument.Parse(sbom))
			{
				var comps = doc.RootElement.GetProperty("components").EnumerateArray().ToList();
				var zlib = comps.Single(c => c.GetProperty("name").GetString() == "Zlib");
				Assert.Equal("library", zlib.GetProperty("type").GetString());
				Assert.Equal("8.0.34", zlib.GetProperty("version").GetString());
				Assert.Contains("bundled inside terra.exe", zlib.GetProperty("properties")[0].GetProperty("value").GetString());
			}
			File.AppendAllText(Path.Combine(dir, RuntimeNotices.NoticesFile), "tampered");
			WKit.WriteSums(dir);
			var f = WKit.Check(dir);
			Assert.Contains(f, x => x.Error && x.Code == "F13" && x.Text.Contains(RuntimeNotices.NoticesFile));
		}
		finally { WKit.Delete(dir); }
	}

	[Fact]
	public void PackageSh_TakesTheTextsFromTheRuntimePackageThatThePublishUsed_AndPassesItsVersionToTheSbom()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		Assert.Contains("pytool runtime-notices src/Terra.Cli/obj/project.assets.json tools/runtime-notices \"$OUT\"", sh);
		Assert.Contains("--runtime-version \"$RUNTIME_VERSION\"", sh);
		Assert.Contains("--runtime-pack \"$RUNTIME_PACK_LIB\"", sh);
		Assert.True(sh.IndexOf("runtime-notices", StringComparison.Ordinal) < sh.IndexOf("package sbom", StringComparison.Ordinal));
		string py = SourceTree.Read("scripts/pkgtools.py");
		Assert.Contains("microsoft.netcore.app.runtime.win-x64", py);
		Assert.Contains("downloadDependencies", py);
	}

	[RuntimePackFact]
	public void TheReviewedCopyIsTheFileOfTheRuntimePackageOfThatVersionWhenThePackageIsInTheCache()
	{
		string pack = WRuntimePack.PackFolder();
		if (pack == null || Path.GetFileName(pack) != "8.0.34")
		{
			return;
		}
		Assert.Equal(WKit.Sha256(Path.Combine(pack, "THIRD-PARTY-NOTICES.TXT")), WKit.Sha256(Reviewed));
		Assert.Equal(WKit.Sha256(Path.Combine(pack, "LICENSE.TXT")), WKit.Sha256(SourceTree.Path_("tools/runtime-notices/8.0.34/LICENSE.TXT")));
	}
}

/// <summary>A fact that needs a Python 3 on the PATH (the scripts of the package use only its standard library).</summary>
public sealed class Py3FactAttribute : FactAttribute
{
	public Py3FactAttribute()
	{
		if (RefPyEnv.Run("python3", new[] { "-I", "-c", "import sys; sys.exit(0 if sys.version_info >= (3, 8) else 1)" }, 30).code != 0)
		{
			Skip = "skipped: python3 (3.8 or newer) is needed";
		}
	}
}
