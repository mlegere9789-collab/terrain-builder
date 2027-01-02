using System;
using Terra.Sun;

namespace Terra.Render;

/// <summary>What the camera and the lens do to the finished radiance before it becomes pixels. Every value at its default changes nothing; the HDR file keeps the light as it was traced.</summary>
public sealed class PictureEffects
{
	/// <summary>Colour temperature in kelvin of the light that is shown as neutral grey; 0 leaves the colours as they are.</summary>
	public double WhiteBalanceK { get; set; }

	/// <summary>Glare around what is brighter than the white of the picture, 0 (none) to 1.</summary>
	public double Bloom { get; set; }

	/// <summary>Darkening towards the corners, 0 (none) to 1 (black corners).</summary>
	public double Vignette { get; set; }

	/// <summary>Streaks and ghosts of the lens when the sun is in the picture.</summary>
	public bool Flare { get; set; }

	/// <summary>Where the sun is seen in this picture; null when it is not seen. Found for each picture by <see cref="LensFlare.Locate"/>.</summary>
	public FlareSun Sun { get; set; }

	/// <summary>True when any effect changes the picture.</summary>
	public bool Any => WhiteBalanceK > 0.0 || Bloom > 0.0 || Vignette > 0.0 || (Flare && Sun != null);

	/// <summary>White balance, then glare, then vignette, on the exposed light (1 = the white of the picture before the tone curve). Returns a new array.</summary>
	public float[] Apply(float[] radiance, int width, int height, double exposure)
	{
		float[] x = new float[radiance.Length];
		double[] gain = { 1.0, 1.0, 1.0 };
		if (WhiteBalanceK > 0.0)
		{
			LightModel.ColorTemperatureToLinearRgb(Rm.Clamp(WhiteBalanceK, 2000.0, 15000.0), out double r, out double g, out double b);
			LightModel.ColorTemperatureToLinearRgb(6500.0, out double r0, out double g0, out double b0);
			Col k = new Col(r0 / Math.Max(1e-3, r), g0 / Math.Max(1e-3, g), b0 / Math.Max(1e-3, b));
			// the brightness of a grey stays as it was
			k = k / k.Luma;
			gain[0] = k.R;
			gain[1] = k.G;
			gain[2] = k.B;
		}
		for (int i = 0; i < x.Length; i++)
		{
			x[i] = (float)(radiance[i] * exposure * gain[i % 3]);
		}
		if (Bloom > 0.0)
		{
			AddBloom(x, width, height, Rm.Sat(Bloom));
		}
		if (Flare && Sun != null)
		{
			LensFlare.Draw(x, width, height, Sun);
		}
		if (Vignette > 0.0)
		{
			double v = Rm.Sat(Vignette), cx = width * 0.5, cy = height * 0.5, corner = cx * cx + cy * cy;
			for (int py = 0; py < height; py++)
			{
				for (int px = 0; px < width; px++)
				{
					double dx = px + 0.5 - cx, dy = py + 0.5 - cy;
					float f = (float)(1.0 - v * (dx * dx + dy * dy) / corner);
					int o = 3 * (py * width + px);
					x[o] *= f;
					x[o + 1] *= f;
					x[o + 2] *= f;
				}
			}
		}
		return x;
	}

	/// <summary>What is above white is spread by two blurs (a tight one and a wide one) and added back. The sun is thousands of times brighter than white, so its share is capped.</summary>
	private static void AddBloom(float[] x, int w, int h, double strength)
	{
		float[] excess = new float[x.Length];
		bool any = false;
		for (int i = 0; i < x.Length; i++)
		{
			float e = Math.Min(60f, x[i] - 1f);
			if (e > 0f)
			{
				excess[i] = e;
				any = true;
			}
		}
		if (!any)
		{
			return;
		}
		int side = Math.Max(w, h);
		float[] near = Blur(excess, w, h, Math.Max(1, side / 100));
		float[] far = Blur(excess, w, h, Math.Max(3, side / 20));
		for (int i = 0; i < x.Length; i++)
		{
			x[i] += (float)(strength * (0.6 * near[i] + 0.4 * far[i]));
		}
	}

	/// <summary>Three box blurs in each direction (close to a Gaussian); light that leaves the picture is lost.</summary>
	private static float[] Blur(float[] src, int w, int h, int radius)
	{
		float[] a = (float[])src.Clone(), b = new float[src.Length];
		for (int pass = 0; pass < 3; pass++)
		{
			for (int y = 0; y < h; y++)
			{
				Box(a, b, 3 * y * w, 3, w, radius);
			}
			for (int xx = 0; xx < w; xx++)
			{
				Box(b, a, 3 * xx, 3 * w, h, radius);
			}
		}
		return a;
	}

	private static void Box(float[] from, float[] to, int start, int stride, int n, int radius)
	{
		float inv = 1f / (2 * radius + 1);
		for (int c = 0; c < 3; c++)
		{
			double sum = 0;
			for (int i = 0; i <= radius && i < n; i++)
			{
				sum += from[start + c + i * stride];
			}
			for (int i = 0; i < n; i++)
			{
				to[start + c + i * stride] = (float)sum * inv;
				if (i + radius + 1 < n)
				{
					sum += from[start + c + (i + radius + 1) * stride];
				}
				if (i - radius >= 0)
				{
					sum -= from[start + c + (i - radius) * stride];
				}
			}
		}
	}

	public PictureEffects Clone()
	{
		return (PictureEffects)MemberwiseClone();
	}
}

/// <summary>Where the sun is seen, in pixels from the top left corner, and the share of its light that the drawn clouds let through.</summary>
public sealed record FlareSun(double X, double Y, double Strength);

/// <summary>A simple lens flare of the sun: a glow, six streaks and three ghosts on the line through the middle of the picture. It is drawn, not computed from a lens.</summary>
public static class LensFlare
{
	/// <summary>Null when there is no flare: no sun (night, moonlight), not a perspective camera, the sun outside the picture or hidden from the camera by something in the scene.</summary>
	public static FlareSun Locate(RenderScene scene, RtScene rt, SkyModel sky, int width, int height)
	{
		RenderCamera c = scene.Camera;
		if (c.Kind != CameraKind.Perspective || !sky.HasSun || (scene.Sky != null && scene.Sky.Moon))
		{
			return null;
		}
		V3 sun = sky.SunDirection;
		V3 f = (c.Target - c.Eye).Unit();
		V3 r = V3.Cross(f, c.Up.Unit());
		if (r.Length < 1e-9)
		{
			r = V3.Cross(f, new V3(0, 1, 0));
		}
		r = r.Unit();
		V3 u = V3.Cross(r, f).Unit();
		double z = V3.Dot(sun, f);
		if (z <= 1e-6)
		{
			return null;
		}
		double half = Math.Tan(c.FovDeg * Rm.DegToRad * 0.5);
		double x = V3.Dot(sun, r) / z / (half * width / height);
		double y = V3.Dot(sun, u) / z / half;
		if (Math.Abs(x) > 1.0 || Math.Abs(y) > 1.0 || rt.Occluded(c.Eye, sun, 1e-3, 1e9, new RtStack()))
		{
			return null;
		}
		double through = Rm.Sat(1.0 - sky.CloudAlpha(sun));
		return through > 0.0 ? new FlareSun((x + 1.0) * 0.5 * width, (1.0 - y) * 0.5 * height, through) : null;
	}

	/// <summary>Adds the flare to exposed light (1 = the white of the picture). It only adds light.</summary>
	internal static void Draw(float[] x, int w, int h, FlareSun sun)
	{
		double size = Math.Sqrt((double)w * w + (double)h * h);
		// place on the line from the sun through the middle (0 = the sun, 1 = the middle), radius as a share of the diagonal, colour
		(double At, double Radius, double R, double G, double B)[] ghosts = { (0.6, 0.025, 0.06, 0.048, 0.03), (1.35, 0.045, 0.024, 0.054, 0.036), (1.8, 0.075, 0.024, 0.03, 0.054) };
		for (int py = 0; py < h; py++)
		{
			for (int px = 0; px < w; px++)
			{
				double dx = px + 0.5 - sun.X, dy = py + 0.5 - sun.Y, d = Math.Sqrt(dx * dx + dy * dy);
				double glow = d / (0.05 * size);
				double light = 0.8 * Math.Exp(-glow * glow) + 0.5 * Math.Pow(Math.Abs(Math.Cos(3.0 * Math.Atan2(dy, dx))), 80.0) * Math.Exp(-d / (0.15 * size));
				double r = light, g = light * 0.95, b = light * 0.85;
				foreach (var k in ghosts)
				{
					double gx = px + 0.5 - (sun.X + k.At * (w * 0.5 - sun.X)), gy = py + 0.5 - (sun.Y + k.At * (h * 0.5 - sun.Y));
					if (gx * gx + gy * gy <= k.Radius * k.Radius * size * size)
					{
						r += k.R;
						g += k.G;
						b += k.B;
					}
				}
				int o = 3 * (py * w + px);
				x[o] += (float)(sun.Strength * r);
				x[o + 1] += (float)(sun.Strength * g);
				x[o + 2] += (float)(sun.Strength * b);
			}
		}
	}
}
