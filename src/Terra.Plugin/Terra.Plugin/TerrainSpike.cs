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
		RhinoApp.WriteLine("Spike report written to " + text + ". Please send it back: it closes plan items R-02, R-03, R-04 and R-05.");
		return (Result)0;
	}
}
