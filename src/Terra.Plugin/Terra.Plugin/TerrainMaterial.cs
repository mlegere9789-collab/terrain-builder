using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.Materials;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Option names for the command line: letters and digits only, with the French label next to the English one.</summary>
internal static class MatOpt
{
	public static LocalizeStringPair Pair(string english, string key)
	{
		string local = new string(Loc.T(key).Where(char.IsLetterOrDigit).ToArray());
		if (local.Length == 0)
		{
			local = english;
		}
		return OptionPair.Of(english, local);
	}
}

/// <summary>Shared state and actions of TerrainMaterial and TerrainSky: apply, undo, scope search, the natural-language host.</summary>
internal static class MaterialSession
{
	public static readonly MaterialHistory History = new MaterialHistory(50);

	public static MaterialOptions Load()
	{
		Job j = TerraPlugin.Instance.LoadDefaults();
		return j.Materials ?? new MaterialOptions();
	}

	public static void Save(MaterialOptions o)
	{
		Job j = TerraPlugin.Instance.LoadDefaults();
		j.Materials = o;
		TerraPlugin.Instance.SaveDefaults(j);
	}

	public static MaterialOptions Copy(MaterialOptions o)
	{
		return new MaterialOptions { Material = o.Material, PatternScale = o.PatternScale, Rotation = o.Rotation, Tint = o.Tint, TintStrength = o.TintStrength, RoughnessShift = o.RoughnessShift, Relief = o.Relief, TextureSize = o.TextureSize, VaryPerObject = o.VaryPerObject, AutoPick = o.AutoPick, SplitPickedFaces = o.SplitPickedFaces, Seed = o.Seed, Sky = o.Sky, SkyWidth = o.SkyWidth, SkyExposure = o.SkyExposure, SkyLighting = o.SkyLighting };
	}

	public static void Say(Msg m)
	{
		RhinoApp.WriteLine(m.ToString());
	}

	public static string SkyFolder
	{
		get
		{
			return Path.Combine(TerraPlugin.Instance.SettingsDirectory, "sky");
		}
	}

	private static bool IsSurface(RhinoObject o)
	{
		return !o.IsDeleted && !o.IsLocked && !o.IsHidden && (o.ObjectType == ObjectType.Mesh || o.ObjectType == ObjectType.Brep || o.ObjectType == ObjectType.Surface || o.ObjectType == ObjectType.Extrusion || o.ObjectType == ObjectType.SubD);
	}

	/// <summary>Whole objects from the picks. A picked face of a polysurface is split off when asked (inside the caller's undo record), else a warning is shown.</summary>
	public static List<RhinoObject> Expand(RhinoDoc doc, IEnumerable<ObjRef> refs, bool split)
	{
		List<RhinoObject> result = new List<RhinoObject>();
		HashSet<Guid> seen = new HashSet<Guid>();
		foreach (IGrouping<Guid, ObjRef> g in refs.GroupBy(r => r.ObjectId))
		{
			RhinoObject obj = doc.Objects.FindId(g.Key);
			if (obj == null || !IsSurface(obj) || !seen.Add(g.Key))
			{
				continue;
			}
			List<int> faces = g.Where(r => r.GeometryComponentIndex.ComponentIndexType == ComponentIndexType.BrepFace).Select(r => r.GeometryComponentIndex.Index).Distinct().ToList();
			Brep brep = obj.Geometry as Brep;
			if (faces.Count > 0 && brep != null && faces.Count < brep.Faces.Count)
			{
				if (!split)
				{
					Say(MaterialMessages.W1304(faces.Count));
					result.Add(obj);
					continue;
				}
				int[] rest = Enumerable.Range(0, brep.Faces.Count).Except(faces).ToArray();
				Brep picked = brep.DuplicateSubBrep(faces);
				Brep remaining = brep.DuplicateSubBrep(rest);
				ObjectAttributes attrs = obj.Attributes.Duplicate();
				if (picked != null && remaining != null && doc.Objects.Replace(obj.Id, remaining))
				{
					Guid nid = doc.Objects.AddBrep(picked, attrs);
					RhinoObject added = doc.Objects.FindId(nid);
					if (added != null)
					{
						result.Add(added);
					}
					continue;
				}
			}
			result.Add(obj);
		}
		return result;
	}

	/// <summary>Puts a material on the objects. Bakes on a worker, creates the Rhino materials, maps, stamps, records history. Returns the number of objects changed.</summary>
	public static int Apply(RhinoDoc doc, IList<RhinoObject> objs, MaterialOptions o, PbrMaterial forced = null)
	{
		bool assumed;
		double upm = RhinoUnits.UnitsPerMetre(doc, out assumed);
		if (assumed)
		{
			Say(MaterialMessages.W1307(RhinoUnits.Describe(doc)));
		}
		MaterialStyle style = MaterialStyle.From(o);
		int changed = 0;
		int skipped = 0;
		List<MaterialHistory.Change> changes = new List<MaterialHistory.Change>();
		HashSet<string> createdNames = new HashSet<string>();
		HashSet<string> replaced = new HashSet<string>();
		string lastName = "";
		string lastOrientation = "";
		uint rec = UndoRecord.Begin(doc, "mat.undo.apply");
		try
		{
			// 1. decide the material and mapping of every object (cheap, no textures yet)
			List<KeyValuePair<RhinoObject, MaterialPlacement>> plan = new List<KeyValuePair<RhinoObject, MaterialPlacement>>();
			foreach (RhinoObject obj in objs)
			{
				double[] xyz;
				int[] tri;
				if (!RhinoMaterials.TryGetSurface(obj, out xyz, out tri))
				{
					skipped++;
					continue;
				}
				string layer = doc.Layers[obj.Attributes.LayerIndex].Name;
				MaterialRequest req = new MaterialRequest { MaterialId = forced != null ? forced.Id : (o.AutoPick ? "" : o.Material), Style = style, AutoPick = o.AutoPick && forced == null, ObjectKey = obj.Id.ToString("N"), NameHint = (obj.Attributes.Name ?? "") + " " + layer, UnitsPerMetre = upm };
				MaterialPlacement p = MaterialService.Prepare(xyz, tri, req);
				foreach (Msg m in p.Messages)
				{
					Say(m);
				}
				plan.Add(new KeyValuePair<RhinoObject, MaterialPlacement>(obj, p));
			}
			// 2. bake each distinct material once, on a worker thread (Esc cancels)
			Dictionary<string, BakedMaterial> bakes = new Dictionary<string, BakedMaterial>();
			foreach (MaterialPlacement distinct in plan.Select(k => k.Value).GroupBy(v => v.Material.Id + "|" + v.Style.PixelKey()).Select(g => g.First()))
			{
				MaterialPlacement dp = distinct;
				try
				{
					bakes[dp.Material.Id + "|" + dp.Style.PixelKey()] = NativeStage.Run(Loc.F("mat.work.bake", dp.Material.Id), ctx => RhinoMaterials.Bake(dp.Material, dp.Style, () => ctx.IsCancelled));
				}
				catch (OutOfMemoryException ex)
				{
					throw new TerraException(MaterialMessages.E1302(dp.Material.Id, style.Size, ex.Message));
				}
			}
			// 3. create the Rhino materials (found again by name when they exist) and put them on the objects
			foreach (KeyValuePair<RhinoObject, MaterialPlacement> kv in plan)
			{
				RhinoObject obj = kv.Key;
				MaterialPlacement p = kv.Value;
				BakedMaterial baked = bakes[p.Material.Id + "|" + p.Style.PixelKey()];
				bool created;
				Rhino.Render.RenderMaterial rm = RhinoMaterials.FindOrCreate(doc, baked, out created);
				if (created)
				{
					createdNames.Add(rm.Name);
				}
				PreviousMaterial prev = RhinoMaterials.Apply(doc, obj, p, baked, rm);
				if (prev.HadTerraMaterial == false && prev.MaterialIndex >= 0 && !string.IsNullOrEmpty(prev.Name) && !prev.Name.StartsWith(RhinoMaterials.NamePrefix, StringComparison.Ordinal))
				{
					replaced.Add(prev.Name);
				}
				changes.Add(new MaterialHistory.Change(obj.Id.ToString("N"), prev.Serialize(), p.Material.Id));
				changed++;
				lastName = p.Material.Name(Loc.French);
				lastOrientation = p.Analysis.Orientation + " (" + p.Reason + ")";
			}
		}
		finally
		{
			if (rec != 0)
			{
				doc.EndUndoRecord(rec);
			}
		}
		if (skipped > 0)
		{
			Say(MaterialMessages.W1312(skipped));
		}
		if (replaced.Count > 0)
		{
			Say(MaterialMessages.W1306(string.Join(", ", replaced.Take(4)) + (replaced.Count > 4 ? ", ..." : "")));
		}
		if (createdNames.Count > 0)
		{
			double mb = MaterialService.EstimatedEmbeddedMegabytes(style.Size, createdNames.Count);
			if (mb > 20.0)
			{
				Say(MaterialMessages.W1305(mb));
			}
		}
		History.Push(new MaterialHistory.Entry("apply", changes));
		doc.Views.Redraw();
		if (changed > 0)
		{
			Say(MaterialMessages.I1308(changed == 1 || objs.Count == 1 ? lastName : lastName + " ...", changed, lastOrientation));
		}
		return changed;
	}

	/// <summary>Brings back the previous materials of the objects (or of the last command when nothing is selected).</summary>
	public static int Undo(RhinoDoc doc, IList<RhinoObject> selected)
	{
		List<RhinoObject> targets = selected.Where(RhinoMaterials.CarriesTerraMaterial).ToList();
		if (targets.Count == 0 && selected.Count == 0 && History.CanUndo)
		{
			MaterialHistory.Entry e = History.Undo();
			foreach (MaterialHistory.Change c in e.Changes)
			{
				Guid id;
				if (Guid.TryParseExact(c.Key, "N", out id))
				{
					RhinoObject o = doc.Objects.FindId(id);
					if (o != null && RhinoMaterials.CarriesTerraMaterial(o))
					{
						targets.Add(o);
					}
				}
			}
		}
		if (targets.Count == 0)
		{
			Say(MaterialMessages.W1314());
			return 0;
		}
		int n = 0;
		uint rec = UndoRecord.Begin(doc, "mat.undo.restore");
		try
		{
			foreach (RhinoObject o in targets)
			{
				if (RhinoMaterials.Restore(doc, o))
				{
					n++;
				}
			}
		}
		finally
		{
			if (rec != 0)
			{
				doc.EndUndoRecord(rec);
			}
		}
		doc.Views.Redraw();
		Say(MaterialMessages.I1313(n));
		return n;
	}

	/// <summary>The objects a natural-language scope names.</summary>
	public static List<RhinoObject> InScope(RhinoDoc doc, MaterialScope scope, IList<RhinoObject> selection)
	{
		if (scope == MaterialScope.Selection)
		{
			return selection.ToList();
		}
		List<RhinoObject> list = new List<RhinoObject>();
		ObjectEnumeratorSettings es = new ObjectEnumeratorSettings { HiddenObjects = false, LockedObjects = false, DeletedObjects = false, NormalObjects = true };
		foreach (RhinoObject o in doc.Objects.GetObjectList(es))
		{
			if (!IsSurface(o))
			{
				continue;
			}
			if (scope == MaterialScope.Everything)
			{
				list.Add(o);
				continue;
			}
			double[] xyz;
			int[] tri;
			if (!RhinoMaterials.TryGetSurface(o, out xyz, out tri))
			{
				continue;
			}
			SurfaceAnalysis a = SurfaceAnalysis.From(xyz, tri);
			SurfaceUse hint = MaterialSearch.UseFromName((o.Attributes.Name ?? "") + " " + doc.Layers[o.Attributes.LayerIndex].Name);
			bool match;
			switch (scope)
			{
			case MaterialScope.AllWalls:
				match = hint == SurfaceUse.Wall || (hint == SurfaceUse.None && a.Orientation == SurfaceOrientation.Wall);
				break;
			case MaterialScope.AllRoofs:
				match = hint == SurfaceUse.Roof || (hint == SurfaceUse.None && a.Orientation == SurfaceOrientation.Slope);
				break;
			case MaterialScope.AllGround:
				match = hint == SurfaceUse.Ground || (hint == SurfaceUse.None && a.Orientation == SurfaceOrientation.Floor);
				break;
			case MaterialScope.AllWater:
				match = hint == SurfaceUse.Water;
				break;
			default:
				match = hint == SurfaceUse.Glass;
				break;
			}
			if (match)
			{
				list.Add(o);
			}
		}
		return list;
	}

	/// <summary>Carries out natural-language operations against the document.</summary>
	public sealed class Host : IMaterialHost
	{
		private readonly RhinoDoc _doc;

		private readonly IList<RhinoObject> _selection;

		private readonly MaterialOptions _o;

		public Host(RhinoDoc doc, IList<RhinoObject> selection, MaterialOptions o)
		{
			_doc = doc;
			_selection = selection;
			_o = o;
		}

		public int Apply(MaterialScope scope, PbrMaterial material, MaterialStyle style)
		{
			MaterialOptions o = Copy(_o);
			o.Material = material.Id;
			o.AutoPick = false;
			o.PatternScale = style.Scale;
			o.Rotation = style.RotationDeg;
			o.Tint = style.Tint;
			o.TintStrength = style.TintStrength;
			o.RoughnessShift = style.RoughnessShift;
			o.Relief = style.Relief;
			List<RhinoObject> targets = InScope(_doc, scope, _selection);
			int n = MaterialSession.Apply(_doc, targets, o, material);
			if (n > 0)
			{
				MaterialSession.Save(o);
			}
			return n;
		}

		public int Adjust(MaterialScope scope, Func<MaterialStyle, MaterialStyle> change)
		{
			List<RhinoObject> targets = InScope(_doc, scope, _selection);
			int n = 0;
			foreach (RhinoObject obj in targets)
			{
				PbrMaterial m;
				MaterialStyle st;
				MappingPlan plan;
				bool has = MaterialStamp.TryRead(k => obj.Attributes.GetUserString(k), out m, out st, out plan);
				if (!has)
				{
					// an object without a material of ours gets the usual material for its surface, then the change
					double[] xyz;
					int[] tri;
					if (!RhinoMaterials.TryGetSurface(obj, out xyz, out tri))
					{
						continue;
					}
					SurfaceAnalysis a = SurfaceAnalysis.From(xyz, tri);
					SurfaceUse hint = MaterialSearch.UseFromName((obj.Attributes.Name ?? "") + " " + _doc.Layers[obj.Attributes.LayerIndex].Name);
					m = MaterialLibrary.DefaultFor(hint != SurfaceUse.None ? hint : a.SuggestedUse);
					st = MaterialStyle.From(_o);
				}
				MaterialOptions o = Copy(_o);
				MaterialStyle ns = change(st);
				o.Material = m.Id;
				o.AutoPick = false;
				o.PatternScale = ns.Scale;
				o.Rotation = ns.RotationDeg;
				o.Tint = ns.Tint;
				o.TintStrength = ns.TintStrength;
				o.RoughnessShift = ns.RoughnessShift;
				o.Relief = ns.Relief;
				o.Seed = ns.Seed;
				n += MaterialSession.Apply(_doc, new List<RhinoObject> { obj }, o, m);
			}
			return n;
		}

		public int Undo()
		{
			return MaterialSession.Undo(_doc, _selection);
		}

		public void SetSky(SkySpec sky)
		{
			SkyCommand.ApplySky(_doc, sky, _o.SkyWidth, _o.SkyExposure, _o.SkyLighting);
		}

		public void Show(IReadOnlyList<PbrMaterial> materials)
		{
			foreach (PbrMaterial m in materials.Take(40))
			{
				RhinoApp.WriteLine(m.Id + "  " + m.Name(Loc.French));
			}
			if (materials.Count > 40)
			{
				RhinoApp.WriteLine("...");
			}
		}
	}
}

public sealed class TerrainMaterial : TerraCommand
{
	public override string EnglishName
	{
		get
		{
			return "TerrainMaterial";
		}
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		MaterialOptions o = MaterialSession.Copy(MaterialSession.Load());
		List<RhinoObject> selection = new List<RhinoObject>();
		bool openWindow = false;
		// ---- pick surfaces (options are available while picking)
		OptionToggle vary = new OptionToggle(o.VaryPerObject, Loc.T("mat.off"), Loc.T("mat.on"));
		OptionToggle auto = new OptionToggle(o.AutoPick, Loc.T("mat.off"), Loc.T("mat.on"));
		OptionToggle split = new OptionToggle(o.SplitPickedFaces, Loc.T("mat.off"), Loc.T("mat.on"));
		OptionDouble scale = new OptionDouble(o.PatternScale, 0.05, 20.0);
		OptionDouble rotation = new OptionDouble(o.Rotation, -360.0, 360.0);
		OptionDouble shine = new OptionDouble(o.RoughnessShift, -0.5, 0.5);
		OptionDouble relief = new OptionDouble(o.Relief, 0.0, 3.0);
		OptionInteger seed = new OptionInteger(o.Seed, 0, int.MaxValue);
		string[] sizeNames = { "256", "512", "1024", "2048" };
		// Back in the window returns here: the line where surfaces are picked, with its options
		pickLoop:
		while (true)
		{
			GetObject go = new GetObject();
			go.SetCommandPrompt(Loc.T("mat.cmd.select") + " [" + o.Material + "]");
			go.GeometryFilter = ObjectType.Surface | ObjectType.PolysrfFilter | ObjectType.Mesh | ObjectType.Extrusion | ObjectType.SubD;
			go.SubObjectSelect = true;
			go.GroupSelect = true;
			go.AcceptNothing(true);
			go.EnablePreSelect(true, true);
			int iMat = go.AddOption(MatOpt.Pair("Material", "mat.opt.material"), o.Material);
			int iWin = go.AddOption(MatOpt.Pair("Window", "mat.opt.window"));
			int iAsk = go.AddOption(MatOpt.Pair("Ask", "mat.opt.ask"));
			int iUndo = go.AddOption(MatOpt.Pair("Undo", "mat.opt.undo"));
			int iSky = go.AddOption(MatOpt.Pair("Sky", "mat.opt.sky"));
			go.AddOptionDouble(MatOpt.Pair("Scale", "mat.opt.scale"), ref scale);
			go.AddOptionDouble(MatOpt.Pair("Rotation", "mat.opt.rotation"), ref rotation);
			int iTint = go.AddOption(MatOpt.Pair("Tint", "mat.opt.tint"), string.IsNullOrEmpty(o.Tint) ? Loc.T("mat.none") : o.Tint);
			go.AddOptionDouble(MatOpt.Pair("Shine", "mat.opt.shine"), ref shine);
			go.AddOptionDouble(MatOpt.Pair("Relief", "mat.opt.relief"), ref relief);
			int iSize = go.AddOptionList(MatOpt.Pair("Quality", "mat.opt.quality"), sizeNames.Select(s => OptionPair.Of("Px" + s, "Px" + s)), (int)o.TextureSize);
			go.AddOptionToggle(MatOpt.Pair("Vary", "mat.opt.vary"), ref vary);
			go.AddOptionToggle(MatOpt.Pair("Auto", "mat.opt.auto"), ref auto);
			go.AddOptionToggle(MatOpt.Pair("Split", "mat.opt.split"), ref split);
			go.AddOptionInteger(MatOpt.Pair("Seed", "mat.opt.seed"), ref seed);
			int iExport = go.AddOption(MatOpt.Pair("Export", "mat.opt.export"));
			GetResult r = go.GetMultiple(1, 0);
			o.PatternScale = scale.CurrentValue;
			o.Rotation = rotation.CurrentValue;
			o.RoughnessShift = shine.CurrentValue;
			o.Relief = relief.CurrentValue;
			o.VaryPerObject = vary.CurrentValue;
			o.AutoPick = auto.CurrentValue;
			o.SplitPickedFaces = split.CurrentValue;
			o.Seed = seed.CurrentValue;
			if (r == GetResult.Object)
			{
				uint rec = UndoRecord.Begin(doc, "mat.undo.apply");
				try
				{
					selection = MaterialSession.Expand(doc, go.Objects(), o.SplitPickedFaces);
				}
				finally
				{
					if (rec != 0)
					{
						doc.EndUndoRecord(rec);
					}
				}
				break;
			}
			if (r == GetResult.Nothing)
			{
				openWindow = true;
				break;
			}
			if (r != GetResult.Option)
			{
				MaterialSession.Save(o);
				return Result.Cancel;
			}
			int idx = go.OptionIndex();
			if (idx == iMat)
			{
				ChooseMaterial(o);
			}
			else if (idx == iWin)
			{
				openWindow = true;
				break;
			}
			else if (idx == iAsk)
			{
				Ask(doc, selection, o);
			}
			else if (idx == iUndo)
			{
				MaterialSession.Undo(doc, selection);
				MaterialSession.Save(o);
				return Result.Success;
			}
			else if (idx == iSky)
			{
				ChooseSky(doc, o);
				MaterialSession.Save(o);
				return Result.Success;
			}
			else if (idx == iTint)
			{
				ChooseTint(o);
			}
			else if (idx == iSize)
			{
				int k = go.Option().CurrentListOptionIndex;
				o.TextureSize = (MaterialTextureSize)Math.Max(0, Math.Min(3, k));
			}
			else if (idx == iExport)
			{
				Export(o);
			}
		}
		// ---- the window
		while (openWindow)
		{
			MaterialDialog dlg = new MaterialDialog(o, selection.Count, false);
			MaterialDialogResult res = dlg.ShowModal(RhinoEtoApp.MainWindow);
			if (res != null && res.Action == MaterialDialogAction.Back)
			{
				o = res.Options;
				openWindow = false;
				goto pickLoop;
			}
			if (res == null || res.Action == MaterialDialogAction.Close)
			{
				if (res != null)
				{
					o = res.Options;
				}
				MaterialSession.Save(o);
				return Result.Success;
			}
			o = res.Options;
			if (res.Action == MaterialDialogAction.Apply)
			{
				if (selection.Count == 0)
				{
					GetObject pick = new GetObject();
					pick.SetCommandPrompt(Loc.T("mat.cmd.select"));
					pick.GeometryFilter = ObjectType.Surface | ObjectType.PolysrfFilter | ObjectType.Mesh | ObjectType.Extrusion | ObjectType.SubD;
					pick.SubObjectSelect = true;
					pick.AcceptNothing(true);
					if (pick.GetMultiple(1, 0) == GetResult.Object)
					{
						selection = MaterialSession.Expand(doc, pick.Objects(), o.SplitPickedFaces);
					}
				}
				if (selection.Count > 0)
				{
					MaterialSession.Save(o);
					MaterialSession.Apply(doc, selection, o);
					return Result.Success;
				}
			}
			else if (res.Action == MaterialDialogAction.Pick)
			{
				GetObject pick = new GetObject();
				pick.SetCommandPrompt(Loc.T("mat.cmd.select"));
				pick.GeometryFilter = ObjectType.Surface | ObjectType.PolysrfFilter | ObjectType.Mesh | ObjectType.Extrusion | ObjectType.SubD;
				pick.SubObjectSelect = true;
				pick.AcceptNothing(true);
				pick.EnablePreSelect(true, true);
				if (pick.GetMultiple(1, 0) == GetResult.Object)
				{
					selection = MaterialSession.Expand(doc, pick.Objects(), o.SplitPickedFaces);
				}
			}
			else if (res.Action == MaterialDialogAction.Undo)
			{
				MaterialSession.Undo(doc, selection);
				MaterialSession.Save(o);
				return Result.Success;
			}
			else if (res.Action == MaterialDialogAction.Export)
			{
				Export(o);
			}
			else if (res.Action == MaterialDialogAction.ApplySky)
			{
				MaterialSession.Save(o);
				SkyCommand.ApplySky(doc, SkyLibrary.Find(o.Sky) ?? SkyLibrary.All[0], o.SkyWidth, o.SkyExposure, o.SkyLighting);
				return Result.Success;
			}
		}
		// ---- apply with the chosen options (Enter)
		MaterialSession.Save(o);
		if (selection.Count == 0)
		{
			return Result.Cancel;
		}
		MaterialSession.Apply(doc, selection, o);
		return Result.Success;
	}

	private static void ChooseMaterial(MaterialOptions o)
	{
		GetString gs = new GetString();
		gs.SetCommandPrompt(Loc.T("mat.cmd.material"));
		gs.SetDefaultString(o.Material);
		gs.AcceptNothing(true);
		if (gs.GetLiteralString() != GetResult.String)
		{
			return;
		}
		string text = gs.StringResult().Trim();
		PbrMaterial m = MaterialLibrary.Find(text);
		if (m != null)
		{
			o.Material = m.Id;
			o.AutoPick = false;
			return;
		}
		IReadOnlyList<MaterialHit> hits = MaterialSearch.Search(text, 6);
		if (hits.Count == 0)
		{
			MaterialSession.Say(MaterialMessages.E1300(text, ""));
			return;
		}
		if (hits.Count == 1 || hits[0].Score >= hits[1].Score * 1.6)
		{
			o.Material = hits[0].Material.Id;
			o.AutoPick = false;
			RhinoApp.WriteLine(hits[0].Material.Id + "  " + hits[0].Material.Name(Loc.French));
			return;
		}
		GetOption pick = new GetOption();
		pick.SetCommandPrompt(Loc.T("mat.cmd.which"));
		pick.AcceptNothing(true);
		List<PbrMaterial> list = hits.Select(h => h.Material).ToList();
		pick.AddOptionList(MatOpt.Pair("Material", "mat.opt.material"), list.Select(x => OptionPair.Of(Compact(x.Id), Compact(x.Name(Loc.French)))), 0);
		GetResult gr = pick.Get();
		if (gr == GetResult.Option)
		{
			o.Material = list[Math.Max(0, Math.Min(list.Count - 1, pick.Option().CurrentListOptionIndex))].Id;
			o.AutoPick = false;
		}
		else if (gr == GetResult.Nothing)
		{
			o.Material = list[0].Id;
			o.AutoPick = false;
		}
	}

	private static string Compact(string s)
	{
		string t = new string(s.Where(char.IsLetterOrDigit).ToArray());
		return t.Length == 0 ? "X" : t;
	}

	private static void ChooseTint(MaterialOptions o)
	{
		GetOption go = new GetOption();
		go.SetCommandPrompt(Loc.T("mat.cmd.tint"));
		go.AcceptNothing(true);
		int cur = Math.Max(0, DialogModel.TintIndex(o.Tint));
		bool fr = Loc.French;
		go.AddOptionList(MatOpt.Pair("Tint", "mat.opt.tint"), DialogModel.Tints.Select(t => OptionPair.Of(Compact(t.NameEn), Compact(t.Name(fr)))), cur);
		int iHex = go.AddOption(MatOpt.Pair("Hex", "mat.opt.hex"));
		GetResult r = go.Get();
		if (r == GetResult.Option)
		{
			if (go.OptionIndex() == iHex)
			{
				GetString gs = new GetString();
				gs.SetCommandPrompt(Loc.T("mat.cmd.hex"));
				gs.AcceptNothing(true);
				Rgb c;
				if (gs.GetLiteralString() == GetResult.String && Rgb.TryParse(gs.StringResult(), out c))
				{
					o.Tint = c.ToHex();
				}
			}
			else
			{
				o.Tint = DialogModel.Tints[Math.Max(0, Math.Min(DialogModel.Tints.Count - 1, go.Option().CurrentListOptionIndex))].Hex;
			}
		}
	}

	private static void ChooseSky(RhinoDoc doc, MaterialOptions o)
	{
		SkyCommand.Choose(doc, o);
	}

	private static void Ask(RhinoDoc doc, List<RhinoObject> selection, MaterialOptions o)
	{
		GetString gs = new GetString();
		gs.SetCommandPrompt(Loc.T("mat.cmd.ask"));
		gs.AcceptNothing(true);
		if (gs.GetLiteralString() != GetResult.String)
		{
			return;
		}
		MaterialSession.Host host = new MaterialSession.Host(doc, selection, o);
		MaterialOperations.Outcome oc = MaterialOperations.Run(gs.StringResult(), host, MaterialStyle.From(o), Loc.French);
		RhinoApp.WriteLine(oc.Text);
		if (!oc.Done && oc.Intent != null && oc.Intent.Op == MaterialOp.Clarify)
		{
			MaterialSession.Say(MaterialMessages.W1309(string.Join(", ", oc.Intent.Candidates.Take(4))));
		}
	}

	private static void Export(MaterialOptions o)
	{
		PbrMaterial m = MaterialLibrary.Find(o.Material);
		if (m == null)
		{
			MaterialSession.Say(MaterialMessages.E1300(o.Material, ""));
			return;
		}
		string folder = Ui.PickFolder(Loc.T("mat.cmd.export"));
		if (string.IsNullOrEmpty(folder))
		{
			return;
		}
		BakedMaterial b = NativeStage.Run(Loc.F("mat.work.bake", m.Id), ctx => RhinoMaterials.Bake(m, MaterialStyle.From(o), () => ctx.IsCancelled));
		IReadOnlyList<string> files = PbrPack.Write(b, folder);
		RhinoApp.WriteLine(Loc.F("mat.cmd.exported", files.Count, folder));
	}
}

public sealed class TerrainSky : TerraCommand
{
	public override string EnglishName
	{
		get
		{
			return "TerrainSky";
		}
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		MaterialOptions o = MaterialSession.Copy(MaterialSession.Load());
		MaterialDialog dlg = new MaterialDialog(o, 0, true);
		MaterialDialogResult res = dlg.ShowModal(RhinoEtoApp.MainWindow);
		if (res == null)
		{
			return Result.Cancel;
		}
		MaterialSession.Save(res.Options);
		if (res.Action == MaterialDialogAction.ApplySky)
		{
			SkyCommand.ApplySky(doc, SkyLibrary.Find(res.Options.Sky) ?? SkyLibrary.All[0], res.Options.SkyWidth, res.Options.SkyExposure, res.Options.SkyLighting);
		}
		return Result.Success;
	}
}

internal static class SkyCommand
{
	public static void Choose(RhinoDoc doc, MaterialOptions o)
	{
		GetOption go = new GetOption();
		go.SetCommandPrompt(Loc.T("mat.cmd.sky"));
		go.AcceptNothing(true);
		bool fr = Loc.French;
		int cur = Math.Max(0, SkyLibrary.All.ToList().FindIndex(s => s.Id == o.Sky));
		go.AddOptionList(MatOpt.Pair("Sky", "mat.opt.sky"), SkyLibrary.All.Select(s => OptionPair.Of(new string(s.NameEn.Where(char.IsLetterOrDigit).ToArray()), new string(s.Name(fr).Where(char.IsLetterOrDigit).ToArray()))), cur);
		GetResult r = go.Get();
		if (r == GetResult.Option)
		{
			o.Sky = SkyLibrary.All[Math.Max(0, Math.Min(SkyLibrary.All.Count - 1, go.Option().CurrentListOptionIndex))].Id;
		}
		else if (r != GetResult.Nothing)
		{
			return;
		}
		ApplySky(doc, SkyLibrary.Find(o.Sky) ?? SkyLibrary.All[0], o.SkyWidth, o.SkyExposure, o.SkyLighting);
	}

	public static void ApplySky(RhinoDoc doc, SkySpec spec, int width, double exposure, bool lighting)
	{
		SkySpec s = spec.Clone();
		s.Exposure = exposure;
		SkyImage img = NativeStage.Run(Loc.F("mat.work.sky", s.Id), ctx => SkyBaker.Bake(s, width, () => ctx.IsCancelled));
		try
		{
			RhinoMaterials.SetSky(doc, img, MaterialSession.SkyFolder, lighting);
		}
		catch (IOException ex)
		{
			throw new TerraException(MaterialMessages.E1311(MaterialSession.SkyFolder, ex.Message));
		}
		doc.Views.Redraw();
		MaterialSession.Say(MaterialMessages.I1310(s.Name(Loc.French)));
	}
}
