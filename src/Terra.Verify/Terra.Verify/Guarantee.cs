using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Verify;

public sealed record Guarantee(string Id, string Name, string Status, string Detail)
{
	public bool Failed => Status == "FAIL";

	/// <summary>The guarantee's name as a person reads it: English, or French in a French run. The English name stays the key.</summary>
	public string ShownName() => Localization.French ? GuaranteeNamesFr.Of(Name) : Name;
}

/// <summary>The French names of the guarantees (AC-1 to AC-10 and the optional B-07 and S-04).</summary>
public static class GuaranteeNamesFr
{
	private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["Node fidelity at vertices"] = "Fidélité aux nœuds aux sommets",
		["Placement agreement"] = "Concordance du positionnement",
		["Seamless tile joins"] = "Raccords de dalles sans couture",
		["Nodata never silently elevation"] = "Un sans-donnée n'est jamais une altitude sans le dire",
		["Surface stays within e of every source node"] = "La surface reste à moins de e de chaque nœud de la source",
		["Closed, oriented, manifold solid with independent volume"] = "Solide fermé, orienté, sans arête non manifold, avec volume indépendant",
		["Surface is a complete height field (surface-only build)"] = "La surface est un champ d'altitudes complet (construction de surface seule)",
		["Vertical exaggeration stamped"] = "Exagération verticale inscrite",
		["Reproducible geometry"] = "Géométrie reproductible",
		["Report does not claim better than the source"] = "Le rapport ne prétend pas faire mieux que la source",
		["Ground only by default"] = "Sol seul par défaut",
		["Detail zones: every node within the e of its zone"] = "Zones de détail : chaque nœud à moins du e de sa zone",
		["Break lines are edges of the model"] = "Les lignes de rupture sont des arêtes du modèle"
	};

	public static string Of(string english) => Names.TryGetValue(english, out string fr) ? fr : english;

	public static IReadOnlyCollection<string> KnownNames => Names.Keys;
}
