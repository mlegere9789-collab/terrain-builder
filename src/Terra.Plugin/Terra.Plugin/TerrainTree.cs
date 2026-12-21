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
using Terra.RhinoBuild;
using Terra.RhinoFlora;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Plants trees on the terrain: one tree at picked points, or many inside an outline, along a curve, or on a grid. Trees are instances of shared blocks.</summary>
public sealed class TerrainTree : TerraCommand
{
	public override string EnglishName => "TerrainTree";

	private sealed class Generated
	{
		public PlantingPlan Plan;

		public Dictionary<string, FMesh> Meshes = new Dictionary<string, FMesh>(StringComparer.Ordinal);
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		if (!FloraCommon.CheckUnits(doc))
		{
			return Result.Failure;
		}
		double upm = FloraRhinoUnits.UnitsPerMetre(doc);
		FloraSettings s = FloraCommon.Load();
		FloraTerrain terrain = FloraGround.FindBuilt(doc);
		try
		{
			int step = 1;
			PlantingInput input = null;
			double latitude = double.NaN;
			double longitude = double.NaN;
			while (true)
			{
				if (step == 1)
				{
					latitude = FloraGround.SiteLatitude(doc, terrain, s.Num("Tree.Latitude"));
					longitude = FloraGround.SiteLongitude(doc, terrain);
					FloraDialogContext ctx = FloraCommon.Context(FloraMode.Tree, latitude, longitude);
					FloraDialogResult dr = FloraCommon.Ask(s, ctx);
					if (dr == null)
					{
						return Result.Cancel;
					}
					s = dr.Settings;
					FloraCommon.Save(s);
					latitude = FM.Finite(dr.Latitude) ? dr.Latitude : latitude;
					if (!FM.Finite(latitude))
					{
						RhinoApp.WriteLine(Loc.T("flora.lat.unknown"));
						return Result.Failure;
					}
					step = 2;
				}
				if (step == 2)
				{
					input = new PlantingInput();
					input.Settings = s;
					input.Latitude = latitude;
					input.Longitude = longitude;
					input.Today = DateTime.Today;
					input.Seed = (ulong)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
					FloraPick p = PickPlaces(s, upm, input);
					if (p == FloraPick.Back)
					{
						step = 1;
						continue;
					}
					if (p != FloraPick.Done)
					{
						return Result.Cancel;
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
			return Plant(doc, s, input, terrain, upm);
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}

	internal static FloraPick PickPlaces(FloraSettings s, double upm, PlantingInput input)
	{
		string pattern = s.Get("Tree.Pattern");
		if (pattern == "random" && s.Int("Tree.Count") == 1)
		{
			while (true)
			{
				GetPoint gp = new GetPoint();
				gp.SetCommandPrompt(Loc.T("flora.cmd.pickpoint"));
				gp.AcceptNothing(true);
				int back = gp.AddOption(FloraCommon.Opt("Back", "flora.opt.back"));
				int exit = gp.AddOption(FloraCommon.Opt("Exit", "flora.opt.exit"));
				GetResult r = gp.Get();
				if (r == GetResult.Nothing)
				{
					return input.Points.Count > 0 ? FloraPick.Done : FloraPick.Exit;
				}
				if (r == GetResult.Option)
				{
					int i = gp.Option().Index;
					return i == back ? FloraPick.Back : FloraPick.Exit;
				}
				if (r != GetResult.Point)
				{
					return FloraPick.Exit;
				}
				Point3d p = gp.Point();
				input.Points.Add(new Vec2(p.X / upm, p.Y / upm));
				RhinoApp.WriteLine(FloraText.F("flora.cmd.done.trees", input.Points.Count));
			}
		}
		List<Vec2> polygon;
		ObjRef picked;
		bool row = pattern == "row";
		FloraPick pr = FloraCommon.GetCurve(row ? "flora.cmd.pickrow" : "flora.cmd.pickarea", !row, false, true, upm, out polygon, out picked);
		if (pr != FloraPick.Done)
		{
			return pr;
		}
		input.Outline = polygon;
		if (!row)
		{
			while (true)
			{
				List<Vec2> hole;
				ObjRef hp;
				FloraPick h = FloraCommon.GetCurve("flora.cmd.pickholes.tree", true, true, true, upm, out hole, out hp);
				if (h == FloraPick.Skipped)
				{
					break;
				}
				if (h != FloraPick.Done)
				{
					return h;
				}
				input.Holes.Add(hole);
			}
		}
		return FloraPick.Done;
	}

	internal static int LastPlanted;

	internal static Result Plant(RhinoDoc doc, FloraSettings s, PlantingInput input, FloraTerrain terrain, double upm)
	{
		input.Ground = delegate(double x, double y)
		{
			double h = terrain.HeightAt(x * upm, y * upm);
			return double.IsNaN(h) ? double.NaN : h / upm;
		};
		Generated g = FloraCommon.Work(delegate(WorkContext ctx)
		{
			ctx.Step("ground", 0, 1);
			Generated gen = new Generated();
			gen.Plan = Planting.Plan(input);
			int total = gen.Plan.Blocks.Blocks.Count;
			int done = 0;
			foreach (BlockDef def in gen.Plan.Blocks.Blocks)
			{
				ctx.Step("trees", done++, total);
				gen.Meshes[def.Name] = TreeGenerator.Generate(def.Spec).Mesh;
			}
			ctx.Step("trees", total, total);
			return gen;
		}, delegate(WorkProgress p) { return p.Step == "ground" ? FloraText.F("flora.cmd.ground", Math.Max(1, p.Done), Math.Max(1, p.Total)) : FloraText.F("flora.cmd.working", p.Done, p.Total); });
		PlantingPlan plan = g.Plan;
		uint undo = UndoRecord.Begin(doc, "flora.cmd.undo.tree");
		int created = 0;
		try
		{
			Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (BlockDef def in plan.Blocks.Blocks)
			{
				bool made;
				index[def.Name] = FloraObjects.EnsureBlock(doc, def, g.Meshes[def.Name], upm, out made);
			}
			foreach (InstancePlan ip in plan.Blocks.Instances)
			{
				FloraRecord rec = FloraObjects.RecordFor(ip.Source, ip, plan.BlockSettings, s, input.Latitude);
				rec.Variant = ip.Variant;
				FloraObjects.AddTree(doc, index[ip.BlockName], rec, terrain.Stamp, ip.Scale, upm);
				created++;
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		LastPlanted = created;
		FloraCommon.SayAll(plan.Messages);
		RhinoApp.WriteLine(FloraText.F("flora.cmd.done.trees", created));
		doc.Views.Redraw();
		return Result.Success;
	}
}
