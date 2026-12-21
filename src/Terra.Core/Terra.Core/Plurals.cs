using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Core;

/// <summary>
/// Settles the "(s)" (or "(x)", as in "matériau(x)") of a sentence once its numbers are known: "3 file(s)" becomes "3 files", "1 file(s)" becomes "1 file".
/// Each "(s)" follows the nearest number before it in the same text (English: only 1 is singular; French: 0 and 1, and anything under 2, are singular).
/// A text with no number before the mark gets the plural. Nothing else in the text changes.
/// A verb or an adjective that changes with the count is written as <c>[[singular|plural]]</c> ("{0} bâtiment(s) [[n'a|n'ont]] pas pu ..."): the same rule picks the left or the right word.
/// </summary>
public static class Plurals
{
	private static readonly Regex Mark = new Regex("\\((s|x)\\)|\\[\\[([^\\]|]*)\\|([^\\]]*)\\]\\]", RegexOptions.CultureInvariant);

	private static readonly Regex Number = new Regex("\\d+(?:[.,]\\d+)*", RegexOptions.CultureInvariant);

	public static bool HasMark(string text)
	{
		return text != null && (text.IndexOf("(s)", System.StringComparison.Ordinal) >= 0 || text.IndexOf("(x)", System.StringComparison.Ordinal) >= 0 || text.IndexOf("[[", System.StringComparison.Ordinal) >= 0);
	}

	public static string Resolve(string text, bool french)
	{
		if (french)
		{
			text = AgreeFrench(text);
		}
		if (!HasMark(text))
		{
			return text;
		}
		StringBuilder sb = new StringBuilder();
		int last = 0;
		foreach (Match m in Mark.Matches(text))
		{
			sb.Append(text, last, m.Index - last);
			bool singular = IsSingular(text, m.Index, french);
			if (m.Groups[2].Success)
			{
				sb.Append(singular ? m.Groups[2].Value : m.Groups[3].Value);
			}
			else if (!singular)
			{
				sb.Append(m.Groups[1].Value);
			}
			last = m.Index + m.Length;
		}
		sb.Append(text, last, text.Length - last);
		return sb.ToString();
	}

	/// <summary>
	/// The nouns that French texts of the product count (plural to singular), and the participles and adjectives that follow such a noun: "1 fichiers" becomes "1 fichier", "0 dalles" "0 dalle", "1 fichiers re-hachés" "1 fichier re-haché" (QC12-14).
	/// French counts 0 and 1 as singular. Only a whole number 0 or 1 that stands alone is taken: "0,28 points/m2", "10 fichiers" and "21 dalles" are left as they are.
	/// </summary>
	private static readonly Dictionary<string, string> FrNouns = new Dictionary<string, string>(System.StringComparer.Ordinal)
	{
		["fichiers"] = "fichier", ["dalles"] = "dalle", ["nœuds"] = "nœud", ["noeuds"] = "noeud", ["faces"] = "face", ["triangles"] = "triangle", ["points"] = "point", ["sommets"] = "sommet",
		["plantes"] = "plante", ["figures"] = "figure", ["arbres"] = "arbre", ["pixels"] = "pixel", ["degrés"] = "degré", ["mètres"] = "mètre", ["jours"] = "jour", ["minutes"] = "minute",
		["litres"] = "litre", ["images"] = "image", ["objets"] = "objet", ["définitions"] = "définition", ["personnes"] = "personne", ["cellules"] = "cellule", ["échantillons"] = "échantillon",
		["ans"] = "an", ["sortes"] = "sorte", ["tâches"] = "tâche", ["photos"] = "photo", ["lignes"] = "ligne", ["positions"] = "position", ["blocs"] = "bloc", ["zones"] = "zone",
		["espèces"] = "espèce", ["fournisseurs"] = "fournisseur", ["hôtes"] = "hôte", ["grilles"] = "grille", ["systèmes"] = "système", ["impulsions"] = "impulsion", ["octets"] = "octet",
		["entrées"] = "entrée", ["garanties"] = "garantie", ["classes"] = "classe", ["tuiles"] = "tuile", ["bâtiments"] = "bâtiment", ["sources"] = "source", ["couches"] = "couche",
		["courbes"] = "courbe", ["valeurs"] = "valeur", ["étapes"] = "étape", ["calques"] = "calque", ["sections"] = "section", ["coupes"] = "coupe", ["massifs"] = "massif", ["pelouses"] = "pelouse",
		["avertissements"] = "avertissement", ["erreurs"] = "erreur", ["problèmes"] = "problème", ["remarques"] = "remarque", ["contrôles"] = "contrôle", ["mesures"] = "mesure", ["copies"] = "copie",
		["maillages"] = "maillage", ["surfaces"] = "surface", ["bords"] = "bord", ["arêtes"] = "arête", ["boucles"] = "boucle", ["régions"] = "région", ["pays"] = "pays", ["mois"] = "mois"
	};

	private static readonly Dictionary<string, string> FrFollowers = new Dictionary<string, string>(System.StringComparer.Ordinal)
	{
		["carrés"] = "carré", ["cubes"] = "cube", ["placées"] = "placée", ["estimées"] = "estimée", ["modifiés"] = "modifié", ["plantés"] = "planté", ["écrits"] = "écrit", ["utilisables"] = "utilisable",
		["adaptées"] = "adaptée", ["échantillonnés"] = "échantillonné", ["comprises"] = "comprise", ["conservés"] = "conservé", ["requises"] = "requise", ["couverts"] = "couvert", ["isolés"] = "isolé",
		["re-hachés"] = "re-haché", ["ignorées"] = "ignorée", ["marqués"] = "marqué", ["enregistrées"] = "enregistrée", ["enregistrés"] = "enregistré", ["dernières"] = "dernière", ["différentes"] = "différente",
		["manquants"] = "manquant", ["manquantes"] = "manquante", ["trouvés"] = "trouvé", ["trouvées"] = "trouvée", ["lus"] = "lu", ["lues"] = "lue", ["ajoutés"] = "ajouté", ["ajoutées"] = "ajoutée",
		["créés"] = "créé", ["créées"] = "créée", ["supprimés"] = "supprimé", ["supprimées"] = "supprimée", ["valides"] = "valide", ["vides"] = "vide", ["fusionnés"] = "fusionné", ["fusionnées"] = "fusionnée",
		["remplis"] = "rempli", ["remplies"] = "remplie", ["reconstruits"] = "reconstruit", ["reconstruites"] = "reconstruite", ["déplacés"] = "déplacé", ["déplacées"] = "déplacée", ["importés"] = "importé"
	};

	private static readonly Regex FrCount = new Regex("(?<![\\p{L}\\d.,:/_#-])([01])([ \u00a0\u202f])(\\p{L}[\\p{L}'\u2019-]*)(?:([ \u00a0\u202f])(\\p{L}[\\p{L}'\u2019-]*))?(?![\\d.,]\\d)", RegexOptions.CultureInvariant);

	/// <summary>Puts the noun (and the participle after it) of a French count into the singular after a lone 0 or 1; every other text is returned unchanged.</summary>
	public static string AgreeFrench(string text)
	{
		if (string.IsNullOrEmpty(text) || text.IndexOf('0') < 0 && text.IndexOf('1') < 0)
		{
			return text;
		}
		return FrCount.Replace(text, delegate(Match m)
		{
			string noun = m.Groups[3].Value;
			if (!FrNouns.TryGetValue(noun, out string one) && !FrNouns.TryGetValue(noun.ToLowerInvariant(), out one))
			{
				return m.Value;
			}
			string result = m.Groups[1].Value + m.Groups[2].Value + (char.IsUpper(noun[0]) ? char.ToUpperInvariant(one[0]) + one.Substring(1) : one);
			if (m.Groups[5].Success)
			{
				string next = m.Groups[5].Value;
				result += m.Groups[4].Value + (FrFollowers.TryGetValue(next, out string nextOne) ? nextOne : next);
			}
			return result;
		});
	}

	private static bool IsSingular(string text, int before, bool french)
	{
		Match found = null;
		foreach (Match n in Number.Matches(text.Substring(0, before)))
		{
			found = n;
		}
		if (found == null)
		{
			return false;
		}
		string token = found.Value;
		// "1,234" and "1.234" with three digits after the separator are thousands, never a fraction
		Match frac = Regex.Match(token, "^(\\d+)[.,](\\d{1,2})$", RegexOptions.CultureInvariant);
		if (frac.Success)
		{
			double v;
			if (double.TryParse(frac.Groups[1].Value + "." + frac.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
			{
				return french ? v < 2.0 : v == 1.0;
			}
		}
		if (token == "1")
		{
			return true;
		}
		return french && token == "0";
	}
}
