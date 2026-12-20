using Terra.UI;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainSpike : TerraCommand
{
	public override string EnglishName => "TerrainSpike";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		List<string> list = SelfTest.Spike(doc);
		foreach (string item in list)
		{
			RhinoApp.WriteLine(item);
		}
		string text = Path.Combine(Path.GetTempPath(), "terrain-spike-report.txt");
		File.WriteAllLines(text, list);
		RhinoApp.WriteLine(Loc.T("cmd.terrainspike.01") + text + Loc.T("cmd.terrainspike.02"));
		return (Result)0;
	}
}
