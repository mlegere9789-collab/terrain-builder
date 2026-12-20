using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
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

/// <summary>Shared prompts of the figure commands.</summary>
internal static class FigureCommands
{
	private static LocalizeStringPair Pair(string english, string key) => OptionPair.Of(english, Loc.T(key));

	private static List<LocalizeStringPair> List<T>(string group) where T : struct
	{
		return Enum.GetValues(typeof(T)).Cast<T>().Select(v => OptionPair.Of(v.ToString(), Loc.T("fig." + group + "." + v))).ToList();
	}

	/// <summary>The command-line form of TerrainFigure (-TerrainFigure): a short list of options, Enter continues. Everything else is a setting (TerrainSet Figures.*).</summary>
	public static Result CommandLineOptions(RhinoDoc doc, FigureJobOptions fo, out bool openDialog)
	{
		openDialog = false;
		OptionDouble age = new OptionDouble(fo.Person.Age, 0.0, 100.0);
		OptionDouble height = new OptionDouble(fo.Person.HeightCm, 0.0, 240.0);
		OptionInteger count = new OptionInteger(fo.Crowd.Count, 0, 20000);
		OptionDouble density = new OptionDouble(fo.Crowd.DensityPerSquareMetre, 0.001, 4.0);
		OptionInteger seed = new OptionInteger((int)fo.Crowd.Seed, 0, int.MaxValue);
		OptionToggle terrain = new OptionToggle(fo.SnapToGround, Loc.T("fig.cmd.opt.No"), Loc.T("fig.cmd.opt.Yes"));
		while (true)
		{
			GetOption go = new GetOption();
			go.SetCommandPrompt(Loc.T("fig.cmd.options"));
			go.AcceptNothing(true);
			int dialogIdx = go.AddOption(Pair("Dialog", "fig.cmd.opt.Dialog"));
			int kindIdx = go.AddOptionList(Pair("Kind", "fig.cmd.opt.Kind"), List<FigureKind>("kind"), (int)fo.Kind);
			int presetIdx = go.AddOptionList(Pair("Preset", "fig.cmd.opt.Preset"), FigurePresets.Names.Select(n => OptionPair.Of(n, Loc.T("fig.ui.preset." + n))).ToList(), 0);
			go.AddOptionDouble(Pair("Age", "fig.cmd.opt.Age"), ref age, Loc.T("fig.cmd.prompt.age"));
			int sexIdx = go.AddOptionList(Pair("Sex", "fig.cmd.opt.Sex"), List<FigureSex>("sex"), (int)fo.Person.Sex);
			go.AddOptionDouble(Pair("Height", "fig.cmd.opt.Height"), ref height, Loc.T("fig.cmd.prompt.height"));
			int actIdx = go.AddOptionList(Pair("Activity", "fig.cmd.opt.Activity"), List<FigureActivity>("activity"), (int)fo.Person.Activity);
			int spIdx = go.AddOptionList(Pair("Species", "fig.cmd.opt.Species"), List<AnimalSpecies>("species"), (int)fo.Animal.Species);
			int poseIdx = go.AddOptionList(Pair("Pose", "fig.cmd.opt.Pose"), List<AnimalPose>("pose"), (int)fo.Animal.Pose);
			int detIdx = go.AddOptionList(Pair("Detail", "fig.cmd.opt.Detail"), List<FigureDetail>("detail"), (int)fo.Detail);
			go.AddOptionInteger(Pair("Count", "fig.cmd.opt.Count"), ref count, Loc.T("fig.cmd.prompt.count"));
			go.AddOptionDouble(Pair("Density", "fig.cmd.opt.Density"), ref density, Loc.T("fig.cmd.prompt.density"));
			int profIdx = go.AddOptionList(Pair("Profile", "fig.cmd.opt.Profile"), List<CrowdProfile>("profile"), (int)fo.Crowd.Profile);
			int arrIdx = go.AddOptionList(Pair("Arrangement", "fig.cmd.opt.Arrangement"), List<CrowdArrangement>("arrangement"), (int)fo.Crowd.Arrangement);
			go.AddOptionInteger(Pair("Seed", "fig.cmd.opt.Seed"), ref seed, Loc.T("fig.cmd.prompt.seed"));
			go.AddOptionToggle(Pair("Terrain", "fig.cmd.opt.Terrain"), ref terrain);
			GetResult r = go.Get();
			if (r == GetResult.Nothing)
			{
				break;
			}
			if (r != GetResult.Option)
			{
				return Result.Cancel;
			}
			int idx = go.OptionIndex();
			int li = go.Option().CurrentListOptionIndex;
			if (idx == dialogIdx)
			{
				openDialog = true;
				break;
			}
			if (idx == kindIdx) { fo.Kind = (FigureKind)li; }
			else if (idx == presetIdx) { FigurePersonOptions p = FigurePresets.Get(FigurePresets.Names[li]); p.Activity = fo.Person.Activity; fo.Person = p; age.CurrentValue = p.Age; fo.Kind = FigureKind.Person; }
			else if (idx == sexIdx) { fo.Person.Sex = (FigureSex)li; }
			else if (idx == actIdx) { fo.Person.Activity = (FigureActivity)li; }
			else if (idx == spIdx) { fo.Animal.Species = (AnimalSpecies)li; fo.Animal.CoatColour = AnimalCatalog.Info(fo.Animal.Species).DefaultCoat; fo.Animal.SecondaryColour = AnimalCatalog.Info(fo.Animal.Species).DefaultSecondary; fo.Kind = FigureKind.Animal; }
			else if (idx == poseIdx) { fo.Animal.Pose = (AnimalPose)li; }
			else if (idx == detIdx) { fo.Detail = (FigureDetail)li; }
			else if (idx == profIdx) { fo.Crowd.Profile = (CrowdProfile)li; }
			else if (idx == arrIdx) { fo.Crowd.Arrangement = (CrowdArrangement)li; }
			fo.Person.Age = age.CurrentValue;
			fo.Person.HeightCm = height.CurrentValue;
			fo.Crowd.Count = count.CurrentValue;
			fo.Crowd.DensityPerSquareMetre = density.CurrentValue;
			fo.Crowd.Seed = seed.CurrentValue;
			fo.SnapToGround = terrain.CurrentValue;
		}
		fo.Person.Age = age.CurrentValue;
		fo.Person.HeightCm = height.CurrentValue;
		fo.Crowd.Count = count.CurrentValue;
		fo.Crowd.DensityPerSquareMetre = density.CurrentValue;
		fo.Crowd.Seed = seed.CurrentValue;
		fo.SnapToGround = terrain.CurrentValue;
		return Result.Success;
	}

	/// <summary>Click where the figure stands; the figure follows the cursor. Enter takes the origin.</summary>
	public static bool PickPoint(RhinoDoc doc, FigureJobOptions fo, out Point3d point)
	{
		point = Point3d.Origin;
		List<(Mesh mesh, DisplayMaterial material)> preview = null;
		double facing = 0;
		try
		{
			if (fo.Kind == FigureKind.Person)
			{
				PersonFigure f = PersonBuilder.Build(fo.Person, FigureDetail.Low);
				preview = FigureWork.PreviewMeshes(doc, f.Mesh);
				facing = f.Spec.FacingDeg;
			}
			else
			{
				AnimalFigure f = AnimalBuilder.Build(fo.Animal, FigureDetail.Low);
				preview = FigureWork.PreviewMeshes(doc, f.Mesh);
				facing = f.Spec.FacingDeg;
			}
		}
		catch (TerraException)
		{
			preview = null;
		}
		GetPoint gp = new GetPoint();
		gp.SetCommandPrompt(Loc.T("fig.cmd.pickPoint"));
		gp.AcceptNothing(true);
		double heading = facing;
		if (preview != null)
		{
			gp.DynamicDraw += (s, e) =>
			{
				Transform xf = RhinoFigures.InstanceTransform(doc, e.CurrentPoint.X, e.CurrentPoint.Y, e.CurrentPoint.Z, heading, 1.0);
				e.Display.PushModelTransform(xf);
				foreach ((Mesh mesh, DisplayMaterial mat) in preview)
				{
					e.Display.DrawMeshShaded(mesh, mat);
				}
				e.Display.PopModelTransform();
			};
		}
		GetResult r;
		try
		{
			r = gp.Get();
		}
		finally
		{
			FigureWork.DisposePreview(preview); // the preview meshes and materials are native objects (AUD-2 m-9)
			preview = null;
		}
		if (r == GetResult.Point)
		{
			point = gp.Point();
			return true;
		}
		if (r == GetResult.Nothing)
		{
			point = Point3d.Origin;
			return true;
		}
		return false;
	}

	/// <summary>Select the closed curve (or surface edge) that outlines the crowd; returns its corners in model units.</summary>
	public static bool PickArea(RhinoDoc doc, out List<(double x, double y)> polygon, out string text)
	{
		polygon = null;
		text = null;
		GetObject go = new GetObject();
		go.SetCommandPrompt(Loc.T("fig.cmd.pickCurve"));
		go.GeometryFilter = ObjectType.Curve;
		go.AcceptNothing(true);
		go.EnablePreSelect(true, true);
		GetResult r = go.Get();
		if (r != GetResult.Object)
		{
			return false;
		}
		Curve c = go.Object(0).Curve();
		if (c == null || !c.IsClosed)
		{
			throw new TerraException(FigureMessages.E1322(0));
		}
		List<(double x, double y)> pts = RhinoFigures.CurvePolygon(c);
		if (pts.Count < 3)
		{
			throw new TerraException(FigureMessages.E1322(pts.Count));
		}
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		double area = CrowdPlanner.PolygonArea(pts.Select(p => new V2(p.x / upm, p.y / upm)).ToList());
		polygon = pts;
		text = Loc.F("fig.ui.crowd.area", area);
		return true;
	}
}
