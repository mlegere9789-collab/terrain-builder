using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.UI;
using Terra.Core;
using Terra.Figures;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Fills a closed curve with a crowd of different people.</summary>
public sealed class TerrainCrowd : TerraCommand
{
	public override string EnglishName => "TerrainCrowd";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		FigureJobOptions fo = job.Figures;
		fo.Kind = FigureKind.Crowd;
		List<(double x, double y)> area = null;
		string areaText = null;
		if (!FigureCommands.PickArea(doc, out area, out areaText))
		{
			return Result.Cancel;
		}
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		while (mode == RunMode.Interactive)
		{
			FigureDialog dlg = new FigureDialog(fo, false, area.Select(p => new V2(p.x / upm, p.y / upm)).ToList(), areaText);
			FigureDialogResult res = ((Dialog<FigureDialogResult>)dlg).ShowModal(RhinoEtoApp.MainWindow);
			if (res == null || res.Action == FigureDialogAction.Cancel)
			{
				RhinoApp.WriteLine(Loc.T("fig.cmd.cancelled"));
				return Result.Cancel;
			}
			fo = res.Options;
			fo.Kind = FigureKind.Crowd;
			if (res.Action == FigureDialogAction.PickArea)
			{
				if (FigureCommands.PickArea(doc, out List<(double x, double y)> a2, out string t2))
				{
					area = a2;
					areaText = t2;
				}
				continue;
			}
			break;
		}
		job.Figures = fo;
		TerraPlugin.Instance.SaveDefaults(job);
		List<Msg> messages = new List<Msg>();
		uint undo = UndoRecord.Begin(doc, "cmd.undo.crowd");
		try
		{
			FigureWork.PlaceCrowd(doc, area, fo, 0.0, messages);
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		FigureWork.Report(messages);
		doc.Views.Redraw();
		return Result.Success;
	}
}
