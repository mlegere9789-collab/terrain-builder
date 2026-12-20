using Rhino;
using Rhino.Commands;
using Rhino.UI;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainPanel : TerraCommand
{
	public override string EnglishName => "TerrainPanel";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Panels.OpenPanel(TerrainPanelView.PanelId);
		RhinoApp.WriteLine(Loc.T("panel.opened"));
		return (Result)0;
	}
}
