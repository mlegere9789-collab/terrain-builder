using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>Everything the plug-in can say about a place before any data is loaded: the area, the country, the map zone, the sources.</summary>
public sealed class PlacePlan
{
	public PlaceFix Place { get; }

	public GeoBox Area { get; }

	public double SideM { get; }

	/// <summary>ISO 3166 alpha-2 of the country the area centre is in ("" at sea).</summary>
	public string Country { get; }

	/// <summary>The map zone the plug-in would propose if you ask for "automatic" (never applied without being asked).</summary>
	public CrsChoice AutoCrs { get; }

	/// <summary>Coordinate systems used by this country's providers: choices, never defaults.</summary>
	public IReadOnlyList<string> NativeCrs { get; }

	public IReadOnlyDictionary<ProviderKind, IReadOnlyList<Provider>> Providers { get; }

	public IReadOnlyList<Msg> Warnings { get; }

	public PlacePlan(PlaceFix place, GeoBox area, double sideM, string country, CrsChoice auto, IReadOnlyList<string> nativeCrs, IReadOnlyDictionary<ProviderKind, IReadOnlyList<Provider>> providers, IReadOnlyList<Msg> warnings)
	{
		Place = place;
		Area = area;
		SideM = sideM;
		Country = country;
		AutoCrs = auto;
		NativeCrs = nativeCrs;
		Providers = providers;
		Warnings = warnings;
	}

	public static readonly ProviderKind[] Kinds = { ProviderKind.Lidar, ProviderKind.Dem, ProviderKind.Buildings, ProviderKind.Imagery };

	public static string KindName(ProviderKind k, bool french)
	{
		switch (k)
		{
		case ProviderKind.Lidar:
			return french ? "Nuages de points LiDAR" : "LiDAR point clouds";
		case ProviderKind.Dem:
			return french ? "Altitudes (modèle de terrain ou de surface)" : "Elevation (terrain or surface model)";
		case ProviderKind.Buildings:
			return french ? "Bâtiments" : "Buildings";
		case ProviderKind.Imagery:
			return french ? "Images aériennes ou satellite" : "Aerial or satellite images";
		default:
			return "";
		}
	}

	public static PlacePlan For(PlaceFix place, double sideM)
	{
		if (!(sideM > 0.0))
		{
			throw new ArgumentException("The side of the area must be positive.");
		}
		GeoBox area = GeoBox.Around(place.Lat, place.Lon, sideM, sideM);
		string country = CountryLocator.Locate(place.Lat, place.Lon);
		CrsChoice auto = CrsResolver.AutoUtm(area);
		Dictionary<ProviderKind, IReadOnlyList<Provider>> map = new Dictionary<ProviderKind, IReadOnlyList<Provider>>();
		List<Msg> warns = new List<Msg>(place.Warnings);
		warns.AddRange(auto.Warnings);
		foreach (ProviderKind k in Kinds)
		{
			IReadOnlyList<Provider> list = ProviderRegistry.For(area, k);
			map[k] = list;
			if (list.Count == 0)
			{
				warns.Add(AnyPlaceMessages.E1043(TileSelector.KindWord(k), place.Label.Length > 0 ? place.Label : place.Lat.ToString("F4", CultureInfo.InvariantCulture) + ", " + place.Lon.ToString("F4", CultureInfo.InvariantCulture)));
			}
		}
		return new PlacePlan(place, area, sideM, country, auto, ProviderRegistry.NativeCrsChoices(place.Lat, place.Lon), map, warns);
	}

	/// <summary>The first provider of each kind that can be searched without a person in the loop (not a portal page, no key), else the first of any sort.</summary>
	public Provider Suggested(ProviderKind kind)
	{
		IReadOnlyList<Provider> list;
		if (!Providers.TryGetValue(kind, out list) || list.Count == 0)
		{
			return null;
		}
		return list.FirstOrDefault(p => p.AccessKind != AccessKind.Portal && !p.KeyRequired) ?? list[0];
	}

	/// <summary>
	/// The one line the "Where?" box shows when a place was understood: the place in full (state or country), its position and the map zone, always all three.
	/// </summary>
	public string StatusLine(bool french)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		string name = Place.FullName.Length > 0 ? Place.FullName : (Place.Label.Length > 0 ? Place.Label : (french ? "position" : "position"));
		string pos = Place.Lat.ToString("F5", inv) + ", " + Place.Lon.ToString("F5", inv);
		string code = Place.PostalCode.Length > 0 ? " - " + (french ? "code postal " : "postal code ") + Place.PostalCode : "";
		return name + code + " - " + pos + " - " + (french ? "fuseau de carte " : "map zone ") + AutoCrs.Epsg + " (" + AutoCrs.Label + ")";
	}

	/// <summary>The one short line the panel shows under the status line: how many providers are listed for the place, by kind. The names are in the provider list (Find data).</summary>
	public string Summary(bool french)
	{
		string[] names = french ? new[] { "LiDAR", "Altitudes", "Bâtiments", "Images" } : new[] { "LiDAR", "Elevation", "Buildings", "Images" };
		List<string> parts = new List<string>();
		for (int i = 0; i < Kinds.Length; i++)
		{
			IReadOnlyList<Provider> list;
			parts.Add(names[i] + " " + (Providers.TryGetValue(Kinds[i], out list) ? list.Count : 0).ToString(CultureInfo.InvariantCulture));
		}
		return (french ? "Données listées : " : "Data listed: ") + string.Join(" - ", parts);
	}

	/// <summary>Plain-language summary, as shown in the panel and printed by the command.</summary>
	public string Describe(bool french)
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine(Place.Describe(french));
		Country c = Country.Length > 0 ? Countries.ByIso2(Country) : null;
		sb.AppendLine((french ? "Pays : " : "Country: ") + (c == null ? (french ? "en mer ou hors de tout pays" : "at sea or outside any country") : c.Name(french) + " (" + c.Iso2 + ")"));
		sb.AppendLine((french ? "Zone de carte automatique : " : "Automatic map zone: ") + AutoCrs.Epsg + " (" + AutoCrs.Label + ")");
		if (NativeCrs.Count > 0)
		{
			sb.AppendLine((french ? "Systèmes utilisés par les fournisseurs du pays : " : "Systems used by the providers of the country: ") + string.Join(", ", NativeCrs));
		}
		sb.AppendLine(string.Format(CultureInfo.InvariantCulture, french ? "Étendue : {0:0.#} m x {0:0.#} m ({1})" : "Area: {0:0.#} m x {0:0.#} m ({1})", SideM, Area.ToString()));
		foreach (ProviderKind k in Kinds)
		{
			IReadOnlyList<Provider> list = Providers[k];
			sb.AppendLine(KindName(k, french) + " : " + (list.Count == 0 ? (french ? "aucun fournisseur listé" : "no provider listed") : string.Join("; ", list.Take(3).Select(p => (french && p.NameFr.Length > 0 ? p.NameFr : p.Name) + (p.AccessKind == AccessKind.Portal ? (french ? " [page web]" : " [web page]") : "") + (p.KeyRequired ? (french ? " [clé]" : " [key]") : "")))
				+ (list.Count > 3 ? " (+" + (list.Count - 3).ToString(CultureInfo.InvariantCulture) + ")" : "")));
		}
		return sb.ToString().TrimEnd();
	}
}
