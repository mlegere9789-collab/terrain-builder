using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.AnyPlace;

/// <summary>The data provider ids that can be chosen for a kind of data, as plain text lists, for the settings (dropdowns and validation in Terra.Core look them up here).</summary>
public static class ProviderChoices
{
	/// <summary>The kind named by a setting: "lidar", "elevation", "buildings" or "imagery".</summary>
	public static ProviderKind KindOf(string kind)
	{
		switch ((kind ?? "").ToLowerInvariant())
		{
			case "lidar": return ProviderKind.Lidar;
			case "elevation": return ProviderKind.Dem;
			case "buildings": return ProviderKind.Buildings;
			case "imagery": return ProviderKind.Imagery;
			default: return ProviderKind.None;
		}
	}

	/// <summary>The ids of the registered providers that supply the kind, in id order.</summary>
	public static IReadOnlyList<string> Ids(string kind)
	{
		ProviderKind k = KindOf(kind);
		return ProviderRegistry.All.Where(p => k != ProviderKind.None && p.Supplies(k)).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal).ToList();
	}

	/// <summary>The name of a provider; the id itself when it is unknown.</summary>
	public static string Label(string id)
	{
		Provider p = ProviderRegistry.All.FirstOrDefault(x => x.Id == id);
		return p == null || p.Name.Length == 0 ? id : p.Name;
	}
}
