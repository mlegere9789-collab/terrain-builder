using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Flora;

namespace Terra.Intent;

internal static class FloraReader
{
	/// <summary>The tree species a clause names. Null means none; more than one candidate means the name is general ("oak").</summary>
	public static Mention<string> Species(Clause c)
	{
		foreach (Mention<string> m in Lex.FindSpecies(c))
		{
			// "not an oak": the word was ruled out
			if (m.Key.Split(' ').Any(w => c.Excluded.Contains(w)) || c.Excluded.Any(e => Lex.Singulars(e).Contains(m.Key)))
			{
				continue;
			}
			return m;
		}
		return null;
	}

	public static Question WhichSpecies(Mention<string> m)
	{
		Question q = new Question { Id = "which-species", Code = "W1110", Text = OpHelp.B("Several trees go by that name. Which one?", "Plusieurs arbres portent ce nom. Lequel ?") };
		foreach (string id in m.Candidates.Take(12))
		{
			TreeSpecies sp = SpeciesLibrary.Find(id);
			if (sp != null)
			{
				q.Options.Add(new ChoiceOption { Id = id, Label = OpHelp.B(sp.NameEn, sp.NameFr), Set = { ["species"] = id } });
			}
		}
		q.FreeSlot = "species";
		return q;
	}

	public static Question NoSpecies()
	{
		Question q = new Question { Id = "which-species", Code = "W1110", Text = OpHelp.B("Which tree? Say its name, for example English oak, olive tree, ginkgo or baobab. The list holds trees from every continent.", "Quel arbre ? Donnez son nom, par exemple chêne pédonculé, olivier, ginkgo ou baobab. La liste contient des arbres de tous les continents.") };
		q.FreeSlot = "species";
		return q;
	}

	public static string Describe(string id, Lang lang)
	{
		TreeSpecies sp = SpeciesLibrary.Find(id);
		return sp == null ? id : (lang == Lang.Fr ? sp.NameFr : sp.NameEn);
	}
}

public sealed class FloraAddTreeOp : IntentOperation
{
	public override string Id => "flora.add_tree";

	public override string Module => "Flora";

	public override Bilingual Name => new Bilingual("Plant trees", "Planter des arbres");

	public override string[] ExamplesEn => new[] { "plant a 12 m English oak", "plant 20 olive trees in a row", "plant three jacarandas" };

	public override string[] ExamplesFr => new[] { "plante un chêne pédonculé de 12 m", "plante 20 oliviers en ligne", "plante trois jacarandas" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("species", SlotType.Choice).Of(SpeciesLibrary.Ids.ToArray()), new SlotSpec("height", SlotType.Number).Range(0.5, 120).In("m"), new SlotSpec("count", SlotType.Integer).Range(1, 5000),
		new SlotSpec("pattern", SlotType.Choice).Of("random", "row", "grid"), new SlotSpec("season", SlotType.Choice).Of("auto", "spring", "summer", "autumn", "winter")
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool plant = OpHelp.HasAny(c, Lex.VerbPlant);
		bool add = OpHelp.HasAny(c, Lex.VerbAdd) && !OpHelp.HasAny(c, Lex.VerbRemove);
		Mention<string> sp = FloraReader.Species(c);
		int treeNoun = OpHelp.IndexOfAny(c, Lex.NounTree);
		if (!plant && !(add && (sp != null || treeNoun >= 0)))
		{
			return null;
		}
		if (OpHelp.HasAny(c, Lex.VerbRemove) && !plant)
		{
			return null;
		}
		if (!plant && add && sp == null && treeNoun >= 0 && OpHelp.IsDefiniteBefore(c, treeNoun))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		// a tree named in full ("put a Chilean wine palm on the terrace") outranks a material reading of the place it goes (QC-8)
		double score = plant ? 0.95 : sp != null && sp.Candidates.Count == 1 && !MaterialBridge.MaterialWord(c) ? 0.96 : 0.88;
		int verb = plant ? OpHelp.IndexOfAny(c, Lex.VerbPlant) : OpHelp.IndexOfAny(c, Lex.VerbAdd);
		c.Consume(verb, verb);
		int anchor = sp != null ? sp.Last : treeNoun;
		if (sp != null)
		{
			c.Consume(sp.First, sp.Last);
		}
		if (treeNoun >= 0)
		{
			c.Consume(treeNoun, treeNoun);
		}
		if (anchor >= 0)
		{
			int first = sp != null ? sp.First : anchor;
			OpHelp.CountBefore(c, first, out int count, out Quantity cq);
			if (cq == null)
			{
				OpHelp.CountWordKind cw = OpHelp.CountWord(c, first, out int cwFirst, out int cwLast);
				if (cw == OpHelp.CountWordKind.Pair)
				{
					c.Consume(cwFirst, cwLast);
					call.Set("count", 2);
				}
				else if (cw != OpHelp.CountWordKind.None)
				{
					c.Consume(cwFirst, cwLast);
					return Make(score, call, OpHelp.AskCount("trees", "arbres", 5000));
				}
			}
			if (cq != null)
			{
				c.Consume(cq.First, cq.Last);
				if (cq.Ambiguous)
				{
					return Make(score, call, OpHelp.NumberAmbiguity(cq, "count", "", "", v => OpHelp.Format(v)));
				}
				if (!cq.IsInteger || count < 1 || count > 5000)
				{
					return Make(score, call, OpHelp.Choose("count-range", "The number of trees must be a whole number from 1 to 5000.", "Le nombre d'arbres doit être un entier de 1 à 5000."));
				}
				if (count > 1)
				{
					call.Set("count", count);
				}
			}
			for (int k = first - 1; k >= 0 && k >= first - 3; k--)
			{
				string f = c.Fold(k);
				if (f == "a" || f == "an" || f == "un" || f == "une" || f == "the" || f == "le" || f == "la" || f == "des" || f == "de" || f == "d")
				{
					c.Consume(k, k);
				}
			}
			// "along the canal", "on the terrace": where to put the trees is picked on the screen (said in the plan)
			OpHelp.ConsumePlaceHint(c, call);
		}
		foreach (Quantity q in OpHelp.Free(c, UnitKind.Length))
		{
			if (q.Ambiguous)
			{
				return Make(score, call, OpHelp.NumberAmbiguity(q, "height", "m", "m", v => OpHelp.Metres(v, false)));
			}
			if (q.Si < 0.5 || q.Si > 120)
			{
				return Make(score, call, OpHelp.Choose("height-range", "A tree height of " + OpHelp.Format(q.Si) + " m is outside 0.5 to 120 m.", "Une hauteur d'arbre de " + OpHelp.Format(q.Si) + " m sort de 0,5 à 120 m."));
			}
			call.Set("height", q.Si);
			c.Consume(q.First, q.Last);
			for (int i = q.Last + 1; i < Math.Min(c.Toks.Count, q.Last + 3); i++)
			{
				if (c.Fold(i) == "tall" || c.Fold(i) == "high" || c.Fold(i) == "haut" || c.Fold(i) == "haute")
				{
					c.Consume(i, i);
				}
			}
			if (q.First > 0 && (c.Fold(q.First - 1) == "de" || c.Fold(q.First - 1) == "d" || c.Fold(q.First - 1) == "of"))
			{
				c.Consume(q.First - 1, q.First - 1);
			}
		}
		foreach (string w in new[] { "row", "ligne" })
		{
			int i = c.IndexOfWord(w);
			if (i >= 0)
			{
				call.Set("pattern", "row");
				c.Consume(Math.Max(0, i - 1), i);
			}
		}
		int g = c.IndexOfWord("grid", "grille");
		if (g >= 0)
		{
			call.Set("pattern", "grid");
			c.Consume(Math.Max(0, g - 1), g);
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.Seasons.TryGetValue(c.Fold(i), out string season) && !c.Consumed.Contains(i))
			{
				call.Set("season", season);
				c.Consume(Math.Max(0, i - 1), i);
			}
		}
		if (sp == null)
		{
			return Make(score, call, FloraReader.NoSpecies());
		}
		if (sp.Candidates.Count > 1)
		{
			return Make(score, call, FloraReader.WhichSpecies(sp));
		}
		// a general name followed by a word nobody explained ("cedar of Lebanon") may be a variety that is not in the list
		TreeSpecies one = SpeciesLibrary.Find(sp.Candidates[0]);
		int stray = -1;
		for (int j = sp.Last + 1; j < Math.Min(c.Toks.Count, sp.Last + 4); j++)
		{
			if (c.Consumed.Contains(j) || c.Toks[j].Kind != TokKind.Word)
			{
				break;
			}
			if (OpHelp.IsPlaceWord(c.Fold(j)))
			{
				// "along the canal", "le long du canal": where to plant, not a variety
				break;
			}
			if (!Clause.IsFiller(c.Fold(j)) && !Lex.Seasons.ContainsKey(c.Fold(j)) && !UnitTable.IsUnitWord(c.Fold(j)))
			{
				stray = j;
				break;
			}
		}
		if (one != null && stray >= 0 && sp.Key.Split(' ').Length == 1 && (one.NameEn.Split(' ').Length > 1 || one.NameFr.Split(' ').Length > 1))
		{
			Question q = new Question { Id = "variety", Code = "W1110", Text = OpHelp.B("I know \"" + one.NameEn + "\", but not \"" + c.Toks[sp.Last].Raw + " ... " + c.Toks[stray].Raw + "\". Plant the " + one.NameEn + " instead?", "Je connais « " + one.NameFr + " », mais pas « " + c.Toks[sp.Last].Raw + " ... " + c.Toks[stray].Raw + " ». Planter plutôt « " + one.NameFr + " » ?") };
			q.Options.Add(new ChoiceOption { Id = one.Id, Label = OpHelp.B(one.NameEn, one.NameFr), Set = { ["species"] = one.Id } });
			return Make(score, call, q);
		}
		call.Set("species", sp.Candidates[0]);
		return Make(score, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		TreeSpecies sp = SpeciesLibrary.Find(call.Str("species"));
		if (sp == null)
		{
			return PlanPart.Fail(OpHelp.B("That tree is not in the species list.", "Cet arbre n'est pas dans la liste des espèces."));
		}
		PlanPart part = new PlanPart();
		FloraRequest r = new FloraRequest { Mode = "tree.add", SpeciesId = sp.Id, Count = call.Has("count") ? (int)call.Num("count") : 1, Pattern = call.Str("pattern", "random"), Season = call.Str("season", "auto") };
		if (call.Has("height"))
		{
			r.Height = new NumberChange { Mode = ChangeMode.Set, Value = call.Num("height") };
			double h = call.Num("height");
			if (h < sp.HeightMin * 0.5 || h > sp.HeightMax * 1.2)
			{
				part.Warnings.Add(OpHelp.B("A " + sp.NameEn + " of " + OpHelp.Format(h) + " m is outside what the species normally reaches (" + OpHelp.Format(sp.HeightMin) + " to " + OpHelp.Format(sp.HeightMax) + " m).", "Un " + sp.NameFr + " de " + OpHelp.Format(h) + " m sort de ce que l'espèce atteint normalement (" + OpHelp.Format(sp.HeightMin) + " à " + OpHelp.Format(sp.HeightMax) + " m)."));
			}
		}
		string en = "Plant " + (r.Count == 1 ? "a " : r.Count + " × ") + sp.NameEn + (call.Has("height") ? ", " + OpHelp.Format(call.Num("height")) + " m tall" : "") + (r.Pattern != "random" ? ", in a " + r.Pattern : "") + "; you pick " + (r.Count == 1 && r.Pattern == "random" ? "the place" : "the area") + ".";
		string fr = "Planter " + (r.Count == 1 ? "un " : r.Count + " × ") + sp.NameFr + (call.Has("height") ? ", " + OpHelp.Format(call.Num("height")) + " m de haut" : "") + (r.Pattern != "random" ? ", en " + (r.Pattern == "row" ? "ligne" : "grille") : "") + " ; vous choisissez " + (r.Count == 1 && r.Pattern == "random" ? "l'endroit" : "la zone") + ".";
		part.Steps.Add(new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B(en, fr),
			Run = host =>
			{
				IFloraIntentHost h = host.Service<IFloraIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot plant trees.", "Cette session ne peut pas planter d'arbres."));
				}
				int n = h.Run(r);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Planted " + n + " tree(s).", n + " arbre(s) planté(s).")) : StepResult.Fail(OpHelp.B("No tree was planted.", "Aucun arbre n'a été planté."));
			}
		});
		return part;
	}
}

public sealed class FloraAddLawnOp : IntentOperation
{
	public override string Id => "flora.add_lawn";

	public override string Module => "Flora";

	public override Bilingual Name => new Bilingual("Make a lawn", "Faire une pelouse");

	public override string[] ExamplesEn => new[] { "add a lawn", "make a lawn here", "create a lawn mowed to 30 mm" };

	public override string[] ExamplesFr => new[] { "ajoute une pelouse", "fais une pelouse ici", "crée une pelouse tondue à 30 mm" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("mowHeight", SlotType.Number).Range(0.01, 0.15).In("m").Rel(), new SlotSpec("irrigation", SlotType.Choice).Of(FloraSettings.IrrigationChoices)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		int lawn = OpHelp.IndexOfAny(c, Lex.NounLawn);
		if (lawn < 0 || c.Fold(lawn) == "grass" || c.Fold(lawn) == "herbe" || c.Fold(lawn) == "turf")
		{
			return null;
		}
		bool create = OpHelp.HasAny(c, Lex.VerbAdd) || c.Has("make", "create", "fais", "cree", "plant", "plante", "faire", "creer", "build", "cover", "couvre", "couvrir", "couvrez", "recouvre", "recouvrir", "seed", "engazonne", "engazonner");
		if (!create || OpHelp.HasAny(c, Lex.VerbMow) || OpHelp.HasAny(c, Lex.VerbWater) && !c.Has("with", "avec"))
		{
			if (!(create && c.Has("mowed", "tondue", "tondu") && !OpHelp.HasAny(c, Lex.VerbWater)))
			{
				return null;
			}
		}
		if (OpHelp.IsDefiniteBefore(c, lawn) && !c.Has("a", "an", "un", "une"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		int verb = c.IndexOfWord("add", "create", "make", "put", "place", "ajoute", "fais", "cree", "mets", "pose", "plant", "plante", "faire", "creer", "build", "cover", "couvre", "couvrir", "couvrez", "recouvre", "recouvrir", "seed", "engazonne", "engazonner");
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		c.Consume(lawn, lawn);
		c.ConsumeWords("a", "an", "un", "une", "mowed", "tondue", "tondu", "here", "ici");
		LawnReader.ReadSize(c, call);
		bool mowWord = c.Has("mowed", "mow", "cut", "cutting", "height", "short", "shorter", "tall", "high", "tondue", "tondu", "tonds", "tondre", "hauteur", "haute", "coupe", "coupee", "courte");
		foreach (Quantity q in OpHelp.Free(c, UnitKind.Length).Where(x => !c.Consumed.Contains(x.First)))
		{
			if (!mowWord && !q.Ambiguous && (q.Si < 0.01 || q.Si > 0.15))
			{
				// a length that is far too big for a blade of grass and has no word about cutting: it is a size of the lawn ("20 m long")
				call.Assumptions.Add(LawnReader.SizeNote(OpHelp.Format(q.Si) + " m"));
				c.Consume(q.First, q.Last);
				continue;
			}
			if (q.Ambiguous)
			{
				return Make(0.9, call, OpHelp.NumberAmbiguity(q, "mowHeight", "m", "m", v => OpHelp.Metres(v, false)));
			}
			if (q.Si < 0.01 || q.Si > 0.15)
			{
				return Make(0.9, call, OpHelp.Choose("mow-range", "A cutting height of " + OpHelp.Format(q.Si * 1000) + " mm is outside 10 to 150 mm.", "Une hauteur de coupe de " + OpHelp.Format(q.Si * 1000) + " mm sort de 10 à 150 mm."));
			}
			call.Set("mowHeight", q.Si);
			c.Consume(q.First, q.Last);
			c.ConsumeWords("to", "a", "at", "de");
		}
		string ir = LawnReader.Irrigation(c);
		if (ir != null)
		{
			call.Set("irrigation", ir);
		}
		return Make(0.9, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		FloraRequest r = new FloraRequest { Mode = "lawn.add", Irrigation = call.Str("irrigation") };
		if (call.Has("mowHeight"))
		{
			r.MowHeight = new NumberChange { Mode = ChangeMode.Set, Value = call.Num("mowHeight") };
		}
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B("Make a lawn" + (call.Has("mowHeight") ? " mowed to " + OpHelp.Format(call.Num("mowHeight") * 1000) + " mm" : "") + (call.Has("irrigation") ? " with " + call.Str("irrigation") + " irrigation" : "") + "; you pick its outline.", "Faire une pelouse" + (call.Has("mowHeight") ? " tondue à " + OpHelp.Format(call.Num("mowHeight") * 1000) + " mm" : "") + (call.Has("irrigation") ? " avec arrosage " + call.Str("irrigation") : "") + " ; vous choisissez son contour."),
			Run = host =>
			{
				IFloraIntentHost h = host.Service<IFloraIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot make lawns.", "Cette session ne peut pas faire de pelouses."));
				}
				int n = h.Run(r);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Lawn made.", "Pelouse faite.")) : StepResult.Fail(OpHelp.B("No lawn was made.", "Aucune pelouse n'a été faite."));
			}
		});
	}
}

internal static class LawnReader
{
	public static Bilingual SizeNote(string size)
	{
		return OpHelp.B("the lawn's size (" + size + ") is not applied: you draw the outline yourself, so draw it to that size", "la taille de la pelouse (" + size + ") n'est pas appliquée : vous dessinez le contour vous-même, dessinez-le à cette taille");
	}

	/// <summary>A size written with the lawn ("300 m2", "300 square metres", "20 m by 15 m", "20 m sur 15 m"): it is noted and used up, never read as a cutting height.</summary>
	public static void ReadSize(Clause c, IntentCall call)
	{
		foreach (Quantity q in c.Quantities.Where(x => x.Kind == UnitKind.Area && !c.Consumed.Contains(x.First)).ToList())
		{
			call.Assumptions.Add(SizeNote(OpHelp.Format(q.Si) + " m²"));
			c.Consume(q.First, q.Last);
		}
		for (int j = 1; j + 1 < c.Toks.Count; j++)
		{
			Tok t = c.Toks[j];
			if (!(t.Kind == TokKind.Word && (t.Fold == "by" || t.Fold == "x" || t.Fold == "sur" || t.Fold == "par" || t.Fold == "times") || t.Kind == TokKind.Symbol && t.Raw == "\u00D7"))
			{
				continue;
			}
			Quantity left = c.Quantities.FirstOrDefault(q => q.Last == j - 1 && (q.Kind == UnitKind.Length || q.Kind == UnitKind.None) && !q.Ambiguous);
			Quantity right = c.Quantities.FirstOrDefault(q => q.First == j + 1 && (q.Kind == UnitKind.Length || q.Kind == UnitKind.None) && !q.Ambiguous);
			if (left == null || right == null || left.Kind == UnitKind.None && right.Kind == UnitKind.None)
			{
				continue;
			}
			double a = left.Kind == UnitKind.Length ? left.Si : left.Value * (right.Value == 0 ? 1.0 : right.Si / right.Value);
			double b = right.Kind == UnitKind.Length ? right.Si : right.Value * (left.Value == 0 ? 1.0 : left.Si / left.Value);
			call.Assumptions.Add(SizeNote(OpHelp.Format(a) + " m × " + OpHelp.Format(b) + " m"));
			c.Consume(left.First, right.Last);
		}
	}
	public static string Irrigation(Clause c)
	{
		if (c.HasPhrase("goutte a goutte"))
		{
			int i = c.FindPhrase("goutte a goutte");
			c.Consume(i, i + 2);
			return "drip";
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.Irrigations.TryGetValue(c.Fold(i), out string v))
			{
				c.Consume(i, i);
				for (int k = Math.Max(0, i - 3); k < i; k++)
				{
					if (c.Fold(k) == "with" || c.Fold(k) == "avec" || c.Fold(k) == "par" || c.Fold(k) == "au" || c.Fold(k) == "un" || c.Fold(k) == "a" || c.Fold(k) == "using" || c.Fold(k) == "d" || c.Fold(k) == "de")
					{
						c.Consume(k, k);
					}
				}
				c.ConsumeWords("irrigation", "arrosage");
				return v;
			}
		}
		return null;
	}

	public static bool StopsIrrigation(Clause c)
	{
		bool stop = c.Has("stop", "arrete", "arreter", "coupe", "eteins", "off", "disable", "desactive", "no") || c.HasPhrase("turn off") || c.HasPhrase("switch off");
		bool water = c.Has("irrigation", "arrosage", "watering", "sprinklers", "sprinkler", "arroseurs");
		if (stop && water)
		{
			c.ConsumeWords("stop", "arrete", "arreter", "coupe", "eteins", "off", "disable", "desactive", "irrigation", "arrosage", "watering", "turn", "switch", "sprinklers", "sprinkler", "arroseurs", "the", "l");
			return true;
		}
		return false;
	}
}

public sealed class FloraEditLawnOp : IntentOperation
{
	public override string Id => "flora.edit_lawn";

	public override string Module => "Flora";

	public override Bilingual Name => new Bilingual("Change the selected lawn", "Modifier la pelouse sélectionnée");

	public override string[] ExamplesEn => new[] { "mow the lawn to 25 mm", "irrigate the lawn with drip irrigation", "mow it 20 percent shorter" };

	public override string[] ExamplesFr => new[] { "tonds la pelouse à 25 mm", "arrose la pelouse au goutte à goutte", "tonds-la 20 % plus court" };

	public override bool CanMerge => true;

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("mowHeight", SlotType.Number).Range(0.01, 0.15).In("m").Rel(), new SlotSpec("irrigation", SlotType.Choice).Of(FloraSettings.IrrigationChoices)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		Subject s = OpHelp.FindSubject(c, env.Context);
		bool mow = OpHelp.HasAny(c, Lex.VerbMow);
		bool water = OpHelp.HasAny(c, Lex.VerbWater);
		bool stop = LawnReader.StopsIrrigation(c);
		c.Consumed.Clear();
		bool lawnNoun = s.Kind == SceneKind.Lawn && s.Named;
		// "make the grass 6 cm tall", "rends l'herbe haute de 6 cm": a height asked of the grass is a cutting height
		if (!mow && !water && !stop && lawnNoun && OpHelp.HasAny(c, Lex.VerbMake) && c.Has("tall", "high", "long", "short", "shorter", "haute", "haut", "longue", "courte", "courts", "plus") && OpHelp.Free(c, UnitKind.Length).Count > 0)
		{
			mow = true;
		}
		bool lawnSel = !s.Named && s.Kind == SceneKind.Lawn;
		if (!(mow || water || stop) || !(lawnNoun || lawnSel))
		{
			return null;
		}
		if (OpHelp.HasAny(c, Lex.VerbAdd) && lawnNoun && !OpHelp.IsDefiniteBefore(c, s.NounIndex) && !mow)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		Question needSel = OpHelp.NeedSelection(s, SceneKind.Lawn, "a lawn", "une pelouse", true);
		int verb = c.IndexOfWord("mow", "mowed", "mowing", "cut", "trim", "tonds", "tondre", "tondez", "coupe", "couper", "water", "irrigate", "sprinkle", "arrose", "arroser", "irrigue", "irriguer", "stop", "arrete");
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (s.NounIndex >= 0)
		{
			c.Consume(s.NounIndex, s.NounIndex);
		}
		c.ConsumeWords("it", "la", "le", "the", "l", "to", "a", "at", "by", "de", "d", "make", "fais", "rends", "rendre", "set", "mets", "tall", "high", "long", "haute", "haut", "longue");
		foreach (RelativeChange r in c.Relatives.Where(x => x.Dim == Dim.Height || x.Dim == Dim.Size))
		{
			if (r.NeedsValue)
			{
				return Make(0.85, call, OpHelp.Choose("how-much-mow", "By how much? For example 20 percent shorter, or 1 inch shorter.", "De combien ? Par exemple 20 % plus court, ou 1 pouce plus court."));
			}
			if (r.UnitMismatch || r.UnitMissing)
			{
				return Make(0.85, call, OpHelp.Choose("unit-mow", "Please give a length unit (mm, cm, inch) or a percentage.", "Précisez une unité de longueur (mm, cm, pouce) ou un pourcentage."));
			}
			call.Slots["mowHeight." + (r.Mode == RelMode.Add ? "add" : "scale")] = TextTools.Num(r.Value);
			c.Consume(r.First, r.Last);
		}
		foreach (Quantity q in OpHelp.Free(c, UnitKind.Length).Where(x => !c.Consumed.Contains(x.First)))
		{
			if (q.Ambiguous)
			{
				return Make(0.9, call, OpHelp.NumberAmbiguity(q, "mowHeight", "m", "m", v => OpHelp.Metres(v, false)));
			}
			if (q.Si < 0.01 || q.Si > 0.15)
			{
				return Make(0.9, call, OpHelp.Choose("mow-range", "A cutting height of " + OpHelp.Format(q.Si * 1000) + " mm is outside 10 to 150 mm.", "Une hauteur de coupe de " + OpHelp.Format(q.Si * 1000) + " mm sort de 10 à 150 mm."));
			}
			call.Set("mowHeight", q.Si);
			c.Consume(q.First, q.Last);
		}
		// a bare number after "mow ... to": the unit is missing
		foreach (Quantity q in c.Quantities.Where(x => (x.Kind == UnitKind.None) && !c.Consumed.Contains(x.First) && !OpHelp.InsideRelative(c, x)))
		{
			if (mow)
			{
				return Make(0.85, call, OpHelp.Choose("unit-mow", "In which unit is " + q.Text + "? Say for example " + q.Text + " mm.", "Dans quelle unité est " + q.Text + " ? Dites par exemple " + q.Text + " mm."));
			}
		}
		Clause probe = c;
		string ir = LawnReader.Irrigation(c);
		if (ir != null)
		{
			call.Set("irrigation", ir);
		}
		else
		{
			Clause fresh = c;
			HashSet<int> keep = new HashSet<int>(c.Consumed);
			if (LawnReader.StopsIrrigation(c))
			{
				call.Set("irrigation", "none");
			}
			else
			{
				c.Consumed.Clear();
				foreach (int x in keep)
				{
					c.Consumed.Add(x);
				}
			}
		}
		if (call.Slots.Count == 0)
		{
			return Make(0.7, call, OpHelp.Choose("lawn-what", "What should change on the lawn: the cutting height or the irrigation?", "Que faut-il changer sur la pelouse : la hauteur de coupe ou l'arrosage ?"));
		}
		if (needSel != null)
		{
			return Make(0.7, call, needSel);
		}
		call.Set("scope", s.All ? "all" : "selection");
		if (!s.All)
		{
			call.Slots.Remove("scope");
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		FloraRequest r = new FloraRequest { Mode = "lawn.edit", Irrigation = call.Str("irrigation"), AllObjects = call.Str("scope") == "all" };
		string en = "", fr = "";
		foreach (KeyValuePair<string, string> kv in call.Slots)
		{
			if (kv.Key == "mowHeight")
			{
				r.MowHeight = new NumberChange { Mode = ChangeMode.Set, Value = call.Num("mowHeight") };
				en += "mow to " + OpHelp.Format(call.Num("mowHeight") * 1000) + " mm; ";
				fr += "tondre à " + OpHelp.Format(call.Num("mowHeight") * 1000) + " mm ; ";
			}
			else if (kv.Key == "mowHeight.add")
			{
				r.MowHeight = new NumberChange { Mode = ChangeMode.Add, Value = call.Num("mowHeight.add") };
				en += "cut height " + OpHelp.Format(call.Num("mowHeight.add") * 1000) + " mm; ";
				fr += "hauteur de coupe " + OpHelp.Format(call.Num("mowHeight.add") * 1000) + " mm ; ";
			}
			else if (kv.Key == "mowHeight.scale")
			{
				r.MowHeight = new NumberChange { Mode = ChangeMode.Scale, Value = call.Num("mowHeight.scale") };
				en += "cut height × " + OpHelp.Format(call.Num("mowHeight.scale")) + "; ";
				fr += "hauteur de coupe × " + OpHelp.Format(call.Num("mowHeight.scale")) + " ; ";
			}
			else if (kv.Key == "irrigation")
			{
				en += "irrigation " + kv.Value + "; ";
				fr += "arrosage " + kv.Value + " ; ";
			}
		}
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Change the selected lawn: " + en.TrimEnd(' ', ';') + ".", "Modifier la pelouse sélectionnée : " + fr.TrimEnd(' ', ';') + "."),
			Run = host =>
			{
				IFloraIntentHost h = host.Service<IFloraIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change lawns.", "Cette session ne peut pas modifier de pelouses."));
				}
				int n = h.Run(r);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Changed " + n + " lawn(s).", n + " pelouse(s) modifiée(s).")) : StepResult.Fail(OpHelp.B("No lawn was changed: select a lawn made with TerrainLawn.", "Aucune pelouse n'a été modifiée : sélectionnez une pelouse faite avec TerrainLawn."));
			}
		});
	}
}

public sealed class FloraEditTreeOp : IntentOperation
{
	public override string Id => "flora.edit_tree";

	public override string Module => "Flora";

	public override Bilingual Name => new Bilingual("Change the selected tree", "Modifier l'arbre sélectionné");

	public override string[] ExamplesEn => new[] { "make the tree 3 m taller", "change the tree to a ginkgo", "show the tree in autumn" };

	public override string[] ExamplesFr => new[] { "rends l'arbre 3 m plus haut", "transforme l'arbre en ginkgo", "montre l'arbre en automne" };

	public override bool CanMerge => true;

	/// <summary>The season names in French (QC-8 m3: a French plan said "saison winter").</summary>
	internal static string SeasonFr(string season)
	{
		switch (season)
		{
		case "spring":
			return "printemps";
		case "summer":
			return "été";
		case "autumn":
			return "automne";
		case "winter":
			return "hiver";
		case "auto":
			return "selon la date";
		default:
			return season;
		}
	}

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("height", SlotType.Number).Range(0.5, 120).In("m").Rel(), new SlotSpec("species", SlotType.Choice).Of(SpeciesLibrary.Ids.ToArray()), new SlotSpec("season", SlotType.Choice).Of("auto", "spring", "summer", "autumn", "winter"), new SlotSpec("scope", SlotType.Choice).Of("all")
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		Subject s = OpHelp.FindSubject(c, env.Context);
		bool treeNoun = s.Kind == SceneKind.Tree && s.Named;
		bool treeSel = !s.Named && s.Kind == SceneKind.Tree;
		if (!treeNoun && !treeSel)
		{
			return null;
		}
		if (OpHelp.IsMoveRequest(c))
		{
			return null;
		}
		if (OpHelp.HasAny(c, Lex.VerbPlant) || OpHelp.HasAny(c, Lex.VerbAdd) && !OpHelp.IsDefiniteBefore(c, s.NounIndex < 0 ? 0 : s.NounIndex) && treeNoun)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		Question needSel = OpHelp.NeedSelection(s, SceneKind.Tree, "a tree", "un arbre", true);
		int verb = c.IndexOfWord("make", "set", "change", "turn", "show", "display", "give", "rends", "rendre", "fais", "mets", "change", "transforme", "montre", "affiche", "passe");
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (s.NounIndex >= 0)
		{
			c.Consume(s.NounIndex, s.NounIndex);
		}
		c.ConsumeWords("it", "la", "le", "the", "l", "all", "tous", "tout", "toutes", "en", "to", "a", "an", "un", "une", "in", "into");
		foreach (RelativeChange r in c.Relatives.Where(x => x.Dim == Dim.Height || x.Dim == Dim.Size))
		{
			if (r.NeedsValue)
			{
				return Make(0.85, call, OpHelp.Choose("how-much-tree", "By how much? For example 3 m taller, or 20 percent taller.", "De combien ? Par exemple 3 m plus haut, ou 20 % plus grand."));
			}
			if (r.UnitMismatch || r.UnitMissing)
			{
				return Make(0.85, call, OpHelp.Choose("unit-tree", "Please give a length unit (m, ft) or a percentage.", "Précisez une unité de longueur (m, pieds) ou un pourcentage."));
			}
			if (r.Ambiguous)
			{
				return Make(0.85, call, Questions.Missing("ambiguous-number", "A number in your request can be read two ways; please write it without separators.", "Un nombre de votre demande peut se lire de deux façons ; écrivez-le sans séparateur."));
			}
			if (r.Mode == RelMode.Scale && (r.Value < 0.2 || r.Value > 5))
			{
				return Make(0.85, call, OpHelp.Choose("tree-scale-range", "A change by a factor of " + OpHelp.Format(r.Value) + " is too large for a tree.", "Un changement d'un facteur " + OpHelp.Format(r.Value) + " est trop grand pour un arbre."));
			}
			call.Slots["height." + (r.Mode == RelMode.Add ? "add" : "scale")] = TextTools.Num(r.Value);
			c.Consume(r.First, r.Last);
		}
		if (!call.Slots.Keys.Any(k => k.StartsWith("height", StringComparison.Ordinal)))
		{
			foreach (Quantity q in OpHelp.Free(c, UnitKind.Length).Where(x => !c.Consumed.Contains(x.First)))
			{
				if (q.Ambiguous)
				{
					return Make(0.9, call, OpHelp.NumberAmbiguity(q, "height", "m", "m", v => OpHelp.Metres(v, false)));
				}
				if (q.Si < 0.5 || q.Si > 120)
				{
					return Make(0.9, call, OpHelp.Choose("height-range", "A tree height of " + OpHelp.Format(q.Si) + " m is outside 0.5 to 120 m.", "Une hauteur d'arbre de " + OpHelp.Format(q.Si) + " m sort de 0,5 à 120 m."));
				}
				call.Set("height", q.Si);
				c.Consume(q.First, q.Last);
				c.ConsumeWords("tall", "high", "haut", "haute", "de", "d", "of");
			}
		}
		Mention<string> sp = FloraReader.Species(c);
		if (sp != null)
		{
			c.Consume(sp.First, sp.Last);
			if (sp.Candidates.Count > 1)
			{
				return Make(0.9, call, FloraReader.WhichSpecies(sp));
			}
			call.Set("species", sp.Candidates[0]);
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.Seasons.TryGetValue(c.Fold(i), out string season) && !c.Consumed.Contains(i))
			{
				call.Set("season", season);
				c.Consume(i, i);
			}
		}
		if (call.Slots.Count == 0)
		{
			return Make(0.7, call, OpHelp.Choose("tree-what", "What should change on the tree: its height, its species or its season?", "Que faut-il changer sur l'arbre : sa hauteur, son espèce ou sa saison ?"));
		}
		if (needSel != null)
		{
			return Make(0.7, call, needSel);
		}
		if (s.All)
		{
			call.Set("scope", "all");
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		FloraRequest r = new FloraRequest { Mode = "tree.edit", AllObjects = call.Str("scope") == "all", SpeciesId = call.Str("species"), Season = call.Str("season") };
		List<string> en = new List<string>(), fr = new List<string>();
		foreach (KeyValuePair<string, string> kv in call.Slots)
		{
			switch (kv.Key)
			{
			case "height":
				r.Height = new NumberChange { Mode = ChangeMode.Set, Value = call.Num("height") };
				en.Add("height " + OpHelp.Format(call.Num("height")) + " m");
				fr.Add("hauteur " + OpHelp.Format(call.Num("height")) + " m");
				break;
			case "height.add":
				r.Height = new NumberChange { Mode = ChangeMode.Add, Value = call.Num("height.add") };
				en.Add("height " + (call.Num("height.add") >= 0 ? "+" : "") + OpHelp.Format(call.Num("height.add")) + " m");
				fr.Add("hauteur " + (call.Num("height.add") >= 0 ? "+" : "") + OpHelp.Format(call.Num("height.add")) + " m");
				break;
			case "height.scale":
				r.Height = new NumberChange { Mode = ChangeMode.Scale, Value = call.Num("height.scale") };
				en.Add("height × " + OpHelp.Format(call.Num("height.scale")));
				fr.Add("hauteur × " + OpHelp.Format(call.Num("height.scale")));
				break;
			case "species":
				en.Add("species " + FloraReader.Describe(kv.Value, Lang.En));
				fr.Add("espèce " + FloraReader.Describe(kv.Value, Lang.Fr));
				break;
			case "season":
				en.Add("season " + kv.Value);
				fr.Add("saison " + SeasonFr(kv.Value));
				break;
			}
		}
		string who = r.AllObjects ? "all the trees" : "the selected tree";
		string whoFr = r.AllObjects ? "tous les arbres" : "l'arbre sélectionné";
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Change " + who + ": " + string.Join("; ", en) + ".", "Modifier " + whoFr + " : " + string.Join(" ; ", fr) + "."),
			Run = host =>
			{
				IFloraIntentHost h = host.Service<IFloraIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change trees.", "Cette session ne peut pas modifier d'arbres."));
				}
				int n = h.Run(r);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Changed " + n + " tree(s).", n + " arbre(s) modifié(s).")) : StepResult.Fail(OpHelp.B("No tree was changed: select a tree made with TerrainTree.", "Aucun arbre n'a été modifié : sélectionnez un arbre fait avec TerrainTree."));
			}
		});
	}
}
