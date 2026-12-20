using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainHelp : TerraCommand
{
	public override string EnglishName => "TerrainHelp";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Invalid comparison between Unknown and I4
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Invalid comparison between Unknown and I4
		GetString val = new GetString();
		((GetBaseClass)val).SetCommandPrompt("Topic (Enter for the start; for example audit, area, surface, solid, style, export)");
		((GetBaseClass)val).AcceptNothing(true);
		GetResult val2 = val.Get();
		if ((int)val2 != 1)
		{
			string text = Help.Open(((int)val2 == 13) ? ((GetBaseClass)val).StringResult().Trim() : null);
			RhinoApp.WriteLine(Loc.T("help.opened") + text);
			return (Result)0;
		}
		return (Result)1;
	}
}
