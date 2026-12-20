using System;

namespace Terra.Figures;

/// <summary>Bakes a colour texture for the UV atlas of a figure mesh (skin pores, hair strands, cloth weave, leather grain).</summary>
public static class FigureTexture
{
	/// <summary>RGBA pixels of the atlas, size x size, top row first. Deterministic.</summary>
	public static byte[] Atlas(FigureMesh mesh, int size)
	{
		byte[] px = new byte[size * size * 4];
		for (int i = 0; i < size * size; i++)
		{
			px[i * 4] = 214;
			px[i * 4 + 1] = 214;
			px[i * 4 + 2] = 214;
			px[i * 4 + 3] = 255;
		}
		for (int t = 0; t < mesh.TriangleCount; t++)
		{
			int a = mesh.Triangles[t * 3], b = mesh.Triangles[t * 3 + 1], c = mesh.Triangles[t * 3 + 2];
			MaterialInfo mat = mesh.Materials[mesh.TriangleMaterial[t]];
			double ax = mesh.Uv[a * 2] * size, ay = (1 - mesh.Uv[a * 2 + 1]) * size;
			double bx = mesh.Uv[b * 2] * size, by = (1 - mesh.Uv[b * 2 + 1]) * size;
			double cx = mesh.Uv[c * 2] * size, cy = (1 - mesh.Uv[c * 2 + 1]) * size;
			double det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
			if (Math.Abs(det) < 1e-9)
			{
				continue;
			}
			int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)) - 1)), x1 = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx)) + 1));
			int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)) - 1)), y1 = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy)) + 1));
			double eps = 1.2 / Math.Sqrt(Math.Abs(det));
			for (int y = y0; y <= y1; y++)
			{
				for (int x = x0; x <= x1; x++)
				{
					double w1 = (((x + 0.5) - ax) * (cy - ay) - (cx - ax) * ((y + 0.5) - ay)) / det;
					double w2 = ((bx - ax) * ((y + 0.5) - ay) - ((x + 0.5) - ax) * (by - ay)) / det;
					double w0 = 1 - w1 - w2;
					if (w0 < -eps || w1 < -eps || w2 < -eps)
					{
						continue;
					}
					int rgb = Pattern(mat, x, y);
					int o = (y * size + x) * 4;
					px[o] = (byte)((rgb >> 16) & 255);
					px[o + 1] = (byte)((rgb >> 8) & 255);
					px[o + 2] = (byte)(rgb & 255);
				}
			}
		}
		return px;
	}

	public static byte[] AtlasPng(FigureMesh mesh, int size) => Png.Encode(size, size, Atlas(mesh, size));

	private static double Noise(int x, int y, int seed)
	{
		unchecked
		{
			uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
			h = (h ^ (h >> 13)) * 1274126177;
			h ^= h >> 16;
			return (h & 0xFFFF) / 65535.0;
		}
	}

	private static int Pattern(MaterialInfo m, int x, int y)
	{
		double f = 1.0;
		string k = m.Key;
		if (k == "Skin")
		{
			f = 0.96 + 0.08 * Noise(x, y, 1);
		}
		else if (k == "Hair" || k == "Coat" || k == "Coat2")
		{
			f = 0.85 + 0.25 * Noise(x / 1, y / 6, 2);
		}
		else if (k == "Top" || k == "Bottom" || k == "Underwear" || k == "PropFabric" || k == "PropFabric2" || k == "Hat" || k == "Backpack")
		{
			double w = (((x / 2) + (y / 2)) % 2 == 0) ? 1.04 : 0.94;
			f = w * (0.97 + 0.06 * Noise(x, y, 3));
		}
		else if (k == "Shoes" || k == "Sole" || k == "Hoof")
		{
			f = 0.90 + 0.15 * Noise(x / 2, y / 2, 4);
		}
		else if (k.StartsWith("Prop", StringComparison.Ordinal))
		{
			f = 0.93 + 0.12 * Noise(x / 3, y, 5);
		}
		int r = (int)M.Clamp(((m.Rgb >> 16) & 255) * f, 0, 255);
		int g = (int)M.Clamp(((m.Rgb >> 8) & 255) * f, 0, 255);
		int b = (int)M.Clamp((m.Rgb & 255) * f, 0, 255);
		return (r << 16) | (g << 8) | b;
	}
}
