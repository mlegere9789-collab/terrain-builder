using System;
using System.Collections.Generic;
using System.Globalization;
using Fl = Terra.Flora;
using Terra.Materials;

namespace Terra.Render;

/// <summary>A snow variant of a material (white, rough) used where the snow cover of a triangle is above one half.</summary>
public sealed class ExportMaterial
{
	public SceneMaterial Material { get; set; }

	public string Name { get; set; }

	public bool IsSnow { get; set; }

	/// <summary>File name (inside the textures folder) of the colour image, or null.</summary>
	public string AlbedoFile { get; set; }

	public string NormalFile { get; set; }

	/// <summary>glTF metallic-roughness image: green roughness, blue metallic.</summary>
	public string RoughnessFile { get; set; }

	/// <summary>Colour image whose alpha is the leaf cut-out (also used as the colour map of cut-outs).</summary>
	public string CutoutFile { get; set; }
}

/// <summary>The material list and image files of a scene as the exporters need them: snow variants, composed images, unique file names. Built once, used by both writers.</summary>
public sealed class ExportAssets
{
	public const double SnowThreshold = 0.5;

	public List<ExportMaterial> Materials { get; } = new List<ExportMaterial>();

	/// <summary>File name to PNG bytes, in a stable order.</summary>
	public SortedDictionary<string, byte[]> Images { get; } = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);

	private readonly Dictionary<int, int> _plain = new Dictionary<int, int>();

	private readonly Dictionary<int, int> _snow = new Dictionary<int, int>();

	/// <summary>Index into <see cref="Materials"/> of the ordinary version of a scene material.</summary>
	public int Plain(int sceneMaterial)
	{
		return _plain[sceneMaterial];
	}

	/// <summary>Index of the snow version; creates it on first use.</summary>
	public int Snow(int sceneMaterial)
	{
		if (_snow.TryGetValue(sceneMaterial, out int i))
		{
			return i;
		}
		SceneMaterial b = (sceneMaterial >= 0 && sceneMaterial < _plain.Count) ? Materials[_plain[sceneMaterial]].Material : new SceneMaterial();
		SceneMaterial s = new SceneMaterial { Name = b.Name + "+snow", BaseColor = Shading.SnowColor, Roughness = 0.75, CanSnow = false, Sheen = 0.0 };
		ExportMaterial em = new ExportMaterial { Material = s, Name = s.Name, IsSnow = true };
		Materials.Add(em);
		_snow[sceneMaterial] = Materials.Count - 1;
		return Materials.Count - 1;
	}

	private static string Safe(string name, int index)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		foreach (char c in name ?? "")
		{
			sb.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : '-');
		}
		string s = sb.ToString().Trim('-');
		if (s.Length == 0)
		{
			s = "material";
		}
		return s + "-" + index.ToString(CultureInfo.InvariantCulture);
	}

	public static ExportAssets Build(RenderScene scene, string folder = "textures")
	{
		ExportAssets a = new ExportAssets();
		string dir = string.IsNullOrEmpty(folder) ? "textures" : folder.TrimEnd('/');
		for (int i = 0; i < scene.Materials.Count; i++)
		{
			SceneMaterial m = scene.Materials[i];
			ExportMaterial em = new ExportMaterial { Material = m, Name = string.IsNullOrEmpty(m.Name) ? "material" + i.ToString(CultureInfo.InvariantCulture) : m.Name };
			string stem = Safe(em.Name, i);
			if (m.AlbedoTexture >= 0 && m.AlbedoTexture < scene.Textures.Count)
			{
				SceneTexture t = scene.Textures[m.AlbedoTexture];
				string f = dir + "/" + stem + "_albedo.png";
				a.Images[f] = Png.Encode(t.Data, t.Width, t.Height, t.Channels, null);
				em.AlbedoFile = f;
			}
			if (m.NormalTexture >= 0 && m.NormalTexture < scene.Textures.Count)
			{
				SceneTexture t = scene.Textures[m.NormalTexture];
				string f = dir + "/" + stem + "_normal.png";
				a.Images[f] = Png.Encode(t.Data, t.Width, t.Height, t.Channels, null);
				em.NormalFile = f;
			}
			if (m.RoughnessTexture >= 0 && m.RoughnessTexture < scene.Textures.Count)
			{
				SceneTexture t = scene.Textures[m.RoughnessTexture];
				byte[] rgb = new byte[t.Width * t.Height * 3];
				byte metal = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(m.Metallic * 255.0)));
				for (int p = 0; p < t.Width * t.Height; p++)
				{
					rgb[3 * p] = 255;
					rgb[3 * p + 1] = t.Data[p * t.Channels];
					rgb[3 * p + 2] = metal;
				}
				string f = dir + "/" + stem + "_metallicroughness.png";
				a.Images[f] = Png.Encode(rgb, t.Width, t.Height, 3, null);
				em.RoughnessFile = f;
			}
			if (m.Cutout != CutoutKind.None)
			{
				Fl.LeafKind lk = m.Cutout == CutoutKind.Needle ? Fl.LeafKind.Needle : (m.Cutout == CutoutKind.Frond ? Fl.LeafKind.Frond : Fl.LeafKind.Broad);
				string f = dir + "/leaf-" + m.Cutout.ToString().ToLowerInvariant() + ".png";
				if (!a.Images.ContainsKey(f))
				{
					a.Images[f] = Fl.LeafTexture.Png(lk, 128);
				}
				em.CutoutFile = f;
			}
			a.Materials.Add(em);
			a._plain[i] = a.Materials.Count - 1;
		}
		return a;
	}
}
