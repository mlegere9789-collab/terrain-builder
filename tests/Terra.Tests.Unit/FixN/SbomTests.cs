using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Install;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixN;

/// <summary>Plan 10.8: "Dependencies scanned; licenses cleared; SBOM attached." The CycloneDX 1.5 software bill of materials made by the package builder, its checks, and its place in the package.</summary>
public sealed class SbomTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-sbom-" + Guid.NewGuid().ToString("N"));

	public SbomTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
	}

	private static string Notices => SourceTree.Read("docs/THIRD-PARTY-NOTICES.md");

	private static byte[] Pe(int n, int seed)
	{
		byte[] b = new byte[n];
		new Random(seed).NextBytes(b);
		b[0] = (byte)'M';
		b[1] = (byte)'Z';
		return b;
	}

	/// <summary>The files of a small package folder: ours, the net48 support libraries (third-party), the same plug-in under two runtimes, the command-line tool and its self-contained program.</summary>
	private static List<KeyValuePair<string, byte[]>> Files()
	{
		var f = new List<KeyValuePair<string, byte[]>>();
		void Add(string p, int seed) => f.Add(new KeyValuePair<string, byte[]>(p, Pe(1000 + seed, seed)));
		Add("net48/TerrainBuilder.rhp", 1);
		Add("net48/TerrainBuilder.Gh.gha", 2);
		Add("net48/Terra.Core.dll", 3);
		Add("net48/System.Memory.dll", 4);
		Add("net48/System.Text.Json.dll", 5);
		Add("net48/Microsoft.Bcl.HashCode.dll", 6);
		Add("net7.0/TerrainBuilder.rhp", 7);
		Add("net7.0/Terra.Core.dll", 8);
		f.Add(new KeyValuePair<string, byte[]>("net8.0/TerrainBuilder.rhp", f.First(x => x.Key == "net7.0/TerrainBuilder.rhp").Value));
		f.Add(new KeyValuePair<string, byte[]>("net8.0/Terra.Core.dll", f.First(x => x.Key == "net7.0/Terra.Core.dll").Value));
		Add("cli/terra.dll", 9);
		Add("cli/Terra.Audit.dll", 10);
		Add("terra.exe", 11);
		f.Add(new KeyValuePair<string, byte[]>("README.md", Encoding.UTF8.GetBytes("not a program file")));
		return f;
	}

	private static JsonDocument Parse(string json) => JsonDocument.Parse(json);

	[Fact]
	public void EveryProgramFileHasNameVersionHashLicenceAndPurposeInACycloneDx15Document()
	{
		var files = Files();
		string json = SbomWriter.Build(files, "1.2.3", Notices);
		using JsonDocument doc = Parse(json);
		JsonElement root = doc.RootElement;
		Assert.Equal("CycloneDX", root.GetProperty("bomFormat").GetString());
		Assert.Equal("1.5", root.GetProperty("specVersion").GetString());
		Assert.StartsWith("urn:uuid:", root.GetProperty("serialNumber").GetString());
		Assert.Equal("Terrain Builder", root.GetProperty("metadata").GetProperty("component").GetProperty("name").GetString());
		var comps = root.GetProperty("components").EnumerateArray().ToList();
		foreach (var f in files.Where(x => SbomWriter.IsProgramFile(x.Key)))
		{
			string name = Path.GetFileName(f.Key);
			string sha = PackageBuilder.Sha256(f.Value);
			JsonElement c = comps.Single(x => x.GetProperty("name").GetString() == name && x.TryGetProperty("hashes", out JsonElement hs) && hs[0].GetProperty("content").GetString() == sha);
			Assert.Equal("SHA-256", c.GetProperty("hashes")[0].GetProperty("alg").GetString());
			Assert.False(string.IsNullOrWhiteSpace(c.GetProperty("version").GetString()), name + " has no version");
			Assert.False(string.IsNullOrWhiteSpace(c.GetProperty("description").GetString()), name + " has no purpose");
			JsonElement lic = c.GetProperty("licenses")[0].GetProperty("license");
			Assert.True(lic.TryGetProperty("id", out _) || lic.TryGetProperty("name", out _), name + " has no licence");
		}
		// ours carry the product version; the third-party libraries carry the version of the notices and its licence
		Assert.Equal("1.2.3", comps.First(x => x.GetProperty("name").GetString() == "Terra.Core.dll").GetProperty("version").GetString());
		JsonElement mem = comps.First(x => x.GetProperty("name").GetString() == "System.Memory.dll");
		Assert.Equal("4.5.5", mem.GetProperty("version").GetString());
		Assert.Equal("MIT", mem.GetProperty("licenses")[0].GetProperty("license").GetProperty("id").GetString());
		Assert.Equal("8.0.5", comps.First(x => x.GetProperty("name").GetString() == "System.Text.Json.dll").GetProperty("version").GetString());
		Assert.Equal("1.1.1", comps.First(x => x.GetProperty("name").GetString() == "Microsoft.Bcl.HashCode.dll").GetProperty("version").GetString());
		// the plug-in under net7.0 and net8.0 is one file: one component that names both places
		var rhp = comps.Where(x => x.GetProperty("name").GetString() == "TerrainBuilder.rhp").ToList();
		Assert.Equal(2, rhp.Count);
		Assert.Contains(rhp, x => x.GetProperty("properties").EnumerateArray().Count(p => p.GetProperty("name").GetString() == "terra:path") == 2);
		// libraries, algorithms and data of the notices that are not separate files are listed without a hash, saying where they are
		JsonElement lerc = comps.First(x => x.GetProperty("name").GetString().StartsWith("LERC2 decoder", StringComparison.Ordinal));
		Assert.False(lerc.TryGetProperty("hashes", out _));
		Assert.Equal("Apache-2.0", lerc.GetProperty("licenses")[0].GetProperty("license").GetProperty("id").GetString());
		Assert.Contains("no separate file", lerc.GetProperty("properties")[0].GetProperty("value").GetString());
		JsonElement runtime = comps.First(x => x.GetProperty("name").GetString().Contains(".NET 8 runtime", StringComparison.Ordinal));
		Assert.Equal("framework", runtime.GetProperty("type").GetString());
		Assert.Equal("8.0.34", runtime.GetProperty("version").GetString());
		Assert.Contains(comps, x => x.GetProperty("type").GetString() == "data");
		// the document does not carry a date: the same files give the same bytes
		Assert.Equal(json, SbomWriter.Build(Files(), "1.2.3", Notices));
		Assert.DoesNotContain("\"timestamp\"", json);
		Assert.NotEqual(json, SbomWriter.Build(Files(), "1.2.4", Notices));
	}

	[Fact]
	public void ASharedThirdPartyFileThatTheNoticesDoNotDescribeStopsTheBuild()
	{
		var files = Files();
		files.Add(new KeyValuePair<string, byte[]>("net48/Some.Unlisted.Library.dll", Pe(900, 99)));
		InvalidDataException ex = Assert.Throws<InvalidDataException>(() => SbomWriter.Build(files, "1.0.0", Notices));
		Assert.Contains("Some.Unlisted.Library.dll", ex.Message);
		Assert.Contains("THIRD-PARTY-NOTICES.md", ex.Message);
		var ours = Files();
		ours.Add(new KeyValuePair<string, byte[]>("net48/Terra.Brandnew.dll", Pe(900, 98)));
		Assert.Contains("no purpose", Assert.Throws<InvalidDataException>(() => SbomWriter.Build(ours, "1.0.0", Notices)).Message);
	}

	/// <summary>No project of the solution can ship without a recorded purpose, and the notices describe every third-party file the net48 build copies next to the plug-in (package.sh lists them).</summary>
	[Fact]
	public void EveryProjectOfTheSolutionAndEveryShippedSupportLibraryIsDescribed()
	{
		string root = SourceTree.Root();
		foreach (string dir in Directory.GetDirectories(Path.Combine(root, "src"), "Terra.*"))
		{
			string name = Path.GetFileName(dir);
			string proj = Path.Combine(dir, name + ".csproj");
			Assert.True(File.Exists(proj), proj);
			string asm = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(proj), "<AssemblyName>([^<]+)</AssemblyName>").Groups[1].Value;
			if (asm.Length == 0) asm = name;
			Assert.True(SbomWriter.Purposes.ContainsKey(asm) || SbomWriter.Purposes.ContainsKey(name), name + " (assembly " + asm + ") has no purpose in SbomWriter.Purposes");
		}
		string package = SourceTree.Read("scripts/package.sh");
		string line = package.Split('\n').First(l => l.Contains("for f in Microsoft.Bcl.AsyncInterfaces"));
		var notices = SbomWriter.ParseNotices(Notices);
		foreach (string lib in line.Replace("for f in ", "").Split(';')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			var r = SbomWriter.Resolve(lib + ".dll", notices);
			Assert.True(r != null, lib + " is copied next to the net48 plug-in and has no version and licence in THIRD-PARTY-NOTICES.md part A1");
			Assert.False(string.IsNullOrWhiteSpace(r.Value.license));
			Assert.False(string.IsNullOrWhiteSpace(r.Value.use));
		}
	}

	private static Dictionary<string, byte[]> PackageOf(List<KeyValuePair<string, byte[]>> files, string sbom)
	{
		var d = files.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
		if (sbom != null) d[SbomWriter.FileName] = Encoding.UTF8.GetBytes(sbom);
		return d;
	}

	[Fact]
	public void TheCheckerAcceptsAGoodSbomAndNamesEachFault()
	{
		var files = Files();
		string good = SbomWriter.Build(files, "1.0.1", Notices);
		Assert.Empty(SbomChecker.Check(PackageOf(files, good), "P15", "P16", true));
		// missing: an error when the SBOM is required (terra package check), nothing said otherwise (a developer's quick package)
		Assert.Contains(SbomChecker.Check(PackageOf(files, null), "P15", "P16", false, true), f => f.Error && f.Code == "P15");
		Assert.Empty(SbomChecker.Check(PackageOf(files, null), "P15", "P16", false, false));
		// a program file changed after the SBOM was made
		var changed = PackageOf(files, good);
		changed["net48/Terra.Core.dll"] = Pe(1003, 77);
		Assert.Contains(SbomChecker.Check(changed, "P15", "P16", false), f => f.Error && f.Code == "P16" && f.Text.Contains("net48/Terra.Core.dll"));
		// a program file that the SBOM does not list
		var extra = PackageOf(files, good);
		extra["net48/Another.dll"] = Pe(1100, 55);
		Assert.Contains(SbomChecker.Check(extra, "P15", "P16", false), f => f.Error && f.Text.Contains("net48/Another.dll"));
		// a component whose file is gone: only the offline folder (both ways) cares; the .yak holds fewer files than the folder
		var gone = PackageOf(files, good);
		gone.Remove("terra.exe");
		Assert.Empty(SbomChecker.Check(gone, "P15", "P16", false));
		Assert.Contains(SbomChecker.Check(gone, "F12", "F13", true), f => f.Error && f.Code == "F13" && f.Text.Contains("terra.exe"));
		// not CycloneDX 1.5, not JSON, no components, a component without a licence or a purpose
		Assert.Contains(SbomChecker.Check(PackageOf(files, good.Replace("\"specVersion\": \"1.5\"", "\"specVersion\": \"1.4\"")), "P15", "P16", false), f => f.Error && f.Text.Contains("not a CycloneDX 1.5"));
		Assert.Contains(SbomChecker.Check(PackageOf(files, "this is not json"), "P15", "P16", false), f => f.Error && f.Code == "P16");
		Assert.Contains(SbomChecker.Check(PackageOf(files, "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.5\",\"components\":[]}"), "P15", "P16", false), f => f.Error && f.Text.Contains("lists no component"));
		string noLic = good.Replace("\"licenses\": [{\"license\": {\"id\": \"MIT\"}}]", "\"licenses\": []");
		Assert.NotEqual(good, noLic);
		Assert.Contains(SbomChecker.Check(PackageOf(files, noLic), "P15", "P16", false), f => f.Error && f.Text.Contains("has no licence"));
		string noPurpose = good.Replace("\"description\": \"Value types", "\"description\": \"\", \"x\": \"Value types");
		Assert.Contains(SbomChecker.Check(PackageOf(files, noPurpose), "P15", "P16", false), f => f.Error && f.Text.Contains("no name, version or purpose"));
	}

	private string MakeBuild(bool withSbom, out PackageSpec spec)
	{
		string build = Path.Combine(_dir, "build");
		foreach (string rt in new[] { "net48", "net7.0" })
		{
			Directory.CreateDirectory(Path.Combine(build, rt));
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), Pe(3000, rt.Length));
			File.WriteAllBytes(Path.Combine(build, rt, "Terra.Core.dll"), Pe(2000, rt.Length + 2));
		}
		File.WriteAllBytes(Path.Combine(build, "net48", "System.Memory.dll"), Pe(900, 5));
		File.WriteAllText(Path.Combine(_dir, "LICENSE"), "licence");
		spec = new PackageSpec { Manifest = TerrainManifest.For("1.0.1"), BuildDir = build };
		spec.Manifest.Icon = "";
		spec.Extras["LICENSE"] = Path.Combine(_dir, "LICENSE");
		if (withSbom)
		{
			string sbom = Path.Combine(_dir, SbomWriter.FileName);
			File.WriteAllText(sbom, SbomWriter.BuildFromFolder(build, "1.0.1", Notices), new UTF8Encoding(false));
			spec.Extras[SbomWriter.FileName] = sbom;
		}
		return build;
	}

	/// <summary>The SBOM travels inside the .yak and the .rhi, is listed in their SHA256SUMS, and `terra package check` verifies it against the files of the package.</summary>
	[Fact]
	public void ThePackageCarriesTheSbomListedInItsChecksumsAndTheCheckVerifiesIt()
	{
		MakeBuild(true, out PackageSpec spec);
		string yak = Path.Combine(_dir, PackageBuilder.YakFileName(spec));
		PackageBuilder.Write(spec, yak);
		using (ZipArchive z = ZipFile.OpenRead(yak))
		{
			Assert.NotNull(z.GetEntry("sbom.cdx.json"));
			string sums;
			using (var r = new StreamReader(z.GetEntry("SHA256SUMS").Open())) sums = r.ReadToEnd();
			Assert.Contains("  sbom.cdx.json", sums);
		}
		PackageReport ok = PackageChecker.Check(yak, false, null, false, true);
		Assert.DoesNotContain(ok.Findings, f => f.Code == "P15" || f.Code == "P16");
		Assert.True(ok.Ok, string.Join("\n", ok.Findings));
		// without an SBOM the strict check refuses, the lenient one only notes it
		MakeBuild(false, out PackageSpec bare);
		string bareYak = Path.Combine(_dir, "bare", PackageBuilder.YakFileName(bare));
		Directory.CreateDirectory(Path.GetDirectoryName(bareYak));
		PackageBuilder.Write(bare, bareYak);
		Assert.Contains(PackageChecker.Check(bareYak, false, null, false, true).Findings, f => f.Error && f.Code == "P15");
		Assert.DoesNotContain(PackageChecker.Check(bareYak, false, null, false, false).Findings, f => f.Error && f.Code == "P15");
		// a file replaced after the SBOM was written
		string tampered = Path.Combine(_dir, "tampered", PackageBuilder.YakFileName(spec));
		Directory.CreateDirectory(Path.GetDirectoryName(tampered));
		File.Copy(yak, tampered);
		using (ZipArchive z = ZipFile.Open(tampered, ZipArchiveMode.Update))
		{
			ZipArchiveEntry e = z.GetEntry("net48/Terra.Core.dll");
			e.Delete();
			using (Stream s = z.CreateEntry("net48/Terra.Core.dll").Open()) s.Write(Pe(2100, 9), 0, 2100);
		}
		var rep = PackageChecker.Check(tampered, false, null, false, true);
		Assert.Contains(rep.Findings, f => f.Error && f.Code == "P16" && f.Text.Contains("net48/Terra.Core.dll"));
	}

	/// <summary>The offline folder: the SBOM is checked both ways and must be listed in SHA256SUMS.txt.</summary>
	[Fact]
	public void TheOfflineFolderCheckRequiresTheSbomAndItsPlaceInTheChecksums()
	{
		string folder = Path.Combine(_dir, "offline");
		Directory.CreateDirectory(Path.Combine(folder, "cli"));
		File.WriteAllBytes(Path.Combine(folder, "cli", "terra.dll"), Pe(800, 1));
		File.WriteAllBytes(Path.Combine(folder, "terra.exe"), Pe(900, 2));
		string json = SbomWriter.BuildFromFolder(folder, "1.0.1", Notices);
		File.WriteAllText(Path.Combine(folder, SbomWriter.FileName), json, new UTF8Encoding(false));
		var codes = OfflineFolderChecker.Check(folder, new string[0], false, true).Select(f => f.Code).ToList();
		Assert.DoesNotContain("F12", codes);
		Assert.DoesNotContain("F13", codes);
		// not listed in the checksums
		File.WriteAllText(Path.Combine(folder, "SHA256SUMS.txt"), "0000000000000000000000000000000000000000000000000000000000000000  ./terra.exe\n");
		Assert.Contains(OfflineFolderChecker.Check(folder, new string[0], false, true), f => f.Error && f.Code == "F14");
		File.WriteAllText(Path.Combine(folder, "SHA256SUMS.txt"), "0000000000000000000000000000000000000000000000000000000000000000  ./sbom.cdx.json\n");
		Assert.DoesNotContain(OfflineFolderChecker.Check(folder, new string[0], false, true), f => f.Code == "F14");
		// a program changed after the SBOM, and an SBOM that is required but absent
		File.WriteAllBytes(Path.Combine(folder, "terra.exe"), Pe(901, 3));
		Assert.Contains(OfflineFolderChecker.Check(folder, new string[0], false, true), f => f.Error && f.Code == "F13");
		File.Delete(Path.Combine(folder, SbomWriter.FileName));
		Assert.Contains(OfflineFolderChecker.Check(folder, new string[0], false, true), f => f.Error && f.Code == "F12");
		Assert.DoesNotContain(OfflineFolderChecker.Check(folder, new string[0], false, false), f => f.Error && f.Code == "F12");
	}

	/// <summary>package.sh makes the SBOM after signing and before the checksums, ships it in the .yak and the .rhi, and checks that it is in the folder.</summary>
	[Fact]
	public void PackageShMakesTheSbomAfterSigningAndBeforeTheChecksums()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		int sign = sh.IndexOf("scripts/sign_binaries.sh \"$OUT\"", StringComparison.Ordinal);
		int sbom = sh.IndexOf("package sbom --folder", StringComparison.Ordinal);
		int sums = sh.IndexOf("pytool sums \"$OUT\"", StringComparison.Ordinal);
		int build = sh.IndexOf("package build --build-dir", StringComparison.Ordinal);
		Assert.True(sign > 0 && sbom > sign && sums > sbom && build > sums, "order: sign " + sign + ", sbom " + sbom + ", sums " + sums + ", build " + build);
		Assert.Contains("--sbom \"$OUT\"/sbom.cdx.json", sh);
		// the folder check requires the SBOM and the plug-in of every layout (Terra.Install.PackageContents), and package.sh runs it
		Assert.Contains("sbom.cdx.json", Terra.Install.PackageContents.RootFiles);
		Assert.Contains("net48/TerrainBuilder.rhp", Terra.Install.PackageContents.Required(true));
		Assert.Contains("package check-folder", sh);
		Assert.Contains("CycloneDX 1.5", sh);
	}
}
