using System;
using System.Collections.Generic;
using System.Threading;
using Terra.Core;

namespace Terra.Render;

/// <summary>What a finished picture comes with.</summary>
public sealed class ImageOutcome
{
	public RenderResult Result { get; set; }

	public LodResult Lod { get; set; }

	public List<Msg> Messages { get; } = new List<Msg>();

	public bool Ok => Result != null;

	/// <summary>Seconds spent building the acceleration structure.</summary>
	public double SetupSeconds { get; set; }
}

/// <summary>The checks, the simplification to the quality budget and the tracing of one picture. Library code only: no Rhino, no UI; the caller supplies the cancellation and takes the progress.</summary>
public static class RenderPipeline
{
	public const long HardTriangleLimit = 60000000L;

	public const long WarnTriangles = 12000000L;

	/// <summary>Null when the plan can be used, otherwise the blocking message.</summary>
	public static Msg CheckPlan(QualityPlan plan)
	{
		if (plan.Width < 16 || plan.Height < 16 || plan.Width > 16384 || plan.Height > 16384)
		{
			return RenderMessages.E1084("size " + plan.Width.ToString(System.Globalization.CultureInfo.InvariantCulture) + " x " + plan.Height.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		if (plan.Samples < 1 || plan.Samples > 4096 || plan.MaxBounces < 0 || plan.MaxBounces > 64)
		{
			return RenderMessages.E1084("samples " + plan.Samples.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", bounces " + plan.MaxBounces.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		// the memory is counted before any array is allocated: a picture that cannot fit is refused here, not by an OutOfMemoryException half way
		return RenderMemory.Check(plan);
	}

	/// <summary>Checks a scene before any work: geometry, camera, ground. Returns the blocking message or null; warnings are added to the list.</summary>
	public static Msg CheckScene(RenderScene scene, List<Msg> warnings)
	{
		if (scene.TriangleCount == 0)
		{
			return RenderMessages.E1080();
		}
		string cam = scene.Camera.Problem();
		if (cam != null)
		{
			return RenderMessages.E1081(cam);
		}
		bool ground = false;
		foreach (SceneInstance i in scene.Instances)
		{
			if (scene.Meshes[i.Mesh].Kind == SceneKind.Terrain)
			{
				ground = true;
				break;
			}
		}
		if (!ground)
		{
			warnings.Add(RenderMessages.W1091());
		}
		return null;
	}

	public static ImageOutcome RenderImage(RenderScene scene, QualityPlan plan, int seed, int threads, CancellationToken cancel, Action<RenderProgress> progress, ToneMapKind toneMap = ToneMapKind.Filmic)
	{
		ImageOutcome o = new ImageOutcome();
		Msg bad = CheckPlan(plan);
		if (bad == null)
		{
			bad = CheckScene(scene, o.Messages);
		}
		if (bad != null)
		{
			o.Messages.Add(bad);
			return o;
		}
		LodResult lod = LodPlanner.Plan(scene, plan.TriangleBudget);
		o.Lod = lod;
		if (lod.BudgetForced)
		{
			o.Messages.Add(RenderMessages.W1085(lod.TrianglesBefore, lod.TrianglesAfter));
		}
		if (lod.TrianglesAfter > HardTriangleLimit)
		{
			o.Messages.Add(RenderMessages.E1099(lod.TrianglesAfter / 1e6));
			return o;
		}
		if (lod.TrianglesAfter > WarnTriangles)
		{
			o.Messages.Add(RenderMessages.W1098(lod.TrianglesAfter / 1e6));
		}
		if (plan.TextureSize == 0)
		{
			o.Messages.Add(RenderMessages.W1086());
		}
		cancel.ThrowIfCancellationRequested();
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		RtScene rt = RtScene.Build(lod.Scene, cancel);
		o.SetupSeconds = sw.Elapsed.TotalSeconds;
		SkyModel sky = lod.Scene.BuildSky();
		RenderSettings rs = plan.ToSettings(seed, threads);
		rs.ToneMap = toneMap;
		Action<RenderProgress> report = null;
		if (progress != null)
		{
			double setup = o.SetupSeconds;
			report = p => progress(new RenderProgress { Fraction = p.Fraction, ElapsedSeconds = p.ElapsedSeconds + setup, RemainingSeconds = p.RemainingSeconds });
		}
		o.Result = PathTracer.Render(lod.Scene, rt, sky, rs, cancel, report);
		if (lod.Scene.Effects?.Flare == true)
		{
			o.Result.Effects.Sun = LensFlare.Locate(lod.Scene, rt, sky, plan.Width, plan.Height);
		}
		o.Messages.Add(RenderMessages.I1089(plan.Width, plan.Height, plan.Samples, o.Result.Seconds + o.SetupSeconds));
		return o;
	}
}
