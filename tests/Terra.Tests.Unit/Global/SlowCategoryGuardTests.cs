using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// Rule S-3 of the operating plan: the estimate-accuracy classes carry <c>[Trait("Category","Slow")]</c> so that everyday runs (<c>--filter "Category!=Slow"</c>) skip them, and the release gate
/// (the final passes, the net48 run, the package and release scripts) runs them with NO category filter. Two guards keep that true: (1) no script of the release gate may filter Slow tests out,
/// and the everyday preflight must; (2) the set of Slow tests cannot grow past a stated limit without a deliberate edit of that limit here, and the two named classes cannot lose the tag.
/// </summary>
public class SlowCategoryGuardTests
{
	/// <summary>The most tests that may carry the Slow category. Raising it is a deliberate edit that needs a reason in docs/FIXAE.md.</summary>
	internal const int MaxSlowTests = 14;

	/// <summary>Classes that must stay Slow (the estimate-accuracy classes, docs/ACCEPTANCE_THRESHOLDS.md).</summary>
	private static readonly string[] MustBeSlow = { "Terra.Tests.FixN.AcceptanceThresholdTests", "Terra.Tests.RenderTests.RenderTimingTests" };

	/// <summary>Scripts of the repository that are part of the release gate or of the package build: none may skip Slow tests.</summary>
	private static readonly string[] GateScriptsInRepo =
	{
		"scripts/package.sh", "scripts/package.ps1", "scripts/test-net48.sh", "scripts/regen_differential.sh", "scripts/repro-check.sh", "scripts/test-workflow.sh", "scripts/test-signing.sh",
	};

	/// <summary>Scripts that only exist on the build machine (the coordinator's verification passes): checked when present. TERRA_GATE_SCRIPTS (path-separated) replaces the default list.</summary>
	private static IEnumerable<string> GateScriptsOutsideRepo()
	{
		string env = Environment.GetEnvironmentVariable("TERRA_GATE_SCRIPTS");
		string[] list = string.IsNullOrWhiteSpace(env)
			? new[] { "/home/user/verify/round.sh", "/home/user/verify/all.sh", "/home/user/ops/verify_pass.sh" }
			: env.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
		return list.Where(File.Exists);
	}

	private static IEnumerable<string> WorkflowFiles()
	{
		string dir = Repo.Full(".github/workflows");
		return Directory.Exists(dir) ? Directory.GetFiles(dir).OrderBy(p => p, StringComparer.Ordinal) : Enumerable.Empty<string>();
	}

	/// <summary>The lines of a script that filter Slow tests out (comment lines are not commands and are left alone).</summary>
	internal static IEnumerable<string> SlowFilterLines(string script)
	{
		foreach (string raw in script.Split('\n'))
		{
			string line = raw.Trim();
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("::", StringComparison.Ordinal) || line.StartsWith("REM ", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (System.Text.RegularExpressions.Regex.IsMatch(line, @"Category\s*(!=|!~)\s*['""]?Slow", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
			{
				yield return line;
			}
		}
	}

	private static bool HasSlowTrait(IEnumerable<CustomAttributeData> attributes)
	{
		return attributes.Any(a => a.AttributeType.Name == "TraitAttribute" && a.ConstructorArguments.Count == 2
			&& string.Equals(a.ConstructorArguments[0].Value as string, "Category", StringComparison.Ordinal) && string.Equals(a.ConstructorArguments[1].Value as string, "Slow", StringComparison.Ordinal));
	}

	/// <summary>Every test method (Fact or Theory, a Theory counts once however many rows it has) of the given types whose method or class carries Category=Slow.</summary>
	internal static List<string> SlowTests(IEnumerable<Type> types)
	{
		List<string> found = new List<string>();
		foreach (Type t in types)
		{
			bool classSlow = HasSlowTrait(t.GetCustomAttributesData());
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
			{
				if (!m.GetCustomAttributes(true).Any(a => a is FactAttribute || a is SampleTestAttribute))
				{
					continue;
				}
				if (classSlow || HasSlowTrait(m.GetCustomAttributesData()))
				{
					found.Add(t.FullName + "." + m.Name);
				}
			}
		}
		return found;
	}

	private static IEnumerable<Type> RealTestTypes()
	{
		return typeof(SlowCategoryGuardTests).Assembly.GetTypes().Where(t => t.DeclaringType != typeof(SlowCategoryGuardTests));
	}

	// ------------------------------------------------------------------------------------------------ the release gate never filters Slow tests out

	[Fact]
	public void NoScriptOfTheReleaseGateFiltersSlowTestsOut()
	{
		List<string> bad = new List<string>();
		foreach (string rel in GateScriptsInRepo)
		{
			Assert.True(Repo.Exists(rel), "gate script missing: " + rel);
			bad.AddRange(SlowFilterLines(Repo.Read(rel)).Select(l => rel + ": " + l));
		}
		foreach (string path in WorkflowFiles().Concat(GateScriptsOutsideRepo()))
		{
			bad.AddRange(SlowFilterLines(File.ReadAllText(path)).Select(l => Path.GetFileName(path) + ": " + l));
		}
		Assert.True(bad.Count == 0, "the release gate must run every test (rule S-3); these lines filter the Slow category out:\n" + string.Join("\n", bad));
	}

	[Fact]
	public void TheEverydayPreflightSkipsSlowTests()
	{
		Assert.True(Repo.Exists("scripts/preflight.sh"), "scripts/preflight.sh is missing");
		string script = Repo.Read("scripts/preflight.sh");
		Assert.True(SlowFilterLines(script).Any(), "scripts/preflight.sh (tier T1) must run its tests with --filter \"Category!=Slow\"");
		Assert.Contains("dotnet test", script);
	}

	[Fact]
	public void TheDetectorOfTheSlowFilterSeesTheWaysOfWritingIt()
	{
		Assert.Single(SlowFilterLines("dotnet test x --filter \"Category!=Slow\" --no-build"));
		Assert.Single(SlowFilterLines("dotnet test x --filter \"FullyQualifiedName~Global&Category != Slow\""));
		Assert.Single(SlowFilterLines("dotnet test x --filter 'category!=slow'"));
		Assert.Single(SlowFilterLines("  dotnet test x --filter Category!~Slow"));
		Assert.Empty(SlowFilterLines("# the everyday run uses --filter \"Category!=Slow\"\ndotnet test x --no-build\n"));
		Assert.Empty(SlowFilterLines("dotnet test x --filter \"Category=Slow\""));
		Assert.Empty(SlowFilterLines("dotnet test x --filter \"Category!=Flaky\""));
	}

	// ------------------------------------------------------------------------------------------------ the Slow set is small and stays named

	[Fact]
	public void TheNumberOfSlowTestsStaysWithinTheStatedLimit()
	{
		List<string> slow = SlowTests(RealTestTypes());
		Assert.True(slow.Count <= MaxSlowTests, slow.Count + " tests carry Category=Slow, the limit is " + MaxSlowTests + " (docs/FIXAE.md). Raise the limit only with a reason there:\n" + string.Join("\n", slow));
	}

	[Fact]
	public void TheEstimateAccuracyClassesAreSlow()
	{
		List<string> slow = SlowTests(RealTestTypes());
		foreach (string cls in MustBeSlow)
		{
			Assert.True(slow.Any(s => s.StartsWith(cls + ".", StringComparison.Ordinal)), cls + " must carry [Trait(\"Category\", \"Slow\")] (rule S-3)");
		}
	}

	[Fact]
	public void TheCounterOfSlowTestsCountsClassesMethodsAndLeavesTheRestAlone()
	{
		List<string> slow = SlowTests(new[] { typeof(SampleSlowClass), typeof(SampleSlowMethod), typeof(SampleFast) });
		Assert.Equal(3, slow.Count);
		Assert.Contains(slow, s => s.EndsWith("SampleSlowMethod.B", StringComparison.Ordinal));
		Assert.DoesNotContain(slow, s => s.EndsWith("SampleSlowMethod.A", StringComparison.Ordinal));
		Assert.DoesNotContain(slow, s => s.Contains("SampleFast"));
	}

	// private nested classes are not discovered by xunit and are left out of the real count (RealTestTypes); the analyzer rule for public test classes does not apply to them
#pragma warning disable xUnit1000
	/// <summary>Stands for [Fact] in the samples below, so that the samples are not tests of the suite (the traceability gate counts every public Fact).</summary>
	private sealed class SampleTestAttribute : Attribute
	{
	}

	[Trait("Category", "Slow")]
	private sealed class SampleSlowClass
	{
		[SampleTest] public void A() { }

		[SampleTest] public void B(int x) { }
	}

	private sealed class SampleSlowMethod
	{
		[SampleTest] public void A() { }

		[SampleTest, Trait("Category", "Slow")] public void B() { }
	}

	private sealed class SampleFast
	{
		[SampleTest] public void A() { }
	}
#pragma warning restore xUnit1000
}
