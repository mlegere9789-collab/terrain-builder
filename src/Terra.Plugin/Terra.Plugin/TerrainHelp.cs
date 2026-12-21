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
		return Open();
	}

	/// <summary>Asks for a topic (Enter opens the manual at the start) and opens the manual in the browser. <see cref="TerrainManual"/> runs the same.</summary>
	internal static Result Open()
	{
		GetString val = new GetString();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainHelp.1"));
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

/// <summary>"Manual" is the word many people look for first: this command is the same as <see cref="TerrainHelp"/> (the manual of the plug-in, in the language of Rhino).</summary>
public sealed class TerrainManual : TerraCommand
{
	public override string EnglishName => "TerrainManual";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		return TerrainHelp.Open();
	}
}
