using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;

namespace Terra.Render;

/// <summary>`terra render panorama | batch | walkthrough`: the output modes that take more than one picture, or an all-round one, from one scene. Mono only; no video file (GIF only).</summary>
public static partial class RenderCommandLine
{
	/// <summary>Builds the scene once for an output command; returns 0, or the exit code after saying why it cannot be used.</summary>
	private static int OutputScene(Args a, QualityPlan plan, TextWriter o, TextWriter e, out RenderScene scene)
	{
		scene = null;
		Msg bad = RenderPipeline.CheckPlan(plan);
		if (bad != null)
		{
			e.WriteLine(bad.ToString());
			return 3;
		}
		List<Msg> msgs = new List<Msg>();
		RenderScene s = SceneOf(a, plan, msgs);
		s.ExposureEv = a.Exposure;
		if (s.Place == null || s.Instances.Count == 0)
		{
			Print(msgs, e);
			if (s.Instances.Count == 0)
			{
				e.WriteLine(RenderMessages.E1080().ToString());
			}
			return 3;
		}
		PrintPlace(s, o);
		Print(msgs, o);
		scene = s;
		return 0;
	}

	/// <summary>One picture of the scene through a camera, written as PNG. Warnings are said once per command.</summary>
	private static RenderResult Shot(RenderScene scene, RenderCamera camera, QualityPlan plan, Args a, string file, HashSet<string> said, TextWriter o, TextWriter e)
	{
		RenderScene view = scene.ShallowCopy();
		view.Camera = camera;
		ImageOutcome r = RenderPipeline.RenderImage(view, plan, a.Seed, a.Threads, CancellationToken.None, null);
		foreach (Msg m in r.Messages.Where(m => m.Code != "I1089"))
		{
			string text = m.ToString();
			if (said.Add(text))
			{
				(r.Ok ? o : e).WriteLine(text);
			}
		}
		if (!r.Ok)
		{
			return null;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
		File.WriteAllBytes(file, r.Result.ToPng());
		o.WriteLine(T("render.cli.wrote", file));
		return r.Result;
	}

	private static int Panorama(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0 && a.Cube.Length == 0)
		{
			e.WriteLine(T("render.out.needPanorama"));
			return 2;
		}
		if (a.Height > 0 || a.AspectTyped)
		{
			e.WriteLine(T("render.out.panoShape"));
			return 2;
		}
		int width = a.Width - a.Width % 2;
		QualityPlan pano = QualityPlan.Create(a.Quality, width, width / 2);
		int face = a.Face > 0 ? a.Face : width / 4;
		QualityPlan cube = QualityPlan.Create(a.Quality, face, face);
		if (a.Cube.Length > 0 && RenderPipeline.CheckPlan(cube) is Msg badFace)
		{
			e.WriteLine(badFace.ToString());
			return 3;
		}
		a.View = ViewKind.Panorama;
		int rc = OutputScene(a, a.Out.Length > 0 ? pano : cube, o, e, out RenderScene scene);
		if (rc != 0)
		{
			return rc;
		}
		RenderCamera camera = scene.Camera.Clone();
		// without --eye: a person's height above the ground in the middle of the scene (the ready-made panorama view measures from the lowest point, which can be under the ground)
		V3 forward = camera.Target - camera.Eye;
		camera.Eye = a.Eye ?? new V3(camera.Eye.X, camera.Eye.Y, Math.Max(camera.Eye.Z, GroundAt(scene, camera.Eye.X, camera.Eye.Y) + 1.7));
		camera.Target = camera.Eye + forward;
		HashSet<string> said = new HashSet<string>();
		if (a.Out.Length > 0 && Shot(scene, camera, pano, a, a.Out, said, o, e) == null)
		{
			return 3;
		}
		if (a.Cube.Length > 0)
		{
			foreach (CubeFace f in CubeMap.Faces(camera))
			{
				if (Shot(scene, f.Camera, cube, a, Path.Combine(a.Cube, "cube_" + f.Name + ".png"), said, o, e) == null)
				{
					return 3;
				}
			}
		}
		return 0;
	}

	/// <summary>The height of the highest terrain surface at a point, or minus infinity where there is none.</summary>
	private static double GroundAt(RenderScene scene, double x, double y)
	{
		double top = double.NegativeInfinity;
		foreach (SceneInstance i in scene.Instances)
		{
			SceneMesh m = scene.Meshes[i.Mesh];
			if (m.Kind != SceneKind.Terrain)
			{
				continue;
			}
			V3 P(int v) => i.Transform.Point(new V3(m.Pos[3 * v], m.Pos[3 * v + 1], m.Pos[3 * v + 2]));
			for (int t = 0; t + 2 < m.Indices.Length; t += 3)
			{
				V3 p = P(m.Indices[t]), q = P(m.Indices[t + 1]), r = P(m.Indices[t + 2]);
				double d = (q.Y - r.Y) * (p.X - r.X) + (r.X - q.X) * (p.Y - r.Y);
				if (Math.Abs(d) < 1e-12)
				{
					continue;
				}
				double u = ((q.Y - r.Y) * (x - r.X) + (r.X - q.X) * (y - r.Y)) / d;
				double v = ((r.Y - p.Y) * (x - r.X) + (p.X - r.X) * (y - r.Y)) / d;
				if (u >= -1e-9 && v >= -1e-9 && u + v <= 1.0 + 1e-9)
				{
					top = Math.Max(top, u * p.Z + v * q.Z + (1.0 - u - v) * r.Z);
				}
			}
		}
		return top;
	}

	private static string ReadCameraFile(string file)
	{
		if (!File.Exists(file))
		{
			throw new TerraException(RenderMessages.E1094(file));
		}
		return File.ReadAllText(file);
	}

	private static void PrintExtent(RenderScene scene, TextWriter o)
	{
		scene.Bounds(out V3 lo, out V3 hi);
		o.WriteLine(T("render.out.extent", Rm.Inv(lo.X, "0"), Rm.Inv(hi.X, "0"), Rm.Inv(lo.Y, "0"), Rm.Inv(hi.Y, "0"), Rm.Inv(lo.Z, "0"), Rm.Inv(hi.Z, "0")));
	}

	private static int Batch(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0 || a.Views.Length == 0)
		{
			e.WriteLine(T("render.out.needBatch"));
			return 2;
		}
		QualityPlan plan = PlanOf(a);
		// the whole file is read and checked before the first picture
		List<NamedView> views = CameraPath.ReadViews(ReadCameraFile(a.Views));
		int rc = OutputScene(a, plan, o, e, out RenderScene scene);
		if (rc != 0)
		{
			return rc;
		}
		PrintExtent(scene, o);
		HashSet<string> said = new HashSet<string>();
		int failed = 0;
		foreach (NamedView v in views)
		{
			RenderCamera c = v.Preset.HasValue
				? CameraPlanner.Frame(scene, v.Preset.Value, v.AzimuthDeg ?? a.Azimuth, (double)plan.Width / plan.Height)
				: new RenderCamera { Eye = v.Camera.Eye, Target = v.Camera.Target, FovDeg = v.Camera.FovDeg };
			if (Shot(scene, c, plan, a, Path.Combine(a.Out, v.Name + ".png"), said, o, e) == null)
			{
				failed++;
			}
		}
		return failed == 0 ? 0 : 3;
	}

	private static int Walkthrough(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0 || a.PathFile.Length == 0)
		{
			e.WriteLine(T("render.out.needWalk"));
			return 2;
		}
		if (a.Frames < 2 || a.Frames > AnimationPlanner.MaxFrames)
		{
			throw new TerraException(RenderOptionMessages.E1225("--frames", a.Frames, 2, AnimationPlanner.MaxFrames));
		}
		if (!(a.Fps >= 0.1 && a.Fps <= 50.0))
		{
			throw new TerraException(RenderOptionMessages.E1225("--fps", a.Fps, 0.1, 50.0));
		}
		QualityPlan plan = PlanOf(a);
		List<Waypoint> frames = CameraPath.Frames(CameraPath.ReadPath(ReadCameraFile(a.PathFile)), a.Frames);
		int rc = OutputScene(a, plan, o, e, out RenderScene scene);
		if (rc != 0)
		{
			return rc;
		}
		PrintExtent(scene, o);
		HashSet<string> said = new HashSet<string>();
		GifBuilder gif = new GifBuilder(plan.Width, plan.Height);
		for (int i = 0; i < frames.Count; i++)
		{
			RenderCamera c = new RenderCamera { Eye = frames[i].Eye, Target = frames[i].Target, FovDeg = frames[i].FovDeg };
			string file = Path.Combine(a.Out, "frame_" + (i + 1).ToString("0000", CultureInfo.InvariantCulture) + ".png");
			RenderResult r = Shot(scene, c, plan, a, file, said, o, e);
			if (r == null)
			{
				return 3;
			}
			gif.Add(r.ToSrgb8());
		}
		string anim = Path.Combine(a.Out, "walkthrough.gif");
		File.WriteAllBytes(anim, gif.Build(a.Fps));
		o.WriteLine(T("render.cli.wrote", anim));
		return 0;
	}
}
