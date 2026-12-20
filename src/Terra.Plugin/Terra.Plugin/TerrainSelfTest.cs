using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainSelfTest : TerraCommand
{
	public override string EnglishName => "TerrainSelfTest";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSelfTest.1", Terra.Core.ProductVersion.Short, RhinoApp.Version, TerraPlugin.RuntimeDescription));
		StartupReport.PrintSigningLine();
		SelfTestReport selfTestReport = SelfTest.Run(doc);
		foreach (string line in selfTestReport.Lines)
		{
			RhinoApp.WriteLine(line);
		}
		RhinoApp.WriteLine(selfTestReport.Passed ? Terra.Core.Localization.T("cmd.TerrainSelfTest.1") : Terra.Core.Localization.T("cmd.TerrainSelfTest.2"));
		if (selfTestReport.Passed)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
