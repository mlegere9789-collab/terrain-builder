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
		s.Effects.Flare = a.Effects.Flare;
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

	/// <summary>The message key of a stereo or flare option that cannot work with the command, or null.</summary>
	private static string RefusedLens(Args a)
	{
		if (a.Ipd.HasValue && !a.Stereo)
		{
			return "render.stereo.needStereo";
		}
		if (a.Stereo && a.Command != "image" && a.Command != "panorama")
		{
			return "render.stereo.where";
		}
		if (a.Stereo && a.Cube.Length > 0)
		{
			return "render.stereo.cube";
		}
		bool noLens = a.Command == "panorama" || a.Command == "export" || (a.Command == "image" && a.View == ViewKind.Panorama);
		return a.Effects.Flare && noLens ? "render.flare.where" : null;
	}

	/// <summary>Both eyes of one view, written as one PNG (and one HDR file when asked): over and under, or side by side, the left eye first.</summary>
	private static int StereoShot(RenderScene scene, RenderCamera camera, QualityPlan plan, Args a, bool overUnder, string file, string hdr, ToneMapKind toneMap, TextWriter o, TextWriter e)
	{
		(RenderCamera left, RenderCamera right) = StereoRig.Eyes(camera, a.Ipd ?? StereoRig.DefaultEyeDistanceM);
		HashSet<string> said = new HashSet<string>();
		List<RenderResult> eyes = new List<RenderResult>();
		foreach (RenderCamera eye in new[] { left, right })
		{
			RenderScene view = scene.ShallowCopy();
			view.Camera = eye;
			ImageOutcome r = RenderPipeline.RenderImage(view, plan, a.Seed, a.Threads, CancellationToken.None, null, toneMap);
			foreach (Msg m in r.Messages.Where(m => m.Code != "I1089"))
			{
				if (said.Add(m.ToString()))
				{
					(r.Ok ? o : e).WriteLine(m.ToString());
				}
			}
			if (!r.Ok)
			{
				return 3;
			}
			eyes.Add(r.Result);
		}
		int w = plan.Width, h = plan.Height, wide = overUnder ? w : 2 * w, high = overUnder ? 2 * h : h;
		// the effects (with the flare) belong to one eye each: they are applied before the two pictures are joined
		byte[] px = StereoRig.Join(eyes[0].ToSrgb8(), eyes[1].ToSrgb8(), w, h, overUnder);
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
		File.WriteAllBytes(file, Terra.Materials.Png.Encode(px, wide, high, 3, new[] { new KeyValuePair<string, string>("Software", "Terrain Builder render") }));
		o.WriteLine(T("render.cli.wrote", file));
		if (hdr.Length > 0)
		{
			RenderResult both = new RenderResult { Width = wide, Height = high, Radiance = StereoRig.Join(eyes[0].Radiance, eyes[1].Radiance, w, h, overUnder), ExposureScale = eyes[0].ExposureScale, ToneMap = toneMap };
			File.WriteAllBytes(hdr, both.ToRadianceHdr());
			o.WriteLine(T("render.cli.wrote", hdr));
		}
		return 0;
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
		// without --eye: where the ready-made panorama view stands, a person's height above the ground in the middle of the scene
		V3 forward = camera.Target - camera.Eye;
		camera.Eye = a.Eye ?? camera.Eye;
		camera.Target = camera.Eye + forward;
		HashSet<string> said = new HashSet<string>();
		if (a.Out.Length > 0 && a.Stereo)
		{
			return StereoShot(scene, camera, pano, a, true, a.Out, "", ToneMapKind.Filmic, o, e);
		}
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
