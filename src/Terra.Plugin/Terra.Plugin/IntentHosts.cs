using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.City;
using Terra.Core;
using Terra.Figures;
using Terra.Materials;
using Terra.Flora;
using Terra.Intent;
using Terra.RhinoBuild;
using Terra.RhinoFlora;
using Terra.Sun;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// The document side of the natural-language plans: a record of everything the plan changes (its own, because RhinoDoc.BeginUndoRecord does nothing inside a running
/// command), so that the dialog's Undo and the roll-back of a plan that fails half way take the changes back for real, and the services that carry out the steps by calling
/// the same code as the module commands (compile-only here; the Rhino verification steps list what the owner checks).
/// </summary>
internal sealed class PluginIntentHost : IIntentHost
{
	private readonly RhinoDoc _doc;

	private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

	private RhinoPlanRecorder _recorder;

	public PluginIntentHost(RhinoDoc doc)
	{
		_doc = doc;
		List<RhinoObject> selection = doc.Objects.GetSelectedObjects(false, false).ToList();
		_services[typeof(IMaterialHost)] = new MaterialSession.Host(doc, selection, MaterialSession.Copy(MaterialSession.Load()));
		_services[typeof(IFigureIntentHost)] = new FigureIntentHost(doc);
		_services[typeof(IFloraIntentHost)] = new FloraIntentHost(doc);
		_services[typeof(ISunIntentHost)] = new SunIntentHost(doc);
		_services[typeof(ICityIntentHost)] = new CityIntentHost(doc);
		_services[typeof(IPlaceIntentHost)] = new PlaceIntentHost();
		_services[typeof(IGeometryIntentHost)] = new RhinoGeometryHost(doc);
		_services[typeof(IModuleIntentHost)] = new ModuleCommandHost();
		_services[typeof(ITerrainIntentHost)] = new TerrainCommandHost();
		_services[typeof(ISettingsIntentHost)] = new SettingsIntentHost();
		_services[typeof(ILayerIntentHost)] = new LayerIntentHost(doc);
	}

	public T Service<T>() where T : class
	{
		return _services.TryGetValue(typeof(T), out object o) ? (T)o : null;
	}

	public void BeginPlan(string title)
	{
		_recorder?.Dispose();
		_recorder = new RhinoPlanRecorder(_doc);
		_recorder.Start();
	}

	public void EndPlan()
	{
		_recorder?.Stop();
	}

	/// <summary>Takes back what the plan changed, from the record. True only when every recorded change was taken back; what stayed is written to the command line.</summary>
	public bool UndoPlan()
	{
		// a command that a step queued to start later must not start for a plan that is taken back
		ScriptLauncher.Cancel();
		if (_recorder == null)
		{
			return false;
		}
		Terra.Core.JournalReport report = _recorder.Undo();
		_recorder.Dispose();
		_recorder = null;
		foreach (string problem in report.Problems)
		{
			RhinoApp.WriteLine(Loc.T("intent.undo.stayed") + " " + problem);
		}
		return report.Complete;
	}

	public void Report(string text)
	{
		RhinoApp.WriteLine(text);
	}
}

internal sealed class FigureIntentHost : IFigureIntentHost
{
	private readonly RhinoDoc _doc;

	public FigureIntentHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	private static FigureJobOptions Options()
	{
		return TerraPlugin.Instance.LoadDefaults().Figures;
	}

	public int AddPeople(FigurePersonOptions person, int count)
	{
		FigureJobOptions fo = Options();
		fo.Kind = FigureKind.Person;
		fo.Person = person;
		List<Msg> messages = new List<Msg>();
		int n = 0;
		for (int i = 0; i < count; i++)
		{
			if (!FigureCommands.PickPoint(_doc, fo, out Point3d at))
			{
				break;
			}
			FigureWork.PlacePerson(_doc, person, fo, at, null, messages);
			n++;
		}
		FigureWork.Report(messages);
		_doc.Views.Redraw();
		return n;
	}

	public int AddAnimals(FigureAnimalOptions animal, int count)
	{
		FigureJobOptions fo = Options();
		fo.Kind = FigureKind.Animal;
		fo.Animal = animal;
		List<Msg> messages = new List<Msg>();
		int n = 0;
		for (int i = 0; i < count; i++)
		{
			if (!FigureCommands.PickPoint(_doc, fo, out Point3d at))
			{
				break;
			}
			FigureWork.PlaceAnimal(_doc, animal, fo, at, null, messages);
			n++;
		}
		FigureWork.Report(messages);
		_doc.Views.Redraw();
		return n;
	}

	public int AddCrowd(FigureCrowdOptions crowd)
	{
		FigureJobOptions fo = Options();
		fo.Kind = FigureKind.Crowd;
		fo.Crowd = crowd;
		if (!FigureCommands.PickArea(_doc, out List<(double x, double y)> area, out string text))
		{
			return 0;
		}
		List<Msg> messages = new List<Msg>();
		FigureWork.PlaceCrowd(_doc, area, fo, 0.0, messages);
		FigureWork.Report(messages);
		_doc.Views.Redraw();
		return crowd.Count > 0 ? crowd.Count : 1;
	}

	public int EditSelectedPeople(IReadOnlyList<FigureEdit> edits)
	{
		int n = 0;
		List<Msg> messages = new List<Msg>();
		foreach (RhinoObject obj in _doc.Objects.GetSelectedObjects(false, false).ToList())
		{
			InstanceObject inst = obj as InstanceObject;
			if (inst == null)
			{
				continue;
			}
			FigureKind kind;
			FigurePersonOptions person;
			FigureAnimalOptions animal;
			FigureDetail detail;
			try
			{
				kind = RhinoFigures.ReadStamp(obj, out person, out animal, out detail);
			}
			catch (TerraException)
			{
				continue;
			}
			if (kind != FigureKind.Person || person == null)
			{
				continue;
			}
			FigurePersonOptions edited = person;
			foreach (FigureEdit e in edits)
			{
				edited = FigureEditor.Apply(edited, e);
			}
			FigureJobOptions fo = Options();
			fo.Kind = FigureKind.Person;
			fo.Detail = detail;
			fo.Person = edited;
			Transform old = inst.InstanceXform;
			Point3d at = new Point3d(old.M03, old.M13, old.M23);
			FigureWork.PlacePerson(_doc, edited, fo, at, at.Z, messages);
			_doc.Objects.Delete(obj, true);
			n++;
		}
		FigureWork.Report(messages);
		_doc.Views.Redraw();
		return n;
	}
}

internal sealed class FloraIntentHost : IFloraIntentHost
{
	private readonly RhinoDoc _doc;

	public FloraIntentHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

	public int Run(FloraRequest r)
	{
		if (!FloraCommon.CheckUnits(_doc))
		{
			return 0;
		}
		switch (r.Mode)
		{
		case "tree.add":
			return AddTrees(r);
		case "lawn.add":
			return AddLawn(r);
		case "tree.edit":
			return Edit(FloraKind.Tree, r);
		case "lawn.edit":
			return Edit(FloraKind.Lawn, r);
		}
		return 0;
	}

	private int AddTrees(FloraRequest r)
	{
		double upm = FloraRhinoUnits.UnitsPerMetre(_doc);
		FloraSettings s = FloraCommon.Load();
		s.Set("Tree.Species", r.SpeciesId);
		if (r.Height != null)
		{
			s.Set("Tree.Height", N(r.Height.Value));
		}
		s.Set("Tree.Count", r.Count.ToString(CultureInfo.InvariantCulture));
		s.Set("Tree.Pattern", r.Pattern.Length > 0 ? r.Pattern : "random");
		s.Set("Tree.Season", r.Season.Length > 0 ? r.Season : "auto");
		FloraTerrain terrain = FloraGround.FindBuilt(_doc);
		try
		{
			double latitude = FloraGround.SiteLatitude(_doc, terrain, s.Num("Tree.Latitude"));
			if (double.IsNaN(latitude))
			{
				RhinoApp.WriteLine(Loc.T("flora.lat.unknown"));
				return 0;
			}
			PlantingInput input = new PlantingInput { Settings = s, Latitude = latitude, Longitude = FloraGround.SiteLongitude(_doc, terrain), Today = DateTime.Today, Seed = (ulong)(DateTime.UtcNow.Ticks & 0x7FFFFFFF) };
			if (TerrainTree.PickPlaces(s, upm, input) != FloraPick.Done)
			{
				return 0;
			}
			if (terrain == null && FloraCommon.GetTerrain(_doc, false, out terrain) != FloraPick.Done)
			{
				return 0;
			}
			TerrainTree.LastPlanted = 0;
			Result res = TerrainTree.Plant(_doc, s, input, terrain, upm);
			return res == Result.Success ? TerrainTree.LastPlanted : 0;
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}

	private int AddLawn(FloraRequest r)
	{
		double upm = FloraRhinoUnits.UnitsPerMetre(_doc);
		FloraSettings s = FloraCommon.Load();
		if (r.MowHeight != null)
		{
			s.Set("Lawn.MowHeight", N(r.MowHeight.Value * 1000.0));
		}
		if (r.Irrigation.Length > 0)
		{
			s.Set("Lawn.Irrigation", r.Irrigation);
		}
		FloraTerrain terrain = FloraGround.FindBuilt(_doc);
		try
		{
			if (FloraCommon.GetCurve("flora.cmd.picklawn", true, false, false, upm, out List<Vec2> outline, out ObjRef picked) != FloraPick.Done)
			{
				return 0;
			}
			if (terrain == null && FloraCommon.GetTerrain(_doc, false, out terrain) != FloraPick.Done)
			{
				return 0;
			}
			double latitude = FloraGround.SiteLatitude(_doc, terrain, s.Num("Tree.Latitude"));
			if (double.IsNaN(latitude))
			{
				RhinoApp.WriteLine(Loc.T("flora.lat.unknown"));
				return 0;
			}
			List<List<Vec2>> holes = new List<List<Vec2>>();
			string bad = Terra.Flora.Poly.Validate(outline, holes.Select(h => (IList<Vec2>)h).ToList());
			if (bad != null)
			{
				FloraCommon.Say(FloraMessages.BadOutline(bad));
				return 0;
			}
			return TerrainLawn.Build(_doc, s, outline, holes, terrain, latitude, upm, FloraGround.SiteLongitude(_doc, terrain)) == Result.Success ? 1 : 0;
		}
		finally
		{
			if (terrain != null)
			{
				terrain.Dispose();
			}
		}
	}

	private int Edit(FloraKind kind, FloraRequest r)
	{
		double upm = FloraRhinoUnits.UnitsPerMetre(_doc);
		IEnumerable<RhinoObject> source = r.AllObjects ? FloraObjects.All(_doc) : _doc.Objects.GetSelectedObjects(false, false).Where(o => FloraObjects.IsFlora(o));
		int n = 0;
		double lat = FloraGround.SiteLatitude(_doc, null, double.NaN);
		foreach (RhinoObject obj in source.ToList())
		{
			FloraRecord rec = FloraObjects.Read(obj);
			if (rec == null || rec.Kind != kind)
			{
				continue;
			}
			FloraSettings before = FloraEdit.ToSettings(rec);
			FloraSettings after = FloraEdit.ToSettings(rec);
			if (kind == FloraKind.Tree)
			{
				if (r.Height != null)
				{
					after.Set("Tree.Height", N(Math.Max(0.5, Math.Min(120.0, r.Height.Apply(rec.Height)))));
				}
				if (r.SpeciesId.Length > 0)
				{
					after.Set("Tree.Species", r.SpeciesId);
				}
				if (r.Season.Length > 0)
				{
					after.Set("Tree.Season", r.Season);
				}
			}
			else
			{
				if (r.MowHeight != null)
				{
					double mm = r.MowHeight.Apply(rec.MowHeight / 1000.0) * 1000.0;
					after.Set("Lawn.MowHeight", N(Math.Max(10.0, Math.Min(150.0, mm))));
				}
				if (r.Irrigation.Length > 0)
				{
					after.Set("Lawn.Irrigation", r.Irrigation);
				}
			}
			Result res = TerrainFloraEdit.ApplyEdits(_doc, new List<RhinoObject> { obj }, new List<FloraRecord> { rec }, kind, before, after, lat, upm, FloraGround.SiteLongitude(_doc, null));
			if (res == Result.Success)
			{
				n++;
			}
		}
		return n;
	}
}

internal sealed class SunIntentHost : ISunIntentHost
{
	private readonly RhinoDoc _doc;

	public SunIntentHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	public bool Run(SunRequest r)
	{
		Job job = TerraPlugin.Instance.LoadDefaults();
		SunOptions o = JsonSerializer.Deserialize<SunOptions>(JsonSerializer.Serialize(job.Sun));
		if (r.Date.Length > 0)
		{
			o.Date = r.Date;
		}
		if (r.Time.Length > 0)
		{
			o.Time = r.Time;
		}
		if (r.FirstDate.Length > 0)
		{
			o.FirstDate = r.FirstDate;
			o.LastDate = r.LastDate.Length > 0 ? r.LastDate : r.FirstDate;
		}
		if (!double.IsNaN(r.Latitude) && !double.IsNaN(r.Longitude))
		{
			o.PlaceMode = SunPlaceMode.Manual;
			o.Latitude = r.Latitude;
			o.Longitude = r.Longitude;
			o.TimeZone = "";
		}
		SunAction action = r.Kind == "shadows" ? SunAction.Shadows : r.Kind == "hours" ? SunAction.Hours : r.Kind == "series" ? SunAction.Series : SunAction.SetSun;
		return SunActions.Run(_doc, action, o) == Result.Success;
	}
}

internal sealed class CityIntentHost : ICityIntentHost
{
	private readonly RhinoDoc _doc;

	public CityIntentHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	public int Run(CityIntentRequest r)
	{
		switch (r.Action)
		{
		case "update":
			return ScriptLauncher.Defer("_TerrainCityUpdate") ? 1 : -1;
		case "report":
			return ScriptLauncher.Defer("_TerrainCityReport") ? 1 : -1;
		case "build":
			return ScriptLauncher.Defer("_TerrainCity") ? 1 : -1;
		case "export":
			{
				CityModel m = CityCommands.RequireModel(_doc);
				return m != null && TerrainCityExport.ExportModel(m, r.Format, _doc) ? 1 : -1;
			}
		default:
			return Edit(r);
		}
	}

	private int Edit(CityIntentRequest r)
	{
		CityModel model = CityCommands.RequireModel(_doc);
		if (model == null)
		{
			return 0;
		}
		List<string> ids = r.AllObjects ? model.Objects.Where(o => o.Kind == CityKind.Building).Select(o => o.Id).ToList() : _doc.Objects.GetSelectedObjects(false, false).Select(o => RhinoCity.IdOf(o)).Where(i => i.Length > 0).Distinct().ToList();
		CityEditor ed = new CityEditor(model);
		bool fromDoc = CityCommands.StoredFromDocument(_doc);
		int n = 0;
		List<string> changed = new List<string>();
		List<string> removed = new List<string>();
		foreach (string id in ids)
		{
			CityObject o = model.Find(id);
			if (o == null)
			{
				continue;
			}
			EditResult last = null;
			if (r.Height != null)
			{
				last = ed.SetHeight(id, Math.Max(0.2, Math.Min(1000.0, r.Height.Apply(o.Height))));
			}
			if (r.Roof.Length > 0 && Enum.TryParse(r.Roof, out RoofType rt) && (last == null || last.Ok))
			{
				last = ed.SetRoof(id, rt, rt == RoofType.Flat ? 0.0 : 30.0);
			}
			if (r.Lock.HasValue && (last == null || last.Ok))
			{
				last = ed.SetLocked(id, r.Lock.Value);
			}
			if (r.Delete && (last == null || last.Ok))
			{
				last = ed.Delete(id);
				if (last.Ok)
				{
					removed.Add(id);
				}
			}
			if (last != null)
			{
				RhinoApp.WriteLine(last.Message.ToString());
				if (last.Ok)
				{
					n++;
					changed.Add(id);
				}
			}
		}
		if (n > 0)
		{
			RhinoCity.SaveModel(_doc, model);
			if (removed.Count > 0)
			{
				RhinoCity.Remove(_doc, new HashSet<string>(removed, StringComparer.Ordinal));
			}
			IEnumerable<string> refresh = changed.Except(removed);
			if (refresh.Any())
			{
				CityCommands.Refresh(_doc, model, refresh, fromDoc);
			}
		}
		_doc.Views.Redraw();
		return n;
	}
}

internal sealed class PlaceIntentHost : IPlaceIntentHost
{
	public bool Locate(double latitude, double longitude, string label)
	{
		Job job = TerraPlugin.Instance.LoadDefaults();
		job.Place.Position = latitude.ToString("0.######", CultureInfo.InvariantCulture) + ", " + longitude.ToString("0.######", CultureInfo.InvariantCulture);
		job.Place.Text = label ?? "";
		TerraPlugin.Instance.SaveDefaults(job);
		RhinoApp.WriteLine(Loc.F("intent.place.set", label ?? "", job.Place.Position));
		return true;
	}
}

/// <summary>Runs the command of a module that has its own window (the site report, the garden tools, the render commands). The values of the request were put into the saved settings before, so the window opens with them.</summary>
internal sealed class ModuleCommandHost : IModuleIntentHost
{
	public bool Run(string operationId, IDictionary<string, string> slots, out string message)
	{
		string command = TerrainMacros.MacroFor(operationId, slots);
		if (command.Length == 0)
		{
			message = Loc.T("intent.module.unknown");
			return false;
		}
		bool ran = ScriptLauncher.Defer(command);
		message = ran ? Loc.T(operationId.StartsWith("env.", StringComparison.Ordinal) ? "intent.module.reportOpened" : "intent.module.opened") : Loc.T(operationId.StartsWith("env.", StringComparison.Ordinal) ? "intent.module.reportFailed" : "intent.module.failed");
		return ran;
	}
}

/// <summary>Starts a command of the plug-in for the terrain itself (build, audit, export ...) when the plan has finished; a running command cannot start another one.</summary>
internal sealed class TerrainCommandHost : ITerrainIntentHost
{
	public bool Run(TerrainRequest request, out string message)
	{
		if (request.Macro.Length == 0)
		{
			message = Loc.T("intent.module.unknown");
			return false;
		}
		bool ran = ScriptLauncher.Defer(request.Macro);
		message = ran ? Loc.F("intent.terrain.started", request.Macro.TrimStart('_')) : Loc.T("intent.module.failed");
		return ran;
	}
}

/// <summary>The saved settings of the plug-in: the job defaults and the settings of the plant tools.</summary>
internal sealed class SettingsIntentHost : ISettingsIntentHost
{
	public Job Load()
	{
		return TerraPlugin.Instance.LoadDefaults();
	}

	public void Save(Job job)
	{
		TerraPlugin.Instance.SaveDefaults(job);
	}

	public bool SetPlants(IList<KeyValuePair<string, string>> settings, out string error)
	{
		error = "";
		Terra.Plants.PlantsSettings plants = PlantsCommon.Load();
		try
		{
			foreach (KeyValuePair<string, string> kv in settings)
			{
				plants.Set(kv.Key, kv.Value);
			}
		}
		catch (Exception ex) when (ex is TerraException || ex is KeyNotFoundException)
		{
			error = ex is TerraException te ? te.Msg.ToString() : ex.Message;
			return false;
		}
		PlantsCommon.Save(plants);
		return true;
	}
}

/// <summary>Shows or hides the layers of Terrain Builder by group (<see cref="LayerGroups"/> decides which layers; this only changes them). The change goes through the layer table, so the plan's own undo sees it.</summary>
internal sealed class LayerIntentHost : ILayerIntentHostDetail
{
	private readonly RhinoDoc _doc;

	public LayerIntentHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	public int SetVisible(string group, bool visible)
	{
		return SetVisible(group, visible, new List<LayerSkip>());
	}

	/// <summary>Rhino does not hide the current layer, and Layers.Modify says so by returning false: the layers that did not change are named to the caller (QC10-18).</summary>
	public int SetVisible(string group, bool visible, IList<LayerSkip> notChanged)
	{
		Dictionary<string, int> indexOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < _doc.Layers.Count; i++)
		{
			Layer layer = _doc.Layers[i];
			if (layer != null && !layer.IsDeleted && !string.IsNullOrEmpty(layer.FullPath))
			{
				indexOf[layer.FullPath] = i;
			}
		}
		int changed = 0;
		int current = _doc.Layers.CurrentLayerIndex;
		foreach (LayerGroups.Change change in LayerGroups.Plan(group, visible, indexOf.Keys))
		{
			int index = indexOf[change.Path];
			Layer layer = _doc.Layers[index];
			if (layer.IsVisible == change.Visible)
			{
				continue;
			}
			layer.IsVisible = change.Visible;
			if (_doc.Layers.Modify(layer, index, true))
			{
				changed++;
			}
			else
			{
				notChanged.Add(new LayerSkip(change.Path, !change.Visible && index == current));
			}
		}
		_doc.Views.Redraw();
		return changed;
	}
}
