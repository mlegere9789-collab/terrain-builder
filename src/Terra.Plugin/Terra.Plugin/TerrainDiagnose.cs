using Rhino;
using Rhino.Commands;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Writes and shows the start-up report: whether Terrain Builder's own files carry a signature, and what to do when a security policy (App Control for Business) refuses unsigned code (AUD-2 B-1).</summary>
public sealed class TerrainDiagnose : TerraCommand
{
	public override string EnglishName => "TerrainDiagnose";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		string folder = TerraPlugin.PluginFolder();
		string text = StartupReport.Build(folder, Loc.French);
		string path = Terra.AppControl.LoadDiagnostic.Write(text);
		RhinoApp.WriteLine(text);
		RhinoApp.WriteLine(path.Length > 0 ? Loc.F("diag.written", path) : Loc.T("diag.notwritten"));
		return Result.Success;
	}
}
