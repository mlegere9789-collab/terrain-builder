using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Materials;

/// <summary>Lit previews of baked materials for the dialog and the manual: a few tiles shaded with the normal and roughness maps.</summary>
public static class SwatchRenderer
{
	/// <summary>Renders size by size RGB pixels showing 2 by 2 tiles of the material under a fixed light.</summary>
	public static byte[] RenderRgb(BakedMaterial b, int size)
	{
		size = Mx.Clamp(size, 16, 1024);
		byte[] o = new byte[size * size * 3];
		Vec3 light = new Vec3(-0.45, 0.55, 0.70).Unit();
		Vec3 view = new Vec3(0, 0, 1);
		Vec3 half = (light + view).Unit();
		double metal = b.Material.Metallic;
		double transp = b.Material.Transparency;
		int n = b.Size;
		for (int y = 0; y < size; y++)
		{
			int sy = (int)((long)y * 2 * n / size) % n;
			for (int x = 0; x < size; x++)
			{
				int sx = (int)((long)x * 2 * n / size) % n;
				int i = sy * n + sx;
				double ar = Mx.SrgbToLinear(b.Albedo[i * 3] / 255.0);
				double ag = Mx.SrgbToLinear(b.Albedo[i * 3 + 1] / 255.0);
				double ab = Mx.SrgbToLinear(b.Albedo[i * 3 + 2] / 255.0);
				Vec3 nn = new Vec3(b.Normal[i * 3] / 127.5 - 1.0, b.Normal[i * 3 + 1] / 127.5 - 1.0, b.Normal[i * 3 + 2] / 127.5 - 1.0).Unit();
				double rough = Math.Max(0.04, b.Roughness[i] / 255.0);
				double diff = Math.Max(0.0, nn.Dot(light));
				double shin = 2.0 / (rough * rough) - 2.0;
				double spec = Math.Pow(Math.Max(0.0, nn.Dot(half)), Math.Min(shin, 2000.0)) * (1.0 - rough) * 0.6;
				double kd = 1.0 - metal;
				double r = ar * kd * (0.28 + 0.9 * diff) + spec * (metal > 0.5 ? ar : 1.0);
				double g = ag * kd * (0.28 + 0.9 * diff) + spec * (metal > 0.5 ? ag : 1.0);
				double bl = ab * kd * (0.28 + 0.9 * diff) + spec * (metal > 0.5 ? ab : 1.0);
				if (metal > 0.5)
				{
					r += ar * 0.22 * (0.4 + 0.6 * nn.Z);
					g += ag * 0.22 * (0.4 + 0.6 * nn.Z);
					bl += ab * 0.22 * (0.4 + 0.6 * nn.Z);
				}
				if (transp > 0.01)
				{
					// show transparency over a light/dark checker so glass and water read as see-through
					double chk = ((x / 12 + y / 12) & 1) == 0 ? 0.80 : 0.45;
					r = r * (1.0 - transp) + chk * transp;
					g = g * (1.0 - transp) + chk * transp;
					bl = bl * (1.0 - transp) + chk * transp;
				}
				int p = (y * size + x) * 3;
				o[p] = Mx.ToByte(Mx.LinearToSrgb(r));
				o[p + 1] = Mx.ToByte(Mx.LinearToSrgb(g));
				o[p + 2] = Mx.ToByte(Mx.LinearToSrgb(bl));
			}
		}
		return o;
	}

	public static byte[] RenderPng(BakedMaterial b, int size)
	{
		return Png.Encode(RenderRgb(b, size), Mx.Clamp(size, 16, 1024), Mx.Clamp(size, 16, 1024), 3);
	}
}

/// <summary>The logic behind the material list of the dialog: category filter, search words, the surface kind that is suggested first. Pure, so it can be tested.</summary>
public static class MaterialPicker
{
	public static readonly IReadOnlyList<MaterialCategory> Categories = Enum.GetValues(typeof(MaterialCategory)).Cast<MaterialCategory>().ToList();

	public static string CategoryName(MaterialCategory c, bool french)
	{
		switch (c)
		{
		case MaterialCategory.Ground:
			return french ? "Sol et nature" : "Ground and nature";
		case MaterialCategory.Water:
			return french ? "Eau" : "Water";
		case MaterialCategory.Masonry:
			return french ? "Maçonnerie et enduits" : "Masonry and plaster";
		case MaterialCategory.Roof:
			return french ? "Toitures" : "Roofs";
		case MaterialCategory.Wood:
			return french ? "Bois" : "Wood";
		case MaterialCategory.Metal:
			return french ? "Métaux" : "Metals";
		case MaterialCategory.Glass:
			return french ? "Verres" : "Glass";
		case MaterialCategory.Paving:
			return french ? "Voirie et pavages" : "Roads and paving";
		default:
			return french ? "Finitions et divers" : "Finishes and other";
		}
	}

	/// <summary>The materials to show: filtered by category (null = all) and search words (empty = all); search results are ordered by relevance, the rest by category then name.</summary>
	public static IReadOnlyList<PbrMaterial> Visible(MaterialCategory? category, string search, bool french, SurfaceUse? preferred = null)
	{
		IEnumerable<PbrMaterial> pool = MaterialLibrary.All;
		if (category.HasValue)
		{
			pool = pool.Where(m => m.Category == category.Value);
		}
		string q = (search ?? "").Trim();
		if (q.Length > 0)
		{
			Dictionary<string, double> score = MaterialLibrary.All.ToDictionary(m => m.Id, m => MaterialSearch.Score(m, q));
			return pool.Where(m => score[m.Id] > 0).OrderByDescending(m => score[m.Id]).ThenBy(m => m.Name(french), StringComparer.CurrentCulture).ToList();
		}
		if (preferred.HasValue)
		{
			SurfaceUse u = preferred.Value;
			return pool.OrderByDescending(m => (m.Uses & u) != 0 ? 1 : 0).ThenBy(m => (int)m.Category).ThenBy(m => m.Name(french), StringComparer.CurrentCulture).ToList();
		}
		return pool.OrderBy(m => (int)m.Category).ThenBy(m => m.Name(french), StringComparer.CurrentCulture).ToList();
	}
}
