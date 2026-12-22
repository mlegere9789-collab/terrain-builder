using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.AnyPlace;

/// <summary>
/// The words a provider record may use in its "topics" for data that is not LiDAR, elevation, buildings or images (the four <see cref="ProviderKind"/> values): the plug-in lists such a provider under
/// "More data for this place" and opens its web page; it never reads the data itself.
/// </summary>
public static class ProviderTopics
{
	private static readonly (string Key, string En, string Fr)[] Table =
	{
		("Hazards", "Flood and hazard maps", "Cartes d'inondation et de risques"),
		("Boundaries", "Administrative boundaries", "Limites administratives"),
		("Parcels", "Land parcels", "Parcelles cadastrales"),
		("Soils", "Soils", "Sols"),
		("Hydrography", "Rivers, lakes and watersheds", "Cours d'eau, lacs et bassins versants"),
		("LandCover", "Land cover and vegetation", "Occupation du sol et végétation"),
		("PublicLands", "Public lands, parks and forests", "Terres publiques, parcs et forêts"),
		("Geology", "Geology", "Géologie"),
		("Infrastructure", "Roads, utilities and critical infrastructure", "Routes, réseaux et infrastructures critiques"),
		("Environment", "Environmental data", "Données environnementales"),
		("Maps", "Topographic and historical maps", "Cartes topographiques et historiques"),
		("Catalogue", "Data catalogue (search all of the data)", "Catalogue de données (recherche dans toutes les données)")
	};

	public static IReadOnlyList<string> Keys => Table.Select(t => t.Key).ToList();

	public static bool IsKnown(string key)
	{
		return Table.Any(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
	}

	public static string Name(string key, bool french)
	{
		foreach ((string k, string en, string fr) in Table)
		{
			if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
			{
				return french ? fr : en;
			}
		}
		return key;
	}
}
