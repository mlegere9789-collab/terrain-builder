using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Terra.Verify;

namespace Terra.Plugin;

public sealed class TerrainKnownAnswer : TerraCommand
{
	public override string EnglishName => "TerrainKnownAnswer";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		List<KnownAnswers.Row> list = KnownAnswers.RunAll();
		foreach (KnownAnswers.Row item in list)
		{
			RhinoApp.WriteLine(item.ToString());
		}
		bool num = list.All((KnownAnswers.Row r) => r.ToString().Contains("PASS", StringComparison.OrdinalIgnoreCase));
		RhinoApp.WriteLine(num ? Terra.Core.Localization.T("cmd.TerrainKnownAnswer.1") : Terra.Core.Localization.T("cmd.TerrainKnownAnswer.2"));
		if (num)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
