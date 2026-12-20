using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Materials;

namespace Terra.Tests.Materials;

internal static class Repo
{
	public static string Root
	{
		get
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
			{
				d = Path.GetDirectoryName(d);
			}
			if (d == null)
			{
				throw new InvalidOperationException("repository root not found");
			}
			return d;
		}
	}

	public static string Read(string relative)
	{
		return File.ReadAllText(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
	}

	public static bool Exists(string relative)
	{
		return File.Exists(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
	}
}

internal static class Data
{
	public static IEnumerable<object[]> AllMaterialIds()
	{
		return MaterialLibrary.All.Select(m => new object[] { m.Id });
	}

	public static IEnumerable<object[]> AllSkyIds()
	{
		return SkyLibrary.All.Select(s => new object[] { s.Id });
	}

	private static readonly Dictionary<string, BakedMaterial> Cache = new Dictionary<string, BakedMaterial>();

	/// <summary>A 256 px bake, shared between tests (baking is deterministic, so sharing cannot hide a defect).</summary>
	public static BakedMaterial Bake(string id, int size = 256, int seed = 1)
	{
		string key = id + "|" + size + "|" + seed;
		lock (Cache)
		{
			BakedMaterial b;
			if (!Cache.TryGetValue(key, out b))
			{
				b = TextureBaker.Bake(MaterialLibrary.Get(id), new MaterialStyle { Size = size, Seed = seed });
				Cache[key] = b;
			}
			return b;
		}
	}

	public static double Luma(byte[] rgb, int pixel)
	{
		return 0.2126 * rgb[pixel * 3] + 0.7152 * rgb[pixel * 3 + 1] + 0.0722 * rgb[pixel * 3 + 2];
	}
}
