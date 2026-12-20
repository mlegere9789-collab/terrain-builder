using System;
using System.Diagnostics;
using System.Threading;

namespace Terra.Render;

/// <summary>The three ready-made quality levels of the render dialog.</summary>
public enum QualityPreset
{
	Draft,
	Good,
	Best,
}

/// <summary>Everything the presets decide: samples, bounces, denoising, texture detail and the triangle budget of the scene.</summary>
public sealed class QualityPlan
{
	public QualityPreset Preset { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public int Samples { get; set; }

	public int MaxBounces { get; set; }

	public bool Denoise { get; set; }

	public double DenoiseStrength { get; set; }

	/// <summary>Side of the baked material textures in pixels (0 means flat colours).</summary>
	public int TextureSize { get; set; }

	/// <summary>The most triangles the scene may have; trees and distant objects are simplified to fit.</summary>
	public long TriangleBudget { get; set; }

	/// <summary>Whether windows and fine facade parts are added to buildings.</summary>
	public bool Windows { get; set; }

	public static QualityPlan Create(QualityPreset p, int width, int height)
	{
		QualityPlan q = new QualityPlan { Preset = p, Width = width, Height = height };
		switch (p)
		{
			case QualityPreset.Draft:
				q.Samples = 8;
				q.MaxBounces = 3;
				q.Denoise = true;
				q.DenoiseStrength = 0.8;
				q.TextureSize = 128;
				q.TriangleBudget = 400000;
				q.Windows = false;
				break;
			case QualityPreset.Good:
				q.Samples = 48;
				q.MaxBounces = 5;
				q.Denoise = true;
				q.DenoiseStrength = 0.45;
				q.TextureSize = 512;
				q.TriangleBudget = 3000000;
				q.Windows = true;
				break;
			default:
				q.Samples = 256;
				q.MaxBounces = 8;
				q.Denoise = true;
				q.DenoiseStrength = 0.2;
				q.TextureSize = 1024;
				q.TriangleBudget = 10000000;
				q.Windows = true;
				break;
		}
		return q;
	}

	/// <summary>The picture sizes offered as widths; the height follows the aspect ratio.</summary>
	public static readonly int[] Widths = { 480, 960, 1280, 1920, 2560, 3840 };

	public RenderSettings ToSettings(int seed = 1, int threads = 0)
	{
		return new RenderSettings
		{
			Width = Width,
			Height = Height,
			Samples = Samples,
			MaxBounces = MaxBounces,
			Denoise = Denoise,
			DenoiseStrength = DenoiseStrength,
			Seed = seed,
			Threads = threads,
			ToneMap = ToneMapKind.Filmic,
			AutoExposure = true,
		};
	}

	public QualityPlan Clone()
	{
		return (QualityPlan)MemberwiseClone();
	}
}

/// <summary>Time estimates for the quality dialog: a model calibrated by a short benchmark on this computer, and an exact-ish probe on the real scene.</summary>
public static class RenderEstimator
{
	private static double _pathsPerSecondPerThread;

	private static readonly object Gate = new object();

	/// <summary>Light paths one thread traces per second on a small reference scene on this computer (measured once, about a fifth of a second).</summary>
	public static double PathsPerSecondPerThread
	{
		get
		{
			lock (Gate)
			{
				if (_pathsPerSecondPerThread <= 0.0)
				{
					_pathsPerSecondPerThread = Measure();
				}
				return _pathsPerSecondPerThread;
			}
		}
	}

	public static void SetCalibrationForTests(double pathsPerSecondPerThread)
	{
		lock (Gate)
		{
			_pathsPerSecondPerThread = pathsPerSecondPerThread;
		}
	}

	public const long ReferenceTriangles = 4000;

	private static RenderScene ReferenceScene()
	{
		RenderScene s = new RenderScene { SunDirection = new V3(0.4, 0.3, 0.86).Unit() };
		int g = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.3, 0.4, 0.2), Roughness = 0.9 });
		int w = s.AddMaterial(new SceneMaterial { BaseColor = new Col(0.6, 0.5, 0.4), Roughness = 0.8 });
		s.AddObject(Prims.HeightField("ground", -30, -30, 2.0, 30, 30, (x, y) => 2.0 * Math.Sin(x * 0.2) * Math.Cos(y * 0.2), g));
		s.AddObject(Prims.Box("house", new V3(-4, -4, 0), new V3(4, 4, 6), w, SceneKind.Building));
		s.AddObject(Prims.Sphere("ball", new V3(10, 5, 2), 2.0, 16, 24, w));
		s.Camera = new RenderCamera { Eye = new V3(-30, -35, 20), Target = new V3(0, 0, 2), FovDeg = 45 };
		return s;
	}

	private static double Measure()
	{
		RenderScene s = ReferenceScene();
		RtScene rt = RtScene.Build(s);
		SkyModel sky = s.BuildSky();
		RenderSettings st = new RenderSettings { Width = 64, Height = 48, Samples = 6, MaxBounces = 4, Threads = 1, AutoExposure = true };
		PathTracer.Render(s, rt, sky, new RenderSettings { Width = 16, Height = 12, Samples = 1, MaxBounces = 2, Threads = 1 }, CancellationToken.None, null);
		Stopwatch sw = Stopwatch.StartNew();
		RenderResult r = PathTracer.Render(s, rt, sky, st, CancellationToken.None, null);
		double secs = Math.Max(1e-3, sw.Elapsed.TotalSeconds);
		return Math.Max(1000.0, r.Paths / secs);
	}

	/// <summary>Seconds to build the hierarchy and flatten the scene.</summary>
	public static double SetupSeconds(long triangles)
	{
		return 0.05 + triangles / 900000.0;
	}

	/// <summary>Estimated seconds for a picture of the plan in a scene of the given triangle count (a model, good to within a factor of about two; refine it with <see cref="Probe"/>).</summary>
	public static double Estimate(long triangles, QualityPlan plan, int threads = 0)
	{
		int t = threads > 0 ? threads : Environment.ProcessorCount;
		double pps = PathsPerSecondPerThread;
		double sceneFactor = 1.0 + 0.16 * Math.Max(0.0, Math.Log(Math.Max(1.0, triangles / (double)ReferenceTriangles), 2.0));
		double bounceFactor = (1.0 + Math.Min(plan.MaxBounces, 6)) / 5.0;
		double paths = (double)plan.Width * plan.Height * plan.Samples;
		double efficiency = Math.Min(t, 8) * 0.9 + Math.Max(0, t - 8) * 0.5;
		efficiency = Math.Max(1.0, efficiency);
		double render = paths * sceneFactor * bounceFactor / (pps * efficiency);
		double denoise = plan.Denoise ? plan.Width * plan.Height * 3.0e-7 * (1.0 + plan.DenoiseStrength * 3.0) : 0.0;
		return SetupSeconds(triangles) + render + denoise;
	}

	/// <summary>Renders a tiny version of the real scene and extrapolates; the answer includes the setup time of the scene already built.</summary>
	public static double Probe(RenderScene scene, RtScene rt, SkyModel sky, QualityPlan plan, int threads = 0)
	{
		RenderSettings probe = new RenderSettings { Width = 48, Height = Math.Max(8, (int)Math.Round(48.0 * plan.Height / plan.Width)), Samples = 2, MaxBounces = plan.MaxBounces, Threads = threads, TileSize = 16 };
		Stopwatch sw = Stopwatch.StartNew();
		RenderResult r = PathTracer.Render(scene, rt, sky, probe, CancellationToken.None, null);
		double secs = Math.Max(1e-3, sw.Elapsed.TotalSeconds);
		double perPath = secs / Math.Max(1L, r.Paths);
		double paths = (double)plan.Width * plan.Height * plan.Samples;
		double denoise = plan.Denoise ? plan.Width * plan.Height * 3.0e-7 * (1.0 + plan.DenoiseStrength * 3.0) : 0.0;
		return paths * perPath * 0.9 + denoise;
	}

	/// <summary>The estimate as a short phrase key and number: ("seconds", 40) or ("minutes", 12) or ("hours", 2.5).</summary>
	public static void Describe(double seconds, out string unit, out double value)
	{
		if (seconds < 90.0)
		{
			unit = "seconds";
			value = Math.Max(1.0, Math.Round(seconds / 5.0) * 5.0);
			if (seconds < 10.0)
			{
				value = Math.Max(1.0, Math.Round(seconds));
			}
		}
		else if (seconds < 5400.0)
		{
			unit = "minutes";
			value = Math.Max(2.0, Math.Round(seconds / 60.0));
		}
		else
		{
			unit = "hours";
			value = Math.Round(seconds / 360.0) / 10.0;
		}
	}
}
