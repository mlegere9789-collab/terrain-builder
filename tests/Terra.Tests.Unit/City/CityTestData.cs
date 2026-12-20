using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>Cached synthetic scenes and city runs shared by the city tests (building a scene and running the city are the expensive steps).</summary>
internal static class CityTestData
{
	private static readonly ConcurrentDictionary<string, Lazy<CityResult>> Runs = new ConcurrentDictionary<string, Lazy<CityResult>>();

	private static readonly ConcurrentDictionary<string, Lazy<SynthScene>> Scenes = new ConcurrentDictionary<string, Lazy<SynthScene>>();

	public static SynthScene Scene(string style, int seed = 5, double sx = 0.02, double sy = 0.01)
	{
		string key = style + "|" + seed + "|" + sx + "|" + sy;
		return Scenes.GetOrAdd(key, (string _) => new Lazy<SynthScene>(() => CityFixtures.BuildScene(style, seed, sx, sy))).Value;
	}

	public static CityCloud Cloud(string style, bool classified, double density = 10.0, int seed = 5, bool structuresClassified = true, double noise = 0.03)
	{
		SynthScene s = Scene(style, seed);
		return CityFixtures.ToCloud(s, new SynthOptions { Density = density, Classified = classified, GroundOnly = !classified, Seed = seed * 13 + 1, NoiseZ = noise });
	}

	public static CityResult Run(string style, bool classified, double density = 10.0, CityLod lod = CityLod.Lod2, double noise = 0.03)
	{
		string key = style + "|" + classified + "|" + density + "|" + lod + "|" + noise;
		return Runs.GetOrAdd(key, (string _) => new Lazy<CityResult>(() =>
		{
			CityCloud c = Cloud(style, classified, density, 5, true, noise);
			return CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions { Lod = lod } });
		})).Value;
	}

	public static CityEval Eval(string style, bool classified, double density = 10.0)
	{
		return CityEval.Compare(Scene(style), Run(style, classified, density).Model);
	}

	public static readonly string[] Styles = new string[8] { "rows", "courtyard", "detached", "highrise", "mansard", "village", "hillside", "canal" };

	public static IEnumerable<object[]> StyleCases()
	{
		foreach (string s in Styles)
		{
			yield return new object[] { s, true };
			yield return new object[] { s, false };
		}
	}
}

[CollectionDefinition("CitySerial", DisableParallelization = true)]
public sealed class CitySerialCollection
{
}
