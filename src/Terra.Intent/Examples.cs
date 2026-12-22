using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Intent;

/// <summary>An example phrase for the window, in both languages, with the operation it must produce and the country its place belongs to.</summary>
public sealed class ExampleSpec
{
	public string Operation = "";

	public string En = "";

	public string Fr = "";

	/// <summary>ISO 3166 code of the country of the place named in the example (empty when none).</summary>
	public string Country = "";

	/// <summary>The selection the example needs: none, person, tree, lawn, building, fence ...</summary>
	public string Needs = "none";

	public ExampleSpec(string op, string en, string fr, string country = "", string needs = "none")
	{
		Operation = op;
		En = en;
		Fr = fr;
		Country = country;
		Needs = needs;
	}

	public string Get(Lang l) => l == Lang.Fr ? Fr : En;
}

/// <summary>The examples the window rotates through. They name places in many countries so that no place looks like the default.</summary>
public static class Examples
{
	public static readonly IReadOnlyList<ExampleSpec> All = new[]
	{
		new ExampleSpec("sun.set", "set the sun to 5.30 pm on June 21", "mets le soleil à 17 h 30 le 21 juin"),
		new ExampleSpec("sun.query", "when does the sun set in Valparaiso, Chile on December 21", "quand le soleil se couche-t-il à Valparaiso, Chili le 21 décembre", "CL"),
		new ExampleSpec("sun.query", "what time is sunrise in Nairobi, Kenya on June 21", "à quelle heure est le lever du soleil à Nairobi, Kenya le 21 juin", "KE"),
		new ExampleSpec("sun.study", "sun hours on the winter solstice in Bern, Switzerland", "heures d'ensoleillement au solstice d'hiver à Berne, Suisse", "CH"),
		new ExampleSpec("sun.series", "light series for 21 June in Kyoto, Japan", "série de lumière pour le 21 juin à Kyoto, Japon", "JP"),
		new ExampleSpec("sun.study", "shadows at the March equinox in Austin, TX", "ombres à l'équinoxe de mars à Austin, TX", "US"),
		new ExampleSpec("place.locate", "go to Utrecht, Netherlands", "va à Utrecht, Pays-Bas", "NL"),
		new ExampleSpec("place.locate", "locate Cusco, Peru", "localise Cusco, Pérou", "PE"),
		new ExampleSpec("place.providers", "what data is available for Perth, Australia", "quelles données existent pour Perth, Australie", "AU"),
		new ExampleSpec("place.locate", "zoom to 47.37, 8.54", "zoome sur 47,37 ; 8,54", "CH"),
		new ExampleSpec("figure.add_person", "add a woman of 35 walking", "ajoute une femme de 35 ans qui marche"),
		new ExampleSpec("figure.add_person", "put a 6 ft tall man in a red jacket", "mets un homme de 1,80 m avec une veste rouge"),
		new ExampleSpec("figure.add_animal", "add two horses grazing", "ajoute deux chevaux qui broutent"),
		new ExampleSpec("figure.add_crowd", "add a crowd of 200 people", "ajoute une foule de 200 personnes"),
		new ExampleSpec("figure.edit", "make him 2 years older", "rends-le 2 ans plus vieux", "", "person"),
		new ExampleSpec("figure.edit", "make the person 20 percent taller", "rends la personne 20 % plus grande", "", "person"),
		new ExampleSpec("flora.add_tree", "plant 20 olive trees in a row", "plante 20 oliviers en ligne"),
		new ExampleSpec("flora.add_tree", "plant a 12 m English oak", "plante un chêne pédonculé de 12 m"),
		new ExampleSpec("flora.add_tree", "plant three jacarandas", "plante trois jacarandas"),
		new ExampleSpec("flora.add_lawn", "make a lawn mowed to 30 mm", "fais une pelouse tondue à 30 mm"),
		new ExampleSpec("flora.edit_tree", "make the tree 3 m taller", "rends l'arbre 3 m plus haut", "", "tree"),
		new ExampleSpec("flora.edit_lawn", "irrigate the lawn with drip irrigation", "arrose la pelouse au goutte à goutte", "", "lawn"),
		new ExampleSpec("city.edit", "make the selected building 3 m taller", "rends le bâtiment sélectionné 3 m plus haut", "", "building"),
		new ExampleSpec("city.edit", "change the roof to hip", "change le toit en croupe", "", "building"),
		new ExampleSpec("city.export", "export the city as CityJSON", "exporte la ville en CityJSON"),
		new ExampleSpec("geom.rotate_to_peers", "rotate the selected part to line up with the other parts of the fence", "tourne la pièce sélectionnée pour l'aligner avec les autres pièces de la clôture", "", "fence"),
		new ExampleSpec("geom.rotate", "rotate it 45 degrees clockwise", "tourne-la de 45 degrés dans le sens horaire", "", "fence"),
		new ExampleSpec("material.apply", "make the selected wall red brick", "mets le mur sélectionné en brique rouge", "", "wall"),
		new ExampleSpec("sky.set", "golden hour", "heure dorée"),
		new ExampleSpec("meta.help", "what can you do", "que sais-tu faire")
	};

	/// <summary>The countries named in the examples, so that a test can check that the list does not favour one.</summary>
	public static IEnumerable<string> Countries => All.Select(e => e.Country).Where(c => c.Length > 0).Distinct();

	public static ExampleSpec At(int index) => All[((index % All.Count) + All.Count) % All.Count];

	/// <summary>The next example after the one shown, skipping those that need a selection the document does not have.</summary>
	public static ExampleSpec Next(ref int index, IEnumerable<SceneKind> selected)
	{
		HashSet<SceneKind> have = new HashSet<SceneKind>(selected);
		for (int tries = 0; tries < All.Count; tries++)
		{
			index = (index + 1) % All.Count;
			ExampleSpec e = All[index];
			if (e.Needs == "none" || Needed(e.Needs, have))
			{
				return e;
			}
		}
		return All[index];
	}

	private static bool Needed(string needs, HashSet<SceneKind> have)
	{
		switch (needs)
		{
		case "person":
			return have.Contains(SceneKind.Person);
		case "tree":
			return have.Contains(SceneKind.Tree);
		case "lawn":
			return have.Contains(SceneKind.Lawn);
		case "building":
			return have.Contains(SceneKind.Building);
		case "wall":
			return have.Contains(SceneKind.Wall) || have.Contains(SceneKind.Roof);
		case "fence":
			return have.Contains(SceneKind.Part);
		default:
			return true;
		}
	}
}
