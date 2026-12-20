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
	/// Providers able to serve the point, for the kind of data, best first: the national provider of the country the point is in, then
	/// regional or machine-readable ones, then world-wide ones. Within a group: terrain before surface models, machine-readable before portal pages,
	/// free of keys first, finer resolution first. Never invents one: an empty list means none is known.
	/// A national provider of ANOTHER country is not listed even when its coverage rectangle reaches over the border.
	/// </summary>
	public static IReadOnlyList<Provider> For(double lat, double lon, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		string iso = CountryLocator.Locate(lat, lon);
		return Rank(src.Where(p => p.Supplies(kind) && p.Coverage.ContainsPoint(lat, lon) && CountryFits(p, iso)), kind);
	}

	public static IReadOnlyList<Provider> For(GeoBox box, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		IReadOnlyList<string> isos = CountryLocator.CountriesIn(box);
		return Rank(src.Where(p => p.Supplies(kind) && p.Coverage.Intersects(box) && (isos.Count == 0 || p.IsWorldWide || p.Countries.Any(c => isos.Contains(c, StringComparer.Ordinal)))), kind);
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

	private static IReadOnlyList<Provider> Rank(IEnumerable<Provider> ps, ProviderKind kind)
	{
		return ps.OrderBy(p => p.IsWorldWide ? 1 : 0)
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
		return All.Where(p => !p.IsWorldWide && p.Crs.Length > 0 && p.Coverage.ContainsPoint(lat, lon) && CountryFits(p, iso)).Select(p => p.Crs).Distinct(StringComparer.Ordinal).ToList();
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
