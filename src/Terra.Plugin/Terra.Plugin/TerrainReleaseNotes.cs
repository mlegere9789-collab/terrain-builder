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
		string lang = Loc.French ? "fr" : "en";
		RhinoApp.WriteLine(Loc.T("notes.title") + " - " + ProductInfo.Name + " " + ProductVersion.Short);
		// this version first, then every earlier version, newest first
		foreach (string version in ReleaseNotes.Versions(lang))
		{
			foreach (string line in ReleaseNotes.ForVersion(version, lang).Split('\n'))
			{
				RhinoApp.WriteLine(line.TrimEnd());
			}
		}
		return (Result)0;
	}
}
