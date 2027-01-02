using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Render;

/// <summary>How the finished radiance is turned into pixels.</summary>
public enum ToneMapKind
{
	/// <summary>Film-like curve (ACES approximation by Narkowicz): soft highlights, good for pictures.</summary>
	Filmic,
	/// <summary>Straight clip: pixel = encoded(min(1, radiance x exposure)). Used by the tests.</summary>
	Linear,
}

/// <summary>What one picture needs: size, quality and exposure.</summary>
public sealed class RenderSettings
{
	public int Width { get; set; } = 960;

	public int Height { get; set; } = 540;

	/// <summary>Light paths per pixel.</summary>
	public int Samples { get; set; } = 32;

	/// <summary>Largest number of surface bounces of a path.</summary>
	public int MaxBounces { get; set; } = 5;

	/// <summary>Seed of the random numbers: the same seed gives the same picture on every run and for any number of threads.</summary>
	public int Seed { get; set; } = 1;

	/// <summary>Number of worker threads; 0 uses every core.</summary>
	public int Threads { get; set; }

	public bool AutoExposure { get; set; } = true;

	/// <summary>Multiplier from radiance to display units when <see cref="AutoExposure"/> is off.</summary>
	public double ExposureScale { get; set; } = 1.0;

	/// <summary>Stops added to the exposure (positive is brighter).</summary>
	public double ExposureEv { get; set; }

	public ToneMapKind ToneMap { get; set; } = ToneMapKind.Filmic;

	/// <summary>Indirect light samples brighter than this (display-referred) are scaled down to calm single bright dots.</summary>
	public double FireflyClamp { get; set; } = 8000.0;

	public bool Denoise { get; set; }

	/// <summary>0 to 1.</summary>
	public double DenoiseStrength { get; set; } = 0.6;

	/// <summary>Size of the square blocks the picture is cut into (progress and cancel are checked between blocks).</summary>
	public int TileSize { get; set; } = 32;

	public RenderSettings Clone()
	{
		return (RenderSettings)MemberwiseClone();
	}
}

/// <summary>Progress of a render.</summary>
public struct RenderProgress
{
	public double Fraction;

	public double ElapsedSeconds;

	/// <summary>Estimated seconds left (0 when unknown).</summary>
	public double RemainingSeconds;
}

/// <summary>A finished picture in linear radiance with the guide images of the denoiser.</summary>
public sealed class RenderResult
{
	public int Width { get; set; }

	public int Height { get; set; }

	/// <summary>Linear radiance, RGB, top row first (W/(m2 sr)).</summary>
	public float[] Radiance { get; set; }

	public float[] Albedo { get; set; }

	public float[] Normal { get; set; }

	public float[] Depth { get; set; }

	public double Seconds { get; set; }

	public long Paths { get; set; }

	public double ExposureScale { get; set; }

	public ToneMapKind ToneMap { get; set; }

	public bool Denoised { get; set; }

	/// <summary>White balance, bloom and vignette applied when the light becomes pixels (null or all zero: none). The HDR file keeps the traced light.</summary>
	public PictureEffects Effects { get; set; }

	/// <summary>Mean of the three channels over the whole picture.</summary>
	public double MeanRadiance()
	{
		double s = 0;
		for (int i = 0; i < Radiance.Length; i++)
		{
			s += Radiance[i];
		}
		return s / Radiance.Length;
	}

	/// <summary>8-bit sRGB pixels (RGB, top row first).</summary>
	public byte[] ToSrgb8()
	{
		if (Effects != null && Effects.Any)
		{
			return Tone.ToSrgb8(Effects.Apply(Radiance, Width, Height, ExposureScale), 1.0, ToneMap);
		}
		return Tone.ToSrgb8(Radiance, ExposureScale, ToneMap);
	}

	public byte[] ToPng()
	{
		return Terra.Materials.Png.Encode(ToSrgb8(), Width, Height, 3, new[]
		{
			new KeyValuePair<string, string>("Software", "Terrain Builder render"),
			new KeyValuePair<string, string>("Terra.Samples", Paths <= 0 ? "0" : Rm.Inv(Paths / (double)(Width * Height), "0.#")),
		});
	}

	public byte[] ToRadianceHdr()
	{
		return Terra.Materials.RadianceHdr.Encode(Radiance, Width, Height, 1.0);
	}
}

/// <summary>Exposure and tone mapping.</summary>
public static class Tone
{
	/// <summary>
	/// Picks the multiplier that turns radiance into display values from the strength of the light: a white horizontal surface is shown at (E / 800 W/m2) to the power 0.3 (at most 1).
	/// Midday shows it near white; dusk and night stay darker than day but visible, like a photograph exposed for the scene.
	/// </summary>
	public static double AutoExposure(SkyModel sky, double ev)
	{
		double e = Math.Max(1e-6, sky.HorizontalIrradianceLuma);
		double white = Math.Min(1.0, Math.Pow(e / 800.0, 0.3));
		return Rm.Pi * white / e * Math.Pow(2.0, ev);
	}

	public static double Aces(double x)
	{
		x = Math.Max(0.0, x);
		double v = (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14);
		return Rm.Sat(v);
	}

	public static byte[] ToSrgb8(float[] rgb, double scale, ToneMapKind kind)
	{
		byte[] o = new byte[rgb.Length];
		for (int i = 0; i < rgb.Length; i++)
		{
			double x = rgb[i] * scale;
			double v = kind == ToneMapKind.Filmic ? Aces(x) : Rm.Sat(x);
			double e = Rm.LinearToSrgb(v);
			o[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(e * 255.0)));
		}
		return o;
	}
}

/// <summary>The path tracer: unidirectional paths with next-event estimation of the sun disc, deterministic for a seed.</summary>
public static class PathTracer
{
	private sealed class Camera
	{
		public V3 Eye, F, R, U;
		public double TanHalf, Aspect, OrthoH, Lens, Focus;
		public CameraKind Kind;
	}

	private static Camera MakeCamera(RenderCamera c, int w, int h)
	{
		string problem = c.Problem();
		if (problem != null)
		{
			throw new ArgumentException("The camera cannot be used: " + problem + ".");
		}
		Camera k = new Camera { Kind = c.Kind, Eye = c.Eye };
		V3 up = c.Up.Unit();
		V3 f = c.Kind == CameraKind.Panorama && (c.Target - c.Eye).Length < 1e-6 ? new V3(0, 1, 0) : (c.Target - c.Eye).Unit();
		V3 r = V3.Cross(f, up);
		if (r.Length < 1e-9)
		{
			r = V3.Cross(f, new V3(0, 1, 0));
		}
		r = r.Unit();
		k.F = f;
		k.R = r;
		k.U = V3.Cross(r, f).Unit();
		k.TanHalf = Math.Tan(c.FovDeg * Rm.DegToRad * 0.5);
		k.Aspect = (double)w / h;
		k.OrthoH = c.OrthoHeight;
		k.Lens = Math.Max(0.0, c.LensRadius);
		k.Focus = c.FocusDistance > 0.0 ? c.FocusDistance : Math.Max(1e-3, (c.Target - c.Eye).Length);
		return k;
	}

	private static void CameraRay(Camera c, double sx, double sy, int w, int h, ref Rng rng, out V3 o, out V3 d)
	{
		double x = sx / w * 2.0 - 1.0;
		double y = 1.0 - sy / h * 2.0;
		if (c.Kind == CameraKind.Orthographic)
		{
			o = c.Eye + c.R * (x * c.OrthoH * 0.5 * c.Aspect) + c.U * (y * c.OrthoH * 0.5);
			d = c.F;
			return;
		}
		if (c.Kind == CameraKind.Panorama)
		{
			double lon = x * Rm.Pi;
			double lat = y * Rm.Pi * 0.5;
			double cl = Math.Cos(lat);
			d = (c.F * (cl * Math.Cos(lon)) + c.R * (cl * Math.Sin(lon)) + c.U * Math.Sin(lat)).Unit();
			o = c.Eye;
			return;
		}
		d = (c.F + c.R * (x * c.TanHalf * c.Aspect) + c.U * (y * c.TanHalf)).Unit();
		o = c.Eye;
		if (c.Lens > 0.0)
		{
			double cosF = V3.Dot(d, c.F);
			V3 focusPoint = o + d * (c.Focus / Math.Max(cosF, 1e-6));
			double r = c.Lens * Math.Sqrt(rng.NextDouble());
			double a = Rm.TwoPi * rng.NextDouble();
			o = c.Eye + c.R * (r * Math.Cos(a)) + c.U * (r * Math.Sin(a));
			d = (focusPoint - o).Unit();
		}
	}

	/// <summary>Direction of the primary ray through the middle of a pixel (used by tests and by the focus tools).</summary>
	public static V3 PrimaryDirection(RenderCamera cam, int w, int h, double px, double py)
	{
		Camera c = MakeCamera(cam, w, h);
		Rng rng = new Rng(1, 1);
		CameraRay(c, px, py, w, h, ref rng, out V3 o, out V3 d);
		return d;
	}

	/// <summary>Renders the scene. Throws OperationCanceledException when cancelled. The progress callback may be called from worker threads; it must only store the numbers.</summary>
	public static RenderResult Render(RenderScene scene, RtScene rt, SkyModel sky, RenderSettings s, CancellationToken cancel, Action<RenderProgress> progress)
	{
		if (s.Width < 1 || s.Height < 1 || s.Width > 32768 || s.Height > 32768)
		{
			throw new ArgumentOutOfRangeException("s", "The picture size must be between 1 and 32768 pixels.");
		}
		if (s.Samples < 1)
		{
			throw new ArgumentOutOfRangeException("s", "At least one sample per pixel is needed.");
		}
		Camera cam = MakeCamera(scene.Camera, s.Width, s.Height);
		int w = s.Width, h = s.Height;
		if ((long)w * h * 3 > 2147000000L)
		{
			throw new ArgumentOutOfRangeException("s", "The picture is too large for one image buffer.");
		}
		float[] rad = new float[w * h * 3];
		// the guide images are only needed by the denoiser: without it they are not allocated (28 bytes per pixel saved)
		bool guides = s.Denoise && s.DenoiseStrength > 0.0;
		float[] alb = guides ? new float[w * h * 3] : null;
		float[] nrm = guides ? new float[w * h * 3] : null;
		float[] dep = guides ? new float[w * h] : null;
		double exposure = s.AutoExposure ? Tone.AutoExposure(sky, s.ExposureEv + scene.ExposureEv) : s.ExposureScale * Math.Pow(2.0, s.ExposureEv + scene.ExposureEv);
		int tile = Math.Max(4, Math.Min(256, s.TileSize));
		int tx = (w + tile - 1) / tile, ty = (h + tile - 1) / tile;
		int tiles = tx * ty;
		int done = 0;
		long paths = 0;
		Stopwatch clock = Stopwatch.StartNew();
		int threads = s.Threads > 0 ? s.Threads : Environment.ProcessorCount;
		ParallelOptions po = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads), CancellationToken = cancel };
		double clampLuma = s.FireflyClamp / Math.Max(exposure, 1e-12);
		Parallel.For(0, tiles, po, () => new RtStack(), (ti, state, stack) =>
		{
			cancel.ThrowIfCancellationRequested();
			int x0 = (ti % tx) * tile, y0 = (ti / tx) * tile;
			int x1 = Math.Min(w, x0 + tile), y1 = Math.Min(h, y0 + tile);
			for (int y = y0; y < y1; y++)
			{
				for (int x = x0; x < x1; x++)
				{
					int px = y * w + x;
					Rng rng = Rng.ForPixel(s.Seed, px);
					double sr = 0, sg = 0, sb = 0, ar = 0, ag = 0, ab = 0, nx = 0, ny = 0, nz = 0, dsum = 0;
					int dn = 0;
					for (int k = 0; k < s.Samples; k++)
					{
						double jx = s.Samples == 1 ? 0.5 : rng.NextDouble();
						double jy = s.Samples == 1 ? 0.5 : rng.NextDouble();
						CameraRay(cam, x + jx, y + jy, w, h, ref rng, out V3 o, out V3 d);
						Col c = Li(rt, sky, o, d, s.MaxBounces, ref rng, stack, clampLuma, out Col a, out V3 n, out double depth);
						if (!c.IsFinite)
						{
							c = Col.Black;
						}
						sr += c.R;
						sg += c.G;
						sb += c.B;
						if (depth >= 0.0)
						{
							ar += a.R;
							ag += a.G;
							ab += a.B;
							nx += n.X;
							ny += n.Y;
							nz += n.Z;
							dsum += depth;
							dn++;
						}
					}
					double inv = 1.0 / s.Samples;
					rad[3 * px] = (float)(sr * inv);
					rad[3 * px + 1] = (float)(sg * inv);
					rad[3 * px + 2] = (float)(sb * inv);
					if (!guides)
					{
					}
					else if (dn > 0)
					{
						alb[3 * px] = (float)(ar / dn);
						alb[3 * px + 1] = (float)(ag / dn);
						alb[3 * px + 2] = (float)(ab / dn);
						nrm[3 * px] = (float)(nx / dn);
						nrm[3 * px + 1] = (float)(ny / dn);
						nrm[3 * px + 2] = (float)(nz / dn);
						dep[px] = (float)(dsum / dn);
					}
					else
					{
						dep[px] = -1f;
					}
				}
			}
			Interlocked.Add(ref paths, (long)(x1 - x0) * (y1 - y0) * s.Samples);
			int dd = Interlocked.Increment(ref done);
			if (progress != null)
			{
				double el = clock.Elapsed.TotalSeconds;
				double fr = dd / (double)tiles;
				progress(new RenderProgress { Fraction = fr, ElapsedSeconds = el, RemainingSeconds = fr > 0.0 && fr < 1.0 ? el * (1.0 - fr) / fr : 0.0 });
			}
			return stack;
		}, st => { });
		RenderResult res = new RenderResult { Width = w, Height = h, Radiance = rad, Albedo = alb, Normal = nrm, Depth = dep, Paths = paths, ExposureScale = exposure, ToneMap = s.ToneMap, Effects = scene.Effects?.Clone() };
		if (s.Denoise && s.DenoiseStrength > 0.0)
		{
			cancel.ThrowIfCancellationRequested();
			Denoiser.Filter(res, s.DenoiseStrength);
			res.Denoised = true;
		}
		res.Seconds = clock.Elapsed.TotalSeconds;
		return res;
	}

	private static V3 SampleCone(V3 axis, double cosMax, double u1, double u2)
	{
		double z = 1.0 - u1 * (1.0 - cosMax);
		double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
		double phi = Rm.TwoPi * u2;
		axis.Basis(out V3 t, out V3 b);
		return t * (r * Math.Cos(phi)) + b * (r * Math.Sin(phi)) + axis * z;
	}

	private static Col Li(RtScene rt, SkyModel sky, V3 o, V3 d, int maxBounces, ref Rng rng, RtStack stack, double clampLuma, out Col albedo, out V3 normal, out double depth)
	{
		Col beta = Col.White;
		Col L = Col.Black;
		bool specular = true;
		albedo = Col.Black;
		normal = V3.Zero;
		depth = -1.0;
		double eps = rt.Epsilon;
		bool sun = sky.HasSun;
		bool fog = sky.HasFog;
		V3 eye = o, look = d;
		double fogDistance = double.PositiveInfinity;
		for (int bounce = 0; bounce <= maxBounces; bounce++)
		{
			if (!rt.Closest(o, d, 0.0, double.MaxValue, stack, out RtHit hit))
			{
				Col env = specular ? sky.RadianceWithSun(d) : sky.Radiance(d);
				L = L + Limit(beta * env, bounce, clampLuma);
				break;
			}
			SurfacePoint sp = Shading.Evaluate(rt, hit, o, d);
			if (bounce == 0)
			{
				fogDistance = hit.T;
				albedo = sp.Base;
				normal = sp.Ns;
				depth = hit.T;
			}
			V3 wo = -d;
			if (!sp.Emission.IsBlack)
			{
				L = L + beta * sp.Emission;
			}
			if (sun)
			{
				V3 wi = SampleCone(sky.SunDirection, SkyModel.CosSunRadius, rng.NextDouble(), rng.NextDouble());
				double cosS = V3.Dot(wi, sp.Ns);
				double cosG = V3.Dot(wi, sp.Ng);
				if (cosS != 0.0 && (cosS > 0.0) == (cosG > 0.0))
				{
					Col f = Bsdf.Eval(sp, wo, wi, out double pdf);
					if (!f.IsBlack)
					{
						V3 from = sp.P + sp.Ng * (eps * (cosG > 0.0 ? 1.0 : -1.0));
						Col tr = ShadowTransmittance(rt, stack, from, wi);
						if (!tr.IsBlack)
						{
							L = L + Limit(beta * f * tr * sky.SunIrradiance * (sky.CloudShadow(from) * Math.Abs(cosS)), bounce, clampLuma);
						}
					}
				}
			}
			if (bounce == maxBounces)
			{
				break;
			}
			BsdfSample bs = Bsdf.Sample(sp, wo, ref rng);
			if (!bs.Valid || !bs.Weight.IsFinite)
			{
				break;
			}
			beta = beta * bs.Weight;
			double side = V3.Dot(bs.Wi, sp.Ng) >= 0.0 ? 1.0 : -1.0;
			o = sp.P + sp.Ng * (eps * side);
			d = bs.Wi;
			// crossing a clear solid body keeps the type of the earlier bounce, like a thin pane: the shadow ray has already counted the sun behind it
			bool crossedSolid = bs.Specular && !sp.Thin && sp.Transmission > 1e-4 && sp.Roughness < Bsdf.SmoothRoughness && V3.Dot(bs.Wi, sp.Ng) * V3.Dot(wo, sp.Ng) < 0.0;
			if (!bs.PassThrough && !crossedSolid)
			{
				specular = bs.Specular;
			}
			if (bounce >= 3)
			{
				double q = Math.Max(0.05, Math.Min(0.95, beta.Max));
				if (rng.NextDouble() > q)
				{
					break;
				}
				beta = beta / q;
			}
			if (beta.Max <= 0.0)
			{
				break;
			}
		}
		// fog lies between the camera and what it sees first; light that bounces between surfaces is not dimmed
		return fog ? sky.ThroughFog(L, eye, look, fogDistance, rt.Min.Z) : L;
	}

	private static Col Limit(Col c, int bounce, double clampLuma)
	{
		if (bounce == 0)
		{
			return c;
		}
		double l = c.Luma;
		if (l > clampLuma && l > 0.0)
		{
			return c * (clampLuma / l);
		}
		return c;
	}

	/// <summary>Light that gets through from the surface point towards the sun: black when blocked, white when free, tinted when it crosses thin or smooth solid glass.</summary>
	private static Col ShadowTransmittance(RtScene rt, RtStack stack, V3 o, V3 dir)
	{
		Col t = Col.White;
		double eps = rt.Epsilon;
		for (int i = 0; i < 6; i++)
		{
			if (!rt.Closest(o, dir, 0.0, double.MaxValue, stack, out RtHit hit))
			{
				return t;
			}
			SurfacePoint sp = Shading.Evaluate(rt, hit, o, dir);
			Col k = Bsdf.ShadowTransmittance(sp, dir);
			if (k.IsBlack)
			{
				return Col.Black;
			}
			t = t * k;
			o = sp.P + dir * (eps * 4.0);
		}
		return Col.Black;
	}
}

/// <summary>A small edge-preserving filter for noisy pictures: the light is divided by the albedo, smoothed across pixels that share normal and depth, then multiplied by the albedo again, so textures stay sharp.</summary>
public static class Denoiser
{
	public static void Filter(RenderResult r, double strength)
	{
		int w = r.Width, h = r.Height;
		strength = Rm.Sat(strength);
		int radius = 1 + (int)Math.Round(strength * 3.0);
		float[] src = r.Radiance;
		float[] irr = new float[src.Length];
		for (int i = 0; i < w * h; i++)
		{
			for (int c = 0; c < 3; c++)
			{
				irr[3 * i + c] = src[3 * i + c] / Math.Max(0.05f, r.Albedo[3 * i + c]);
			}
		}
		float[] outp = new float[src.Length];
		double sigmaS = Math.Max(0.8, radius * 0.6);
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				int p = y * w + x;
				if (r.Depth[p] < 0f)
				{
					outp[3 * p] = src[3 * p];
					outp[3 * p + 1] = src[3 * p + 1];
					outp[3 * p + 2] = src[3 * p + 2];
					continue;
				}
				double lp = (irr[3 * p] + irr[3 * p + 1] + irr[3 * p + 2]) / 3.0;
				double sr = 0, sg = 0, sb = 0, sw = 0;
				for (int dy = -radius; dy <= radius; dy++)
				{
					int yy = y + dy;
					if (yy < 0 || yy >= h)
					{
						continue;
					}
					for (int dx = -radius; dx <= radius; dx++)
					{
						int xx = x + dx;
						if (xx < 0 || xx >= w)
						{
							continue;
						}
						int q = yy * w + xx;
						if (r.Depth[q] < 0f)
						{
							continue;
						}
						double wgt = Math.Exp(-(dx * dx + dy * dy) / (2.0 * sigmaS * sigmaS));
						double dn = (r.Normal[3 * p] - r.Normal[3 * q]) * (r.Normal[3 * p] - r.Normal[3 * q]) + (r.Normal[3 * p + 1] - r.Normal[3 * q + 1]) * (r.Normal[3 * p + 1] - r.Normal[3 * q + 1]) + (r.Normal[3 * p + 2] - r.Normal[3 * q + 2]) * (r.Normal[3 * p + 2] - r.Normal[3 * q + 2]);
						wgt *= Math.Exp(-dn / 0.05);
						double dd = (r.Depth[p] - r.Depth[q]) / Math.Max(1e-3, 0.02 * r.Depth[p]);
						wgt *= Math.Exp(-dd * dd * 0.5);
						double da = Math.Abs(r.Albedo[3 * p] - r.Albedo[3 * q]) + Math.Abs(r.Albedo[3 * p + 1] - r.Albedo[3 * q + 1]) + Math.Abs(r.Albedo[3 * p + 2] - r.Albedo[3 * q + 2]);
						wgt *= Math.Exp(-da * da / 0.02);
						double lq = (irr[3 * q] + irr[3 * q + 1] + irr[3 * q + 2]) / 3.0;
						double dl = (lp - lq) / (0.25 * (lp + lq) + 1e-6 * 0 + 1e-3);
						wgt *= Math.Exp(-dl * dl * 0.5 / (0.5 + 3.0 * strength));
						sr += wgt * irr[3 * q];
						sg += wgt * irr[3 * q + 1];
						sb += wgt * irr[3 * q + 2];
						sw += wgt;
					}
				}
				if (sw > 0.0)
				{
					double a0 = Math.Max(0.05f, r.Albedo[3 * p]), a1 = Math.Max(0.05f, r.Albedo[3 * p + 1]), a2 = Math.Max(0.05f, r.Albedo[3 * p + 2]);
					outp[3 * p] = (float)(sr / sw * a0);
					outp[3 * p + 1] = (float)(sg / sw * a1);
					outp[3 * p + 2] = (float)(sb / sw * a2);
				}
				else
				{
					outp[3 * p] = src[3 * p];
					outp[3 * p + 1] = src[3 * p + 1];
					outp[3 * p + 2] = src[3 * p + 2];
				}
			}
		}
		r.Radiance = outp;
	}
}
