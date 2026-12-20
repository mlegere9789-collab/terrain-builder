using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.AnyPlace;

public sealed class GazetteerPlace
{
	public string Name { get; }

	public string Iso2 { get; }

	public double Lat { get; }

	public double Lon { get; }

	/// <summary>1 (village) to 5 (world city); larger places win a name that several places share.</summary>
	public int Rank { get; }

	public IReadOnlyList<string> Alternatives { get; }

	public GazetteerPlace(string name, string iso2, double lat, double lon, int rank, IReadOnlyList<string> alt)
	{
		Name = name;
		Iso2 = iso2;
		Lat = lat;
		Lon = lon;
		Rank = rank;
		Alternatives = alt;
	}

	public override string ToString()
	{
		return Name + ", " + Iso2;
	}
}

/// <summary>
/// The built-in list of places (about 360 cities and landmarks on every continent). Coordinates are the centre of the town
/// to about 0.01 degrees (1 km): enough to choose data and place an area; type coordinates for anything more exact.
/// </summary>
public static class Gazetteer
{
	private static readonly Lazy<IReadOnlyList<GazetteerPlace>> All_ = new Lazy<IReadOnlyList<GazetteerPlace>>(Load);

	private static readonly Lazy<Dictionary<string, List<GazetteerPlace>>> Index = new Lazy<Dictionary<string, List<GazetteerPlace>>>(Build);

	public static IReadOnlyList<GazetteerPlace> All => All_.Value;

	private static IReadOnlyList<GazetteerPlace> Load()
	{
		List<GazetteerPlace> list = new List<GazetteerPlace>();
		foreach (string[] f in Resources.ReadTable("Terra.AnyPlace.gazetteer.txt", 5))
		{
			double lat = double.Parse(f[2], CultureInfo.InvariantCulture);
			double lon = double.Parse(f[3], CultureInfo.InvariantCulture);
			int rank = int.Parse(f[4], CultureInfo.InvariantCulture);
			string[] alt = f.Length > 5 && f[5].Length > 0 ? f[5].Split(';') : new string[0];
			list.Add(new GazetteerPlace(f[0], f[1], lat, lon, rank, alt));
		}
		return list;
	}

	private static Dictionary<string, List<GazetteerPlace>> Build()
	{
		Dictionary<string, List<GazetteerPlace>> d = new Dictionary<string, List<GazetteerPlace>>(StringComparer.Ordinal);
		foreach (GazetteerPlace p in All)
		{
			foreach (string n in new[] { p.Name }.Concat(p.Alternatives))
			{
				string k = Countries.Fold(n);
				if (k.Length == 0)
				{
					continue;
				}
				List<GazetteerPlace> l;
				if (!d.TryGetValue(k, out l))
				{
					l = new List<GazetteerPlace>();
					d[k] = l;
				}
				if (!l.Contains(p))
				{
					l.Add(p);
				}
			}
		}
		return d;
	}

	/// <summary>All places with this name, largest first, optionally restricted to one country.</summary>
	public static IReadOnlyList<GazetteerPlace> Find(string name, string iso2 = null)
	{
		List<GazetteerPlace> l;
		if (!Index.Value.TryGetValue(Countries.Fold(name), out l))
		{
			return new GazetteerPlace[0];
		}
		return l.Where(p => iso2 == null || string.Equals(p.Iso2, iso2, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.Rank).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
	}

	/// <summary>Places whose folded name starts with the typed text (for the type-ahead list), best first.</summary>
	public static IReadOnlyList<GazetteerPlace> Suggest(string prefix, int max = 8)
	{
		string k = Countries.Fold(prefix);
		if (k.Length == 0)
		{
			return new GazetteerPlace[0];
		}
		return Index.Value.Where(kv => kv.Key.StartsWith(k, StringComparison.Ordinal)).SelectMany(kv => kv.Value).Distinct().OrderByDescending(p => p.Rank).ThenBy(p => p.Name, StringComparer.Ordinal).Take(max).ToList();
	}
}
