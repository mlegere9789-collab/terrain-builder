using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.AppControl;
using Terra.Install;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 B-1: the plug-in cannot be signed here, but the package says honestly whether it is, the signing hook works, and a load failure gives a clear report (EN+FR).</summary>
public class AppControlTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-ac-" + Guid.NewGuid().ToString("N"));

	public AppControlTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	/// <summary>A minimal PE32+ file: DOS header, PE header, optional header with 16 data directories; optionally with a certificate table of the given size appended.</summary>
	private static byte[] MakePe(bool signed, bool pe32Plus = true, int certBytes = 256, int dirCount = 16)
	{
		int lfanew = 0x80;
		int optionalSize = (pe32Plus ? 112 : 96) + 8 * 16;
		var b = new byte[lfanew + 24 + optionalSize + 512];
		b[0] = (byte)'M'; b[1] = (byte)'Z';
		BitConverter.GetBytes(lfanew).CopyTo(b, 0x3C);
		b[lfanew] = (byte)'P'; b[lfanew + 1] = (byte)'E';
		BitConverter.GetBytes((ushort)optionalSize).CopyTo(b, lfanew + 20);
		int opt = lfanew + 24;
		BitConverter.GetBytes((ushort)(pe32Plus ? 0x20B : 0x10B)).CopyTo(b, opt);
		int dir = opt + (pe32Plus ? 112 : 96);
		BitConverter.GetBytes((uint)dirCount).CopyTo(b, dir - 4); // NumberOfRvaAndSizes is the last fixed field of the optional header
		if (!signed)
		{
			return b;
		}
		byte[] all = new byte[b.Length + certBytes];
		b.CopyTo(all, 0);
		BitConverter.GetBytes((uint)b.Length).CopyTo(all, dir + 4 * 8);
		BitConverter.GetBytes((uint)certBytes).CopyTo(all, dir + 4 * 8 + 4);
		return all;
	}

	[Fact]
	public void PeSignature_tellsASignedFileFromAnUnsignedOne_inBothPeFlavours()
	{
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(MakePe(false)));
		Assert.Equal(SignatureState.Signed, PeSignature.Inspect(MakePe(true)));
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(MakePe(false, pe32Plus: false)));
		Assert.Equal(SignatureState.Signed, PeSignature.Inspect(MakePe(true, pe32Plus: false)));
	}

	[Fact]
	public void PeSignature_aCertificateTableThatLiesOutsideTheFileIsNotASignature()
	{
		byte[] pe = MakePe(true);
		byte[] cut = pe.Take(pe.Length - 100).ToArray(); // the table now runs past the end of the file
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(cut));
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(MakePe(true, certBytes: 4))); // too small to hold a certificate header
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(MakePe(true, dirCount: 4))); // the header has no certificate entry at all
	}

	[Fact]
	public void PeSignature_neverThrowsOnGarbageOrTruncatedFiles()
	{
		Assert.Equal(SignatureState.NotPe, PeSignature.Inspect((byte[])null));
		Assert.Equal(SignatureState.NotPe, PeSignature.Inspect(new byte[0]));
		Assert.Equal(SignatureState.NotPe, PeSignature.Inspect(Encoding.ASCII.GetBytes("hello, I am a text file, not a program")));
		byte[] pe = MakePe(true);
		for (int n = 0; n <= pe.Length; n++)
		{
			SignatureState s = PeSignature.Inspect(pe.Take(n).ToArray(), pe.Length);
			Assert.True(s == SignatureState.NotPe || s == SignatureState.Unsigned || s == SignatureState.Signed);
		}
		var rnd = new Random(7);
		for (int i = 0; i < 300; i++)
		{
			byte[] junk = new byte[rnd.Next(0, 400)];
			rnd.NextBytes(junk);
			if (junk.Length > 1 && i % 2 == 0) { junk[0] = (byte)'M'; junk[1] = (byte)'Z'; }
			PeSignature.Inspect(junk);
		}
	}

	[Fact]
	public void PeSignature_aRealBuiltAssemblyIsUnsigned_andTheFilePathVersionAgrees()
	{
		string dll = typeof(PackageBuilder).Assembly.Location;
		Assert.Equal(SignatureState.Unsigned, PeSignature.InspectFile(dll));
		Assert.Equal(SignatureState.Unsigned, PeSignature.Inspect(File.ReadAllBytes(dll)));
		// the same real file with a certificate table appended and the header pointing at it is "signed"
		byte[] real = File.ReadAllBytes(dll);
		int lfanew = BitConverter.ToInt32(real, 0x3C);
		int opt = lfanew + 24;
		int dir = opt + (BitConverter.ToUInt16(real, opt) == 0x20B ? 112 : 96);
		byte[] patched = real.Concat(new byte[512]).ToArray();
		BitConverter.GetBytes((uint)real.Length).CopyTo(patched, dir + 4 * 8);
		BitConverter.GetBytes((uint)512).CopyTo(patched, dir + 4 * 8 + 4);
		string signedPath = Path.Combine(_dir, "signed.dll");
		File.WriteAllBytes(signedPath, patched);
		Assert.Equal(SignatureState.Signed, PeSignature.InspectFile(signedPath));
		Assert.Equal(SignatureState.NotPe, PeSignature.InspectFile(Path.Combine(_dir, "does-not-exist.dll")));
	}

	[Theory]
	[InlineData("Terra.Core.dll", true)]
	[InlineData("Terra.Rhino.dll", true)]
	[InlineData("TerrainBuilder.rhp", true)]
	[InlineData("TerrainBuilder.Gh.gha", true)]
	[InlineData("terra.dll", true)]
	[InlineData("net7.0/Terra.Sun.dll", true)]
	[InlineData("System.Text.Json.dll", false)]
	[InlineData("Microsoft.Bcl.HashCode.dll", false)]
	[InlineData("Polyfill.dll", false)]
	[InlineData("terra.runtimeconfig.json", false)]
	[InlineData("Terra.Core.pdb", false)]
	[InlineData("README.md", false)]
	public void IsTerraBinary_isOurFilesAndNotTheThirdPartyOnes(string name, bool expected)
	{
		Assert.Equal(expected, PeSignature.IsTerraBinary(name));
	}

	// ------------------------------------------------------------------ package

	private string BuildPackage(bool signedFiles, bool signedRhp = true)
	{
		string build = Path.Combine(_dir, "build-" + Guid.NewGuid().ToString("N").Substring(0, 6));
		foreach (string rt in new[] { "net48", "net7.0", "net8.0" })
		{
			Directory.CreateDirectory(Path.Combine(build, rt));
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), MakePe(signedFiles && signedRhp));
			File.WriteAllBytes(Path.Combine(build, rt, "Terra.Core.dll"), MakePe(signedFiles));
			File.WriteAllBytes(Path.Combine(build, rt, "System.Text.Json.dll"), MakePe(false)); // third-party: never counted
		}
		string icon = Path.Combine(_dir, "icon.png");
		File.WriteAllBytes(icon, new byte[] { 0x89, 0x50, 0x4E, 0x47, 1 });
		var spec = new PackageSpec { Manifest = TerrainManifest.For("1.0.1"), BuildDir = build, IconFile = icon };
		string licenseFile = Path.Combine(_dir, "LICENSE-" + Guid.NewGuid().ToString("N").Substring(0, 6));
		File.WriteAllText(licenseFile, "licence of the test package");
		spec.Extras["LICENSE"] = licenseFile;
		string yak = Path.Combine(_dir, "out-" + Guid.NewGuid().ToString("N").Substring(0, 6), PackageBuilder.YakFileName(spec));
		PackageBuilder.Write(spec, yak);
		return yak;
	}

	private static string Entry(string yak, string name)
	{
		using (ZipArchive z = ZipFile.OpenRead(yak))
		using (var r = new StreamReader(z.GetEntry(name).Open(), Encoding.UTF8))
		{
			return r.ReadToEnd();
		}
	}

	[Fact]
	public void AnUnsignedPackageSaysSo_inSigningJson_andInTheCheck_andIsNeverCalledSigned()
	{
		string yak = BuildPackage(false);
		string json = Entry(yak, PackageSigning.EntryName);
		List<PackageSigning.Record> rec = PackageSigning.Parse(json);
		Assert.Equal(6, rec.Count); // rhp and Terra.Core in three runtimes; System.Text.Json is third-party
		Assert.All(rec, r => Assert.Equal("unsigned", r.State));
		Assert.DoesNotContain(rec, r => r.Path.Contains("System."));
		Assert.Contains("\"signedCount\": 0", json);
		Assert.Contains("\"unsignedCount\": 6", json);
		PackageReport rep = PackageChecker.Check(yak);
		Assert.True(rep.Ok, string.Join("; ", rep.Findings));
		PackageFinding f = Assert.Single(rep.Findings, x => x.Code == "P13");
		Assert.False(f.Error);
		Assert.Contains("6 of 6 program files are not signed", f.Text);
		Assert.Contains("App Control for Business", f.Text);
		Assert.DoesNotContain(rep.Findings, x => x.Code == "P13" && x.Text.Contains("carry an Authenticode signature"));
	}

	[Fact]
	public void ASignedPackageSaysSo_withoutClaimingMoreThanASignatureBlock()
	{
		string yak = BuildPackage(true);
		List<PackageSigning.Record> rec = PackageSigning.Parse(Entry(yak, PackageSigning.EntryName));
		Assert.Equal(6, rec.Count);
		Assert.All(rec, r => Assert.Equal("signed", r.State));
		PackageReport rep = PackageChecker.Check(yak);
		Assert.True(rep.Ok, string.Join("; ", rep.Findings));
		PackageFinding f = Assert.Single(rep.Findings, x => x.Code == "P13");
		Assert.Contains("all 6 program files carry an Authenticode signature", f.Text);
		Assert.Contains("not checked here", f.Text); // validity and the policy's trust are not claimed
		Assert.Contains("valid", PackageSigning.Meaning);
	}

	[Fact]
	public void APackageWithOneUnsignedFileIsReportedAsPartlySigned()
	{
		string yak = BuildPackage(true, signedRhp: false);
		PackageFinding f = Assert.Single(PackageChecker.Check(yak).Findings, x => x.Code == "P13");
		Assert.Contains("3 of 6 program files are not signed", f.Text);
	}

	private string TamperEntry(string yak, string name, Func<string, string> edit)
	{
		string copy = Path.Combine(_dir, "t-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".yak");
		File.Copy(yak, copy);
		using (FileStream fs = new FileStream(copy, FileMode.Open, FileAccess.ReadWrite))
		using (ZipArchive z = new ZipArchive(fs, ZipArchiveMode.Update))
		{
			string text;
			using (var r = new StreamReader(z.GetEntry(name).Open(), Encoding.UTF8)) text = r.ReadToEnd();
			z.GetEntry(name).Delete();
			byte[] data = new UTF8Encoding(false).GetBytes(edit(text));
			using (Stream s = z.CreateEntry(name).Open()) s.Write(data, 0, data.Length);
		}
		return copy;
	}

	[Fact]
	public void ASigningRecordThatClaimsMoreThanTheFilesHaveIsAnError()
	{
		string yak = BuildPackage(false);
		string lie = TamperEntry(yak, PackageSigning.EntryName, t => t.Replace("\"unsigned\"}", "\"signed\"}"));
		PackageReport rep = PackageChecker.Check(lie);
		Assert.Contains(rep.Findings, x => x.Error && x.Code == "P12" && x.Text.Contains("says") && x.Text.Contains("signed") && x.Text.Contains("unsigned"));
		Assert.False(rep.Ok);
		string garbage = TamperEntry(yak, PackageSigning.EntryName, t => "{ not json");
		Assert.Contains(PackageChecker.Check(garbage).Findings, x => x.Error && x.Code == "P11");
	}

	[Fact]
	public void APackageWithoutASigningRecordIsOnlyAWarning()
	{
		string yak = BuildPackage(false);
		string copy = Path.Combine(_dir, "nosign.yak");
		File.Copy(yak, copy);
		using (FileStream fs = new FileStream(copy, FileMode.Open, FileAccess.ReadWrite))
		using (ZipArchive z = new ZipArchive(fs, ZipArchiveMode.Update))
		{
			z.GetEntry(PackageSigning.EntryName).Delete();
		}
		PackageReport rep = PackageChecker.Check(copy);
		Assert.Contains(rep.Findings, x => !x.Error && x.Code == "P11");
		Assert.Contains(rep.Findings, x => x.Code == "P05"); // and the checksum list no longer matches, as for any other removed file
	}

	[Fact]
	public void SigningJsonIsDeterministic()
	{
		string a = Entry(BuildPackage(false), PackageSigning.EntryName);
		string b = Entry(BuildPackage(false), PackageSigning.EntryName);
		Assert.Equal(a.Replace("build-", ""), b.Replace("build-", ""));
		Assert.EndsWith("}\n", a);
		Assert.DoesNotContain("\r", a);
	}

	// ------------------------------------------------------------------ the signing script

	private (int code, string output) Bash(string script, params string[] args)
	{
		var psi = new ProcessStartInfo("bash") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = SourceTree.Root() };
		psi.ArgumentList.Add(SourceTree.Path_("scripts/" + script));
		foreach (string a in args) psi.ArgumentList.Add(a);
		foreach (var kv in Env) psi.Environment[kv.Key] = kv.Value;
		using (Process p = Process.Start(psi))
		{
			string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
			p.WaitForExit();
			return (p.ExitCode, o);
		}
	}

	private readonly Dictionary<string, string> Env = new Dictionary<string, string>();

	private string MakeFolder()
	{
		string d = Path.Combine(_dir, "pkg-" + Guid.NewGuid().ToString("N").Substring(0, 6));
		Directory.CreateDirectory(d);
		foreach (string n in new[] { "Terra.Core.dll", "Terra.Rhino.dll", "TerrainBuilder.rhp", "TerrainBuilder.Gh.gha", "System.Text.Json.dll", "Microsoft.Bcl.HashCode.dll", "readme.txt" })
		{
			File.WriteAllText(Path.Combine(d, n), "x");
		}
		return d;
	}

	[Fact]
	public void TheSigningScript_withNoCommand_changesNothing_andSaysThePackageIsUnsigned()
	{
		string d = MakeFolder();
		Env["TERRA_SIGN_CMD"] = "";
		var (code, output) = Bash("sign_binaries.sh", d);
		Assert.Equal(0, code);
		Assert.Contains("UNSIGNED", output);
		Assert.Contains("docs/APP_CONTROL.md", output);
		Assert.All(Directory.GetFiles(d), f => Assert.Equal("x", File.ReadAllText(f)));
	}

	[Fact]
	public void TheSigningScript_runsTheCommandOncePerTerrainFile_andNeverOnThirdPartyFiles()
	{
		string d = MakeFolder();
		string log = Path.Combine(_dir, "calls.log");
		Env["TERRA_SIGN_CMD"] = "echo {file} >> '" + log + "'";
		var (code, output) = Bash("sign_binaries.sh", d);
		Assert.Equal(0, code);
		string[] calls = File.ReadAllLines(log).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
		Assert.Equal(new[] { "Terra.Core.dll", "Terra.Rhino.dll", "TerrainBuilder.Gh.gha", "TerrainBuilder.rhp" }, calls);
		Assert.Contains("ran on 4 file(s)", output);
	}

	[Fact]
	public void TheSigningScript_addsThePathAtTheEndWhenTheCommandHasNoPlaceholder_andHandlesSpacesInPaths()
	{
		string d = Path.Combine(_dir, "with space");
		Directory.CreateDirectory(d);
		File.WriteAllText(Path.Combine(d, "Terra.Core.dll"), "x");
		string log = Path.Combine(_dir, "calls2.log");
		Env["TERRA_SIGN_CMD"] = "printf '%s\\n' >> '" + log + "'";
		Assert.Equal(0, Bash("sign_binaries.sh", d).code);
		Assert.Equal(Path.Combine(d, "Terra.Core.dll"), File.ReadAllText(log).Trim());
	}

	[Fact]
	public void TheSigningScript_stopsWhenTheSigningCommandOrTheVerifyCommandFails()
	{
		string d = MakeFolder();
		Env["TERRA_SIGN_CMD"] = "false {file}";
		var (code, output) = Bash("sign_binaries.sh", d);
		Assert.NotEqual(0, code);
		Assert.Contains("signing FAILED", output);
		Env["TERRA_SIGN_CMD"] = "true {file}";
		Env["TERRA_VERIFY_CMD"] = "false {file}";
		(code, output) = Bash("sign_binaries.sh", d);
		Assert.NotEqual(0, code);
		Assert.Contains("signature check FAILED", output);
	}

	[Fact]
	public void PackageSh_callsTheSigningScriptBeforeTheChecksums_andTheDocsExplainTheHook()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		int sign = sh.IndexOf("sign_binaries.sh", StringComparison.Ordinal);
		int sums = sh.IndexOf("sha256sum", StringComparison.Ordinal);
		int build = sh.IndexOf("package build", StringComparison.Ordinal);
		Assert.True(sign > 0 && sums > sign && build > sums, "signing must come before the checksums and the package build");
		Assert.Contains("TERRA_SIGN_CMD", sh);
		string script = SourceTree.Read("scripts/sign_binaries.sh");
		Assert.Contains("TERRA_VERIFY_CMD", script);
		Assert.DoesNotMatch(@"System\.\*\.dll\)\s*return 0", script); // third-party files are not in the signed set
		string doc = SourceTree.Read("docs/APP_CONTROL.md");
		foreach (string must in new[] { "TERRA_SIGN_CMD", "supplemental", "3076", "3077", "3033", "3034", "CodeIntegrity", "signing.json", "P13", "TerrainDiagnose", "AppControlSweepTests", "Terrain Builder et App Control" })
		{
			Assert.Contains(must, doc);
		}
		string ver = SourceTree.Read("docs/RHINO_VERIFICATION.md");
		foreach (string must in new[] { "CO-20. Does Rhino load the plug-in?", "CO-21. The start-up report", "CO-22", "CO-23", "3076", "3033", "TerrainDiagnose" })
		{
			Assert.Contains(must, ver);
		}
	}

	// ------------------------------------------------------------------ the diagnostic

	private static Exception Policy(string file = "Terra.Core")
	{
		var ex = new FileLoadException("Could not load file or assembly '" + file + ", Version=1.0.0.0'. An Application Control policy has blocked this file. (0x800711C7)", file);
		return ex;
	}

	[Fact]
	public void Classify_recognisesAPolicyBlockByCodeByWordsAndInsideWrappers()
	{
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(Policy()));
		var byCode = new FileLoadException("Could not load file or assembly 'X'.", "X");
		byCode.HResult = unchecked((int)0x800711C7);
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(byCode));
		var other = new FileLoadException("blocked", "X") { HResult = unchecked((int)0x800704EC) };
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(other));
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(new TypeInitializationException("Terra.Core.Foo", Policy())));
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(new FileLoadException("Impossible de charger le fichier ou l'assembly 'X'. Une stratégie de groupe a bloqué ce fichier.", "X")));
		Assert.Equal(LoadCause.PolicyLikely, LoadDiagnostic.Classify(new System.Reflection.TargetInvocationException(Policy())));
	}

	[Fact]
	public void Classify_keepsTheOtherCausesApart_andDoesNotBlamePolicyForUnrelatedErrors()
	{
		Assert.Equal(LoadCause.FileMissing, LoadDiagnostic.Classify(new FileNotFoundException("Could not load file or assembly 'Terra.Sun'", "Terra.Sun")));
		Assert.Equal(LoadCause.BadImage, LoadDiagnostic.Classify(new BadImageFormatException("bad format", "Terra.Sun.dll")));
		Assert.Equal(LoadCause.AccessDenied, LoadDiagnostic.Classify(new UnauthorizedAccessException("Access to the path is denied.")));
		Assert.Equal(LoadCause.Unknown, LoadDiagnostic.Classify(new InvalidOperationException("nothing to do with loading")));
		Assert.Equal(LoadCause.Unknown, LoadDiagnostic.Classify(new InvalidOperationException("this command is blocked by the document being locked")));
		Assert.False(LoadDiagnostic.IsLoadFailure(new InvalidOperationException("x")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new TypeInitializationException("T", new FileLoadException("x", "Terra.Core"))));
		Assert.Equal("Terra.Core", LoadDiagnostic.FileOf(new TypeInitializationException("T", Policy("Terra.Core"))));
		Assert.Equal("", LoadDiagnostic.FileOf(new InvalidOperationException("x")));
	}

	[Fact]
	public void AMissingOrBrokenDataFileOfTheUserIsNotALibraryLoadFailure_butAMissingLibraryIs()
	{
		Assert.False(LoadDiagnostic.IsLoadFailure(new FileNotFoundException("Could not find file 'C:\\tiles\\a.tif'.", "C:\\tiles\\a.tif")));
		Assert.False(LoadDiagnostic.IsLoadFailure(new BadImageFormatException("not a valid image", "photo.jpg")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new FileNotFoundException("Could not load file or assembly 'Terra.Sun, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'. The system cannot find the file specified.", "Terra.Sun, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new FileNotFoundException("not found", "Terra.Sun.dll")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new BadImageFormatException("bad", "Terra.Sun.dll")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new FileLoadException("x", "Terra.Core")));
		Assert.True(LoadDiagnostic.IsLoadFailure(new FileNotFoundException("Impossible de charger le fichier ou l'assembly 'Terra.Sun'.", "Terra.Sun")));
	}

	private string Folder(bool signed)
	{
		string d = Path.Combine(_dir, "plug-" + Guid.NewGuid().ToString("N").Substring(0, 6));
		Directory.CreateDirectory(d);
		File.WriteAllBytes(Path.Combine(d, "TerrainBuilder.rhp"), MakePe(signed));
		File.WriteAllBytes(Path.Combine(d, "Terra.Core.dll"), MakePe(signed));
		File.WriteAllBytes(Path.Combine(d, "Terra.Sun.dll"), MakePe(false));
		File.WriteAllBytes(Path.Combine(d, "System.Memory.dll"), MakePe(false));
		return d;
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void TheReportNamesTheFileTheFolderTheEventsAndTheOptions_inBothLanguages(bool french)
	{
		string folder = Folder(false);
		string text = LoadDiagnostic.Report(folder, Policy("Terra.Sun"), LoadDiagnostic.Inspect(folder), french, new DateTime(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc), "1.0.1-recovered");
		Assert.Contains("Terra.Sun", text);
		Assert.Contains(folder, text);
		Assert.Contains("1.0.1-recovered", text);
		Assert.Contains("2026-12-20 09:30 UTC", text);
		foreach (string must in new[] { "CodeIntegrity", "3076", "3077", "3033", "3034", "AppLocker", "docs/APP_CONTROL.md" })
		{
			Assert.Contains(must, text);
		}
		Assert.Contains(french ? "administrateur" : "administrator", text);
		Assert.Contains(french ? "stratégie App Control supplémentaire" : "supplemental App Control policy", text);
		Assert.Contains(french ? "pistes à vérifier" : "pointers to check", text);
		Assert.DoesNotContain(french ? "What happened" : "Ce qui s'est passé", text); // not a mix of the two languages
		Assert.True(text.Split('\n').Length < 45, "a short report");
		// the three Terra files are unsigned and the third-party one is not counted
		Assert.Contains(french ? "Fichiers de Terrain Builder : 3" : "Terrain Builder files: 3", text);
		Assert.Contains(french ? "signature Authenticode attachée : 0" : "Authenticode signature attached: 0", text);
	}

	[Fact]
	public void TheReportNeverSaysSignedForFilesThatAreNotSigned_andCountsTheSignedOnes()
	{
		string unsigned = LoadDiagnostic.Report(Folder(false), null, LoadDiagnostic.Inspect(Folder(false)), false, DateTime.UtcNow, "x");
		Assert.Contains("attached: 0", unsigned);
		Assert.Contains("Terrain Builder loaded", unsigned);
		Assert.Contains("TerrainBuilder.rhp: unsigned", unsigned);
		string folder = Folder(true);
		string text = LoadDiagnostic.Report(folder, null, LoadDiagnostic.Inspect(folder), false, DateTime.UtcNow, "x");
		Assert.Contains("attached: 2", text); // rhp and Terra.Core signed, Terra.Sun not
		Assert.Contains("Terra.Sun.dll: unsigned", text);
		Assert.DoesNotContain("TerrainBuilder.rhp: unsigned", text);
		Assert.Contains("only says that a signature block is present", text);
	}

	[Fact]
	public void TheMessageIsPlainAndDifferentForEveryCause_inBothLanguages()
	{
		var seen = new HashSet<string>();
		foreach (LoadCause c in Enum.GetValues(typeof(LoadCause)))
		{
			foreach (bool fr in new[] { false, true })
			{
				string m = LoadDiagnostic.Message(c, "Terra.Sun.dll", "C:\\r\\report.txt", fr);
				Assert.Contains("Terra.Sun.dll", m);
				Assert.Contains("C:\\r\\report.txt", m);
				Assert.True(seen.Add(m), "two causes share one message: " + c);
			}
		}
		string en = LoadDiagnostic.Message(LoadCause.PolicyLikely, "Terra.Sun.dll", "", false);
		Assert.Contains("probably refused", en); // "probably", not a statement of fact
		Assert.Contains("IT administrator", en);
		Assert.DoesNotContain("A short report was written", en); // no path, no claim of a file
		Assert.Contains("administrateur", LoadDiagnostic.Message(LoadCause.PolicyLikely, "x", "", true));
	}

	[Fact]
	public void Handle_writesTheReportAndReturnsTheMessage_neverThrows()
	{
		string old = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
		string oldHome = Environment.GetEnvironmentVariable("HOME");
		string data = Path.Combine(_dir, "appdata");
		Directory.CreateDirectory(data);
		Environment.SetEnvironmentVariable("XDG_DATA_HOME", data);
		try
		{
			string reportPath = LoadDiagnostic.ReportPath();
			if (reportPath.Length == 0 || !reportPath.StartsWith(data, StringComparison.Ordinal))
			{
				return; // this platform keeps its local application data elsewhere; the report text is covered by the other tests
			}
			string message = LoadDiagnostic.Handle(Folder(false), Policy("Terra.Core"), false, "1.0.1-recovered");
			Assert.Contains(reportPath, message);
			Assert.True(File.Exists(reportPath));
			Assert.Contains("Terra.Core", File.ReadAllText(reportPath));
			string missing = LoadDiagnostic.Handle(Path.Combine(_dir, "nope"), new FileNotFoundException("x", "Terra.Sun"), true, "v");
			Assert.Contains("Terra.Sun", missing);
		}
		finally
		{
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", old);
			Environment.SetEnvironmentVariable("HOME", oldHome);
		}
	}

	// ------------------------------------------------------------------ source guards

	[Fact]
	public void TheDiagnosticSourceUsesTheBaseClassLibraryOnly_andIsCompiledIntoThePluginAndThePackageTool()
	{
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src/Shared/AppControl"), "*.cs"))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotMatch(@"using (Terra\.|Rhino|Eto)", text);
		}
		Assert.Contains("Shared/AppControl/*.cs", SourceTree.Read("src/Terra.Plugin/Terra.Plugin.csproj"));
		Assert.Contains("Shared/AppControl/*.cs", SourceTree.Read("src/Terra.Install/Terra.Install.csproj"));
		string plugin = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerraPlugin.cs"));
		int onLoad = plugin.IndexOf("protected override LoadReturnCode OnLoad(", StringComparison.Ordinal);
		int init = plugin.IndexOf("private LoadReturnCode Initialize()", StringComparison.Ordinal);
		Assert.True(onLoad > 0 && init > onLoad);
		string onLoadBody = plugin.Substring(onLoad, init - onLoad);
		Assert.Contains("LoadDiagnostic.IsLoadFailure(ex)", onLoadBody);
		Assert.Contains("LoadReturnCode.ErrorShowDialog", onLoadBody);
		Assert.DoesNotContain("Terra.Core", onLoadBody); // no type of another Terra assembly may be needed to reach the catch
		Assert.Contains("MethodImplOptions.NoInlining", plugin.Substring(onLoad, init - onLoad + 40));
		string cmd = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerraCommand.cs"));
		Assert.Contains("LoadDiagnostic.IsLoadFailure(ex)", cmd);
		Assert.Contains("RunGuarded(", cmd);
		Assert.Contains("catch (Exception ex3) when (Terra.AppControl.LoadDiagnostic.IsLoadFailure(ex3))", cmd); // a library refused at first use inside a command
		Assert.Contains("class TerrainDiagnose", SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainDiagnose.cs"));
		foreach (string lang in new[] { "en", "fr" })
		{
			foreach (string k in new[] { "diag.written", "diag.notwritten", "diag.line.unsigned", "diag.line.signed" })
			{
				Assert.False(string.IsNullOrWhiteSpace(Terra.Core.Localization.Table(lang)[k]), lang + " " + k);
			}
			Assert.Contains("TerrainDiagnose", File.ReadAllText(SourceTree.Path_("src/Terra.Core/Terra.Manual.Manual." + lang + ".md")));
		}
	}

	[Fact]
	public void TheDiagnosticTextsAreBilingual_inTheSameQuantity()
	{
		string src = SourceTree.Read("src/Shared/AppControl/LoadDiagnostic.cs");
		// every L(french, "en", "fr") call has both halves, and the French half is not a copy of the English one
		var calls = Regex.Matches(src, "L\\((?:fr|french), \"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\)");
		Assert.True(calls.Count >= 15, "L() calls: " + calls.Count);
		foreach (Match m in calls)
		{
			Assert.NotEqual(m.Groups[1].Value, m.Groups[2].Value);
			Assert.True(m.Groups[2].Value.Length > 0 && m.Groups[1].Value.Length > 0);
		}
	}
}

/// <summary>AUD-2 B-1 sweep: nothing in the source generates code at run time, loads assemblies from memory or unpacks native libraries (all of which a code-integrity policy blocks or slows).</summary>
public class AppControlSweepTests
{
	private static IEnumerable<(string file, string code)> AllSource()
	{
		foreach (string f in SourceTree.Files("src").Where(f => !f.Contains("/Shared/") || true))
		{
			yield return (f, SourceTree.Code(f));
		}
	}

	private static readonly (string pattern, string why)[] Banned =
	{
		(@"System\.Reflection\.Emit|\bAssemblyBuilder\b|\bDynamicMethod\b|\bILGenerator\b|\bTypeBuilder\b", "run-time code generation"),
		(@"Assembly\.Load\(\s*\w*[bB]ytes|Assembly\.Load\(\s*new byte|Assembly\.Load\(\s*\w+\.ToArray\(", "an assembly loaded from memory"),
		(@"Assembly\.LoadFile\(", "an assembly loaded by path outside the normal probing"),
		(@"\.Compile\(\)|CompileToMethod", "compiled expression trees"),
		(@"\bXmlSerializer\b", "XmlSerializer writes assemblies at run time"),
		(@"RegexOptions\.Compiled", "a compiled regular expression is emitted IL"),
		(@"\bNativeLibrary\b|\bLoadLibrary\b", "a native library loaded by hand"),
		(@"Microsoft\.CodeAnalysis|\bCSharpCodeProvider\b|System\.CodeDom", "a compiler at run time"),
		(@"\bDataContractSerializer\b|\bBinaryFormatter\b", "serializers that emit code or are unsafe"),
		(@"GetManifestResourceStream\([^)]*\)\s*[^;]*\.(dll|exe)\b", "an embedded program unpacked"),
	};

	[Fact]
	public void NoSourceFileGeneratesCodeLoadsFromMemoryOrUnpacksNativeCode()
	{
		int files = 0;
		var found = new List<string>();
		foreach ((string file, string code) in AllSource())
		{
			files++;
			foreach ((string pattern, string why) in Banned)
			{
				if (Regex.IsMatch(code, pattern))
				{
					found.Add(SourceTree.Name(file) + ": " + why);
				}
			}
		}
		Assert.True(files > 600, "files scanned: " + files);
		Assert.True(found.Count == 0, string.Join("\n", found));
	}

	[Fact]
	public void TheOnlyNativeCallIsGlobalMemoryStatusEx_andNothingIsLoadedFromAPath()
	{
		var imports = new List<string>();
		var loadFrom = new List<string>();
		foreach ((string file, string code) in AllSource())
		{
			foreach (Match m in Regex.Matches(code, @"\[(?:DllImport|LibraryImport)\(\s*""([^""]+)""[^\]]*\]\s*(?:\[[^\]]*\]\s*)*[\w\s]*?\s(\w+)\s*\("))
			{
				imports.Add(SourceTree.Name(file) + ":" + m.Groups[1].Value + "!" + m.Groups[2].Value);
			}
			if (code.Contains("Assembly.LoadFrom(") || code.Contains("Assembly.LoadFile(") || code.Contains("LoadFromAssemblyPath(")) loadFrom.Add(SourceTree.Name(file));
		}
		Assert.Equal(new[] { "Compat.cs:kernel32.dll!GlobalMemoryStatusEx" }, imports.Distinct().ToArray());
		// QC-6 m-8: the manual used to call Assembly.LoadFrom on every Terra.*.dll of the plug-in folder; it now loads the libraries that carry chapters by their names
		Assert.Empty(loadFrom);
		string manual = SourceTree.Read("src/Terra.Core/Terra.Core/Manual.cs");
		Assert.Contains("Assembly.Load(new AssemblyName(name))", manual);
	}

	[Fact]
	public void ProcessStartRunsOnlyYakAndTheShellOpenOfADocument()
	{
		var uses = new List<string>();
		foreach ((string file, string code) in AllSource())
		{
			foreach (Match m in Regex.Matches(code, @"Process\.Start\("))
			{
				uses.Add(SourceTree.Name(file));
			}
		}
		Assert.Equal(new[] { "BuildRunner.cs", "RenderActions.cs", "SelfTest.cs", "Ui.cs" }, uses.OrderBy(x => x, StringComparer.Ordinal).ToArray());
		Assert.Contains("UseShellExecute", SourceTree.Read("src/Terra.Plugin/Terra.Plugin/Ui.cs"));
		string selftest = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/SelfTest.cs");
		Assert.Contains("yak", selftest);
	}

	[Fact]
	public void TheRampEditorBindsItsColumnsWithoutExpressionTrees()
	{
		string t = SourceTree.Read("src/Terra.UI/Terra.UI/RampEditorDialog.cs");
		Assert.DoesNotContain("System.Linq.Expressions", t);
		Assert.DoesNotContain("Binding.Property<", t);
		Assert.Contains("Binding.Delegate<StopRow, string>", t);
	}
}

