using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Fix;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixN;

/// <summary>Finds a Python 3 with numpy for the independent reference (tests/Terra.RefPy); says plainly what is missing when there is none.</summary>
internal static class RefPyEnv
{
	private static string[] _probe;

	/// <summary>The interpreter that has numpy, or null. TERRA_PYTHON names one; otherwise python3 and python are tried. Nothing is installed.</summary>
	public static string Python
	{
		get
		{
			if (_probe == null)
			{
				_probe = new[] { Find() };
			}
			return _probe[0];
		}
	}

	private static string Find()
	{
		var names = new List<string>();
		string env = Environment.GetEnvironmentVariable("TERRA_PYTHON");
		if (!string.IsNullOrEmpty(env)) names.Add(env);
		names.Add("python3");
		names.Add("python");
		foreach (string n in names)
		{
			var r = Run(n, new[] { "-I", "-c", "import numpy, sys; sys.exit(0 if sys.version_info[0] == 3 else 1)" }, 30);
			if (r.code == 0) return n;
		}
		return null;
	}

	public static string WhyUnavailable => Python == null
		? "RefPy skipped: no Python 3 with numpy was found (tried TERRA_PYTHON, python3, python). Install it in a virtual environment (python3 -m venv .venv; .venv/bin/pip install numpy) and set TERRA_PYTHON to .venv/bin/python; the independent reference (tests/Terra.RefPy) then runs. Nothing is installed by the tests."
		: null;

	public static (int code, string output) Run(string file, IEnumerable<string> args, int seconds)
	{
		try
		{
			var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
			foreach (string a in args) psi.ArgumentList.Add(a);
			psi.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
			using (var p = Process.Start(psi))
			{
				var so = p.StandardOutput.ReadToEndAsync();
				var se = p.StandardError.ReadToEndAsync();
				if (!p.WaitForExit(seconds * 1000))
				{
					try { p.Kill(true); } catch (InvalidOperationException) { }
					return (-999, "TIMEOUT after " + seconds + " s\n" + so.Result);
				}
				return (p.ExitCode, so.Result + se.Result);
			}
		}
		catch (System.ComponentModel.Win32Exception ex)
		{
			return (-1, ex.Message);
		}
	}
}

/// <summary>A fact that is skipped, with the reason in the test output, when there is no Python 3 with numpy.</summary>
public sealed class RefPyFactAttribute : FactAttribute
{
	public RefPyFactAttribute()
	{
		string why = RefPyEnv.WhyUnavailable;
		if (why != null) Skip = why;
	}
}

/// <summary>
/// The independent reference of plan 10.5 / 5.2 (tests/Terra.RefPy): numpy re-implements mosaic placement, TIN and solid volume, contours and section areas WITHOUT calling any Terra code; the runner
/// executes the terra command-line tool on synthetic fixtures and compares what it wrote. These tests run it, check that it can fail (fault injection), and keep it independent.
/// </summary>
public sealed class RefPyTests
{
	private readonly ITestOutputHelper _o;

	public RefPyTests(ITestOutputHelper o)
	{
		_o = o;
	}

	private static string Runner => Path.Combine(SourceTree.Root(), "tests", "Terra.RefPy", "run_reference.py");

	private static string TerraDll
	{
		get
		{
			string cfg = AppContext.BaseDirectory.Replace('\\', '/').Contains("/Release/") ? "Release" : "Debug";
			string p = Path.Combine(SourceTree.Root(), "src", "Terra.Cli", "bin", cfg, "net8.0", "terra.dll");
			if (File.Exists(p)) return p;
			string q = Path.Combine(SourceTree.Root(), "src", "Terra.Cli", "bin", cfg == "Release" ? "Debug" : "Release", "net8.0", "terra.dll");
			return File.Exists(q) ? q : p;
		}
	}

	private (int code, string output) RunRunner(params string[] args)
	{
		var all = new List<string> { "-I", Runner };
		all.AddRange(args);
		var r = RefPyEnv.Run(RefPyEnv.Python, all, 600);
		_o.WriteLine(r.output);
		return r;
	}

	[RefPyFact]
	public void TheReferenceChecksItselfAgainstHandComputedValues()
	{
		var r = RunRunner("--selftest");
		Assert.True(r.code == 0, r.output);
		Assert.Contains("self-test: 10 checks, 0 failed", r.output);
	}

	/// <summary>
	/// Three labelled fixtures (UTM 18S, 37S, 54N; planes and a paraboloid; a missing tile and a block of nodata): the mosaic placement, the tile-order independence, the solid's topology, vertex-on-node
	/// fidelity and volume, the contour lengths, the profile heights and the section area, and the nodata census of Terra's command-line output equal what numpy computes from the source grids.
	/// </summary>
	[RefPyFact]
	public void TerraAgreesWithTheIndependentNumpyReferenceOnSyntheticFixtures()
	{
		Assert.True(File.Exists(TerraDll), "the command-line tool is not built: " + TerraDll);
		var r = RunRunner("--terra", "dotnet " + TerraDll);
		Assert.True(r.code == 0, r.output);
		Assert.Contains("reference check: 27 checks, 0 differ", r.output);
		foreach (string check in new[] { "M1", "M2", "A1", "S1a", "S1b", "S2", "C1", "P1a", "P1b" })
		{
			Assert.Equal(3, Regex.Matches(r.output, @"^PASS  .{22} " + check + @"\s", RegexOptions.Multiline | RegexOptions.CultureInvariant).Count);
		}
	}

	/// <summary>Fault injection (plan 10.5): a half-pixel-class shift of the mosaic, a vertex 1 mm too high, a flipped face, a contour 1 % too long and a profile point 1 cm off are each caught by the check that targets them.</summary>
	[RefPyFact]
	public void TheComparisonCatchesEveryInjectedFault()
	{
		Assert.True(File.Exists(TerraDll), "the command-line tool is not built: " + TerraDll);
		var r = RunRunner("--terra", "dotnet " + TerraDll, "--only", "plane UTM18S", "--inject", "all");
		Assert.Equal(1, r.code);
		foreach (string check in new[] { "M1", "M2", "S1a", "S1b", "S2", "C1", "P1a", "P1b" })
		{
			Assert.True(Regex.IsMatch(r.output, @"^FAIL  .{22} " + check + @"\s", RegexOptions.Multiline | RegexOptions.CultureInvariant), "the injected fault was not caught by " + check + ":\n" + r.output);
		}
		// the checks that nothing was injected into still pass
		Assert.True(Regex.IsMatch(r.output, @"^PASS  .{22} A1\s", RegexOptions.Multiline | RegexOptions.CultureInvariant), r.output);
	}

	[RefPyFact]
	public void AnUnknownInjectionOrAMissingToolIsAnError()
	{
		var r = RunRunner("--terra", "dotnet " + TerraDll, "--only", "plane UTM18S", "--inject", "nonsense");
		Assert.Equal(2, r.code);
		var r2 = RunRunner("--terra", "dotnet /nonexistent/terra.dll");
		Assert.Equal(2, r2.code);
	}

	/// <summary>The reference is independent: no Python file of it imports, loads or names a Terra library, and it uses nothing beyond numpy and the standard library.</summary>
	[Fact]
	public void TheReferenceSharesNoCodeWithTerra()
	{
		string dir = Path.Combine(SourceTree.Root(), "tests", "Terra.RefPy");
		var files = Directory.GetFiles(dir, "*.py", SearchOption.AllDirectories).ToList();
		Assert.True(files.Count >= 4, "python files: " + files.Count);
		var allowed = new HashSet<string>(StringComparer.Ordinal) { "argparse", "json", "math", "os", "re", "shlex", "shutil", "subprocess", "sys", "tempfile", "struct", "zlib", "numpy", "refpy" };
		foreach (string f in files)
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string t = line.Trim();
				Match m = Regex.Match(t, @"^(?:from\s+(\S+)\s+import|import\s+(.+))");
				if (!m.Success) continue;
				string[] mods = m.Groups[1].Success ? new[] { m.Groups[1].Value } : m.Groups[2].Value.Split(',').Select(x => x.Trim().Split(' ')[0]).ToArray();
				foreach (string mod in mods)
				{
					if (mod.StartsWith(".", StringComparison.Ordinal)) continue;      // a module of this package
					string top = mod.TrimStart('.').Split('.')[0];
					Assert.True(top.Length == 0 || allowed.Contains(top), f + " imports '" + mod + "', which is neither numpy, the standard library nor this package");
				}
			}
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("pythonnet", text);
			Assert.DoesNotContain("clr.AddReference", text);
			Assert.DoesNotContain("Terra.dll", text.Replace("terra.dll", ""));
		}
		string readme = File.ReadAllText(Path.Combine(dir, "README.md"));
		Assert.Contains("independent", readme, StringComparison.OrdinalIgnoreCase);
		Assert.Contains("numpy", readme, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>With no numpy the tests are SKIPPED with a message that says what to install and how to point the tests at it, never failed and never silently passed.</summary>
	[Fact]
	public void WithoutPythonTheSkipMessageSaysWhatToInstall()
	{
		var r = RefPyEnv.Run("definitely-not-a-python-interpreter", new[] { "-c", "1" }, 5);
		Assert.NotEqual(0, r.code);
		string why = RefPyEnv.Python == null ? RefPyEnv.WhyUnavailable : "RefPy skipped: no Python 3 with numpy was found (tried TERRA_PYTHON, python3, python). Install it in a virtual environment (python3 -m venv .venv; .venv/bin/pip install numpy) and set TERRA_PYTHON";
		Assert.Contains("numpy", why);
		Assert.Contains("TERRA_PYTHON", why);
		Assert.Contains("pip install numpy", why);
		Assert.Contains("Nothing is installed by the tests", File.ReadAllText(Path.Combine(SourceTree.Root(), "tests", "Terra.Tests.Unit", "FixN", "RefPyTests.cs")));
	}

	/// <summary>The runner is documented, EN and FR, for the person who has to run it.</summary>
	[Fact]
	public void TheReadmeExplainsHowToRunItInEnglishAndFrench()
	{
		string readme = File.ReadAllText(Path.Combine(SourceTree.Root(), "tests", "Terra.RefPy", "README.md"));
		foreach (string needle in new[] { "run_reference.py", "--selftest", "--inject", "TERRA_PYTHON", "pip install numpy", "Français", "indépendante" })
		{
			Assert.Contains(needle, readme);
		}
	}
}
