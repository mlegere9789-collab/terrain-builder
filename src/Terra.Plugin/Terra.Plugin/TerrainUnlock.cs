using Rhino;
using Rhino.Commands;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainUnlock : TerraCommand
{
	public override string EnglishName => "TerrainUnlock";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Ui.CurrentJob(doc, out string jobId);
		if (jobId == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		int value = ResultGrouping.Unlock(doc, jobId);
		ResultGrouping.Ungroup(doc, jobId);
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainUnlock.1", value));
		doc.Views.Redraw();
		return (Result)0;
	}
}
