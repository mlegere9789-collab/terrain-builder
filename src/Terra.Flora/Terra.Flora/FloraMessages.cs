using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

/// <summary>Messages of the trees and lawns module, codes 1380 to 1409 (see docs/MESSAGE_CODES.md). The English and French templates here are mirrored in the string catalogues; a test keeps them equal.</summary>
public static class FloraMessages
{
	public sealed class Template
	{
		public string Code;

		public Severity Severity;

		public string En;

		public string FixEn;

		public string Fr;

		public string FixFr;
	}

	public static readonly IReadOnlyList<Template> Templates = new Template[]
	{
		T("E1380", Severity.Block, "The tree species \"{0}\" is not in the species list.", "Pick a species from the list, or type part of its common or Latin name to search.", "L'espèce d'arbre « {0} » n'est pas dans la liste.", "Choisissez une espèce dans la liste, ou tapez une partie de son nom courant ou latin pour la chercher."),
		T("E1381", Severity.Block, "A tree height of {0} m cannot be used.", "Enter a height between 0.5 m and 120 m.", "Une hauteur d'arbre de {0} m est inutilisable.", "Saisissez une hauteur comprise entre 0,5 m et 120 m."),
		T("E1382", Severity.Block, "The lawn outline cannot be used: {0}.", "Draw the outline again without crossing lines, or use a closed curve with at least 3 corners.", "Le contour de pelouse est inutilisable : {0}.", "Redessinez le contour sans croiser les lignes, ou utilisez une courbe fermée d'au moins 3 sommets."),
		T("E1383", Severity.Block, "The lawn grass mixture is not valid: {0}.", "Choose grasses from the list and make the shares add up to 100 percent.", "Le mélange de graminées n'est pas valide : {0}.", "Choisissez des graminées dans la liste et faites en sorte que les parts totalisent 100 pour cent."),
		T("E1384", Severity.Block, "{0} trees would be created, more than the limit of {1}.", "Plant fewer trees at once, use a lower level of detail, or raise the limit in the tree settings.", "{0} arbres seraient créés, au-delà de la limite de {1}.", "Plantez moins d'arbres à la fois, choisissez un niveau de détail plus bas, ou relevez la limite dans les réglages des arbres."),
		T("E1385", Severity.Block, "There is no terrain surface under the {0}, so nothing can be planted.", "Build the terrain first (Terrain command), or choose an area that is over the terrain.", "Il n'y a pas de surface de terrain sous {0}, donc rien ne peut être planté.", "Construisez d'abord le terrain (commande Terrain), ou choisissez une zone située au-dessus du terrain."),
		T("E1386", Severity.Block, "The selected object was not created by Terrain Trees and Lawns.", "Select a tree or lawn made with TerrainTree or TerrainLawn.", "L'objet sélectionné n'a pas été créé par Arbres et pelouses de Terrain.", "Sélectionnez un arbre ou une pelouse créé avec TerrainTree ou TerrainLawn."),
		T("E1387", Severity.Block, "The climate data cannot be used: {0}.", "Give 12 monthly values for the lowest temperature, the highest temperature and the rainfall, or pick a climate zone.", "Les données de climat sont inutilisables : {0}.", "Donnez 12 valeurs mensuelles de température minimale, de température maximale et de pluie, ou choisissez une zone climatique."),
		T("E1388", Severity.Block, "The setting {0} must be between {1} and {2}; {3} was given.", "Enter a value inside the range.", "Le réglage {0} doit être compris entre {1} et {2} ; {3} a été saisi.", "Saisissez une valeur dans la plage."),
		T("E1389", Severity.Block, "The tree or lawn data was written by a newer version (format {0}) and cannot be edited here.", "Update Terrain Builder, or recreate the object.", "Les données de l'arbre ou de la pelouse ont été écrites par une version plus récente (format {0}) et ne peuvent pas être modifiées ici.", "Mettez Terrain Builder à jour, ou recréez l'objet."),
		T("W1390", Severity.Warn, "{0} is not usually grown in climate zone {1}.", "It may suffer or die here. Choose a species marked as suited to this climate, or continue if the place is sheltered or irrigated.", "{0} n'est pas cultivé habituellement dans la zone climatique {1}.", "Il peut souffrir ou mourir ici. Choisissez une espèce adaptée à ce climat, ou continuez si le lieu est abrité ou irrigué."),
		T("W1391", Severity.Warn, "A {0} of {1} m is outside what the species normally reaches ({2} to {3} m).", "Check the height; the tree is drawn at the size you asked for.", "Un {0} de {1} m sort de ce que l'espèce atteint normalement ({2} à {3} m).", "Vérifiez la hauteur ; l'arbre est dessiné à la taille demandée."),
		T("W1392", Severity.Warn, "The lawn mesh was limited to {0} triangles, so its edges are {1} m long instead of {2} m.", "Cut the lawn into smaller parts, or raise the triangle limit in the lawn settings.", "Le maillage de la pelouse a été limité à {0} triangles ; ses arêtes mesurent {1} m au lieu de {2} m.", "Découpez la pelouse en parties plus petites, ou relevez la limite de triangles dans les réglages de pelouse."),
		T("W1393", Severity.Warn, "{0} trees stand closer together than half their crown width.", "Their crowns will overlap. Increase the spacing if you want separate trees.", "{0} arbres sont plus proches que la moitié de la largeur de leur couronne.", "Leurs couronnes se chevaucheront. Augmentez l'espacement si vous voulez des arbres séparés."),
		T("W1394", Severity.Warn, "{0} percent of the lawn is steeper than {1} degrees.", "Mowing is unsafe and the soil may wash away on slopes this steep. Consider ground cover or terraces.", "{0} pour cent de la pelouse est plus raide que {1} degrés.", "La tonte y est dangereuse et le sol peut être emporté sur de telles pentes. Envisagez une couverture végétale ou des terrasses."),
		T("I1404", Severity.Info, "Rain covers the water need of this lawn in a normal year.", "Irrigation is only needed in dry spells; the setting has no effect on the yearly plan.", "La pluie couvre les besoins en eau de cette pelouse une année normale.", "L'arrosage n'est utile qu'en période sèche ; le réglage n'a pas d'effet sur le plan annuel."),
		T("W1396", Severity.Warn, "Without irrigation this lawn is dry for {0} months a year.", "Choose a drought-tolerant grass, or switch irrigation on.", "Sans arrosage, cette pelouse est sèche pendant {0} mois par an.", "Choisissez une graminée résistante à la sécheresse, ou activez l'arrosage."),
		T("W1397", Severity.Warn, "{0} is a {1}-season grass and stays dormant for {2} months a year in this climate.", "Pick grasses that suit the climate, or accept a brown lawn for part of the year.", "{0} est une graminée de saison {1} et reste en dormance {2} mois par an sous ce climat.", "Choisissez des graminées adaptées au climat, ou acceptez une pelouse brune une partie de l'année."),
		T("W1398", Severity.Warn, "The cutting height {0} mm is outside the range {1} to {2} mm that this mixture tolerates.", "Cutting outside the range weakens the grass.", "La hauteur de coupe de {0} mm sort de la plage de {1} à {2} mm que ce mélange tolère.", "Couper hors de cette plage affaiblit le gazon."),
		T("I1399", Severity.Info, "{0} trees were placed using {1} shared block definitions.", "Each block is stored once in the document; editing a block changes every tree that uses it.", "{0} arbres ont été placés avec {1} définitions de blocs partagées.", "Chaque bloc n'est stocké qu'une fois dans le document ; modifier un bloc change tous les arbres qui l'utilisent."),
		T("I1400", Severity.Info, "{0} trees were not placed because they would overlap an earlier tree.", "Lower the tree count or the minimum spacing if you want all of them.", "{0} arbres n'ont pas été placés car ils auraient chevauché un arbre déjà placé.", "Réduisez le nombre d'arbres ou l'espacement minimal si vous les voulez tous."),
		T("I1401", Severity.Info, "Lawn of {0} m2 built with {1} triangles; seed needed: {2}.", "The lawn follows the terrain; change it any time with TerrainFloraEdit.", "Pelouse de {0} m2 construite avec {1} triangles ; semences nécessaires : {2}.", "La pelouse suit le terrain ; modifiez-la à tout moment avec TerrainFloraEdit."),
		T("I1402", Severity.Info, "{0} tree(s) updated.", "Only the objects you changed were rebuilt.", "{0} arbre(s) mis à jour.", "Seuls les objets que vous avez modifiés ont été reconstruits."),
		T("I1403", Severity.Info, "Lawn updated: {0}.", "The mesh was rebuilt on the current terrain.", "Pelouse mise à jour : {0}.", "Le maillage a été reconstruit sur le terrain actuel."),
		T("E1405", Severity.Block, "The latitude of the site is not known.", "Type the latitude of the site: the seasons, the leaves and the climate zone depend on it, and no place is assumed.", "La latitude du site n'est pas connue.", "Saisissez la latitude du site : les saisons, le feuillage et la zone climatique en dépendent, et aucun lieu n'est supposé."),
		T("I1406", Severity.Info, "{0} keeps its leaves all year at latitude {1}: near the equator the cold-winter leaf-off calendar of the temperate zones does not apply.", "Give the monthly rainfall of the site and the leaves will fall in its dry months instead.", "{0} garde ses feuilles toute l'année à la latitude {1} : près de l'équateur, le calendrier de chute des feuilles des zones tempérées ne s'applique pas.", "Donnez les pluies mensuelles du site et les feuilles tomberont plutôt pendant ses mois secs."),
		T("I1407", Severity.Info, "{0} loses its leaves in the dry months of the rainfall given for the site (latitude {1}).", "Without monthly rainfall the tree would stay in leaf all year; with it the dry months decide.", "{0} perd ses feuilles pendant les mois secs des pluies données pour le site (latitude {1}).", "Sans pluies mensuelles l'arbre garderait ses feuilles toute l'année ; avec elles, ce sont les mois secs qui décident.")
	};

	private static Template T(string code, Severity sev, string en, string fixEn, string fr, string fixFr)
	{
		Template t = new Template();
		t.Code = code;
		t.Severity = sev;
		t.En = en;
		t.FixEn = fixEn;
		t.Fr = fr;
		t.FixFr = fixFr;
		return t;
	}

	public static Template Find(string code)
	{
		return Templates.First((Template t) => t.Code == code);
	}

	private static string Fmt(string template, object[] args)
	{
		return string.Format(CultureInfo.InvariantCulture, template, args);
	}

	/// <summary>Builds a message from the table; only the main text carries {n} placeholders.</summary>
	public static Msg Make(string code, string evidence, params object[] args)
	{
		Template t = Find(code);
		return new Msg(code, t.Severity, Fmt(t.En, args), evidence ?? "", t.FixEn);
	}

	private static string N(double v, int d = 1)
	{
		return v.ToString("0." + new string('#', d), CultureInfo.InvariantCulture);
	}

	public static Msg UnknownSpecies(string id)
	{
		return Make("E1380", "", id ?? "");
	}

	public static Msg BadHeight(double h)
	{
		return Make("E1381", "", FM.Finite(h) ? N(h, 3) : "NaN");
	}

	public static Msg BadOutline(string reason)
	{
		return Make("E1382", "", reason);
	}

	public static Msg BadMix(string reason)
	{
		return Make("E1383", "", reason);
	}

	public static Msg TooManyInstances(int n, int max)
	{
		return Make("E1384", "", n.ToString(CultureInfo.InvariantCulture), max.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg NoGround(string what)
	{
		return Make("E1385", "", what);
	}

	public static Msg NotFlora()
	{
		return Make("E1386", "");
	}

	public static Msg BadClimate(string reason)
	{
		return Make("E1387", "", reason);
	}

	public static Msg BadSetting(string path, double v, double lo, double hi)
	{
		return Make("E1388", "", path, N(lo, 3), N(hi, 3), N(v, 3));
	}

	public static Msg NewerFormat(int version)
	{
		return Make("E1389", "", version.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg Unsuitable(TreeSpecies s, string zone)
	{
		return Make("W1390", "zones: " + string.Join(", ", s.Zones), s.NameEn, zone);
	}

	public static Msg HeightUnusual(TreeSpecies s, double h)
	{
		return Make("W1391", "", "height", N(h), N(s.HeightMin), N(s.HeightMax));
	}

	public static Msg TriangleCap(int tris, double actualEdge, double wantedEdge)
	{
		return Make("W1392", "", tris.ToString(CultureInfo.InvariantCulture), N(actualEdge, 2), N(wantedEdge, 2));
	}

	public static Msg CrowdWarning(int n)
	{
		return CrownOverlap(n);
	}

	public static Msg CrownOverlap(int n)
	{
		return Make("W1393", "", n.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg SteepLawn(double percent, double degrees)
	{
		return Make("W1394", "", N(percent, 1), N(degrees, 0));
	}

	public static Msg IrrigationUnneeded()
	{
		return Make("I1404", "");
	}

	public static Msg DryMonths(int months)
	{
		return Make("W1396", "", months.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg Dormant(GrassSpecies g, int months)
	{
		return Make("W1397", "", g.NameEn, g.Season.ToString().ToLowerInvariant(), months.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg MowRange(double mm, double lo, double hi)
	{
		return Make("W1398", "", N(mm, 0), N(lo, 0), N(hi, 0));
	}

	public static Msg BlocksReused(int trees, int defs)
	{
		return Make("I1399", "", trees.ToString(CultureInfo.InvariantCulture), defs.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg SkippedOverlap(int n)
	{
		return Make("I1400", "", n.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg LawnBuilt(double area, int tris, string seed)
	{
		return Make("I1401", "", N(area, 1), tris.ToString(CultureInfo.InvariantCulture), seed);
	}

	public static Msg TreesUpdated(int n)
	{
		return Make("I1402", "", n.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg LawnUpdated(string what)
	{
		return Make("I1403", "", what);
	}

	public static Msg NoLatitude()
	{
		return Make("E1405", "");
	}

	/// <summary>No climate class can be told for the site (E1211): none was given and the world map has no land at the place, or the longitude is not known.</summary>
	public static Msg ClimateUnknown(string zone, double latitude)
	{
		string place = (string.IsNullOrEmpty(zone) ? "no zone" : "zone \"" + zone + "\"") + (FM.Finite(latitude) ? ", latitude " + N(latitude, 2) : ", no latitude");
		return PolicyMessages.E1211(place);
	}

	public static Msg TropicsAllYear(TreeSpecies s, double latitude)
	{
		return Make("I1406", "", s.NameEn, N(latitude, 2));
	}

	public static Msg TropicsDrySeason(TreeSpecies s, double latitude)
	{
		return Make("I1407", "", s.NameEn, N(latitude, 2));
	}

	/// <summary>The catalogue entries (key, English value, French value) for both language files.</summary>
	public static IEnumerable<KeyValuePair<string, KeyValuePair<string, string>>> CatalogEntries()
	{
		foreach (Template t in Templates)
		{
			yield return new KeyValuePair<string, KeyValuePair<string, string>>("msg." + t.Code + ".en", new KeyValuePair<string, string>(t.En, t.En));
			yield return new KeyValuePair<string, KeyValuePair<string, string>>("msg." + t.Code + ".fixen", new KeyValuePair<string, string>(t.FixEn, t.FixEn));
			yield return new KeyValuePair<string, KeyValuePair<string, string>>("msg." + t.Code + ".text", new KeyValuePair<string, string>(t.En, t.Fr));
			yield return new KeyValuePair<string, KeyValuePair<string, string>>("msg." + t.Code + ".fix", new KeyValuePair<string, string>(t.FixEn, t.FixFr));
		}
	}
}

/// <summary>Raised by the flora module for a problem the user can fix; carries the localisable message.</summary>
public static class FloraErrors
{
	public static TerraException Of(Msg m)
	{
		return new TerraException(m);
	}
}
