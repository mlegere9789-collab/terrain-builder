using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Intent;

public class IntentDevSetTests2
{
	private readonly ITestOutputHelper _out;

	public IntentDevSetTests2(ITestOutputHelper output)
	{
		_out = output;
	}

	[Fact]
	public void The_dev_sets_pass_completely_and_no_plan_is_confidently_wrong()
	{
		IntentEngine engine = new IntentEngine();
		List<EvalResult> all = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_en.txt", "en"), engine).Concat(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fr.txt", "fr"), engine)).ToList();
		string report = IntentEval.Summary("DEV", all, true);
		_out.WriteLine(report);
		Assert.True(all.Count >= 350, "dev phrases: " + all.Count);
		Assert.True(all.All(r => r.Right), report);
		Assert.Equal(0, all.Count(r => r.Verdict == Verdict.ConfidentlyWrong));
	}

	[Fact]
	public void The_dev_sets_cover_every_operation_and_every_kind_of_decision()
	{
		List<EvalCase> cases = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_en.txt", "en").Concat(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fr.txt", "fr")).Concat(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixl_en.txt", "en")).Concat(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixl_fr.txt", "fr")).ToList();
		HashSet<string> ops = new HashSet<string>(cases.SelectMany(c => Regex.Matches(c.Expected, @"(?<![\w.])([a-z]+\.[a-z_]+)(?=\s|$)").Cast<Match>().Select(m => m.Groups[1].Value)));
		foreach (IntentOperation op in OperationRegistry.CreateDefault().All.Where(o => o.Availability == Availability.Available && o.Id != "material.undo"))
		{
			Assert.Contains(op.Id, ops);
		}
		foreach (string kind in new[] { "ACT", "ASK", "NOP", "NA" })
		{
			Assert.Contains(cases, c => c.Expected.StartsWith(kind, StringComparison.Ordinal));
		}
		Assert.Contains(cases, c => c.Expected.StartsWith("NA env.", StringComparison.Ordinal));
		Assert.Contains(cases, c => c.Expected.StartsWith("NA plants.", StringComparison.Ordinal));
		Assert.Contains(cases, c => c.Expected.StartsWith("NA render.", StringComparison.Ordinal));
	}
}

/// <summary>
/// The held-out sets were written before the parser existed. They are frozen: the hash below must not change.
/// The parser is NOT run against them here; their first run is recorded in docs/INTENT_HELDOUT.md and a re-run after fixes would no longer measure anything but memory.
/// </summary>
public class IntentHeldOutTests
{
	public const string EnglishSha256 = "d0237fc9467c328e930afe008f61cdfe6e99d12836bef86d8e59183eb3522e94";

	public const string FrenchSha256 = "b37cbad50db9fdab7fdd93dcffa2505dd79645c6bdbe042f882f48213001e838";

	private static string Hash(string rel)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return string.Concat(sha.ComputeHash(File.ReadAllBytes(IntentEval.Source(rel))).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
		}
	}

	[Fact]
	public void The_held_out_sets_are_frozen()
	{
		Assert.Equal(EnglishSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout_en.txt"));
		Assert.Equal(FrenchSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout_fr.txt"));
	}

	[Fact]
	public void Each_held_out_set_has_at_least_300_phrases_and_is_well_formed_and_balanced()
	{
		List<EvalCase> en = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_en.txt", "en");
		List<EvalCase> fr = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_fr.txt", "fr");
		Assert.True(en.Count >= 300, "EN " + en.Count);
		Assert.True(fr.Count >= 300, "FR " + fr.Count);
		foreach (EvalCase c in en.Concat(fr))
		{
			Assert.Matches("^(ACT|ASK|NOP|NA)\\b", c.Expected);
			Assert.True(c.Ctx.Length > 0);
		}
		foreach (List<EvalCase> set in new[] { en, fr })
		{
			foreach (string kind in new[] { "ACT", "ASK", "NOP", "NA" })
			{
				Assert.True(set.Count(c => c.Expected.StartsWith(kind, StringComparison.Ordinal)) >= 8, kind);
			}
			Assert.True(set.Count(c => c.Text.Contains("don't") || c.Text.Contains("do not") || c.Text.Contains("n'") || c.Text.Contains("ne ") || c.Text.Contains("pas") || c.Text.Contains("never") || c.Text.Contains("sans") || c.Text.Contains("without")) >= 25);
			Assert.True(set.Count(c => Regex.IsMatch(c.Text, @"\d")) >= 120);
			Assert.True(set.Select(c => Regex.Match(c.Expected, @"[a-z]+\.[a-z_]+").Value).Where(v => v.Length > 0).Distinct().Count() >= 38);
		}
		Assert.Contains(en, c => c.Text.Contains("1,500") || c.Text.Contains("2,500"));
		Assert.Contains(fr, c => c.Text.Contains("\u00A0") || c.Text.Contains("\u202F"));
		Assert.Contains(en, c => c.Text.Contains("ft") || c.Text.Contains("'"));
		Assert.Contains(en, c => c.Text.Contains("5.30 pm"));
		Assert.Contains(en, c => c.Text.Contains("percent taller"));
		Assert.Contains(en, c => c.Text.Contains("years older"));
		Assert.Contains(en, c => c.Text.Contains("other parts"));
		Assert.Contains(fr, c => c.Text.Contains("12,5"));
		Assert.Contains(fr, c => c.Text.Contains("17h30"));
	}

	[Fact]
	public void The_first_run_is_recorded_in_the_docs_with_the_exact_counts()
	{
		string doc = File.ReadAllText(IntentEval.Source("docs/INTENT_HELDOUT.md"));
		Assert.Contains("293 of 302", doc);
		Assert.Contains("295 of 307", doc);
		Assert.Contains(EnglishSha256, doc);
		Assert.Contains(FrenchSha256, doc);
		string raw = File.ReadAllText(IntentEval.Source("docs/INTENT_HELDOUT_FIRST_RUN.txt"));
		Assert.Contains("HELD-OUT EN: 293 of 302", raw);
		Assert.Contains("HELD-OUT FR: 295 of 307", raw);
	}

	/// <summary>On request only (INTENT_HELDOUT_RUN=1): runs the sets and fails when the parser is worse than its first run. Not a measure of generalisation any more.</summary>
	[Fact]
	public void Regression_tripwire_when_asked()
	{
		if (Environment.GetEnvironmentVariable("INTENT_HELDOUT_RUN") != "1")
		{
			return;
		}
		IntentEngine engine = new IntentEngine();
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_en.txt", "en"), engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_fr.txt", "fr"), engine);
		Assert.True(en.Count(r => r.Right) >= 293, IntentEval.Summary("EN", en, true));
		Assert.True(fr.Count(r => r.Right) >= 295, IntentEval.Summary("FR", fr, true));
	}
}
