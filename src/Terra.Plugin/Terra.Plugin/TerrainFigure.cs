using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.Figures;
using Terra.RhinoBuild;
using Terra.UI;
using Eto.Forms;

namespace Terra.Plugin;

/// <summary>Adds a person or an animal (or a crowd) with the figure window, or from the command line.</summary>
public sealed class TerrainFigure : TerraCommand
{
	public override string EnglishName => "TerrainFigure";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		FigureJobOptions fo = job.Figures;
		List<(double x, double y)> area = null;
		string areaText = null;
		bool useDialog = mode == RunMode.Interactive;
		while (true)
		{
			if (useDialog)
			{
				FigureDialog dlg = new FigureDialog(fo, false, area?.Select(p => new V2(p.x / RhinoUnits.ModelUnitsPerMetre(doc), p.y / RhinoUnits.ModelUnitsPerMetre(doc))).ToList(), areaText);
				FigureDialogResult res = ((Dialog<FigureDialogResult>)dlg).ShowModal(RhinoEtoApp.MainWindow);
				if (res == null || res.Action == FigureDialogAction.Cancel)
				{
					RhinoApp.WriteLine(Loc.T("fig.cmd.cancelled"));
					return Result.Cancel;
				}
				fo = res.Options;
				if (res.Action == FigureDialogAction.PickArea)
				{
					if (FigureCommands.PickArea(doc, out List<(double x, double y)> picked, out string pickedText))
					{
						area = picked;
						areaText = pickedText;
					}
					continue;
				}
				break;
			}
			Result r = FigureCommands.CommandLineOptions(doc, fo, out bool openDialog);
			if (r != Result.Success)
			{
				return r;
			}
			if (openDialog)
			{
				useDialog = true;
				continue;
			}
			break;
		}
		job.Figures = fo;
		TraceDefaults(job);
		List<Msg> messages = new List<Msg>();
		Result result;
		if (fo.Kind == FigureKind.Crowd)
		{
			if (area == null && !FigureCommands.PickArea(doc, out area, out areaText))
			{
				return Result.Cancel;
			}
			uint crowdUndo = UndoRecord.Begin(doc, "cmd.undo.crowd");
			try
			{
				FigureWork.PlaceCrowd(doc, area, fo, 0.0, messages);
			}
			finally
			{
				doc.EndUndoRecord(crowdUndo);
			}
			result = Result.Success;
		}
		else
		{
			Point3d at;
			if (!FigureCommands.PickPoint(doc, fo, out at))
			{
				return Result.Cancel;
			}
			uint undo = UndoRecord.Begin(doc, "cmd.undo.figure");
			try
			{
				if (fo.Kind == FigureKind.Person)
				{
					FigureWork.PlacePerson(doc, fo.Person, fo, at, null, messages);
				}
				else
				{
					FigureWork.PlaceAnimal(doc, fo.Animal, fo, at, null, messages);
				}
			}
			finally
			{
				doc.EndUndoRecord(undo);
			}
			result = Result.Success;
		}
		FigureWork.Report(messages);
		doc.Views.Redraw();
		return result;
	}

	private static void TraceDefaults(Job job)
	{
		TerraPlugin.Instance.SaveDefaults(job);
	}
}
