using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Plants;

/// <summary>Messages of the plants and gardens module, codes 1060 to 1079 (see docs/MESSAGE_CODES.md). The English and French templates here are mirrored in the string catalogues; a test keeps them equal.</summary>
public static class PlantsMessages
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
		T("E1060", Severity.Block, "The plant \"{0}\" is not in the plant list.", "Pick a plant from the list, or type part of its common or Latin name to search.", "La plante « {0} » n'est pas dans la liste des plantes.", "Choisissez une plante dans la liste, ou tapez une partie de son nom courant ou latin pour la chercher."),
		T("E1061", Severity.Block, "The climate cannot be used: {0}.", "Pick a climate class or a hardiness zone from the lists, or give 12 monthly values.", "Le climat est inutilisable : {0}.", "Choisissez une classe climatique ou une zone de rusticité dans les listes, ou donnez 12 valeurs mensuelles."),
		T("E1062", Severity.Block, "The garden bed outline cannot be used: {0}.", "Draw the outline again without crossing lines, as a closed curve with at least 3 corners.", "Le contour du massif est inutilisable : {0}.", "Redessinez le contour sans croiser les lignes, en courbe fermée d'au moins 3 sommets."),
		T("E1063", Severity.Block, "No plants were chosen for the bed.", "Choose at least one plant in the list, or press Suggest to let the program choose plants for the site.", "Aucune plante n'a été choisie pour le massif.", "Choisissez au moins une plante dans la liste, ou appuyez sur Suggérer pour que le programme choisisse des plantes pour le site."),
		T("E1064", Severity.Block, "{0} plants would be created, more than the limit of {1}.", "Plant a smaller area, space the plants wider, or raise the limit in the garden settings.", "{0} plantes seraient créées, au-delà de la limite de {1}.", "Plantez une surface plus petite, espacez davantage les plantes, ou relevez la limite dans les réglages du jardin."),
		T("E1065", Severity.Block, "The setting {0} must be between {1} and {2}; {3} was given.", "Enter a value inside the range.", "Le réglage {0} doit être compris entre {1} et {2} ; {3} a été saisi.", "Saisissez une valeur dans la plage."),
		T("E1066", Severity.Block, "The selected object was not created by the Terrain garden tools.", "Select a garden bed or plant made with TerrainGarden.", "L'objet sélectionné n'a pas été créé par les outils de jardin de Terrain.", "Sélectionnez un massif ou une plante créé avec TerrainGarden."),
		T("E1067", Severity.Block, "There is no terrain surface under the {0}, so nothing can be planted.", "Build the terrain first (Terrain command), or choose an area that is over the terrain.", "Il n'y a pas de surface de terrain sous {0}, donc rien ne peut être planté.", "Construisez d'abord le terrain (commande Terrain), ou choisissez une zone située au-dessus du terrain."),
		T("E1068", Severity.Block, "The garden data was written by a newer version (format {0}) and cannot be read here.", "Update Terrain Builder, or recreate the garden.", "Les données du jardin ont été écrites par une version plus récente (format {0}) et ne peuvent pas être lues ici.", "Mettez Terrain Builder à jour, ou recréez le jardin."),
		T("W1069", Severity.Warn, "{0} is not hardy here: the site is in hardiness zone {1} and the plant needs zone {2} or warmer.", "It may die in a cold winter. Choose a hardier plant, plan winter protection, or plant it in a pot that can be moved indoors.", "{0} n'est pas rustique ici : le site est en zone de rusticité {1} et la plante demande la zone {2} ou plus chaude.", "Elle peut mourir lors d'un hiver froid. Choisissez une plante plus rustique, prévoyez une protection hivernale, ou plantez-la en pot déplaçable à l'abri."),
		T("W1070", Severity.Warn, "{0} is reported as invasive in {1}.", "It can escape from gardens and harm wild areas. Choose a native plant instead and check the local invasive-species list.", "{0} est signalée comme envahissante dans la région : {1}.", "Elle peut s'échapper des jardins et nuire aux milieux naturels. Choisissez plutôt une plante indigène et consultez la liste locale des espèces envahissantes."),
		T("W1071", Severity.Warn, "{0} needs watering here: the site gets {1} mm of rain a year and the plant wants about {2} mm.", "Plan irrigation for the dry months (see the schedule), or choose a drought-tolerant plant.", "{0} demande de l'arrosage ici : le site reçoit {1} mm de pluie par an et la plante en veut environ {2} mm.", "Prévoyez un arrosage pour les mois secs (voir le calendrier), ou choisissez une plante résistante à la sécheresse."),
		T("W1072", Severity.Warn, "{0} and {1} are better kept apart ({2}).", "Traditional companion advice is often anecdotal; separate them if you can or accept the risk.", "{0} et {1} sont à éviter côte à côte ({2}).", "Les conseils traditionnels d'association sont souvent anecdotiques ; séparez-les si possible ou acceptez le risque."),
		T("W1073", Severity.Warn, "The planting has little variety: {0} species of {1} plants.", "A mix of several plants and families copes better with pests, disease and weather. Add more kinds.", "La plantation est peu variée : {0} espèces pour {1} plantes.", "Un mélange de plusieurs plantes et familles résiste mieux aux ravageurs, aux maladies et aux intempéries. Ajoutez d'autres sortes."),
		T("W1074", Severity.Warn, "{0} grows to about {1} m, taller than the {2} m allowed.", "Choose a smaller plant or raise the height limit.", "{0} atteint environ {1} m, plus que les {2} m autorisés.", "Choisissez une plante plus petite ou relevez la limite de hauteur."),
		T("W1075", Severity.Warn, "{0} is toxic if eaten.", "Choose another plant where children or pets play.", "{0} est toxique si elle est mangée.", "Choisissez une autre plante là où jouent des enfants ou des animaux."),
		T("W1076", Severity.Warn, "{0} is not native to {1}.", "It was kept because you chose it; for a native-only garden choose from the plants marked native.", "{0} n'est pas indigène de la région : {1}.", "Elle a été conservée parce que vous l'avez choisie ; pour un jardin d'indigènes, choisissez parmi les plantes marquées indigènes."),
		T("I1077", Severity.Info, "{0} plants of {1} kinds were placed in the bed using {2} shared block definitions.", "Each block is stored once in the document; editing a block changes every plant that uses it.", "{0} plantes de {1} sortes ont été placées dans le massif avec {2} définitions de blocs partagées.", "Chaque bloc n'est stocké qu'une fois dans le document ; modifier un bloc change toutes les plantes qui l'utilisent."),
		T("I1078", Severity.Info, "The garden calendar has {0} tasks for {1} plants.", "Open it from the dialog, or save it as a spreadsheet or calendar file.", "Le calendrier du jardin compte {0} tâches pour {1} plantes.", "Ouvrez-le depuis la boîte de dialogue, ou enregistrez-le en fichier tableur ou calendrier."),
		T("E1340", Severity.Block, "The latitude of the site is not known.", "Give the latitude of the site, or name its climate class: no place is assumed.", "La latitude du site n'est pas connue.", "Donnez la latitude du site, ou nommez sa classe climatique : aucun lieu n'est supposé."),
		T("I1079", Severity.Info, "The climate was assumed from the position: class {0}, hardiness zone {1} (an estimate from the class: it can be two zones off), region {2}.", "Check them in the dialog; change them if the place is a micro-climate (a sheltered courtyard, a high valley).", "Le climat a été supposé d'après la position : classe {0}, zone de rusticité {1} (une estimation d'après la classe : elle peut se tromper de deux zones), région {2}.", "Vérifiez-les dans la boîte de dialogue ; modifiez-les si le lieu a un microclimat (cour abritée, haute vallée).")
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

	private static string N(double v, int d = 1)
	{
		return v.ToString("0." + new string('#', d), CultureInfo.InvariantCulture);
	}

	private static Msg Make(string code, string evidence, params object[] args)
	{
		Template t = Find(code);
		return new Msg(code, t.Severity, string.Format(CultureInfo.InvariantCulture, t.En, args), evidence ?? "", t.FixEn);
	}

	public static Msg UnknownPlant(string id)
	{
		return Make("E1060", "", id ?? "");
	}

	public static Msg BadClimate(string reason)
	{
		return Make("E1061", "", reason);
	}

	public static Msg BadBed(string reason)
	{
		return Make("E1062", "", reason);
	}

	public static Msg EmptyPalette()
	{
		return Make("E1063", "");
	}

	public static Msg TooManyPlants(int n, int max)
	{
		return Make("E1064", "", n.ToString(CultureInfo.InvariantCulture), max.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg BadSetting(string path, double v, double lo, double hi)
	{
		return Make("E1065", "", path, N(lo, 3), N(hi, 3), double.IsNaN(v) ? "NaN" : N(v, 3));
	}

	public static Msg NotGarden()
	{
		return Make("E1066", "");
	}

	public static Msg NoGround(string what)
	{
		return Make("E1067", "", what);
	}

	public static Msg NewerFormat(int version)
	{
		return Make("E1068", "", version.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg NotHardy(PlantSpecies s, int zone)
	{
		return Make("W1069", "hardiness zones " + s.ZoneMin.ToString(CultureInfo.InvariantCulture) + " to " + s.ZoneMax.ToString(CultureInfo.InvariantCulture), s.NameEn, zone.ToString(CultureInfo.InvariantCulture), s.ZoneMin.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg Invasive(PlantSpecies s, string regionName)
	{
		return Make("W1070", "", s.NameEn, regionName);
	}

	public static Msg NeedsWater(PlantSpecies s, double rainMm, double needMm)
	{
		return Make("W1071", "", s.NameEn, N(rainMm, 0), N(needMm, 0));
	}

	public static Msg CompanionConflict(PlantSpecies a, PlantSpecies b, string why)
	{
		return Make("W1072", "", a.NameEn, b.NameEn, why);
	}

	public static Msg LowVariety(int species, int plants)
	{
		return Make("W1073", "", species.ToString(CultureInfo.InvariantCulture), plants.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg TooTall(PlantSpecies s, double height, double limit)
	{
		return Make("W1074", "", s.NameEn, N(height, 1), N(limit, 1));
	}

	public static Msg Toxic(PlantSpecies s)
	{
		return Make("W1075", "", s.NameEn);
	}

	public static Msg NotNative(PlantSpecies s, string regionName)
	{
		return Make("W1076", "", s.NameEn, regionName);
	}

	public static Msg Placed(int plants, int kinds, int blocks, string evidence = "")
	{
		return Make("I1077", evidence, plants.ToString(CultureInfo.InvariantCulture), kinds.ToString(CultureInfo.InvariantCulture), blocks.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg CalendarReady(int tasks, int plants)
	{
		return Make("I1078", "", tasks.ToString(CultureInfo.InvariantCulture), plants.ToString(CultureInfo.InvariantCulture));
	}

	public static Msg NoLatitude()
	{
		return Make("E1340", "");
	}

	public static Msg ClimateAssumed(string koppen, int zone, string region)
	{
		return Make("I1079", "", koppen, zone.ToString(CultureInfo.InvariantCulture), region);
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

/// <summary>Raised by the plants module for a problem the user can fix; carries the localisable message.</summary>
public static class PlantsErrors
{
	public static TerraException Of(Msg m)
	{
		return new TerraException(m);
	}
}
