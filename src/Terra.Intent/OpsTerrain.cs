using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Intent;

/// <summary>One saved setting that a request in words changes before a command or a window starts: where it lives, the value, and how it is said in a plan.</summary>
public sealed class SettingChange
{
	/// <summary>"job" (the job defaults) or "plants" (the settings of the plant tools).</summary>
	public string Store = "job";

	public string Path = "";

	public string Value = "";

	public Bilingual Text = new Bilingual();

	public override string ToString() => Store + ":" + Path + "=" + Value;
}

/// <summary>The words of the terrain operations, in English and in French (accents removed, lower case: what the tokenizer gives).</summary>
internal static class TW
{
	public static readonly string[] TerrainNouns = { "terrain", "model", "modele", "relief", "maquette", "surface", "solid", "solide", "block", "bloc", "dem", "mnt" };

	/// <summary>Words that make a request belong to another module: it is not a request about the terrain itself.</summary>
	public static readonly string[] OtherModules =
	{
		"city", "ville", "building", "buildings", "batiment", "batiments", "tree", "trees", "arbre", "arbres", "lawn", "lawns", "pelouse", "pelouses", "gazon", "garden", "jardin", "person", "people", "personne", "personnes", "crowd", "foule", "animal", "animals", "animaux", "sun", "soleil", "shadow", "shadows", "ombre", "ombres",
		"material", "materials", "materiau", "materiaux", "sky", "ciel", "render", "rendu", "rendering", "animation", "scene", "plant", "plants", "plante", "plantes", "weather", "meteo", "climate", "climat", "soil", "sol", "hazard", "hazards", "flood", "inondation"
	};

	public static bool Mentions(Clause c, params string[] words) => c.Has(words);

	public static bool Other(Clause c) => c.Has(OtherModules);

	public static bool Noun(Clause c) => c.Has(TerrainNouns);

	/// <summary>Takes the words of a request that only name the operation, so that they do not count as unexplained.</summary>
	public static void Eat(Clause c, params string[] words) => c.ConsumeWords(words);

	public static bool Verb(Clause c, params string[] verbs) => c.Has(verbs);

	public static readonly string[] Politeness = { "please", "now", "kindly", "just", "svp", "stp", "s", "il", "plait", "can", "could", "you", "would", "like", "want", "need", "veux", "voudrais", "peux", "pourrais", "i", "je", "me", "moi", "to", "go", "ahead", "lets", "let", "us", "we", "alors", "donc", "maintenant", "the", "le", "la", "les", "l", "my", "mon", "ma", "mes", "this", "that", "ce", "cette", "ces", "a", "an", "un", "une", "of", "de", "du", "des", "d", "in", "en", "as", "comme", "at", "a", "au", "aux", "for", "pour", "with", "avec", "using", "utilisant", "all", "tous", "toutes", "tout", "toute", "it", "its", "ca", "cela", "ici", "here", "there", "then", "puis", "also", "aussi" };

	/// <summary>The first length in the clause (metres) that is not negative; false when there is none.</summary>
	public static bool Length(Clause c, out Quantity q, int after = -1)
	{
		q = c.Quantities.FirstOrDefault(x => x.Kind == UnitKind.Length && x.First > after && !c.Consumed.Contains(x.First));
		return q != null;
	}

	/// <summary>The first plain number (no unit) after a position.</summary>
	public static Quantity PlainNumber(Clause c, int after = -1)
	{
		return c.Quantities.FirstOrDefault(x => (x.Kind == UnitKind.None || x.Kind == UnitKind.Count) && x.First > after && !c.Consumed.Contains(x.First));
	}

	public static string Num(double v) => TextTools.Num(v);
}

/// <summary>
/// The commands of the plug-in for the terrain itself, in words: build, update, audit, verify, contours, export, probe, settings, undo, redo, change a setting, show or hide layers.
/// Each one starts the command that does the work (the same code as typing it), with the values of the request put into the settings or into the answers of the command first.
/// </summary>
public static class TerrainMacros
{
	public const string Build = "terrain.build";
	public const string Update = "terrain.update";
	public const string Audit = "terrain.audit";
	public const string Verify = "terrain.verify";
	public const string Contours = "terrain.contours";
	public const string Export = "terrain.export";
	public const string Probe = "terrain.probe";
	public const string SettingsWindow = "terrain.settings";
	public const string Undo = "terrain.undo";
	public const string Redo = "terrain.redo";

	/// <summary>The export formats a request in words can name, and the name the export command knows them by.</summary>
	public static readonly string[] ExportFormats = { "obj", "stl", "ply", "3mf", "fbx", "dxf", "step", "iges", "geotiff", "geojson", "3dm", "dwg" };

	/// <summary>The line Rhino runs for an operation (what would be typed), with the values that the command asks for itself as the answers. Empty for an operation that starts no command.</summary>
	public static string MacroFor(string operationId, IDictionary<string, string> slots)
	{
		string Get(string k) => slots != null && slots.TryGetValue(k, out string v) ? v : "";
		switch (operationId)
		{
		case Build:
			return "_TerrainBuild";
		case Update:
			return "_TerrainUpdate";
		case Audit:
			return "_TerrainAudit";
		case Verify:
			return "_TerrainVerify";
		case Contours:
			return Get("interval").Length > 0 ? "_TerrainContours " + Get("interval") : "_TerrainContours";
		case Export:
			return Get("format").Length > 0 ? "_TerrainExport " + Get("format") : "_TerrainExport";
		case Probe:
			return "_TerrainProbe";
		case SettingsWindow:
			return "_TerrainSettings";
		case Undo:
			return "_Undo";
		case Redo:
			return "_Redo";
		case "env.report":
		case "env.weather":
		case "env.soil":
		case "env.hazards":
			return "_TerrainReport";
		case "plants.suggest":
		case "plants.garden":
			return "_TerrainGarden";
		case "render.image":
			return "_TerrainRenderImage";
		case "render.animation":
			return "_TerrainRenderAnimation";
		case "render.export":
			return "_TerrainExportScene";
		case "render.look":
			return "_TerrainLook";
		default:
			return "";
		}
	}
}

/// <summary>A command that a request in words starts: the plan step, shared by the terrain operations.</summary>
public abstract class TerrainCommandOp : IntentOperation
{
	public override string Module => "Terrain";

	/// <summary>The settings this call changes before the command starts (empty for most operations).</summary>
	protected virtual IEnumerable<SettingChange> Changes(IntentCall call) => new SettingChange[0];

	protected virtual bool ReadOnlyStep => true;

	/// <summary>Two requests for the same command in one sentence ("is the terrain valid? verify it") are one step.</summary>
	public override bool CanMerge => true;

	protected virtual bool NeedsPick => false;

	protected abstract Bilingual PlanText(IntentCall call);

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		string id = Id;
		List<SettingChange> changes = Changes(call).ToList();
		if (changes.Count > 0)
		{
			string error = IntentSettings.Validate(changes);
			if (error != null)
			{
				return PlanPart.Fail(OpHelp.B("A value of the request cannot be used: " + error + ".", "Une valeur de la demande est inutilisable : " + error + "."));
			}
		}
		Bilingual text = PlanText(call);
		string tail = changes.Count == 0 ? "" : IntentSettings.Describe(changes);
		string tailFr = changes.Count == 0 ? "" : IntentSettings.DescribeFr(changes);
		return PlanPart.Of(new PlanStep
		{
			Operation = id,
			ReadOnly = ReadOnlyStep,
			NeedsPick = NeedsPick,
			Text = new Bilingual(text.En + (tail.Length > 0 ? " " + tail : ""), text.Fr + (tailFr.Length > 0 ? " " + tailFr : "")),
			Run = host =>
			{
				if (changes.Count > 0)
				{
					ISettingsIntentHost sh = host.Service<ISettingsIntentHost>();
					if (sh == null)
					{
						return StepResult.Fail(OpHelp.B("This session cannot change the settings.", "Cette session ne peut pas changer les réglages."));
					}
					string err = IntentSettings.ApplyTo(sh, changes);
					if (err != null)
					{
						return StepResult.Fail(OpHelp.B("A setting was refused: " + err + ".", "Un réglage a été refusé : " + err + "."));
					}
				}
				ITerrainIntentHost h = host.Service<ITerrainIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot start Terrain Builder commands.", "Cette session ne peut pas lancer les commandes de Terrain Builder."));
				}
				TerrainRequest r = new TerrainRequest { Action = id, Macro = TerrainMacros.MacroFor(id, call.Slots) };
				foreach (KeyValuePair<string, string> kv in call.Slots)
				{
					r.Slots[kv.Key] = kv.Value;
				}
				if (!h.Run(r, out string message))
				{
					return StepResult.Fail(OpHelp.B(message, message));
				}
				return StepResult.Done(0, OpHelp.B(message, message));
			}
		});
	}

}

public sealed class TerrainBuildOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Build;

	public override Bilingual Name => new Bilingual("Build the terrain", "Construire le terrain");

	public override string[] ExamplesEn => new[] { "build the terrain", "build the terrain with a vertical exaggeration of 2", "make the model as a surface only" };

	public override string[] ExamplesFr => new[] { "construis le terrain", "construis le terrain avec une exagération verticale de 2", "fais le modèle en surface seulement" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("solid", SlotType.Bool), new SlotSpec("exaggeration", SlotType.Number).Range(0.01, 100), new SlotSpec("error", SlotType.Number).Range(0, 1000).In("m"), new SlotSpec("surface", SlotType.Choice).Of("exact", "adaptive"), new SlotSpec("baseDepth", SlotType.Number).Range(0.001, 100000).In("m")
	};

	protected override bool NeedsPick => true;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (OpHelp.HasAny(c, Lex.VerbUndo) || c.Has("redo", "refais"))
		{
			// "undo the terrain build": the word "build" names what is undone
			return null;
		}
		bool strongVerb = c.Has("build", "construct", "construis", "construire", "built", "construit", "construite");
		bool buildVerb = strongVerb || c.Has("rends", "rendre") && c.Has("precis", "precise", "precision", "exact", "exacte") || c.Has("make", "made", "create", "created", "generate", "generated", "cree", "creer", "genere", "generer", "fais", "faire", "lance", "calcule", "produce", "produis");
		bool slotCue = strongVerb && (c.Has("exaggeration", "exageration", "exagere", "exagerer", "exaggerated", "exageree", "solid", "solide", "accuracy", "accurate", "precision", "precis", "within", "tolerance"));
		bool wantVerb = c.Has("want", "like", "need", "veux", "voudrais", "aimerais", "souhaite") && (c.Has("solid", "solide", "exaggeration", "exageration") || c.HasPhrase("surface only") || c.HasPhrase("surface seulement") || c.HasPhrase("surface seule"));
		if (!(buildVerb || wantVerb) || !(TW.Noun(c) || slotCue) || TW.Other(c) || c.Has("report", "rapport", "export", "exporte", "exporter", "contour", "contours", "courbe", "courbes", "isolignes", "audit", "verify", "verifie"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		TerrainReader.BuildSlots(c, call);
		TW.Eat(c, "built", "made", "created", "generated", "construit", "construite", "run", "start", "now", "maintenant", "lance", "build", "make", "create", "generate", "construct", "construis", "construire", "cree", "creer", "genere", "generer", "fais", "faire", "lance", "calcule", "produce", "produis", "terrain", "model", "modele", "relief", "maquette", "surface", "solid", "solide", "block", "bloc", "dem", "mnt", "new", "nouveau");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, call);
	}

	protected override IEnumerable<SettingChange> Changes(IntentCall call) => IntentSettings.ForBuild(call.Slots);

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Build the terrain (TerrainBuild): you choose the area if none is chosen yet.", "Construire le terrain (TerrainBuild) : vous choisissez la zone si aucune n'est choisie.");
}

public sealed class TerrainUpdateOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Update;

	public override Bilingual Name => new Bilingual("Update the terrain", "Mettre à jour le terrain");

	public override string[] ExamplesEn => new[] { "update the terrain", "rebuild the model" };

	public override string[] ExamplesFr => new[] { "mets à jour le terrain", "reconstruis le modèle" };

	protected override bool ReadOnlyStep => false;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (OpHelp.HasAny(c, Lex.VerbUndo))
		{
			return null;
		}
		bool updateObject = TW.Noun(c) && !c.Has("redo") || c.Toks.Count <= 3 && c.Has("it", "le", "la", "ca", "cela", "that");
		if (!OpHelp.HasAny(c, Lex.VerbUpdate) && !c.Has("redo", "refais", "reconstruis", "reconstruire", "recalcule", "recalculer", "regenere", "regenerer") && !(c.Has("mets", "mettre", "met") && c.HasPhrase("a jour")) || !updateObject || TW.Other(c) || c.Has("report", "rapport"))
		{
			return null;
		}
		if (c.Has("redo", "refais") && !c.Has("update", "refresh", "rebuild", "actualise"))
		{
			return null;
		}
		TW.Eat(c, "a", "jour", "mets", "mettre", "met", "reconstruis", "reconstruire", "recalcule", "recalculer", "regenere", "regenerer", "update", "refresh", "rebuild", "actualise", "actualiser", "rafraichis", "rafraichir", "reactualise", "maj", "mets", "mettre", "jour", "reconstruis", "reconstruire", "terrain", "model", "modele", "relief", "maquette", "surface", "solid", "solide", "block", "bloc", "data", "donnees", "from", "depuis", "source", "sources", "files", "fichiers");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Update the terrain model from its data (TerrainUpdate); the objects that changed are replaced.", "Mettre à jour le modèle de terrain depuis ses données (TerrainUpdate) ; les objets modifiés sont remplacés.");
}

public sealed class TerrainAuditOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Audit;

	public override Bilingual Name => new Bilingual("Audit my data", "Auditer mes données");

	public override string[] ExamplesEn => new[] { "audit my data", "inspect the input files" };

	public override string[] ExamplesFr => new[] { "audite mes données", "inspecte les fichiers d'entrée" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = c.Has("audit", "audits", "audite", "auditer", "inspect", "inspecte", "inspecter", "examine", "examiner", "analyse", "analyze", "check", "controle", "controler", "verifie", "verifier", "vérifie");
		bool data = c.Has("data", "donnees", "file", "files", "fichier", "fichiers", "input", "inputs", "entree", "source", "sources", "tiles", "dalles", "lidar", "points");
		if (!verb || !(data || c.Has("audit", "audite", "auditer")) || c.Has("terrain", "model", "modele", "solid", "solide", "contour", "contours", "export", "report", "rapport") || TW.Other(c) && !c.Has("audit", "audite", "auditer"))
		{
			return null;
		}
		TW.Eat(c, "run", "lance", "lancer", "do", "perform", "fais", "faire", "un", "une", "an", "audit", "audits", "audite", "auditer", "inspect", "inspecte", "inspecter", "examine", "examiner", "analyse", "analyze", "check", "controle", "controler", "verifie", "verifier", "data", "donnees", "file", "files", "fichier", "fichiers", "input", "inputs", "entree", "entrees", "source", "sources", "tiles", "dalles", "lidar", "points", "before", "avant", "building", "construire", "loaded", "load", "charge", "charges", "chargee", "chargees", "imported", "importe", "importes", "i", "j", "ai", "have", "ve");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Audit the data files (TerrainAudit): format, coordinate system, gaps and tiles are checked; nothing is built.", "Auditer les fichiers de données (TerrainAudit) : format, système de coordonnées, trous et dalles sont contrôlés ; rien n'est construit.");
}

public sealed class TerrainVerifyOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Verify;

	public override Bilingual Name => new Bilingual("Verify the terrain", "Vérifier le terrain");

	public override string[] ExamplesEn => new[] { "verify the terrain", "validate the model" };

	public override string[] ExamplesFr => new[] { "vérifie le terrain", "valide le modèle" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = c.Has("verify", "verification", "validate", "check", "verifie", "verifier", "valide", "valider", "controle", "controler", "prove") || c.Has("valid", "correct", "watertight", "etanche", "right") && c.Has("is", "est", "are", "sont", "be", "etre") && TW.Noun(c);
		bool object1 = TW.Noun(c) || c.Has("result", "resultat", "build", "construction", "watertight", "etanche") || c.Toks.Count <= 3 && c.Has("it", "le", "la", "ca", "cela", "that");
		if (!verb || !object1 || TW.Other(c) || c.Has("data", "donnees", "files", "fichiers", "audit") || c.HasPhrase("site report") || c.HasPhrase("rapport du site"))
		{
			return null;
		}
		TW.Eat(c, "verify", "verification", "validate", "check", "verifie", "verifier", "valide", "valider", "controle", "controler", "prove", "report", "rapport", "result", "resultat", "build", "construction", "watertight", "etanche", "terrain", "model", "modele", "relief", "maquette", "surface", "solid", "solide", "block", "bloc", "dem", "mnt", "is", "est", "correct", "ok", "valid", "valide", "right", "are", "sont", "be", "etre", "it", "le", "la", "ca", "cela", "that");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Verify the terrain model (TerrainVerify): the ten guarantees are checked and the report is written next to the model.", "Vérifier le modèle de terrain (TerrainVerify) : les dix garanties sont contrôlées et le rapport est écrit à côté du modèle.");
}

public sealed class TerrainContoursOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Contours;

	public override Bilingual Name => new Bilingual("Draw contour lines", "Tracer les courbes de niveau");

	public override string[] ExamplesEn => new[] { "draw contour lines every 5 m", "add contours at 2 m intervals" };

	public override string[] ExamplesFr => new[] { "trace les courbes de niveau tous les 5 m", "ajoute des courbes de niveau avec un intervalle de 2 m" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("interval", SlotType.Number).Range(0.01, 10000).In("m") };

	protected override bool ReadOnlyStep => false;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool noun = c.Has("courbes", "courbe") && c.Has("intervalle", "equidistance", "niveau", "niveaux", "pas") || c.Has("contour", "contours", "isolines", "isohypses", "isolignes") || c.HasPhrase("courbes de niveau") || c.HasPhrase("courbe de niveau") || c.HasPhrase("level curves") || c.HasPhrase("equidistance") && c.Has("courbes", "courbe");
		bool verb = c.Has("draw", "make", "add", "create", "generate", "show", "display", "compute", "trace", "tracer", "dessine", "dessiner", "ajoute", "ajouter", "cree", "creer", "genere", "generer", "montre", "montrer", "affiche", "afficher", "fais", "faire", "calcule", "produce", "produis", "want", "need", "like", "veux", "voudrais", "besoin", "give", "donne");
		if (!noun || !verb || c.Has("hide", "cache", "masque", "masquer", "show") && c.Has("layer", "calque", "layers", "calques") || c.Has("set", "change", "mets", "mettre", "change") && c.Has("interval", "intervalle", "equidistance") && !c.Has("draw", "add", "make", "trace", "dessine", "ajoute", "fais") || c.Has("export", "exporte", "city", "ville", "render", "rendu") || c.Has("hide", "cache", "masque", "masquer", "remove", "supprime", "delete"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		Question q = TerrainReader.Interval(c, call);
		bool drawVerb = c.Has("draw", "make", "add", "create", "generate", "compute", "trace", "tracer", "dessine", "dessiner", "ajoute", "ajouter", "cree", "creer", "genere", "generer", "fais", "faire", "calcule", "produce", "produis");
		if (!drawVerb && !call.Has("interval"))
		{
			// "show the contours" names a layer that exists; only a spacing makes "show" a request to draw them
			return null;
		}
		TW.Eat(c, "display", "affiche", "afficher", "draw", "make", "add", "create", "generate", "show", "compute", "trace", "tracer", "dessine", "dessiner", "ajoute", "ajouter", "cree", "creer", "genere", "generer", "montre", "montrer", "fais", "faire", "calcule", "produce", "produis", "contour", "contours", "isolines", "isohypses", "isolignes", "lines", "line", "courbes", "courbe", "niveau", "level", "curves", "interval", "intervals", "intervalle", "intervalles", "every", "each", "tous", "toutes", "chaque", "equidistance", "spacing", "step", "pas", "at", "apart", "tout", "of", "de", "les", "des", "terrain", "model", "modele", "the", "with", "avec", "une", "un", "new", "nouvelles", "nouvelle", "mon", "my", "metres", "metre", "meters", "meter", "m", "cm", "mm", "centimetres", "centimeters", "centimetre", "centimetre");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, call, q);
	}

	protected override Bilingual PlanText(IntentCall call)
	{
		bool has = call.Has("interval");
		return OpHelp.B("Draw the contour lines (TerrainContours)" + (has ? " every " + OpHelp.Metres(call.Num("interval"), false) : "; the command suggests an interval for the relief") + ". The old contours of the model are replaced.", "Tracer les courbes de niveau (TerrainContours)" + (has ? " tous les " + OpHelp.Metres(call.Num("interval"), true) : " ; la commande propose un intervalle adapté au relief") + ". Les anciennes courbes du modèle sont remplacées.");
	}
}

public sealed class TerrainExportOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Export;

	public override Bilingual Name => new Bilingual("Export the terrain", "Exporter le terrain");

	public override string[] ExamplesEn => new[] { "export the terrain as STL", "save the model as a STEP file" };

	public override string[] ExamplesFr => new[] { "exporte le terrain en STL", "enregistre le modèle au format STEP" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("format", SlotType.Choice).Of(TerrainMacros.ExportFormats) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!OpHelp.HasAny(c, Lex.VerbExport) || c.Has("city", "ville", "buildings", "batiments", "building", "scene", "gltf", "glb", "usdz", "usda", "cityjson", "ifc", "report", "rapport", "preset", "settings", "reglages") || c.Has("tree", "trees", "arbre", "arbres", "plants", "plantes", "garden", "jardin", "sun", "soleil", "picture", "image", "animation"))
		{
			return null;
		}
		string fmt = TerrainReader.Format(c, out int fi, out int fj);
		bool noun = TW.Noun(c) || c.Has("contours", "courbes", "rhino") || c.HasPhrase("courbes de niveau");
		if (fmt == null && !noun)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		int verbIdx = OpHelp.IndexOfAny(c, Lex.VerbExport);
		c.Consume(verbIdx, verbIdx);
		TW.Eat(c, "terrain", "model", "modele", "relief", "maquette", "surface", "solid", "solide", "block", "bloc", "dem", "mnt", "as", "to", "en", "in", "file", "fichier", "format", "au", "sous", "export", "save", "write", "exporte", "exporter", "enregistre", "enregistrer", "ecris", "output", "contours", "courbes", "niveau", "de", "rhino", "a", "an", "un", "une");
		TW.Eat(c, TW.Politeness);
		if (fmt == null)
		{
			return Make(0.9, call, OpHelp.Choose("which-format", "In which format? For the terrain: OBJ, STL, PLY, 3MF, FBX, DXF, STEP, IGES, GeoTIFF, GeoJSON, 3DM or DWG.", "Dans quel format ? Pour le terrain : OBJ, STL, PLY, 3MF, FBX, DXF, STEP, IGES, GeoTIFF, GeoJSON, 3DM ou DWG.",
				("obj", "OBJ", "OBJ", "format", "obj"), ("stl", "STL", "STL", "format", "stl"), ("step", "STEP", "STEP", "format", "step"), ("3mf", "3MF", "3MF", "format", "3mf"), ("dxf", "DXF", "DXF", "format", "dxf"), ("3dm", "3DM (Rhino)", "3DM (Rhino)", "format", "3dm")));
		}
		c.Consume(fi, fj);
		call.Set("format", fmt);
		return Make(0.96, call);
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Export the terrain as " + call.Str("format").ToUpperInvariant() + " (TerrainExport): you choose the file name; the file is read back and measured. The document is not changed.", "Exporter le terrain en " + call.Str("format").ToUpperInvariant() + " (TerrainExport) : vous choisissez le nom du fichier ; le fichier est relu et mesuré. Le document n'est pas modifié.");
}

public sealed class TerrainProbeOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Probe;

	public override Bilingual Name => new Bilingual("Read an elevation", "Lire une altitude");

	public override string[] ExamplesEn => new[] { "what is the elevation here", "probe the height at a point" };

	public override string[] ExamplesFr => new[] { "quelle est l'altitude ici", "sonde la hauteur en un point" };

	protected override bool NeedsPick => true;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool probeVerb = c.Has("probe", "sonde", "sonder");
		bool what = probeVerb || c.Has("give", "donne", "donner", "tell", "dis") || c.Has("measure", "mesure", "mesurer", "read", "lis", "lire", "query", "interroge") || c.Fold(0) == "what" || c.Fold(0) == "quelle" || c.Fold(0) == "quel" || c.Fold(0) == "combien" || c.HasPhrase("what is") || c.HasPhrase("what s") || c.HasPhrase("how high") || c.HasPhrase("how tall") || c.HasPhrase("quelle est") || c.HasPhrase("quel est") || c.HasPhrase("a quelle") || c.HasPhrase("combien d altitude");
		bool noun = c.Has("elevation", "altitude", "height", "heights", "hauteur", "cote", "z") && !c.Has("tree", "arbre", "person", "personne", "building", "batiment", "wall", "mur", "her", "his", "him", "its") ;
		bool pointy = c.Has("here", "ici", "point", "there", "la", "terrain", "ground", "sol") || c.HasPhrase("at this point") || c.Has("probe", "sonde", "sonder", "elevation", "altitude");
		if (probeVerb && !TW.Other(c) && !c.Has("set", "mets", "make", "rends", "change"))
		{
			noun = true;
		}
		if (!what || !noun || !pointy || c.Has("set", "mets", "make", "rends", "change", "taller", "shorter", "plus") || TW.Other(c) && !c.Has("terrain", "ground", "sol"))
		{
			return null;
		}
		TW.Eat(c, "probe", "sonde", "sonder", "measure", "mesure", "mesurer", "read", "lis", "lire", "query", "interroge", "what", "quelle", "quel", "est", "is", "s", "how", "high", "tall", "elevation", "altitude", "height", "heights", "hauteur", "cote", "z", "here", "ici", "there", "la", "point", "at", "this", "ce", "cette", "en", "un", "a", "terrain", "ground", "sol", "one", "un", "une", "some", "of", "du", "de");
		TW.Eat(c, TW.Politeness);
		return Make(0.94, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Read the elevation of the terrain at a point you click (TerrainProbe).", "Lire l'altitude du terrain en un point que vous cliquez (TerrainProbe).");
}

public sealed class TerrainSettingsWindowOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.SettingsWindow;

	public override Bilingual Name => new Bilingual("Open the settings", "Ouvrir les réglages");

	public override string[] ExamplesEn => new[] { "open the settings", "show me all the options" };

	public override string[] ExamplesFr => new[] { "ouvre les réglages", "montre-moi toutes les options" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool noun = c.Has("settings", "setting", "options", "option", "preferences", "reglages", "reglage", "parametres", "parametre");
		bool verb = c.Has("open", "show", "display", "list", "view", "see", "ouvre", "ouvrir", "montre", "montrer", "affiche", "afficher", "liste", "voir", "edit");
		if (!noun || !verb || TW.Other(c) || c.Has("set", "change", "mets", "reset", "reinitialise") && !c.Has("open", "ouvre"))
		{
			return null;
		}
		TW.Eat(c, "window", "fenetre", "open", "show", "display", "list", "view", "see", "ouvre", "ouvrir", "montre", "montrer", "affiche", "afficher", "liste", "voir", "edit", "settings", "setting", "options", "option", "preferences", "reglages", "reglage", "parametres", "parametre", "all", "tous", "toutes", "tout", "toute", "window", "fenetre");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Open the list of every setting (TerrainSettings), with its search box.", "Ouvrir la liste de tous les réglages (TerrainSettings), avec sa zone de recherche.");
}

public sealed class TerrainUndoOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Undo;

	public override Bilingual Name => new Bilingual("Undo in Rhino", "Annuler dans Rhino");

	public override string[] ExamplesEn => new[] { "undo the terrain build", "undo the last Rhino command" };

	public override string[] ExamplesFr => new[] { "annule la construction du terrain", "annule la dernière commande de Rhino" };

	protected override bool ReadOnlyStep => false;

	/// <summary>"undo" with something Rhino-wide or terrain-wide named after it: the undo of the document, not of the last plan of the window.</summary>
	public static bool Targets(Clause c)
	{
		return c.Has("terrain", "model", "modele", "build", "construction", "rhino", "command", "commande", "export", "exportation", "contours", "courbes", "update", "mise") && !c.Has("material", "materials", "materiau", "matiere", "city", "ville", "tree", "arbre", "person", "personne");
	}

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!OpHelp.HasAny(c, Lex.VerbUndo) || !Targets(c) || c.Has("redo", "refais"))
		{
			return null;
		}
		TW.Eat(c, "undo", "revert", "rollback", "annule", "annuler", "defaire", "defais", "terrain", "model", "modele", "build", "construction", "rhino", "command", "commande", "export", "exportation", "contours", "courbes", "update", "mise", "jour", "last", "dernier", "derniere", "de");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Undo the last command in Rhino (Rhino's own Undo: the whole last command is taken back, not a part of it).", "Annuler la dernière commande dans Rhino (l'Annuler de Rhino : toute la dernière commande est annulée, pas une partie).");
}

public sealed class TerrainRedoOp : TerrainCommandOp
{
	public override string Id => TerrainMacros.Redo;

	public override Bilingual Name => new Bilingual("Redo in Rhino", "Rétablir dans Rhino");

	public override string[] ExamplesEn => new[] { "redo", "redo the last command" };

	public override string[] ExamplesFr => new[] { "refais", "rétablis la dernière commande" };

	protected override bool ReadOnlyStep => false;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool redo = c.Has("redo", "refais", "refaire", "retablis", "retablir", "reapplique") || c.HasPhrase("do it again") || c.HasPhrase("put it back");
		if (!redo || TW.Other(c) && !c.Has("terrain", "model", "modele") || c.Has("update", "rebuild", "refresh", "actualise"))
		{
			return null;
		}
		TW.Eat(c, "redo", "refais", "refaire", "retablis", "retablir", "reapplique", "do", "it", "again", "put", "back", "last", "dernier", "derniere", "command", "commande", "terrain", "model", "modele", "rhino", "build", "construction");
		TW.Eat(c, TW.Politeness);
		return Make(0.95, new IntentCall { Operation = Id });
	}

	protected override Bilingual PlanText(IntentCall call) => OpHelp.B("Redo the command that was just undone (Rhino's own Redo).", "Rétablir la commande qui vient d'être annulée (le Rétablir de Rhino).");
}

public sealed class TerrainSetOp : IntentOperation
{
	public override string Id => "terrain.set";

	public override string Module => "Terrain";

	public override Bilingual Name => new Bilingual("Change a setting", "Changer un réglage");

	public override string[] ExamplesEn => new[] { "set the exaggeration to 3", "change the contour interval to 10 m", "turn the solid off" };

	public override string[] ExamplesFr => new[] { "mets l'exagération à 3", "change l'équidistance des courbes à 10 m", "désactive le solide" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("setting", SlotType.Choice).Of(IntentSettings.TerrainSettingIds), new SlotSpec("value", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		string setting = TerrainReader.SettingOf(c, out int s1, out int s2);
		if (setting == null)
		{
			return null;
		}
		bool verb = c.Has("set", "change", "make", "use", "turn", "switch", "put", "adjust", "mets", "mettre", "change", "changer", "regle", "regler", "utilise", "utiliser", "passe", "active", "desactive", "activer", "desactiver", "allume", "eteins", "fixe", "ajuste", "prends", "enable", "disable", "choisis", "choose", "pick", "select");
		if (!verb || c.Has("build", "construis", "export", "exporte", "update", "draw", "trace", "dessine") && setting != "solid" || TW.Other(c) && setting != "solid" && setting != "surface")
		{
			return null;
		}
		if (c.Has("make", "create", "generate", "cree", "fais", "genere", "construct") && c.Has("terrain", "model", "modele", "relief", "maquette") && (setting == "solid" || setting == "surface" || setting == "base"))
		{
			// "make the terrain model with a solid base" builds the terrain; it does not change a setting
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		call.Set("setting", setting);
		Question q = TerrainReader.SettingValue(c, setting, call, s2);
		TW.Eat(c, "set", "change", "make", "use", "turn", "switch", "put", "adjust", "mets", "mettre", "changer", "regle", "regler", "utilise", "utiliser", "passe", "active", "desactive", "activer", "desactiver", "allume", "eteins", "fixe", "ajuste", "prends", "enable", "disable", "choisis", "choose", "pick", "select", "to", "a", "at", "the", "setting", "reglage", "value", "valeur", "on", "off", "base", "socle", "type", "mode", "of", "de", "du", "des", "vertical", "verticale", "times", "fois", "x", "metres", "meters", "metre", "meter", "m", "cm", "mm", "with", "avec", "without", "sans", "plain", "simple", "terrain", "model", "modele", "level", "niveau", "courbes", "contour", "contours", "interval", "intervalle", "equidistance", "exaggeration", "exageration", "exagerer", "exagere", "accuracy", "tolerance", "precision", "error", "erreur", "max", "maximale", "maximum", "scale", "echelle", "solid", "solide", "block", "bloc", "surface", "method", "methode");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, call, q);
	}

	public override string Validate(IntentCall call)
	{
		string basic = SlotValidator.Validate(this, call);
		if (basic != null)
		{
			return basic;
		}
		if (call.Has("setting") && call.Has("value"))
		{
			return IntentSettings.Validate(IntentSettings.ForTerrainSet(call.Str("setting"), call.Str("value")));
		}
		return null;
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		List<SettingChange> changes = IntentSettings.ForTerrainSet(call.Str("setting"), call.Str("value")).ToList();
		string error = IntentSettings.Validate(changes);
		if (error != null)
		{
			return PlanPart.Fail(OpHelp.B("The value cannot be used: " + error + ".", "La valeur est inutilisable : " + error + "."));
		}
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			ReadOnly = true,
			Text = new Bilingual("Change the setting: " + IntentSettings.Join(changes) + ". It is saved and used by the next command; nothing in the document changes.", "Changer le réglage : " + IntentSettings.JoinFr(changes) + ". Il est enregistré et utilisé par la prochaine commande ; rien ne change dans le document."),
			Run = host =>
			{
				ISettingsIntentHost sh = host.Service<ISettingsIntentHost>();
				if (sh == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change the settings.", "Cette session ne peut pas changer les réglages."));
				}
				string err = IntentSettings.ApplyTo(sh, changes);
				return err == null ? StepResult.Done(changes.Count, OpHelp.B("Saved. Say \"set it back\" with the old value to return to it, or use TerrainSettings.", "Enregistré. Redonnez l'ancienne valeur pour y revenir, ou utilisez TerrainSettings.")) : StepResult.Fail(OpHelp.B("A setting was refused: " + err + ".", "Un réglage a été refusé : " + err + "."));
			}
		});
	}
}

public sealed class TerrainLayersOp : IntentOperation
{
	public override string Id => "terrain.layers";

	public override string Module => "Terrain";

	public override Bilingual Name => new Bilingual("Show or hide layers", "Afficher ou masquer des calques");

	public override string[] ExamplesEn => new[] { "hide the contours", "show the grid", "turn off the trees layer" };

	public override string[] ExamplesFr => new[] { "cache les courbes de niveau", "affiche la grille", "masque le calque des arbres" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("group", SlotType.Choice).Of(LayerGroups.Ids.Concat(new[] { LayerGroups.All }).ToArray()), new SlotSpec("visible", SlotType.Bool)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool show = c.Has("show", "display", "reveal", "unhide", "montre", "montrer", "affiche", "afficher", "revele", "allume", "allumer", "enable", "active", "activer") || c.HasPhrase("turn on") || c.HasPhrase("switch on");
		bool hide = c.Has("hide", "hides", "cache", "cacher", "masque", "masquer", "eteins", "eteindre", "efface", "disable", "desactive", "desactiver") || c.HasPhrase("turn off") || c.HasPhrase("switch off");
		if (show == hide)
		{
			return null;
		}
		List<(string group, int first, int last)> groups = TerrainReader.GroupsOf(c, out bool everything);
		if (groups.Count == 0 && !everything)
		{
			return null;
		}
		if (c.Has("report", "rapport", "scale", "echelle", "options", "option", "settings", "setting", "reglages", "reglage", "parametres", "parametre") || c.HasPhrase("sun at") || c.HasPhrase("soleil a"))
		{
			return null;
		}
		if (c.Has("interval", "intervals", "spacing", "equidistance", "intervalle", "spring", "summer", "autumn", "fall", "winter", "printemps", "ete", "automne", "hiver") || c.Dates.Count > 0 || c.Quantities.Any(q => q.Kind == UnitKind.Length))
		{
			// "show contour lines with an interval of 25 cm" draws contours; it does not show a layer
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		string group = groups.Count > 0 ? groups[0].group : LayerGroups.All;
		if (groups.Count > 1)
		{
			Question which = Questions.Missing("which-layers", "Which layers do you mean? Say one kind at a time, for example \"hide the contours\".", "Quels calques voulez-vous dire ? Dites un seul genre à la fois, par exemple « cache les courbes de niveau ».");
			foreach ((string g, int a, int b) in groups)
			{
				LayerGroups.Group lg = LayerGroups.Find(g);
				which.Options.Add(new ChoiceOption { Id = g, Label = lg.Name, Set = { ["group"] = g } });
			}
			call.Set("visible", show ? "true" : "false");
			return Make(0.85, call, which);
		}
		if (everything)
		{
			if (hide)
			{
				return Make(0.85, call, OpHelp.Choose("which-layers", "Which layers? I do not hide everything at once, because the terrain would disappear too. Say for example \"hide the contours\" or \"hide the trees\".", "Quels calques ? Je ne masque pas tout d'un coup, car le terrain disparaîtrait aussi. Dites par exemple « cache les courbes de niveau » ou « cache les arbres »."));
			}
			group = LayerGroups.All;
		}
		else
		{
			c.Consume(groups[0].first, groups[0].last);
		}
		call.Set("group", group);
		call.Set("visible", show ? "true" : "false");
		TW.Eat(c, "enable", "active", "activer", "disable", "desactive", "desactiver", "show", "display", "reveal", "unhide", "montre", "montrer", "affiche", "afficher", "revele", "allume", "allumer", "hide", "hides", "cache", "cacher", "masque", "masquer", "eteins", "eteindre", "efface", "turn", "switch", "on", "off", "layer", "layers", "calque", "calques", "of", "des", "du", "de", "all", "tous", "toutes", "tout", "toute", "everything");
		TW.Eat(c, TW.Politeness);
		return Make(0.96, call);
	}

	/// <summary>The sentence that names the layers that were asked to change and did not, and why (empty when there are none).</summary>
	internal static Bilingual LayerSkipText(IList<LayerSkip> skipped)
	{
		if (skipped == null || skipped.Count == 0)
		{
			return OpHelp.B("", "");
		}
		List<string> current = skipped.Where(x => x.IsCurrent).Select(x => x.Path).ToList();
		List<string> other = skipped.Where(x => !x.IsCurrent).Select(x => x.Path).ToList();
		string en = "";
		string fr = "";
		if (current.Count > 0)
		{
			en += " Not hidden: " + string.Join(", ", current) + " (the current layer cannot be hidden; make another layer current first).";
			fr += " Non masqué : " + string.Join(", ", current) + " (le calque courant ne peut pas être masqué ; rendez d'abord un autre calque courant).";
		}
		if (other.Count > 0)
		{
			en += " Not changed: " + string.Join(", ", other) + " (Rhino refused the change).";
			fr += " Non modifié : " + string.Join(", ", other) + " (Rhino a refusé la modification).";
		}
		return OpHelp.B(en, fr);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		string group = call.Str("group");
		bool visible = call.Bool("visible");
		LayerGroups.Group g = LayerGroups.Find(group);
		Bilingual name = g != null ? g.Name : new Bilingual("every layer of Terrain Builder", "tous les calques de Terrain Builder");
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B((visible ? "Show " : "Hide ") + name.En + " (the layers of Terrain Builder with that name).", (visible ? "Afficher " : "Masquer ") + name.Fr + " (les calques de Terrain Builder de ce nom)."),
			Run = host =>
			{
				ILayerIntentHost h = host.Service<ILayerIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot show or hide layers.", "Cette session ne peut pas afficher ou masquer des calques."));
				}
				List<LayerSkip> skipped = new List<LayerSkip>();
				int n = h is ILayerIntentHostDetail detail ? detail.SetVisible(group, visible, skipped) : h.SetVisible(group, visible);
				Bilingual why = LayerSkipText(skipped);
				if (n <= 0 && skipped.Count == 0)
				{
					return StepResult.Done(0, OpHelp.B("There is no layer of that kind in this document; nothing changed.", "Il n'y a aucun calque de ce genre dans ce document ; rien n'a changé."));
				}
				string countEn = n.ToString(CultureInfo.InvariantCulture) + " layer(s) " + (visible ? "shown" : "hidden") + ".";
				string countFr = n.ToString(CultureInfo.InvariantCulture) + " calque(s) " + (visible ? "affiché(s)" : "masqué(s)") + ".";
				return StepResult.Done(n, OpHelp.B(countEn + why.En, countFr + why.Fr));
			}
		});
	}
}
