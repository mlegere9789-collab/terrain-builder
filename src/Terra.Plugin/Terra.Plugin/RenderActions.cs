using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Render;
using Terra.RhinoRender;
using Terra.RhinoSun;
using Terra.Sun;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>The work of the render commands. Every decision is taken by Terra.Render; this class reads the document, calls it on a worker thread (the document is copied first, nothing of Rhino is touched there) and writes the results. Compile-only shell around headless, tested code.</summary>
internal static class RenderActions
{
	private static void Say(string text)
	{
		RhinoApp.WriteLine(text);
	}

	private static void Say(IEnumerable<Msg> msgs)
	{
		foreach (Msg m in msgs)
		{
			Say(m.ToString());
		}
	}

	private static string Phrase(double seconds)
	{
		RenderEstimator.Describe(seconds, out string unit, out double v);
		return Loc.F("render.time." + unit, Rm.Inv(v, "0.#"));
	}

	internal static List<RhinoObject> Targets(RhinoDoc doc)
	{
		List<RhinoObject> selected = doc.Objects.GetSelectedObjects(false, false).Where(o => o.ObjectType != ObjectType.Annotation).ToList();
		return selected.Count > 0 ? selected : RhinoRenderScene.Visible(doc).ToList();
	}

	public static string OutputFolder(RhinoDoc doc, RenderOptions o)
	{
		string docFolder = !string.IsNullOrEmpty(doc.Path) ? System.IO.Path.GetDirectoryName(doc.Path) : "";
		return RenderOutput.Folder(o.OutputFolder, docFolder, System.IO.Path.GetTempPath());
	}

	private static void Open(string path, RenderOptions o)
	{
		if (!o.OpenWhenDone)
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
		}
		catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is FileNotFoundException)
		{
			Say(RenderMessages.E1094(ex.Message).ToString());
		}
	}

	public static Result Run(RhinoDoc doc, RenderAction action, RenderOptions o, SunOptions sun)
	{
		SiteInputs site = RhinoSunSite.Read(doc, sun);
		Msg bad = RenderSetup.ResolvePlace(site, o, DateTime.Today, out PlaceRequest place, out List<Msg> notes);
		Say(notes);
		if (bad != null)
		{
			Say(bad.ToString());
			return Result.Failure;
		}
		switch (action)
		{
			case RenderAction.Look: return Look(doc, o, site, place);
			case RenderAction.Export: return Export(doc, o, place);
			case RenderAction.Animation: return Animation(doc, o, place);
			case RenderAction.LodView: return LodView(doc, o, place);
			case RenderAction.Live: return LiveRender.Open(doc, o, place);
			case RenderAction.Realistic: return Realistic(doc, o, sun, site);
			default: return Image(doc, o, place);
		}
	}

	/// <summary>
	/// The one-click realistic view: the options of RealisticPreset, the sun for the place and the date (a warm afternoon sun about 40 degrees high where the sun gets that high), the Rhino view in that light (as TerrainLook) and the live picture.
	/// Nothing is asked: the place and the date come from the model and the settings.
	/// </summary>
	private static Result Realistic(RhinoDoc doc, RenderOptions o, SunOptions sun, SiteInputs site)
	{
		RealisticPreset.Apply(o);
		SunSite s = SunSiteResolver.Resolve(site);
		if (!s.Ok)
		{
			Say(s.Error.ToString());
			return Result.Failure;
		}
		SunInput.Parsed p = SunInput.Read(sun, DateTime.Today);
		if (!p.Ok)
		{
			Say(p.Error.ToString());
			return Result.Failure;
		}
		RealisticLight light = RealisticPreset.PickLight(s, p.Date);
		sun.Time = light.Local.ToString("HH:mm", CultureInfo.InvariantCulture);
		PlaceRequest place = RenderSetup.PlaceOf(s, light.Local, o);
		Say(Loc.F(light.SunIsUp ? "realistic.picked" : "realistic.nosun", p.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), sun.Time, Rm.Inv(light.ElevationDeg, "0.#")));
		Result look = Look(doc, o, site, place);
		if (look != Result.Success)
		{
			return look;
		}
		return LiveRender.Open(doc, o, place);
	}

	private static double ViewAspect(RhinoDoc doc)
	{
		System.Drawing.Size s = doc.Views.ActiveView != null ? doc.Views.ActiveView.ActiveViewport.Size : new System.Drawing.Size(16, 9);
		return s.Height > 0 ? (double)s.Width / s.Height : 16.0 / 9.0;
	}

	/// <summary>Collects the scene on the UI thread and puts the camera of the chosen view into it. Returns null (after saying why) when there is nothing to render.</summary>
	private static CollectedScene Prepare(RhinoDoc doc, RenderOptions o, PlaceRequest place, out QualityPlan plan)
	{
		List<RhinoObject> objs = Targets(doc);
		double aspect = ViewAspect(doc);
		plan = RenderSetup.PlanOf(o, aspect);
		Msg bad = RenderPipeline.CheckPlan(plan);
		if (bad != null)
		{
			Say(bad.ToString());
			return null;
		}
		if (objs.Count == 0)
		{
			Say(RenderMessages.E1080().ToString());
			return null;
		}
		CollectedScene cs = RhinoRenderScene.Collect(doc, objs, o, place, plan);
		Say(cs.Messages);
		if (cs.Objects == 0 || cs.Scene.Instances.Count == 0)
		{
			Say(RenderMessages.E1080().ToString());
			return null;
		}
		ViewKind? vk = RenderSetup.ViewOf(o.View);
		Rhino.Display.RhinoView view = doc.Views.ActiveView;
		double a = aspect;
		RenderCamera cam = vk.HasValue || view == null ? CameraPlanner.Frame(cs.Scene, vk ?? ViewKind.Aerial, o.ViewAzimuthDeg, aspect) : RhinoRenderScene.CameraOf(view.ActiveViewport, cs, out a);
		cam.LensRadius = o.LensRadiusM;
		cs.Scene.Camera = cam;
		cs.Scene.ExposureEv = o.ExposureEv;
		return cs;
	}

	private static Result Image(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		CollectedScene cs = Prepare(doc, o, place, out QualityPlan plan);
		if (cs == null)
		{
			return Result.Failure;
		}
		RenderScene scene = cs.Scene;
		double est = RenderEstimator.Estimate(scene.TriangleCount, plan, o.Threads);
		Say(Loc.F("render.cmd.estimate", Phrase(est), scene.TriangleCount.ToString("N0", CultureInfo.CurrentCulture)));
		if (est > 1200.0)
		{
			Say(RenderMessages.W1093(est / 60.0).ToString());
		}
		int seed = o.Seed;
		int threads = o.Threads;
		ImageOutcome r = SunWork.Run(Loc.T("render.cmd.rendering"), (progress, token) => RenderPipeline.RenderImage(scene, plan, seed, threads, token, p => progress.Report(p.Fraction)), out bool cancelled);
		if (cancelled)
		{
			Say(RenderMessages.I1092().ToString());
			return Result.Cancel;
		}
		Say(r.Messages);
		if (!r.Ok)
		{
			return Result.Failure;
		}
		string folder = OutputFolder(doc, o);
		try
		{
			Directory.CreateDirectory(folder);
			string path = RenderOutput.Unique(folder, RenderOutput.FileName("render", place, ".png"));
			File.WriteAllBytes(path, r.Result.ToPng());
			Say(Loc.F("render.cmd.saved", path));
			Open(path, o);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Say(RenderMessages.E1094(ex.Message).ToString());
			return Result.Failure;
		}
		return Result.Success;
	}

	private static AnimationPlan PlanOf(RenderOptions o, PlaceRequest place, out List<Msg> notes)
	{
		notes = new List<Msg>();
		switch (o.AnimationKind)
		{
			case RenderAnimation.Year: return AnimationPlanner.Year(place.Local, o.AnimationFrames, o.AnimationFps);
			case RenderAnimation.Day: return AnimationPlanner.Day(place, o.AnimationFrames, o.AnimationFps, out notes);
			default: return AnimationPlanner.Turntable(o.AnimationFrames, o.AnimationFps);
		}
	}

	private static Result Animation(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		CollectedScene cs = Prepare(doc, o, place, out QualityPlan plan);
		if (cs == null)
		{
			return Result.Failure;
		}
		AnimationPlan ap = PlanOf(o, place, out List<Msg> notes);
		Say(notes);
		double est = RenderEstimator.Estimate(cs.Scene.TriangleCount, plan, o.Threads) * ap.Frames;
		Say(Loc.F("render.cmd.estimate", Phrase(est), cs.Scene.TriangleCount.ToString("N0", CultureInfo.CurrentCulture)));
		if (est > 1200.0)
		{
			Say(RenderMessages.W1093(est / 60.0).ToString());
		}
		string folder = Path.Combine(OutputFolder(doc, o), Path.GetFileNameWithoutExtension(RenderOutput.FileName("animation-" + o.AnimationKind.ToString().ToLowerInvariant(), place, ".x")));
		folder = RenderOutput.Unique(Path.GetDirectoryName(folder), Path.GetFileName(folder));
		RenderScene baseScene = cs.Scene;
		List<TreeSlot> trees = cs.Trees;
		bool snow = o.Snow, grass = o.SeasonalGrass;
		int tex = plan.TextureSize;
		PlaceRequest startPlace = place.Clone();
		if (o.AnimationKind != RenderAnimation.Turntable && ap.Items.Count > 0)
		{
			startPlace.Local = ap.Items[0].Local;
		}
		Func<FramePlan, RenderScene> make = f =>
		{
			if (o.AnimationKind == RenderAnimation.Year)
			{
				PlaceRequest pr = place.Clone();
				pr.Local = f.Local;
				return SceneSeasons.At(baseScene, trees, pr, snow, grass, tex, tex > 0);
			}
			if (o.AnimationKind == RenderAnimation.Day)
			{
				PlaceRequest pr = place.Clone();
				pr.Local = f.Local;
				RenderScene s = baseScene.ShallowCopy();
				SunPlacing.Apply(s, pr);
				return s;
			}
			return baseScene;
		};
		int seed = o.Seed, threads = o.Threads;
		AnimationOutcome r = SunWork.Run(Loc.T("render.cmd.animating"), (progress, token) => AnimationRunner.Run(ap, make, startPlace, plan, folder, seed, threads, token, p => progress.Report(p.Fraction)), out bool cancelled);
		if (cancelled)
		{
			Say(RenderMessages.I1092().ToString());
			return Result.Cancel;
		}
		Say(r.Messages);
		if (r.FramesDone == 0)
		{
			return Result.Failure;
		}
		string apng = Path.Combine(folder, "animation.png");
		if (File.Exists(apng))
		{
			Say(Loc.F("render.cmd.saved", apng));
			Open(apng, o);
		}
		return r.Cancelled ? Result.Cancel : Result.Success;
	}

	private static Result Export(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		CollectedScene cs = Prepare(doc, o, place, out QualityPlan plan);
		if (cs == null)
		{
			return Result.Failure;
		}
		RenderScene scene = cs.Scene;
		string format = o.ExportFormat.ToString().ToLowerInvariant();
		string folder = OutputFolder(doc, o);
		string path;
		try
		{
			Directory.CreateDirectory(folder);
			path = RenderOutput.Unique(folder, RenderOutput.FileName("scene", place, SceneExporter.ExtensionOf(format)));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Say(RenderMessages.E1094(ex.Message).ToString());
			return Result.Failure;
		}
		GltfOptions go = new GltfOptions();
		UsdOptions uo = new UsdOptions { FramesPerSecond = o.AnimationFps };
		if (o.ExportAnimation)
		{
			AnimationPlan ap = PlanOf(o, place, out List<Msg> notes);
			Say(notes);
			List<CameraKey> cams = new List<CameraKey>();
			List<SunKey> suns = new List<SunKey>();
			AnimationPlanner.ToKeys(scene, ap, place, cams, suns);
			go.CameraPath.AddRange(cams);
			go.SunPath.AddRange(suns);
			go.AnimationName = o.AnimationKind.ToString();
			uo.CameraPath.AddRange(cams);
			uo.SunPath.AddRange(suns);
		}
		bool lod = o.ExportLod;
		long budget = plan.TriangleBudget;
		SceneExporter.Result r = SunWork.Run(Loc.T("render.cmd.exporting"), (progress, token) =>
		{
			progress.Report(0.1);
			return SceneExporter.Export(scene, format, path, lod, budget, go, uo);
		}, out bool cancelled);
		if (cancelled)
		{
			Say(RenderMessages.I1092().ToString());
			return Result.Cancel;
		}
		Say(r.Messages);
		foreach (string f in r.Files)
		{
			Say(Loc.F("render.cmd.saved", f));
		}
		return r.Ok ? Result.Success : Result.Failure;
	}

	private static Result Look(RhinoDoc doc, RenderOptions o, SiteInputs site, PlaceRequest place)
	{
		SunSite s = SunSiteResolver.Resolve(site);
		LookPlan plan = LookPlan.Build(s, place.Local, o);
		string cache = Path.Combine(OutputFolder(doc, o), "sky");
		uint undo = UndoRecord.Begin(doc, "cmd.undo.look");
		string[] problems;
		try
		{
			problems = RhinoRenderLook.Apply(doc, plan, o, cache);
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		SunPosition pos = Solar.At(s.Observer, s.Zone.ToUnix(place.Local));
		Say(SunReport.Position(s, place.Local, pos, Loc.French));
		foreach (string p in problems)
		{
			Say(Loc.T(p));
		}
		if (plan.SnowCover > 0.05)
		{
			Say(RenderMessages.I1096(plan.SnowCover * 100.0).ToString());
		}
		if (!plan.SunIsUp)
		{
			Say(RenderMessages.W1087(pos.ElevationGeometric).ToString());
		}
		Say(Loc.T(problems.Length == 0 ? "render.cmd.look.done" : "render.cmd.look.partly"));
		return Result.Success;
	}

	private static Result LodView(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		CollectedScene cs = Prepare(doc, o, place, out QualityPlan plan);
		if (cs == null)
		{
			return Result.Failure;
		}
		RenderScene scene = cs.Scene;
		long budget = plan.TriangleBudget;
		LodResult lod = SunWork.Run(Loc.T("render.cmd.lod.working"), (progress, token) => LodPlanner.Plan(scene, budget), out bool cancelled);
		if (cancelled)
		{
			Say(RenderMessages.I1092().ToString());
			return Result.Cancel;
		}
		RhinoLodConduit conduit = new RhinoLodConduit();
		int drawn = 0;
		foreach (LodRow row in lod.Rows)
		{
			if (Guid.TryParse(row.Source, out Guid id))
			{
				RhinoObject obj = doc.Objects.FindId(id);
				if (obj != null)
				{
					conduit.Add(obj.Geometry.GetBoundingBox(true), row.Level);
					drawn++;
				}
			}
		}
		Say(Loc.F("render.cmd.lod.summary", lod.Rows.Count, lod.CountPerLevel[0], lod.CountPerLevel[1], lod.CountPerLevel[2], lod.CountPerLevel[3], lod.TrianglesBefore.ToString("N0", CultureInfo.CurrentCulture), lod.TrianglesAfter.ToString("N0", CultureInfo.CurrentCulture)));
		foreach (LodRow row in lod.Rows.OrderByDescending(r => r.TrianglesBefore - r.TrianglesAfter).Take(6))
		{
			Say(Loc.F("render.cmd.lod.row", string.IsNullOrEmpty(row.Name) ? row.Kind.ToString() : row.Name, row.Level, row.TrianglesBefore.ToString("N0", CultureInfo.CurrentCulture), row.TrianglesAfter.ToString("N0", CultureInfo.CurrentCulture)));
		}
		if (lod.BudgetForced)
		{
			Say(RenderMessages.W1085(lod.TrianglesBefore, lod.TrianglesAfter).ToString());
		}
		conduit.Enabled = true;
		doc.Views.Redraw();
		var get = new Rhino.Input.Custom.GetOption();
		get.SetCommandPrompt(Loc.T("render.cmd.lod.press"));
		get.AcceptNothing(true);
		try
		{
			get.Get();
		}
		finally
		{
			conduit.Enabled = false;
			doc.Views.Redraw();
		}
		return Result.Success;
	}
}
