using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Mosaic;

public sealed class MosaicOptions
{
	public ResamplePolicy Resample { get; init; }

	public double TargetStep { get; init; }

	public IReadOnlyDictionary<string, OverlapRule> PerSeam { get; init; } = new Dictionary<string, OverlapRule>();


	public int BlendWidth { get; init; }

	public IReadOnlyDictionary<string, TileMeta>? Meta { get; init; }

	public static MosaicOptions From(DataOpsOptions o)
	{
		return new MosaicOptions
		{
			Resample = o.Resample.Policy,
			TargetStep = o.Resample.TargetStep,
			BlendWidth = o.Seams.BlendWidth,
			PerSeam = o.Seams.PerSeam.ToDictionary<KeyValuePair<string, string>, string, OverlapRule>((KeyValuePair<string, string> kv) => NormaliseKey(kv.Key), (KeyValuePair<string, string> kv) => OverlapRules.Parse(kv.Value) ?? throw new TerraException(new Msg("E122", Severity.Block, $"Unknown overlap rule '{kv.Value}' for seam {kv.Key}.", kv.Key, "Use First, Last, Average, NewestEdition or HighestDensity.")))
		};
	}

	public static string SeamKey(string a, string b)
	{
		if (string.CompareOrdinal(a, b) > 0)
		{
			return b + "|" + a;
		}
		return a + "|" + b;
	}

	private static string NormaliseKey(string k)
	{
		string[] array = k.Split('|');
		if (array.Length != 2)
		{
			return k;
		}
		return SeamKey(array[0].Trim(), array[1].Trim());
	}
}
