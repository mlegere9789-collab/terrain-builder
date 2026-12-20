using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainAbout : TerraCommand
{
	public override string EnglishName => "TerrainAbout";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainAbout.1", Terra.Core.ProductInfo.Name, Terra.Core.ProductVersion.Short, RhinoApp.Version, TerraPlugin.RuntimeDescription));
				StartupReport.PrintSigningLine();
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAbout.2"));
		RhinoApp.WriteLine(Terra.Env.NetworkStatement.Short(Terra.Core.Localization.French));
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAbout.3"));
		return (Result)0;
	}
}
