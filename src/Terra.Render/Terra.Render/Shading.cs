using System;

namespace Terra.Render;

/// <summary>The material of a surface point after textures, normal map and snow have been applied.</summary>
public struct SurfacePoint
{
	public V3 P;

	/// <summary>Geometric normal, unit, on the side of the viewer for opaque surfaces.</summary>
	public V3 Ng;

	/// <summary>Shading normal, unit, on the same side as Ng.</summary>
	public V3 Ns;

	public V3 T;

	public V3 B;

	public Col Base;

	public double Metallic;

	public double Roughness;

	public double Transmission;

	public double Ior;

	public bool Thin;

	public Col Emission;

	public double Sheen;

	public Col SheenColor;

	public double SheenRoughness;

	public double DiffTrans;

	/// <summary>True when the ray arrives from outside a solid (the side the geometric normal points to).</summary>
	public bool Entering;

	public int Material;

	public double U;

	public double V;
}

/// <summary>Texture sampling and the evaluation of a material at a hit.</summary>
public static class Shading
{
	private static readonly double[] SrgbLut = BuildLut();

	private static double[] BuildLut()
	{
		double[] l = new double[256];
		for (int i = 0; i < 256; i++)
		{
			l[i] = Rm.SrgbToLinear(i / 255.0);
		}
		return l;
	}

	public static void SampleTexture(SceneTexture t, double u, double v, double[] o)
	{
		int w = t.Width, h = t.Height, c = t.Channels;
		double x = (u - Math.Floor(u)) * w - 0.5;
		double y = (1.0 - (v - Math.Floor(v))) * h - 0.5;
		int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
		double fx = x - x0, fy = y - y0;
		int xa = ((x0 % w) + w) % w, xb = (xa + 1) % w;
		int ya = ((y0 % h) + h) % h, yb = (ya + 1) % h;
		byte[] d = t.Data;
		int n = c == 4 ? 3 : c;
		for (int k = 0; k < 3; k++)
		{
			int ch = n == 1 ? 0 : k;
			double a = d[(ya * w + xa) * c + ch], b = d[(ya * w + xb) * c + ch], e = d[(yb * w + xa) * c + ch], f = d[(yb * w + xb) * c + ch];
			double val;
			if (t.Srgb)
			{
				double la = SrgbLut[(int)a], lb = SrgbLut[(int)b], le = SrgbLut[(int)e], lf = SrgbLut[(int)f];
				val = (la * (1 - fx) + lb * fx) * (1 - fy) + (le * (1 - fx) + lf * fx) * fy;
			}
			else
			{
				val = ((a * (1 - fx) + b * fx) * (1 - fy) + (e * (1 - fx) + f * fx) * fy) / 255.0;
			}
			o[k] = val;
		}
	}

	/// <summary>Cheap smooth noise in [0, 1] from a position (value noise, two octaves), deterministic.</summary>
	public static double Noise3(double x, double y, double z)
	{
		return 0.65 * Value(x, y, z) + 0.35 * Value(x * 2.7 + 11.3, y * 2.7 + 5.1, z * 2.7 + 3.7);
	}

	private static double H(int x, int y, int z)
	{
		uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647);
		h = (h ^ (h >> 13)) * 1274126177u;
		h ^= h >> 16;
		return (h & 0xFFFFFF) / 16777215.0;
	}

	private static double Value(double x, double y, double z)
	{
		int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
		double fx = x - xi, fy = y - yi, fz = z - zi;
		fx = fx * fx * (3 - 2 * fx);
		fy = fy * fy * (3 - 2 * fy);
		fz = fz * fz * (3 - 2 * fz);
		double c00 = H(xi, yi, zi) * (1 - fx) + H(xi + 1, yi, zi) * fx;
		double c10 = H(xi, yi + 1, zi) * (1 - fx) + H(xi + 1, yi + 1, zi) * fx;
		double c01 = H(xi, yi, zi + 1) * (1 - fx) + H(xi + 1, yi, zi + 1) * fx;
		double c11 = H(xi, yi + 1, zi + 1) * (1 - fx) + H(xi + 1, yi + 1, zi + 1) * fx;
		return (c00 * (1 - fy) + c10 * fy) * (1 - fz) + (c01 * (1 - fy) + c11 * fy) * fz;
	}

	public static readonly Col SnowColor = new Col(0.86, 0.88, 0.92);

	/// <summary>Builds the surface point of a hit: interpolated normal, uv, textures, normal map and snow. The shading frame faces the viewer for opaque materials.</summary>
	public static SurfacePoint Evaluate(RtScene s, RtHit hit, V3 origin, V3 dir)
	{
		int ti = hit.Tri;
		int ia = s.Idx[3 * ti], ib = s.Idx[3 * ti + 1], ic = s.Idx[3 * ti + 2];
		double u = hit.U, v = hit.V, w = 1.0 - u - v;
		SurfacePoint sp = new SurfacePoint();
		sp.P = new V3(origin.X + dir.X * hit.T, origin.Y + dir.Y * hit.T, origin.Z + dir.Z * hit.T);
		V3 ng = s.GeometricNormal(ti);
		V3 ns = new V3(w * s.N[3 * ia] + u * s.N[3 * ib] + v * s.N[3 * ic], w * s.N[3 * ia + 1] + u * s.N[3 * ib + 1] + v * s.N[3 * ic + 1], w * s.N[3 * ia + 2] + u * s.N[3 * ib + 2] + v * s.N[3 * ic + 2]).Unit();
		if (ns.LengthSquared < 0.5)
		{
			ns = ng;
		}
		if (V3.Dot(ns, ng) < 0.0)
		{
			ns = -ns;
		}
		SceneMaterial m = (SceneMaterial)s.Materials[s.Mat[ti]];
		sp.Material = s.Mat[ti];
		bool front = V3.Dot(ng, dir) < 0.0;
		sp.Entering = front;
		if (!front)
		{
			ng = -ng;
			ns = -ns;
		}
		sp.Ng = ng;
		sp.Ns = ns;
		double su = 0, sv = 0;
		bool hasUv = s.Uv != null;
		if (hasUv)
		{
			su = w * s.Uv[2 * ia] + u * s.Uv[2 * ib] + v * s.Uv[2 * ic];
			sv = w * s.Uv[2 * ia + 1] + u * s.Uv[2 * ib + 1] + v * s.Uv[2 * ic + 1];
		}
		sp.U = su;
		sp.V = sv;
		Col baseColor = m.BaseColor;
		double rough = m.Roughness;
		double metal = m.Metallic;
		double[] tmp = new double[3];
		if (hasUv && m.AlbedoTexture >= 0)
		{
			SampleTexture(s.Textures[m.AlbedoTexture], su, sv, tmp);
			baseColor = baseColor * new Col(tmp[0], tmp[1], tmp[2]);
		}
		if (hasUv && m.RoughnessTexture >= 0)
		{
			SampleTexture(s.Textures[m.RoughnessTexture], su, sv, tmp);
			rough = tmp[0];
		}
		double snow = 0.0;
		if (s.Snow != null && m.CanSnow)
		{
			double sa = s.Snow[ia], sb = s.Snow[ib], sc = s.Snow[ic];
			double sw = w * sa + u * sb + v * sc;
			if (sw > 0.001)
			{
				double noise = Noise3(sp.P.X * 1.3, sp.P.Y * 1.3, sp.P.Z * 1.3);
				snow = Rm.Smooth(0.0, 0.18, sw - 0.45 * (1.0 - sw) * noise - (1.0 - sw) * 0.2 * noise);
				if (sw >= 0.999)
				{
					snow = 1.0;
				}
			}
		}
		// tangent frame from the uv derivatives, else from the normal
		V3 t, b;
		bool haveFrame = false;
		t = V3.Zero;
		b = V3.Zero;
		if (hasUv && m.NormalTexture >= 0)
		{
			V3 pa = s.Vertex(ia), pb = s.Vertex(ib), pc = s.Vertex(ic);
			double du1 = s.Uv[2 * ib] - s.Uv[2 * ia], dv1 = s.Uv[2 * ib + 1] - s.Uv[2 * ia + 1];
			double du2 = s.Uv[2 * ic] - s.Uv[2 * ia], dv2 = s.Uv[2 * ic + 1] - s.Uv[2 * ia + 1];
			double det = du1 * dv2 - du2 * dv1;
			if (Math.Abs(det) > 1e-14)
			{
				double r = 1.0 / det;
				V3 e1 = pb - pa, e2 = pc - pa;
				V3 tt = (e1 * dv2 - e2 * dv1) * r;
				V3 bb = (e2 * du1 - e1 * du2) * r;
				tt = tt - ns * V3.Dot(ns, tt);
				if (tt.LengthSquared > 1e-18)
				{
					t = tt.Unit();
					b = V3.Cross(ns, t);
					if (V3.Dot(b, bb) < 0.0)
					{
						b = -b;
					}
					haveFrame = true;
				}
			}
			if (haveFrame)
			{
				SampleTexture(s.Textures[m.NormalTexture], su, sv, tmp);
				double k = m.NormalScale * (1.0 - snow);
				double nx = (tmp[0] * 2.0 - 1.0) * k, ny = (tmp[1] * 2.0 - 1.0) * k, nz = tmp[2] * 2.0 - 1.0;
				V3 pert = (t * nx + b * ny + ns * Math.Max(0.05, nz)).Unit();
				if (V3.Dot(pert, ng) > 0.05)
				{
					ns = pert;
				}
			}
		}
		if (!haveFrame)
		{
			ns.Basis(out t, out b);
		}
		else
		{
			b = V3.Cross(ns, t).Unit();
			t = V3.Cross(b, ns).Unit();
		}
		sp.Ns = ns;
		sp.T = t;
		sp.B = b;
		double trans = m.Transmission;
		if (snow > 0.0)
		{
			baseColor = Col.Lerp(baseColor, SnowColor, snow);
			rough = Rm.Lerp(rough, 0.75, snow);
			metal *= 1.0 - snow;
			trans *= 1.0 - snow;
		}
		sp.Base = baseColor;
		sp.Roughness = Rm.Clamp(rough, 0.0, 1.0);
		sp.Metallic = Rm.Sat(metal);
		sp.Transmission = Rm.Sat(trans);
		sp.Ior = Math.Max(1.0, m.Ior);
		sp.Thin = m.Thin;
		sp.Emission = m.Emission;
		sp.Sheen = m.Sheen * (1.0 - snow);
		sp.SheenColor = m.SheenColor;
		sp.SheenRoughness = Rm.Clamp(m.SheenRoughness, 0.07, 1.0);
		sp.DiffTrans = m.DiffuseTransmission * (1.0 - snow);
		return sp;
	}
}
