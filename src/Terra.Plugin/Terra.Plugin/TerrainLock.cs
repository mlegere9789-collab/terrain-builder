using Rhino;
using Rhino.Commands;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainLock : TerraCommand
{
	public override string EnglishName => "TerrainLock";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Ui.CurrentJob(doc, out string jobId);
		if (jobId == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		int value = ResultGrouping.GroupAndLock(doc, jobId, group: true, lockThem: true);
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainLock.1", value));
		doc.Views.Redraw();
		return (Result)0;
	}
}
