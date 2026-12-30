using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Terra.Tests.FixF;
using Xunit;

namespace Terra.Tests.FixN;

/// <summary>Tests of plan features that had no direct test: the headless self-test (Q-09) and the known-answer library (Q-10), run through the command line in this process.</summary>
[Xunit.Collection("Localization")]
public sealed class PlanCoverageTests
{
	/// <summary>Plan Q-09: `terra selftest` builds the plane, the paraboloid, the sinusoid and the saddle, exact and adaptive, and checks heights, topology (Euler 2) and volume against the analytic value; it passes and says so.</summary>
	[Fact]
	public void TheBuiltInSelfTestPassesOnThePlansAnalyticSurfaces()
	{
		(int code, string output, string error) = TestKit.RunTerra("selftest");
		Assert.True(code == 0, output + error);
		Assert.Contains("SELF-TEST PASSED", output);
		foreach (string surface in new[] { "plane", "paraboloid", "sinusoid", "saddle" })
		{
			Assert.Contains(surface, output, StringComparison.OrdinalIgnoreCase);
		}
		Assert.DoesNotContain("FAIL", output.Replace("SELF-TEST PASSED", ""), StringComparison.Ordinal);
	}

	/// <summary>Plan Q-10: the known-answer library checks analytic surfaces whose heights and volumes are known in closed form; every line passes.</summary>
	[Fact]
	public void TheKnownAnswerLibraryPassesOnItsAnalyticSurfaces()
	{
		(int code, string output, string error) = TestKit.RunTerra("known-answer");
		Assert.True(code == 0, output + error);
		Assert.Contains("PASS", output);
		Assert.DoesNotContain("FAIL", output, StringComparison.Ordinal);
		int lines = Regex.Matches(output, @"\bPASS\b", RegexOptions.CultureInvariant).Count;
		Assert.True(lines >= 4, lines.ToString(CultureInfo.InvariantCulture) + " PASS lines");
	}
}
