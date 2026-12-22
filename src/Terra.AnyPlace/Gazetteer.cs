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

	/// <summary>The first-level region where the list has it: a US state or DC, a Canadian province, an Australian state, a UK nation (England, Scotland, Wales, Northern Ireland); else "".</summary>
	public string Region { get; }

	/// <summary>Inhabitants in thousands, 0 when not known; it orders the places that share a name.</summary>
	public int PopK { get; }

	/// <summary>Inhabitants in thousands for ordering: the listed population, or, for a place whose population is not listed, the usual size of its rank.</summary>
	public int SortPop => PopK > 0 ? PopK : (Rank >= 5 ? 3000 : (Rank == 4 ? 800 : (Rank == 3 ? 200 : (Rank == 2 ? 60 : 20))));

	public GazetteerPlace(string name, string iso2, double lat, double lon, int rank, IReadOnlyList<string> alt, string region = "", int popK = 0)
	{
		Name = name;
		Iso2 = iso2;
		Lat = lat;
		Lon = lon;
		Rank = rank;
		Alternatives = alt;
		Region = region ?? "";
		PopK = popK;
	}

	public override string ToString()
	{
		return Name + ", " + (Region.Length > 0 ? Region + ", " : "") + Iso2;
	}

	/// <summary>The place as a person says it in full: "Portland, Maine, United States" (the region and the country in English).</summary>
	public string DisplayName
	{
		get
		{
			Country c = Countries.ByIso2(Iso2);
			Region r = Region.Length > 0 ? Regions.Find(Iso2, Region) : null;
			return Name + (r != null ? ", " + r.Name : "") + ", " + (c != null ? c.NameEn : Iso2);
		}
	}

	/// <summary>The place named shortly, the way a person lists alternatives: "Name, State" in the United States, "Name, Region, Country" elsewhere.</summary>
	public string ShortName
	{
		get
		{
			Region r = Region.Length > 0 ? Regions.Find(Iso2, Region) : null;
			if (Iso2 == "US" && r != null)
			{
				return Name + ", " + r.Name;
			}
			return DisplayName;
		}
	}

	/// <summary>What to type to name exactly this place: "Name, ST" (a state, province or territory), "Name, England" (a UK nation) or "Name, Country".</summary>
	public string TypedForm
	{
		get
		{
			Country c = Countries.ByIso2(Iso2);
			if (Region.Length > 0)
			{
				Region r = Regions.Find(Iso2, Region);
				return Name + ", " + (Iso2 == "GB" && r != null ? r.Name : Region);
			}
			return Name + ", " + (c != null ? c.NameEn : Iso2);
		}
	}
}

/// <summary>
/// The built-in list of places: about 360 hand-made cities and landmarks on every continent, and about 4,900 cities of GeoNames
/// (the larger towns of the US, Canada, Australia, the UK, Ireland and New Zealand with their state or province, the larger cities
/// and every capital of the rest of the world). Coordinates are the centre of the town to about 0.01 degrees (1 km): enough to
/// choose data and place an area; type coordinates for anything more exact.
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
			string region = f.Length > 6 ? f[6] : "";
			int popK = f.Length > 7 && f[7].Length > 0 ? int.Parse(f[7], CultureInfo.InvariantCulture) : 0;
			list.Add(new GazetteerPlace(f[0], f[1], lat, lon, rank, alt, region, popK));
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
				string k = Key(n);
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
		if (!Index.Value.TryGetValue(Key(name), out l))
		{
			return new GazetteerPlace[0];
		}
		return l.Where(p => iso2 == null || string.Equals(p.Iso2, iso2, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.SortPop).ThenByDescending(p => p.Rank).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Region, StringComparer.Ordinal).ToList();
	}

	/// <summary>
	/// The form of a name used for matching: case, accents, spaces and punctuation do not count, and "Saint", "Mount" and "Fort"
	/// are the same as "St", "Mt" and "Ft" ("St. Louis" = "Saint Louis", "Mt Pleasant" = "Mount Pleasant").
	/// </summary>
	public static string Key(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length);
		int start = -1;
		for (int i = 0; i <= s.Length; i++)
		{
			bool letter = i < s.Length && (char.IsLetterOrDigit(s[i]) || char.GetUnicodeCategory(s[i]) == UnicodeCategory.NonSpacingMark);
			if (letter && start < 0)
			{
				start = i;
			}
			else if (!letter && start >= 0)
			{
				string w = Countries.Fold(s.Substring(start, i - start));
				sb.Append(w == "saint" ? "st" : (w == "sainte" ? "ste" : (w == "mount" ? "mt" : (w == "fort" ? "ft" : w))));
				start = -1;
			}
		}
		return sb.ToString();
	}

	/// <summary>Places whose folded name starts with the typed text (for the type-ahead list), best first.</summary>
	public static IReadOnlyList<GazetteerPlace> Suggest(string prefix, int max = 8)
	{
		string k = Key(prefix);
		if (k.Length == 0)
		{
			return new GazetteerPlace[0];
		}
		return Index.Value.Where(kv => kv.Key.StartsWith(k, StringComparison.Ordinal)).SelectMany(kv => kv.Value).Distinct().OrderByDescending(p => p.Rank).ThenByDescending(p => p.SortPop).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Region, StringComparer.Ordinal).Take(max).ToList();
	}
}
