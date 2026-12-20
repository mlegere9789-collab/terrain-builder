using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Sun;

/// <summary>The colour scale of sun-hour maps and shadow shading, and the "nice" class limits of their legend.</summary>
public static class SunColors
{
	// deep blue (no sun) - blue - green - yellow - pale yellow (most sun). The luminance rises monotonically, so the map still reads in grayscale and for the common colour-vision deficiencies.
	private static readonly double[] Stops = { 0.0, 0.25, 0.5, 0.75, 1.0 };
	private static readonly int[][] Rgb =
	{
		new[] { 25, 30, 90 },
		new[] { 45, 110, 170 },
		new[] { 110, 190, 120 },
		new[] { 245, 215, 80 },
		new[] { 255, 245, 190 },
	};

	/// <summary>Colour for a value between 0 and 1.</summary>
	public static void Ramp(double t, out byte r, out byte g, out byte b)
	{
		double x = Math.Max(0.0, Math.Min(1.0, double.IsNaN(t) ? 0.0 : t));
		int i = 1;
		while (i < Stops.Length - 1 && Stops[i] < x) i++;
		double u = (x - Stops[i - 1]) / (Stops[i] - Stops[i - 1]);
		r = (byte)Math.Round(Rgb[i - 1][0] + (Rgb[i][0] - Rgb[i - 1][0]) * u);
		g = (byte)Math.Round(Rgb[i - 1][1] + (Rgb[i][1] - Rgb[i - 1][1]) * u);
		b = (byte)Math.Round(Rgb[i - 1][2] + (Rgb[i][2] - Rgb[i - 1][2]) * u);
	}

	/// <summary>Relative luminance (0..1) of the ramp colour at t, as in sRGB.</summary>
	public static double Luminance(double t)
	{
		Ramp(t, out byte r, out byte g, out byte b);
		return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
	}

	private static double Lin(byte c)
	{
		double v = c / 255.0;
		return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
	}

	/// <summary>The top of the colour scale: the next "nice" value (1, 2, 2.5, 5, 10 times a power of ten) at or above the largest result, at least 1.</summary>
	public static double NiceMax(double max)
	{
		if (!(max > 1.0))
		{
			return 1.0;
		}
		double p = Math.Pow(10.0, Math.Floor(Math.Log10(max)));
		foreach (double m in new[] { 1.0, 2.0, 2.5, 5.0, 10.0 })
		{
			if (m * p >= max - 1e-9)
			{
				return m * p;
			}
		}
		return 10.0 * p;
	}

	/// <summary>Legend class limits from 0 to the nice maximum in the given number of equal classes.</summary>
	public static double[] Classes(double max, int count)
	{
		double top = NiceMax(max);
		var r = new double[count + 1];
		for (int i = 0; i <= count; i++)
		{
			r[i] = top * i / count;
		}
		return r;
	}

	/// <summary>"0 to 2 h" style label for a legend class, invariant culture.</summary>
	public static string ClassLabel(double from, double to, string unit)
	{
		return Num(from) + " - " + Num(to) + " " + unit;
	}

	private static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>Shading of faces by the direct sun: lit fraction and cosine, turned into grey-blue shaded colours.</summary>
public static class FaceShading
{
	/// <summary>Lit fraction (0..1) of each triangle of a mesh for one sun direction, by testing 1, 3 or 4 points per triangle. A face turned away from the Sun is 0.</summary>
	public static float[] LitFractions(ShadowScene scene, TriMesh mesh, Vec3 sunDirection, int samplesPerTriangle = 3)
	{
		var lit = new float[mesh.TriangleCount];
		Vec3 s = sunDirection.Unit();
		var bary = samplesPerTriangle >= 4
			? new[] { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 }, new[] { 0.7, 0.15, 0.15 }, new[] { 0.15, 0.7, 0.15 }, new[] { 0.15, 0.15, 0.7 } }
			: samplesPerTriangle >= 3
				? new[] { new[] { 0.7, 0.15, 0.15 }, new[] { 0.15, 0.7, 0.15 }, new[] { 0.15, 0.15, 0.7 } }
				: new[] { new[] { 1 / 3.0, 1 / 3.0, 1 / 3.0 } };
		System.Threading.Tasks.Parallel.For(0, mesh.TriangleCount, t =>
		{
			mesh.Corners(t, out Vec3 a, out Vec3 b, out Vec3 c);
			Vec3 n = Vec3.Cross(b - a, c - a).Unit();
			if (Vec3.Dot(n, s) <= 0.0 || s.Z <= 0.0)
			{
				lit[t] = 0f;
				return;
			}
			int hit = 0;
			foreach (double[] w in bary)
			{
				Vec3 p = a * w[0] + b * w[1] + c * w[2];
				if (scene.IsLit(p, n, s))
				{
					hit++;
				}
			}
			lit[t] = (float)hit / bary.Length;
		});
		return lit;
	}

	/// <summary>Colour of a face: the surface's base colour multiplied by ambient light plus direct light (cosine times lit fraction), so shadow shows as a darker, bluer tone.</summary>
	public static void Shade(byte baseR, byte baseG, byte baseB, double cosIncidence, double lit, double ambient, out byte r, out byte g, out byte b)
	{
		double direct = Math.Max(0.0, cosIncidence) * Math.Max(0.0, Math.Min(1.0, lit));
		double k = Math.Max(0.0, Math.Min(1.0, ambient + (1.0 - ambient) * direct));
		// ambient light is skylight: bluer than the sun
		double blue = 1.0 + 0.12 * (1.0 - direct);
		r = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(baseR * k * (1.0 - 0.06 * (1.0 - direct)))));
		g = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(baseG * k)));
		b = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(baseB * k * blue)));
	}

	/// <summary>An unwelded copy of a mesh (every triangle with its own three vertices) with one colour per vertex from the shading, ready to become a coloured Rhino mesh. Each triangle can be lifted along its normal by <paramref name="normalOffset"/> so that the copy lies visibly over the original instead of fighting with it.</summary>
	public static void Unweld(TriMesh mesh, float[] lit, Vec3 sunDirection, double ambient, byte baseR, byte baseG, byte baseB, out double[] vertices, out int[] triangles, out byte[] rgb, double normalOffset = 0.0)
	{
		int n = mesh.TriangleCount;
		vertices = new double[9 * n];
		triangles = new int[3 * n];
		rgb = new byte[9 * n];
		Vec3 s = sunDirection.Unit();
		for (int t = 0; t < n; t++)
		{
			mesh.Corners(t, out Vec3 a, out Vec3 b, out Vec3 c);
			Vec3 nrm = Vec3.Cross(b - a, c - a).Unit();
			Vec3 lift = nrm * normalOffset;
			Vec3[] v = { a + lift, b + lift, c + lift };
			double cos = Vec3.Dot(nrm, s);
			Shade(baseR, baseG, baseB, cos, lit[t], ambient, out byte r, out byte g, out byte bl);
			for (int k = 0; k < 3; k++)
			{
				vertices[9 * t + 3 * k] = v[k].X;
				vertices[9 * t + 3 * k + 1] = v[k].Y;
				vertices[9 * t + 3 * k + 2] = v[k].Z;
				triangles[3 * t + k] = 3 * t + k;
				rgb[9 * t + 3 * k] = r;
				rgb[9 * t + 3 * k + 1] = g;
				rgb[9 * t + 3 * k + 2] = bl;
			}
		}
	}
}
