using System;
using System.Threading.Tasks;

namespace Terra.Materials;

/// <summary>A baked sky: a latitude-longitude (equirectangular) image of linear RGB radiance. The image centre looks north, azimuth grows to the right (east), the top row is the zenith.</summary>
public sealed class SkyImage
{
	public SkyImage(SkySpec spec, int width, int height, float[] rgb)
	{
		Spec = spec;
		Width = width;
		Height = height;
		Rgb = rgb;
	}

	public SkySpec Spec { get; }

	public int Width { get; }

	public int Height { get; }

	/// <summary>Linear RGB, 3 floats per pixel, row 0 = zenith.</summary>
	public float[] Rgb { get; }

	public float MaxValue
	{
		get
		{
			float m = 0f;
			for (int i = 0; i < Rgb.Length; i++)
			{
				if (Rgb[i] > m)
				{
					m = Rgb[i];
				}
			}
			return m;
		}
	}

	/// <summary>A copy turned about the vertical axis: what looked north now looks <paramref name="degrees"/> clockwise from north. Used to align the sky with the north of the model.</summary>
	public SkyImage Rolled(double degrees)
	{
		double d = Mx.Finite(degrees) ? degrees : 0.0;
		int shift = (int)Math.Round(d / 360.0 * Width);
		float[] o = new float[Rgb.Length];
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				int sx = Mx.Mod(x - shift, Width);
				int a = (y * Width + sx) * 3;
				int b = (y * Width + x) * 3;
				o[b] = Rgb[a];
				o[b + 1] = Rgb[a + 1];
				o[b + 2] = Rgb[a + 2];
			}
		}
		SkySpec s = Spec.Clone();
		s.SunAzimuthDeg = Spec.SunAzimuthDeg + d;
		return new SkyImage(s, Width, Height, o);
	}

	public byte[] ToRadianceHdr()
	{
		return RadianceHdr.Encode(Rgb, Width, Height, 1.0);
	}

	/// <summary>Direction of the centre of a pixel as (east, north, up).</summary>
	public Vec3 DirectionOf(int x, int y)
	{
		return SkyBaker.Direction((x + 0.5) / Width, (y + 0.5) / Height);
	}

	/// <summary>A tone mapped 8-bit preview (RGB). With autoExposure the picture is brightened or darkened so the median pixel is a mid grey; a night sky is still readable.</summary>
	public byte[] PreviewRgb(int maxWidth, bool autoExposure, out int w, out int h)
	{
		int step = Math.Max(1, (int)Math.Ceiling(Width / (double)Math.Max(16, maxWidth)));
		w = Math.Max(1, Width / step);
		h = Math.Max(1, Height / step);
		double gain = 1.0;
		if (autoExposure)
		{
			double[] lum = new double[w * h];
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					int i = ((y * step) * Width + x * step) * 3;
					lum[y * w + x] = 0.2126 * Rgb[i] + 0.7152 * Rgb[i + 1] + 0.0722 * Rgb[i + 2];
				}
			}
			Array.Sort(lum);
			double med = lum[lum.Length / 2];
			gain = med > 1e-12 ? Mx.Clamp(0.18 / med, 1e-3, 1e6) : 1.0;
		}
		byte[] o = new byte[w * h * 3];
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				int i = ((y * step) * Width + x * step) * 3;
				for (int c = 0; c < 3; c++)
				{
					double v = Rgb[i + c] * gain;
					double t = v * (2.51 * v + 0.03) / (v * (2.43 * v + 0.59) + 0.14);
					o[(y * w + x) * 3 + c] = Mx.ToByte(Mx.LinearToSrgb(t));
				}
			}
		}
		return o;
	}

	public byte[] PreviewPng(int maxWidth = 512, bool autoExposure = true)
	{
		int w;
		int h;
		byte[] rgb = PreviewRgb(maxWidth, autoExposure, out w, out h);
		return Png.Encode(rgb, w, h, 3);
	}
}

/// <summary>
/// Generates skies with the Preetham et al. (1999) analytic daylight model for clear sky, the CIE overcast sky for clouds,
/// a noise cloud layer, a physically scaled sun disc and a lit ground. Pure computation, deterministic, no data files.
/// Output units: 1.0 = 8 kcd/m2 (so a clear noon sky is about 1, the sun disc about 1e5, as in photographed HDRIs).
/// </summary>
public static class SkyBaker
{
	/// <summary>Output value per kcd/m2.</summary>
	public const double UnitsPerKcd = 0.125;

	private const double SunSolidAngle = 6.8e-5;

	private const double SunRadiusRad = 0.2665 * Math.PI / 180.0;

	/// <summary>Direction (east, north, up) of an image position; u,v in 0..1 with (0.5, 0.5) at the horizon looking north.</summary>
	public static Vec3 Direction(double u, double v)
	{
		double az = (u - 0.5) * 2.0 * Math.PI;
		double th = v * Math.PI;
		double s = Math.Sin(th);
		return new Vec3(s * Math.Sin(az), s * Math.Cos(az), Math.Cos(th));
	}

	public static Vec3 SunDirection(SkySpec spec)
	{
		double e = spec.SunElevationDeg * Math.PI / 180.0;
		double a = spec.SunAzimuthDeg * Math.PI / 180.0;
		return new Vec3(Math.Sin(a) * Math.Cos(e), Math.Cos(a) * Math.Cos(e), Math.Sin(e));
	}

	private struct Coef
	{
		public double A, B, C, D, E;
	}

	private static Coef PerezY(double t)
	{
		return new Coef { A = 0.1787 * t - 1.4630, B = -0.3554 * t + 0.4275, C = -0.0227 * t + 5.3251, D = 0.1206 * t - 2.5771, E = -0.0670 * t + 0.3703 };
	}

	private static Coef Perezx(double t)
	{
		return new Coef { A = -0.0193 * t - 0.2592, B = -0.0665 * t + 0.0008, C = -0.0004 * t + 0.2125, D = -0.0641 * t - 0.8989, E = -0.0033 * t + 0.0452 };
	}

	private static Coef Perezy2(double t)
	{
		return new Coef { A = -0.0167 * t - 0.2608, B = -0.0950 * t + 0.0092, C = -0.0079 * t + 0.2102, D = -0.0441 * t - 1.6537, E = -0.0109 * t + 0.0529 };
	}

	private static double F(Coef c, double cosTheta, double gamma)
	{
		double ct = Math.Max(cosTheta, 0.01);
		return (1.0 + c.A * Math.Exp(c.B / ct)) * (1.0 + c.C * Math.Exp(c.D * gamma) + c.E * Math.Cos(gamma) * Math.Cos(gamma));
	}

	private sealed class Model
	{
		public SkySpec Spec;
		public Vec3 Sun;
		public double ThetaS;
		public double Twilight;
		public Coef Cy, Cx, Cyy;
		public double Yz, xz, yz;
		public double F0Y, F0x, F0y;
		public double OvercastZenith;
		public double SunE;
		public double SunR, SunG, SunB;
		public double GroundKcd;
		public double SunVisible;
		public uint Seed;
		public double CloudAtSun;
	}

	private static Model Prepare(SkySpec spec)
	{
		Model m = new Model { Spec = spec };
		double elev = spec.SunElevationDeg;
		double thetaS = Math.PI / 2.0 - Math.Max(elev, 0.0) * Math.PI / 180.0;
		double t = spec.Turbidity;
		m.Sun = SunDirection(spec);
		m.ThetaS = thetaS;
		m.Twilight = elev >= 0.0 ? 1.0 : Math.Pow(10.0, 0.4 * elev);
		m.Cy = PerezY(t);
		m.Cx = Perezx(t);
		m.Cyy = Perezy2(t);
		double chi = (4.0 / 9.0 - t / 120.0) * (Math.PI - 2.0 * thetaS);
		m.Yz = Math.Max(0.05, (4.0453 * t - 4.9710) * Math.Tan(chi) - 0.2155 * t + 2.4192);
		double ts = thetaS;
		double ts2 = ts * ts;
		double ts3 = ts2 * ts;
		m.xz = t * t * (0.00166 * ts3 - 0.00375 * ts2 + 0.00209 * ts) + t * (-0.02903 * ts3 + 0.06377 * ts2 - 0.03202 * ts + 0.00394) + (0.11693 * ts3 - 0.21196 * ts2 + 0.06052 * ts + 0.25886);
		m.yz = t * t * (0.00275 * ts3 - 0.00610 * ts2 + 0.00317 * ts) + t * (-0.04214 * ts3 + 0.08970 * ts2 - 0.04153 * ts + 0.00516) + (0.15346 * ts3 - 0.26756 * ts2 + 0.06670 * ts + 0.26688);
		m.F0Y = F(m.Cy, 1.0, thetaS);
		m.F0x = F(m.Cx, 1.0, thetaS);
		m.F0y = F(m.Cyy, 1.0, thetaS);
		m.OvercastZenith = 1.2 + 3.0 * Math.Sin(Math.Max(elev, 0.0) * Math.PI / 180.0);
		double sinE = Math.Sin(Math.Max(elev, 0.3) * Math.PI / 180.0);
		double tau = 0.12 + 0.04 * (t - 2.0);
		m.SunE = elev <= -1.0 ? 0.0 : 133000.0 * Math.Exp(-tau / sinE) * Mx.Smooth(-0.8, 0.5, elev);
		double warm = Math.Pow(1.0 - sinE, 3.0);
		double sr = 1.0;
		double sg = 1.0 - 0.40 * warm;
		double sb = 1.0 - 0.75 * warm;
		double sl = 0.2126 * sr + 0.7152 * sg + 0.0722 * sb;
		m.SunR = sr / sl;
		m.SunG = sg / sl;
		m.SunB = sb / sl;
		m.Seed = unchecked((uint)spec.Seed * 2654435761U + 12345U);
		m.CloudAtSun = CloudMask(m, m.Sun.X, m.Sun.Y, m.Sun.Z);
		m.SunVisible = 1.0 - m.CloudAtSun * Mx.Sat(spec.CloudCover / 0.3);
		return m;
	}

	// linear light triple; Rgb clamps to 0..1 so radiance is carried in plain doubles
	private static void XyY(double x, double y, double lum, out double r, out double g, out double b)
	{
		if (y < 1e-6)
		{
			r = 0.0;
			g = 0.0;
			b = 0.0;
			return;
		}
		double X = x / y * lum;
		double Z = (1.0 - x - y) / y * lum;
		r = Math.Max(0.0, 3.2406 * X - 1.5372 * lum - 0.4986 * Z);
		g = Math.Max(0.0, -0.9689 * X + 1.8758 * lum + 0.0415 * Z);
		b = Math.Max(0.0, 0.0557 * X - 0.2040 * lum + 1.0570 * Z);
	}

	private static double Hash3(int x, int y, int z, uint seed)
	{
		return (Noise.Mix(Noise.Hash(x, y, seed) ^ (uint)z * 0x9E3779B1U) >> 8) / 16777216.0;
	}

	private static double Value3(double x, double y, double z, uint seed)
	{
		double fx = Math.Floor(x);
		double fy = Math.Floor(y);
		double fz = Math.Floor(z);
		int ix = (int)fx;
		int iy = (int)fy;
		int iz = (int)fz;
		double tx = Mx.Quintic(x - fx);
		double ty = Mx.Quintic(y - fy);
		double tz = Mx.Quintic(z - fz);
		double c000 = Hash3(ix, iy, iz, seed), c100 = Hash3(ix + 1, iy, iz, seed), c010 = Hash3(ix, iy + 1, iz, seed), c110 = Hash3(ix + 1, iy + 1, iz, seed);
		double c001 = Hash3(ix, iy, iz + 1, seed), c101 = Hash3(ix + 1, iy, iz + 1, seed), c011 = Hash3(ix, iy + 1, iz + 1, seed), c111 = Hash3(ix + 1, iy + 1, iz + 1, seed);
		double a = Mx.Lerp(Mx.Lerp(c000, c100, tx), Mx.Lerp(c010, c110, tx), ty);
		double b = Mx.Lerp(Mx.Lerp(c001, c101, tx), Mx.Lerp(c011, c111, tx), ty);
		return Mx.Lerp(a, b, tz);
	}

	/// <summary>Cloud coverage (0..1) in a direction. Noise on the unit sphere, so the image has no seam at the left and right edges.</summary>
	private static double CloudMask(Model m, double dx, double dy, double dz)
	{
		double cover = m.Spec.CloudCover;
		if (cover <= 0.0)
		{
			return 0.0;
		}
		if (cover >= 0.995)
		{
			return 1.0;
		}
		double up = Math.Max(dz, 0.02);
		// flatten the cloud layer towards the horizon: project onto a plane above the viewer
		double px = dx / (up + 0.25) * 1.3;
		double py = dy / (up + 0.25) * 1.3;
		double n = 0.0;
		double amp = 1.0;
		double norm = 0.0;
		double f = 1.0;
		for (int o = 0; o < 5; o++)
		{
			n += amp * Value3(px * f + 7.31, py * f + 3.17, 0.5 * o, m.Seed + (uint)o * 977U);
			norm += amp;
			amp *= 0.5;
			f *= 2.07;
		}
		n /= norm;
		double thr = 1.0 - cover * 1.05;
		return Mx.Smooth(thr - 0.1, thr + 0.1, n);
	}

	private static void SkyColour(Model m, double dx, double dy, double dz, out double r, out double g, out double b)
	{
		SkySpec s = m.Spec;
		double cosTheta = Math.Max(dz, 0.0);
		double cosG = Mx.Clamp(dx * m.Sun.X + dy * m.Sun.Y + dz * m.Sun.Z, -1.0, 1.0);
		double gamma = Math.Acos(cosG);
		double thetaClamped = Math.Min(Math.Acos(Mx.Clamp(dz, -1.0, 1.0)), 89.4 * Math.PI / 180.0);
		double ct = Math.Cos(thetaClamped);
		double Y = m.Yz * F(m.Cy, ct, gamma) / m.F0Y * m.Twilight;
		double x = m.xz * F(m.Cx, ct, gamma) / m.F0x;
		double y = m.yz * F(m.Cyy, ct, gamma) / m.F0y;
		if (s.SunElevationDeg < 0.0)
		{
			double k = Mx.Smooth(0.0, 8.0, -s.SunElevationDeg);
			x = Mx.Lerp(x, 0.235, k * 0.8);
			y = Mx.Lerp(y, 0.245, k * 0.8);
		}
		double cr, cg, cb;
		XyY(x, y, Math.Max(Y, 0.0), out cr, out cg, out cb);
		if (s.CloudCover > 0.0)
		{
			double elev = Math.Max(s.SunElevationDeg, 0.0) * Math.PI / 180.0;
			double oc = m.OvercastZenith * (1.0 + 2.0 * Math.Max(dz, 0.0)) / 3.0 * m.Twilight;
			double lit = Math.Pow(Math.Max(cosG, 0.0), 6.0) * 0.5 * (1.0 - s.CloudCover);
			double ocr, ocg, ocb;
			double cloudLum = Mx.Lerp(Math.Max(oc, 1.25 * Y), oc, s.CloudCover * s.CloudCover) * (1.0 + lit);
			XyY(0.305, 0.322, cloudLum, out ocr, out ocg, out ocb);
			if (s.SunElevationDeg < 6.0)
			{
				double warmK = Mx.Smooth(6.0, -2.0, s.SunElevationDeg) * Math.Pow(Math.Max(cosG, 0.0), 2.0) * 0.8;
				ocr *= 1.0 + 0.7 * warmK;
				ocb *= 1.0 - 0.4 * warmK;
			}
			double mask = CloudMask(m, dx, dy, dz);
			r = Mx.Lerp(cr, ocr, mask);
			g = Mx.Lerp(cg, ocg, mask);
			b = Mx.Lerp(cb, ocb, mask);
			return;
		}
		r = cr;
		g = cg;
		b = cb;
	}

	/// <summary>Bakes a sky. Width is clamped to 256..8192 and the image is width by width/2.</summary>
	public static SkyImage Bake(SkySpec spec, int width, Func<bool> cancelRequested = null)
	{
		if (spec == null)
		{
			throw new ArgumentNullException("spec");
		}
		SkySpec s = spec.Sanitised();
		int w = Mx.Clamp(width, 256, 8192);
		int h = w / 2;
		float[] rgb = new float[w * h * 3];
		if (s.Moon)
		{
			BakeMoon(s, w, h, rgb);
			return new SkyImage(s, w, h, rgb);
		}
		Model m = Prepare(s);
		// horizontal illuminance of the sky dome (quadrature) for the ground radiance
		double eSky = 0.0;
		int nt = 24;
		int np = 48;
		for (int i = 0; i < nt; i++)
		{
			double th = (i + 0.5) / nt * Math.PI / 2.0;
			for (int j = 0; j < np; j++)
			{
				double ph = (j + 0.5) / np * 2.0 * Math.PI;
				double sr, sg, sb;
				SkyColour(m, Math.Sin(th) * Math.Sin(ph), Math.Sin(th) * Math.Cos(ph), Math.Cos(th), out sr, out sg, out sb);
				double lum = 0.2126 * sr + 0.7152 * sg + 0.0722 * sb;
				eSky += lum * 1000.0 * Math.Cos(th) * Math.Sin(th) * (Math.PI / 2.0 / nt) * (2.0 * Math.PI / np);
			}
		}
		double eHorizontal = eSky + m.SunE * m.SunVisible * Math.Sin(Math.Max(s.SunElevationDeg, 0.0) * Math.PI / 180.0);
		double groundKcd = s.GroundAlbedo * eHorizontal / Math.PI / 1000.0;
		double sunL = m.SunE * m.SunVisible / SunSolidAngle / 1000.0;
		bool cancelled = false;
		double exposure = s.Exposure * UnitsPerKcd;
		Parallel.For(0, h, y =>
		{
			if (cancelled)
			{
				return;
			}
			if (cancelRequested != null && cancelRequested())
			{
				cancelled = true;
				return;
			}
			for (int x = 0; x < w; x++)
			{
				Vec3 d = Direction((x + 0.5) / w, (y + 0.5) / h);
				double r, g, b;
				double thetaDeg = Math.Acos(Mx.Clamp(d.Z, -1.0, 1.0)) * 180.0 / Math.PI;
				SkyColour(m, d.X, d.Y, Math.Max(d.Z, Math.Cos(89.4 * Math.PI / 180.0)), out r, out g, out b);
				if (thetaDeg > 88.5)
				{
					double t = Mx.Smooth(88.5, 91.5, thetaDeg);
					r = Mx.Lerp(r, groundKcd * 0.98, t);
					g = Mx.Lerp(g, groundKcd, t);
					b = Mx.Lerp(b, groundKcd * 1.02, t);
				}
				if (sunL > 0.0)
				{
					double cosG = d.X * m.Sun.X + d.Y * m.Sun.Y + d.Z * m.Sun.Z;
					if (cosG > Math.Cos(SunRadiusRad * 3.0) && thetaDeg < 90.5)
					{
						double cov = SunCoverage(w, h, x, y, m.Sun);
						if (cov > 0.0)
						{
							r += sunL * cov * m.SunR;
							g += sunL * cov * m.SunG;
							b += sunL * cov * m.SunB;
						}
					}
				}
				int o = (y * w + x) * 3;
				rgb[o] = (float)(r * exposure);
				rgb[o + 1] = (float)(g * exposure);
				rgb[o + 2] = (float)(b * exposure);
			}
		});
		if (cancelled)
		{
			throw new OperationCanceledException();
		}
		return new SkyImage(s, w, h, rgb);
	}

	private static double SunCoverage(int w, int h, int x, int y, Vec3 sun)
	{
		const int n = 4;
		int inside = 0;
		double cosR = Math.Cos(SunRadiusRad);
		for (int j = 0; j < n; j++)
		{
			for (int i = 0; i < n; i++)
			{
				Vec3 d = Direction((x + (i + 0.5) / n) / w, (y + (j + 0.5) / n) / h);
				if (d.Dot(sun) >= cosR)
				{
					inside++;
				}
			}
		}
		return inside / (double)(n * n);
	}

	private static void BakeMoon(SkySpec s, int w, int h, float[] rgb)
	{
		Vec3 moon = SunDirection(s);
		double exposure = s.Exposure * UnitsPerKcd;
		double cosR = Math.Cos(SunRadiusRad * 1.0);
		uint seed = unchecked((uint)s.Seed * 2654435761U + 99U);
		double groundKcd = s.GroundAlbedo * 0.25 / Math.PI / 1000.0;
		Parallel.For(0, h, y =>
		{
			for (int x = 0; x < w; x++)
			{
				Vec3 d = Direction((x + 0.5) / w, (y + 0.5) / h);
				double sky = 4e-6 * (1.0 + 1.5 * Math.Pow(1.0 - Math.Max(d.Z, 0.0), 3.0));
				double cosG = Mx.Clamp(d.Dot(moon), -1.0, 1.0);
				double halo = 3e-5 * Math.Exp(-Math.Acos(cosG) * 180.0 / Math.PI / 6.0);
				double stars = 0.0;
				if (d.Z > 0.0)
				{
					double sn = Hash3((int)Math.Floor(d.X * 140.0), (int)Math.Floor(d.Y * 140.0), (int)Math.Floor(d.Z * 140.0), seed);
					stars = sn > 0.9985 ? 2e-4 * (sn - 0.9985) / 0.0015 : 0.0;
				}
				double disc = cosG >= cosR && d.Z > -0.02 ? 3.7 : 0.0;
				double r = (sky + halo) * 0.8 + stars + disc * 0.95;
				double g = (sky + halo) * 0.95 + stars + disc * 0.97;
				double b = (sky + halo) * 1.25 + stars + disc * 1.0;
				double theta = Math.Acos(Mx.Clamp(d.Z, -1.0, 1.0)) * 180.0 / Math.PI;
				if (theta > 88.5)
				{
					double t = Mx.Smooth(88.5, 91.5, theta);
					r = Mx.Lerp(r, groundKcd * 0.85, t);
					g = Mx.Lerp(g, groundKcd * 0.95, t);
					b = Mx.Lerp(b, groundKcd * 1.2, t);
				}
				int o = (y * w + x) * 3;
				rgb[o] = (float)(r * exposure);
				rgb[o + 1] = (float)(g * exposure);
				rgb[o + 2] = (float)(b * exposure);
			}
		});
	}
}
