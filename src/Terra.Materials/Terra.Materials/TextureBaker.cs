using System;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Materials;

/// <summary>
/// Bakes the seamless colour, normal, roughness and height maps of a material. Pure computation on byte arrays,
/// independent of Rhino; the same material, style and seed always give the same pixels.
/// </summary>
public static class TextureBaker
{
	public static BakedMaterial Bake(PbrMaterial material, MaterialStyle style, Func<bool> cancelRequested = null)
	{
		if (material == null)
		{
			throw new ArgumentNullException("material");
		}
		MaterialStyle st = (style ?? new MaterialStyle()).Sanitised();
		int size = st.Size;
		PbrMaterial m = Effective(material, st);
		uint seed = unchecked((uint)st.Seed * 2654435761U) ^ Hash(material.Id);
		int n = size * size;
		float[] hgt = new float[n];
		byte[] albedo = new byte[n * 3];
		byte[] rough = new byte[n];
		byte[] hbytes = new byte[n];
		Rgb tint;
		bool hasTint = !string.IsNullOrEmpty(st.Tint) && Rgb.TryParse(st.Tint, out tint);
		Rgb tintColour = default(Rgb);
		if (hasTint)
		{
			Rgb.TryParse(st.Tint, out tintColour);
		}
		bool cancelled = false;
		Parallel.For(0, size, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(Environment.ProcessorCount, 8)) }, y =>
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
			double v = 1.0 - (y + 0.5) / size;
			for (int x = 0; x < size; x++)
			{
				double u = (x + 0.5) / size;
				PatternSample s = PatternSampler.Sample(m.Pattern, u, v, seed);
				int i = y * size + x;
				hgt[i] = (float)s.H;
				hbytes[i] = Mx.ToByte(s.H);
				Rgb c = Rgb.Mix(m.Color, m.Color2, s.Cell * m.ColorVariation);
				if (hasTint)
				{
					c = ApplyTint(c, tintColour, st.TintStrength);
				}
				c = Rgb.Mix(c, m.GapColor, s.Gap);
				double k = 1.0 + (s.Tone - 0.5) * 2.0 * m.ToneVariation;
				albedo[i * 3] = Mx.ToByte(c.R * k);
				albedo[i * 3 + 1] = Mx.ToByte(c.G * k);
				albedo[i * 3 + 2] = Mx.ToByte(c.B * k);
				double r = m.Roughness + m.RoughnessVariation * (s.Wear - 0.5) * 2.0 + s.Gap * 0.15;
				rough[i] = Mx.ToByte(Mx.Clamp(r, 0.03, 1.0));
			}
		});
		if (cancelled)
		{
			throw new OperationCanceledException();
		}
		byte[] normal = Normals(hgt, size, m.Relief);
		return new BakedMaterial(m, st, size, albedo, normal, rough, hbytes);
	}

	/// <summary>The library material with the roughness shift and relief of the style applied.</summary>
	public static PbrMaterial Effective(PbrMaterial material, MaterialStyle style)
	{
		MaterialStyle st = (style ?? new MaterialStyle()).Sanitised();
		PbrMaterial m = material.Clone();
		m.Roughness = Mx.Clamp(m.Roughness + st.RoughnessShift, 0.02, 1.0);
		m.Relief = Mx.Clamp(m.Relief * st.Relief, 0.0, 6.0);
		return m;
	}

	/// <summary>Mixes a tint into a colour while keeping its lightness, so a "blue brick" is still as light as the brick.</summary>
	public static Rgb ApplyTint(Rgb c, Rgb tint, double strength)
	{
		double lc = c.Luma;
		double lt = tint.Luma;
		double k = lt > 1e-4 ? lc / lt : 1.0;
		double kk = Mx.Clamp(k, 0.0, 6.0);
		Rgb scaled = new Rgb(tint.R * Math.Pow(kk, 1.0 / 2.2), tint.G * Math.Pow(kk, 1.0 / 2.2), tint.B * Math.Pow(kk, 1.0 / 2.2));
		return Rgb.Mix(c, scaled, strength);
	}

	/// <summary>Tangent-space normal map from a periodic height field (wraps at the edges, so it stays seamless).</summary>
	public static byte[] Normals(float[] h, int size, double relief)
	{
		byte[] outp = new byte[size * size * 3];
		double k = relief * size / 64.0;
		Parallel.For(0, size, y =>
		{
			int ym = (y + size - 1) % size;
			int yp = (y + 1) % size;
			for (int x = 0; x < size; x++)
			{
				int xm = (x + size - 1) % size;
				int xp = (x + 1) % size;
				double dx = (h[y * size + xp] - h[y * size + xm]) * 0.5 * k;
				// image rows run downwards, V runs upwards: a rise towards +V is a fall in the row index
				double dy = (h[ym * size + x] - h[yp * size + x]) * 0.5 * k;
				double nx = -dx;
				double ny = -dy;
				double nz = 1.0;
				double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
				int o = (y * size + x) * 3;
				outp[o] = Mx.ToByte(0.5 + 0.5 * nx / len);
				outp[o + 1] = Mx.ToByte(0.5 + 0.5 * ny / len);
				outp[o + 2] = Mx.ToByte(0.5 + 0.5 * nz / len);
			}
		});
		return outp;
	}

	private static uint Hash(string s)
	{
		uint h = 2166136261U;
		for (int i = 0; i < s.Length; i++)
		{
			h = unchecked((h ^ s[i]) * 16777619U);
		}
		return h;
	}
}
