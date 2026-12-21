using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Materials;

namespace Terra.Intent;

internal static class MaterialBridge
{
	private static readonly string[] SurfaceWords = { "wall", "walls", "roof", "roofs", "ground", "grounds", "floor", "floors", "water", "glass", "facade", "facades", "mur", "murs", "toit", "toits", "toiture", "sol", "sols", "eau", "verre", "verres", "surface", "surfaces", "terrain", "paving", "pavement", "road", "roads", "route", "routes", "windows", "window", "fenetre", "fenetres", "terrace", "terrasse", "plancher", "facade" };

	private static readonly string[] MaterialWords = { "material", "materials", "materiau", "materiaux", "matiere", "matieres", "texture", "textures", "revetement" };

	private static readonly string[] OtherDomain = { "person", "people", "personne", "personnes", "man", "woman", "homme", "femme", "tree", "trees", "arbre", "arbres", "dog", "cat", "chien", "chat", "crowd", "foule", "sun", "soleil", "shadow", "shadows", "ombre", "ombres", "city", "ville", "export", "exporte", "lawn", "pelouse" };

	public static bool Surface(Clause c) => c.Has(SurfaceWords);

	public static bool MaterialWord(Clause c) => c.Has(MaterialWords);

	/// <summary>A colour word (red, rouge, bleue ...) is in the clause.</summary>
	public static bool NamesColour(Clause c) => c.Toks.Any(t => t.Kind == TokKind.Word && MaterialNl.ColourOf(t.Fold) != null);

	/// <summary>The request is a material, a colour or a pattern change ("make the roof terracotta", "paint the roof red"): not a question about the shape of a roof.</summary>
	public static bool IsMaterialRequest(Clause c)
	{
		MaterialIntent it = Parse(c);
		return it.Op == MaterialOp.Apply || it.Op == MaterialOp.Adjust || it.Op == MaterialOp.Clarify && it.Candidates != null && it.Candidates.Count > 1;
	}

	public static bool OtherNoun(Clause c) => c.Has(OtherDomain);

	public static MaterialIntent Parse(Clause c)
	{
		string text = string.Join(" ", c.Toks.Where(t => t.Kind != TokKind.Symbol || t.Raw == "%").Select(t => t.Raw));
		return MaterialNl.Parse(text, c.Lang == Lang.Fr);
	}

	public static bool RoofShape(Clause c)
	{
		if (!c.Has("roof", "roofs", "toit", "toits", "toiture"))
		{
			return false;
		}
		foreach (Tok t in c.Toks)
		{
			if (t.Kind == TokKind.Word && Lex.RoofShapes.ContainsKey(t.Fold))
			{
				return !c.Has("tiles", "tuiles", "slate", "ardoise", "gravel", "gravillons", "membrane", "zinc", "metal", "thatch", "chaume", "shingles", "bardeaux", "material", "materiau");
			}
		}
		return c.HasPhrase("deux pans") || c.HasPhrase("deux pentes");
	}

	public static string ScopeName(MaterialScope s)
	{
		switch (s)
		{
		case MaterialScope.AllWalls:
			return "walls";
		case MaterialScope.AllRoofs:
			return "roofs";
		case MaterialScope.AllGround:
			return "ground";
		case MaterialScope.AllWater:
			return "water";
		case MaterialScope.AllGlass:
			return "glass";
		case MaterialScope.Everything:
			return "everything";
		default:
			return "selection";
		}
	}

	public static MaterialScope ScopeOf(string name)
	{
		switch (name)
		{
		case "walls":
			return MaterialScope.AllWalls;
		case "roofs":
			return MaterialScope.AllRoofs;
		case "ground":
			return MaterialScope.AllGround;
		case "water":
			return MaterialScope.AllWater;
		case "glass":
			return MaterialScope.AllGlass;
		case "everything":
			return MaterialScope.Everything;
		default:
			return MaterialScope.Selection;
		}
	}

	/// <summary>"all the water", "toute l'eau", and "put gravel on the ground" with nothing selected name every surface of that kind.</summary>
	public static void WidenScope(Clause c, IntentContext ctx, MaterialIntent it)
	{
		if (it.Scope != MaterialScope.Selection)
		{
			return;
		}
		bool all = c.Has("all", "every", "each", "tous", "toutes", "tout", "toute", "chaque", "everything");
		bool selectionWord = c.Has("selected", "selection", "this", "these", "ce", "cette", "ces", "it", "selectionne", "selectionnee") || c.Toks.Any(t => t.Kind == TokKind.Word && t.Fold.StartsWith("selectionn", StringComparison.Ordinal));
		bool empty = !ctx.Selection.Any();
		if (!all && !(empty && !selectionWord))
		{
			return;
		}
		MaterialScope s = MaterialScope.Selection;
		if (c.Has("ground", "sol", "grounds"))
		{
			s = MaterialScope.AllGround;
		}
		else if (c.Has("water", "eau"))
		{
			s = MaterialScope.AllWater;
		}
		else if (c.Has("glass", "verre", "verres") && !c.Has("window") || c.Has("windows", "fenetres"))
		{
			s = MaterialScope.AllGlass;
		}
		else if (all && c.Has("wall", "walls", "mur", "murs", "facade", "facades"))
		{
			s = MaterialScope.AllWalls;
		}
		else if (all && c.Has("roof", "roofs", "toit", "toits", "toiture", "toitures"))
		{
			s = MaterialScope.AllRoofs;
		}
		else if (all && c.Has("everything", "tout", "objects", "objets"))
		{
			s = MaterialScope.Everything;
		}
		it.Scope = s;
	}

	public static Question NeedSurface(IntentContext ctx)
	{
		List<SceneItem> sel = ctx.Selection.ToList();
		if (sel.Count == 0)
		{
			return Questions.SelectFirst("the surface", "la surface");
		}
		if (sel.All(s => s.Kind == SceneKind.Person || s.Kind == SceneKind.Animal || s.Kind == SceneKind.Crowd || s.Kind == SceneKind.Tree))
		{
			return new Question { Id = "wrong-selection", Code = "E1114", Text = OpHelp.B("The selected object has no surface to put a material on. Select a wall, a roof or the ground.", "L'objet sélectionné n'a pas de surface où mettre un matériau. Sélectionnez un mur, un toit ou le sol.") };
		}
		return null;
	}

	private static readonly Dictionary<string, HashSet<string>> Words = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

	private static HashSet<string> WordsOf(PbrMaterial m)
	{
		lock (Words)
		{
			if (!Words.TryGetValue(m.Id, out HashSet<string> set))
			{
				set = new HashSet<string>(StringComparer.Ordinal);
				foreach (string s in m.KeywordsEn.Concat(m.KeywordsFr).Concat(new[] { m.NameEn, m.NameFr, m.Id.Replace('-', ' ') }))
				{
					foreach (string w in TextTools.Fold(s).Split(new[] { ' ', '-', '\'' , ',' }, StringSplitOptions.RemoveEmptyEntries))
					{
						set.Add(w);
					}
				}
				Words[m.Id] = set;
			}
			return set;
		}
	}

	/// <summary>True when every content word of the request is explained by the surfaces, the scope words or the words of the chosen material. A word that is not may have led the search to a look-alike.</summary>
	public static bool Grounded(Clause c, PbrMaterial m, out string stray)
	{
		stray = "";
		HashSet<string> own = WordsOf(m);
		foreach (Tok t in c.Toks)
		{
			if (t.Kind != TokKind.Word)
			{
				continue;
			}
			string f = t.Fold;
			if (Clause.IsFiller(f) || Lex.VerbMake.Contains(f) || Lex.VerbAdd.Contains(f) || Lex.VerbShow.Contains(f) || Array.IndexOf(SurfaceWords, f) >= 0 || Array.IndexOf(MaterialWords, f) >= 0 || Lex.AdjSelected.Contains(f) || Lex.Pronouns.Contains(f) || Lex.ClothesColours.ContainsKey(f) || LexAny(f))
			{
				continue;
			}
			bool found = own.Contains(f);
			if (!found)
			{
				foreach (string s in Lex.Singulars(f))
				{
					if (own.Contains(s))
					{
						found = true;
						break;
					}
				}
			}
			if (!found)
			{
				stray = t.Raw;
				return false;
			}
		}
		return true;
	}

	private static bool LexAny(string f)
	{
		return f == "all" || f == "every" || f == "each" || f == "everything" || f == "tous" || f == "toutes" || f == "tout" || f == "toute" || f == "chaque" || f == "put" || f == "use" || f == "using" || f == "utilise" || f == "utiliser" || f == "utilisez" || f == "utilisons" || f == "painted" || f == "peint" || f == "peinte" || f == "peints" || f == "peintes" || f == "coloured" || f == "colored" || f == "colore" || f == "cover" || f == "recouvre" || f == "couvre" || f == "paint" || f == "peins" || f == "apply" || f == "applique" || f == "with" || f == "avec" || f == "en" || f == "twice" || f == "bigger" || f == "smaller" || f == "plus" || f == "moins" || f == "fois" || f == "times" || f == "percent" || f == "mettre";
	}

	public static void ConsumeAll(Clause c)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			Tok t = c.Toks[i];
			if (t.Kind == TokKind.Word && (t.Fold == "not" || t.Fold == "pas" || t.Fold == "never" || t.Fold == "jamais" || t.Fold == "sans" || t.Fold == "without" || t.Fold == "don't"))
			{
				continue;
			}
			c.Consumed.Add(i);
		}
	}

	public static Question Options(MaterialIntent it, bool fr)
	{
		Question q = new Question { Id = "which-material", Code = "W1110", Text = new Bilingual(string.IsNullOrEmpty(it.Question) ? "Several materials fit. Which one?" : it.Question, string.IsNullOrEmpty(it.Question) ? "Plusieurs matériaux conviennent. Lequel ?" : it.Question) };
		foreach (string id in it.Candidates.Take(6))
		{
			PbrMaterial m = MaterialLibrary.Find(id);
			if (m != null)
			{
				q.Options.Add(new ChoiceOption { Id = id, Label = new Bilingual(m.NameEn, m.NameFr), Set = { ["material"] = id } });
			}
		}
		return q;
	}

	public static MaterialStyle Style(IntentCall call)
	{
		return new MaterialStyle();
	}
}

public sealed class MaterialApplyOp : IntentOperation
{
	public override string Id => "material.apply";

	public override string Module => "Materials";

	public override Bilingual Name => new Bilingual("Put a material on surfaces", "Mettre un matériau sur des surfaces");

	public override string[] ExamplesEn => MaterialOperations.All[0].ExamplesEn;

	public override string[] ExamplesFr => MaterialOperations.All[0].ExamplesFr;

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("material", SlotType.Text), new SlotSpec("scope", SlotType.Choice).Of("selection", "walls", "roofs", "ground", "water", "glass", "everything"), new SlotSpec("patternScale", SlotType.Number).Range(0.05, 20), new SlotSpec("rotation", SlotType.Number).Range(-360, 360), new SlotSpec("tint", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!MaterialBridge.Surface(c) && !MaterialBridge.MaterialWord(c) || MaterialBridge.OtherNoun(c) || MaterialBridge.RoofShape(c) || c.Has("sky", "ciel"))
		{
			return null;
		}
		if (c.Has("plants", "plant", "plantes", "plante", "garden", "gardens", "jardin", "jardins", "flowers", "fleurs") || c.Has("settings", "setting", "options", "reglages", "reglage", "parametres") || c.Has("build", "construct", "construis", "construire", "create", "generate", "cree", "genere") && c.Has("terrain", "relief", "maquette"))
		{
			// "open the settings window", "build the terrain with a solid block base": commands of the terrain, not a material
			return null;
		}
		MaterialIntent it = MaterialBridge.Parse(c);
		if (it.Op != MaterialOp.Apply && !(it.Op == MaterialOp.Clarify && it.Candidates.Count > 1 && string.IsNullOrEmpty(it.Tint)))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id, Payload = it };
		if (it.Op == MaterialOp.Clarify)
		{
			MaterialBridge.ConsumeAll(c);
			return Make(0.85, call, MaterialBridge.Options(it, c.Lang == Lang.Fr));
		}
		MaterialBridge.WidenScope(c, env.Context, it);
		call.Set("material", it.MaterialId);
		call.Set("scope", MaterialBridge.ScopeName(it.Scope));
		PbrMaterial chosen = MaterialLibrary.Find(it.MaterialId);
		string stray = "";
		bool grounded = chosen == null || MaterialBridge.Grounded(c, chosen, out stray);
		if (!grounded)
		{
			// another of the closest materials may explain every word of the request (a colour word is a tint on it): "corrugated steel painted black" is corrugated steel, tinted black (QC-8 m2)
			foreach (string id in it.Candidates.Take(4))
			{
				PbrMaterial alt = MaterialLibrary.Find(id);
				if (alt != null && alt.Id != chosen.Id && MaterialBridge.Grounded(c, alt, out string _))
				{
					chosen = alt;
					it.MaterialId = alt.Id;
					call.Set("material", alt.Id);
					it.Tint = MaterialNl.TintFor(c.Text, alt);
					grounded = true;
					break;
				}
			}
		}
		if (!grounded)
		{
			Question near = MaterialBridge.Options(it, c.Lang == Lang.Fr);
			near.Id = "closest-material";
			near.Text = OpHelp.B("I am not sure which material \"" + stray + "\" means. The closest in the library are:", "Je ne suis pas sûr du matériau que désigne « " + stray + " ». Les plus proches de la bibliothèque sont :");
			if (near.Options.Count == 0 && chosen != null)
			{
				near.Options.Add(new ChoiceOption { Id = chosen.Id, Label = OpHelp.B(chosen.NameEn, chosen.NameFr), Set = { ["material"] = chosen.Id } });
			}
			MaterialBridge.ConsumeAll(c);
			return Make(0.85, call, near);
		}
		if (Math.Abs(it.ScaleFactor - 1.0) > 1e-9)
		{
			call.Set("patternScale", it.ScaleFactor);
		}
		if (Math.Abs(it.RotationDeg) > 1e-9)
		{
			call.Set("rotation", it.RotationDeg);
		}
		if (!string.IsNullOrEmpty(it.Tint))
		{
			call.Set("tint", it.Tint);
		}
		MaterialBridge.ConsumeAll(c);
		if (it.Scope == MaterialScope.Selection)
		{
			Question q = MaterialBridge.NeedSurface(env.Context);
			if (q != null)
			{
				return Make(0.7, call, q);
			}
		}
		OpMatch done = Make(Math.Min(0.95, Math.Max(0.6, it.Confidence + 0.03)), call);
		if (!grounded)
		{
			done.Flags.Add("guessed");
			done.Score = Math.Min(done.Score, 0.8);
		}
		return done;
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		PbrMaterial m = MaterialLibrary.Find(call.Str("material"));
		if (m == null)
		{
			return PlanPart.Fail(OpHelp.B("That material is not in the library.", "Ce matériau n'est pas dans la bibliothèque."));
		}
		MaterialIntent it = call.Payload as MaterialIntent ?? new MaterialIntent { Op = MaterialOp.Apply, MaterialId = m.Id, Scope = MaterialBridge.ScopeOf(call.Str("scope")), Confidence = 0.9 };
		if (call.Payload == null)
		{
			it.ScaleFactor = call.Num("patternScale", 1.0);
			it.RotationDeg = call.Num("rotation", 0.0);
			it.Tint = call.Str("tint");
		}
		string scopeEn = ScopeText(call.Str("scope"), Lang.En), scopeFr = ScopeText(call.Str("scope"), Lang.Fr);
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Put " + m.NameEn + " on " + scopeEn + (call.Has("patternScale") ? ", pattern size × " + OpHelp.Format(call.Num("patternScale")) : "") + ". The material the objects had is kept so that Undo brings it back.", "Mettre " + m.NameFr + " sur " + scopeFr + (call.Has("patternScale") ? ", taille du motif × " + OpHelp.Format(call.Num("patternScale")) : "") + ". Le matériau précédent est conservé : Annuler le rétablit."),
			Run = host =>
			{
				IMaterialHost h = host.Service<IMaterialHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change materials.", "Cette session ne peut pas changer de matériaux."));
				}
				MaterialOperations.Outcome o = MaterialOperations.Execute(it, h, new MaterialStyle());
				return o.Done ? StepResult.Done(o.Changed, OpHelp.B(o.Text, o.Text)) : StepResult.Fail(OpHelp.B(o.Text, o.Text));
			}
		});
	}

	internal static string ScopeText(string scope, Lang lang)
	{
		bool fr = lang == Lang.Fr;
		switch (scope)
		{
		case "walls":
			return fr ? "tous les murs" : "all the walls";
		case "roofs":
			return fr ? "tous les toits" : "all the roofs";
		case "ground":
			return fr ? "tout le sol" : "all the ground";
		case "water":
			return fr ? "toute l'eau" : "all the water";
		case "glass":
			return fr ? "tout le verre" : "all the glass";
		case "everything":
			return fr ? "tous les objets" : "everything";
		default:
			return fr ? "les objets sélectionnés" : "the selected objects";
		}
	}
}

public sealed class MaterialAdjustOp : IntentOperation
{
	public override string Id => "material.adjust";

	public override string Module => "Materials";

	public override Bilingual Name => new Bilingual("Change size, rotation, shine or colour of a material", "Changer taille, rotation, brillance ou couleur d'un matériau");

	public override string[] ExamplesEn => MaterialOperations.All[1].ExamplesEn;

	public override string[] ExamplesFr => MaterialOperations.All[1].ExamplesFr;

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("scope", SlotType.Choice).Of("selection", "walls", "roofs", "ground", "water", "glass", "everything"), new SlotSpec("patternScale", SlotType.Number).Range(0.05, 20), new SlotSpec("rotation", SlotType.Number).Range(-360, 360), new SlotSpec("shine", SlotType.Number).Range(-0.5, 0.5), new SlotSpec("relief", SlotType.Number).Range(0, 10), new SlotSpec("tint", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool vocabulary = c.Has("texture", "textures", "pattern", "motif", "shiny", "shinier", "shine", "glossy", "glossier", "matte", "matt", "rough", "rougher", "smoother", "relief", "bump", "brillant", "brillante", "plus brillant", "brillance", "mat", "lisse", "rugueux", "material", "materiau", "matiere", "brillants", "dull", "duller", "sheen") || c.HasPhrase("plus brillant") || MaterialBridge.Surface(c) && MaterialBridge.NamesColour(c);
		if (!vocabulary || MaterialBridge.OtherNoun(c) || MaterialBridge.RoofShape(c))
		{
			return null;
		}
		MaterialIntent it = MaterialBridge.Parse(c);
		if (it.Op != MaterialOp.Adjust)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id, Payload = it };
		call.Set("scope", MaterialBridge.ScopeName(it.Scope));
		if (Math.Abs(it.ScaleFactor - 1.0) > 1e-9)
		{
			call.Set("patternScale", it.ScaleFactor);
		}
		if (Math.Abs(it.RotationDeg) > 1e-9)
		{
			call.Set("rotation", it.RotationDeg);
		}
		if (Math.Abs(it.RoughnessShift) > 1e-9)
		{
			call.Set("shine", it.RoughnessShift);
		}
		if (it.ReliefOff)
		{
			call.Set("relief", 0.0);
		}
		else if (Math.Abs(it.ReliefFactor - 1.0) > 1e-9)
		{
			call.Set("relief", it.ReliefFactor);
		}
		if (!string.IsNullOrEmpty(it.Tint))
		{
			call.Set("tint", it.Tint);
		}
		MaterialBridge.ConsumeAll(c);
		if (it.Scope == MaterialScope.Selection)
		{
			Question q = MaterialBridge.NeedSurface(env.Context);
			if (q != null)
			{
				return Make(0.7, call, q);
			}
		}
		return Make(Math.Min(0.93, Math.Max(0.6, it.Confidence)), call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		MaterialIntent it = call.Payload as MaterialIntent ?? new MaterialIntent { Op = MaterialOp.Adjust, Scope = MaterialBridge.ScopeOf(call.Str("scope")), Confidence = 0.9, ScaleFactor = call.Num("patternScale", 1.0), RotationDeg = call.Num("rotation", 0.0), RoughnessShift = call.Num("shine", 0.0), ReliefFactor = call.Has("relief") && call.Num("relief") > 0 ? call.Num("relief") : 1.0, ReliefOff = call.Has("relief") && call.Num("relief") == 0, Tint = call.Str("tint") };
		List<string> en = new List<string>(), fr = new List<string>();
		if (call.Has("patternScale"))
		{
			en.Add("pattern size × " + OpHelp.Format(call.Num("patternScale")));
			fr.Add("taille du motif × " + OpHelp.Format(call.Num("patternScale")));
		}
		if (call.Has("rotation"))
		{
			en.Add("turn the pattern " + OpHelp.Format(call.Num("rotation")) + "°");
			fr.Add("tourner le motif de " + OpHelp.Format(call.Num("rotation")) + "°");
		}
		if (call.Has("shine"))
		{
			en.Add(call.Num("shine") < 0 ? "shinier" : "duller");
			fr.Add(call.Num("shine") < 0 ? "plus brillant" : "plus mat");
		}
		if (call.Has("relief"))
		{
			en.Add("relief × " + OpHelp.Format(call.Num("relief")));
			fr.Add("relief × " + OpHelp.Format(call.Num("relief")));
		}
		if (call.Has("tint"))
		{
			en.Add("tint " + MaterialNl.ColourLabel(call.Str("tint"), false));
			fr.Add("teinte " + MaterialNl.ColourLabel(call.Str("tint"), true));
		}
		string scope = MaterialApplyOp.ScopeText(call.Str("scope"), Lang.En), scopeFr = MaterialApplyOp.ScopeText(call.Str("scope"), Lang.Fr);
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Adjust the material on " + scope + ": " + string.Join(", ", en) + ".", "Ajuster le matériau sur " + scopeFr + " : " + string.Join(", ", fr) + "."),
			Run = host =>
			{
				IMaterialHost h = host.Service<IMaterialHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change materials.", "Cette session ne peut pas changer de matériaux."));
				}
				MaterialOperations.Outcome o = MaterialOperations.Execute(it, h, new MaterialStyle());
				return o.Done ? StepResult.Done(o.Changed, OpHelp.B(o.Text, o.Text)) : StepResult.Fail(OpHelp.B(o.Text, o.Text));
			}
		});
	}
}

public sealed class MaterialUndoOp : IntentOperation
{
	public override string Id => "material.undo";

	public override string Module => "Materials";

	public override Bilingual Name => new Bilingual("Undo the last material change", "Annuler le dernier changement de matériau");

	public override string[] ExamplesEn => MaterialOperations.All[2].ExamplesEn;

	public override string[] ExamplesFr => MaterialOperations.All[2].ExamplesFr;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!c.Has("material", "materials", "materiau", "materiaux", "matiere", "texture") || !(OpHelp.HasAny(c, Lex.VerbUndo) || c.Has("restore", "restablis", "retablis", "revert", "remove", "enleve", "supprime", "previous", "precedent")))
		{
			return null;
		}
		MaterialBridge.ConsumeAll(c);
		return Make(0.94);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		MaterialIntent it = new MaterialIntent { Op = MaterialOp.Undo, Confidence = 0.95 };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Bring back the previous materials of the selected objects.", "Rétablir les matériaux précédents des objets sélectionnés."),
			Run = host =>
			{
				IMaterialHost h = host.Service<IMaterialHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change materials.", "Cette session ne peut pas changer de matériaux."));
				}
				MaterialOperations.Outcome o = MaterialOperations.Execute(it, h, new MaterialStyle());
				return o.Done ? StepResult.Done(o.Changed, OpHelp.B(o.Text, o.Text)) : StepResult.Fail(OpHelp.B(o.Text, o.Text));
			}
		});
	}
}

public sealed class MaterialListOp : IntentOperation
{
	public override string Id => "material.list";

	public override string Module => "Materials";

	public override Bilingual Name => new Bilingual("List the materials", "Lister les matériaux");

	public override string[] ExamplesEn => MaterialOperations.All[3].ExamplesEn;

	public override string[] ExamplesFr => MaterialOperations.All[3].ExamplesFr;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!(c.Has("material", "materials", "materiau", "materiaux", "matiere", "matieres", "catalogue", "catalog", "library", "bibliotheque") || c.Has("options") && c.Has("what", "which", "quels", "quelles")) || !c.Has("list", "liste", "lister", "show", "montre", "montrer", "affiche", "afficher", "what", "which", "quels", "quelles"))
		{
			return null;
		}
		MaterialIntent it = MaterialBridge.Parse(c);
		if (it.Op != MaterialOp.List)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id, Payload = it };
		MaterialBridge.ConsumeAll(c);
		return Make(0.93, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		MaterialIntent it = call.Payload as MaterialIntent ?? new MaterialIntent { Op = MaterialOp.List, Confidence = 0.9 };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			ReadOnly = true,
			Text = OpHelp.B("List the materials (nothing is changed).", "Lister les matériaux (rien n'est modifié)."),
			Run = host =>
			{
				IMaterialHost h = host.Service<IMaterialHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot show materials.", "Cette session ne peut pas montrer les matériaux."));
				}
				MaterialOperations.Outcome o = MaterialOperations.Execute(it, h, new MaterialStyle());
				return StepResult.Done(0, OpHelp.B(o.Text, o.Text));
			}
		});
	}
}

public sealed class SkySetOp : IntentOperation
{
	public override string Id => "sky.set";

	public override string Module => "Materials";

	public override Bilingual Name => new Bilingual("Set the sky", "Choisir le ciel");

	public override string[] ExamplesEn => MaterialOperations.All[4].ExamplesEn;

	public override string[] ExamplesFr => MaterialOperations.All[4].ExamplesFr;

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("sky", SlotType.Text) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool skyWord = c.Has("sky", "ciel", "skies");
		bool preset = c.HasPhrase("golden hour") || c.HasPhrase("heure doree") || c.HasPhrase("blue hour") || c.HasPhrase("heure bleue") || c.Has("overcast", "couvert", "stormy", "orageux", "moonlit");
		if ((!skyWord && !preset) || SunReader.IsQuestion(c) || c.Has("hours", "heures", "shadow", "ombres", "tree", "arbre", "person", "personne") && !skyWord)
		{
			return null;
		}
		MaterialIntent it = MaterialBridge.Parse(c);
		if (it.Op != MaterialOp.Sky || string.IsNullOrEmpty(it.SkyId))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id, Payload = it };
		call.Set("sky", it.SkyId);
		MaterialBridge.ConsumeAll(c);
		return Make(Math.Min(0.95, Math.Max(0.6, it.Confidence)), call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		SkySpec sky = SkyLibrary.Find(call.Str("sky"));
		if (sky == null)
		{
			return PlanPart.Fail(OpHelp.B("That sky is not in the sky set.", "Ce ciel n'est pas dans la série de ciels."));
		}
		MaterialIntent it = new MaterialIntent { Op = MaterialOp.Sky, SkyId = sky.Id, Confidence = 0.9 };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Set the sky to \"" + sky.NameEn + "\" (background and, if the setting is on, the lighting).", "Mettre le ciel sur « " + sky.NameFr + " » (fond et, si le réglage est activé, éclairage)."),
			Run = host =>
			{
				IMaterialHost h = host.Service<IMaterialHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot set the sky.", "Cette session ne peut pas régler le ciel."));
				}
				MaterialOperations.Outcome o = MaterialOperations.Execute(it, h, new MaterialStyle());
				return o.Done ? StepResult.Done(o.Changed, OpHelp.B(o.Text, o.Text)) : StepResult.Fail(OpHelp.B(o.Text, o.Text));
			}
		});
	}
}

/// <summary>Undo, never mind and help: handled by the session, they never become a plan that changes the document.</summary>
public sealed class MetaUndoOp : IntentOperation
{
	public override string Id => "meta.undo";

	public override string Module => "Intent";

	public override Bilingual Name => new Bilingual("Undo the last plan", "Annuler le dernier plan");

	public override string[] ExamplesEn => new[] { "undo", "undo that" };

	public override string[] ExamplesFr => new[] { "annule", "annule ça" };

	/// <summary>The most steps that one request takes back.</summary>
	public const int MaxSteps = 20;

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("count", SlotType.Integer).Range(1, MaxSteps) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!OpHelp.HasAny(c, Lex.VerbUndo) || c.Has("material", "materials", "materiau", "matiere") || c.Toks.Count > 7 || TerrainUndoOp.Targets(c))
		{
			return null;
		}
		int v = OpHelp.IndexOfAny(c, Lex.VerbUndo);
		c.Consume(v, v);
		IntentCall call = new IntentCall { Operation = Id };
		// "undo the last two things", "annule les 3 derniers changements" (QC-8 M4)
		Quantity steps = c.Quantities.FirstOrDefault(x => x.Kind == UnitKind.None && x.First > v);
		if (steps != null)
		{
			c.Consume(steps.First, steps.Last);
			if (!steps.IsInteger || steps.Value < 1 || steps.Value > MaxSteps)
			{
				call.Set("count", steps.Value);
				c.ConsumeWords("last", "dernier", "derniers", "derniere", "dernieres", "the", "le", "la", "les", "things", "thing", "steps", "step", "changes", "change", "actions", "action", "choses", "chose", "changements", "etapes", "etape", "modifications", "requests", "demandes", "plans");
				Question bad = OpHelp.Choose("undo-count", "I can take back from 1 to " + MaxSteps + " steps at once; " + OpHelp.Format(steps.Value) + " is outside that. How many?", "Je peux annuler de 1 à " + MaxSteps + " étapes à la fois ; " + OpHelp.Format(steps.Value) + " est hors de cette plage. Combien ?");
				bad.FreeSlot = "count";
				return Make(0.9, call, bad);
			}
			if (steps.Value > 1)
			{
				call.Set("count", steps.Value);
			}
		}
		c.ConsumeWords("that", "it", "ca", "cela", "last", "dernier", "derniers", "derniere", "dernieres", "the", "le", "la", "les", "please", "change", "changes", "changement", "changements", "action", "actions", "plan", "plans", "tout", "things", "thing", "steps", "step", "choses", "chose", "etapes", "etape", "modifications", "requests", "demandes");
		return Make(0.95, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		int n = call.Has("count") ? (int)call.Num("count") : 1;
		return PlanPart.Of(new PlanStep { Operation = Id, ReadOnly = true, Text = n > 1 ? OpHelp.B("Take back the last " + n + " plans that were applied.", "Annuler les " + n + " derniers plans appliqués.") : OpHelp.B("Take back the last plan that was applied.", "Annuler le dernier plan appliqué."), Run = host => StepResult.Done(0, OpHelp.B("Done.", "Fait.")) });
	}
}

public sealed class MetaCancelOp : IntentOperation
{
	public override string Id => "meta.cancel";

	public override string Module => "Intent";

	public override Bilingual Name => new Bilingual("Never mind", "Laisser tomber");

	public override string[] ExamplesEn => new[] { "never mind", "cancel that", "forget it" };

	public override string[] ExamplesFr => new[] { "laisse tomber", "oublie ça", "peu importe" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!IsCancel(c))
		{
			return null;
		}
		c.Consume(0, c.Toks.Count - 1);
		return Make(0.96);
	}

	public static bool IsCancel(Clause c)
	{
		string[] phrases = { "never mind", "nevermind", "forget it", "forget that", "cancel that", "cancel", "cancel it", "cancel the request", "stop that", "forget about it", "laisse tomber", "oublie ca", "oublie", "peu importe", "ca ne fait rien", "n y pense plus", "annule la demande", "annuler la demande", "laisse tomber ca", "ne fais rien", "cancel this", "cancel this request", "cancel the last request", "abandon", "abandon it", "abandon this request", "abandonne", "abandonne ca", "abandonne cette demande", "abandonne la demande", "annule cette demande", "annule tout ca" };
		string s = string.Join(" ", c.Toks.Where(t => t.Kind == TokKind.Word && t.Fold != "please" && t.Fold != "s").Select(t => t.Fold));
		return phrases.Contains(s);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		return PlanPart.Of(new PlanStep { Operation = Id, ReadOnly = true, Text = OpHelp.B("Drop the request; nothing is done.", "Abandonner la demande ; rien n'est fait."), Run = host => StepResult.Done(0, OpHelp.B("Dropped.", "Abandonné.")) });
	}
}

public sealed class MetaHelpOp : IntentOperation
{
	public override string Id => "meta.help";

	public override string Module => "Intent";

	public override Bilingual Name => new Bilingual("What can you do", "Ce que je sais faire");

	public override string[] ExamplesEn => new[] { "what can you do", "help", "help me with trees" };

	public override string[] ExamplesFr => new[] { "que sais-tu faire", "aide", "aide-moi avec les arbres" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("topic", SlotType.Text) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool help = c.Has("help", "aide", "aider", "aidez", "aide-moi") || c.HasPhrase("what can you do") || c.HasPhrase("what do you do") || c.HasPhrase("que sais tu faire") || c.HasPhrase("que peux tu faire") || c.HasPhrase("what can i say") || c.HasPhrase("que puis je dire") || c.HasPhrase("how do i");
		if (!help)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		string topic = HelpText.TopicOf(c);
		if (topic.Length > 0)
		{
			call.Set("topic", topic);
		}
		c.Consume(0, c.Toks.Count - 1);
		return Make(0.95, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		return PlanPart.Of(new PlanStep { Operation = Id, ReadOnly = true, Text = OpHelp.B("Show what the natural-language commands can do.", "Montrer ce que savent faire les commandes en langage naturel."), Run = host => StepResult.Done(0, OpHelp.B("Done.", "Fait.")) });
	}
}

/// <summary>Help text built from the registry, so it always lists exactly the operations that exist.</summary>
public static class HelpText
{
	private static readonly Dictionary<string, string> Topics = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "tree", "Flora" }, { "trees", "Flora" }, { "arbre", "Flora" }, { "arbres", "Flora" }, { "lawn", "Flora" }, { "pelouse", "Flora" }, { "sun", "Sun" }, { "soleil", "Sun" }, { "shadow", "Sun" }, { "ombre", "Sun" }, { "ombres", "Sun" },
		{ "people", "Figures" }, { "person", "Figures" }, { "personne", "Figures" }, { "personnes", "Figures" }, { "crowd", "Figures" }, { "foule", "Figures" }, { "animal", "Figures" }, { "animals", "Figures" }, { "city", "City" }, { "ville", "City" }, { "buildings", "City" }, { "batiments", "City" },
		{ "material", "Materials" }, { "materials", "Materials" }, { "materiaux", "Materials" }, { "sky", "Materials" }, { "ciel", "Materials" }, { "place", "AnyPlace" }, { "lieu", "AnyPlace" }, { "geometry", "Geometry" }, { "rotate", "Geometry" }, { "move", "Geometry" }
	};

	public static string TopicOf(Clause c)
	{
		foreach (Tok t in c.Toks)
		{
			if (t.Kind == TokKind.Word && Topics.TryGetValue(t.Fold, out string m))
			{
				return m;
			}
		}
		return "";
	}

	public static string Build(OperationRegistry reg, string topic, Lang lang)
	{
		bool fr = lang == Lang.Fr;
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		sb.Append(fr ? "Je comprends des demandes en français et en anglais. Voici ce que je sais faire :\n" : "I understand requests in English and French. Here is what I can do:\n");
		foreach (string module in reg.Modules)
		{
			if (topic.Length > 0 && !string.Equals(module, topic, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			sb.Append("\n").Append(module).Append(":\n");
			foreach (IntentOperation op in reg.All.Where(o => o.Module == module))
			{
				string ex = (fr ? op.ExamplesFr : op.ExamplesEn).FirstOrDefault() ?? "";
				sb.Append("  - ").Append(op.Name.Get(lang));
				if (op.Availability == Availability.NotYet)
				{
					sb.Append(fr ? " (pas disponible dans cette session)" : " (not available in this session)");
				}
				else if (ex.Length > 0)
				{
					sb.Append(" : « ").Append(ex).Append(" »");
				}
				sb.Append("\n");
			}
		}
		sb.Append(fr ? "\nRien n'est modifié avant que vous ayez vu le plan et confirmé." : "\nNothing changes until you have seen the plan and confirmed it.");
		return sb.ToString();
	}
}

/// <summary>An operation of a module that is not built yet: it recognises the request and says so honestly instead of doing something else.</summary>
public sealed class NotYetOp : IntentOperation
{
	private readonly string _id;

	private readonly string _module;

	private readonly Bilingual _name;

	private readonly string[] _en;

	private readonly string[] _fr;

	private readonly Func<Clause, bool> _gate;

	public NotYetOp(string id, string module, Bilingual name, string[] en, string[] fr, Func<Clause, bool> gate)
	{
		_id = id;
		_module = module;
		_name = name;
		_en = en;
		_fr = fr;
		_gate = gate;
	}

	public override string Id => _id;

	public override string Module => _module;

	public override Bilingual Name => _name;

	public override string[] ExamplesEn => _en;

	public override string[] ExamplesFr => _fr;

	public override Availability Availability => Availability.NotYet;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!_gate(c) || !IsRequest(c))
		{
			return null;
		}
		c.Consume(0, c.Toks.Count - 1);
		OpMatch m = Make(0.92);
		m.Unavailable = true;
		return m;
	}

	private static readonly HashSet<string> Openers = new HashSet<string>(StringComparer.Ordinal) { "when", "where", "what", "how", "which", "who", "is", "are", "do", "does", "can", "could", "would", "please", "give", "show", "tell", "make", "design", "render", "export", "switch", "get", "need", "want", "i", "quel", "quelle", "quels", "quelles", "quand", "ou", "comment", "combien", "est", "y", "peux", "pouvez", "donne", "montre", "dis", "fais", "dessine", "passe", "exporte", "je", "il", "affiche", "a", "ai", "veux", "voudrais", "mets", "cree", "genere", "lance", "start", "run", "any", "est-ce", "ya", "faut", "recommend", "recommande", "recommander", "suggest", "suggere", "propose", "conseille", "advise", "animate", "anime", "animer", "animez", "use", "utilise", "utiliser", "switch", "give", "pass" };

	private static readonly HashSet<string> NounStarters = new HashSet<string>(StringComparer.Ordinal) { "rendu", "alea", "aleas", "sol", "real", "realtime", "temps", "look", "aspect", "raytraced", "site", "rapport", "report", "weather", "meteo", "forecast", "previsions", "prevision", "soil", "flood", "earthquake", "earthquakes", "seisme", "seismes", "hazards", "hazard", "risque", "risques", "climate", "climat", "rainfall", "rain", "pluie", "temperature", "temperatures", "wind", "vent", "plants", "plantes", "garden", "jardin" };

	private static readonly HashSet<string> Copulas = new HashSet<string>(StringComparer.Ordinal) { "is", "are", "was", "were", "be", "been", "will", "est", "sont", "etait", "etaient", "sera", "seront", "serait" };

	/// <summary>A sentence that only mentions the weather is not a request for a weather report.</summary>
	public static bool IsRequest(Clause c)
	{
		int i = 0;
		while (i < c.Toks.Count && c.Toks[i].Kind == TokKind.Word && (c.Fold(i) == "please" || c.Fold(i) == "s" || c.Fold(i) == "can" || c.Fold(i) == "could" || c.Fold(i) == "you") && i < 2)
		{
			if (c.Fold(i) == "please")
			{
				i++;
				continue;
			}
			break;
		}
		if (c.Toks.Count == 0)
		{
			return false;
		}
		string f = c.Fold(i);
		// a noun phrase with no verb and no "is" ("site report for a town in imperial units", "earthquake risk at a named place") is a short way to ask for it; "the weather is nice" is not
		int start = i;
		while (start < c.Toks.Count - 1 && c.Toks[start].Kind == TokKind.Word && (c.Fold(start) == "the" || c.Fold(start) == "le" || c.Fold(start) == "la" || c.Fold(start) == "les" || c.Fold(start) == "l" || c.Fold(start) == "un" || c.Fold(start) == "une" || c.Fold(start) == "des" || c.Fold(start) == "my" || c.Fold(start) == "mon" || c.Fold(start) == "ma"))
		{
			start++;
		}
		string head = c.Fold(start);
		bool questionForm = c.HasPhrase("est il") || c.HasPhrase("est ce") || c.HasPhrase("sont ils");
		if (!Openers.Contains(f) && NounStarters.Contains(head) && (questionForm || !c.Toks.Any(t => t.Kind == TokKind.Word && Copulas.Contains(t.Fold))) && c.Toks.Count <= 18 && !c.Toks.Any(t => t.Kind == TokKind.Word && Lex.VerbStarters.Contains(t.Fold)))
		{
			return true;
		}
		return Openers.Contains(f) && !(f == "il" && c.Fold(i + 1) == "fait" && c.Fold(i + 2) != "quel") && !(f == "a" && false) || c.Toks.Any(t => t.Kind == TokKind.Word && Lex.VerbStarters.Contains(t.Fold));
	}

	internal Func<Clause, bool> Gate => _gate;

	private static string ModuleNameFr(string module)
	{
		switch (module)
		{
		case "Environment":
			return "du site (météo, climat, sol, risques)";
		case "Plants":
			return "des plantes et du jardin";
		case "Render":
			return "de rendu";
		default:
			return module;
		}
	}

	public Bilingual Honest()
	{
		return new Bilingual("\"" + _name.En + "\" is not available in this session: the " + _module + " tools are not connected here. Nothing was done.", "« " + _name.Fr + " » n'est pas disponible dans cette session : les outils " + ModuleNameFr(_module) + " n'y sont pas connectés. Rien n'a été fait.");
	}
}

/// <summary>
/// An operation of another module that is carried out by that module's own command (the site report window for the environment data).
/// It answers the same requests as the stand-in it replaces; the plan names the command and the module's own consent questions still apply.
/// </summary>
public sealed class ModuleCommandOp : IntentOperation
{
	private readonly NotYetOp _like;

	private readonly Bilingual _plan;

	public ModuleCommandOp(NotYetOp like, Bilingual plan)
	{
		_like = like;
		_plan = plan;
	}

	/// <summary>The values of the request that this operation carries into its window: place, time, size, species, light ...</summary>
	public override IReadOnlyList<SlotSpec> Slots => ModuleReaders.SlotsOf(Id);

	public override string Id => _like.Id;

	public override string Module => _like.Module;

	public override Bilingual Name => _like.Name;

	public override string[] ExamplesEn => _like.ExamplesEn;

	public override string[] ExamplesFr => _like.ExamplesFr;

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!_like.Gate(c) || !NotYetOp.IsRequest(c))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		Question q = ModuleReaders.Read(Id, c, env, call);
		c.Consume(0, c.Toks.Count - 1);
		return Make(0.92, call, q);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		string id = Id;
		List<SettingChange> changes = IntentSettings.ForModule(id, call.Slots);
		string invalid = IntentSettings.Validate(changes);
		if (invalid != null)
		{
			return PlanPart.Fail(OpHelp.B("A value of the request cannot be used: " + invalid + ".", "Une valeur de la demande est inutilisable : " + invalid + "."));
		}
		Bilingual text = changes.Count == 0 ? _plan : new Bilingual(_plan.En + " " + IntentSettings.Describe(changes), _plan.Fr + " " + IntentSettings.DescribeFr(changes));
		return PlanPart.Of(new PlanStep
		{
			Operation = id,
			ReadOnly = true,
			Text = text,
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
				IModuleIntentHost h = host.Service<IModuleIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot open the " + Module + " tools.", "Cette session ne peut pas ouvrir les outils du module " + Module + "."));
				}
				return h.Run(id, call.Slots, out string message) ? StepResult.Done(0, OpHelp.B(message, message)) : StepResult.Fail(OpHelp.B(message, message));
			}
		});
	}
}

/// <summary>
/// The environment operations, wired to the site data module's own command. The plug-in registers it because it knows that module is built;
/// the library keeps the stand-ins so that a build without that module still answers honestly.
/// </summary>
public sealed class EnvironmentCommandModule : IIntentModule
{
	public string Name => "Environment";

	public IEnumerable<IntentOperation> Operations
	{
		get
		{
			foreach (IntentOperation s in BuiltinOperations.Stubs())
			{
				NotYetOp stub = s as NotYetOp;
				if (stub == null || !stub.Id.StartsWith("env.", StringComparison.Ordinal))
				{
					continue;
				}
				yield return new ModuleCommandOp(stub, new Bilingual("Open the site report window (TerrainReport) for the weather, climate, soil and hazards of the place. It asks before any online service is used; with online access off, nothing is sent.", "Ouvrir la fenêtre du rapport de site (TerrainReport) pour la météo, le climat, le sol et les risques du lieu. Elle demande avant tout service en ligne ; avec l'accès en ligne désactivé, rien n'est envoyé."));
			}
		}
	}
}

/// <summary>The render operations, wired to the render module's own commands (image, animation, scene export, real-time look).</summary>
public sealed class RenderCommandModule : IIntentModule
{
	public string Name => "Render";

	public IEnumerable<IntentOperation> Operations
	{
		get
		{
			foreach (IntentOperation s in BuiltinOperations.Stubs())
			{
				NotYetOp stub = s as NotYetOp;
				if (stub == null || !stub.Id.StartsWith("render.", StringComparison.Ordinal))
				{
					continue;
				}
				Bilingual plan;
				switch (stub.Id)
				{
				case "render.image":
					plan = new Bilingual("Open the image rendering (TerrainRenderImage): you choose the size and the quality.", "Ouvrir le rendu d'image (TerrainRenderImage) : vous choisissez la taille et la qualité.");
					break;
				case "render.animation":
					plan = new Bilingual("Open the animation rendering (TerrainRenderAnimation): you choose the kind of movie.", "Ouvrir le rendu d'animation (TerrainRenderAnimation) : vous choisissez le type de film.");
					break;
				case "render.export":
					plan = new Bilingual("Open the scene export (TerrainExportScene): you choose the format (glTF, USDZ, USDA) and the file.", "Ouvrir l'export de scène (TerrainExportScene) : vous choisissez le format (glTF, USDZ, USDA) et le fichier.");
					break;
				default:
					plan = new Bilingual("Switch to the real-time look (TerrainLook).", "Passer à l'aspect en temps réel (TerrainLook).");
					break;
				}
				yield return new ModuleCommandOp(stub, plan);
			}
		}
	}
}

/// <summary>The plant operations, wired to the garden tools of the plants module.</summary>
public sealed class PlantsCommandModule : IIntentModule
{
	public string Name => "Plants";

	public IEnumerable<IntentOperation> Operations
	{
		get
		{
			foreach (IntentOperation s in BuiltinOperations.Stubs())
			{
				NotYetOp stub = s as NotYetOp;
				if (stub == null || !stub.Id.StartsWith("plants.", StringComparison.Ordinal))
				{
					continue;
				}
				Bilingual plan = new Bilingual("Open the garden tools (TerrainGarden): the plants that suit the place, by climate and hardiness, and the garden plan. It works offline.", "Ouvrir les outils de jardin (TerrainGarden) : les plantes qui conviennent au lieu, selon le climat et la rusticité, et le plan du jardin. Fonctionne hors ligne.");
				yield return new ModuleCommandOp(stub, plan);
			}
		}
	}
}

public static class BuiltinOperations
{
	public static IEnumerable<IntentOperation> Create()
	{
		// the modules that exist
		yield return new RotateToPeersOp();
		yield return new RotateOp();
		yield return new MoveOp();
		yield return new ScaleOp();
		yield return new FigureAddPersonOp();
		yield return new FigureAddAnimalOp();
		yield return new FigureAddCrowdOp();
		yield return new FigureEditOp();
		yield return new FloraAddTreeOp();
		yield return new FloraAddLawnOp();
		yield return new FloraEditTreeOp();
		yield return new FloraEditLawnOp();
		yield return new SunSetOp();
		yield return new SunStudyOp();
		yield return new SunSeriesOp();
		yield return new SunQueryOp();
		yield return new CityEditOp();
		yield return new CityUpdateOp();
		yield return new CityExportOp();
		yield return new CityReportOp();
		yield return new CityBuildOp();
		yield return new PlaceLocateOp();
		yield return new PlaceProvidersOp();
		yield return new MaterialApplyOp();
		yield return new MaterialAdjustOp();
		yield return new MaterialUndoOp();
		yield return new MaterialListOp();
		yield return new SkySetOp();
		// the terrain itself: build, update, audit, verify, contours, export, probe, settings, undo, redo, layers
		yield return new TerrainBuildOp();
		yield return new TerrainUpdateOp();
		yield return new TerrainAuditOp();
		yield return new TerrainVerifyOp();
		yield return new TerrainContoursOp();
		yield return new TerrainExportOp();
		yield return new TerrainProbeOp();
		yield return new TerrainSettingsWindowOp();
		yield return new TerrainUndoOp();
		yield return new TerrainRedoOp();
		yield return new TerrainSetOp();
		yield return new TerrainLayersOp();
		yield return new MetaUndoOp();
		yield return new MetaCancelOp();
		yield return new MetaHelpOp();
		// stand-ins of the modules that may be missing from a session: they say so honestly until the real operation is registered
		foreach (IntentOperation stub in Stubs())
		{
			yield return stub;
		}
	}

	public static readonly string[] ExpectedStubIds = { "env.report", "env.weather", "env.soil", "env.hazards", "plants.suggest", "plants.garden", "render.image", "render.animation", "render.export", "render.look" };

	public static IEnumerable<IntentOperation> Stubs()
	{
		yield return new NotYetOp("env.report", "Environment", new Bilingual("Site report", "Rapport du site"), new[] { "give me the site report" }, new[] { "donne-moi le rapport du site" }, c => (c.Has("site") || c.Has("terrain", "lieu")) && c.Has("report", "rapport") && !c.Has("city", "ville"));
		yield return new NotYetOp("env.weather", "Environment", new Bilingual("Weather and climate of the site", "Météo et climat du site"), new[] { "what is the weather like here" }, new[] { "quel temps fait-il ici" }, c => c.Has("weather", "meteo", "climate", "climat", "temperature", "rain", "pluie", "precipitation", "precipitations", "rainfall", "pluviometrie", "snowfall", "wind", "vent") || c.HasPhrase("quel temps") || c.HasPhrase("temps fait"));
		yield return new NotYetOp("env.soil", "Environment", new Bilingual("Soil of the site", "Sol du site"), new[] { "what is the soil here" }, new[] { "quel est le sol ici" }, c => (c.Has("soil", "soils", "pedologie") || c.Has("sol") && (c.Has("quel", "quelle", "quels", "ici", "donne", "montre", "affiche", "dis", "renseigne", "decris", "analyse") || c.Has("est") && c.Has("il")) || c.HasPhrase("type de sol")) && !c.Has("plants", "plant", "plantes", "plante", "garden", "jardin", "flowers", "fleurs"));
		yield return new NotYetOp("env.hazards", "Environment", new Bilingual("Natural hazards of the site", "Risques naturels du site"), new[] { "is there a flood risk" }, new[] { "y a-t-il un risque d'inondation" }, c => c.Has("flood", "inondation", "hazard", "hazards", "earthquake", "seisme", "landslide", "glissement", "risque", "risques", "alea", "aleas") || c.HasPhrase("flood risk"));
		yield return new NotYetOp("plants.suggest", "Plants", new Bilingual("Suggest plants for the place", "Suggérer des plantes pour le lieu"), new[] { "which plants suit my garden" }, new[] { "quelles plantes conviennent à mon jardin" }, c => c.Has("plants", "plantes", "flowers", "fleurs", "shrubs", "arbustes") && (c.Has("which", "what", "suit", "grow", "quelles", "quels", "conviennent", "poussent", "choose", "choisir", "recommend", "recommande", "like", "love", "aiment", "prefer", "preferent") || c.Has("for", "pour") && !c.Has("add", "put", "place", "plant", "ajoute", "plante", "mets", "pose", "insert", "design", "dessine", "plan", "concois", "amenage", "layout", "create", "cree", "draw")));
		yield return new NotYetOp("plants.garden", "Plants", new Bilingual("Design a garden", "Dessiner un jardin"), new[] { "design a garden for me" }, new[] { "dessine-moi un jardin" }, c => c.Has("garden", "jardin") && c.Has("design", "plan", "dessine", "concois", "conçois", "amenage", "layout", "create", "cree") && !c.Has("lawn", "pelouse"));
		yield return new NotYetOp("render.image", "Render", new Bilingual("Render an image", "Faire un rendu"), new[] { "render an image" }, new[] { "fais un rendu" }, c => (c.Has("render", "rendu") && !c.Has("export", "exporte", "animation", "look") && !c.HasPhrase("temps reel") && !c.HasPhrase("real time")) && !c.Has("rends", "turntable") || c.HasPhrase("photo realistic") || c.HasPhrase("photorealistic") || c.Has("rends", "rendez") && c.Has("vue", "image", "scene", "paysage", "panorama") && !c.Has("plus", "moins", "fois", "aussi", "trop", "export", "exporte", "animation"));
		yield return new NotYetOp("render.animation", "Render", new Bilingual("Render an animation", "Faire une animation"), new[] { "make a turntable animation" }, new[] { "fais une animation en rotation" }, c => c.Has("animation", "turntable", "video", "animate", "animer", "anime", "animez") || c.HasPhrase("tour de table") || c.HasPhrase("en rotation") && c.Has("animation"));
		yield return new NotYetOp("render.export", "Render", new Bilingual("Export the scene (glTF, USDZ)", "Exporter la scène (glTF, USDZ)"), new[] { "export the scene as glTF", "export to USDZ" }, new[] { "exporte la scène en glTF", "exporte en USDZ" }, c => c.Has("export", "exporte", "exporter") && (c.Has("scene", "usdz", "usda", "gltf", "glb", "obj") && !c.Has("city", "ville", "buildings", "batiments", "cityjson", "ifc", "dxf") && !(c.Has("obj") && !c.Has("scene", "usdz", "usda", "gltf", "glb") && TW.Noun(c))));
		yield return new NotYetOp("render.look", "Render", new Bilingual("Real-time look", "Aspect en temps réel"), new[] { "switch to the real-time look" }, new[] { "passe au rendu temps réel" }, c => c.HasPhrase("real time") || c.HasPhrase("realtime") || c.HasPhrase("temps reel") || c.Has("look", "aspect") && c.Has("raytraced", "raytracing", "rendered") || c.Has("look", "aspect") && (c.HasPhrase("lancer de rayons") || c.HasPhrase("ray traced")));
	}
}
