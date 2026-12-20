using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainSelfTest : TerraCommand
{
	public override string EnglishName => "TerrainSelfTest";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSelfTest.1", Terra.Core.ProductInfo.Version, RhinoApp.Version, TerraPlugin.RuntimeDescription));
		SelfTestReport selfTestReport = SelfTest.Run(doc);
		foreach (string line in selfTestReport.Lines)
		{
			RhinoApp.WriteLine(line);
		}
		RhinoApp.WriteLine(selfTestReport.Passed ? "SELF-TEST PASSED" : "SELF-TEST FAILED: send the lines above to support");
		if (selfTestReport.Passed)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
