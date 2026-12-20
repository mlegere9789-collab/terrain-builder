using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Mat = Terra.Materials;

namespace Terra.Render;

/// <summary>
/// Turns the materials of the Terrain Builder library into scene materials with baked textures, once per distinct material and size, and keeps plain-colour materials by name.
/// Baking is the slow part, so baked maps are shared between scenes through a small cache.
/// </summary>
public sealed class MaterialBank
{
	private static readonly object Gate = new object();

	private static readonly List<KeyValuePair<string, Mat.BakedMaterial>> BakeCache = new List<KeyValuePair<string, Mat.BakedMaterial>>();

	private readonly RenderScene _scene;

	private readonly Dictionary<string, int> _byKey = new Dictionary<string, int>(StringComparer.Ordinal);

	/// <summary>Side in pixels of the baked texture tiles: 128 for drafts up to 1024 for the best quality.</summary>
	public int TextureSize { get; set; } = 512;

	/// <summary>Set to false to skip the textures (flat colours only): much faster, used for drafts and LOD views.</summary>
	public bool UseTextures { get; set; } = true;

	public MaterialBank(RenderScene scene)
	{
		_scene = scene;
	}

	public RenderScene Scene => _scene;

	/// <summary>Number of baked materials in the process-wide cache.</summary>
	public static int CachedBakes
	{
		get
		{
			lock (Gate)
			{
				return BakeCache.Count;
			}
		}
	}

	public static void ClearCache()
	{
		lock (Gate)
		{
			BakeCache.Clear();
		}
	}

	private static Mat.BakedMaterial Bake(Mat.PbrMaterial m, Mat.MaterialStyle st)
	{
		string key = m.Id + "|" + st.PixelKey();
		lock (Gate)
		{
			foreach (KeyValuePair<string, Mat.BakedMaterial> kv in BakeCache)
			{
				if (kv.Key == key)
				{
					return kv.Value;
				}
			}
		}
		Mat.BakedMaterial b = Mat.TextureBaker.Bake(m, st);
		lock (Gate)
		{
			BakeCache.Add(new KeyValuePair<string, Mat.BakedMaterial>(key, b));
			while (BakeCache.Count > 24)
			{
				BakeCache.RemoveAt(0);
			}
		}
		return b;
	}

	/// <summary>The scene material of a library material (for example "roof-clay-tiles"). Throws KeyNotFoundException for an unknown id.</summary>
	public int FromLibrary(string id, Mat.MaterialStyle style = null)
	{
		Mat.PbrMaterial pm = Mat.MaterialLibrary.Get(id);
		Mat.MaterialStyle st = (style ?? new Mat.MaterialStyle()).Sanitised();
		st.Size = Math.Max(16, Math.Min(2048, TextureSize));
		string key = "lib:" + pm.Id + "|" + st.PixelKey() + "|" + (UseTextures ? "t" : "f");
		if (_byKey.TryGetValue(key, out int existing))
		{
			return existing;
		}
		SceneMaterial sm = Map(pm, UseTextures ? Bake(pm, st) : null);
		sm.Name = pm.Id;
		int index = _scene.AddMaterial(sm);
		_byKey[key] = index;
		return index;
	}

	/// <summary>A plain material with a colour given as sRGB 0xRRGGBB.</summary>
	public int Plain(string name, int srgb, double roughness = 0.8, double metallic = 0.0)
	{
		string key = "plain:" + name + "|" + srgb.ToString("X6", System.Globalization.CultureInfo.InvariantCulture) + "|" + Rm.Inv(roughness) + "|" + Rm.Inv(metallic);
		if (_byKey.TryGetValue(key, out int existing))
		{
			return existing;
		}
		int i = _scene.AddMaterial(new SceneMaterial { Name = name, BaseColor = Col.FromSrgbPacked(srgb), Roughness = roughness, Metallic = metallic });
		_byKey[key] = i;
		return i;
	}

	/// <summary>Adds a material under a unique key (used by the adapters that build their own).</summary>
	public int Custom(string key, Func<SceneMaterial> make)
	{
		if (_byKey.TryGetValue(key, out int existing))
		{
			return existing;
		}
		int i = _scene.AddMaterial(make());
		_byKey[key] = i;
		return i;
	}

	/// <summary>Adds a texture to the scene once (by key).</summary>
	public int Texture(string key, Func<SceneTexture> make)
	{
		string k = "tex:" + key;
		if (_byKey.TryGetValue(k, out int existing))
		{
			return existing;
		}
		int i = _scene.AddTexture(make());
		_byKey[k] = i;
		return i;
	}

	/// <summary>Maps a library material (and its baked textures, if any) to a scene material.</summary>
	public SceneMaterial Map(Mat.PbrMaterial pm, Mat.BakedMaterial baked)
	{
		SceneMaterial sm = new SceneMaterial
		{
			Name = pm.Id,
			TerraId = pm.Id,
			Metallic = pm.Metallic,
			Roughness = pm.Roughness,
			Ior = pm.Ior,
			Transmission = Rm.Sat(pm.Transparency),
			Thin = pm.Category == Mat.MaterialCategory.Glass || pm.Category == Mat.MaterialCategory.Water || pm.Transparency > 0.0,
			NormalScale = Math.Min(pm.Relief, 3.0),
			TileMetres = Math.Max(pm.TileWidthM, 0.01),
			CanSnow = pm.Category != Mat.MaterialCategory.Glass && pm.Category != Mat.MaterialCategory.Water,
			SeasonalGround = pm.Id.StartsWith("grass-", StringComparison.Ordinal),
		};
		switch (pm.Pattern.Kind)
		{
			case Mat.PatternKind.Grass:
				sm.Sheen = 0.35;
				sm.SheenColor = new Col(0.6, 0.75, 0.5);
				break;
			case Mat.PatternKind.Weave:
				sm.Sheen = 0.5;
				sm.SheenColor = Col.White;
				break;
		}
		if (pm.Id == "snow")
		{
			sm.CanSnow = false;
		}
		Mat.Rgb c = pm.Color;
		sm.BaseColor = new Col(Rm.SrgbToLinear(c.R), Rm.SrgbToLinear(c.G), Rm.SrgbToLinear(c.B));
		if (pm.Category == Mat.MaterialCategory.Glass)
		{
			sm.Transmission = Math.Max(sm.Transmission, 0.9);
		}
		if (baked != null)
		{
			sm.BaseColor = Col.White;
			sm.AlbedoTexture = TextureOf("alb:" + baked.Fingerprint(), pm.Id + "_albedo", baked.Size, 3, baked.Albedo, true);
			sm.NormalTexture = TextureOf("nrm:" + baked.Fingerprint(), pm.Id + "_normal", baked.Size, 3, baked.Normal, false);
			sm.RoughnessTexture = TextureOf("rgh:" + baked.Fingerprint(), pm.Id + "_roughness", baked.Size, 1, baked.Roughness, false);
		}
		return sm;
	}

	private int TextureOf(string key, string name, int size, int channels, byte[] data, bool srgb)
	{
		return Texture(key, () => new SceneTexture { Name = name, Width = size, Height = size, Channels = channels, Data = data, Srgb = srgb });
	}

	/// <summary>A short stable hash of a text, for ids.</summary>
	public static string Short(string text)
	{
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < 4; i++)
			{
				sb.Append(h[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
			}
			return sb.ToString();
		}
	}
}
