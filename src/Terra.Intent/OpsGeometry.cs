using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

internal static class GeometryReader
{
	private static readonly SceneKind[] Movable = { SceneKind.Part, SceneKind.Other, SceneKind.Unknown, SceneKind.Wall, SceneKind.Roof, SceneKind.Ground, SceneKind.Building, SceneKind.Glass, SceneKind.Water };

	/// <summary>Null when something that can be moved is selected; else the question to ask.</summary>
	public static Question NeedObject(IntentContext ctx)
	{
		List<SceneItem> sel = ctx.Selection.ToList();
		if (sel.Count == 0)
		{
			return Questions.SelectFirst("the object", "l'objet");
		}
		if (sel.All(s => s.Kind == SceneKind.Person || s.Kind == SceneKind.Tree || s.Kind == SceneKind.Lawn || s.Kind == SceneKind.Animal || s.Kind == SceneKind.Crowd))
		{
			return null;
		}
		return null;
	}

	/// <summary>
	/// Rotation convention of the language layer (documented in docs/INTENT.md): an angle is counter-clockwise as seen from ABOVE (plan view)
	/// when positive. "to the right", "à droite", "vers la droite" mean clockwise as seen from above (a negative angle); "to the left",
	/// "à gauche" mean counter-clockwise. When the request ties left or right to a camera, a screen or a view the layer asks (F-05).
	/// </summary>
	public static bool HasRightWord(Clause c)
	{
		return (c.Has("right", "rightwards", "rightward", "droite") && !c.HasPhrase("right angle") && !c.HasPhrase("all right") && !c.HasPhrase("right now") && !c.HasPhrase("right away")) && !HasLeftWord(c);
	}

	public static bool HasLeftWord(Clause c)
	{
		return c.Has("left", "leftwards", "leftward", "gauche");
	}

	public static bool CameraRelative(Clause c)
	{
		return c.Has("camera", "screen", "viewport", "view", "ecran", "vue", "viewer", "spectateur") || c.HasPhrase("my right") || c.HasPhrase("my left") || c.HasPhrase("your right") || c.HasPhrase("your left") || c.HasPhrase("ma droite") || c.HasPhrase("ma gauche") || c.HasPhrase("votre droite") || c.HasPhrase("votre gauche");
	}

	public static bool Clockwise(Clause c)
	{
		return (c.Has("clockwise", "horaire") || c.HasPhrase("sens des aiguilles d une montre") || c.HasPhrase("sens des aiguilles") || HasRightWord(c)) && !CounterClockwise(c);
	}

	/// <summary>"to the right, counterclockwise" or "to the left, clockwise": two direction words that name opposite ways. The layer does not pick one (QC-1 N-8): it asks.</summary>
	public static bool Contradictory(Clause c)
	{
		bool ccwWord = c.Has("counterclockwise", "anticlockwise", "counter-clockwise", "trigonometrique", "antihoraire") || c.HasPhrase("counter clockwise") || c.HasPhrase("anti horaire") || c.HasPhrase("anti clockwise") || c.HasPhrase("sens inverse") || c.HasPhrase("sens trigonometrique") || c.HasPhrase("contraire des aiguilles");
		bool cwWord = (c.Has("clockwise", "horaire") && !ccwWord) || c.HasPhrase("sens des aiguilles d une montre") || c.HasPhrase("sens des aiguilles");
		bool right = c.Has("right", "rightwards", "rightward", "droite") && !c.HasPhrase("right angle") && !c.HasPhrase("all right") && !c.HasPhrase("right now") && !c.HasPhrase("right away");
		bool left = HasLeftWord(c);
		return (cwWord || right) && (ccwWord || left);
	}

	public static bool CounterClockwise(Clause c)
	{
		return c.Has("counterclockwise", "anticlockwise", "counter-clockwise", "trigonometrique", "antihoraire") || c.HasPhrase("counter clockwise") || c.HasPhrase("anti horaire") || c.HasPhrase("anti clockwise") || c.HasPhrase("sens inverse") || c.HasPhrase("sens trigonometrique") || c.HasPhrase("contraire des aiguilles") || HasLeftWord(c);
	}
}

/// <summary>"Rotate the selected part to line up with the other parts of the fence."</summary>
public sealed class RotateToPeersOp : IntentOperation
{
	public override string Id => "geom.rotate_to_peers";

	public override string Module => "Geometry";

	public override Bilingual Name => new Bilingual("Line a part up with the others", "Aligner une pièce avec les autres");

	public override string[] ExamplesEn => new[] { "rotate the selected part to line up with the other parts of the fence", "align this panel with the others" };

	public override string[] ExamplesFr => new[] { "tourne la pièce sélectionnée pour l'aligner avec les autres pièces de la clôture", "aligne ce panneau avec les autres" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("peers", SlotType.Text) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("turn", "switch") && c.Has("on", "off") && !c.Quantities.Any(q => q.Kind == UnitKind.Angle))
		{
			// "turn the solid on", "switch the grid off": a switch, not a rotation
			return null;
		}
		bool line = c.HasPhrase("line up") || c.HasPhrase("line it up") || c.HasPhrase("lined up") || c.HasPhrase("in line") || c.HasPhrase("dans l alignement") || c.HasPhrase("en ligne avec") || c.HasPhrase("dans le prolongement");
		bool align = OpHelp.HasAny(c, Lex.VerbAlign) && !c.Has("lines") || c.Has("straighten", "redresse", "parallel", "parallele", "paralleles", "alignement");
		bool others = OpHelp.HasAny(c, Lex.NounOthers) || c.Has("fence", "cloture", "posts", "poteaux", "panels", "panneaux", "peers", "neighbours", "neighbors");
		if (!(line || align) || !others)
		{
			return null;
		}
		if (c.Has("sun", "soleil", "tree", "arbre", "person", "personne", "city", "ville", "lawn", "pelouse"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		string noun = "";
		int fi = OpHelp.IndexOfAny(c, Lex.NounFence);
		if (fi >= 0)
		{
			noun = c.Fold(fi) == "cloture" || c.Fold(fi) == "clotures" ? "cloture" : "fence";
			call.Set("peers", noun);
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			string f = c.Fold(i);
			if (c.Toks[i].Kind == TokKind.Word && (Lex.VerbRotate.Contains(f) || Lex.VerbAlign.Contains(f) || Lex.NounOthers.Contains(f) || Lex.NounPart.Contains(f) || Lex.NounFence.Contains(f) || Lex.AdjSelected.Contains(f) || Lex.Pronouns.Contains(f) || f == "line" || f == "up" || f == "straighten" || f == "redresse" || f == "dans" || f == "alignement" || f == "la" || f == "l" || f == "with" || f == "avec" || f == "to" || f == "pour" || f == "comme" || f == "of" || f == "de" || f == "du" || f == "d" || f == "the" || f == "les" || f == "ce" || f == "this" || f == "in" || f == "en" || f == "mets" || f == "make" || f == "parallel" || f == "parallele" || f == "paralleles" || f == "rends" || f == "rest" || f == "reste"))
			{
				c.Consume(i, i);
			}
		}
		// the part itself
		List<SceneItem> sel = env.Context.Selection.ToList();
		if (sel.Count == 0)
		{
			return Make(0.9, call, Questions.SelectFirst("the part to turn", "la pièce à tourner"));
		}
		if (sel.Count > 1)
		{
			return Make(0.9, call, Questions.Missing("one-part", "Select just one part: the other parts are found around it.", "Sélectionnez une seule pièce : les autres sont retrouvées autour d'elle."));
		}
		PeerResolver.Peers peers = PeerResolver.Resolve(sel[0], env.Context.Scene, noun == "cloture" ? "clot" : noun);
		if (peers.Items.Count == 0)
		{
			return Make(0.9, call, Questions.Missing("no-peers", "I could not find the other parts. Put the parts of the fence in one group or on one layer, then try again.", "Je n'ai pas trouvé les autres pièces. Mettez les pièces de la clôture dans un même groupe ou sur un même calque, puis réessayez."));
		}
		return Make(0.95, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		List<SceneItem> sel = ctx.Selection.ToList();
		if (sel.Count != 1)
		{
			return PlanPart.Fail(OpHelp.B("Select just one part.", "Sélectionnez une seule pièce."));
		}
		SceneItem item = sel[0];
		string noun = call.Str("peers");
		PeerResolver.Peers peers = PeerResolver.Resolve(item, ctx.Scene, noun == "cloture" ? "clot" : noun);
		PartGeometry part = PeerResolver.GeometryOf(item);
		List<PartGeometry> others = peers.Items.Select(PeerResolver.GeometryOf).ToList();
		RotateToPeersResult r = RotateToPeers.Compute(part, others);
		if (!r.Ok)
		{
			return PlanPart.Fail(Explain(r.Failure, r.PeerCount));
		}
		string how = r.Method == "local" ? OpHelp.B("the line through its nearest neighbours", "la ligne de ses voisines les plus proches").En : r.Method == "line" ? "the line through the other parts" : "the direction the other parts share";
		string howFr = r.Method == "local" ? "la ligne de ses voisines les plus proches" : r.Method == "line" ? "la ligne passant par les autres pièces" : "la direction commune des autres pièces";
		string basis = peers.Basis == "group" ? "same group" : peers.Basis == "layer" ? "same layer" : peers.Basis == "name" ? "same name" : "nearest parts";
		string basisFr = peers.Basis == "group" ? "même groupe" : peers.Basis == "layer" ? "même calque" : peers.Basis == "name" ? "même nom" : "pièces les plus proches";
		PlanPart plan = new PlanPart();
		if (r.AlreadyAligned)
		{
			plan.Steps.Add(new PlanStep { Operation = Id, ReadOnly = true, Text = OpHelp.B("The part already lines up with the other " + r.PeerCount + " (within 0.05°); nothing to turn.", "La pièce est déjà alignée avec les " + r.PeerCount + " autres (à 0,05° près) ; rien à tourner."), Run = host => StepResult.Done(0, OpHelp.B("Already lined up.", "Déjà alignée.")) });
			return plan;
		}
		string dir = r.DeltaDeg > 0 ? "counter-clockwise" : "clockwise";
		string dirFr = r.DeltaDeg > 0 ? "dans le sens anti-horaire" : "dans le sens horaire";
		string id = item.Id;
		double delta = r.DeltaDeg, px = r.PivotX, py = r.PivotY;
		plan.Steps.Add(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Turn the selected part " + OpHelp.Format(Math.Abs(delta), 2) + "° " + dir + " about its own centre to line up with " + how + " (" + r.PeerCount + " other parts, " + basis + ").", "Tourner la pièce sélectionnée de " + OpHelp.Format(Math.Abs(delta), 2) + "° " + dirFr + " autour de son centre pour l'aligner sur " + howFr + " (" + r.PeerCount + " autres pièces, " + basisFr + ")."),
			Run = host =>
			{
				IGeometryIntentHost h = host.Service<IGeometryIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot turn objects.", "Cette session ne peut pas tourner d'objets."));
				}
				return h.RotateAbout(id, delta, px, py) ? StepResult.Done(1, OpHelp.B("Part turned.", "Pièce tournée.")) : StepResult.Fail(OpHelp.B("The part could not be turned (is it locked?).", "La pièce n'a pas pu être tournée (est-elle verrouillée ?)."));
			}
		});
		if (r.OffsetM > 0.05)
		{
			plan.Warnings.Add(OpHelp.B("The part is " + OpHelp.Format(r.OffsetM) + " m away from the line of the others; it is only turned, not moved.", "La pièce est à " + OpHelp.Format(r.OffsetM) + " m de la ligne des autres ; elle est seulement tournée, pas déplacée."));
		}
		if (r.Method == "local")
		{
			plan.Warnings.Add(OpHelp.B("The other parts do not all point the same way (a curved fence); the direction of the fence at this part was used.", "Les autres pièces ne pointent pas toutes dans le même sens (clôture courbe) ; la direction de la clôture à cet endroit a été utilisée."));
		}
		return plan;
	}

	public static Bilingual Explain(RotateFailure f, int peers)
	{
		switch (f)
		{
		case RotateFailure.NoPeers:
			return OpHelp.B("There are no other parts to line up with.", "Il n'y a pas d'autres pièces sur lesquelles s'aligner.");
		case RotateFailure.PartHasNoDirection:
			return OpHelp.B("This part is as wide as it is long, so it has no direction to turn. Pick a panel or a rail.", "Cette pièce est aussi large que longue : elle n'a pas de direction à tourner. Choisissez un panneau ou une lisse.");
		case RotateFailure.PeersDisagree:
			return OpHelp.B("The other parts point in many different directions, so there is no line to follow. Check which parts belong to the fence.", "Les autres pièces pointent dans des directions très différentes : il n'y a pas de ligne à suivre. Vérifiez quelles pièces font partie de la clôture.");
		case RotateFailure.PeersHaveNoDirection:
			return OpHelp.B("The other parts have no direction of their own and there are fewer than two of them, so no line can be drawn.", "Les autres pièces n'ont pas de direction propre et il y en a moins de deux : aucune ligne ne peut être tracée.");
		default:
			return OpHelp.B("The part could not be lined up.", "La pièce n'a pas pu être alignée.");
		}
	}
}

public sealed class RotateOp : IntentOperation
{
	public override string Id => "geom.rotate";

	public override string Module => "Geometry";

	public override Bilingual Name => new Bilingual("Rotate the selection", "Tourner la sélection");

	public override string[] ExamplesEn => new[] { "rotate it 45 degrees clockwise", "turn it 30 degrees counterclockwise" };

	public override string[] ExamplesFr => new[] { "tourne-la de 45 degrés dans le sens horaire", "pivote-la de 15 degrés" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("angle", SlotType.Number).Range(-3600, 3600).In("degrees") };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("turn", "switch") && c.Has("on", "off") && !c.Quantities.Any(q => q.Kind == UnitKind.Angle))
		{
			// "turn the solid on", "switch the grid off": a switch, not a rotation
			return null;
		}
		bool verb = c.Has("rotate", "spin", "pivot", "pivote", "pivoter", "tourne", "tourner", "turn", "tournez", "pivotez");
		if (!verb || c.Has("face", "facing", "regarde", "regardent", "texture", "motif", "pattern") || c.Has("person", "personne", "tree", "arbre", "sun", "soleil"))
		{
			return null;
		}
		if (c.HasPhrase("line up") || c.Has("align", "aligne", "parallel", "parallele", "straighten", "redresse") || c.Has("others", "autres"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		List<Quantity> angles = c.Quantities.Where(q => q.Kind == UnitKind.Angle).ToList();
		int vi = c.IndexOfWord("rotate", "spin", "pivot", "pivote", "pivoter", "tourne", "tourner", "turn", "tournez", "pivotez");
		c.Consume(vi, vi);
		Subject s = OpHelp.FindSubject(c, env.Context);
		if (s.NounIndex >= 0)
		{
			c.Consume(s.NounIndex, s.NounIndex);
		}
		c.ConsumeWords("it", "la", "le", "the", "l", "selected", "selection", "selectionne", "selectionnee", "object", "objet", "by", "de", "d", "of", "to", "a", "this", "ce", "cette", "part", "piece", "clockwise", "counterclockwise", "anticlockwise", "horaire", "anti", "dans", "sens", "le", "trigonometrique", "des", "aiguilles", "montre", "une", "en", "left", "right", "rightwards", "leftwards", "droite", "gauche", "vers", "toward", "towards");
		if (angles.Count == 0)
		{
			return Make(0.8, call, OpHelp.Choose("how-many-degrees", "By how many degrees? For example 45 degrees, or 45 degrees clockwise.", "De combien de degrés ? Par exemple 45 degrés, ou 45 degrés dans le sens horaire."));
		}
		if (angles.Count > 1)
		{
			return Make(0.8, call, OpHelp.Choose("which-angle", "Two angles were given. Which one?", "Deux angles sont donnés. Lequel ?"));
		}
		Quantity q = angles[0];
		if (q.Ambiguous)
		{
			return Make(0.85, call, OpHelp.NumberAmbiguity(q, "angle", "", "", v => OpHelp.Format(v)));
		}
		c.Consume(q.First, q.Last);
		double angle = q.Si;
		bool hand = GeometryReader.HasRightWord(c) || GeometryReader.HasLeftWord(c);
		bool turnWord = GeometryReader.Clockwise(c) || GeometryReader.CounterClockwise(c);
		if (q.Negative && turnWord)
		{
			// "-30 degrees clockwise": a sign and a direction word both give the direction
			double mag = Math.Abs(angle);
			return Make(0.85, call, OpHelp.Choose("angle-sign-and-word", "\"" + q.Text + " degrees\" has a minus sign and also names a direction. Which way?", "« " + q.Text + " degrés » a un signe moins et nomme aussi un sens. Dans quel sens ?",
				("cw", OpHelp.Format(mag) + " degrees clockwise", OpHelp.Format(mag) + " degrés dans le sens horaire", "angle", TextTools.Num(-mag)), ("ccw", OpHelp.Format(mag) + " degrees counter-clockwise", OpHelp.Format(mag) + " degrés dans le sens anti-horaire", "angle", TextTools.Num(mag))));
		}
		if (GeometryReader.Contradictory(c))
		{
			double mag = Math.Abs(angle);
			return Make(0.85, call, OpHelp.Choose("direction-words-disagree", "The direction words in your request name opposite ways. Which way do you want to turn it?", "Les mots de direction de votre demande désignent des sens opposés. Dans quel sens voulez-vous la tourner ?",
				("cw", OpHelp.Format(mag) + " degrees clockwise", OpHelp.Format(mag) + " degrés dans le sens horaire", "angle", TextTools.Num(-mag)), ("ccw", OpHelp.Format(mag) + " degrees counter-clockwise", OpHelp.Format(mag) + " degrés dans le sens anti-horaire", "angle", TextTools.Num(mag))));
		}
		if (hand && GeometryReader.CameraRelative(c))
		{
			double mag = Math.Abs(angle);
			bool right = GeometryReader.HasRightWord(c);
			return Make(0.85, call, OpHelp.Choose("left-right-from-where", "Left and right depend on where you stand. Seen from above (plan view), right is clockwise. Which way do you want to turn it?", "La gauche et la droite dépendent d'où l'on regarde. Vu de dessus (vue en plan), la droite est le sens horaire. Dans quel sens voulez-vous la tourner ?",
				("cw", OpHelp.Format(mag) + " degrees clockwise seen from above" + (right ? " (right)" : ""), OpHelp.Format(mag) + " degrés dans le sens horaire vu de dessus" + (right ? " (droite)" : ""), "angle", TextTools.Num(-mag)), ("ccw", OpHelp.Format(mag) + " degrees counter-clockwise seen from above" + (right ? "" : " (left)"), OpHelp.Format(mag) + " degrés dans le sens anti-horaire vu de dessus" + (right ? "" : " (gauche)"), "angle", TextTools.Num(mag))));
		}
		if (GeometryReader.Clockwise(c))
		{
			angle = -Math.Abs(angle);
		}
		else if (GeometryReader.CounterClockwise(c))
		{
			angle = Math.Abs(angle);
		}
		if (Math.Abs(angle) > 3600)
		{
			return Make(0.85, call, OpHelp.Choose("angle-range", "An angle of " + OpHelp.Format(angle) + " degrees is too large.", "Un angle de " + OpHelp.Format(angle) + " degrés est trop grand."));
		}
		call.Set("angle", angle);
		if (env.Context.Selection.Count() == 0)
		{
			return Make(0.9, call, Questions.SelectFirst("the object", "l'objet"));
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		double a = call.Num("angle");
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Rotate the selection " + OpHelp.Format(Math.Abs(a)) + "° " + (a >= 0 ? "counter-clockwise" : "clockwise") + " about the vertical axis through each object's centre.", "Tourner la sélection de " + OpHelp.Format(Math.Abs(a)) + "° " + (a >= 0 ? "dans le sens anti-horaire" : "dans le sens horaire") + " autour de l'axe vertical passant par le centre de chaque objet."),
			Run = host =>
			{
				IGeometryIntentHost h = host.Service<IGeometryIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot turn objects.", "Cette session ne peut pas tourner d'objets."));
				}
				int n = h.RotateSelection(a);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Turned " + n + " object(s).", n + " objet(s) tourné(s).")) : StepResult.Fail(OpHelp.B("Nothing was turned.", "Rien n'a été tourné."));
			}
		});
	}
}

public sealed class MoveOp : IntentOperation
{
	public override string Id => "geom.move";

	public override string Module => "Geometry";

	public override Bilingual Name => new Bilingual("Move the selection", "Déplacer la sélection");

	public override string[] ExamplesEn => new[] { "move the selected object 2 m north", "move it 5 ft east", "move it 3 m up" };

	public override string[] ExamplesFr => new[] { "déplace l'objet sélectionné de 2 m vers le nord", "déplace-le de 5 pieds vers l'est", "déplace-le de 3 m vers le haut" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("dx", SlotType.Number).Range(-100000, 100000).In("m"), new SlotSpec("dy", SlotType.Number).Range(-100000, 100000).In("m"), new SlotSpec("dz", SlotType.Number).Range(-100000, 100000).In("m") };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = OpHelp.IsMoveRequest(c);
		if (!verb || c.Has("sun", "soleil"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		int vi = OpHelp.IndexOfAny(c, Lex.VerbMoveObject);
		c.Consume(vi, vi);
		Subject s = OpHelp.FindSubject(c, env.Context);
		if (s.NounIndex >= 0)
		{
			c.Consume(s.NounIndex, s.NounIndex);
		}
		c.ConsumeWords("it", "le", "la", "the", "l", "selected", "selection", "selectionne", "selectionnee", "object", "objet", "by", "de", "d", "of", "to", "a", "this", "ce", "vers", "towards", "toward", "au", "du", "des", "les");
		List<Quantity> lengths = c.Quantities.Where(q => q.Kind == UnitKind.Length).ToList();
		if (lengths.Count == 0)
		{
			return Make(0.8, call, OpHelp.Choose("how-far", "How far? For example 2 m north.", "De combien ? Par exemple 2 m vers le nord."));
		}
		Quantity q = lengths[0];
		if (q.Ambiguous)
		{
			return Make(0.85, call, OpHelp.NumberAmbiguity(q, "distance", "m", "m", v => OpHelp.Metres(v, false)));
		}
		c.Consume(q.First, q.Last);
		string slot = null;
		double sign = 1;
		bool usedSide = false;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind != TokKind.Word)
			{
				continue;
			}
			string f = c.Fold(i);
			string cand = null;
			double sg = 1;
			switch (f)
			{
			case "north":
			case "nord":
				cand = "dy";
				break;
			case "south":
			case "sud":
				cand = "dy";
				sg = -1;
				break;
			case "east":
			case "est":
				cand = "dx";
				break;
			case "west":
			case "ouest":
				cand = "dx";
				sg = -1;
				break;
			case "left":
			case "leftwards":
			case "gauche":
				cand = "dx";
				sg = -1;
				usedSide = true;
				break;
			case "right":
			case "rightwards":
			case "droite":
				cand = "dx";
				usedSide = true;
				break;
			case "up":
			case "upward":
			case "upwards":
			case "haut":
				cand = "dz";
				break;
			case "down":
			case "downward":
			case "downwards":
			case "bas":
				cand = "dz";
				sg = -1;
				break;
			}
			if (cand != null)
			{
				if (slot != null)
				{
					return Make(0.8, call, OpHelp.Choose("one-direction", "Give one direction at a time.", "Donnez une seule direction à la fois."));
				}
				slot = cand;
				sign = sg;
				c.Consume(i, i);
			}
		}
		if (slot == null)
		{
			return Make(0.8, call, OpHelp.Choose("which-direction", "In which direction: north, south, east, west, up or down?", "Dans quelle direction : nord, sud, est, ouest, haut ou bas ?"));
		}
		call.Set(slot, sign * q.Si);
		if (usedSide)
		{
			call.Assumptions.Add(OpHelp.B("left and right are read on the plan with north up: left is west, right is east", "la gauche et la droite se lisent sur le plan avec le nord en haut : la gauche est l'ouest, la droite est l'est"));
		}
		if (env.Context.Selection.Count() == 0)
		{
			return Make(0.9, call, Questions.SelectFirst("the object", "l'objet"));
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		double dx = call.Num("dx", 0), dy = call.Num("dy", 0), dz = call.Num("dz", 0);
		string en = dx != 0 ? OpHelp.Format(Math.Abs(dx)) + " m " + (dx > 0 ? "east" : "west") : dy != 0 ? OpHelp.Format(Math.Abs(dy)) + " m " + (dy > 0 ? "north" : "south") : OpHelp.Format(Math.Abs(dz)) + " m " + (dz > 0 ? "up" : "down");
		string fr = dx != 0 ? OpHelp.Format(Math.Abs(dx)) + " m vers l'" + (dx > 0 ? "est" : "ouest") : dy != 0 ? OpHelp.Format(Math.Abs(dy)) + " m vers le " + (dy > 0 ? "nord" : "sud") : OpHelp.Format(Math.Abs(dz)) + " m vers le " + (dz > 0 ? "haut" : "bas");
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Move the selection " + en + " (north is the model's +Y axis).", "Déplacer la sélection de " + fr + " (le nord est l'axe +Y du modèle)."),
			Run = host =>
			{
				IGeometryIntentHost h = host.Service<IGeometryIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot move objects.", "Cette session ne peut pas déplacer d'objets."));
				}
				int n = h.MoveSelection(dx, dy, dz);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Moved " + n + " object(s).", n + " objet(s) déplacé(s).")) : StepResult.Fail(OpHelp.B("Nothing was moved.", "Rien n'a été déplacé."));
			}
		});
	}
}

public sealed class ScaleOp : IntentOperation
{
	public override string Id => "geom.scale";

	public override string Module => "Geometry";

	public override Bilingual Name => new Bilingual("Scale the selection", "Mettre la sélection à l'échelle");

	public override string[] ExamplesEn => new[] { "scale the object to 50 percent", "make the object twice as big" };

	public override string[] ExamplesFr => new[] { "mets l'objet à 50 % de sa taille", "rends l'objet deux fois plus grand" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("factor", SlotType.Number).Range(0.01, 100) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		Subject s = OpHelp.FindSubject(c, env.Context);
		bool scaleVerb = c.Has("scale", "resize", "enlarge", "shrink", "agrandis", "agrandir", "reduis", "reduire", "redimensionne", "rescale");
		RelativeChange size = c.Relatives.FirstOrDefault(r => r.Dim == Dim.Size && r.Mode == RelMode.Scale && !r.NeedsValue);
		bool sizePhrase = c.HasPhrase("de sa taille") || c.HasPhrase("of its size") || c.HasPhrase("of its original size") || c.HasPhrase("de sa taille d origine");
		if (!scaleVerb && size == null && !sizePhrase || c.Has("texture", "motif", "pattern") || c.Has("lawn", "pelouse", "sun", "soleil"))
		{
			return null;
		}
		bool surface = !s.Named && (s.Kind == SceneKind.Wall || s.Kind == SceneKind.Roof || s.Kind == SceneKind.Ground || s.Kind == SceneKind.Water || s.Kind == SceneKind.Glass);
		if (s.Named && (s.Kind == SceneKind.Person || s.Kind == SceneKind.Tree || s.Kind == SceneKind.Lawn || s.Kind == SceneKind.Building) || !s.Named && !surface && s.Kind != SceneKind.Part && s.Kind != SceneKind.Other && s.Kind != SceneKind.Unknown)
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		if (surface && !c.Has("object", "objet", "geometry", "geometrie", "piece", "part"))
		{
			return Make(0.8, call, OpHelp.Choose("object-or-texture", "Do you mean the size of the object, or the size of its texture pattern? Say \"scale the object\" or \"make the texture twice as big\".", "Voulez-vous la taille de l'objet, ou la taille du motif de sa texture ? Dites « mets l'objet à l'échelle » ou « rends la texture deux fois plus grande »."));
		}
		double factor = double.NaN;
		if (size != null)
		{
			factor = size.Value;
			c.Consume(size.First, size.Last);
		}
		else
		{
			List<Quantity> pc = c.Quantities.Where(q => q.Kind == UnitKind.Percent).ToList();
			if (pc.Count != 1)
			{
				return Make(0.8, call, OpHelp.Choose("scale-how", "By what factor? For example 50 percent, or twice as big.", "De quel facteur ? Par exemple 50 %, ou deux fois plus grand."));
			}
			Quantity q = pc[0];
			c.Consume(q.First, q.Last);
			int before = q.First - 1;
			string w = before >= 0 ? c.Fold(before) : "";
			bool increaseVerb = c.Has("enlarge", "agrandis", "agrandir");
			bool decreaseVerb = c.Has("shrink", "reduis", "reduire");
			if (increaseVerb)
			{
				factor = 1 + q.Value / 100.0;
			}
			else if (decreaseVerb)
			{
				factor = 1 - q.Value / 100.0;
			}
			else if (w == "to" || w == "a" || c.HasPhrase("de sa taille") || c.HasPhrase("of its size") || c.HasPhrase("of its original size"))
			{
				factor = q.Value / 100.0;
			}
			else
			{
				return Make(0.85, call, OpHelp.Choose("scale-meaning", "Do you mean scale to " + OpHelp.Format(q.Value) + " percent of the size, or make it " + OpHelp.Format(q.Value) + " percent bigger?", "Voulez-vous le mettre à " + OpHelp.Format(q.Value) + " % de sa taille, ou l'agrandir de " + OpHelp.Format(q.Value) + " % ?",
					("to", "To " + OpHelp.Format(q.Value) + " percent of the size", "À " + OpHelp.Format(q.Value) + " % de sa taille", "factor", TextTools.Num(q.Value / 100.0)), ("by", OpHelp.Format(q.Value) + " percent bigger", "Plus grand de " + OpHelp.Format(q.Value) + " %", "factor", TextTools.Num(1 + q.Value / 100.0))));
			}
		}
		if (double.IsNaN(factor) || factor < 0.01 || factor > 100)
		{
			return Make(0.85, call, OpHelp.Choose("scale-range", "That scale factor is outside 0.01 to 100.", "Ce facteur d'échelle sort de 0,01 à 100."));
		}
		call.Set("factor", factor);
		c.ConsumeWords("scale", "resize", "enlarge", "shrink", "agrandis", "agrandir", "reduis", "reduire", "redimensionne", "rescale", "it", "le", "la", "the", "l", "to", "by", "a", "de", "d", "of", "its", "sa", "size", "taille", "make", "rends", "mets", "selected", "selection", "selectionne", "selectionnee", "object", "objet", "twice", "double");
		if (env.Context.Selection.Count() == 0)
		{
			return Make(0.9, call, Questions.SelectFirst("the object", "l'objet"));
		}
		return Make(0.9, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		double f = call.Num("factor");
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Scale the selection by " + OpHelp.Format(f, 3) + " about the centre of each object.", "Mettre la sélection à l'échelle × " + OpHelp.Format(f, 3) + " autour du centre de chaque objet."),
			Run = host =>
			{
				IGeometryIntentHost h = host.Service<IGeometryIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot scale objects.", "Cette session ne peut pas mettre d'objets à l'échelle."));
				}
				int n = h.ScaleSelection(f);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Scaled " + n + " object(s).", n + " objet(s) mis à l'échelle.")) : StepResult.Fail(OpHelp.B("Nothing was scaled.", "Rien n'a été mis à l'échelle."));
			}
		});
	}
}
