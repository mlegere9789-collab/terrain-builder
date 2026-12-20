using Terra.UI;
using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainAbout : TerraCommand
{
	public override string EnglishName => "TerrainAbout";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Loc.F("cmd.terrainabout.01", "1.0.0", RhinoApp.Version, TerraPlugin.RuntimeDescription));
		RhinoApp.WriteLine(Loc.T("cmd.terrainabout.02"));
		RhinoApp.WriteLine(Loc.T("cmd.terrainabout.03"));
		return (Result)0;
	}
}
