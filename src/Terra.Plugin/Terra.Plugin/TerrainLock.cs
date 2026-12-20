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
			RhinoApp.WriteLine("No terrain job found in this document.");
			return (Result)3;
		}
		int value = ResultGrouping.GroupAndLock(doc, jobId, group: true, lockThem: true);
		RhinoApp.WriteLine($"{value} terrain object(s) grouped and locked. Use TerrainUnlock to edit them.");
		doc.Views.Redraw();
		return (Result)0;
	}
}
