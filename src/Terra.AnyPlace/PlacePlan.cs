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

	/// <summary>Providers of other kinds of data (flood hazard, boundaries, soils ...) that cover the area: web pages only, the region's first (see <see cref="ProviderTopics"/>).</summary>
	public IReadOnlyList<Provider> More { get; }

	/// <summary>ISO 3166-2 code of the region (state or territory) the area centre is in ("US-MA"); "" when the country has no regions in the registry.</summary>
	public string Region { get; }

	public PlacePlan(PlaceFix place, GeoBox area, double sideM, string country, CrsChoice auto, IReadOnlyList<string> nativeCrs, IReadOnlyDictionary<ProviderKind, IReadOnlyList<Provider>> providers, IReadOnlyList<Msg> warnings, IReadOnlyList<Provider> more = null)
	{
		More = more ?? new Provider[0];
		Region = RegionLocator.Locate(area.CenterLat, area.CenterLon);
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
		return new PlacePlan(place, area, sideM, country, auto, ProviderRegistry.NativeCrsChoices(place.Lat, place.Lon), map, warns, ProviderRegistry.ForTopics(area));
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

	/// <summary>One provider as a line of the list: its name, where it comes from (state or territory, country, world) and whether the plug-in finds its tiles itself or only opens its web page.</summary>
	public static string Line(Provider p, bool french)
	{
		string name = french && p.NameFr.Length > 0 ? p.NameFr : p.Name;
		string scope = p.IsWorldWide ? (french ? "monde" : "world") : (p.IsRegional ? RegionLocator.Name(p.Region, french) : (p.Countries.Length > 3 ? p.Countries[0] : string.Join("+", p.Countries)));
		string how = p.AccessKind == AccessKind.Portal ? (french ? "page web" : "web page") : (french ? "automatique" : "automatic");
		return name + " [" + scope + ", " + how + (p.KeyRequired ? (french ? ", clé" : ", key") : "") + "]";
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

	/// <summary>
	/// "Nearest place: 2.1 km SW of Name, Region" for a position that was typed (coordinates, UTM, MGRS, plus code, map link), from the offline list; "" for a place that was found by its name or its
	/// postal code (it is a place already). When no populated place lies within <see cref="NearestPlace.DefaultMaxKm"/> the line says so.
	/// </summary>
	public string NearestLine(bool french)
	{
		return NearestPlace.IsTypedPosition(Place.Kind) ? NearestLineAt(Place.Lat, Place.Lon, french) : "";
	}

	/// <summary>The same line for the centre of the area (what <see cref="Area"/> was made around, or any other area), whatever the place was typed as.</summary>
	public string AreaNearestLine(bool french)
	{
		return NearestLineAt(Area.CenterLat, Area.CenterLon, french);
	}

	public static string NearestLineAt(double lat, double lon, bool french)
	{
		NearestPlaceResult r = NearestPlace.Find(lat, lon);
		string head = french ? "Lieu habité le plus proche : " : "Nearest place: ";
		if (r == null)
		{
			return head + (french ? "aucun à moins de " : "none within ") + NearestPlace.DefaultMaxKm.ToString("0", CultureInfo.InvariantCulture) + " km";
		}
		return head + NearestPlace.Describe(r, french);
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
		if (Region.Length > 0)
		{
			sb.AppendLine((french ? "Région : " : "Region: ") + RegionLocator.Name(Region, french) + " (" + Region + ")" + (french ? " (les fournisseurs de la région sont listés en premier)" : " (the providers of the region are listed first)"));
		}
		foreach (ProviderKind k in Kinds)
		{
			IReadOnlyList<Provider> list = Providers[k];
			sb.AppendLine(KindName(k, french) + " :" + (list.Count == 0 ? " " + (french ? "aucun fournisseur listé" : "no provider listed") : ""));
			foreach (Provider p in list)
			{
				sb.AppendLine("  - " + Line(p, french));
			}
		}
		if (More.Count > 0)
		{
			sb.AppendLine(french ? "Autres données pour ce lieu (pages web) :" : "More data for this place (web pages):");
			foreach (Provider p in More)
			{
				sb.AppendLine("  - " + Line(p, french) + " - " + string.Join(", ", p.Topics.Select(x => ProviderTopics.Name(x, french))));
			}
		}
		return sb.ToString().TrimEnd();
	}
}
