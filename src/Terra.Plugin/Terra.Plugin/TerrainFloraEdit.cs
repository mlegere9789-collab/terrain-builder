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

/// <summary>Edits trees and lawns made by TerrainTree and TerrainLawn: species, size, season and detail of trees; mixture, mowing, watering and stripes of lawns. Only what changed is rebuilt.</summary>
public sealed class TerrainFloraEdit : TerraCommand
{
	public override string EnglishName => "TerrainFloraEdit";

	private static readonly string[] TreeHidden = new string[] { "Tree.Count", "Tree.Pattern", "Tree.Spacing", "Tree.MinSpacingFactor", "Tree.MaxTriangles", "Tree.MaxInstances", "Tree.ClimateCheck" };

	private static readonly string[] LawnHidden = new string[] { "Lawn.Blades", "Lawn.BladesDensity", "Lawn.MaxBlades", "Lawn.MaxTriangles", "Lawn.Lift", "Lawn.SteepDegrees" };

	private sealed class Item
	{
		public RhinoObject Object;

		public FloraRecord Old;

		public FloraRecord New;

		public EditEffect Effect;

		public BlockDef Block;

		public InstancePlan Instance;

		public LawnResult Lawn;
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		if (!FloraCommon.CheckUnits(doc))
		{
			return Result.Failure;
		}
		double upm = FloraRhinoUnits.UnitsPerMetre(doc);
		List<RhinoObject> selected;
		List<FloraRecord> records;
		while (true)
		{
			GetObject go = new GetObject();
			go.SetCommandPrompt(Loc.T("flora.cmd.select"));
			go.SubObjectSelect = false;
			go.AcceptNothing(true);
			go.EnablePreSelect(true, true);
			go.SetCustomGeometryFilter(delegate(RhinoObject o, GeometryBase g, ComponentIndex ci) { return FloraObjects.IsFlora(o); });
			go.AddOption(FloraCommon.Opt("Exit", "flora.opt.exit"));
			GetResult r = go.GetMultiple(1, 0);
			if (r != GetResult.Object)
			{
				return Result.Cancel;
			}
			selected = new List<RhinoObject>();
			records = new List<FloraRecord>();
			for (int i = 0; i < go.ObjectCount; i++)
			{
				RhinoObject o = go.Object(i).Object();
				FloraRecord rec = FloraObjects.Read(o);
				if (rec != null)
				{
					selected.Add(o);
					records.Add(rec);
				}
			}
			if (selected.Count == 0)
			{
				FloraCommon.Say(FloraMessages.NotFlora());
				continue;
			}
			if (records.Select((FloraRecord x) => x.Kind).Distinct().Count() > 1)
			{
				RhinoApp.WriteLine(Loc.T("flora.edit.mixed"));
				continue;
			}
			break;
		}
		FloraKind kind = records[0].Kind;
		FloraSettings before = FloraEdit.ToSettings(records[0]);
		FloraSettings after = FloraEdit.ToSettings(records[0]);
		FloraDialogContext ctx = FloraCommon.Context(kind == FloraKind.Tree ? FloraMode.Tree : FloraMode.Lawn, FM.Finite(records[0].Latitude) ? records[0].Latitude : FloraGround.SiteLatitude(doc, null, double.NaN), FM.Finite(records[0].Longitude) ? records[0].Longitude : FloraGround.SiteLongitude(doc, null));
		ctx.TitleKey = "flora.edit.title";
		ctx.IntroKey = "flora.edit.intro";
		ctx.NextKey = "flora.button.apply";
		foreach (string h in (kind == FloraKind.Tree ? TreeHidden : LawnHidden))
		{
			ctx.Hidden.Add(h);
		}
		if (kind == FloraKind.Lawn)
		{
			ctx.AreaM2 = Poly.NetArea(records[0].Outer, records[0].Holes.Select((List<Vec2> hh) => (IList<Vec2>)hh).ToList());
		}
		FloraDialogResult dr = FloraCommon.Ask(after, ctx);
		if (dr == null)
		{
			return Result.Cancel;
		}
		after = dr.Settings;
		return ApplyEdits(doc, selected, records, kind, before, after, dr.Latitude, upm, ctx.Longitude);
	}

	/// <summary>Changes the selected trees or lawns from the settings before to the settings after. Used by the dialog above and by the natural-language commands.</summary>
	internal static Result ApplyEdits(RhinoDoc doc, List<RhinoObject> selected, List<FloraRecord> records, FloraKind kind, FloraSettings before, FloraSettings after, double dialogLatitude, double upm, double dialogLongitude = double.NaN)
	{
		List<Item> items = new List<Item>();
		for (int i = 0; i < selected.Count; i++)
		{
			Item it = new Item();
			it.Object = selected[i];
			it.Old = records[i];
			it.New = FloraEdit.Apply(records[i], before, after);
			it.New.Validate();
			it.Effect = FloraEdit.Classify(it.Old, it.New);
			items.Add(it);
		}
		List<Item> work = items.Where((Item x) => x.Effect != EditEffect.None).ToList();
		if (work.Count == 0)
		{
			RhinoApp.WriteLine(Loc.T("flora.cmd.nothing"));
			return Result.Success;
		}
		FloraTerrain terrain = null;
		try
		{
			double latFallback = dialogLatitude;
			foreach (Item it in work.Where((Item x) => x.Effect == EditEffect.Block))
			{
				// no latitude is assumed: a tree whose place is not known is refused by the planner (E1405), as in TerrainTree
				BlockSettings bs = FloraEdit.ToBlockSettings(it.New, latFallback, DateTime.Today);
				BlockPlan plan = BlockPlanner.Plan(new PlantRequest[] { FloraEdit.ToRequest(it.New) }, bs);
				it.Block = plan.Blocks[0];
				it.Instance = plan.Instances[0];
				it.New.BlockName = it.Instance.BlockName;
				it.New.Variant = it.Instance.Variant;
			}
			List<Item> lawns = work.Where((Item x) => x.Effect == EditEffect.Recolour || x.Effect == EditEffect.Rebuild).ToList();
			if (lawns.Count > 0)
			{
				FloraPick p = FloraCommon.GetTerrain(doc, false, out terrain);
				if (p != FloraPick.Done)
				{
					return Result.Cancel;
				}
			}
			double lat = latFallback;
			double lon = FM.Finite(dialogLongitude) ? dialogLongitude : FloraGround.SiteLongitude(doc, terrain);
			Dictionary<string, FMesh> meshes = new Dictionary<string, FMesh>(StringComparer.Ordinal);
			FloraTerrain terr = terrain;
			FloraCommon.Work(delegate(WorkContext ctx2)
			{
				int total = work.Count;
				int done = 0;
				foreach (Item it in work)
				{
					ctx2.Step("trees", done++, total);
					if (it.Block != null && !meshes.ContainsKey(it.Block.Name))
					{
						meshes[it.Block.Name] = TreeGenerator.Generate(it.Block.Spec).Mesh;
					}
					if (it.Effect == EditEffect.Recolour || it.Effect == EditEffect.Rebuild)
					{
						FloraRecord r = it.New;
						List<Vec2> outline = r.Outer;
						double x0 = outline.Min((Vec2 q) => q.X);
						double x1 = outline.Max((Vec2 q) => q.X);
						double y0 = outline.Min((Vec2 q) => q.Y);
						double y1 = outline.Max((Vec2 q) => q.Y);
						GroundField field = GroundField.Build(x0, y0, x1, y1, Math.Max(0.1, r.MaxEdge * 0.5), delegate(double x, double y)
						{
							double h = terr.HeightAt(x * upm, y * upm);
							return double.IsNaN(h) ? double.NaN : h / upm;
						});
						LawnSpec spec = FloraEdit.ToSpec(r, field.AsFunc(), lat, DateTime.Today, lon);
						it.Lawn = LawnBuilder.Build(spec);
					}
				}
				ctx2.Step("trees", total, total);
				return 0;
			}, delegate(WorkProgress p) { return FloraText.F("flora.cmd.working", p.Done, p.Total); });
			uint undo = UndoRecord.Begin(doc, "flora.cmd.undo.edit");
			int trees = 0;
			int lawnCount = 0;
			try
			{
				foreach (Item it in work)
				{
					if (kind == FloraKind.Tree)
					{
						double ratio = BlockPlanner.BucketRatio(it.New.HeightTolerance);
						InstanceObject io = it.Object as InstanceObject;
						if (it.Effect == EditEffect.Block)
						{
							bool made;
							int idx = FloraObjects.EnsureBlock(doc, it.Block, meshes[it.Block.Name], upm, out made);
							FloraObjects.ReplaceTree(doc, io, idx, it.New, it.Instance.Scale, upm);
						}
						else
						{
							double nominal = BlockPlanner.NominalHeight(BlockPlanner.BucketIndex(it.New.Height, ratio), ratio);
							FloraObjects.TransformTree(doc, io, it.New, it.New.Height / nominal, upm);
						}
						trees++;
					}
					else
					{
						if (it.Lawn != null)
						{
							FloraObjects.ReplaceLawn(doc, it.Object, it.Lawn, it.New, upm);
							FloraCommon.SayAll(it.Lawn.Messages);
						}
						else
						{
							FloraObjects.UpdateRecord(doc, it.Object, it.New);
						}
						lawnCount++;
					}
				}
				FloraObjects.PurgeUnusedBlocks(doc);
			}
			finally
			{
				doc.EndUndoRecord(undo);
			}
			if (trees > 0)
			{
				FloraCommon.Say(FloraMessages.TreesUpdated(trees));
			}
			if (lawnCount > 0)
			{
				FloraCommon.Say(FloraMessages.LawnUpdated(lawnCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			}
			RhinoApp.WriteLine(FloraText.F("flora.cmd.done.edit", work.Count));
			doc.Views.Redraw();
			return Result.Success;
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}
}
