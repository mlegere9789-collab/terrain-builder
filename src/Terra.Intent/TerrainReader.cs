using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

/// <summary>Reads the values of the terrain operations from a clause, and takes the words it used so that they do not count as unexplained.</summary>
internal static class TerrainReader
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>The word or the number-and-letters word ("3mf", "4k") at a token: a number written right against letters is one word.</summary>
	public static string Glued(Clause c, int i, out int last)
	{
		last = i;
		Tok t = c.Toks[i];
		if (t.Kind == TokKind.Word)
		{
			return t.Fold;
		}
		if (t.Kind == TokKind.Number && !t.Num.HasDecimals && i + 1 < c.Toks.Count && c.Toks[i + 1].Kind == TokKind.Word && c.Toks[i + 1].Start == t.End && !c.Toks[i + 1].Joined)
		{
			last = i + 1;
			return t.Raw + c.Toks[i + 1].Fold;
		}
		return "";
	}

	public static string Format(Clause c, out int first, out int last)
	{
		first = last = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			string w = Glued(c, i, out int end);
			string f = null;
			switch (w)
			{
			case "obj": f = "obj"; break;
			case "stl": case "stla": f = "stl"; break;
			case "ply": f = "ply"; break;
			case "3mf": f = "3mf"; break;
			case "fbx": f = "fbx"; break;
			case "dxf": f = "dxf"; break;
			case "step": case "stp": f = "step"; break;
			case "iges": case "igs": f = "iges"; break;
			case "geotiff": case "tiff": case "geotif": f = "geotiff"; break;
			case "geojson": f = "geojson"; break;
			case "3dm": f = "3dm"; break;
			case "dwg": f = "dwg"; break;
			}
			if (f != null)
			{
				first = i;
				last = end;
				return f;
			}
		}
		if (c.HasPhrase("rhino file") || c.HasPhrase("fichier rhino"))
		{
			first = last = Math.Max(0, c.FindPhrase("rhino file") >= 0 ? c.FindPhrase("rhino file") : c.FindPhrase("fichier rhino"));
			return "3dm";
		}
		return null;
	}

	private static void Use(Clause c, Quantity q)
	{
		c.Consume(q.First, q.Last);
	}

	public static void BuildSlots(Clause c, IntentCall call)
	{
		// closed solid or surface only
		bool only = c.Has("only", "seulement", "seule", "uniquement", "just") || c.HasPhrase("top surface") || c.HasPhrase("surface du dessus");
		bool solidWord = c.Has("solid", "solide", "plein", "pleine", "block", "bloc", "watertight", "etanche");
		bool surfaceWord = c.Has("surface");
		if (surfaceWord && only || c.HasPhrase("without base") || c.HasPhrase("without a base") || c.HasPhrase("sans socle") || c.HasPhrase("sans base") || c.Has("shell") && false)
		{
			call.Set("solid", "false");
			c.ConsumeWords("only", "seulement", "seule", "uniquement", "just", "without", "sans", "base", "socle", "top", "du", "dessus");
		}
		else if (solidWord && !(c.Has("without", "sans") && c.Has("solid", "solide", "block", "bloc")))
		{
			call.Set("solid", "true");
			c.ConsumeWords("base", "socle", "plein", "pleine", "closed", "ferme", "watertight", "etanche", "with", "avec");
		}
		// "with a 50 cm base": the depth of the solid under the lowest point of the terrain (QC-8 dev set)
		int baseAt = c.IndexOfWord("base", "socle");
		if (baseAt >= 0 && !call.Has("baseDepth") && !c.HasPhrase("without base") && !c.HasPhrase("sans base") && !c.HasPhrase("sans socle"))
		{
			foreach (Quantity bq in c.Quantities.Where(x => x.Kind == UnitKind.Length && !x.Negative && !c.Consumed.Contains(x.First) && (Math.Abs(x.Last - baseAt) <= 3 || Math.Abs(x.First - baseAt) <= 3)))
			{
				if (bq.Si > 0.0 && bq.Si <= 100000.0)
				{
					call.Set("baseDepth", bq.Si);
					Use(c, bq);
					c.ConsumeWords("base", "socle", "a", "an", "with", "avec", "of", "de", "d", "thick", "thickness", "epaisseur", "depth", "profondeur", "une", "un", "deep");
					if (!call.Has("solid"))
					{
						call.Set("solid", "true");
					}
				}
				break;
			}
		}
		// exaggeration
		int cue = c.IndexOfWord("exaggeration", "exageration", "exaggerate", "exagere", "exagerer", "exaggerated", "exageree");
		if (cue < 0 && c.HasPhrase("vertical scale"))
		{
			cue = c.FindPhrase("vertical scale");
		}
		if (cue < 0 && c.HasPhrase("echelle verticale"))
		{
			cue = c.FindPhrase("echelle verticale");
		}
		if (cue >= 0)
		{
			Quantity q = TW.PlainNumber(c, cue - 1);
			if (q != null)
			{
				call.Set("exaggeration", q.Negative ? q.Value : q.Value);
				Use(c, q);
				c.ConsumeWords("exaggeration", "exageration", "exaggerate", "exagere", "exagerer", "exaggerated", "exageree", "vertical", "verticale", "scale", "echelle", "times", "fois", "x");
			}
		}
		// error bound
		if (c.Has("within", "accuracy", "accurate", "accurately", "precise", "precision", "precis", "tolerance", "pres", "error", "erreur") || c.HasPhrase("moins de") || c.HasPhrase("a pres"))
		{
			if (TW.Length(c, out Quantity e))
			{
				call.Set("error", e.Si);
				Use(c, e);
				c.ConsumeWords("within", "accuracy", "accurate", "accurately", "precise", "precis", "precision", "tolerance", "pres", "error", "erreur", "moins", "to", "a", "de", "of");
			}
		}
		// surface method
		if (c.HasPhrase("every data point") || c.HasPhrase("every point") || c.HasPhrase("all the points") || c.HasPhrase("all points") || c.HasPhrase("tous les points") || c.HasPhrase("chaque point") || c.HasPhrase("exact grid") || c.HasPhrase("grille exacte") || c.Has("exact", "exactly", "exacte", "exactement"))
		{
			call.Set("surface", "exact");
			c.ConsumeWords("every", "each", "data", "point", "points", "all", "tous", "chaque", "donnees", "grid", "grille", "exact", "exactly", "exacte", "exactement", "using", "utilisant", "with", "avec");
		}
		else if (c.Has("adaptive", "adaptatif", "adaptative", "simplified", "simplifie", "simplifiee"))
		{
			call.Set("surface", "adaptive");
			c.ConsumeWords("adaptive", "adaptatif", "adaptative", "simplified", "simplifie", "simplifiee", "using", "with", "avec");
		}
	}

	/// <summary>The contour interval: a length after "every", "interval", "spacing" ... ; a plain number there is taken as metres and said so.</summary>
	public static Question Interval(Clause c, IntentCall call)
	{
		int cue = c.IndexOfWord("every", "each", "interval", "intervals", "intervalle", "intervalles", "equidistance", "spacing", "apart", "chaque", "pas", "tous", "toutes", "step");
		if (cue < 0)
		{
			cue = c.FindPhrase("tous les");
		}
		Quantity q = null;
		if (TW.Length(c, out Quantity len))
		{
			q = len;
			call.Set("interval", len.Si);
		}
		else if (cue >= 0)
		{
			Quantity plain = TW.PlainNumber(c, cue);
			if (plain != null)
			{
				q = plain;
				call.Set("interval", plain.Value);
				call.Assumptions.Add(OpHelp.B("No unit was given: " + OpHelp.Format(plain.Value) + " is taken as metres.", "Aucune unité n'est donnée : " + OpHelp.Format(plain.Value) + " est pris en mètres."));
			}
		}
		if (q != null)
		{
			Use(c, q);
		}
		return null;
	}

	/// <summary>Which of the six settings of the terrain a clause names; the token range of the words that name it.</summary>
	public static string SettingOf(Clause c, out int first, out int last)
	{
		first = last = -1;
		int i;
		if ((i = c.IndexOfWord("exaggeration", "exageration", "exaggerate", "exagerer", "exagere")) >= 0 || (i = c.FindPhrase("vertical scale")) >= 0 || (i = c.FindPhrase("echelle verticale")) >= 0)
		{
			first = last = i;
			return "exaggeration";
		}
		bool contour = c.Has("contour", "contours", "courbes", "courbe", "isolines", "isolignes");
		if (contour && c.Has("interval", "intervals", "intervalle", "equidistance", "spacing", "step", "pas") || c.Has("equidistance"))
		{
			first = last = c.IndexOfWord("interval", "intervals", "intervalle", "equidistance", "spacing", "step", "pas");
			return "contour-interval";
		}
		if ((i = c.IndexOfWord("accuracy", "tolerance", "precision", "error", "erreur")) >= 0)
		{
			first = last = i;
			return "accuracy";
		}
		bool baseNoun = c.Has("base", "socle", "underside", "dessous", "bottom", "fond");
		string baseKind = BaseKind(c);
		if (baseNoun && baseKind != null || baseKind != null && c.Has("shell", "coque", "plinth", "plinthe", "stepped", "gradins", "terraces", "terrasses"))
		{
			first = last = Math.Max(0, c.IndexOfWord("base", "socle", "underside", "dessous", "bottom", "fond", "shell", "coque", "plinth", "plinthe", "stepped", "gradins"));
			return "base";
		}
		if ((i = c.IndexOfWord("solid", "solide", "block", "bloc")) >= 0)
		{
			first = last = i;
			return "solid";
		}
		if ((c.Has("exact", "exacte", "adaptive", "adaptatif", "adaptative")) && c.Has("grid", "grille", "tin", "mode", "method", "methode", "surface"))
		{
			first = last = c.IndexOfWord("exact", "exacte", "adaptive", "adaptatif", "adaptative");
			return "surface";
		}
		return null;
	}

	private static string BaseKind(Clause c)
	{
		if (c.Has("shell", "coque", "hollow", "evide", "creux"))
		{
			return "Shell";
		}
		if (c.Has("plinth", "plinthe", "rebord"))
		{
			return "Plinth";
		}
		if (c.Has("stepped", "gradins", "terraces", "terrasses", "terrace"))
		{
			return "Stepped";
		}
		if (c.Has("flat", "plat", "plate", "plane"))
		{
			return "Flat";
		}
		return null;
	}

	private static Question BadValue(string id, string en, string fr)
	{
		Question q = Questions.Missing(id, en, fr);
		q.FreeSlot = "value";
		return q;
	}

	/// <summary>The value of the setting; a question when it is missing or cannot be used. The words and numbers it used are taken.</summary>
	public static Question SettingValue(Clause c, string setting, IntentCall call, int after)
	{
		switch (setting)
		{
		case "exaggeration":
		{
			Quantity q = TW.PlainNumber(c, -1);
			if (q == null)
			{
				return BadValue("which-value", "Which exaggeration? For example 2 doubles every height.", "Quelle exagération ? Par exemple 2 double toutes les hauteurs.");
			}
			Use(c, q);
			if (q.Negative || q.IsRange || q.Value <= 0)
			{
				return BadValue("bad-value", "\"" + q.Text + "\" cannot be an exaggeration. Give a number above zero, for example 2.", "« " + q.Text + " » ne peut pas être une exagération. Donnez un nombre supérieur à zéro, par exemple 2.");
			}
			call.Set("value", q.Value);
			return null;
		}
		case "contour-interval":
		case "accuracy":
		{
			string what = setting == "accuracy" ? "accuracy" : "contour interval";
			string whatFr = setting == "accuracy" ? "précision" : "équidistance";
			Quantity q = c.Quantities.FirstOrDefault(x => x.Kind == UnitKind.Length && !c.Consumed.Contains(x.First));
			if (q == null)
			{
				q = TW.PlainNumber(c, -1);
				if (q != null)
				{
					call.Assumptions.Add(OpHelp.B("No unit was given: " + OpHelp.Format(q.Value) + " is taken as metres.", "Aucune unité n'est donnée : " + OpHelp.Format(q.Value) + " est pris en mètres."));
				}
			}
			if (q == null)
			{
				return BadValue("which-value", "Which " + what + "? For example 5 m.", "Quelle " + whatFr + " ? Par exemple 5 m.");
			}
			Use(c, q);
			double metres = q.Kind == UnitKind.Length ? q.Si : q.Value;
			if (q.Negative || q.IsRange || metres < 0 || setting == "contour-interval" && metres <= 0)
			{
				return BadValue("bad-value", "\"" + q.Text + "\" cannot be used for the " + what + ". Give a length above zero, for example 5 m.", "« " + q.Text + " » est inutilisable pour la " + whatFr + ". Donnez une longueur supérieure à zéro, par exemple 5 m.");
			}
			call.Set("value", metres);
			return null;
		}
		case "solid":
		{
			bool on = c.Has("on", "enable", "enabled", "active", "activate", "activer", "yes", "oui", "with", "avec", "allume", "allumer", "plein", "pleine") || c.HasPhrase("turn on") || c.HasPhrase("switch on");
			bool off = c.Has("off", "disable", "disabled", "desactive", "desactiver", "deactivate", "without", "sans", "no", "non", "eteins", "eteindre") || c.HasPhrase("turn off") || c.HasPhrase("switch off");
			if (on == off)
			{
				return BadValue("which-value", "On or off? Say for example \"turn the solid on\" or \"turn the solid off\".", "Activé ou désactivé ? Dites par exemple « active le solide » ou « désactive le solide ».");
			}
			call.Set("value", on ? "true" : "false");
			c.ConsumeWords("on", "off", "enable", "enabled", "disable", "disabled", "yes", "oui", "no", "non");
			return null;
		}
		case "base":
		{
			string kind = BaseKind(c);
			if (kind == null)
			{
				return BadValue("which-value", "Which base: flat, shell, plinth or stepped?", "Quelle base : plate, en coque, en socle ou en gradins ?");
			}
			call.Set("value", kind);
			c.ConsumeWords("flat", "plat", "plate", "plane", "shell", "coque", "hollow", "evide", "creux", "plinth", "plinthe", "rebord", "stepped", "gradins", "terraces", "terrasses", "terrace", "en");
			return null;
		}
		case "surface":
		{
			bool exact = c.Has("exact", "exacte", "exactement");
			bool adaptive = c.Has("adaptive", "adaptatif", "adaptative");
			if (exact == adaptive)
			{
				return BadValue("which-value", "Exact grid or adaptive?", "Grille exacte ou adaptatif ?");
			}
			call.Set("value", exact ? "ExactGrid" : "AdaptiveTin");
			c.ConsumeWords("exact", "exacte", "exactement", "adaptive", "adaptatif", "adaptative", "grid", "grille", "tin");
			return null;
		}
		}
		return null;
	}

	private sealed class GroupWords
	{
		public string Group = "";

		public string[] Words = new string[0];

		public string[] Phrases = new string[0];
	}

	private static readonly GroupWords[] Words =
	{
		new GroupWords { Group = "labels", Words = new[] { "label", "labels", "etiquette", "etiquettes" } },
		new GroupWords { Group = "spot-heights", Words = new[] { "cotes", "cote" }, Phrases = new[] { "spot heights", "spot height", "points cotes", "cotes altimetriques", "point cote" } },
		new GroupWords { Group = "contours", Words = new[] { "contour", "contours", "isolignes", "isolines", "courbes", "courbe" }, Phrases = new[] { "courbes de niveau", "courbe de niveau" } },
		new GroupWords { Group = "grid", Words = new[] { "grid", "grille", "graticule" } },
		new GroupWords { Group = "sections", Words = new[] { "section", "sections", "coupe", "coupes", "profile", "profiles", "profil", "profils" } },
		new GroupWords { Group = "footprints", Words = new[] { "footprint", "footprints", "emprise", "emprises" } },
		new GroupWords { Group = "annotations", Words = new[] { "annotation", "annotations", "legend", "legende" }, Phrases = new[] { "scale bar", "north arrow", "title block", "barre d echelle", "fleche du nord" } },
		new GroupWords { Group = "water", Words = new[] { "water", "eau" } },
		new GroupWords { Group = "sun", Words = new[] { "sun", "soleil", "shadow", "shadows", "ombre", "ombres" } },
		new GroupWords { Group = "site", Phrases = new[] { "site data", "donnees du site" } },
		new GroupWords { Group = "trees", Words = new[] { "tree", "trees", "arbre", "arbres" } },
		new GroupWords { Group = "lawns", Words = new[] { "lawn", "lawns", "pelouse", "pelouses", "gazon", "gazons", "grass", "herbe" } },
		new GroupWords { Group = "plants", Words = new[] { "plant", "plants", "plante", "plantes", "garden", "gardens", "jardin", "jardins", "bed", "beds", "massif", "massifs" } },
		new GroupWords { Group = "people", Words = new[] { "people", "person", "persons", "personne", "personnes", "personnage", "personnages", "figure", "figures", "animal", "animals", "animaux", "crowd", "foule" } },
		new GroupWords { Group = "buildings", Words = new[] { "building", "buildings", "batiment", "batiments", "city", "ville", "house", "houses", "maison", "maisons" } },
		new GroupWords { Group = "base", Words = new[] { "base", "socle" } },
		new GroupWords { Group = "terrain", Words = new[] { "terrain", "relief", "model", "modele" } }
	};

	/// <summary>The groups of layers a clause names, in the order of the text, with the words that named them; <paramref name="everything"/> is set for "everything", "all the layers", "tout".</summary>
	public static List<(string group, int first, int last)> GroupsOf(Clause c, out bool everything)
	{
		List<(string group, int first, int last)> found = new List<(string, int, int)>();
		foreach (GroupWords g in Words)
		{
			foreach (string p in g.Phrases)
			{
				int at = c.FindPhrase(p);
				if (at >= 0)
				{
					found.Add((g.Group, at, at + p.Split(' ').Length - 1));
				}
			}
			foreach (string w in g.Words)
			{
				int at = c.IndexOfWord(w);
				if (at >= 0)
				{
					found.Add((g.Group, at, at));
				}
			}
		}
		// the more specific group wins over a word it contains: "contour labels" is the labels, "spot heights" is not "heights"
		List<string> groups = found.Select(f => f.group).Distinct().ToList();
		if (groups.Contains("labels"))
		{
			groups.Remove("contours");
		}
		if (groups.Contains("sections") && c.Has("profile", "profiles", "profil", "profils") && false)
		{
			groups.Remove("sections");
		}
		if (groups.Count > 1)
		{
			// "terrain" and "model" are only the object of a layer request when nothing more specific is named
			groups.Remove("terrain");
		}
		if (groups.Contains("base") && groups.Count > 1)
		{
			groups.Remove("base");
		}
		everything = groups.Count == 0 && (c.Has("everything", "tout", "tous", "toutes") || c.HasPhrase("all layers") || c.HasPhrase("all the layers") || c.HasPhrase("tous les calques") || c.HasPhrase("toutes les couches"));
		List<(string group, int first, int last)> result = new List<(string, int, int)>();
		foreach (string g in groups)
		{
			result.Add(found.Where(f => f.group == g).OrderBy(f => f.first).First());
		}
		return result.OrderBy(r => r.first).ToList();
	}
}
