using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Terra.AnyPlace;

/// <summary>The list of data providers (embedded providers.json) and the questions asked of it.</summary>
public static class ProviderRegistry
{
	private static readonly Lazy<IReadOnlyList<Provider>> All_ = new Lazy<IReadOnlyList<Provider>>(Load);

	private sealed class Root
	{
		public int Schema { get; set; }

		public List<Provider> Providers { get; set; }
	}

	public static IReadOnlyList<Provider> All => All_.Value;

	private static IReadOnlyList<Provider> Load()
	{
		JsonSerializerOptions o = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
		Root r = JsonSerializer.Deserialize<Root>(Resources.ReadText("Terra.AnyPlace.providers.json"), o);
		return r.Providers;
	}

	/// <summary>Parses a providers document (used by tests and by user-supplied provider files).</summary>
	public static IReadOnlyList<Provider> Parse(string json)
	{
		JsonSerializerOptions o = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
		Root r = JsonSerializer.Deserialize<Root>(json, o);
		return r == null || r.Providers == null ? new Provider[0] : r.Providers;
	}

	public static Provider ById(string id)
	{
		return All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
	}

	public static IReadOnlyList<Provider> ByCountry(string iso2)
	{
		return All.Where(p => p.Countries.Contains(iso2, StringComparer.OrdinalIgnoreCase)).ToList();
	}

	/// <summary>
	/// Providers able to serve the point, for the kind of data, best first: first the providers of the REGION the point is in (the state's own portals and services, for a place in the United States),
	/// then the national provider of the country the point is in, then world-wide ones. Within a group: terrain before surface models, machine-readable before portal pages,
	/// free of keys first, finer resolution first. Never invents one: an empty list means none is known.
	/// A national or regional provider of ANOTHER country or region is not listed even when its coverage rectangle reaches over the border.
	/// </summary>
	public static IReadOnlyList<Provider> For(double lat, double lon, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		string iso = CountryLocator.Locate(lat, lon);
		string region = RegionLocator.Locate(lat, lon);
		return Rank(src.Where(p => p.Supplies(kind) && p.Coverage.ContainsPoint(lat, lon) && CountryFits(p, iso) && (!p.IsRegional || p.Region == region)), kind, region);
	}

	/// <summary>As the point version for an area. A provider of a region the area only touches (a place near a state border) is listed after the national providers, the one of the region of the centre before them.</summary>
	public static IReadOnlyList<Provider> For(GeoBox box, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		IReadOnlyList<string> isos = CountryLocator.CountriesIn(box);
		IReadOnlyList<string> regions = RegionLocator.RegionsIn(box);
		string home = RegionLocator.Locate(box.CenterLat, box.CenterLon);
		return Rank(src.Where(p => p.Supplies(kind) && p.Covers(box, regions) && (isos.Count == 0 || p.IsWorldWide || p.Countries.Any(c => isos.Contains(c, StringComparer.Ordinal)))), kind, home);
	}

	/// <summary>
	/// The providers that offer other kinds of data than the four (flood hazard, boundaries, soils, hydrography ...) for the area, in the same order: the region's, the country's, then the world-wide ones.
	/// With a topic: every provider that has the topic. Without: the providers that have topics and NO kind (a provider of a kind is already in the list of its kind).
	/// </summary>
	public static IReadOnlyList<Provider> ForTopics(GeoBox box, string topic = "", IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		IReadOnlyList<string> isos = CountryLocator.CountriesIn(box);
		IReadOnlyList<string> regions = RegionLocator.RegionsIn(box);
		string home = RegionLocator.Locate(box.CenterLat, box.CenterLon);
		return Rank(src.Where(p => p.Topics != null && p.Topics.Length > 0 && (topic.Length == 0 ? p.KindFlags == ProviderKind.None : p.Topics.Contains(topic, StringComparer.OrdinalIgnoreCase)) && p.Covers(box, regions)
			&& (isos.Count == 0 || p.IsWorldWide || p.Countries.Any(c => isos.Contains(c, StringComparer.Ordinal)))), ProviderKind.None, home);
	}

	/// <summary>
	/// The group of a provider for a place: 0 = the region the place is in, 1 = the country, 2 = another region the area only touches, 3 = world-wide.
	/// </summary>
	public static int Tier(Provider p, string homeRegion)
	{
		if (p.IsWorldWide)
		{
			return 3;
		}
		if (p.IsRegional)
		{
			return p.Region == homeRegion ? 0 : 2;
		}
		return 1;
	}

	/// <summary>True when the provider's licence says some or all of its products are charged for (such a provider is offered after free ones).</summary>
	public static bool IsCharged(Provider p)
	{
		return p.Licence.IndexOf("charged", StringComparison.OrdinalIgnoreCase) >= 0 || p.Licence.IndexOf("paid", StringComparison.OrdinalIgnoreCase) >= 0 || p.Licence.IndexOf("commercial licence", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static bool CountryFits(Provider p, string iso)
	{
		return iso.Length == 0 || p.IsWorldWide || p.Countries.Contains(iso, StringComparer.Ordinal);
	}

	private static IReadOnlyList<Provider> Rank(IEnumerable<Provider> ps, ProviderKind kind, string homeRegion)
	{
		return ps.OrderBy(p => Tier(p, homeRegion))
			.ThenBy(p => p.AccessKind == AccessKind.Portal ? 1 : 0)
			.ThenBy(p => p.KeyRequired ? 1 : 0)
			.ThenBy(p => IsCharged(p) ? 1 : 0)
			.ThenBy(p => kind == ProviderKind.Dem ? (p.Model == "terrain" ? 0 : (p.Model == "surface" ? 2 : 1)) : 0)
			.ThenBy(p => p.Priority)
			.ThenBy(p => p.ResolutionM > 0 ? p.ResolutionM : 1e6)
			.ThenBy(p => p.Id, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>Native coordinate systems of the national providers of the country at the point (never a default; offered as choices).</summary>
	public static IReadOnlyList<string> NativeCrsChoices(double lat, double lon)
	{
		string iso = CountryLocator.Locate(lat, lon);
		string region = RegionLocator.Locate(lat, lon);
		List<string> list = new List<string>();
		foreach (Provider p in All.Where(p => !p.IsWorldWide && (p.Crs.Length > 0 || p.Param("crsChoices").Length > 0) && p.Coverage.ContainsPoint(lat, lon) && CountryFits(p, iso) && (!p.IsRegional || p.Region == region)).OrderBy(p => p.IsRegional ? 0 : 1))
		{
			// a record may name several systems its files come in (a state's plane zones in metres and in feet): "crsChoices" = codes separated by semicolons
			foreach (string c in new[] { p.Crs }.Concat(p.Param("crsChoices").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)))
			{
				string code = c.Trim();
				if (code.Length > 0 && !list.Contains(code, StringComparer.Ordinal))
				{
					list.Add(code);
				}
			}
		}
		return list;
	}

	/// <summary>Credit lines for the chosen providers, in the order given, without repeats. The credit comes from the provider record and nothing else.</summary>
	public static IReadOnlyList<string> Credits(IEnumerable<Provider> chosen)
	{
		List<string> list = new List<string>();
		foreach (Provider p in chosen)
		{
			if (p.Credit.Length > 0 && !list.Contains(p.Credit))
			{
				list.Add(p.Credit);
			}
		}
		return list;
	}
}
