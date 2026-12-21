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
		// 92 of the 100 phrases are new. Eight are one-liners that an earlier dev or held-out set (or the QC-8 phrases, from which the author took "use weathered cedar wood for the wall") already held;
		// they were written before the author looked, stay in the set (it is frozen) and are reported separately (docs/INTENT_HELDOUT.md).
		var earlier = new[] { "heldout", "heldout2", "heldout3", "dev", "dev_fixj", "dev_fixl", "dev_qc1", "dev_qc8" }
			.SelectMany(n => new[] { "en", "fr" }.Select(l => "tests/Terra.Tests.Unit/Intent/Data/" + n + "_" + l + ".txt"))
			.SelectMany(f => IntentEval.Load(f, f.EndsWith("_fr.txt", StringComparison.Ordinal) ? "fr" : "en"))
			.Select(c => c.Text.ToLowerInvariant())
			.ToHashSet();
		var duplicates = en.Concat(fr).Select(c => c.Text.ToLowerInvariant()).Where(t => earlier.Contains(t)).OrderBy(t => t, StringComparer.Ordinal).ToList();
		Assert.Equal(new[] { "add a dog but not a cat", "export the city as gltf", "exporte la ville en gltf", "exporte le terrain en stl", "make the wall white marble", "merci", "thanks", "use weathered cedar wood for the wall" }, duplicates);
	}

	[Fact]
	public void WriteRoundFourReportWhenAsked()
	{
		string outPath = Environment.GetEnvironmentVariable("INTENT_HELDOUT4_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		var en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_en.txt", "en"), engine);
		var fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout4_fr.txt", "fr"), engine);
		var earlier = new[] { "heldout", "heldout2", "heldout3", "dev", "dev_fixj", "dev_fixl", "dev_qc1", "dev_qc8" }
			.SelectMany(n => new[] { "en", "fr" }.Select(l => "tests/Terra.Tests.Unit/Intent/Data/" + n + "_" + l + ".txt"))
			.SelectMany(f => IntentEval.Load(f, f.EndsWith("_fr.txt", StringComparison.Ordinal) ? "fr" : "en"))
			.Select(c => c.Text.ToLowerInvariant())
			.ToHashSet();
		var all = en.Concat(fr).ToList();
		var fresh = all.Where(r => !earlier.Contains(r.Case.Text.ToLowerInvariant())).ToList();
		string extra = "ALL 100: " + all.Count(r => r.Right) + " right; the " + fresh.Count + " phrases that no earlier set held: " + fresh.Count(r => r.Right) + " right ("
			+ (100.0 * fresh.Count(r => r.Right) / Math.Max(1, fresh.Count)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %); confidently wrong among the 100: " + all.Count(r => r.Verdict == Verdict.ConfidentlyWrong) + "\n";
		File.WriteAllText(outPath, extra + IntentEval.Summary("HELD-OUT 4 EN", en, true) + IntentEval.Summary("HELD-OUT 4 FR", fr, true));
	}
}
