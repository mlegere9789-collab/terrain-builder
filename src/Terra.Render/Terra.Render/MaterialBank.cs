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
	/// <summary>A bounded cache of baked materials. The process-wide one is shared by every bank; a bank can be given its own (the tests do), so that counts and identities cannot be disturbed by other work in the same process.</summary>
	public sealed class BakeStore
	{
		private readonly object _gate = new object();

		private readonly List<KeyValuePair<string, Mat.BakedMaterial>> _items = new List<KeyValuePair<string, Mat.BakedMaterial>>();

		private readonly int _capacity;

		public BakeStore(int capacity = 24)
		{
			_capacity = Math.Max(1, capacity);
		}

		/// <summary>The cache every bank uses unless it is given another one.</summary>
		public static BakeStore Shared { get; } = new BakeStore();

		public int Count
		{
			get
			{
				lock (_gate)
				{
					return _items.Count;
				}
			}
		}

		public void Clear()
		{
			lock (_gate)
			{
				_items.Clear();
			}
		}

		internal Mat.BakedMaterial GetOrBake(Mat.PbrMaterial m, Mat.MaterialStyle st)
		{
			string key = m.Id + "|" + st.PixelKey();
			lock (_gate)
			{
				foreach (KeyValuePair<string, Mat.BakedMaterial> kv in _items)
				{
					if (kv.Key == key)
					{
						return kv.Value;
					}
				}
			}
			Mat.BakedMaterial b = Mat.TextureBaker.Bake(m, st);
			lock (_gate)
			{
				_items.Add(new KeyValuePair<string, Mat.BakedMaterial>(key, b));
				while (_items.Count > _capacity)
				{
					_items.RemoveAt(0);
				}
			}
			return b;
		}
	}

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

	/// <summary>The cache this bank bakes through (the process-wide one unless set).</summary>
	public BakeStore Store { get; set; } = BakeStore.Shared;

	/// <summary>Number of baked materials in the process-wide cache.</summary>
	public static int CachedBakes => BakeStore.Shared.Count;

	public static void ClearCache()
	{
		BakeStore.Shared.Clear();
	}

	/// <summary>The scene material of a library material (for example "roof-clay-tiles"). Throws KeyNotFoundException for an unknown id.</summary>
	public int FromLibrary(string id, Mat.MaterialStyle style = null)
	{
		Mat.PbrMaterial pm = Mat.MaterialLibrary.Get(id);
		Mat.MaterialStyle st = (style ?? new Mat.MaterialStyle()).Sanitised();
		int want = Math.Max(16, Math.Min(2048, TextureSize));
		st.Size = Math.Max(256, want);
		string key = "lib:" + pm.Id + "|" + st.PixelKey() + "|" + (UseTextures ? "t" + want.ToString(System.Globalization.CultureInfo.InvariantCulture) : "f");
		if (_byKey.TryGetValue(key, out int existing))
		{
			return existing;
		}
		SceneMaterial sm = Map(pm, UseTextures ? Store.GetOrBake(pm, st) : null, want);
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
	public SceneMaterial Map(Mat.PbrMaterial pm, Mat.BakedMaterial baked, int size = 0)
	{
		SceneMaterial sm = new SceneMaterial
		{
			Name = pm.Id,
			TerraId = pm.Id,
			Metallic = pm.Metallic,
			Roughness = pm.Roughness,
			Ior = Mat.MaterialIor.Effective(pm.Ior),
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
			int target = size > 0 && size < baked.Size ? size : baked.Size;
			string fp = baked.Fingerprint() + "@" + target.ToString(System.Globalization.CultureInfo.InvariantCulture);
			sm.AlbedoTexture = Texture("alb:" + fp, () => new SceneTexture { Name = pm.Id + "_albedo", Width = target, Height = target, Channels = 3, Data = Shrink(baked.Albedo, baked.Size, 3, target), Srgb = true });
			sm.NormalTexture = Texture("nrm:" + fp, () => new SceneTexture { Name = pm.Id + "_normal", Width = target, Height = target, Channels = 3, Data = Shrink(baked.Normal, baked.Size, 3, target), Srgb = false });
			sm.RoughnessTexture = Texture("rgh:" + fp, () => new SceneTexture { Name = pm.Id + "_roughness", Width = target, Height = target, Channels = 1, Data = Shrink(baked.Roughness, baked.Size, 1, target), Srgb = false });
		}
		return sm;
	}

	/// <summary>Box-filter reduction of a square image to a smaller side that divides it (the same array when the sizes are equal).</summary>
	public static byte[] Shrink(byte[] data, int size, int channels, int target)
	{
		if (target >= size)
		{
			return data;
		}
		byte[] o = new byte[target * target * channels];
		double k = (double)size / target;
		int kk = Math.Max(1, (int)Math.Round(k));
		for (int y = 0; y < target; y++)
		{
			for (int x = 0; x < target; x++)
			{
				int x0 = (int)(x * k), y0 = (int)(y * k);
				for (int c = 0; c < channels; c++)
				{
					int sum = 0, n = 0;
					for (int dy = 0; dy < kk && y0 + dy < size; dy++)
					{
						for (int dx = 0; dx < kk && x0 + dx < size; dx++)
						{
							sum += data[((y0 + dy) * size + x0 + dx) * channels + c];
							n++;
						}
					}
					o[(y * target + x) * channels + c] = (byte)(sum / Math.Max(1, n));
				}
			}
		}
		return o;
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
