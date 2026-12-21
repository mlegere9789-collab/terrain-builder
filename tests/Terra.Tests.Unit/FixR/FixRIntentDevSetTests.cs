using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Intent;
using Terra.Tests.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixR;

/// <summary>
/// The 80 phrases of QC-8 (written by the auditor, 8 countries, English and French) are a DEV set from fix round R on: the parser was fixed against them
/// (general rules, never phrase lookups). QC-8 measured 47 right plans of 80 (58.8 %). The test keeps the share from falling and the number of confidently wrong plans at zero.
/// </summary>
[Collection("Localization")]
public class FixRIntentDevSetTests
{
	private readonly ITestOutputHelper _out;

	public FixRIntentDevSetTests(ITestOutputHelper output)
	{
		_out = output;
	}

	private static List<EvalResult> Run()
	{
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		List<EvalResult> all = new List<EvalResult>();
		all.AddRange(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_qc8_en.txt", "en"), engine));
		all.AddRange(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_qc8_fr.txt", "fr"), engine));
		return all;
	}

	[Fact]
	public void TheQc8PhrasesGiveAtLeastTheMeasuredShareOfRightPlansAndNothingConfidentlyWrong()
	{
		List<EvalResult> all = Run();
		string text = IntentEval.Summary("DEV QC-8", all, true);
		string outPath = Environment.GetEnvironmentVariable("INTENT_DEVQC8_OUT");
		if (!string.IsNullOrEmpty(outPath))
		{
			File.WriteAllText(outPath, text);
		}
		_out.WriteLine(text);
		Assert.Equal(80, all.Count);
		Assert.Equal(0, all.Count(r => r.Verdict == Verdict.ConfidentlyWrong));
		Assert.True(all.Count(r => r.Right) >= 47, text);
	}

	[Fact]
	public void TheGeneralGapsFoundAfterTheHeldOutRunAreClosedAndAnEverydayVerbIsNotMisreadAsRender()
	{
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		List<EvalResult> all = new List<EvalResult>();
		all.AddRange(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixr_en.txt", "en"), engine));
		all.AddRange(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixr_fr.txt", "fr"), engine));
		Assert.True(all.All(r => r.Right), string.Join("\n", all.Where(r => !r.Right).Select(r => r.Case + " -> " + r.Why)));
		// "rends-la plus grande" (make it bigger) is still not a render
		ParseResult bigger = engine.Parse("rends-la plus grande", IntentEval.Context("lawn", Lang.Fr));
		Assert.DoesNotContain(bigger.Calls, c => c.Operation == "render.image");
	}
}
