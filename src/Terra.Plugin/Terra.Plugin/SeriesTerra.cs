using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Render;
using Terra.RhinoRender;
using Terra.Sun;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// The pictures of a light series made by the Terra path tracer instead of the renderer of Rhino (ADD3): the model is collected once, then each moment of the series places the sun and the sky of the place and renders. It needs no Rhino renderer, plug-in or licence.
/// Compile-only shell around Terra.Render (docs/RHINO_VERIFICATION.md CO-69).
/// </summary>
internal sealed class SeriesTerra
{
	private readonly CollectedScene _cs;
	private readonly QualityPlan _plan;
	private readonly RenderOptions _o;
	private readonly PlaceRequest _place;

	public int Samples => _plan.Samples;

	private SeriesTerra(CollectedScene cs, QualityPlan plan, RenderOptions o, PlaceRequest place)
	{
		_cs = cs;
		_plan = plan;
		_o = o;
		_place = place;
	}

	/// <summary>Collects the model for the series; null (with the reason) when there is nothing to render.</summary>
	public static SeriesTerra Begin(RhinoDoc doc, SunOptions sun, SunSite site, DateTime firstLocal, out string problem)
	{
		problem = null;
		Job job = TerraPlugin.Instance.LoadDefaults();
		RenderOptions ro = job.Render;
		List<RhinoObject> objs = RenderActions.Targets(doc);
		if (objs.Count == 0)
		{
			problem = RenderMessages.E1080().ToString();
			return null;
		}
		double aspect = sun.ImageHeight > 0 ? (double)sun.ImageWidth / sun.ImageHeight : 16.0 / 9.0;
		QualityPlan plan = RenderSetup.PlanOf(ro, aspect);
		plan.Width = Math.Max(16, Math.Min(16384, sun.ImageWidth));
		plan.Height = Math.Max(16, Math.Min(16384, sun.ImageHeight));
		Msg bad = RenderPipeline.CheckPlan(plan);
		if (bad != null)
		{
			problem = bad.ToString();
			return null;
		}
		PlaceRequest place = RenderSetup.PlaceOf(site, firstLocal, ro);
		CollectedScene cs = RhinoRenderScene.Collect(doc, objs, ro, place, plan);
		if (cs.Objects == 0 || cs.Scene.Instances.Count == 0)
		{
			problem = RenderMessages.E1080().ToString();
			return null;
		}
		Rhino.Display.RhinoView view = doc.Views.ActiveView;
		double a = aspect;
		cs.Scene.Camera = view == null ? CameraPlanner.Frame(cs.Scene, ViewKind.Aerial, ro.ViewAzimuthDeg, aspect) : RhinoRenderScene.CameraOf(view.ActiveViewport, cs, out a);
		RenderSetup.ApplyPicture(ro, cs.Scene);
		return new SeriesTerra(cs, plan, ro, place);
	}

	/// <summary>Renders one moment of the series and saves it as a PNG. Returns true when the file exists; the reason otherwise.</summary>
	public bool Make(DateTime local, string path, out string problem)
	{
		problem = null;
		PlaceRequest place = _place.Clone();
		place.Local = local;
		RenderScene scene = _cs.Scene.ShallowCopy();
		SunPlacing sp = SunPlacing.Apply(scene, place);
		if (!sp.Ok)
		{
			problem = string.Join(" ", sp.Messages.Select(m => m.ToString()));
			return false;
		}
		int seed = _o.Seed, threads = _o.Threads;
		QualityPlan plan = _plan;
		ImageOutcome r = SunWork.Run(Loc.T("render.cmd.rendering"), (progress, token) => RenderPipeline.RenderImage(scene, plan, seed, threads, token, p => progress.Report(p.Fraction)), out bool cancelled);
		if (cancelled)
		{
			problem = RenderMessages.I1092().ToString();
			return false;
		}
		if (!r.Ok)
		{
			problem = string.Join(" ", r.Messages.Select(m => m.ToString()));
			return false;
		}
		File.WriteAllBytes(path, r.Result.ToPng());
		return File.Exists(path);
	}
}
