using System;
using System.Collections.Generic;
using Eto.Forms;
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

namespace Terra.Plugin;

/// <summary>Changes a figure made with TerrainFigure: the window opens on the stored settings and the figure is replaced in place.</summary>
public sealed class TerrainFigureEdit : TerraCommand
{
	public override string EnglishName => "TerrainFigureEdit";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		GetObject go = new GetObject();
		go.SetCommandPrompt(Loc.T("fig.cmd.pickFigure"));
		go.GeometryFilter = ObjectType.InstanceReference;
		go.AcceptNothing(true);
		go.EnablePreSelect(true, true);
		if (go.Get() != GetResult.Object)
		{
			return Result.Cancel;
		}
		RhinoObject obj = go.Object(0).Object();
		FigureKind kind = RhinoFigures.ReadStamp(obj, out FigurePersonOptions person, out FigureAnimalOptions animal, out FigureDetail detail);
		Job job = TerraPlugin.Instance.LoadDefaults();
		FigureJobOptions fo = job.Figures;
		fo.Kind = kind;
		fo.Detail = detail;
		if (person != null)
		{
			fo.Person = person;
		}
		if (animal != null)
		{
			fo.Animal = animal;
		}
		FigureJobOptions edited = fo;
		if (mode == RunMode.Interactive)
		{
			FigureDialog dlg = new FigureDialog(fo, true, null, null);
			FigureDialogResult res = ((Dialog<FigureDialogResult>)dlg).ShowModal(RhinoEtoApp.MainWindow);
			if (res == null || res.Action == FigureDialogAction.Cancel)
			{
				RhinoApp.WriteLine(Loc.T("fig.cmd.cancelled"));
				return Result.Cancel;
			}
			edited = res.Options;
		}
		InstanceObject inst = obj as InstanceObject;
		Transform old = inst.InstanceXform;
		Point3d at = new Point3d(old.M03, old.M13, old.M23);
		List<Msg> messages = new List<Msg>();
		uint undo = UndoRecord.Begin(doc, "cmd.undo.figureedit");
		try
		{
			// a new instance keeps the position and the height of the old one
			if (kind == FigureKind.Person)
			{
				FigureWork.PlacePerson(doc, edited.Person, edited, at, at.Z, messages);
			}
			else
			{
				FigureWork.PlaceAnimal(doc, edited.Animal, edited, at, at.Z, messages);
			}
			doc.Objects.Delete(obj, true);
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		RhinoApp.WriteLine(Loc.T("fig.cmd.updated"));
		FigureWork.Report(messages);
		doc.Views.Redraw();
		return Result.Success;
	}
}
