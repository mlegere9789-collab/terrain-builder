using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

/// <summary>
/// The French names of the audit checks. The English name of an item is its stable key (a job records the warnings a person acknowledged as "A-03:Vertical datum"), so it is never translated in the item;
/// what a French run SHOWS is looked up here: the exact name, or the longest prefix that ends in ": " / " " (the checks named after a file: "CRS: tile.tif").
/// </summary>
public static class AuditNamesFr
{
	private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["File integrity"] = "Intégrité des fichiers",
		["File integrity (point clouds)"] = "Intégrité des fichiers (nuages de points)",
		["Embedded CRS present and recognized"] = "Système de coordonnées intégré présent et reconnu",
		["Embedded CRS present and recognized (point clouds)"] = "Système de coordonnées intégré présent et reconnu (nuages de points)",
		["Same CRS on every tile"] = "Même système de coordonnées sur chaque dalle",
		["Same CRS on every point-cloud file"] = "Même système de coordonnées sur chaque fichier de nuage de points",
		["Vertical datum"] = "Référence altimétrique",
		["Vertical datum identified"] = "Référence altimétrique identifiée",
		["Vertical datum (point clouds)"] = "Référence altimétrique (nuages de points)",
		["Grid step equal across tiles"] = "Pas de grille identique sur toutes les dalles",
		["Placement agreement"] = "Concordance du positionnement",
		["Raster type"] = "Type de raster",
		["Grid alignment"] = "Alignement de la grille",
		["Missing tiles"] = "Dalles manquantes",
		["Tile map (north up, # present, . missing)"] = "Carte des dalles (nord en haut, # présente, . manquante)",
		["Overlap or duplicate nodes"] = "Nœuds en recouvrement ou en double",
		["Seam continuity"] = "Continuité des raccords",
		["Nodata census"] = "Recensement des sans-données",
		["Value sanity"] = "Plausibilité des valeurs",
		["Spike and pit detection"] = "Détection des pics et des creux",
		["Water-surface check"] = "Contrôle des surfaces d'eau",
		["Capture-date census"] = "Recensement des dates d'acquisition",
		["Licence and attribution"] = "Licence et attribution",
		["Memory and face estimates"] = "Estimations de mémoire et de faces",
		["Rhino environment"] = "Environnement Rhino",
		["Document tolerance check"] = "Contrôle de la tolérance du document",
		["Extent versus origin"] = "Étendue et distance à l'origine",
		["Zone and territory"] = "Zone et territoire",
		["Product type"] = "Type de produit",
		["Point-cloud class census"] = "Recensement des classes du nuage de points",
		["Hash stability"] = "Stabilité des empreintes",
		["Hash stability (point clouds)"] = "Stabilité des empreintes (nuages de points)",
		["Hash stability (job file)"] = "Stabilité des empreintes (fichier de job)",
		["Audit report export"] = "Export du rapport d'audit",
		["Point classes (not bare earth)"] = "Classes de points (pas seulement le sol nu)",
		["Mixed product types"] = "Types de produits mélangés",
		["Mosaic"] = "Mosaïque",
		["Package contents"] = "Contenu du paquet",
		["Layout"] = "Organisation",
		["Files that will not be used"] = "Fichiers qui ne seront pas utilisés",
		["Elevation grids without a sidecar"] = "Grilles d'altitude sans fichier annexe",
		["Duplicate file names"] = "Noms de fichiers en double"
	};

	private static readonly (string Prefix, string French)[] Prefixes =
	{
		("File integrity: ", "Intégrité du fichier : "),
		("CRS: ", "Système de coordonnées : "),
		("CRS assumed: ", "Système de coordonnées supposé : "),
		("Height unit named by you: ", "Unité des altitudes indiquée par vous : "),
		("Raster type: ", "Type de raster : "),
		("Raster re-gridded: ", "Raster rééchantillonné sur une grille : "),
		("Missing tile ", "Dalle manquante "),
		("Gap between tiles ", "Trou entre les dalles "),
		("Seam outlier ", "Raccord aberrant "),
		("Nodata census: ", "Recensement des sans-données : "),
		("Value sanity: ", "Plausibilité des valeurs : "),
		("Product type: ", "Type de produit : "),
		("Point-cloud class census: ", "Recensement des classes du nuage de points : "),
		("No classification: ", "Pas de classification : "),
		("Withheld points: ", "Points retenus : "),
		("Mesh read as points: ", "Maillage lu comme des points : "),
		("Faces ignored: ", "Faces ignorées : "),
		("Length unit converted: ", "Unité de longueur convertie : "),
		("Same file loaded twice: ", "Même fichier chargé deux fois : "),
		("Two files for tile ", "Deux fichiers pour la dalle "),
		("Archive ", "Archive ")
	};

	/// <summary>The name of an audit check as shown in French; the English name when no French one is known.</summary>
	public static string Of(string english)
	{
		if (Exact.TryGetValue(english, out string fr))
		{
			return fr;
		}
		foreach ((string prefix, string french) in Prefixes)
		{
			if (english.StartsWith(prefix, StringComparison.Ordinal))
			{
				return french + english.Substring(prefix.Length);
			}
		}
		return english;
	}

	/// <summary>Every fixed English name that has a French one (for the guard that compares them with the names the code writes).</summary>
	public static IReadOnlyCollection<string> KnownNames => Exact.Keys;

	public static IReadOnlyList<string> KnownPrefixes => Prefixes.Select(p => p.Prefix).ToList();
}
