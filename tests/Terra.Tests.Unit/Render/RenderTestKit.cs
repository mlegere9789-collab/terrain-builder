using System;
using System.Threading;
using Terra.Render;

namespace Terra.Tests.RenderTests;

/// <summary>Small scenes and a one-call renderer for the analytic tests.</summary>
internal static class RenderTestKit
{
	public static RenderScene Scene(SkySettings sky, V3 sunDir)
	{
		RenderScene s = new RenderScene { Sky = sky, SunDirection = sunDir.Unit() };
		return s;
	}

	public static SceneMaterial Mat(double r, double g, double b, double rough = 0.9, double metal = 0.0, double ior = 1.5)
	{
		return new SceneMaterial { BaseColor = new Col(r, g, b), Roughness = rough, Metallic = metal, Ior = ior };
	}

	public static RenderSettings Linear(int w, int h, int spp, int bounces = 4)
	{
		return new RenderSettings { Width = w, Height = h, Samples = spp, MaxBounces = bounces, AutoExposure = false, ExposureScale = 1.0, ToneMap = ToneMapKind.Linear, Seed = 7, Threads = 2, TileSize = 16 };
	}

	public static RenderResult Render(RenderScene scene, RenderSettings s)
	{
		RtScene rt = RtScene.Build(scene);
		SkyModel sky = scene.BuildSky();
		return PathTracer.Render(scene, rt, sky, s, CancellationToken.None, null);
	}

	public static SkySettings Furnace(double l = 1.0)
	{
		return new SkySettings { Uniform = true, UniformRadiance = new Col(l) };
	}

	public static RenderCamera LookAt(V3 eye, V3 target, double fov = 30.0)
	{
		return new RenderCamera { Eye = eye, Target = target, FovDeg = fov };
	}

	/// <summary>Mean of one channel over a centred square block of the picture.</summary>
	public static double CentreMean(RenderResult r, double fraction, int channel = 1)
	{
		int bw = Math.Max(1, (int)(r.Width * fraction)), bh = Math.Max(1, (int)(r.Height * fraction));
		int x0 = (r.Width - bw) / 2, y0 = (r.Height - bh) / 2;
		double sum = 0;
		for (int y = y0; y < y0 + bh; y++)
		{
			for (int x = x0; x < x0 + bw; x++)
			{
				sum += r.Radiance[3 * (y * r.Width + x) + channel];
			}
		}
		return sum / (bw * bh);
	}
}
