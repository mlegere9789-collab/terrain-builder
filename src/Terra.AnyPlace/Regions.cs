using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.AnyPlace;

/// <summary>A first-level region the place box understands: a US state (or DC), a Canadian province or territory, an Australian state or territory, a UK nation.</summary>
public sealed class Region
{
	public string Iso2 { get; }

	/// <summary>The short code the gazetteer lists: "MA", "ON", "NSW", "ENG".</summary>
	public string Code { get; }

	public string Name { get; }

	public IReadOnlyList<string> Aliases { get; }

	public Region(string iso2, string code, string name, IReadOnlyList<string> aliases)
	{
		Iso2 = iso2;
		Code = code;
		Name = name;
		Aliases = aliases;
	}
}

/// <summary>The regions of Data/regions.txt: names, codes and common short forms, in any case and spacing.</summary>
public static class Regions
{
	private static readonly Lazy<IReadOnlyList<Region>> All_ = new Lazy<IReadOnlyList<Region>>(Load);

	private static readonly Lazy<Dictionary<string, List<Region>>> Index = new Lazy<Dictionary<string, List<Region>>>(Build);

	public static IReadOnlyList<Region> All => All_.Value;

	private static IReadOnlyList<Region> Load()
	{
		List<Region> list = new List<Region>();
		foreach (string[] f in Resources.ReadTable("Terra.AnyPlace.regions.txt", 3))
		{
			string[] aliases = f.Length > 3 && f[3].Length > 0 ? f[3].Split(';').Where(a => a.Length > 0).ToArray() : new string[0];
			list.Add(new Region(f[0], f[1], f[2], aliases));
		}
		return list;
	}

	private static Dictionary<string, List<Region>> Build()
	{
		Dictionary<string, List<Region>> d = new Dictionary<string, List<Region>>(StringComparer.Ordinal);
		foreach (Region r in All)
		{
			foreach (string n in new[] { r.Code, r.Name }.Concat(r.Aliases))
			{
				string k = Gazetteer.Key(n);
				if (k.Length == 0)
				{
					continue;
				}
				List<Region> l;
				if (!d.TryGetValue(k, out l))
				{
					l = new List<Region>();
					d[k] = l;
				}
				if (!l.Contains(r))
				{
					l.Add(r);
				}
			}
		}
		return d;
	}

	/// <summary>Every region a text can mean: a code such as "wa" is a US state and an Australian one, "ne" a US state only.</summary>
	public static IReadOnlyList<Region> Lookup(string text)
	{
		List<Region> l;
		return Index.Value.TryGetValue(Gazetteer.Key(text), out l) ? l : new List<Region>();
	}

	public static Region Find(string iso2, string code)
	{
		return All.FirstOrDefault(r => string.Equals(r.Iso2, iso2, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));
	}
}
