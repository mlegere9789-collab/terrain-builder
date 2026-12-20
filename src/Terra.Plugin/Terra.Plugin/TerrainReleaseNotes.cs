using Rhino;
using Rhino.Commands;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainReleaseNotes : TerraCommand
{
	public override string EnglishName => "TerrainReleaseNotes";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine(Loc.T("notes.title") + Loc.T("cmd.terrainreleasenotes.01"));
		string[] array = ReleaseNotes.For("1.0.0").Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			RhinoApp.WriteLine(array[i].TrimEnd());
		}
		return (Result)0;
	}
}
