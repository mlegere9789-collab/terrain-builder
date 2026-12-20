using System;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainReport : TerraCommand
{
	public override string EnglishName => "TerrainReport";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		string text = PanelReader.CurrentJobId(doc);
		string text2 = null;
		if (text != null)
		{
			try
			{
				text2 = Directory.GetFiles(BuildRunner.OutputFolder(doc), "terrain-report-" + text + "*.html").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				text2 = null;
			}
		}
		if (text2 == null)
		{
			text2 = ((BuildRunner.LastReport != null && File.Exists(BuildRunner.LastReport)) ? BuildRunner.LastReport : null);
		}
		if (text2 == null)
		{
			RhinoApp.WriteLine(Loc.T("panel.noreport"));
			return (Result)2;
		}
		RhinoApp.WriteLine(Loc.T("panel.report") + text2);
		if (!Ui.Scripted)
		{
			Ui.Open(text2);
		}
		return (Result)0;
	}
}
