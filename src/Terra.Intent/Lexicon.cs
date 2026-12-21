using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;

namespace Terra.Intent;

/// <summary>A word or phrase of a request that was recognised, with the tokens it covers.</summary>
public sealed class Mention<T>
{
	public T Value;

	public int First;

	public int Last;

	/// <summary>More than one thing has this name (the "oak" of many oaks).</summary>
	public List<T> Candidates = new List<T>();

	public string Key = "";
}

/// <summary>Word lists of the grammar in English and French (accent-free, lower case). Every list is data: adding a word adds a way to say it.</summary>
public static class Lex
{
	private static HashSet<string> S(params string[] w) => new HashSet<string>(w, StringComparer.Ordinal);

	public static readonly HashSet<string> VerbAdd = S("add", "put", "place", "insert", "create", "drop", "adds", "ajoute", "ajouter", "ajoutes", "mets", "mettre", "met", "place", "placer", "pose", "poser", "cree", "creer", "insere", "installe", "rajoute", "ajout", "introduce", "spawn", "include");

	public static readonly HashSet<string> VerbPlant = S("plant", "plante", "planter", "plantez", "sow", "semer", "seme");

	public static readonly HashSet<string> VerbMake = S("make", "makes", "set", "turn", "change", "switch", "convert", "transform", "rends", "rendre", "fais", "faire", "mets", "mettre", "met", "change", "changer", "changes", "transforme", "transformer", "passe", "give", "donne", "donner", "paint", "peins", "colorie", "color", "colour", "colore");

	public static readonly HashSet<string> VerbRemove = S("remove", "delete", "erase", "discard", "drop", "supprime", "supprimer", "enleve", "enlever", "retire", "retirer", "efface", "effacer", "enlevez", "supprimez", "get");

	public static readonly HashSet<string> VerbRotate = S("rotate", "spin", "pivot", "swivel", "pivote", "pivoter", "tourne", "tourner", "turn", "orient", "oriente", "tournez", "pivotez", "orientez");

	public static readonly HashSet<string> VerbMove = S("move", "shift", "slide", "nudge", "translate", "deplace", "deplacer", "decale", "decaler", "bouge", "bouger", "push", "pousse", "deplacez", "decalez", "bougez", "poussez");

	/// <summary>The verbs that move a selected object (a subset of VerbMove: "push" is also used for other things).</summary>
	public static readonly HashSet<string> VerbMoveObject = S("move", "shift", "slide", "nudge", "translate", "deplace", "deplacer", "decale", "decaler", "bouge", "bouger", "deplacez", "decalez", "bougez");

	public static readonly HashSet<string> VerbAlign = S("align", "aligne", "aligner", "straighten", "redresse", "redresser", "square", "alignment", "alignement", "parallel", "parallele", "paralleles", "line", "lines");

	public static readonly HashSet<string> VerbScale = S("scale", "resize", "enlarge", "shrink", "agrandis", "agrandir", "reduis", "reduire", "redimensionne", "rescale", "zoom");

	public static readonly HashSet<string> VerbGo = S("go", "goto", "zoom", "locate", "find", "navigate", "fly", "jump", "va", "vas", "aller", "zoome", "localise", "localiser", "trouve", "trouver", "emmene", "load", "charge", "charger", "open", "ouvre", "center", "centre", "centrer", "take", "montre", "show");

	public static readonly HashSet<string> VerbShow = S("show", "display", "list", "give", "get", "montre", "montrer", "affiche", "afficher", "liste", "lister", "donne", "donner", "view", "see", "voir", "voir");

	public static readonly HashSet<string> VerbExport = S("export", "save", "exporte", "exporter", "enregistre", "enregistrer", "write", "ecris", "output");

	public static readonly HashSet<string> VerbUpdate = S("update", "refresh", "rebuild", "actualise", "actualiser", "rafraichis", "rafraichir", "reactualise", "maj");

	public static readonly HashSet<string> VerbBuild = S("build", "construct", "generate", "extract", "construis", "construire", "genere", "generer", "extrais", "extraire", "create", "cree", "creer");

	public static readonly HashSet<string> VerbUndo = S("undo", "revert", "rollback", "annule", "annuler", "defaire", "defais");

	public static readonly HashSet<string> VerbMow = S("mow", "mowed", "mowing", "cut", "trim", "tonds", "tondre", "tondez", "tondue", "tondu", "coupe", "couper", "tonte", "mowed");

	public static readonly HashSet<string> VerbWater = S("water", "irrigate", "sprinkle", "arrose", "arroser", "irrigue", "irriguer", "arrosage", "irrigation", "watering", "watered");

	public static readonly HashSet<string> VerbShowTree = S("show", "display", "render", "montre", "affiche", "montrer");

	public static readonly HashSet<string> VerbLock = S("lock", "freeze", "verrouille", "verrouiller", "bloque", "bloquer");

	public static readonly HashSet<string> VerbUnlock = S("unlock", "deverrouille", "deverrouiller", "debloque");

	public static readonly HashSet<string> Pronouns = S("it", "him", "her", "them", "this", "that", "these", "those", "le", "la", "les", "lui", "leur", "ca", "cela", "ceci", "celui", "celle", "ceux", "il", "elle", "ils", "elles", "he", "she", "they", "one");

	public static readonly HashSet<string> NounPerson = S("person", "people", "persons", "man", "men", "woman", "women", "boy", "girl", "boys", "girls", "child", "children", "kid", "kids", "teenager", "teenagers", "teen", "adult", "adults", "baby", "babies", "toddler", "guy", "guys", "lady", "ladies", "gentleman", "human", "humans", "pedestrian", "pedestrians", "figure", "figures", "senior", "elderly", "personne", "personnes", "gens", "homme", "hommes", "femme", "femmes", "garcon", "garcons", "fille", "filles", "enfant", "enfants", "gamin", "gamine", "bebe", "bebes", "adolescent", "adolescente", "adolescents", "adulte", "adultes", "bonhomme", "pieton", "pietons", "monsieur", "madame", "dame", "bambin", "ado", "ados", "silhouette", "silhouettes");

	public static readonly HashSet<string> NounCrowd = S("crowd", "crowds", "foule", "foules", "gathering", "rassemblement", "queue", "file", "attroupement", "multitude");

	public static readonly HashSet<string> NounTree = S("tree", "trees", "arbre", "arbres");

	public static readonly HashSet<string> NounLawn = S("lawn", "lawns", "grass", "turf", "pelouse", "pelouses", "gazon", "gazons", "herbe");

	public static readonly HashSet<string> NounBuilding = S("building", "buildings", "house", "houses", "batiment", "batiments", "maison", "maisons", "immeuble", "immeubles", "construction");

	public static readonly HashSet<string> NounRoof = S("roof", "roofs", "toit", "toits", "toiture", "toitures");

	public static readonly HashSet<string> NounWall = S("wall", "walls", "mur", "murs", "facade", "facades");

	public static readonly HashSet<string> NounPart = S("part", "parts", "piece", "pieces", "panel", "panels", "panneau", "panneaux", "post", "posts", "poteau", "poteaux", "element", "elements", "section", "sections", "segment", "segments", "object", "objects", "objet", "objets", "item", "items", "board", "boards", "planche", "planches", "slat", "lame", "lames", "bar", "bars", "barreau", "barreaux", "rail", "rails", "gate", "portail");

	public static readonly HashSet<string> NounFence = S("fence", "fences", "cloture", "clotures", "railing", "railings", "barriere", "barrieres", "garde", "palissade");

	public static readonly HashSet<string> NounOthers = S("other", "others", "rest", "autre", "autres", "reste", "remaining", "remainder", "neighbours", "neighbors", "voisins", "voisines");

	public static readonly HashSet<string> AdjSelected = S("selected", "selection", "selectionne", "selectionnee", "selectionnes", "selectionnees", "current", "actuel", "actuelle", "chosen", "picked", "highlighted");

	public static readonly HashSet<string> GlassesWords = S("glasses", "spectacles", "eyeglasses", "lunettes", "lunette");

	public static readonly HashSet<string> BackpackWords = S("backpack", "rucksack", "knapsack");

	public static readonly HashSet<string> NegationWords = S("not", "no", "never", "without", "neither", "nor", "dont", "doesnt", "didnt", "cant", "cannot", "wont", "isnt", "shouldnt", "mustnt", "avoid", "ne", "n", "pas", "jamais", "aucun", "aucune", "sans", "ni", "rien", "nullement", "evite", "eviter");

	/// <summary>The words that start a new request inside a sentence.</summary>
	public static readonly HashSet<string> VerbStarters = S("add", "put", "place", "insert", "create", "make", "set", "turn", "change", "give", "plant", "remove", "delete", "rotate", "move", "align", "scale", "show", "go", "locate", "export", "update", "build", "undo", "mow", "water", "irrigate", "zoom", "load", "list", "render", "lock", "straighten", "line",
		"ajoute", "mets", "place", "pose", "cree", "rends", "fais", "donne", "plante", "supprime", "enleve", "retire", "tourne", "pivote", "deplace", "aligne", "montre", "va", "localise", "exporte", "construis", "annule", "tonds", "arrose", "charge", "affiche", "liste", "verrouille", "redresse", "change", "transforme", "zoome", "agrandis", "reduis", "vieillis", "baisse", "oriente", "fixe", "regle", "choisis", "choose", "pick", "select", "paint", "peins", "colorie", "display", "increase", "reduce", "lower", "raise", "enlarge", "shrink", "stop", "help", "aide", "cancel", "forget", "oublie", "laisse", "mow", "tonds");

	public static readonly Dictionary<string, FigureSex> SexWords = new Dictionary<string, FigureSex>(StringComparer.Ordinal)
	{
		{ "man", FigureSex.Male }, { "men", FigureSex.Male }, { "male", FigureSex.Male }, { "boy", FigureSex.Male }, { "boys", FigureSex.Male }, { "guy", FigureSex.Male }, { "guys", FigureSex.Male }, { "gentleman", FigureSex.Male }, { "monsieur", FigureSex.Male },
		{ "homme", FigureSex.Male }, { "hommes", FigureSex.Male }, { "garcon", FigureSex.Male }, { "garcons", FigureSex.Male }, { "masculin", FigureSex.Male }, { "bonhomme", FigureSex.Male }, { "he", FigureSex.Male }, { "his", FigureSex.Male },
		{ "woman", FigureSex.Female }, { "women", FigureSex.Female }, { "female", FigureSex.Female }, { "girl", FigureSex.Female }, { "girls", FigureSex.Female }, { "lady", FigureSex.Female }, { "ladies", FigureSex.Female }, { "madame", FigureSex.Female }, { "dame", FigureSex.Female },
		{ "femme", FigureSex.Female }, { "femmes", FigureSex.Female }, { "fille", FigureSex.Female }, { "filles", FigureSex.Female }, { "feminin", FigureSex.Female }, { "gamine", FigureSex.Female }, { "she", FigureSex.Female }
	};

	/// <summary>Animals people ask for that the figure library does not have (QC-8 m1: "add a zebra" answered nothing at all). The answer names the animals that exist.</summary>
	public static readonly HashSet<string> UnsupportedAnimals = new HashSet<string>(StringComparer.Ordinal)
	{
		"zebra", "zebras", "zebre", "zebres", "giraffe", "giraffes", "girafe", "girafes", "kangaroo", "kangaroos", "kangourou", "kangourous", "lion", "lions", "lionne", "tiger", "tigers", "tigre", "tigres",
		"elephant", "elephants", "bear", "bears", "ours", "ourse", "wolf", "wolves", "loup", "loups", "fox", "foxes", "renard", "renards", "monkey", "monkeys", "singe", "singes", "goat", "goats", "chevre", "chevres",
		"pig", "pigs", "porc", "porcs", "cochon", "cochons", "chicken", "chickens", "poule", "poules", "poulet", "poulets", "hen", "hens", "rooster", "roosters", "coq", "goose", "geese", "oie", "oies", "swan", "swans", "cygne", "cygnes",
		"owl", "owls", "hibou", "hiboux", "chouette", "eagle", "eagles", "aigle", "aigles", "camel", "camels", "chameau", "chameaux", "llama", "llamas", "lama", "lamas", "alpaca", "alpacas", "donkey", "donkeys", "ane", "anes", "mule",
		"mice", "mouse", "souris", "rat", "rats", "squirrel", "squirrels", "ecureuil", "ecureuils", "hedgehog", "hedgehogs", "herisson", "herissons", "frog", "frogs", "grenouille", "grenouilles", "snake", "snakes", "serpent", "serpents",
		"fish", "poisson", "poissons", "turtle", "turtles", "tortue", "tortues", "penguin", "penguins", "pingouin", "pingouins", "manchot", "manchots", "koala", "koalas", "panda", "pandas", "bison", "buffalo", "buffle", "buffles",
		"hippo", "hippos", "rhino", "rhinos", "rhinoceros", "crocodile", "crocodiles", "dolphin", "dolphins", "dauphin", "dauphins", "whale", "whales", "baleine", "baleines", "seal", "seals", "phoque", "phoques", "ostrich", "autruche", "autruches",
		"parrot", "parrots", "perroquet", "perroquets", "flamingo", "flamingos", "flamant", "flamants", "peacock", "peacocks", "paon", "paons", "turkey", "turkeys", "dinde", "dindes", "swan", "bat", "bats", "chauve", "gorilla", "gorille", "gorilles"
	};

	public static readonly Dictionary<string, AnimalSpecies> AnimalWords = new Dictionary<string, AnimalSpecies>(StringComparer.Ordinal)
	{
		{ "dog", AnimalSpecies.Dog }, { "dogs", AnimalSpecies.Dog }, { "puppy", AnimalSpecies.Dog }, { "chien", AnimalSpecies.Dog }, { "chiens", AnimalSpecies.Dog }, { "chiot", AnimalSpecies.Dog }, { "chienne", AnimalSpecies.Dog },
		{ "cat", AnimalSpecies.Cat }, { "cats", AnimalSpecies.Cat }, { "kitten", AnimalSpecies.Cat }, { "chat", AnimalSpecies.Cat }, { "chats", AnimalSpecies.Cat }, { "chaton", AnimalSpecies.Cat }, { "chatte", AnimalSpecies.Cat },
		{ "horse", AnimalSpecies.Horse }, { "horses", AnimalSpecies.Horse }, { "cheval", AnimalSpecies.Horse }, { "chevaux", AnimalSpecies.Horse }, { "pony", AnimalSpecies.Horse }, { "poney", AnimalSpecies.Horse },
		{ "cow", AnimalSpecies.Cow }, { "cows", AnimalSpecies.Cow }, { "cattle", AnimalSpecies.Cow }, { "vache", AnimalSpecies.Cow }, { "vaches", AnimalSpecies.Cow },
		{ "sheep", AnimalSpecies.Sheep }, { "lamb", AnimalSpecies.Sheep }, { "mouton", AnimalSpecies.Sheep }, { "moutons", AnimalSpecies.Sheep }, { "brebis", AnimalSpecies.Sheep }, { "agneau", AnimalSpecies.Sheep },
		{ "deer", AnimalSpecies.Deer }, { "cerf", AnimalSpecies.Deer }, { "cerfs", AnimalSpecies.Deer }, { "biche", AnimalSpecies.Deer }, { "chevreuil", AnimalSpecies.Deer },
		{ "rabbit", AnimalSpecies.Rabbit }, { "rabbits", AnimalSpecies.Rabbit }, { "bunny", AnimalSpecies.Rabbit }, { "lapin", AnimalSpecies.Rabbit }, { "lapins", AnimalSpecies.Rabbit },
		{ "pigeon", AnimalSpecies.Pigeon }, { "pigeons", AnimalSpecies.Pigeon },
		{ "sparrow", AnimalSpecies.Sparrow }, { "sparrows", AnimalSpecies.Sparrow }, { "moineau", AnimalSpecies.Sparrow }, { "moineaux", AnimalSpecies.Sparrow },
		{ "crow", AnimalSpecies.Crow }, { "crows", AnimalSpecies.Crow }, { "corbeau", AnimalSpecies.Crow }, { "corbeaux", AnimalSpecies.Crow }, { "corneille", AnimalSpecies.Crow },
		{ "duck", AnimalSpecies.Duck }, { "ducks", AnimalSpecies.Duck }, { "canard", AnimalSpecies.Duck }, { "canards", AnimalSpecies.Duck },
		{ "gull", AnimalSpecies.Gull }, { "gulls", AnimalSpecies.Gull }, { "seagull", AnimalSpecies.Gull }, { "seagulls", AnimalSpecies.Gull }, { "mouette", AnimalSpecies.Gull }, { "mouettes", AnimalSpecies.Gull }, { "goeland", AnimalSpecies.Gull }
	};

	public static readonly (string pattern, AnimalPose pose)[] AnimalPoses =
	{
		("\\b(sleep\\w*|asleep|dort|dorment|endormi\\w*|dormir)\\b", AnimalPose.Sleep),
		("\\b(graz\\w*|brout\\w*|pait|paissent|paitre)\\b", AnimalPose.Graze),
		("\\b(sniff\\w*|renifl\\w*)\\b", AnimalPose.Sniff),
		("\\b(peck\\w*|picor\\w*)\\b", AnimalPose.Peck),
		("\\b(fly|flying|flies|vole|volent|voler)\\b", AnimalPose.Fly),
		("\\b(float\\w*|flott\\w*|nage|nageant)\\b", AnimalPose.Float),
		("\\b(trot\\w*|trotte\\w*)\\b", AnimalPose.Trot),
		("\\b(run|running|runs|court|courent|courir|galop\\w*)\\b", AnimalPose.Run),
		("\\b(walk\\w*|march\\w*|promen\\w*)\\b", AnimalPose.Walk),
		("\\b(lie|lying|lies|couche\\w*|allonge\\w*)\\b", AnimalPose.Lie),
		("\\b(sit|sits|sitting|assis\\w*|assise\\w*)\\b", AnimalPose.Sit),
		("\\b(stand\\w*|debout)\\b", AnimalPose.Stand)
	};

	public sealed class ActivityRule
	{
		public Regex Pattern;

		public FigureActivity Activity;

		public bool AmbiguousSit;
	}

	private static Regex R(string p) => new Regex(p, RegexOptions.CultureInvariant);

	public static readonly ActivityRule[] ActivityRules =
	{
		new ActivityRule { Pattern = R(@"\b(kick\w*|play\w*|jou\w*|tap\w*|shoot\w*)\b( #)?( \w+){0,4}? (ball|ballon|balle|football|soccer|foot)\b|\b(football|soccer)\b"), Activity = FigureActivity.KickBall },
		new ActivityRule { Pattern = R(@"\b(throw\w*|lanc\w*|jet\w*)\b( \w+){0,3}? (ball|ballon|balle)\b"), Activity = FigureActivity.ThrowBall },
		new ActivityRule { Pattern = R(@"\b(catch\w*|attrap\w*|rattrap\w*)\b( \w+){0,3}? (ball|ballon|balle)\b"), Activity = FigureActivity.CatchBall },
		new ActivityRule { Pattern = R(@"\b(waving|waves|wave|salue\w*|fait un signe|signe de la main)\b"), Activity = FigureActivity.Wave },
		new ActivityRule { Pattern = R(@"\b(pointing|points at|qui pointe|pointe du doigt|montre du doigt)\b"), Activity = FigureActivity.Point },
		new ActivityRule { Pattern = R(@"\b(on the (phone|telephone)|phoning|calling|au telephone|telephon\w*|appelle\w*)\b"), Activity = FigureActivity.PhoneCall },
		new ActivityRule { Pattern = R(@"\b(texting|sms|textos?|sending a (text|message)|envoie un (sms|message))\b"), Activity = FigureActivity.PhoneText },
		new ActivityRule { Pattern = R(@"\b(tak\w* (a |an |the |une? )?(photo|picture|pic|selfie)|photograph\w*|prend\w* (une |la )?photo|fait une photo|photographie)\b"), Activity = FigureActivity.Photograph },
		new ActivityRule { Pattern = R(@"\b(danc\w*|dans\w*)\b"), Activity = FigureActivity.Dance },
		new ActivityRule { Pattern = R(@"\b(stretch\w*|s etire\w*|etire\w*)\b"), Activity = FigureActivity.Stretch },
		new ActivityRule { Pattern = R(@"\byoga\b"), Activity = FigureActivity.YogaTree },
		new ActivityRule { Pattern = R(@"\b(laptop|ordinateur portable|keyboard|clavier)\b"), Activity = FigureActivity.TypeLaptop },
		new ActivityRule { Pattern = R(@"\b(crouch\w*|accroupi\w*|s accroupit)\b"), Activity = FigureActivity.Crouch },
		new ActivityRule { Pattern = R(@"\b(kneel\w*|a genoux|agenouill\w*)\b"), Activity = FigureActivity.Kneel },
		new ActivityRule { Pattern = R(@"\b(tying|tie|ties) (his |her |a |the |their )?(shoe|shoes|shoelace|shoelaces|laces)\b|\b(lace|laces|lacet|lacets)\b"), Activity = FigureActivity.TieShoe },
		new ActivityRule { Pattern = R(@"\b(lying|lies)\b( \w+){0,3}? (back|down)\b|\b(allonge\w*|couche sur le dos)\b"), Activity = FigureActivity.LieBack },
		new ActivityRule { Pattern = R(@"\b(jump\w*|saut\w*)\b"), Activity = FigureActivity.Jump },
		new ActivityRule { Pattern = R(@"\b(carry\w*|porte\w*|portant)\b( \w+){0,3}? (bag|suitcase|shopping|sac|cabas|valise|courses)\b"), Activity = FigureActivity.CarryBag },
		new ActivityRule { Pattern = R(@"\b(jog\w*|footing|joggeu\w*|fait\w* (son |du )?jogging|fait son footing)\b"), Activity = FigureActivity.Jog },
		new ActivityRule { Pattern = R(@"\b(run|running|runs|sprint\w*|court|courent|courir|courant|course)\b"), Activity = FigureActivity.Run },
		new ActivityRule { Pattern = R(@"\b(walk\w*|stroll\w*|marche\w*|march\w*|se promene\w*|promen\w*)\b"), Activity = FigureActivity.Walk },
		new ActivityRule { Pattern = R(@"\b(talk\w*|chatt\w*|speak\w*|parl\w*|discut\w*|converse\w*)\b"), Activity = FigureActivity.Talk },
		new ActivityRule { Pattern = R(@"\barms? crossed\b|\bcrossed arms\b|\bbras croises\b"), Activity = FigureActivity.ArmsCrossed },
		new ActivityRule { Pattern = R(@"\bhands? in (his |her |their |the )?pockets?\b|\bmains dans (les|ses) poches\b"), Activity = FigureActivity.HandsInPockets },
		new ActivityRule { Pattern = R(@"\b(relaxed|detendu\w*)\b"), Activity = FigureActivity.StandRelaxed }
	};

	private static readonly Regex ReadRe = R(@"\b(read|reads|reading|lit|lisent|lisant|lire)\b");

	private static readonly Regex SitRe = R(@"\b(sit|sits|sitting|seated|assis\w*|s assoit|s asseoir|s assied|asseoir|assoit)\b");

	private static readonly Regex BenchRe = R(@"\b(bench|banc)\b");

	private static readonly Regex ChairRe = R(@"\b(chair|chaise|fauteuil|stool|tabouret)\b");

	private static readonly Regex GroundRe = R(@"\b(ground|floor|grass|par terre|sol|herbe|terre)\b");

	private static readonly Regex OnBenchRe = R(@"\b(on|sur) (a |the |un |une |le |la |l )?(bench|banc)\b");

	private static readonly Regex OnChairRe = R(@"\b(on|sur) (a |the |un |une |le |la |l )?(chair|chaise|fauteuil|stool|tabouret)\b");

	private static readonly Regex StandRe = R(@"\b(stand|stands|standing|debout)\b");

	/// <summary>Finds the activity of a person in a clause; sets ambiguous when someone "sits" without saying where.</summary>
	public static bool FindActivity(Clause c, out FigureActivity activity, out int first, out int last, out bool ambiguous)
	{
		activity = FigureActivity.Stand;
		first = last = -1;
		ambiguous = false;
		bool reading = c.MatchRegex(ReadRe, out int rf, out int rl);
		bool sitting = c.MatchRegex(SitRe, out int sf, out int sl);
		if (!sitting && c.MatchRegex(OnBenchRe, out int obf, out int obl))
		{
			// "on a bench" says where the person is sitting
			activity = reading ? FigureActivity.ReadSitting : FigureActivity.SitBench;
			first = obf;
			last = obl;
			return true;
		}
		if (!sitting && c.MatchRegex(OnChairRe, out int ocf, out int ocl))
		{
			activity = reading ? FigureActivity.ReadSitting : FigureActivity.SitChair;
			first = ocf;
			last = ocl;
			return true;
		}
		if (sitting)
		{
			first = sf;
			last = sl;
			if (c.MatchRegex(BenchRe, out int bf, out int bl))
			{
				activity = reading ? FigureActivity.ReadSitting : FigureActivity.SitBench;
				first = Math.Min(first, bf);
				last = Math.Max(last, bl);
			}
			else if (c.MatchRegex(ChairRe, out int cf, out int cl))
			{
				activity = reading ? FigureActivity.ReadSitting : FigureActivity.SitChair;
				first = Math.Min(first, cf);
				last = Math.Max(last, cl);
			}
			else if (c.MatchRegex(GroundRe, out int gf, out int gl))
			{
				activity = reading ? FigureActivity.ReadSitting : FigureActivity.SitGround;
				first = Math.Min(first, gf);
				last = Math.Max(last, gl);
			}
			else if (reading)
			{
				activity = FigureActivity.ReadSitting;
			}
			else
			{
				ambiguous = true;
			}
			if (reading)
			{
				first = Math.Min(first, rf);
				last = Math.Max(last, rl);
			}
			return true;
		}
		foreach (ActivityRule rule in ActivityRules)
		{
			if (c.MatchRegex(rule.Pattern, out int f, out int l))
			{
				activity = rule.Activity;
				first = f;
				last = l;
				return true;
			}
		}
		if (reading)
		{
			activity = FigureActivity.ReadStanding;
			first = rf;
			last = rl;
			return true;
		}
		if (c.MatchRegex(StandRe, out int stf, out int stl))
		{
			activity = FigureActivity.Stand;
			first = stf;
			last = stl;
			return true;
		}
		return false;
	}

	public static bool FindAnimalPose(Clause c, out AnimalPose pose, out int first, out int last)
	{
		pose = AnimalPose.Stand;
		first = last = -1;
		foreach ((string pattern, AnimalPose p) in AnimalPoses)
		{
			if (c.MatchRegex(new Regex(pattern, RegexOptions.CultureInvariant), out int f, out int l))
			{
				pose = p;
				first = f;
				last = l;
				return true;
			}
		}
		return false;
	}

	// -------------------------------------------------------------------------------- colours and clothes

	public static readonly Dictionary<string, string> ClothesColours = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "white", "White" }, { "blanc", "White" }, { "blanche", "White" }, { "black", "Black" }, { "noir", "Black" }, { "noire", "Black" }, { "grey", "Grey" }, { "gray", "Grey" }, { "gris", "Grey" }, { "grise", "Grey" },
		{ "charcoal", "Charcoal" }, { "anthracite", "Charcoal" }, { "navy", "Navy" }, { "blue", "Blue" }, { "bleu", "Blue" }, { "bleue", "Blue" }, { "denim", "Denim" }, { "teal", "Teal" }, { "green", "Green" }, { "vert", "Green" }, { "verte", "Green" },
		{ "olive", "Olive" }, { "khaki", "Khaki" }, { "kaki", "Khaki" }, { "yellow", "Yellow" }, { "jaune", "Yellow" }, { "orange", "Orange" }, { "red", "Red" }, { "rouge", "Red" }, { "burgundy", "Burgundy" }, { "bordeaux", "Burgundy" },
		{ "pink", "Pink" }, { "rose", "Pink" }, { "purple", "Purple" }, { "violet", "Purple" }, { "violette", "Purple" }, { "brown", "Brown" }, { "brun", "Brown" }, { "marron", "Brown" }, { "beige", "Beige" }, { "cream", "Cream" }, { "creme", "Cream" }
	};

	public static readonly Dictionary<string, string> HairColours = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "black", "Black" }, { "noirs", "Black" }, { "noir", "Black" }, { "brown", "Brown" }, { "brun", "Brown" }, { "bruns", "Brown" }, { "marron", "Brown" }, { "auburn", "Auburn" }, { "chestnut", "Chestnut" }, { "chatain", "Chestnut" }, { "chatains", "Chestnut" },
		{ "blonde", "Blonde" }, { "blond", "Blonde" }, { "blonds", "Blonde" }, { "blondes", "Blonde" }, { "ginger", "Ginger" }, { "red", "Ginger" }, { "roux", "Ginger" }, { "rousse", "Ginger" }, { "grey", "Grey" }, { "gray", "Grey" }, { "gris", "Grey" },
		{ "silver", "SilverGrey" }, { "argente", "SilverGrey" }, { "argentes", "SilverGrey" }, { "white", "White" }, { "blanc", "White" }, { "blancs", "White" }, { "blue", "Blue" }, { "bleu", "Blue" }, { "bleus", "Blue" }, { "pink", "Pink" }, { "rose", "Pink" }, { "roses", "Pink" }
	};

	public sealed class Garment
	{
		public string Word;

		public string Part;

		public string Value;
	}

	public static readonly Dictionary<string, (string part, string value)> Garments = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
	{
		{ "jacket", ("top", "Jacket") }, { "coat", ("top", "Jacket") }, { "veste", ("top", "Jacket") }, { "manteau", ("top", "Jacket") }, { "blouson", ("top", "Jacket") }, { "blazer", ("top", "Jacket") }, { "hoodie", ("top", "Jacket") },
		{ "shirt", ("top", "TShirt") }, { "tshirt", ("top", "TShirt") }, { "t", ("top", "TShirt") }, { "tee", ("top", "TShirt") }, { "chemise", ("top", "TShirt") }, { "polo", ("top", "TShirt") },
		{ "sweater", ("top", "LongSleeve") }, { "jumper", ("top", "LongSleeve") }, { "pullover", ("top", "LongSleeve") }, { "pull", ("top", "LongSleeve") }, { "sweatshirt", ("top", "LongSleeve") },
		{ "tank", ("top", "Tank") }, { "debardeur", ("top", "Tank") }, { "dress", ("top", "Dress") }, { "robe", ("top", "Dress") },
		{ "trousers", ("bottom", "Trousers") }, { "pants", ("bottom", "Trousers") }, { "jeans", ("bottom", "Trousers") }, { "pantalon", ("bottom", "Trousers") }, { "pantalons", ("bottom", "Trousers") }, { "trouser", ("bottom", "Trousers") },
		{ "shorts", ("bottom", "Shorts") }, { "short", ("bottom", "Shorts") }, { "skirt", ("bottom", "Skirt") }, { "jupe", ("bottom", "Skirt") },
		{ "boots", ("shoes", "Boots") }, { "bottes", ("shoes", "Boots") }, { "sandals", ("shoes", "Sandals") }, { "sandales", ("shoes", "Sandals") }, { "shoes", ("shoes", "Shoes") }, { "chaussures", ("shoes", "Shoes") }, { "shoe", ("shoes", "Shoes") }
	};

	public static readonly Dictionary<string, string> Hats = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "cap", "Cap" }, { "casquette", "Cap" }, { "beanie", "Beanie" }, { "bonnet", "Beanie" }, { "hat", "?" }, { "chapeau", "?" }, { "chapeaux", "?" }
	};

	// -------------------------------------------------------------------------------- trees

	private static readonly Dictionary<string, List<string>> SpeciesByPhrase = BuildSpecies();

	private static string PhraseKey(string text)
	{
		return string.Join(" ", Tokenizer.Tokenize(text, Lang.En).Where(t => t.Kind == TokKind.Word).Select(t => t.Fold));
	}

	private static Dictionary<string, List<string>> BuildSpecies()
	{
		Dictionary<string, List<string>> d = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		void Add(string key, string id)
		{
			if (key.Length < 3)
			{
				return;
			}
			if (!d.TryGetValue(key, out List<string> list))
			{
				list = new List<string>();
				d[key] = list;
			}
			if (!list.Contains(id))
			{
				list.Add(id);
			}
		}
		foreach (TreeSpecies sp in SpeciesLibrary.All)
		{
			string en = PhraseKey(sp.NameEn);
			string fr = PhraseKey(sp.NameFr);
			Add(en, sp.Id);
			Add(fr, sp.Id);
			string[] enw = en.Split(' ');
			if (enw.Length > 1)
			{
				string head = enw[enw.Length - 1] == "tree" ? string.Join(" ", enw.Take(enw.Length - 1)) : enw[enw.Length - 1];
				Add(head, sp.Id);
				if (enw[enw.Length - 1] == "tree" && enw.Length > 2)
				{
					Add(enw[enw.Length - 2], sp.Id);
				}
			}
			string[] frw = fr.Split(' ');
			if (frw.Length > 1)
			{
				Add(frw[0], sp.Id);
			}
		}
		// the same tree under other common names (QC-8: "linden trees" was not known although "lime" and "tilleul" are)
		foreach (KeyValuePair<string, string> alias in new Dictionary<string, string> { { "linden", "lime" }, { "basswood", "lime" }, { "limetree", "lime" } })
		{
			if (d.TryGetValue(alias.Value, out List<string> ids))
			{
				foreach (string id in ids.ToList())
				{
					Add(alias.Key, id);
				}
			}
		}
		return d;
	}

	/// <summary>Singular forms to try for a plural word.</summary>
	public static IEnumerable<string> Singulars(string w)
	{
		yield return w;
		if (w.Length > 4 && w.EndsWith("ies", StringComparison.Ordinal))
		{
			yield return w.Substring(0, w.Length - 3) + "y";
		}
		if (w.Length > 4 && w.EndsWith("es", StringComparison.Ordinal))
		{
			yield return w.Substring(0, w.Length - 2);
		}
		if (w.Length > 3 && (w.EndsWith("s", StringComparison.Ordinal) || w.EndsWith("x", StringComparison.Ordinal)))
		{
			yield return w.Substring(0, w.Length - 1);
		}
		if (w.EndsWith("aux", StringComparison.Ordinal))
		{
			yield return w.Substring(0, w.Length - 3) + "al";
		}
	}

	private static readonly HashSet<string> SpeciesVocabulary = new HashSet<string>(SpeciesByPhrase.Keys.SelectMany(k => k.Split(' ')), StringComparer.Ordinal);

	private static string NormWord(string w)
	{
		if (SpeciesVocabulary.Contains(w))
		{
			return w;
		}
		foreach (string s in Singulars(w))
		{
			if (SpeciesVocabulary.Contains(s))
			{
				return s;
			}
		}
		return w;
	}

	/// <summary>Finds tree names. A full name ("english oak") names one species; a general name ("oak") names several.</summary>
	public static List<Mention<string>> FindSpecies(Clause c)
	{
		List<Mention<string>> found = new List<Mention<string>>();
		int i = 0;
		while (i < c.Toks.Count)
		{
			bool hit = false;
			for (int len = Math.Min(5, c.Toks.Count - i); len >= 1 && !hit; len--)
			{
				bool allWords = true;
				for (int k = 0; k < len; k++)
				{
					if (c.Toks[i + k].Kind != TokKind.Word)
					{
						allWords = false;
					}
				}
				if (!allWords)
				{
					continue;
				}
				string prefix = string.Join(" ", Enumerable.Range(i, len - 1).Select(k => NormWord(c.Toks[k].Fold)));
				string last = c.Toks[i + len - 1].Fold;
				foreach (string form in Singulars(last))
				{
					string key = prefix.Length > 0 ? prefix + " " + form : form;
					if (SpeciesByPhrase.TryGetValue(key, out List<string> ids))
					{
						if (len == 1 && (Filler(key)))
						{
							continue;
						}
						Mention<string> m = new Mention<string> { First = i, Last = i + len - 1, Key = key, Candidates = new List<string>(ids), Value = ids[0] };
						found.Add(m);
						i += len;
						hit = true;
						break;
					}
				}
			}
			if (!hit)
			{
				i++;
			}
		}
		return found;
	}

	private static bool Filler(string key) => Clause.IsFiller(key) || key == "tree" || key == "arbre" || key == "pin" && false;

	// -------------------------------------------------------------------------------- roofs, formats, irrigation, seasons

	public static readonly Dictionary<string, string> RoofShapes = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "flat", "Flat" }, { "plat", "Flat" }, { "plate", "Flat" }, { "gable", "Gable" }, { "gabled", "Gable" }, { "pignon", "Gable" }, { "hip", "Hip" }, { "hipped", "Hip" }, { "croupe", "Hip" }, { "mansard", "Mansard" }, { "mansarde", "Mansard" }, { "mansardee", "Mansard" },
		{ "shed", "Shed" }, { "monopente", "Shed" }, { "lean", "Shed" }
	};

	public static readonly Dictionary<string, string> Formats = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "cityjson", "cityjson" }, { "obj", "obj" }, { "gltf", "gltf" }, { "glb", "gltf" }, { "ifc", "ifc" }, { "dxf", "dxf" }, { "usdz", "usdz" }, { "usda", "usda" }, { "usd", "usda" }
	};

	public static readonly Dictionary<string, string> Irrigations = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "hose", "hose" }, { "tuyau", "hose" }, { "sprinkler", "sprinkler" }, { "sprinklers", "sprinkler" }, { "aspersion", "sprinkler" }, { "arroseur", "sprinkler" }, { "arroseurs", "sprinkler" }, { "drip", "drip" }, { "smart", "smart" }, { "intelligent", "smart" }, { "intelligente", "smart" }
	};

	public static readonly Dictionary<string, string> Seasons = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "spring", "spring" }, { "printemps", "spring" }, { "summer", "summer" }, { "ete", "summer" }, { "autumn", "autumn" }, { "fall", "autumn" }, { "automne", "autumn" }, { "winter", "winter" }, { "hiver", "winter" }
	};

	public static string RoofWord(string fold)
	{
		return RoofShapes.TryGetValue(fold, out string v) ? v : null;
	}
}
