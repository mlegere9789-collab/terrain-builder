using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Intent;

[Collection("Localization")]
public class IntentDevSetTests
{
	private readonly ITestOutputHelper _out;

	public IntentDevSetTests(ITestOutputHelper output)
	{
		_out = output;
	}

	[Fact]
	public void DevReport()
	{
		IntentEngine engine = new IntentEngine();
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_en.txt", "en"), engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fr.txt", "fr"), engine);
		string text = IntentEval.Summary("DEV EN", en, true) + IntentEval.Summary("DEV FR", fr, true);
		string outPath = Environment.GetEnvironmentVariable("INTENT_DEV_OUT");
		if (!string.IsNullOrEmpty(outPath))
		{
			File.WriteAllText(outPath, text);
		}
		_out.WriteLine(text);
	}
}
