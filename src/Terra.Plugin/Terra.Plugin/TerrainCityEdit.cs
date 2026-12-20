using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.City;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Changes one object of the city (outline, height, base, roof form, kind, lock, delete) and updates only its mesh.</summary>
public sealed class TerrainCityEdit : TerraCommand
{
	public override string EnglishName => "TerrainCityEdit";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		CityModel model = CityCommands.RequireModel(doc);
		if (model == null)
		{
			return Result.Failure;
		}
		string id = CityCommands.PickObject(doc, out RhinoObject _);
		if (id.Length == 0)
		{
			return Result.Cancel;
		}
		CityEditor editor = new CityEditor(model);
		bool fromDoc = CityCommands.StoredFromDocument(doc);
		uint undo = doc.BeginUndoRecord(Terra.Core.Localization.T("cmd.undo.cityEdit"));
		try
		{
			while (true)
			{
				CityObject o = model.Find(id);
				if (o == null)
				{
					break;
				}
				GetOption g = new GetOption();
				g.SetCommandPrompt(Loc.T("city.cmd.edit") + " [" + o.Id + ", " + Loc.T("city.kind." + o.Kind) + ", " + Loc.T("city.roof." + o.Roof.Type) + "]");
				g.AcceptNothing(true);
				List<int> ix = CityCommands.AddOptions(g, CityCommandOptions.Edit);
				GetResult r = g.Get();
				if (r == GetResult.Nothing)
				{
					break;
				}
				if (r != GetResult.Option)
				{
					return Result.Cancel;
				}
				string name = CityCommandOptions.Edit[ix.IndexOf(g.Option().Index)].Name;
				EditResult er = Apply(doc, editor, o, name, fromDoc);
				if (er == null)
				{
					continue;
				}
				RhinoApp.WriteLine(er.Message.ToString());
				if (er.Ok)
				{
					RhinoCity.SaveModel(doc, model);
					Refresh(doc, model, id, fromDoc);
				}
				if (name == "Delete" && er.Ok)
				{
					break;
				}
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		doc.Views.Redraw();
		return Result.Success;
	}

	private static void Refresh(RhinoDoc doc, CityModel model, string id, bool fromDoc)
	{
		if (model.Find(id) == null)
		{
			RhinoCity.Remove(doc, new HashSet<string>(new string[1] { id }, StringComparer.Ordinal));
			return;
		}
		CityCommands.Refresh(doc, model, new string[1] { id }, fromDoc);
	}

	private static EditResult Apply(RhinoDoc doc, CityEditor ed, CityObject o, string name, bool fromDoc)
	{
		double upm = RhinoCity.UnitsPerMetre(doc, out bool _);
		bool cancelled;
		switch (name)
		{
		case "Height":
			if (!CityCommands.AskNumber("city.cmd.height", Math.Round(o.Height, 2), 0.2, 1000.0, out double h))
			{
				return null;
			}
			return ed.SetHeight(o.Id, h);
		case "Eave":
			if (!CityCommands.AskNumber("city.cmd.eave", Math.Round(o.EaveHeight, 2), 0.2, 1000.0, out double e))
			{
				return null;
			}
			return ed.SetEaveHeight(o.Id, e);
		case "Base":
			if (!CityCommands.AskNumber("city.cmd.base", Math.Round(o.BaseZ + o.OriginZOf(ed.Model), 2), -11000.0, 9000.0, out double b))
			{
				return null;
			}
			return ed.SetBase(o.Id, b - ed.Model.OriginZ);
		case "Roof":
		{
			CityOpt pick = CityCommands.Choose("city.cmd.roof", CityCommandOptions.Roofs, CityCommandOptions.Roofs[2], out cancelled);
			if (cancelled)
			{
				return null;
			}
			RoofType t = CityCommandOptions.RoofOf(pick.Name);
			double slope = CityCommandOptions.DefaultSlope(t);
			if (t != RoofType.Flat && !CityCommands.AskNumber("city.cmd.slope", slope, 1.0, 75.0, out slope))
			{
				return null;
			}
			return ed.SetRoof(o.Id, t, slope);
		}
		case "Slope":
		{
			if (o.Roof.Type == RoofType.Flat || o.Roof.Type == RoofType.Complex)
			{
				return null;
			}
			double cur = o.Roof.Planes.Max((Plane3 p) => p.SlopeDeg);
			if (!CityCommands.AskNumber("city.cmd.slope", Math.Round(cur, 1), 1.0, 75.0, out double s))
			{
				return null;
			}
			return ed.SetRoof(o.Id, o.Roof.Type, s);
		}
		case "Outline":
		{
			GetObject g = new GetObject
			{
				GeometryFilter = ObjectType.Curve
			};
			g.SetCommandPrompt(Loc.T("city.cmd.outline"));
			g.AcceptNothing(true);
			if (g.Get() != GetResult.Object)
			{
				return null;
			}
			Curve c = g.Object(0).Curve();
			if (c == null || !c.IsClosed)
			{
				return ed.SetFootprint(o.Id, null);
			}
			CityPlacement pl = RhinoCity.PlacementFor(doc, ed.Model, fromDoc);
			double[] xy = CityCommands.CurveXy(c);
			List<Pt> pts = new List<Pt>();
			for (int i = 0; i + 1 < xy.Length; i += 2)
			{
				pts.Add(DocToLocal(ed.Model, pl, xy[i], xy[i + 1], upm));
			}
			return ed.SetFootprint(o.Id, new Polygon(pts.ToArray()));
		}
		case "Move":
		{
			Rhino.Input.Custom.GetString g = new Rhino.Input.Custom.GetString();
			g.SetCommandPrompt(Loc.T("city.cmd.move"));
			g.AcceptNothing(true);
			if (g.Get() != GetResult.String)
			{
				return null;
			}
			string[] parts = g.StringResult().Split(',');
			double[] d = new double[3];
			for (int i = 0; i < 3 && i < parts.Length; i++)
			{
				double.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d[i]);
			}
			return ed.Move(o.Id, d[0], d[1], d[2]);
		}
		case "Kind":
		{
			CityOpt pick = CityCommands.Choose("city.cmd.kind", CityCommandOptions.Kinds, CityCommandOptions.Kinds[(int)o.Kind], out cancelled);
			return cancelled ? null : ed.SetKind(o.Id, CityCommandOptions.KindOf(pick.Name));
		}
		case "Lock":
			return ed.SetLocked(o.Id, !o.Locked);
		case "Delete":
			return ed.Delete(o.Id);
		case "Reset":
			return ed.ClearEdits(o.Id);
		case "Undo":
			if (!ed.Undo())
			{
				RhinoApp.WriteLine(Loc.T("city.cmd.nothing"));
				return null;
			}
			return new EditResult(true, CityMessages.EditApplied(o.Id));
		default:
			if (!ed.Redo())
			{
				RhinoApp.WriteLine(Loc.T("city.cmd.nothing"));
				return null;
			}
			return new EditResult(true, CityMessages.EditApplied(o.Id));
		}
	}

	/// <summary>A point of the document in the city's local metres (the reverse of the placement).</summary>
	private static Pt DocToLocal(CityModel m, CityPlacement pl, double x, double y, double upm)
	{
		if (pl.How == CityPlacement.Mode.OnTerrain && pl.Transform != null)
		{
			var inv = pl.Transform.Invert(x, y, 0.0);
			return new Pt(inv.Item1 * m.HorizontalToMetre - m.OriginX, inv.Item2 * m.HorizontalToMetre - m.OriginY);
		}
		if (pl.How == CityPlacement.Mode.FromDocument)
		{
			return new Pt(x / upm - m.OriginX, y / upm - m.OriginY);
		}
		return new Pt(x / upm, y / upm);
	}
}

internal static class CityObjectExtensions
{
	/// <summary>The vertical origin of the model (the base height shown to the user is in the model's own z).</summary>
	public static double OriginZOf(this CityObject o, CityModel m)
	{
		return m.OriginZ;
	}
}
