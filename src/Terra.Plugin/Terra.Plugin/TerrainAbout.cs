using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainAbout : TerraCommand
{
	public override string EnglishName => "TerrainAbout";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine($"Terrain Builder (working title) {"1.0.0"} - Rhino {RhinoApp.Version} - {TerraPlugin.RuntimeDescription}");
		RhinoApp.WriteLine(Terra.UI.Loc.T("about.credit"));
		RhinoApp.WriteLine(Terra.Env.NetworkStatement.Short(Terra.UI.Loc.French));
		RhinoApp.WriteLine("Third-party: RhinoCommon and Eto (McNeel, MIT). See THIRD-PARTY-NOTICES.md. The terrain model reproduces supplied data and is not more accurate than its source.");
		return (Result)0;
	}
}
