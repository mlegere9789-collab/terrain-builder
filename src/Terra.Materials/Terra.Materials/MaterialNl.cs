using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Materials;

public enum MaterialOp
{
	None,
	Apply,
	Adjust,
	Undo,
	List,
	Sky,
	Clarify
}

public enum MaterialScope
{
	Selection,
	AllWalls,
	AllRoofs,
	AllGround,
	AllWater,
	AllGlass,
	Everything
}

/// <summary>What the user asked for, in words, as a structured request. Confidence below 0.6 means "ask before acting".</summary>
public sealed class MaterialIntent
{
	public MaterialOp Op { get; set; }

	public MaterialScope Scope { get; set; }

	public string MaterialId { get; set; }

	public string SkyId { get; set; }

	/// <summary>Colour tint (#RRGGBB) when the user named a colour the material does not have.</summary>
	public string Tint { get; set; }

	/// <summary>Multiplier of the size of the pattern (2 = twice as big).</summary>
	public double ScaleFactor { get; set; } = 1.0;

	public double RotationDeg { get; set; }

	public bool RotationAssumed { get; set; }

	public double RoughnessShift { get; set; }

	public double ReliefFactor { get; set; } = 1.0;

	public bool ReliefOff { get; set; }

	/// <summary>The requested size change was outside 1/20 to 20 times and was not applied.</summary>
	public bool ScaleRejected { get; set; }

	public double Confidence { get; set; }

	/// <summary>The question to ask the user when Op is Clarify.</summary>
	public string Question { get; set; } = "";

	public bool FrenchReply { get; set; }

	public List<string> Candidates { get; set; } = new List<string>();

	public string Normalized { get; set; } = "";

	public bool HasAdjustment
	{
		get
		{
			return Math.Abs(ScaleFactor - 1.0) > 1e-9 || Math.Abs(RotationDeg) > 1e-9 || Math.Abs(RoughnessShift) > 1e-9 || Math.Abs(ReliefFactor - 1.0) > 1e-9 || ReliefOff || !string.IsNullOrEmpty(Tint);
		}
	}
}

/// <summary>
/// Understands requests like "make the selected wall red brick, twice as big", "toit en ardoise", "undo", "overcast sky",
/// "20 percent smaller", "rotate 45 degrees", in English and French. It never guesses when unsure: negations,
/// ambiguous materials and missing numbers turn into a clarifying question instead of an action.
/// </summary>
public static class MaterialNl
{
	private static readonly Dictionary<string, string> Colours = new Dictionary<string, string>
	{
		{ "red", "#B03A2E" }, { "rouge", "#B03A2E" }, { "blue", "#2E5E9E" }, { "bleu", "#2E5E9E" }, { "green", "#3E8E41" }, { "vert", "#3E8E41" },
		{ "yellow", "#E0C341" }, { "jaune", "#E0C341" }, { "white", "#F2F2F2" }, { "blanc", "#F2F2F2" }, { "black", "#1E1E1E" }, { "noir", "#1E1E1E" },
		{ "grey", "#808080" }, { "gray", "#808080" }, { "gris", "#808080" }, { "brown", "#7B4B2A" }, { "brun", "#7B4B2A" }, { "marron", "#7B4B2A" },
		{ "orange", "#E07B20" }, { "pink", "#E58FA8" }, { "rose", "#E58FA8" }, { "purple", "#7D4C9E" }, { "violet", "#7D4C9E" }, { "mauve", "#7D4C9E" },
		{ "beige", "#D8C7A0" }, { "cream", "#F0E6C8" }, { "creme", "#F0E6C8" }, { "gold", "#C9A227" }, { "dore", "#C9A227" }, { "silver", "#C0C0C0" },
		{ "argent", "#C0C0C0" }, { "turquoise", "#30B7B0" }
	};

	private static readonly string[] FrenchMarkers = { "le", "la", "les", "un", "une", "des", "du", "de", "en", "avec", "mur", "murs", "toit", "toits", "sol", "eau", "pour", "plus", "moins", "fois", "mets", "mettre", "rends", "applique", "annule", "ciel", "selectionne", "selection", "ce", "cette", "ces", "sans", "pas", "degres", "tous", "toutes", "tout", "fais", "faire", "veux", "mon", "ma", "mes", "et", "au", "aux", "sur", "dans" };

	private static readonly string[] NegationWords = { "not", "dont", "don", "never", "without", "no", "neither", "nor", "ne", "n", "pas", "sans", "jamais", "aucun", "aucune", "non", "plus" };

	private static string PrepareNumbers(string s)
	{
		string t = s.ToLowerInvariant();
		t = Regex.Replace(t, @"(?<=\d),(?=\d{3}(?!\d))", "", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"(?<=\d),(?=\d)", ".", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"(?<=\d)\s+(?=\d{3}(?!\d))", "", RegexOptions.CultureInvariant);
		return t;
	}

	private static bool Has(string n, params string[] words)
	{
		string padded = " " + n + " ";
		foreach (string w in words)
		{
			if (padded.Contains(" " + w + " "))
			{
				return true;
			}
		}
		return false;
	}

	private static bool HasPrefix(string n, params string[] prefixes)
	{
		foreach (string tok in n.Split(' '))
		{
			foreach (string p in prefixes)
			{
				if (tok.StartsWith(p, StringComparison.Ordinal))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static double Number(string s)
	{
		double v;
		return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
	}

	private static readonly Dictionary<string, double> NumberWords = new Dictionary<string, double>
	{
		{ "one", 1 }, { "two", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 }, { "ten", 10 }, { "un", 1 }, { "deux", 2 }, { "trois", 3 }, { "quatre", 4 }, { "cinq", 5 }, { "dix", 10 }, { "half", 0.5 }, { "double", 2 }, { "triple", 3 }
	};

	/// <summary>Parses a request. uiFrench says which language to answer in when the text itself does not tell.</summary>
	public static MaterialIntent Parse(string text, bool uiFrench = false)
	{
		MaterialIntent it = new MaterialIntent { Op = MaterialOp.None, Scope = MaterialScope.Selection };
		if (string.IsNullOrWhiteSpace(text))
		{
			it.Confidence = 0.0;
			it.FrenchReply = uiFrench;
			return it;
		}
		string raw = PrepareNumbers(text);
		string n = TextNorm.Normalize(raw);
		// "not brick but slate": what follows the connector is the real request
		Match but = Regex.Match(n, @"^(.*\b(?:not|dont|never|without|pas|sans|jamais|ne|no)\b.*?)\b(?:but|mais|instead|rather|plutot|sauf)\b(.+)$", RegexOptions.CultureInvariant);
		if (but.Success && but.Groups[2].Value.Trim().Length > 0)
		{
			MaterialIntent right = Parse(but.Groups[2].Value, uiFrench);
			if (right.Op != MaterialOp.None)
			{
				return right;
			}
		}
		it.Normalized = n;
		List<string> toks = n.Split(' ').ToList();
		int fr = toks.Count(t => Array.IndexOf(FrenchMarkers, t) >= 0);
		int en = toks.Count(t => Array.IndexOf(new[] { "the", "this", "that", "make", "set", "to", "of", "and", "with", "selected", "all", "it", "my", "please", "into", "on", "from", "as" }, t) >= 0);
		it.FrenchReply = fr > en || (fr == en && uiFrench);

		// ---- scale, rotation, roughness, relief
		ParseAdjustments(n, it);

		if (it.ScaleRejected)
		{
			it.Op = MaterialOp.Clarify;
			it.Confidence = 0.2;
			it.Question = it.FrenchReply ? "Ce changement de taille est hors limites : le motif peut être de 20 fois plus petit à 20 fois plus grand." : "That size change is out of range: the pattern can be from 20 times smaller to 20 times bigger.";
			return it;
		}

		// ---- undo
		if (Has(n, "undo", "revert", "annule", "annuler", "defaire", "defais", "restore", "rollback") || n.Contains("retour arriere") || n.Contains("go back") || n.Contains("take it off") || n.Contains("remove the material") || n.Contains("remove material") || n.Contains("enleve la matiere") || n.Contains("enleve le materiau") || n.Contains("supprime le materiau") || n.Contains("supprime la matiere") || n.Contains("original material") || n.Contains("materiau d origine") || n.Contains("materiau precedent") || n.Contains("previous material"))
		{
			it.Op = MaterialOp.Undo;
			it.Confidence = 0.95;
			return it;
		}

		// ---- scope
		bool selWord = Has(n, "selected", "selection", "this", "these", "ce", "cette", "ces", "it", "la", "le", "les") && (Has(n, "selected", "selection", "this", "these", "ce", "cette", "ces") || HasPrefix(n, "selectionn"));
		bool allWord = Has(n, "all", "every", "each", "tous", "toutes", "tout", "chaque", "everything");
		it.Scope = ScopeOf(n, selWord, allWord);

		// ---- material and sky
		string query = StripNoise(n);
		bool colourOnly = query.Length > 0 && query.Split(' ').All(w => ColourWord(w) != null);
		IReadOnlyList<MaterialHit> hits = colourOnly ? new List<MaterialHit>() : MaterialSearch.Search(query, 6);
		IReadOnlyList<KeyValuePair<SkySpec, double>> skies = MaterialSearch.SearchSky(query, 4);
		bool skyWord = Has(n, "sky", "skies", "ciel", "hdri", "hdr", "daylight", "lighting", "lumiere", "eclairage", "ambiance", "atmosphere", "environment", "environnement", "soleil", "sun", "time", "day", "weather", "meteo");
		bool skyPreset = skies.Count > 0 && skies[0].Value >= 12.0;
		double topMat = hits.Count > 0 ? hits[0].Score : 0.0;
		double topSky = skies.Count > 0 ? skies[0].Value : 0.0;
		bool wantsList = Has(n, "list", "liste", "lister", "show", "montre", "montrer", "affiche", "afficher", "what", "which", "quels", "quelles", "quel", "quelle", "options", "available", "disponibles", "choices", "catalogue", "catalog", "library", "bibliotheque") && !Has(n, "make", "set", "apply", "put", "turn", "change", "mets", "mettre", "rends", "applique", "transforme", "fais");
		if (wantsList)
		{
			it.Op = MaterialOp.List;
			it.Confidence = 0.85;
			it.Candidates = hits.Select(h => h.Material.Id).ToList();
			it.MaterialId = hits.Count > 0 ? hits[0].Material.Id : null;
			return it;
		}
		// "make the wall blue": a surface and a colour alone is a tint on that surface, not the "blue hour" sky
		bool tintOnSurface = colourOnly && !skyWord && n.Split(' ').Any(w => Array.IndexOf(SurfaceWords, w) >= 0);
		if (!tintOnSurface && (skyWord || (skyPreset && topSky >= topMat)) && topSky > 0.0 && (skyWord || topSky > topMat))
		{
			SkyDecision(n, skies, it);
			return it;
		}
		if (hits.Count == 0 || topMat < 6.0)
		{
			if (it.HasAdjustment && string.IsNullOrEmpty(it.Tint) == false && ColourOnly(n))
			{
				it.Op = MaterialOp.Adjust;
				it.Confidence = 0.8;
				return it;
			}
			if (it.HasAdjustment)
			{
				it.Op = MaterialOp.Adjust;
				it.Confidence = 0.8;
				return it;
			}
			it.Op = MaterialOp.Clarify;
			it.Confidence = 0.1;
			it.Question = it.FrenchReply ? "Je n'ai pas compris quel matériau appliquer. Essayez par exemple « brique rouge », « toit en ardoise » ou « pelouse »." : "I did not understand which material you want. Try for example \"red brick\", \"slate roof\" or \"lawn\".";
			return it;
		}

		// ---- negation next to the material
		PbrMaterial best = hits[0].Material;
		if (NegatedNear(n, best))
		{
			it.Op = MaterialOp.Clarify;
			it.Confidence = 0.2;
			it.MaterialId = null;
			it.Candidates = hits.Skip(1).Where(h => !SameFamily(h.Material, best)).Select(h => h.Material.Id).Take(4).ToList();
			it.Question = it.FrenchReply ? "Vous avez écrit que vous ne voulez pas « " + best.NameFr + " ». Quel matériau voulez-vous à la place ?" : "You said you do not want \"" + best.NameEn + "\". Which material do you want instead?";
			return it;
		}

		// ---- ambiguity: a clear winner, or a family whose first member is the usual choice
		double second = hits.Count > 1 ? hits[1].Score : 0.0;
		double conf = 0.92;
		List<string> cands = hits.Select(h => h.Material.Id).ToList();
		if (second > 0.0)
		{
			double ratio = second / topMat;
			if (ratio > 0.92 && !SameFamily(hits[0].Material, hits[1].Material))
			{
				conf = 0.45;
			}
			else if (ratio > 0.6)
			{
				conf = 0.75;
			}
		}
		it.Candidates = cands;
		it.MaterialId = best.Id;
		it.Confidence = conf;
		// a colour the material does not have becomes a tint
		string colour = ColourWord(n);
		it.Tint = colour != null && !PhrasesContain(best, colour) ? Colours[colour] : null;
		if (conf < 0.6)
		{
			it.Op = MaterialOp.Clarify;
			it.Question = it.FrenchReply ? "Plusieurs matériaux conviennent : " + string.Join(", ", hits.Take(3).Select(h => h.Material.NameFr)) + ". Lequel voulez-vous ?" : "Several materials fit: " + string.Join(", ", hits.Take(3).Select(h => h.Material.NameEn)) + ". Which one do you want?";
			return it;
		}
		it.Op = MaterialOp.Apply;
		return it;
	}

	private static bool ColourOnly(string n)
	{
		return ColourWord(n) != null;
	}

	/// <summary>The colour a word names (red, rouge, rouges, bleue, blanche, violette), or null. Used by the language layer to know that a request is about a colour.</summary>
	public static string ColourOf(string word)
	{
		string c = ColourKey(word);
		return c == null ? null : Colours[c];
	}

	private static readonly string[] FrenchColourNames = { "rouge", "bleu", "vert", "jaune", "blanc", "noir", "gris", "marron", "orange", "rose", "violet", "beige", "creme", "dore", "argent", "turquoise" };

	/// <summary>The name of a tint in English or French ("#B03A2E" is "red" / "rouge"); the hex text itself when no colour word has that value.</summary>
	public static string ColourLabel(string hex, bool french)
	{
		string first = null, fr = null;
		foreach (KeyValuePair<string, string> kv in Colours)
		{
			if (!string.Equals(kv.Value, hex, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (first == null)
			{
				first = kv.Key;
			}
			if (fr == null && Array.IndexOf(FrenchColourNames, kv.Key) >= 0)
			{
				fr = kv.Key;
			}
		}
		if (first == null)
		{
			return hex;
		}
		return french ? (fr ?? first) : first;
	}

	private static string ColourKey(string s)
	{
		if (s == null || s.Length == 0)
		{
			return null;
		}
		if (Colours.ContainsKey(s))
		{
			return s;
		}
		if (s.Length > 3 && s.EndsWith("e", StringComparison.Ordinal) && Colours.ContainsKey(s.Substring(0, s.Length - 1)))
		{
			return s.Substring(0, s.Length - 1);
		}
		if (s.Length > 3 && s.EndsWith("s", StringComparison.Ordinal) && Colours.ContainsKey(s.Substring(0, s.Length - 1)))
		{
			return s.Substring(0, s.Length - 1);
		}
		// French feminine forms: blanche (blanc), violette (violet)
		if (s.Length > 4 && s.EndsWith("he", StringComparison.Ordinal) && Colours.ContainsKey(s.Substring(0, s.Length - 2)))
		{
			return s.Substring(0, s.Length - 2);
		}
		if (s.Length > 4 && s.EndsWith("te", StringComparison.Ordinal) && Colours.ContainsKey(s.Substring(0, s.Length - 2)))
		{
			return s.Substring(0, s.Length - 2);
		}
		return null;
	}

	private static string ColourWord(string n)
	{
		foreach (string t in n.Split(' '))
		{
			string k = ColourKey(t);
			if (k != null)
			{
				return k;
			}
		}
		return null;
	}

	/// <summary>The tint (a colour as hex) that a request asks for on top of a material: the colour word of the request when the material does not already have that colour, else null (QC-8 m2: "corrugated steel painted black").</summary>
	public static string TintFor(string request, PbrMaterial m)
	{
		string colour = ColourWord(TextNorm.Normalize(request ?? ""));
		return colour != null && !PhrasesContain(m, colour) ? Colours[colour] : null;
	}

	private static bool PhrasesContain(PbrMaterial m, string colour)
	{
		List<string> words = new List<string> { m.NameEn, m.NameFr, m.Id };
		words.AddRange(m.KeywordsEn);
		words.AddRange(m.KeywordsFr);
		foreach (string w in words)
		{
			if (TextNorm.Tokens(w).Contains(colour))
			{
				return true;
			}
		}
		return false;
	}

	private static bool SameFamily(PbrMaterial a, PbrMaterial b)
	{
		int ia = a.Id.IndexOf('-');
		int ib = b.Id.IndexOf('-');
		string fa = ia > 0 ? a.Id.Substring(0, ia) : a.Id;
		string fb = ib > 0 ? b.Id.Substring(0, ib) : b.Id;
		return fa == fb;
	}

	private static bool NegatedNear(string n, PbrMaterial m)
	{
		List<string> toks = n.Split(' ').ToList();
		List<string> mt = new List<string>();
		foreach (string p in new[] { m.NameEn, m.NameFr }.Concat(m.KeywordsEn).Concat(m.KeywordsFr))
		{
			mt.AddRange(TextNorm.Tokens(p).Select(TextNorm.Stem));
		}
		for (int i = 0; i < toks.Count; i++)
		{
			if (Array.IndexOf(NegationWords, toks[i]) < 0)
			{
				continue;
			}
			if (toks[i] == "plus")
			{
				// "plus" is only a negation after "ne" (ne ... plus); otherwise it means "more"
				bool ne = toks.Take(i).Any(t => t == "ne" || t == "n");
				if (!ne)
				{
					continue;
				}
			}
			if (toks[i] == "no" && i + 1 < toks.Count && (toks[i + 1] == "relief" || toks[i + 1] == "bump" || toks[i + 1] == "shine" || toks[i + 1] == "gloss"))
			{
				continue;
			}
			if (toks[i] == "sans" && i + 1 < toks.Count && (toks[i + 1] == "relief" || toks[i + 1] == "brillance"))
			{
				continue;
			}
			for (int j = i + 1; j < Math.Min(toks.Count, i + 5); j++)
			{
				if (mt.Contains(TextNorm.Stem(toks[j])) && toks[j].Length > 2)
				{
					return true;
				}
			}
			// "ne ... pas <verb> brique": the negator may sit a little earlier
			if (toks[i] == "pas" || toks[i] == "jamais")
			{
				for (int j = i + 1; j < Math.Min(toks.Count, i + 6); j++)
				{
					if (mt.Contains(TextNorm.Stem(toks[j])) && toks[j].Length > 2)
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	private static MaterialScope ScopeOf(string n, bool sel, bool all)
	{
		MaterialScope s = MaterialScope.Selection;
		if (sel || !all)
		{
			return s;
		}
		if (Has(n, "wall", "walls", "facade", "facades", "mur", "murs"))
		{
			return MaterialScope.AllWalls;
		}
		if (Has(n, "roof", "roofs", "toit", "toits", "toiture", "toitures"))
		{
			return MaterialScope.AllRoofs;
		}
		if (Has(n, "ground", "floor", "floors", "terrain", "sol", "sols", "lawn", "grass", "pelouse"))
		{
			return MaterialScope.AllGround;
		}
		if (Has(n, "water", "eau", "lake", "lac"))
		{
			return MaterialScope.AllWater;
		}
		if (Has(n, "window", "windows", "glass", "fenetre", "fenetres", "vitre", "vitres", "verre"))
		{
			return MaterialScope.AllGlass;
		}
		return MaterialScope.Everything;
	}

	private static readonly string[] Noise = { "make", "makes", "set", "put", "turn", "change", "apply", "give", "use", "paint", "cover", "texture", "please", "can", "you", "could", "would", "want", "need", "like", "to", "the", "a", "an", "of", "it", "this", "that", "these", "those", "selected", "selection", "object", "objects", "surface", "surfaces", "into", "in", "as", "with", "on", "my", "and", "all", "every", "each", "look", "looks", "be", "more", "less", "very", "slightly", "bit", "little", "too", "much", "tres", "legerement", "peu", "bien", "encore", "mets", "mettre", "met", "rends", "rendre", "applique", "appliquer", "transforme", "change", "changer", "peins", "peindre", "repeins", "repeindre", "colorie", "colorier", "teins", "teindre", "couvre", "couvrir", "fais", "faire", "veux", "voudrais", "souhaite", "svp", "stp", "plait", "s", "il", "te", "vous", "le", "la", "les", "un", "une", "des", "du", "de", "en", "avec", "ce", "cette", "ces", "sur", "dans", "au", "aux", "mon", "ma", "mes", "et", "tous", "toutes", "tout", "chaque", "selectionne", "selectionnes", "selectionnee", "selectionnees", "objet", "objets", "surface", "surfaces", "comme", "pour" };

	private static readonly string[] SurfaceWords = { "wall", "walls", "facade", "facades", "roof", "roofs", "floor", "floors", "ground", "grounds", "mur", "murs", "toit", "toits", "toiture", "toitures", "sol", "sols", "surface", "plane", "face", "faces" };

	private static string StripNoise(string n)
	{
		// remove adjustment phrases, numbers, and filler; what is left names the material
		string t = n;
		t = Regex.Replace(t, @"\b\d+(\.\d+)?\s*(%|percent|pour cent|pourcent|degrees?|degres?|deg|times|fois|x)?\b", " ", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, @"\b(twice|double|half|big|large|small|bigger|larger|smaller|finer|coarser|shinier|glossier|duller|rougher|flatter|polished|rotate|rotated|rotation|turn the pattern|plus|moins|grand|grande|petit|petite|gros|grosse|brillant|brillante|mat|mate|rugueux|lisse|pivote|pivoter|tourne|reduit|agrandi|relief|size|taille|scale|echelle|degrees|degres)\b", " ", RegexOptions.CultureInvariant);
		List<string> keep = new List<string>();
		List<string> surface = new List<string>();
		foreach (string w in t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
		{
			if (Array.IndexOf(Noise, w) >= 0 || NegationWords.Contains(w) && w != "no")
			{
				continue;
			}
			if (Array.IndexOf(SurfaceWords, w) >= 0)
			{
				surface.Add(w);
				continue;
			}
			keep.Add(w);
		}
		return string.Join(" ", keep);
	}

	private static void ParseAdjustments(string n, MaterialIntent it)
	{
		// size
		double f = 1.0;
		Match m;
		if (Regex.IsMatch(n, @"\b(twice|two times|2 times|2x|double|deux fois|2 fois)\b.*\b(as )?(big|bigger|large|larger|size|grand|grande|gros|plus grand|plus gros|taille)\b", RegexOptions.CultureInvariant) || Regex.IsMatch(n, @"\b(twice as big|twice as large|double the size|deux fois plus grand|deux fois plus gros|deux fois plus grande)\b", RegexOptions.CultureInvariant))
		{
			f = 2.0;
		}
		else if (Regex.IsMatch(n, @"\b(half the size|half as big|half as large|moitie moins grand|deux fois plus petit|deux fois plus petite|twice as small)\b", RegexOptions.CultureInvariant) || Regex.IsMatch(n, @"\bhalf\b.*\b(size|big|large|smaller)\b", RegexOptions.CultureInvariant) || Regex.IsMatch(n, @"\bmoitie\b.*\b(taille|grand|petit)\b", RegexOptions.CultureInvariant))
		{
			f = 0.5;
		}
		else if ((m = Regex.Match(n, @"(\d+(?:\.\d+)?)\s*(?:%|percent|pour cent|pourcent)\s*(bigger|larger|more|greater|plus grand|plus grande|plus gros|plus grosse|de plus)", RegexOptions.CultureInvariant)).Success)
		{
			f = 1.0 + Number(m.Groups[1].Value) / 100.0;
		}
		else if ((m = Regex.Match(n, @"(\d+(?:\.\d+)?)\s*(?:%|percent|pour cent|pourcent)\s*(smaller|less|finer|plus petit|plus petite|moins|de moins)", RegexOptions.CultureInvariant)).Success)
		{
			f = 1.0 - Number(m.Groups[1].Value) / 100.0;
		}
		else if ((m = Regex.Match(n, @"(\d+(?:\.\d+)?)\s*(?:times|x|fois)\s*(bigger|larger|as big|as large|plus grand|plus grande|plus gros|plus grosse)", RegexOptions.CultureInvariant)).Success)
		{
			f = Number(m.Groups[1].Value);
		}
		else if ((m = Regex.Match(n, @"(\d+(?:\.\d+)?)\s*(?:times|x|fois)\s*(smaller|as small|plus petit|plus petite)", RegexOptions.CultureInvariant)).Success)
		{
			double d = Number(m.Groups[1].Value);
			f = d > 0 ? 1.0 / d : 1.0;
		}
		else if (Regex.IsMatch(n, @"\b(bigger|larger|enlarge|plus grand|plus grande|plus gros|plus grosse|agrandi|agrandis|agrandir|coarser)\b", RegexOptions.CultureInvariant))
		{
			f = 1.25;
		}
		else if (Regex.IsMatch(n, @"\b(smaller|finer|plus petit|plus petite|reduit|reduis|reduire|moins grand)\b", RegexOptions.CultureInvariant))
		{
			f = 0.8;
		}
		if (double.IsNaN(f) || f <= 0.0)
		{
			f = 1.0;
		}
		it.ScaleFactor = Mx.Clamp(f, 0.05, 20.0);
		if (f < 0.05 - 1e-12 || f > 20.0 + 1e-12)
		{
			it.ScaleRejected = true;
		}

		// rotation
		if ((m = Regex.Match(n, @"\b(?:rotate|rotated|rotation|turn|spin|pivote|pivoter|pivotez|tourne|tourner)\b[^0-9\-]*(-?\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)).Success || (m = Regex.Match(n, @"(-?\d+(?:\.\d+)?)\s*(?:degrees?|degres?|deg)\b", RegexOptions.CultureInvariant)).Success)
		{
			it.RotationDeg = Number(m.Groups[1].Value);
			if (double.IsNaN(it.RotationDeg))
			{
				it.RotationDeg = 0.0;
			}
			if (Regex.IsMatch(n, @"\b(counter ?clockwise|anticlockwise|sens inverse|sens anti ?horaire|antihoraire)\b", RegexOptions.CultureInvariant))
			{
				it.RotationDeg = Math.Abs(it.RotationDeg);
			}
			else if (Regex.IsMatch(n, @"\b(clockwise|sens horaire|horaire)\b", RegexOptions.CultureInvariant))
			{
				it.RotationDeg = -Math.Abs(it.RotationDeg);
			}
		}
		else if (Regex.IsMatch(n, @"\b(rotate|rotated|turn the pattern|spin|pivote|pivoter|tourne le motif|vertical|verticaux|verticales|vertically|verticalement)\b", RegexOptions.CultureInvariant))
		{
			it.RotationDeg = 90.0;
			it.RotationAssumed = true;
		}

		// shine
		if (Regex.IsMatch(n, @"\b(shinier|glossier|more shiny|more glossy|polished|polish|brillant|plus brillant|plus brillante|plus lisse|poli|polir|glossy|shiny)\b", RegexOptions.CultureInvariant))
		{
			it.RoughnessShift = -0.2;
		}
		else if (Regex.IsMatch(n, @"\b(duller|matte|matt|more matte|more matt|less shiny|plus mat|plus mate|mat|mate|moins brillant|moins brillante|satine)\b", RegexOptions.CultureInvariant))
		{
			it.RoughnessShift = 0.2;
		}
		else if (Regex.IsMatch(n, @"\b(rougher|plus rugueux|plus rugueuse|rugueux|rugueuse)\b", RegexOptions.CultureInvariant))
		{
			it.RoughnessShift = 0.2;
		}

		// relief
		if (Regex.IsMatch(n, @"\b(no relief|without relief|flat|sans relief|aucun relief|a plat)\b", RegexOptions.CultureInvariant))
		{
			it.ReliefOff = true;
		}
		else if (Regex.IsMatch(n, @"\b(flatter|less relief|smoother|moins de relief|moins relief|plus plat|plus plate)\b", RegexOptions.CultureInvariant))
		{
			it.ReliefFactor = 0.5;
		}
		else if (Regex.IsMatch(n, @"\b(more relief|deeper|stronger bump|more bump|more texture|plus de relief|plus relief|plus profond|plus de texture)\b", RegexOptions.CultureInvariant))
		{
			it.ReliefFactor = 1.5;
		}

		// tint (a colour word on its own, not part of a material phrase, is decided later when the material is known)
		string c = ColourWord(n);
		if (c != null)
		{
			it.Tint = Colours[c];
		}
	}

	private static void SkyDecision(string n, IReadOnlyList<KeyValuePair<SkySpec, double>> skies, MaterialIntent it)
	{
		it.Scope = MaterialScope.Everything;
		it.Tint = null;
		SkySpec best = skies[0].Key;
		double top = skies[0].Value;
		double second = skies.Count > 1 ? skies[1].Value : 0.0;
		it.SkyId = best.Id;
		it.Candidates = skies.Select(k => k.Key.Id).ToList();
		if (top < 8.0)
		{
			it.Op = MaterialOp.Clarify;
			it.Confidence = 0.3;
			it.SkyId = null;
			it.Question = it.FrenchReply ? "Quel ciel voulez-vous ? Par exemple : " + string.Join(", ", SkyLibrary.All.Take(5).Select(s => s.NameFr)) + "." : "Which sky do you want? For example: " + string.Join(", ", SkyLibrary.All.Take(5).Select(s => s.NameEn)) + ".";
			return;
		}
		if (second > 0.0 && second / top > 0.9)
		{
			it.Op = MaterialOp.Clarify;
			it.Confidence = 0.45;
			it.Question = it.FrenchReply ? "Plusieurs ciels conviennent : " + string.Join(", ", skies.Take(3).Select(k => k.Key.NameFr)) + ". Lequel ?" : "Several skies fit: " + string.Join(", ", skies.Take(3).Select(k => k.Key.NameEn)) + ". Which one?";
			return;
		}
		it.Op = MaterialOp.Sky;
		it.Confidence = 0.9;
	}
}
