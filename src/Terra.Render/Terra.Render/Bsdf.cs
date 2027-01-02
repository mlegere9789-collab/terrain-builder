using System;

namespace Terra.Render;

/// <summary>The outcome of sampling a surface: the new direction, the weight to multiply the path with and what kind of bounce it was.</summary>
public struct BsdfSample
{
	public V3 Wi;

	/// <summary>f x cos / pdf, per channel.</summary>
	public Col Weight;

	/// <summary>A mirror or refraction bounce: the sun is not sampled from this surface, so a ray that escapes straight afterwards must count the sun disc.</summary>
	public bool Specular;

	/// <summary>A thin sheet that the ray crosses unchanged: the type of the earlier bounce is kept.</summary>
	public bool PassThrough;

	public bool Valid;
}

/// <summary>
/// The light-scattering model: Lambert diffuse under a Fresnel coat, GGX specular (with an exact mirror when the roughness is below <see cref="SmoothRoughness"/>), metals, dielectric
/// refraction (solid or a thin sheet, smooth or rough), diffuse transmission of leaves and a cloth sheen. Sampling picks one lobe by its share of the energy.
/// </summary>
public static class Bsdf
{
	public const double SmoothRoughness = 0.03;

	private const double AlphaMin = 0.0009;

	private struct Lobes
	{
		public double CosO;
		public double EtaT;
		public double Fd;
		public Col F;
		public double Alpha;
		public bool Smooth;
		public double WD;
		public double WDT;
		public double Kd;
		public Col Tint;
		public double PDiff;
		public double PDt;
		public double PSpec;
		public double PTrans;
		public double TransShare;
	}

	public static double FresnelDielectric(double cosI, double eta)
	{
		cosI = Rm.Clamp(Math.Abs(cosI), 0.0, 1.0);
		double sin2T = (1.0 - cosI * cosI) / (eta * eta);
		if (sin2T >= 1.0)
		{
			return 1.0;
		}
		double cosT = Math.Sqrt(1.0 - sin2T);
		double rs = (cosI - eta * cosT) / (cosI + eta * cosT);
		double rp = (eta * cosI - cosT) / (eta * cosI + cosT);
		return 0.5 * (rs * rs + rp * rp);
	}

	private static Lobes Prepare(ref SurfacePoint sp, double cosO)
	{
		Lobes l = new Lobes();
		l.CosO = Math.Max(cosO, 1e-4);
		bool trans = sp.Transmission > 1e-4;
		l.EtaT = (trans && !sp.Thin && !sp.Entering) ? 1.0 / sp.Ior : sp.Ior;
		l.Fd = FresnelDielectric(l.CosO, l.EtaT);
		double fdUse = (trans && sp.Thin) ? 2.0 * l.Fd / (1.0 + l.Fd) : l.Fd;
		double k = Math.Pow(1.0 - l.CosO, 5.0);
		Col metalF = new Col(sp.Base.R + (1.0 - sp.Base.R) * k, sp.Base.G + (1.0 - sp.Base.G) * k, sp.Base.B + (1.0 - sp.Base.B) * k);
		l.F = Col.Lerp(new Col(fdUse), metalF, sp.Metallic);
		double a = sp.Roughness * sp.Roughness;
		l.Smooth = sp.Roughness < SmoothRoughness;
		l.Alpha = Math.Max(a, AlphaMin);
		l.WD = (1.0 - sp.Metallic) * (1.0 - sp.Transmission);
		l.WDT = l.WD * Rm.Sat(sp.DiffTrans);
		l.WD -= l.WDT;
		l.Kd = 1.0 - fdUse;
		l.Tint = sp.Base;
		double lumBase = Math.Max(1e-4, sp.Base.Luma);
		double aD = l.WD * lumBase * l.Kd;
		double aDT = l.WDT * lumBase * l.Kd;
		double aS = Math.Max(1e-4, l.F.Luma);
		double aT = (1.0 - sp.Metallic) * sp.Transmission * (1.0 - fdUse) * Math.Max(1e-4, l.Tint.Luma);
		double sum = aD + aDT + aS + aT;
		l.PDiff = aD / sum;
		l.PDt = aDT / sum;
		l.PSpec = aS / sum;
		l.PTrans = aT / sum;
		l.TransShare = (1.0 - sp.Metallic) * sp.Transmission * (1.0 - fdUse);
		return l;
	}

	private static double D(double alpha, double nh)
	{
		double a2 = alpha * alpha;
		double d = nh * nh * (a2 - 1.0) + 1.0;
		return a2 / (Rm.Pi * d * d);
	}

	private static double Lambda(double alpha, double cos)
	{
		double c2 = Math.Max(cos * cos, 1e-12);
		double tan2 = (1.0 - c2) / c2;
		return 0.5 * (-1.0 + Math.Sqrt(1.0 + alpha * alpha * tan2));
	}

	private static double G1(double alpha, double cos)
	{
		return 1.0 / (1.0 + Lambda(alpha, cos));
	}

	private static double G2(double alpha, double co, double ci)
	{
		return 1.0 / (1.0 + Lambda(alpha, co) + Lambda(alpha, ci));
	}

	private static double SheenD(double r, double sin2Th)
	{
		double inv = 1.0 / r;
		return (2.0 + inv) * Math.Pow(Math.Max(sin2Th, 0.0), inv * 0.5) / Rm.TwoPi;
	}

	private static V3 ToLocal(ref SurfacePoint sp, V3 w)
	{
		return new V3(V3.Dot(w, sp.T), V3.Dot(w, sp.B), V3.Dot(w, sp.Ns));
	}

	private static V3 ToWorld(ref SurfacePoint sp, V3 l)
	{
		return sp.T * l.X + sp.B * l.Y + sp.Ns * l.Z;
	}

	/// <summary>The scattering function value for the non-delta lobes (diffuse, rough specular, sheen, diffuse transmission) and the density with which <see cref="Sample"/> would pick wi.</summary>
	public static Col Eval(SurfacePoint sp, V3 wo, V3 wi, out double pdf)
	{
		pdf = 0.0;
		V3 lo = ToLocal(ref sp, wo), li = ToLocal(ref sp, wi);
		if (lo.Z <= 0.0)
		{
			return Col.Black;
		}
		Lobes l = Prepare(ref sp, lo.Z);
		Col f = Col.Black;
		if (li.Z > 0.0)
		{
			if (l.WD > 0.0)
			{
				f = f + sp.Base * (l.WD * l.Kd * Rm.InvPi);
				pdf += l.PDiff * li.Z * Rm.InvPi;
			}
			if (sp.Sheen > 0.0)
			{
				V3 h = (lo + li).Unit();
				double sin2 = 1.0 - h.Z * h.Z;
				double vis = 1.0 / (4.0 * (li.Z + lo.Z - li.Z * lo.Z));
				f = f + sp.SheenColor * (sp.Sheen * SheenD(sp.SheenRoughness, sin2) * vis);
			}
			if (!l.Smooth)
			{
				V3 h = (lo + li).Unit();
				double oh = V3.Dot(lo, h);
				if (h.Z > 0.0 && oh > 0.0)
				{
					double dd = D(l.Alpha, h.Z);
					double g = G2(l.Alpha, lo.Z, li.Z);
					Col ff = FresnelAt(ref sp, oh, l);
					f = f + ff * (dd * g / (4.0 * lo.Z * li.Z));
					pdf += l.PSpec * G1(l.Alpha, lo.Z) * dd / (4.0 * lo.Z);
				}
			}
		}
		else if (li.Z < 0.0 && l.WDT > 0.0)
		{
			f = f + sp.Base * (l.WDT * l.Kd * Rm.InvPi);
			pdf += l.PDt * (-li.Z) * Rm.InvPi;
		}
		return f;
	}

	private static Col FresnelAt(ref SurfacePoint sp, double cosH, Lobes l)
	{
		bool trans = sp.Transmission > 1e-4;
		double fd = FresnelDielectric(cosH, l.EtaT);
		if (trans && sp.Thin)
		{
			fd = 2.0 * fd / (1.0 + fd);
		}
		double k = Math.Pow(1.0 - Rm.Sat(cosH), 5.0);
		Col metalF = new Col(sp.Base.R + (1.0 - sp.Base.R) * k, sp.Base.G + (1.0 - sp.Base.G) * k, sp.Base.B + (1.0 - sp.Base.B) * k);
		return Col.Lerp(new Col(fd), metalF, sp.Metallic);
	}

	private static V3 CosineHemisphere(double u1, double u2)
	{
		double r = Math.Sqrt(u1);
		double phi = Rm.TwoPi * u2;
		return new V3(r * Math.Cos(phi), r * Math.Sin(phi), Math.Sqrt(Math.Max(0.0, 1.0 - u1)));
	}

	private static V3 SampleVndf(V3 ve, double alpha, double u1, double u2)
	{
		V3 vh = new V3(alpha * ve.X, alpha * ve.Y, ve.Z).Unit();
		double lensq = vh.X * vh.X + vh.Y * vh.Y;
		V3 t1 = lensq > 1e-14 ? new V3(-vh.Y, vh.X, 0.0) / Math.Sqrt(lensq) : new V3(1, 0, 0);
		V3 t2 = V3.Cross(vh, t1);
		double r = Math.Sqrt(u1);
		double phi = Rm.TwoPi * u2;
		double a = r * Math.Cos(phi);
		double b = r * Math.Sin(phi);
		double s = 0.5 * (1.0 + vh.Z);
		b = (1.0 - s) * Math.Sqrt(Math.Max(0.0, 1.0 - a * a)) + s * b;
		V3 nh = t1 * a + t2 * b + vh * Math.Sqrt(Math.Max(0.0, 1.0 - a * a - b * b));
		return new V3(alpha * nh.X, alpha * nh.Y, Math.Max(0.0, nh.Z)).Unit();
	}

	private static V3 Reflect(V3 w, V3 n)
	{
		return n * (2.0 * V3.Dot(w, n)) - w;
	}

	private static bool Refract(V3 wi, V3 n, double eta, out V3 wt)
	{
		double cosI = V3.Dot(n, wi);
		double sin2I = Math.Max(0.0, 1.0 - cosI * cosI);
		double sin2T = sin2I / (eta * eta);
		wt = V3.Zero;
		if (sin2T >= 1.0)
		{
			return false;
		}
		double cosT = Math.Sqrt(1.0 - sin2T);
		wt = (-wi) / eta + n * (cosI / eta - cosT);
		return true;
	}

	/// <summary>Samples a scattered direction. wo points away from the surface towards the viewer.</summary>
	public static BsdfSample Sample(SurfacePoint sp, V3 wo, ref Rng rng)
	{
		BsdfSample s = new BsdfSample();
		V3 lo = ToLocal(ref sp, wo);
		if (lo.Z <= 1e-6)
		{
			return s;
		}
		Lobes l = Prepare(ref sp, lo.Z);
		double u0 = rng.NextDouble(), u1 = rng.NextDouble(), u2 = rng.NextDouble();
		double c = u0;
		if (c < l.PDiff)
		{
			V3 li = CosineHemisphere(u1, u2);
			return Finish(ref sp, wo, ToWorld(ref sp, li), false, false);
		}
		c -= l.PDiff;
		if (c < l.PDt)
		{
			V3 li = CosineHemisphere(u1, u2);
			return Finish(ref sp, wo, ToWorld(ref sp, new V3(li.X, li.Y, -li.Z)), false, false);
		}
		c -= l.PDt;
		if (c < l.PSpec)
		{
			if (l.Smooth)
			{
				s.Wi = ToWorld(ref sp, new V3(-lo.X, -lo.Y, lo.Z));
				s.Weight = l.F / Math.Max(l.PSpec, 1e-12);
				s.Specular = true;
				s.Valid = true;
				return s;
			}
			V3 h = SampleVndf(lo, l.Alpha, u1, u2);
			V3 li = Reflect(lo, h);
			if (li.Z <= 0.0)
			{
				return s;
			}
			return Finish(ref sp, wo, ToWorld(ref sp, li), false, false);
		}
		// refraction (transmission lobe)
		if (l.PTrans <= 0.0)
		{
			return s;
		}
		if (sp.Thin)
		{
			s.Wi = -wo;
			s.Weight = l.Tint * (l.TransShare / Math.Max(l.PTrans, 1e-12));
			s.PassThrough = true;
			s.Specular = true;
			s.Valid = true;
			return s;
		}
		if (l.Smooth)
		{
			if (!Refract(lo, new V3(0, 0, 1), l.EtaT, out V3 wt))
			{
				return s;
			}
			s.Wi = ToWorld(ref sp, wt);
			s.Weight = l.Tint * (l.TransShare / Math.Max(l.PTrans, 1e-12) / (l.EtaT * l.EtaT));
			s.Specular = true;
			s.Valid = true;
			return s;
		}
		V3 hh = SampleVndf(lo, l.Alpha, u1, u2);
		if (!Refract(lo, hh, l.EtaT, out V3 wtr) || wtr.Z >= 0.0)
		{
			return s;
		}
		double oh = V3.Dot(lo, hh);
		double fh = FresnelDielectric(oh, l.EtaT);
		double g = G2(l.Alpha, lo.Z, -wtr.Z) / G1(l.Alpha, lo.Z);
		s.Wi = ToWorld(ref sp, wtr);
		s.Weight = l.Tint * ((1.0 - sp.Metallic) * sp.Transmission * (1.0 - fh) * g / Math.Max(l.PTrans, 1e-12) / (l.EtaT * l.EtaT));
		s.Specular = true;
		s.Valid = true;
		return s;
	}

	private static BsdfSample Finish(ref SurfacePoint sp, V3 wo, V3 wi, bool specular, bool pass)
	{
		BsdfSample s = new BsdfSample();
		Col f = Eval(sp, wo, wi, out double pdf);
		if (!(pdf > 1e-12) || !f.IsFinite)
		{
			return s;
		}
		double cos = Math.Abs(V3.Dot(wi, sp.Ns));
		s.Wi = wi;
		s.Weight = f * (cos / pdf);
		s.Specular = specular;
		s.PassThrough = pass;
		s.Valid = true;
		return s;
	}

	/// <summary>
	/// Share of light one glass face lets through at this angle, for shadow rays (1 for clear, tinted by the base colour). A thin sheet counts both of its reflections at once;
	/// a smooth solid body is crossed in a straight line (no bending, no absorption inside), one face at a time. Zero for opaque materials and for rough solid glass.
	/// </summary>
	public static Col ShadowTransmittance(SurfacePoint sp, V3 dir)
	{
		if (sp.Transmission <= 1e-4 || (!sp.Thin && sp.Roughness >= SmoothRoughness))
		{
			return Col.Black;
		}
		double cos = Math.Abs(V3.Dot(dir, sp.Ng));
		double fd = FresnelDielectric(cos, sp.Ior);
		// the same Fresnel at the way in and the way out: on a flat slab the angle inside gives the same reflection as the angle outside
		double lost = sp.Thin ? 2.0 * fd / (1.0 + fd) : fd;
		return sp.Base * ((1.0 - sp.Metallic) * sp.Transmission * (1.0 - lost));
	}
}
