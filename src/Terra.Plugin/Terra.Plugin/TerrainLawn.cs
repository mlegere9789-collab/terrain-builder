using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Flora;
using Terra.RhinoBuild;
using Terra.RhinoFlora;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Makes a lawn from a closed outline: a mesh draped on the terrain, coloured from the grass mixture, the season and the mowing stripes, with a yearly water and mowing plan.</summary>
public sealed class TerrainLawn : TerraCommand
{
	public override string EnglishName => "TerrainLawn";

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
			List<Vec2> outline = null;
			List<List<Vec2>> holes = new List<List<Vec2>>();
			double latitude = double.NaN;
			double longitude = double.NaN;
			while (true)
			{
				if (step == 1)
				{
					holes.Clear();
					ObjRef picked;
					FloraPick p = FloraCommon.GetCurve("flora.cmd.picklawn", true, false, false, upm, out outline, out picked);
					if (p != FloraPick.Done)
					{
						return Result.Cancel;
					}
					while (true)
					{
						List<Vec2> hole;
						ObjRef hp;
						FloraPick h = FloraCommon.GetCurve("flora.cmd.pickholes", true, true, true, upm, out hole, out hp);
						if (h == FloraPick.Skipped)
						{
							break;
						}
						if (h == FloraPick.Back)
						{
							holes.Clear();
							break;
						}
						if (h != FloraPick.Done)
						{
							return Result.Cancel;
						}
						holes.Add(hole);
					}
					step = 2;
				}
				if (step == 2)
				{
					if (terrain == null)
					{
						FloraPick p = FloraCommon.GetTerrain(doc, true, out terrain);
						if (p == FloraPick.Back)
						{
							step = 1;
							continue;
						}
						if (p != FloraPick.Done)
						{
							return Result.Cancel;
						}
					}
					step = 3;
				}
				if (step == 3)
				{
					string bad = Poly.Validate(outline, holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList());
					if (bad != null)
					{
						FloraCommon.Say(FloraMessages.BadOutline(bad));
						step = 1;
						continue;
					}
					latitude = FloraGround.SiteLatitude(doc, terrain, s.Num("Tree.Latitude"));
					longitude = FloraGround.SiteLongitude(doc, terrain);
					FloraDialogContext ctx = FloraCommon.Context(FloraMode.Lawn, latitude, longitude);
					ctx.TitleKey = "flora.lawn.title";
					ctx.IntroKey = "flora.lawn.intro";
					ctx.NextKey = "flora.button.make";
					ctx.CanGoBack = true;
					ctx.AreaM2 = Poly.NetArea(outline, holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList());
					FloraDialogResult dr = FloraCommon.Ask(s, ctx);
					if (dr == null)
					{
						return Result.Cancel;
					}
					s = dr.Settings;
					FloraCommon.Save(s);
					if (dr.Back)
					{
						step = 1;
						continue;
					}
					latitude = FM.Finite(dr.Latitude) ? dr.Latitude : latitude;
					if (!FM.Finite(latitude))
					{
						RhinoApp.WriteLine(Loc.T("flora.lat.unknown"));
						return Result.Failure;
					}
					break;
				}
			}
			return Build(doc, s, outline, holes, terrain, latitude, upm, longitude);
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}

	internal static Result Build(RhinoDoc doc, FloraSettings s, List<Vec2> outline, List<List<Vec2>> holes, FloraTerrain terrain, double latitude, double upm, double longitude = double.NaN)
	{
		LawnResult res = FloraCommon.Work(delegate(WorkContext ctx)
		{
			return LawnWork.Build(s, outline, holes, terrain, latitude, upm, DateTime.Today, ctx, longitude);
		}, delegate(WorkProgress p) { return p.Step == "ground" ? FloraText.F("flora.cmd.ground", p.Done, p.Total) : Loc.T("flora.cmd.working.lawn"); });
		FloraSettings sv = s;
		LawnSpec spec = sv.ToLawnSpec(latitude, DateTime.Today, outline, holes, null, longitude);
		FloraRecord rec = FloraObjects.RecordFor(spec, sv, latitude, longitude);
		rec.Seed = spec.Seed;
		uint undo = UndoRecord.Begin(doc, "flora.cmd.undo.lawn");
		try
		{
			FloraObjects.AddLawn(doc, res, rec, terrain.Stamp, upm);
			if (res.Tufts.Count > 0)
			{
				FloraObjects.AddTufts(doc, res, terrain.Stamp, upm);
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		FloraCommon.SayAll(res.Messages);
		FloraCommon.Say(FloraMessages.LawnBuilt(res.Area, res.Triangles, FloraText.SeedText(new LawnResultSeed(res.SeedKg))));
		RhinoApp.WriteLine(FloraText.F("flora.cmd.done.lawn", Math.Round(res.Area, 1)));
		RhinoApp.WriteLine(FloraText.F("flora.plan.water", Math.Round(res.Plan.AnnualIrrigationGrossMm, 0), Math.Round(res.Plan.AnnualWaterM3(res.Area), 1)));
		RhinoApp.WriteLine(FloraText.F("flora.plan.mowings", Math.Round(res.Plan.AnnualMowings, 0)));
		doc.Views.Redraw();
		return Result.Success;
	}
}

/// <summary>The worker-thread part of making a lawn: terrain sampling and meshing. It touches no Rhino document and only uses standalone mesh copies.</summary>
internal static class LawnWork
{
	public static LawnResult Build(FloraSettings s, List<Vec2> outline, List<List<Vec2>> holes, FloraTerrain terrain, double latitude, double upm, DateTime today, WorkContext ctx, double longitude = double.NaN)
	{
		LawnSpec spec = s.ToLawnSpec(latitude, today, outline, holes, null, longitude);
		spec.Seed = 1;
		double x0 = outline.Min((Vec2 p) => p.X);
		double x1 = outline.Max((Vec2 p) => p.X);
		double y0 = outline.Min((Vec2 p) => p.Y);
		double y1 = outline.Max((Vec2 p) => p.Y);
		GroundField field = GroundField.Build(x0, y0, x1, y1, Math.Max(0.1, spec.MaxEdge * 0.5), delegate(double x, double y)
		{
			double h = terrain.HeightAt(x * upm, y * upm);
			return double.IsNaN(h) ? double.NaN : h / upm;
		}, 250000, delegate(int d, int t) { ctx.Step("ground", d, t); });
		spec.Ground = field.AsFunc();
		ctx.Step("lawn", 0, 1);
		return LawnBuilder.Build(spec);
	}
}
