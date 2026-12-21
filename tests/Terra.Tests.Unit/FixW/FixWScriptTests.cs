using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Terra.Tests.FixN;
using Xunit;

namespace Terra.Tests.FixW;

/// <summary>
/// The package scripts of fix round W (they run with bash and Python 3 only): the address a release may carry, the zip and the checksums made with Python so that neither `zip`, `unzip` nor `sha256sum` is needed,
/// the search for a real Python (not the Microsoft Store stub), passwords that stay off command lines, the signtool command line, and the dry run.
/// </summary>
public sealed class FixWScriptTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-ws-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public FixWScriptTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		WKit.Delete(_dir);
	}

	private static string Script(string rel) => SourceTree.Path_(rel);

	internal static (int code, string output) Run(string file, IEnumerable<string> args, Dictionary<string, string> env = null, IEnumerable<string> removeEnv = null, string cwd = null, int seconds = 120)
	{
		var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = cwd ?? SourceTree.Root() };
		foreach (string a in args) psi.ArgumentList.Add(a);
		foreach (string k in new[] { "TERRA_SIGN_ROUTE", "TERRA_SIGN_CMD", "TERRA_VERIFY_CMD", "TERRA_MANIFEST_URL", "TERRA_SIGN_TIMESTAMP_URL", "TERRA_SIGN_KEYSTORE", "TERRA_SIGN_STOREPASS", "TERRA_SIGN_KEYPASS", "TERRA_SIGN_JSIGN", "TERRA_SIGN_STORETYPE", "TERRA_SIGN_ALIAS", "TERRA_SIGN_PFX", "TERRA_SIGN_PFX_PASSWORD", "TERRA_SIGN_THUMBPRINT", "TERRA_SIGNTOOL", "AZURE_TENANT_ID", "AZURE_CLIENT_ID", "AZURE_CLIENT_SECRET", "AZURE_AUTHORITY_HOST" })
		{
			psi.Environment.Remove(k);
		}
		if (removeEnv != null)
		{
			foreach (string k in removeEnv) psi.Environment.Remove(k);
		}
		if (env != null)
		{
			foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;
		}
		try
		{
			using (var p = Process.Start(psi))
			{
				var so = p.StandardOutput.ReadToEndAsync();
				var se = p.StandardError.ReadToEndAsync();
				if (!p.WaitForExit(seconds * 1000))
				{
					try { p.Kill(true); } catch (InvalidOperationException) { }
					return (-999, "TIMEOUT\n" + so.Result);
				}
				return (p.ExitCode, so.Result + se.Result);
			}
		}
		catch (System.ComponentModel.Win32Exception ex)
		{
			// the program does not exist on this computer
			return (-1, ex.Message);
		}
	}

	private (int code, string output) PkgTool(params string[] args) => Run("python3", new[] { "-I", Script("scripts/pkgtools.py") }.Concat(args), null);

	// ------------------------------------------------------------------ the release address

	[BashFact]
	public void TheReleaseAddressRule_RefusesWhatTheReviewFound_AndAcceptsARealProjectPage()
	{
		string[] bad =
		{
			"https://EXAMPLE.invalid/tb", "https://", "https://Localhost:8080/x", "https://192.168.1.5/x", "https://my host/x", "HTTPS://Example.COM/x", "https://user:secret@host.org/x", "https://[::1]/x",
			"http://good.org/x", "https://good/x", "https://project.test/x", "https://a.localhost/x", "https://printer.local/", "https://-bad.org/x", "https://good.org:99999/", "https://example.com./x", "https://sub.example.org/x",
			"https://127.0.0.1/x", "https://10.0.0.1/x", "https://host.internal/x", "ftp://host.org/x", "", "https://good.o/x", "https://good.123/x"
		};
		foreach (string url in bad)
		{
			var r = PkgTool("release-url", url);
			Assert.True(r.code == 65, "'" + url + "' was accepted: " + r.output);
			Assert.Contains("Nothing was built", r.output);
		}
		foreach (string url in new[] { "https://github.com/owner/terrain-builder", "https://terrain.example-studio.org/page", "https://Projects.Uni-Bern.ch/terra?x=1", "https://xn--bcher-kva.de/", "https://a.b.c.co/p" })
		{
			var r = PkgTool("release-url", url);
			Assert.True(r.code == 0, "'" + url + "' was refused: " + r.output);
		}
	}

	[BashFact]
	public void PackageSh_StopsBeforeAnyBuild_ForTheAddressesTheReviewFoundAccepted()
	{
		foreach (string url in new[] { "https://EXAMPLE.invalid/tb", "https://", "https://Localhost:8080/x", "https://192.168.1.5/x", "https://my host/x" })
		{
			var r = Run("bash", new[] { Script("scripts/package.sh"), "--release", "--manifest-url", url });
			Assert.True(r.code == 65, url + ": " + r.code + " " + r.output);
			Assert.Contains("Nothing was built", r.output);
		}
	}

	// ------------------------------------------------------------------ zip and checksums without zip, unzip or sha256sum

	private string MakeFolder(string name)
	{
		string root = Path.Combine(_dir, "dist");
		string folder = Path.Combine(root, name);
		Directory.CreateDirectory(Path.Combine(folder, "docs"));
		Directory.CreateDirectory(Path.Combine(folder, "cli"));
		File.WriteAllText(Path.Combine(folder, "terra"), "#!/bin/sh\necho hi\n");
		File.WriteAllText(Path.Combine(folder, "README.md"), "readme é\n");
		File.WriteAllBytes(Path.Combine(folder, "cli", "terra.dll"), new byte[] { 77, 90, 1, 2, 3 });
		File.WriteAllText(Path.Combine(folder, "docs", "Guide é.md"), "guide\n");
		return root;
	}

	[Py3Fact]
	public void TheZipIsTheSameBytesEveryRun_KeepsTheExecutableBitOfTerra_AndIsCheckedWithoutUnzip()
	{
		string root = MakeFolder("Pkg-offline");
		string folder = Path.Combine(root, "Pkg-offline");
		Assert.Equal(0, PkgTool("sums", folder).code);
		string sums = File.ReadAllText(Path.Combine(folder, "SHA256SUMS.txt"));
		Assert.Matches(@"^[0-9a-f]{64}  \./README\.md\n", sums.Split('\n').First(l => l.Contains("README.md")) + "\n");
		Assert.DoesNotContain("SHA256SUMS.txt", sums);
		Assert.Equal(4, sums.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
		string z1 = Path.Combine(root, "a.zip"), z2 = Path.Combine(root, "b.zip");
		Assert.Equal(0, PkgTool("zip", root, "Pkg-offline", z1).code);
		// other modification times and another creation order must not change one byte
		foreach (string f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.SetLastWriteTimeUtc(f, new DateTime(2031, 5, 5, 1, 2, 3, DateTimeKind.Utc));
		Assert.Equal(0, PkgTool("zip", root, "Pkg-offline", z2).code);
		Assert.Equal(File.ReadAllBytes(z1), File.ReadAllBytes(z2));
		using (var z = System.IO.Compression.ZipFile.OpenRead(z1))
		{
			Assert.All(z.Entries, e => Assert.StartsWith("Pkg-offline/", e.FullName));
			Assert.All(z.Entries, e => Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0), e.LastWriteTime.DateTime));
			var names = z.Entries.Select(e => e.FullName).ToList();
			Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal).ToList(), names);
		}
		var ok = PkgTool("check-zip", z1, "Pkg-offline");
		Assert.True(ok.code == 0, ok.output);
		Assert.Contains("5 files that match their checksums", ok.output);
		// the executable bit of the shell launcher survives (the zip's own attribute field, read independently)
		var attr = Run("python3", new[] { "-I", "-c", "import zipfile,sys; z=zipfile.ZipFile(sys.argv[1]); print(oct(z.getinfo('Pkg-offline/terra').external_attr >> 16)); print(oct(z.getinfo('Pkg-offline/README.md').external_attr >> 16))", z1 });
		Assert.Equal(new[] { "0o100755", "0o100644" }, attr.output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
	}

	[Py3Fact]
	public void ACheckOfTheZipAndOfTheListOfChecksums_FindsEveryMutation()
	{
		string root = MakeFolder("Pkg-offline");
		string folder = Path.Combine(root, "Pkg-offline");
		PkgTool("sums", folder);
		string good = Path.Combine(root, "good.zip");
		PkgTool("zip", root, "Pkg-offline", good);
		string mutate = "import zipfile,sys\n" +
			"src,dst,mode=sys.argv[1:4]\n" +
			"zin=zipfile.ZipFile(src); zout=zipfile.ZipFile(dst,'w',zipfile.ZIP_DEFLATED)\n" +
			"for i in zin.infolist():\n" +
			"    d=zin.read(i)\n" +
			"    if mode=='content' and i.filename.endswith('README.md'): d=d+b'x'\n" +
			"    if mode=='noexec' and i.filename.endswith('/terra'): i.external_attr=0o100644<<16\n" +
			"    if mode=='nosums' and i.filename.endswith('SHA256SUMS.txt'): continue\n" +
			"    if mode=='missing' and i.filename.endswith('terra.dll'): continue\n" +
			"    zout.writestr(i,d)\n" +
			"if mode=='extra': zout.writestr('Pkg-offline/extra.txt',b'x')\n" +
			"if mode=='outside': zout.writestr('Other/extra.txt',b'x')\n" +
			"zout.close()\n";
		string script = Path.Combine(_dir, "mutate.py");
		File.WriteAllText(script, mutate);
		foreach (var (mode, text) in new[] { ("content", "README.md does not match"), ("noexec", "executable bit"), ("nosums", "SHA256SUMS.txt is not in the zip"), ("missing", "listed in SHA256SUMS.txt and not in the zip"), ("extra", "not in SHA256SUMS.txt"), ("outside", "not inside Pkg-offline/") })
		{
			string bad = Path.Combine(root, mode + ".zip");
			Assert.Equal(0, Run("python3", new[] { "-I", script, good, bad, mode }).code);
			var r = PkgTool("check-zip", bad, "Pkg-offline");
			Assert.True(r.code == 1, mode + ": " + r.output);
			Assert.Contains(text, r.output);
		}
		// dist/SHA256SUMS: written, checked, and a changed file found
		Assert.Equal(0, PkgTool("dist-sums", root, "good.zip", "Pkg-offline/SHA256SUMS.txt").code);
		Assert.Equal(0, PkgTool("check-dist-sums", root).code);
		File.AppendAllText(Path.Combine(folder, "SHA256SUMS.txt"), "\n");
		var changed = PkgTool("check-dist-sums", root);
		Assert.Equal(1, changed.code);
		Assert.Contains("Pkg-offline/SHA256SUMS.txt does not match", changed.output);
	}

	[Fact]
	public void PackageSh_UsesNeitherZipNorUnzipNorSha256sumNorTouch()
	{
		string code = string.Join("\n", SourceTree.Read("scripts/package.sh").Split('\n').Where(l => !l.TrimStart().StartsWith("#", StringComparison.Ordinal)));
		foreach (string banned in new[] { "unzip", "zip -", "| zip", "sha256sum", "xargs", "touch " })
		{
			Assert.DoesNotContain(banned, code);
		}
		Assert.Contains("pytool zip dist", code);
		Assert.Contains("pytool sums", code);
		Assert.Contains("pytool check-zip", code);
		Assert.Contains("find_python", code);
		Assert.Contains(".NET 8 SDK", SourceTree.Read("scripts/package.sh"));
	}

	// ------------------------------------------------------------------ Python, and the Microsoft Store stub

	[BashFact]
	public void TheSearchForPython_SkipsTheStoreStub_AndStopsWithAPlainMessageWhenThereIsNone()
	{
		// a PATH that holds only the few tools the script needs before it looks for Python, and a stub that behaves like the Microsoft Store's python3
		string bin = Path.Combine(_dir, "bin");
		Directory.CreateDirectory(bin);
		foreach (string tool in new[] { "bash", "dirname", "env", "cat", "sed", "head", "grep", "uname" })
		{
			string real = Run("bash", new[] { "-c", "command -v " + tool }).output.Trim();
			Assert.NotEqual("", real);
			Run("ln", new[] { "-s", real, Path.Combine(bin, tool) });
		}
		string stub = Path.Combine(bin, "python3");
		File.WriteAllText(stub, "#!/bin/sh\necho 'Python was not found; run without arguments to install from the Microsoft Store' >&2\nexit 49\n");
		Run("chmod", new[] { "755", stub });
		string realPython = Run("bash", new[] { "-c", "command -v python3" }).output.Trim();
		// 1. a stub called python3 and a real python called python: the real one is chosen
		Run("ln", new[] { "-s", realPython, Path.Combine(bin, "python") });
		var found = Run("bash", new[] { "-c", "source scripts/lib/find_python.sh; find_python && echo \"$PY\"" }, new Dictionary<string, string> { ["PATH"] = bin });
		Assert.Equal("python", found.output.Trim());
		// 2. only the stub: nothing is found, and package.sh says what to install before it builds anything
		File.Delete(Path.Combine(bin, "python"));
		var none = Run(Path.Combine(bin, "bash"), new[] { Script("scripts/package.sh"), "--check-signing" }, new Dictionary<string, string> { ["PATH"] = bin });
		Assert.Equal(66, none.code);
		Assert.Contains("Python 3.8 or newer was not found", none.output);
		Assert.Contains("https://www.python.org/downloads/", none.output);
		Assert.Contains("Microsoft Store", none.output);
	}

	// ------------------------------------------------------------------ passwords off the command line, signtool, the dry run

	[BashFact]
	public void TheJsignRoute_GivesPasswordsThroughTheEnvironment_NeverOnTheCommandLine()
	{
		string log = Path.Combine(_dir, "jsign.log"), envlog = Path.Combine(_dir, "jsign.env");
		string fake = Path.Combine(_dir, "fakejsign");
		File.WriteAllText(fake, "#!/bin/sh\necho \"$@\" > \"" + log + "\"\nprintf '%s|%s' \"$TERRA_SIGN_STOREPASS\" \"$TERRA_SIGN_KEYPASS\" > \"" + envlog + "\"\nexit 1\n");
		Run("chmod", new[] { "755", fake });
		var env = new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "jsign", ["TERRA_SIGN_JSIGN"] = fake, ["TERRA_SIGN_KEYSTORE"] = "k.p12", ["TERRA_SIGN_STOREPASS"] = "STORE-SECRET-123", ["TERRA_SIGN_KEYPASS"] = "KEY-SECRET-456", ["TERRA_SIGN_ALIAS"] = "al" };
		var r = Run("bash", new[] { Script("scripts/sign_binaries.sh"), "--check" }, env);
		Assert.Equal(1, r.code);
		string cmdline = File.ReadAllText(log);
		Assert.Contains("--storepass env:TERRA_SIGN_STOREPASS", cmdline);
		Assert.Contains("--keypass env:TERRA_SIGN_KEYPASS", cmdline);
		Assert.DoesNotContain("STORE-SECRET-123", cmdline);
		Assert.DoesNotContain("KEY-SECRET-456", cmdline);
		Assert.Equal("STORE-SECRET-123|KEY-SECRET-456", File.ReadAllText(envlog));
		Assert.DoesNotContain("SECRET", r.output);
		var print = Run("bash", new[] { Script("scripts/sign_binaries.sh"), "--print" }, env);
		Assert.Contains("--storepass env:TERRA_SIGN_STOREPASS", print.output);
		Assert.DoesNotContain("SECRET-", print.output);
	}

	[BashFact]
	public void TheSigntoolRoute_RunsTheDocumentedCommandLine_WithTheToolFoundByName()
	{
		string log = Path.Combine(_dir, "signtool.log");
		string bin = Path.Combine(_dir, "bin2");
		Directory.CreateDirectory(bin);
		string fake = Path.Combine(bin, "signtool");
		File.WriteAllText(fake, "#!/bin/sh\nfor a in \"$@\"; do printf '%s\\n' \"$a\"; done > \"" + log + "\"\nexit 1\n");
		Run("chmod", new[] { "755", fake });
		string path = bin + ":" + Environment.GetEnvironmentVariable("PATH");
		var pfx = Run("bash", new[] { Script("scripts/sign_binaries.sh"), "--check" }, new Dictionary<string, string> { ["PATH"] = path, ["TERRA_SIGN_ROUTE"] = "signtool", ["TERRA_SIGN_PFX"] = "C:\\keys\\t.pfx", ["TERRA_SIGN_PFX_PASSWORD"] = "pw" });
		Assert.Equal(1, pfx.code);
		var args = File.ReadAllLines(log).ToList();
		Assert.Equal(new[] { "sign", "/fd", "SHA256", "/tr", "http://timestamp.digicert.com", "/td", "SHA256", "/f", "C:\\keys\\t.pfx", "/p", "pw" }, args.Take(11).ToArray());
		Assert.EndsWith(".dll", args[11]);
		Assert.Equal(12, args.Count);
		var thumb = Run("bash", new[] { Script("scripts/sign_binaries.sh"), "--check" }, new Dictionary<string, string> { ["PATH"] = path, ["TERRA_SIGN_ROUTE"] = "signtool", ["TERRA_SIGN_THUMBPRINT"] = "AB12CD" });
		Assert.Equal(1, thumb.code);
		Assert.Equal(new[] { "sign", "/fd", "SHA256", "/tr", "http://timestamp.digicert.com", "/td", "SHA256", "/sha1", "AB12CD" }, File.ReadAllLines(log).Take(9).ToArray());
		// the tool named in TERRA_SIGNTOOL wins over the PATH
		string other = Path.Combine(_dir, "othertool");
		File.WriteAllText(other, "#!/bin/sh\necho OTHER > \"" + log + "\"\nexit 1\n");
		Run("chmod", new[] { "755", other });
		Run("bash", new[] { Script("scripts/sign_binaries.sh"), "--check" }, new Dictionary<string, string> { ["PATH"] = path, ["TERRA_SIGN_ROUTE"] = "signtool", ["TERRA_SIGNTOOL"] = other });
		Assert.Equal("OTHER", File.ReadAllText(log).Trim());
		string sh = SourceTree.Read("scripts/sign_binaries.sh");
		Assert.Contains("cannot work inside WSL", sh);
		Assert.Contains("MSYS2_ARG_CONV_EXCL='*'", sh);
		Assert.Contains("cygpath -w", sh);
	}

	[BashFact]
	public void TheDryRunOnItsOwn_StopsBeforeAnyBuild_AndSaysWhatIsMissing()
	{
		var none = Run("bash", new[] { Script("scripts/package.sh"), "--check-signing" });
		Assert.Equal(3, none.code);
		Assert.Contains("no signing is configured", none.output);
		var broken = Run("bash", new[] { Script("scripts/package.sh"), "--check-signing" }, new Dictionary<string, string> { ["TERRA_SIGN_CMD"] = "false" });
		Assert.Equal(1, broken.code);
		Assert.Contains("the signing command did not work on a throwaway file", broken.output);
		var missing = Run("bash", new[] { Script("scripts/package.sh"), "--check-signing" }, new Dictionary<string, string> { ["TERRA_SIGN_ROUTE"] = "jsign" });
		Assert.NotEqual(0, missing.code);
		Assert.Contains("TERRA_SIGN_KEYSTORE TERRA_SIGN_STOREPASS", missing.output);
		Assert.True(Directory.Exists(Script("scripts")) && !Directory.Exists(Script("dist")), "the dry run must not build");
	}

	// ------------------------------------------------------------------ Azure token, against a local stand-in

	[BashFact]
	public void TheAzureTokenRequest_SendsTheFormFields_ReadsTheToken_AndRefusesWhatIsWrong()
	{
		string dummy = Path.Combine(_dir, "dummy.bin");
		File.WriteAllBytes(dummy, new byte[] { 1, 2, 3 });
		var psi = new ProcessStartInfo("python3") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
		int port;
		using (var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
		{
			l.Start();
			port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
			l.Stop();
		}
		foreach (string a in new[] { "-I", SourceTree.Path_("tests/signing/fake_azure.py"), port.ToString(), dummy, dummy, Path.Combine(_dir, "fake.log") }) psi.ArgumentList.Add(a);
		using (var server = Process.Start(psi))
		{
			try
			{
				for (int i = 0; i < 50; i++)
				{
					try { using (var c = new System.Net.Sockets.TcpClient()) { c.Connect(System.Net.IPAddress.Loopback, port); break; } } catch (System.Net.Sockets.SocketException) { System.Threading.Thread.Sleep(100); }
				}
				var env = new Dictionary<string, string> { ["AZURE_TENANT_ID"] = "tenant-1", ["AZURE_CLIENT_ID"] = "client-1", ["AZURE_CLIENT_SECRET"] = "very-secret-value", ["AZURE_AUTHORITY_HOST"] = "http://127.0.0.1:" + port, ["AZURE_TOKEN_SCOPE"] = "https://vault.azure.net/.default" };
				var ok = Run("python3", new[] { "-I", Script("scripts/signing/azure_token.py") }, env);
				Assert.Equal("fake-token-tenant-1", ok.output);
				Assert.Contains("scope=https://vault.azure.net/.default", File.ReadAllText(Path.Combine(_dir, "fake.log")));
				Assert.DoesNotContain("very-secret-value", File.ReadAllText(Path.Combine(_dir, "fake.log")));
				env["AZURE_CLIENT_SECRET"] = "wrong-secret";
				var wrong = Run("python3", new[] { "-I", Script("scripts/signing/azure_token.py") }, env);
				Assert.Equal(1, wrong.code);
				Assert.Contains("Azure refused the sign-in", wrong.output);
				Assert.DoesNotContain("wrong-secret", wrong.output);
				env["AZURE_CLIENT_SECRET"] = "";
				Assert.Contains("AZURE_CLIENT_SECRET", Run("python3", new[] { "-I", Script("scripts/signing/azure_token.py") }, env).output);
				env["AZURE_CLIENT_SECRET"] = "x";
				env["AZURE_AUTHORITY_HOST"] = "http://login.example.org";
				var plain = Run("python3", new[] { "-I", Script("scripts/signing/azure_token.py") }, env);
				Assert.Equal(1, plain.code);
				Assert.Contains("must be https", plain.output);
				env["AZURE_AUTHORITY_HOST"] = "http://127.0.0.1:" + port;
				env["AZURE_TENANT_ID"] = "../../etc";
				Assert.Equal(1, Run("python3", new[] { "-I", Script("scripts/signing/azure_token.py") }, env).code);
			}
			finally
			{
				try { server.Kill(true); } catch (InvalidOperationException) { }
			}
		}
	}

	// ------------------------------------------------------------------ the end-to-end signing and workflow tests (need Java and the jsign jar)

	[JsignFact]
	public void TheEndToEndSigningTest_NowAlsoCoversAThrowawayAuthority_AndTheArtifactSigningRouteAgainstAStandIn()
	{
		var r = Run("bash", new[] { Script("scripts/test-signing.sh") }, new Dictionary<string, string> { ["TERRA_JSIGN_JAR"] = Environment.GetEnvironmentVariable("TERRA_JSIGN_JAR") }, seconds: 300);
		Assert.True(r.code == 0, r.output);
		Assert.Contains("B passed", r.output);
		Assert.Contains("C passed", r.output);
		Assert.Contains("D passed", r.output);
		Assert.Contains("SIGNING TEST PASSED", r.output);
	}

	[WorkflowFact]
	public void TheShellStepsOfTheWorkflow_RunInSixScenarios_WithoutLeakingASecret()
	{
		var r = Run("bash", new[] { Script("scripts/test-workflow.sh") }, new Dictionary<string, string> { ["TERRA_JSIGN_JAR"] = Environment.GetEnvironmentVariable("TERRA_JSIGN_JAR") }, seconds: 300);
		Assert.True(r.code == 0, r.output);
		Assert.Contains("WORKFLOW STEPS TEST PASSED", r.output);
	}
}

/// <summary>The end-to-end test of the workflow's shell steps: everything the signing test needs, and PyYAML for the stand-in runner (pip install pyyaml).</summary>
public sealed class WorkflowFactAttribute : FactAttribute
{
	public WorkflowFactAttribute()
	{
		string why = new JsignFactAttribute().Skip;
		if (why != null)
		{
			Skip = why;
		}
		else if (RefPyEnv.Run("python3", new[] { "-I", "-c", "import yaml" }, 30).code != 0)
		{
			Skip = "skipped: PyYAML is needed for tests/signing/run_workflow.py (pip install pyyaml)";
		}
	}
}
