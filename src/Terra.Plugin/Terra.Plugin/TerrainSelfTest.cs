using Terra.UI;
using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainSelfTest : TerraCommand
{
	public override string EnglishName => "TerrainSelfTest";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Loc.F("cmd.terrainselftest.01", "1.0.0", RhinoApp.Version, TerraPlugin.RuntimeDescription));
		SelfTestReport selfTestReport = SelfTest.Run(doc);
		foreach (string line in selfTestReport.Lines)
		{
			RhinoApp.WriteLine(line);
		}
		RhinoApp.WriteLine(selfTestReport.Passed ? Loc.T("cmd.terrainselftest.02") : Loc.T("cmd.terrainselftest.03"));
		if (selfTestReport.Passed)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
