using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terra.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Intent;

/// <summary>
/// Held-out set of fix round R (after audit QC-8): 100 phrases (50 English, 50 French) over 8 countries, written by the fix agent
/// BEFORE the parser was touched in this round. The files are frozen by SHA-256; the single measured run is written by
/// INTENT_HELDOUT4_OUT=&lt;file&gt; (see docs/INTENT_HELDOUT.md, round 4). Later runs measure memory, not generalisation.
/// </summary>
public class IntentHeldOut4Tests
{
	private const string EnglishSha256 = "ef60769d57eb8aecf9bd8e528318b36b4d9db80e64273d0ddf990666109f8cbd";

	private const string FrenchSha256 = "02f22df14cac5bdfdb055413837deef9d80102f6bd64084ec489f757131b9175";

	private static string Hash(string relative)
	{
		using SHA256 sha = SHA256.Create();
		return string.Concat(sha.ComputeHash(File.ReadAllBytes(IntentEval.Source(relative))).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
	}

	[Fact]
	public void The_round_four_held_out_sets_are_frozen_and_hold_100_new_phrases()
	{
		Assert.Equal(EnglishSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout4_en.txt"));
		Assert.Equal(FrenchSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout4_fr.txt"));
		var en = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_en.txt", "en");
		var fr = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_fr.txt", "fr");
		Assert.Equal(50, en.Count);
		Assert.Equal(50, fr.Count);
		// not one of the 100 phrases is in an earlier held-out set or in a dev set
		var earlier = new[] { "heldout", "heldout2", "heldout3", "dev", "dev_fixj", "dev_fixl", "dev_qc1" }
			.SelectMany(n => new[] { "en", "fr" }.Select(l => "tests/Terra.Tests.Unit/Intent/Data/" + n + "_" + l + ".txt"))
			.SelectMany(f => IntentEval.Load(f, f.EndsWith("_fr.txt", StringComparison.Ordinal) ? "fr" : "en"))
			.Select(c => c.Text.ToLowerInvariant())
			.ToHashSet();
		foreach (var c in en.Concat(fr))
		{
			Assert.DoesNotContain(c.Text.ToLowerInvariant(), earlier);
		}
	}

	[Fact]
	public void WriteRoundFourReportWhenAsked()
	{
		string outPath = Environment.GetEnvironmentVariable("INTENT_HELDOUT4_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		IntentEngine engine = new IntentEngine();
		var en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_en.txt", "en"), engine);
		var fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_fr.txt", "fr"), engine);
		File.WriteAllText(outPath, IntentEval.Summary("HELD-OUT 4 EN", en, true) + IntentEval.Summary("HELD-OUT 4 FR", fr, true));
	}
}
