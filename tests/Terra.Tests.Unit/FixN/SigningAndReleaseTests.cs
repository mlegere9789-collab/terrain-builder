using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Install;
using Terra.Tests.Fix;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixN;

/// <summary>A fact that needs bash and python3 (the signing and package scripts): skipped, with the reason in the test output, on a computer that has neither.</summary>
public sealed class BashFactAttribute : FactAttribute
{
	public BashFactAttribute()
	{
		if (OperatingSystem.IsWindows() || RefPyEnv.Run("bash", new[] { "--version" }, 20).code == -1)
		{
			Skip = "skipped: bash is needed (the scripts of the package are bash scripts; on Windows use WSL or Git Bash)";
		}
		else if (RefPyEnv.Run("python3", new[] { "--version" }, 20).code != 0)
		{
			Skip = "skipped: python3 is needed (the signing check makes its throwaway file and reads signature blocks with it)";
		}
	}
}

/// <summary>The end-to-end signing test: needs bash, python3, Java with keytool, openssl and the jsign jar named by TERRA_JSIGN_JAR.</summary>
public sealed class JsignFactAttribute : FactAttribute
{
	public JsignFactAttribute()
	{
		string jar = Environment.GetEnvironmentVariable("TERRA_JSIGN_JAR");
		string why = new BashFactAttribute().Skip;
		if (why != null)
		{
			Skip = why;
		}
		else if (string.IsNullOrEmpty(jar) || !File.Exists(jar))
		{
			Skip = "skipped: set TERRA_JSIGN_JAR to a jsign 7.x jar (https://github.com/ebourg/jsign/releases); scripts/test-signing.sh runs the same test by hand";
		}
		else if (RefPyEnv.Run("java", new[] { "-version" }, 30).code != 0 || RefPyEnv.Run("keytool", new[] { "-help" }, 30).code == -1 || RefPyEnv.Run("openssl", new[] { "version" }, 20).code != 0)
		{
			Skip = "skipped: Java with keytool and openssl are needed for the throwaway certificate and the local timestamp server";
		}
	}
}

/// <summary>
/// Plan 10.8 "Binaries signed": the signing plumbing (three routes, a dry run before the long build, timestamps), the release mode of package.sh that refuses the placeholder address, and the checks of the
/// signature block. Run with bash and python3 when they exist; the jsign route is tried end to end by scripts/test-signing.sh when Java is installed.
/// </summary>
public sealed class SigningAndReleaseTests : IDisposable
{
	private readonly ITestOutputHelper _o;

	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-sign-" + Guid.NewGuid().ToString("N"));

	public SigningAndReleaseTests(ITestOutputHelper o)
	{
		_o = o;
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
	}

	private static string Script(string rel) => SourceTree.Path_(rel);

	private (int code, string output) Bash(string script, Dictionary<string, string> env, params string[] args)
	{
		var psi = new ProcessStartInfo("bash") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = SourceTree.Root() };
		psi.ArgumentList.Add(script);
		foreach (string a in args) psi.ArgumentList.Add(a);
		foreach (string k in new[] { "TERRA_SIGN_ROUTE", "TERRA_SIGN_CMD", "TERRA_VERIFY_CMD", "TERRA_MANIFEST_URL", "TERRA_SIGN_TIMESTAMP_URL", "TERRA_SIGN_KEYSTORE", "TERRA_SIGN_STOREPASS", "TERRA_SIGN_JSIGN" }) psi.Environment.Remove(k);
		foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;
		using (var p = Process.Start(psi))
		{
			var so = p.StandardOutput.ReadToEndAsync();
			var se = p.StandardError.ReadToEndAsync();
			if (!p.WaitForExit(120_000))
			{
				try { p.Kill(true); } catch (InvalidOperationException) { }
				return (-999, "TIMEOUT\n" + so.Result);
			}
			return (p.ExitCode, so.Result + se.Result);
		}
	}

	// ------------------------------------------------------------------ release mode of package.sh (no build is started: every refusal comes before the build)

	[BashFact]
	public void ReleaseModeRefusesToRunWithoutARealManifestAddress()
	{
		var none = Bash(Script("scripts/package.sh"), new Dictionary<string, string>(), "--release");
		Assert.Equal(65, none.code);
		Assert.Contains("--release needs the real project address", none.output);
		Assert.Contains("Nothing was built", none.output);
		Assert.Contains("https://example.invalid/terrain-builder", none.output);
		foreach (string bad in new[] { "https://example.invalid/terrain-builder", "http://projects.example.net/terrain", "https://example.com/x", "https://localhost/x", "ftp://host/x" })
		{
			var r = Bash(Script("scripts/package.sh"), new Dictionary<string, string>(), "--release", "--manifest-url", bad);
			Assert.Equal(65, r.code);
			Assert.Contains("Nothing was built", r.output);
		}
		var env = Bash(Script("scripts/package.sh"), new Dictionary<string, string> { ["TERRA_MANIFEST_URL"] = "https://example.invalid/terrain-builder" }, "--release");
		Assert.Equal(65, env.code);
		var needSigned = Bash(Script("scripts/package.sh"), new Dictionary<string, string>(), "--release", "--manifest-url", "https://terrain.test.invalid.org/p", "--require-signed");
		Assert.Equal(65, needSigned.code);
		Assert.Contains("--require-signed was given and no signing is configured", needSigned.output);
		var unknown = Bash(Script("scripts/package.sh"), new Dictionary<string, string>(), "--nonsense");
		Assert.Equal(64, unknown.code);
	}

	[Fact]
	public void TheDeveloperBuildKeepsTheFlaggedPlaceholderAndSaysSo()
	{
		string sh = SourceTree.Read("scripts/package.sh");
		Assert.Contains("DEVELOPER BUILD: the manifest address is the placeholder", sh);
		Assert.Contains("PLACEHOLDER_URL=\"https://example.invalid/terrain-builder\"", sh);
		Assert.Contains("--url \"$MANIFEST_URL\"", sh);
		// a real address reaches both the generated texts and the manifest of the .yak and the .rhi
		Assert.Contains("package docs --out \"$OUT\" --version \"$VERSION\" --url \"$MANIFEST_URL\"", sh);
		Assert.Contains("package build --build-dir \"$OUT\" --version \"$VERSION\" --out dist --url \"$MANIFEST_URL\"", sh);
		// the placeholder stays marked in the manifest code
		Assert.Contains("PlaceholderHost = \"example.invalid\"", SourceTree.Read("src/Terra.Install/YakManifest.cs"));
		// the signing check runs before the build
		Assert.True(sh.IndexOf("sign_binaries.sh\" --check", StringComparison.Ordinal) < sh.IndexOf("dotnet build Terrain.sln", StringComparison.Ordinal));
	}

	// ------------------------------------------------------------------ the dry run and the routes

	[BashFact]
	public void EachRouteBuildsTheDocumentedCommandLines()
	{
		string s = Script("scripts/sign_binaries.sh");
		var sign = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "signtool", ["TERRA_SIGN_PFX"] = "c.pfx", ["TERRA_SIGN_PFX_PASSWORD"] = "x" }, "--print");
		Assert.Equal(0, sign.code);
		Assert.Contains("\"$TERRA_SIGNTOOL\" sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /f \"$TERRA_SIGN_PFX\" /p \"$TERRA_SIGN_PFX_PASSWORD\" {file}", sign.output);
		Assert.Contains("\"$TERRA_SIGNTOOL\" verify /pa {file}", sign.output);
		Assert.DoesNotContain("c.pfx", sign.output.Replace("TERRA_SIGN_PFX", ""));
		var store = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "signtool", ["TERRA_SIGN_THUMBPRINT"] = "AB12" }, "--print");
		Assert.Contains("/sha1 \"$TERRA_SIGN_THUMBPRINT\"", store.output);
		var az = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "artifact-signing", ["TERRA_SIGN_ARTIFACT_ENDPOINT"] = "https://eus.codesigning.azure.net", ["TERRA_SIGN_ARTIFACT_ACCOUNT"] = "acct", ["TERRA_SIGN_ARTIFACT_PROFILE"] = "prof" }, "--print");
		Assert.Contains("sign code artifact-signing --artifact-signing-endpoint \"$TERRA_SIGN_ARTIFACT_ENDPOINT\"", az.output);
		Assert.Contains("--timestamp-url http://timestamp.acs.microsoft.com --timestamp-digest SHA256 {file}", az.output);
		var js = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "jsign", ["TERRA_SIGN_KEYSTORE"] = "k.p12", ["TERRA_SIGN_STOREPASS"] = "pw", ["TERRA_SIGN_JSIGN"] = "java -jar jsign.jar" }, "--print");
		Assert.Contains("java -jar jsign.jar --keystore \"$TERRA_SIGN_KEYSTORE\" --storetype PKCS12 --storepass env:TERRA_SIGN_STOREPASS --alg SHA-256 --tsaurl http://timestamp.digicert.com --tsmode RFC3161 {file}", js.output);
		Assert.DoesNotContain("pw", js.output.Replace("STOREPASS", "").Replace("jsign.jar", ""));
		// no timestamp can only be asked for with the word none, and a custom command wins over the route
		var none = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "jsign", ["TERRA_SIGN_KEYSTORE"] = "k", ["TERRA_SIGN_STOREPASS"] = "p", ["TERRA_SIGN_TIMESTAMP_URL"] = "none" }, "--print");
		Assert.DoesNotContain("--tsaurl", none.output);
		var custom = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_CMD"] = "mysigner {file}" }, "--print");
		Assert.Contains("route:       custom", custom.output);
		Assert.Contains("SIGN   cmd:  mysigner {file}", custom.output);
	}

	[BashFact]
	public void TheDryRunFailsInPlainWordsBeforeAnythingIsBuilt()
	{
		string s = Script("scripts/sign_binaries.sh");
		var unconfigured = Bash(s, new Dictionary<string, string>(), "--check");
		Assert.Equal(3, unconfigured.code);
		Assert.Contains("nothing is configured", unconfigured.output);
		var missing = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "jsign" }, "--check");
		Assert.NotEqual(0, missing.code);
		Assert.Contains("needs these environment variables and they are empty: TERRA_SIGN_KEYSTORE TERRA_SIGN_STOREPASS", missing.output);
		Assert.Contains("the long build was not started", missing.output);
		var badRoute = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "carrier-pigeon" }, "--check");
		Assert.NotEqual(0, badRoute.code);
		Assert.Contains("is not one of: signtool, artifact-signing, jsign", badRoute.output);
		// a command that does not work is found on the throwaway file, with the tool's own message and an exit code that stops package.sh
		var broken = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_CMD"] = "false" }, "--check");
		Assert.Equal(1, broken.code);
		Assert.Contains("the signing command did not work on a throwaway file", broken.output);
		// a command that "succeeds" without signing anything is caught by the signature check, not believed
		var liar = Bash(s, new Dictionary<string, string> { ["TERRA_SIGN_CMD"] = "true" }, "--check");
		Assert.Equal(1, liar.code);
		Assert.Contains("does not pass the verify step", liar.output);
		Assert.Contains("no signature block", liar.output);
	}

	[Fact]
	public void ADocumentedRouteNeverMentionsASecretValueAndDocsAreInBothLanguages()
	{
		string doc = SourceTree.Read("docs/SIGNING_SETUP.md");
		foreach (string needle in new[] { "signtool", "artifact-signing", "jsign", "TERRA_SIGN_CMD", "TERRA_VERIFY_CMD", "--check", "RFC 3161", "Smart App Control", "App Control for Business", "self-signed", "release.yml", "Français", "TERRA_SIGN_ROUTE", "SIGN_PFX_BASE64" })
		{
			Assert.Contains(needle, doc);
		}
		Assert.Contains("SIGNING_SETUP.md", SourceTree.Read("docs/APP_CONTROL.md"));
		Assert.Contains("SIGNING_SETUP.md", SourceTree.Read("docs/START_HERE.md"));
		Assert.Contains("SIGNING_SETUP.md", SourceTree.Read("docs/START_HERE.fr.md"));
		string sh = SourceTree.Read("scripts/sign_binaries.sh");
		Assert.Contains("a self-signed test certificate is trusted by no policy", sh);
		string yml = SourceTree.Read(".github/workflows/release.yml");
		Assert.Contains("secrets.", yml);
		Assert.Contains("scripts/package.sh --release", yml);
		Assert.Contains("--manifest-url", yml);
		Assert.DoesNotMatch(@"TERRA_SIGN_(STOREPASS|PFX_PASSWORD):\s*[^\s$]", yml);
	}

	// ------------------------------------------------------------------ the signature block

	private static byte[] ProbePe()
	{
		string py = Script("scripts/signing/make_probe_pe.py");
		string tmp = Path.Combine(Path.GetTempPath(), "probe-" + Guid.NewGuid().ToString("N") + ".dll");
		try
		{
			var r = RefPyEnv.Run(RefPyEnv.Python ?? "python3", new[] { "-I", py, tmp }, 30);
			Assert.True(r.code == 0, r.output);
			return File.ReadAllBytes(tmp);
		}
		finally
		{
			try { File.Delete(tmp); } catch (IOException) { }
		}
	}

	/// <summary>The probe file that the dry run signs is a valid PE file: the package code reads it as a PE without a signature (and a file with a block appended as signed).</summary>
	[RefPyFact]
	public void TheThrowawayFileOfTheDryRunIsAValidUnsignedPeFile()
	{
		byte[] pe = ProbePe();
		Assert.Equal((byte)'M', pe[0]);
		var unsigned = PackageSigning.Inspect(new[] { new KeyValuePair<string, byte[]>("net48/Terra.Probe.dll", pe) });
		Assert.Equal(PackageSigning.Unsigned, Assert.Single(unsigned).State);
	}

	/// <summary>A signature block (here a made-up one at the position the certificate table names) is what makes `terra package check` say "signed" (P13); no block means unsigned, whatever the script says.</summary>
	[RefPyFact]
	public void TheSigningRecordIsReadFromTheFilesNotFromAClaim()
	{
		byte[] pe = ProbePe();
		// append a certificate table: WIN_CERTIFICATE header (length, revision 0x0200, type 2) and a few bytes, and point the security directory at it
		int lfanew = BitConverter.ToInt32(pe, 0x3C);
		int dir4 = lfanew + 24 + 112 + 4 * 8;
		byte[] block = new byte[16];
		BitConverter.GetBytes(16).CopyTo(block, 0);
		BitConverter.GetBytes((ushort)0x0200).CopyTo(block, 4);
		BitConverter.GetBytes((ushort)2).CopyTo(block, 6);
		byte[] signed = pe.Concat(block).ToArray();
		BitConverter.GetBytes((uint)pe.Length).CopyTo(signed, dir4);
		BitConverter.GetBytes((uint)16).CopyTo(signed, dir4 + 4);
		var recs = PackageSigning.Inspect(new[] { new KeyValuePair<string, byte[]>("net48/Terra.Core.dll", signed), new KeyValuePair<string, byte[]>("net48/Terra.IO.dll", pe), new KeyValuePair<string, byte[]>("net48/System.Memory.dll", signed) });
		Assert.Equal(2, recs.Count);
		Assert.Equal(PackageSigning.Signed, recs.Single(r => r.Path == "net48/Terra.Core.dll").State);
		Assert.Equal(PackageSigning.Unsigned, recs.Single(r => r.Path == "net48/Terra.IO.dll").State);
		// the verifier script agrees on the same facts: it refuses the unsigned file and reads the block of the signed one, saying the block is not a signature of this content
		string verify = Script("scripts/signing/verify_authenticode.py");
		string f1 = Path.Combine(_dir, "unsigned.dll");
		File.WriteAllBytes(f1, pe);
		var r1 = RefPyEnv.Run(RefPyEnv.Python, new[] { "-I", verify, f1 }, 30);
		Assert.Equal(1, r1.code);
		Assert.Contains("no signature block", r1.output);
		string f2 = Path.Combine(_dir, "madeup.dll");
		File.WriteAllBytes(f2, signed);
		var r2 = RefPyEnv.Run(RefPyEnv.Python, new[] { "-I", verify, f2 }, 30);
		Assert.Equal(1, r2.code);
		Assert.Contains("signature check FAILED", r2.output);
		Assert.Equal(2, RefPyEnv.Run(RefPyEnv.Python, new[] { "-I", verify }, 30).code);
	}

	/// <summary>Java, keytool and the jsign jar (TERRA_JSIGN_JAR) sign real files with a throwaway self-signed certificate and a local timestamp server; this is the end-to-end test of the plumbing. Skipped, with the reason, when they are not there.</summary>
	[JsignFact]
	public void TheJsignRouteSignsDllRhpGhaAndExeWithAThrowawayCertificate()
	{
		var r = Bash(Script("scripts/test-signing.sh"), new Dictionary<string, string> { ["TERRA_JSIGN_JAR"] = Environment.GetEnvironmentVariable("TERRA_JSIGN_JAR") });
		_o.WriteLine(r.output);
		Assert.True(r.code == 0, r.output);
		Assert.Contains("SIGNING TEST PASSED", r.output);
	}
}
