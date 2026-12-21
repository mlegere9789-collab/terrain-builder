using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Terra.RhinoBuild;
using Terra.RhinoFlora;
using Terra.RhinoPlants;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Plans and plants a garden bed: choose plants for the site, lay them out inside an outline on the terrain, and make the planting calendar. Plants are instances of shared blocks; the bed carries the whole recipe so the calendar can be made again later.</summary>
public sealed class TerrainGarden : TerraCommand
{
	public override string EnglishName => "TerrainGarden";

	private sealed class Generated
	{
		public GardenPlan Plan;

		public Dictionary<string, FMesh> Meshes = new Dictionary<string, FMesh>(StringComparer.Ordinal);

		public FMesh Surface;
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		if (!FloraCommon.CheckUnits(doc))
		{
			return Result.Failure;
		}
		double upm = FloraRhinoUnits.UnitsPerMetre(doc);
		PlantsSettings s = PlantsCommon.Load();
		FloraTerrain terrain = FloraGround.FindBuilt(doc);
		try
		{
			int step = 1;
			PlantsSite.Resolved site = null;
			List<Vec2> outline = null;
			List<List<Vec2>> holes = new List<List<Vec2>>();
			while (true)
			{
				if (step == 1)
				{
					double lat;
					double lon;
					PlantsGround.SitePosition(doc, terrain, out lat, out lon);
					PlantsDialogContext ctx = PlantsCommon.Context(lat, lon);
					PlantsDialogResult dr = PlantsCommon.Ask(s, ctx);
					if (dr == null)
					{
						return Result.Cancel;
					}
					s = dr.Settings;
					PlantsCommon.Save(s);
					site = PlantsCommon.ResolveSite(doc, s, FM.Finite(dr.Latitude) ? dr.Latitude : lat, FM.Finite(dr.Longitude) ? dr.Longitude : lon);
					if (site == null)
					{
						RhinoApp.WriteLine(Loc.T("plants.cmd.noclimate"));
						return Result.Failure;
					}
					if (s.Get("Plants.List").Length == 0)
					{
						RhinoApp.WriteLine(Loc.T("plants.cmd.noplants"));
						return Result.Failure;
					}
					if (site.Assumed)
					{
						PlantsCommon.Say(PlantsMessages.ClimateAssumed(site.Climate.Koppen, SiteClimates.ZoneOf(site.Climate), site.Region == null ? "-" : PlantRegions.Name(site.Region, Localization.French)));
					}
					step = 2;
				}
				if (step == 2)
				{
					FloraPick p = FloraCommon.GetCurve("plants.cmd.pickarea", true, false, true, upm, out outline, out ObjRef picked);
					if (p == FloraPick.Back)
					{
						step = 1;
						continue;
					}
					if (p != FloraPick.Done)
					{
						return Result.Cancel;
					}
					holes.Clear();
					while (true)
					{
						List<Vec2> hole;
						ObjRef hp;
						FloraPick h = FloraCommon.GetCurve("plants.cmd.pickholes", true, true, true, upm, out hole, out hp);
						if (h == FloraPick.Skipped)
						{
							break;
						}
						if (h != FloraPick.Done)
						{
							return Result.Cancel;
						}
						holes.Add(hole);
					}
					step = 3;
				}
				if (step == 3)
				{
					if (terrain == null)
					{
						FloraPick p = FloraCommon.GetTerrain(doc, true, out terrain);
						if (p == FloraPick.Back)
						{
							step = 2;
							continue;
						}
						if (p != FloraPick.Done)
						{
							return Result.Cancel;
						}
					}
					break;
				}
			}
			return Plant(doc, s, site, outline, holes, terrain, upm);
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}

	private static Result Plant(RhinoDoc doc, PlantsSettings s, PlantsSite.Resolved site, List<Vec2> outline, List<List<Vec2>> holes, FloraTerrain terrain, double upm)
	{
		DateTime today = DateTime.Today;
		GardenInput input = PlantsSite.ToInput(s, site, today);
		input.Outline = outline;
		input.Holes = holes;
		if (s.Int("Layout.Seed") == 0)
		{
			input.Seed = (ulong)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
		}
		Func<double, double, double> ground = delegate(double x, double y)
		{
			double h = terrain.HeightAt(x * upm, y * upm);
			return double.IsNaN(h) ? double.NaN : h / upm;
		};
		Generated g = FloraCommon.Work(delegate(WorkContext ctx)
		{
			ctx.Step("ground", 0, 1);
			Generated gen = new Generated();
			double x0 = outline.Min((Vec2 p) => p.X);
			double x1 = outline.Max((Vec2 p) => p.X);
			double y0 = outline.Min((Vec2 p) => p.Y);
			double y1 = outline.Max((Vec2 p) => p.Y);
			GroundField field = GroundField.Build(x0, y0, x1, y1, Math.Max(0.1, Math.Min(0.5, (x1 - x0) / 60.0)), ground, 250000, delegate(int d, int t) { ctx.Step("ground", d, t); });
			input.Ground = field.AsFunc();
			gen.Plan = GardenPlanner.Plan(input);
			int total = gen.Plan.Blocks.Count;
			int done = 0;
			foreach (GardenBlock b in gen.Plan.Blocks)
			{
				ctx.Step("plants", done++, total);
				gen.Meshes[b.Name] = GardenPlanner.BuildBlock(b);
			}
			ctx.Step("plants", total, total);
			IList<IList<Vec2>> ih = holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList();
			gen.Surface = BedSurface.Build(outline, ih, input.Ground, 2.0, 20000, 0.005);
			return gen;
		}, delegate(WorkProgress p) { return p.Step == "ground" ? PlantsText.F("plants.cmd.ground", Math.Max(1, p.Done), Math.Max(1, p.Total)) : PlantsText.F("plants.cmd.working", p.Done, p.Total); });
		GardenPlan plan = g.Plan;
		string bedId = Guid.NewGuid().ToString("N").Substring(0, 12);
		uint undo = UndoRecord.Begin(doc, "plants.cmd.undo");
		int created = 0;
		try
		{
			Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (GardenBlock b in plan.Blocks)
			{
				bool made;
				index[b.Name] = PlantsObjects.EnsureBlock(doc, b, g.Meshes[b.Name], upm, out made);
			}
			GardenRecord bed = PlantsObjects.BedRecord(bedId, outline, holes.Select((List<Vec2> h) => (IList<Vec2>)h), s, site, input.Seed, input.Date);
			PlantsObjects.AddBed(doc, g.Surface, bed, terrain.Stamp, upm);
			foreach (GardenInstance gi in plan.Instances)
			{
				PlantsObjects.AddPlant(doc, index[gi.BlockName], PlantsObjects.RecordFor(gi, bedId), terrain.Stamp, gi.Scale, upm);
				created++;
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		PlantsCommon.SayAll(plan.Messages);
		RhinoApp.WriteLine(PlantsText.F("plants.cmd.done", created));
		RhinoApp.WriteLine(PlantsText.F("plants.eco.summary", plan.Ecology.PlantCount, plan.Ecology.SpeciesCount, Math.Round(plan.Ecology.PollinatorValue, 1), plan.Ecology.PollinatorMonths.Count, plan.Ecology.PlantCount == 0 ? 0 : (int)Math.Round(100.0 * plan.Ecology.NativeCount / plan.Ecology.PlantCount)));
		PlantsCommon.Say(PlantsMessages.CalendarReady(plan.Schedule.Count, plan.Ecology.SpeciesCount));
		string save = s.Get("Calendar.Save");
		if (save != "none")
		{
			PlantsCommon.WriteCalendar(doc, save, plan.Schedule, PlantsCommon.YearOf(s));
		}
		doc.Views.Redraw();
		return Result.Success;
	}
}
