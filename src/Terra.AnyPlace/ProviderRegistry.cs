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
	/// Providers able to serve the point, for the kind of data, best first: national before regional-portal before world-wide,
	/// machine-readable before portal, finer resolution first, free of keys first. Never invents one: an empty list means none is known.
	/// </summary>
	public static IReadOnlyList<Provider> For(double lat, double lon, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		return Rank(src.Where(p => p.Supplies(kind) && p.Coverage.ContainsPoint(lat, lon)));
	}

	public static IReadOnlyList<Provider> For(GeoBox box, ProviderKind kind, IReadOnlyList<Provider> source = null)
	{
		IEnumerable<Provider> src = source ?? All;
		return Rank(src.Where(p => p.Supplies(kind) && p.Coverage.Intersects(box)));
	}

	private static IReadOnlyList<Provider> Rank(IEnumerable<Provider> ps)
	{
		return ps.OrderBy(p => p.IsWorldWide ? 1 : 0)
			.ThenBy(p => p.AccessKind == AccessKind.Portal ? 1 : 0)
			.ThenBy(p => p.KeyRequired ? 1 : 0)
			.ThenBy(p => p.ResolutionM > 0 ? p.ResolutionM : 1e6)
			.ThenBy(p => p.Id, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>Native coordinate systems of the national providers covering the point (never a default; offered as choices).</summary>
	public static IReadOnlyList<string> NativeCrsChoices(double lat, double lon)
	{
		return All.Where(p => !p.IsWorldWide && p.Crs.Length > 0 && p.Coverage.ContainsPoint(lat, lon)).Select(p => p.Crs).Distinct(StringComparer.Ordinal).ToList();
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
