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

	/// <summary>True when any effect changes the picture.</summary>
	public bool Any => WhiteBalanceK > 0.0 || Bloom > 0.0 || Vignette > 0.0;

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
