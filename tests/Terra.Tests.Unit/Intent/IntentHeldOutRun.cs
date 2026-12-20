using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

/// <summary>Runs the held-out sets and writes the report. Used once for the first run (see docs/INTENT_HELDOUT.md).</summary>
public class IntentHeldOutRun
{
	[Fact]
	public void WriteReportWhenAsked()
	{
		string outPath = Environment.GetEnvironmentVariable("INTENT_HELDOUT_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		IntentEngine engine = new IntentEngine();
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_en.txt", "en"), engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout_fr.txt", "fr"), engine);
		File.WriteAllText(outPath, IntentEval.Summary("HELD-OUT EN", en, true) + IntentEval.Summary("HELD-OUT FR", fr, true));
	}
}
