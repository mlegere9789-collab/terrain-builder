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
using Terra.Flora;
using Terra.RhinoFlora;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>What happened at a pick step.</summary>
internal enum FloraPick
{
	Done,
	Back,
	Exit,
	Skipped
}

/// <summary>Shared pieces of TerrainTree, TerrainLawn and TerrainFloraEdit: saved settings, dialogs, curve and terrain picking, background work.</summary>
internal static class FloraCommon
{
	private const string SettingsKey = "flora.settings";

	public static FloraSettings Load()
	{
		try
		{
			return FloraSettings.FromJson(TerraPlugin.Instance.Settings.GetString(SettingsKey, ""));
		}
		catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is TerraException)
		{
			return new FloraSettings();
		}
	}

	public static void Save(FloraSettings s)
	{
		TerraPlugin.Instance.Settings.SetString(SettingsKey, s.ToJson());
	}

	public static void Say(Msg m)
	{
		RhinoApp.WriteLine(m.ToString());
		TerraPlugin.Log(m.ToString(), false, m.Severity == Severity.Block ? LogLevel.Error : LogLevel.Information);
	}

	public static void SayAll(IEnumerable<Msg> msgs)
	{
		foreach (Msg m in msgs)
		{
			Say(m);
		}
	}

	/// <summary>Shows the dialog (or, when run from a script, uses the saved settings as they are). Returns null when the person pressed Exit.</summary>
	public static FloraDialogResult Ask(FloraSettings settings, FloraDialogContext ctx)
	{
		if (Ui.Scripted)
		{
			FloraDialogResult r = new FloraDialogResult();
			r.Settings = settings;
			r.Latitude = FM.Finite(ctx.Latitude) ? ctx.Latitude : settings.Num("Tree.Latitude");
			return r;
		}
		FloraDialog dlg = new FloraDialog(settings, ctx);
		return dlg.ShowModal(RhinoEtoApp.MainWindow);
	}

	/// <summary>Runs heavy managed work on a worker thread, pumping the UI so Esc cancels it. The work must not touch the Rhino document.</summary>
	public static T Work<T>(Func<WorkContext, T> work, Func<WorkProgress, string> describe)
	{
		bool escape = false;
		EventHandler onEsc = delegate { escape = true; };
		RhinoApp.EscapeKeyPressed += onEsc;
		try
		{
			WorkRunner runner = new WorkRunner();
			runner.CancelRequested = () => escape;
			runner.Pump = delegate { RhinoApp.Wait(); };
			runner.OnProgress = delegate(WorkProgress p) { RhinoApp.SetCommandPrompt(describe(p)); };
			return runner.Run(work).Unwrap();
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= onEsc;
		}
	}

	public static LocalizeStringPair Opt(string english, string key)
	{
		return OptionPair.Of(english, Loc.T(key));
	}

	/// <summary>Asks for a curve (closed when required). Offers Back and Exit; Enter skips when allowSkip.</summary>
	public static FloraPick GetCurve(string promptKey, bool requireClosed, bool allowSkip, bool canGoBack, double unitsPerMetre, out List<Vec2> polygon, out ObjRef picked)
	{
		polygon = null;
		picked = null;
		while (true)
		{
			GetObject go = new GetObject();
			go.SetCommandPrompt(Loc.T(promptKey));
			go.GeometryFilter = ObjectType.Curve;
			go.SubObjectSelect = false;
			go.AcceptNothing(true);
			go.EnablePreSelect(true, true);
			int back = canGoBack ? go.AddOption(Opt("Back", "flora.opt.back")) : -1;
			int exit = go.AddOption(Opt("Exit", "flora.opt.exit"));
			GetResult r = go.Get();
			if (r == GetResult.Nothing)
			{
				if (allowSkip)
				{
					return FloraPick.Skipped;
				}
				return FloraPick.Exit;
			}
			if (r == GetResult.Option)
			{
				int i = go.Option().Index;
				return i == back ? FloraPick.Back : FloraPick.Exit;
			}
			if (r != GetResult.Object)
			{
				return FloraPick.Exit;
			}
			Curve c = go.Object(0).Curve();
			string why = null;
			if (c != null && TryPolygon(c, unitsPerMetre, requireClosed, out polygon, out why))
			{
				picked = go.Object(0);
				return FloraPick.Done;
			}
			RhinoApp.WriteLine(Loc.T(why ?? "flora.cmd.notclosed"));
		}
	}

	/// <summary>Converts a curve to a plan-view polygon in metres (the closing duplicate point is dropped).</summary>
	public static bool TryPolygon(Curve c, double unitsPerMetre, bool requireClosed, out List<Vec2> polygon, out string whyKey)
	{
		polygon = null;
		whyKey = null;
		BoundingBox box = c.GetBoundingBox(true);
		double plan = Math.Max(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y);
		if (plan <= 0 || (box.Max.Z - box.Min.Z) > 0.5 * plan)
		{
			whyKey = "flora.cmd.notplanar";
			return false;
		}
		if (requireClosed && !c.IsClosed && !c.IsClosable(plan * 0.001 + 1e-9))
		{
			whyKey = "flora.cmd.notclosed";
			return false;
		}
		Polyline pl;
		if (!c.TryGetPolyline(out pl))
		{
			PolylineCurve pc = c.ToPolyline(plan * 0.0005 + 1e-9, 0.05, 0.0, plan / 20.0);
			if (pc == null || !pc.TryGetPolyline(out pl))
			{
				whyKey = "flora.cmd.notplanar";
				return false;
			}
		}
		List<Vec2> pts = new List<Vec2>();
		foreach (Point3d p in pl)
		{
			pts.Add(new Vec2(p.X / unitsPerMetre, p.Y / unitsPerMetre));
		}
		polygon = Poly.Clean(pts, 1e-9 / unitsPerMetre);
		if (polygon.Count < (requireClosed ? 3 : 2))
		{
			whyKey = "flora.cmd.notclosed";
			return false;
		}
		return true;
	}

	/// <summary>Terrain to stand on: the terrain Terrain Builder made, or one the person selects.</summary>
	public static FloraPick GetTerrain(RhinoDoc doc, bool canGoBack, out FloraTerrain terrain)
	{
		terrain = FloraGround.FindBuilt(doc);
		if (terrain != null)
		{
			return FloraPick.Done;
		}
		GetObject go = new GetObject();
		go.SetCommandPrompt(Loc.T("flora.cmd.terrain"));
		go.GeometryFilter = ObjectType.Mesh | ObjectType.Surface | ObjectType.PolysrfFilter | ObjectType.Extrusion;
		go.SubObjectSelect = false;
		go.AcceptNothing(true);
		go.EnablePreSelect(true, true);
		int back = canGoBack ? go.AddOption(Opt("Back", "flora.opt.back")) : -1;
		go.AddOption(Opt("Exit", "flora.opt.exit"));
		GetResult r = go.GetMultiple(1, 0);
		if (r == GetResult.Option)
		{
			return go.Option().Index == back ? FloraPick.Back : FloraPick.Exit;
		}
		if (r != GetResult.Object)
		{
			return FloraPick.Exit;
		}
		List<RhinoObject> objs = new List<RhinoObject>();
		for (int i = 0; i < go.ObjectCount; i++)
		{
			objs.Add(go.Object(i).Object());
		}
		terrain = FloraGround.FromObjects(doc, objs);
		return terrain == null ? FloraPick.Exit : FloraPick.Done;
	}

	public static FloraDialogContext Context(FloraMode mode, double latitude, double longitude = double.NaN)
	{
		FloraDialogContext c = new FloraDialogContext();
		c.Mode = mode;
		c.Latitude = latitude;
		c.Longitude = longitude;
		c.Today = DateTime.Today;
		return c;
	}

	public static bool CheckUnits(RhinoDoc doc)
	{
		if (!FloraRhinoUnits.HasLength(doc))
		{
			RhinoApp.WriteLine(Loc.T("flora.units.none"));
			return false;
		}
		return true;
	}
}
