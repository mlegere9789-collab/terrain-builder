using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

public sealed class CityEditOp : IntentOperation
{
	public override string Id => "city.edit";

	public override string Module => "City";

	public override Bilingual Name => new Bilingual("Change the selected building", "Modifier le bâtiment sélectionné");

	public override string[] ExamplesEn => new[] { "make the selected building 3 m taller", "change the roof to hip", "set the building height to 40 ft" };

	public override string[] ExamplesFr => new[] { "rends le bâtiment sélectionné 3 m plus haut", "change le toit en croupe", "mets la hauteur du bâtiment à 12 m" };

	public override bool CanMerge => true;

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("height", SlotType.Number).Range(0.2, 1000).In("m").Rel(), new SlotSpec("roof", SlotType.Choice).Of("Flat", "Shed", "Gable", "Hip", "Mansard"), new SlotSpec("delete", SlotType.Bool), new SlotSpec("lock", SlotType.Bool), new SlotSpec("scope", SlotType.Choice).Of("all")
	};

	private static string RoofShapeOf(Clause c, out int first, out int last)
	{
		first = last = -1;
		int p = c.FindPhrase("deux pans");
		if (p < 0)
		{
			p = c.FindPhrase("deux pentes");
		}
		if (p < 0)
		{
			p = c.FindPhrase("two slopes");
		}
		if (p >= 0)
		{
			first = p;
			last = p + 1;
			return "Gable";
		}
		p = c.FindPhrase("un pan");
		if (p >= 0)
		{
			first = p;
			last = p + 1;
			return "Shed";
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.RoofShapes.TryGetValue(c.Fold(i), out string shape))
			{
				first = last = i;
				return shape;
			}
		}
		return null;
	}

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		Subject s = OpHelp.FindSubject(c, env.Context);
		bool building = s.Kind == SceneKind.Building || s.Kind == SceneKind.Roof;
		if (!building || OpHelp.IsMoveRequest(c))
		{
			return null;
		}
		if (c.Has("material", "materiau", "texture", "tile", "tiles", "tuiles", "brick", "brique", "slate", "ardoise") && !c.Has("roof", "toit") == false && false)
		{
			return null;
		}
		bool remove = OpHelp.HasAny(c, Lex.VerbRemove) && !c.Has("get");
		bool lockIt = OpHelp.HasAny(c, Lex.VerbLock);
		bool unlock = OpHelp.HasAny(c, Lex.VerbUnlock);
		string shape = RoofShapeOf(c, out int sf, out int sl);
		bool roofWord = OpHelp.HasAny(c, Lex.NounRoof);
		IntentCall call = new IntentCall { Operation = Id };
		double score = 0.0;
		if (shape != null && roofWord)
		{
			call.Set("roof", shape);
			c.Consume(sf, sl);
			score = 0.92;
		}
		else if (roofWord && s.Kind == SceneKind.Roof && s.Named && c.Has("change", "set", "make", "fais", "change", "mets", "rends", "transforme") && !c.Relatives.Any() && !c.Quantities.Any() && !c.Has("tuiles", "tiles", "ardoise", "slate", "brique", "brick") && !MaterialBridge.IsMaterialRequest(c))
		{
			// "change the roof": which shape?
			return Make(0.8, call, OpHelp.Choose("which-roof", "Which roof shape?", "Quelle forme de toit ?", ("flat", "Flat", "Plat", "roof", "Flat"), ("shed", "Shed (one slope)", "Monopente", "roof", "Shed"), ("gable", "Gable (two slopes)", "À deux pans", "roof", "Gable"), ("hip", "Hip", "En croupe", "roof", "Hip"), ("mansard", "Mansard", "Mansarde", "roof", "Mansard")));
		}
		else if (shape != null && !roofWord)
		{
			return null;
		}
		if (remove)
		{
			call.Set("delete", true);
			score = 0.92;
		}
		if (lockIt)
		{
			call.Set("lock", true);
			score = 0.9;
		}
		if (unlock)
		{
			call.Set("lock", false);
			score = 0.9;
		}
		foreach (RelativeChange r in c.Relatives.Where(x => x.Dim == Dim.Height || x.Dim == Dim.Size))
		{
			if (r.NeedsValue || r.Dim == Dim.Size && r.Mode == RelMode.Scale && !s.Named && false)
			{
				return Make(0.85, call, OpHelp.Choose("how-much-building", "By how much? For example 3 m taller, or 20 percent taller.", "De combien ? Par exemple 3 m plus haut, ou 20 % plus haut."));
			}
			if (r.Dim == Dim.Size)
			{
				return Make(0.85, call, OpHelp.Choose("bigger-how", "Bigger in which way? Taller (height), or a larger outline?", "Plus grand dans quel sens ? Plus haut (hauteur), ou un contour plus large ?", ("taller", "Taller: say how much, for example 3 m taller", "Plus haut : dites de combien, par exemple 3 m plus haut", "", "")));
			}
			if (r.UnitMismatch || r.UnitMissing)
			{
				return Make(0.85, call, OpHelp.Choose("unit-building", "Please give a length unit (m, ft) or a percentage.", "Précisez une unité de longueur (m, pieds) ou un pourcentage."));
			}
			if (r.Ambiguous)
			{
				return Make(0.85, call, Questions.Missing("ambiguous-number", "A number in your request can be read two ways; please write it without separators.", "Un nombre de votre demande peut se lire de deux façons ; écrivez-le sans séparateur."));
			}
			if (r.Mode == RelMode.Scale && (r.Value < 0.1 || r.Value > 10))
			{
				return Make(0.85, call, OpHelp.Choose("building-scale", "A change by a factor of " + OpHelp.Format(r.Value) + " is too large for a building.", "Un changement d'un facteur " + OpHelp.Format(r.Value) + " est trop grand pour un bâtiment."));
			}
			call.Slots["height." + (r.Mode == RelMode.Add ? "add" : "scale")] = TextTools.Num(r.Value);
			c.Consume(r.First, r.Last);
			score = 0.93;
		}
		if (!call.Slots.Keys.Any(k => k.StartsWith("height", StringComparison.Ordinal)))
		{
			foreach (Quantity q in c.Quantities.Where(x => !c.Consumed.Contains(x.First) && !OpHelp.InsideRelative(c, x)))
			{
				bool heightWord = c.Has("height", "hauteur", "tall", "high", "haut");
				if (q.Kind == UnitKind.Length)
				{
					if (q.Ambiguous)
					{
						return Make(0.9, call, OpHelp.NumberAmbiguity(q, "height", "m", "m", v => OpHelp.Metres(v, false)));
					}
					if (q.Si < 0.2 || q.Si > 1000)
					{
						return Make(0.9, call, OpHelp.Choose("height-range", "A building height of " + OpHelp.Format(q.Si) + " m is outside 0.2 to 1000 m.", "Une hauteur de bâtiment de " + OpHelp.Format(q.Si) + " m sort de 0,2 à 1000 m."));
					}
					call.Set("height", q.Si);
					c.Consume(q.First, q.Last);
					c.ConsumeWords("height", "hauteur", "tall", "high", "haut", "haute", "de", "d", "to", "a");
					score = 0.93;
				}
				else if (q.Kind == UnitKind.None && heightWord)
				{
					return Make(0.85, call, OpHelp.Choose("unit-building", "In which unit is " + q.Text + "? Say for example " + q.Text + " m. (For storeys, give the height in metres.)", "Dans quelle unité est " + q.Text + " ? Dites par exemple " + q.Text + " m. (Pour des étages, donnez la hauteur en mètres.)"));
				}
			}
		}
		if (call.Slots.Count == 0)
		{
			if (s.Named && s.Kind == SceneKind.Building && c.Toks.Count <= 6)
			{
				return Make(0.5, call, OpHelp.Choose("building-what", "What should change on the building: its height, its roof, or delete it?", "Que faut-il changer sur le bâtiment : sa hauteur, son toit, ou le supprimer ?"));
			}
			return null;
		}
		Question needSel = OpHelp.NeedSelection(s, SceneKind.Building, "a building", "un bâtiment", true);
		if (needSel != null)
		{
			return Make(Math.Min(score, 0.7), call, needSel);
		}
		if (s.All)
		{
			call.Set("scope", "all");
		}
		int verb = c.IndexOfWord("make", "set", "change", "give", "turn", "lock", "delete", "remove", "lower", "unlock", "rends", "mets", "change", "donne", "supprime", "enleve", "retire", "verrouille", "baisse", "fais", "transforme", "deverrouille", "efface", "erase", "raise");
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (s.NounIndex >= 0)
		{
			c.Consume(s.NounIndex, s.NounIndex);
		}
		if (roofWord)
		{
			c.ConsumeWords("roof", "toit", "toits", "toiture", "building", "batiment", "house", "maison");
		}
		c.ConsumeWords("it", "le", "la", "the", "l", "all", "tous", "tout", "toutes", "a", "an", "un", "une", "to", "en", "by", "de", "d", "au", "aux");
		return Make(score, call);
	}

	/// <summary>The roof shapes in words, English and French (QC-8 m3: a French plan said "toit Flat").</summary>
	internal static string RoofNameEn(string shape)
	{
		switch (shape)
		{
		case "Flat":
			return "flat";
		case "Shed":
			return "shed (one slope)";
		case "Gable":
			return "gable (two slopes)";
		case "Hip":
			return "hip";
		case "Mansard":
			return "mansard";
		default:
			return shape.ToLowerInvariant();
		}
	}

	internal static string RoofNameFr(string shape)
	{
		switch (shape)
		{
		case "Flat":
			return "plat";
		case "Shed":
			return "monopente";
		case "Gable":
			return "à deux pans";
		case "Hip":
			return "en croupe";
		case "Mansard":
			return "mansardé";
		default:
			return shape.ToLowerInvariant();
		}
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		CityIntentRequest r = new CityIntentRequest { Action = "edit", Roof = call.Str("roof"), Delete = call.Bool("delete"), AllObjects = call.Str("scope") == "all" };
		if (call.Has("lock"))
		{
			r.Lock = call.Bool("lock");
		}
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
			case "roof":
				en.Add("roof " + RoofNameEn(kv.Value));
				fr.Add("toit " + RoofNameFr(kv.Value));
				break;
			case "delete":
				en.Add("delete it");
				fr.Add("le supprimer");
				break;
			case "lock":
				en.Add(kv.Value == "true" ? "lock it" : "unlock it");
				fr.Add(kv.Value == "true" ? "le verrouiller" : "le déverrouiller");
				break;
			}
		}
		PlanPart part = new PlanPart();
		if (r.Delete)
		{
			part.Warnings.Add(OpHelp.B("Deleting a building cannot be redone by the update of the city, but Undo brings it back.", "Supprimer un bâtiment ne se refait pas par la mise à jour de la ville, mais Annuler le rétablit."));
		}
		string who = r.AllObjects ? "all the buildings" : "the selected building";
		string whoFr = r.AllObjects ? "tous les bâtiments" : "le bâtiment sélectionné";
		part.Steps.Add(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Change " + who + ": " + string.Join("; ", en) + ".", "Modifier " + whoFr + " : " + string.Join(" ; ", fr) + "."),
			Run = host =>
			{
				ICityIntentHost h = host.Service<ICityIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change buildings.", "Cette session ne peut pas modifier de bâtiments."));
				}
				int n = h.Run(r);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Changed " + n + " building(s).", n + " bâtiment(s) modifié(s).")) : StepResult.Fail(OpHelp.B("No building was changed: select a building made with TerrainCity.", "Aucun bâtiment n'a été modifié : sélectionnez un bâtiment fait avec TerrainCity."));
			}
		});
		return part;
	}
}

internal static class CityWords
{
	public static bool CityNoun(Clause c) => c.Has("city", "cities", "ville", "villes", "buildings", "batiments", "building", "batiment");
}

public sealed class CityUpdateOp : IntentOperation
{
	public override string Id => "city.update";

	public override string Module => "City";

	public override Bilingual Name => new Bilingual("Update the city", "Mettre à jour la ville");

	public override string[] ExamplesEn => new[] { "update the city" };

	public override string[] ExamplesFr => new[] { "mets à jour la ville" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = OpHelp.HasAny(c, Lex.VerbUpdate) || c.HasPhrase("a jour") && c.Has("mets", "met", "mettre", "remets");
		if (!verb || !c.Has("city", "ville", "buildings", "batiments"))
		{
			return null;
		}
		c.ConsumeWords("update", "refresh", "rebuild", "actualise", "mets", "met", "mettre", "a", "jour", "the", "la", "le", "city", "ville", "buildings", "batiments", "les", "rafraichis");
		return Make(0.93);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		CityIntentRequest r = new CityIntentRequest { Action = "update" };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Update the city: only the buildings whose data changed are rebuilt, edited buildings are kept.", "Mettre à jour la ville : seuls les bâtiments dont les données ont changé sont reconstruits, les bâtiments modifiés sont conservés."),
			Run = host =>
			{
				ICityIntentHost h = host.Service<ICityIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot update the city.", "Cette session ne peut pas mettre à jour la ville."));
				}
				int n = h.Run(r);
				return n >= 0 ? StepResult.Done(n, OpHelp.B("The city update starts as soon as this command ends.", "La mise à jour de la ville démarre dès que cette commande est terminée.")) : StepResult.Fail(OpHelp.B("The city update could not be started.", "La mise à jour de la ville n'a pas pu être démarrée."));
			}
		});
	}
}

public sealed class CityExportOp : IntentOperation
{
	public override string Id => "city.export";

	public override string Module => "City";

	public override Bilingual Name => new Bilingual("Export the city", "Exporter la ville");

	public override string[] ExamplesEn => new[] { "export the city as CityJSON", "export the buildings to IFC" };

	public override string[] ExamplesFr => new[] { "exporte la ville en CityJSON", "exporte les bâtiments en IFC" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("format", SlotType.Choice).Of("cityjson", "obj", "gltf", "ifc", "dxf") };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = OpHelp.HasAny(c, Lex.VerbExport);
		if (!verb)
		{
			return null;
		}
		string fmt = null;
		int fi = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.Formats.TryGetValue(c.Fold(i), out string f))
			{
				fmt = f;
				fi = i;
			}
		}
		bool cityNoun = c.Has("city", "ville", "buildings", "batiments");
		bool cityOnlyFormat = fmt == "cityjson" || fmt == "ifc" || fmt == "dxf";
		if (!cityNoun && !cityOnlyFormat || !cityNoun && TW.Noun(c) || c.Has("scene") || c.Has("report", "rapport"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		int verbIdx = OpHelp.IndexOfAny(c, Lex.VerbExport);
		c.Consume(verbIdx, verbIdx);
		c.ConsumeWords("the", "la", "le", "les", "city", "ville", "buildings", "batiments", "as", "to", "en", "in", "sous", "it", "all", "tous", "format", "au", "a");
		if (fmt == null || fmt == "usdz" || fmt == "usda")
		{
			return Make(0.9, call, OpHelp.Choose("which-format", "In which format? City export writes CityJSON, OBJ, glTF, IFC or DXF.", "Dans quel format ? L'export de la ville écrit CityJSON, OBJ, glTF, IFC ou DXF.",
				("cityjson", "CityJSON", "CityJSON", "format", "cityjson"), ("obj", "OBJ", "OBJ", "format", "obj"), ("gltf", "glTF", "glTF", "format", "gltf"), ("ifc", "IFC", "IFC", "format", "ifc"), ("dxf", "DXF", "DXF", "format", "dxf")));
		}
		c.Consume(fi, fi);
		call.Set("format", fmt);
		return Make(0.94, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		CityIntentRequest r = new CityIntentRequest { Action = "export", Format = call.Str("format") };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			ReadOnly = true,
			Text = OpHelp.B("Export the city as " + call.Str("format") + "; you choose the file name. The document is not changed.", "Exporter la ville en " + call.Str("format") + " ; vous choisissez le nom du fichier. Le document n'est pas modifié."),
			Run = host =>
			{
				ICityIntentHost h = host.Service<ICityIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot export the city.", "Cette session ne peut pas exporter la ville."));
				}
				int n = h.Run(r);
				return n >= 0 ? StepResult.Done(n, OpHelp.B("City exported.", "Ville exportée.")) : StepResult.Fail(OpHelp.B("The export did not finish.", "L'export ne s'est pas terminé."));
			}
		});
	}
}

public sealed class CityReportOp : IntentOperation
{
	public override string Id => "city.report";

	public override string Module => "City";

	public override Bilingual Name => new Bilingual("Show the city report", "Montrer le rapport de la ville");

	public override string[] ExamplesEn => new[] { "show the city report" };

	public override string[] ExamplesFr => new[] { "montre le rapport de la ville" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (!c.Has("report", "rapport") || !c.Has("city", "ville", "buildings", "batiments"))
		{
			return null;
		}
		c.ConsumeWords("show", "montre", "display", "affiche", "give", "donne", "me", "moi", "the", "le", "la", "city", "ville", "report", "rapport", "of", "de", "d", "buildings", "batiments");
		return Make(0.93);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		CityIntentRequest r = new CityIntentRequest { Action = "report" };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			ReadOnly = true,
			Text = OpHelp.B("Show the city report (counts, heights, warnings).", "Montrer le rapport de la ville (nombres, hauteurs, avertissements)."),
			Run = host =>
			{
				ICityIntentHost h = host.Service<ICityIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot show the city report.", "Cette session ne peut pas montrer le rapport de la ville."));
				}
				h.Run(r);
				return StepResult.Done(0, OpHelp.B("The city report opens as soon as this command ends.", "Le rapport de la ville s'ouvre dès que cette commande est terminée."));
			}
		});
	}
}

public sealed class CityBuildOp : IntentOperation
{
	public override string Id => "city.build";

	public override string Module => "City";

	public override Bilingual Name => new Bilingual("Build the city from the points", "Construire la ville à partir des points");

	public override string[] ExamplesEn => new[] { "build the buildings from the point cloud" };

	public override string[] ExamplesFr => new[] { "construis les bâtiments à partir du nuage de points" };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = OpHelp.HasAny(c, Lex.VerbBuild) && c.Has("build", "construct", "generate", "extract", "create", "construis", "construire", "genere", "extrais", "cree", "creer", "creez");
		bool noun = c.Has("buildings", "batiments", "city", "ville");
		bool source = c.Has("lidar", "points", "cloud", "nuage", "data", "donnees", "las", "laz", "scan");
		if (!verb || !noun || !source)
		{
			return null;
		}
		c.ConsumeWords("build", "construct", "generate", "extract", "create", "cree", "creer", "creez", "construis", "construire", "genere", "extrais", "the", "les", "le", "la", "buildings", "batiments", "city", "ville", "from", "a", "partir", "du", "de", "des", "point", "points", "cloud", "nuage", "lidar", "data", "donnees", "d");
		return Make(0.92);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		CityIntentRequest r = new CityIntentRequest { Action = "build" };
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B("Open the city builder (TerrainCity): you choose the points and the area.", "Ouvrir le constructeur de ville (TerrainCity) : vous choisissez les points et la zone."),
			Run = host =>
			{
				ICityIntentHost h = host.Service<ICityIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot build the city.", "Cette session ne peut pas construire la ville."));
				}
				int n = h.Run(r);
				return n >= 0 ? StepResult.Done(n, OpHelp.B("The city builder opens as soon as this command ends.", "Le constructeur de ville s'ouvre dès que cette commande est terminée.")) : StepResult.Fail(OpHelp.B("The city builder could not be started.", "Le constructeur de ville n'a pas pu être démarré."));
			}
		});
	}
}
