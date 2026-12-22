using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>One line of the list of the coordinate-system chooser: the code, the name, the unit of the plan coordinates and where it is used.</summary>
/// <param name="Id">"EPSG:2249".</param>
/// <param name="Name">"NAD83 / Massachusetts Mainland (ftUS)".</param>
/// <param name="UnitId">"m", "usft", "ft" or "other" ("" for a geographic system, which has no length unit).</param>
/// <param name="ContainsPlace">True when a place was given and lies in the area of use of the system.</param>
public sealed record CrsFound(string Id, string Name, string UnitId, bool ContainsPlace)
{
	/// <summary>"EPSG:2249  NAD83 / Massachusetts Mainland (ftUS)  -  US survey feet".</summary>
	public string Label(bool french)
	{
		string unit = UnitId.Length == 0 ? (french ? "degrés" : "degrees") : CrsSuggestion.UnitWords(UnitId, french);
		return Id + "  " + Name + "  -  " + unit;
	}
}

/// <summary>
/// The search box of "Set the coordinate system..." (FixZ): by name, EPSG code, country, state or zone ("Massachusetts", "UTM 19N", "Netherlands", "EPSG:2249", "Chile UTM"), with the unit of every system stated, the
/// systems that cover the place first. The registry gives names and areas of use; countries come from the outlines of <see cref="CountryLocator"/>; nothing is specific to a country.
/// </summary>
public static class CrsSearch
{
	private static readonly Dictionary<string, List<string>> CountryCache = new Dictionary<string, List<string>>(StringComparer.Ordinal);

	private static readonly object Lock = new object();

	/// <summary>The projected systems used in a country: those whose area of use is mostly inside it (at least three of five sample points of the area locate in the country).</summary>
	public static IReadOnlyList<string> SystemsOf(Country country, CancellationToken ct = default(CancellationToken))
	{
		lock (Lock)
		{
			if (CountryCache.TryGetValue(country.Iso2, out List<string> cached))
			{
				return cached;
			}
		}
		List<string> ids = new List<string>();
		foreach (CrsInfo info in CrsRegistry.All().Where(i => i.Kind == CrsKind.Projected && i.AreaOfUse != null && i.AreaOfUse.Length >= 4 && !double.IsNaN(i.AreaOfUse[0])))
		{
			ct.ThrowIfCancellationRequested();
			double[] a = info.AreaOfUse!;
			double w = a[0];
			double e = a[2] < a[0] ? a[2] + 360.0 : a[2];
			double[] fx = { 0.5, 0.25, 0.75, 0.25, 0.75 };
			double[] fy = { 0.5, 0.25, 0.25, 0.75, 0.75 };
			int inside = 0;
			for (int i = 0; i < 5; i++)
			{
				double lon = w + (e - w) * fx[i];
				double lat = a[1] + (a[3] - a[1]) * fy[i];
				if (string.Equals(CountryLocator.Locate(lat, lon), country.Iso2, StringComparison.OrdinalIgnoreCase))
				{
					inside++;
				}
			}
			if (inside >= 3)
			{
				ids.Add(info.Id);
			}
		}
		lock (Lock)
		{
			CountryCache[country.Iso2] = ids;
		}
		return ids;
	}

	private static readonly Dictionary<string, List<string>> CoverCache = new Dictionary<string, List<string>>(StringComparer.Ordinal);

	/// <summary>The projected systems whose area of use contains at least one point inside the country: the systems that can be used there, those made for the country and the wide ones (UTM zones ...).</summary>
	public static IReadOnlyList<string> SystemsCovering(Country country, CancellationToken ct = default(CancellationToken))
	{
		lock (Lock)
		{
			if (CoverCache.TryGetValue(country.Iso2, out List<string> cached))
			{
				return cached;
			}
		}
		IReadOnlyList<(double Lat, double Lon)> points = CountryLocator.InteriorPoints(country.Iso2);
		List<string> ids = new List<string>();
		foreach (CrsInfo info in CrsRegistry.All().Where(i => i.Kind == CrsKind.Projected && i.AreaOfUse != null && i.AreaOfUse.Length >= 4 && !double.IsNaN(i.AreaOfUse[0])))
		{
			ct.ThrowIfCancellationRequested();
			if (points.Any(pt => DatumOperation.AreaContains(info.AreaOfUse!, pt.Lon, pt.Lat)))
			{
				ids.Add(info.Id);
			}
		}
		lock (Lock)
		{
			CoverCache[country.Iso2] = ids;
		}
		return ids;
	}

	private static bool FindCountry(string[] words, out Country country, out string[] rest)
	{
		for (int len = words.Length; len >= 1; len--)
		{
			for (int start = 0; start + len <= words.Length; start++)
			{
				string phrase = string.Join(" ", words.Skip(start).Take(len));
				if (phrase.Length >= 3 && Countries.TryFind(phrase, out country))
				{
					rest = words.Take(start).Concat(words.Skip(start + len)).ToArray();
					return true;
				}
			}
		}
		country = null!;
		rest = words;
		return false;
	}

	/// <summary>The systems that match the text, the ones covering the place first. Empty text gives nothing.</summary>
	public static IReadOnlyList<CrsFound> Find(string text, int max = 40, double placeLat = double.NaN, double placeLon = double.NaN, CancellationToken ct = default(CancellationToken))
	{
		string typed = (text ?? "").Trim();
		List<CrsFound> result = new List<CrsFound>();
		if (typed.Length == 0 || max <= 0)
		{
			return result;
		}
		bool hasPlace = !double.IsNaN(placeLat) && !double.IsNaN(placeLon) && Math.Abs(placeLat) <= 90.0 && Math.Abs(placeLon) <= 180.0;
		List<CrsListItem> byName = CrsChoices.Search(typed, 2000).ToList();
		string[] words = typed.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
		if (words.Length > 0 && FindCountry(words, out Country country, out string[] rest))
		{
			// words beside the country narrow the list ("Kenya UTM 37S"); the country alone lists the systems made for it
			IEnumerable<string> ids = rest.Length == 0 ? SystemsOf(country, ct) : SystemsCovering(country, ct);
			IEnumerable<CrsListItem> fromCountry = ids.Select(id => CrsRegistry.TryGet(id, out ICrs c) ? new CrsListItem(c.Id, CrsChoices.Label(c.Id, c.Name)) : null!).Where(x => x != null);
			if (rest.Length > 0)
			{
				fromCountry = fromCountry.Where(x => rest.All(w => x.Label.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0));
				byName = new List<CrsListItem>();
			}
			byName = fromCountry.Concat(byName).GroupBy(x => x.Id).Select(g => g.First()).ToList();
		}
		foreach (CrsListItem item in byName)
		{
			ct.ThrowIfCancellationRequested();
			if (!CrsRegistry.TryGet(item.Id, out ICrs crs))
			{
				continue;
			}
			string unit = crs is ProjectedCrs p ? UnitOf(p.UnitToMetre) : (crs is CompoundCrs cc && cc.Horizontal is ProjectedCrs ph ? UnitOf(ph.UnitToMetre) : "");
			bool has = hasPlace && crs.AreaOfUse != null && crs.AreaOfUse.Length >= 4 && DatumOperation.AreaContains(crs.AreaOfUse, placeLon, placeLat);
			result.Add(new CrsFound(crs.Id, crs.Name, unit, has));
		}
		IEnumerable<CrsFound> ordered = hasPlace ? result.OrderBy(r => r.ContainsPlace ? 0 : 1) : result.AsEnumerable();
		return ordered.Take(max).ToList();
	}

	private static string UnitOf(double metresPerUnit)
	{
		if (Math.Abs(metresPerUnit - 1.0) < 1E-12)
		{
			return "m";
		}
		if (Math.Abs(metresPerUnit - VerticalUnitChoice.UsSurveyFoot) < 1E-9)
		{
			return "usft";
		}
		if (Math.Abs(metresPerUnit - VerticalUnitChoice.InternationalFoot) < 1E-9)
		{
			return "ft";
		}
		return "other";
	}
}
