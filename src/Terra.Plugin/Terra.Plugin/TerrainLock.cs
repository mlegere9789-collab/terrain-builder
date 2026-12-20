using Terra.UI;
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
			RhinoApp.WriteLine(Loc.T("cmd.terrainannotate.01"));
			return (Result)3;
		}
		int value = ResultGrouping.GroupAndLock(doc, jobId, group: true, lockThem: true);
		RhinoApp.WriteLine(Loc.F("cmd.terrainlock.01", value));
		doc.Views.Redraw();
		return (Result)0;
	}
}
