using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Figures;

namespace Terra.Intent;

/// <summary>What a request says about one person: shared by "add a person" and "change the selected person".</summary>
internal sealed class PersonSlots
{
	public Dictionary<string, string> Set = new Dictionary<string, string>(StringComparer.Ordinal);

	public Question Question;

	public List<Bilingual> Assumptions = new List<Bilingual>();

	public bool Any => Set.Count > 0;
}

internal static class PersonReader
{
	private static readonly string[] ChildWords = { "child", "children", "kid", "kids", "enfant", "enfants", "gamin", "gamine" };

	private static readonly string[] YoungWords = { "boy", "boys", "girl", "girls", "garcon", "garcons", "fille", "filles" };

	private static readonly string[] OldWords = { "old", "elderly", "senior", "seniors", "vieux", "vieil", "vieille", "agee", "ages", "agees" };

	public static PersonSlots Read(Clause c, bool forEdit)
	{
		PersonSlots p = new PersonSlots();
		List<Quantity> lengths = OpHelp.Free(c, UnitKind.Length);
		bool removal = OpHelp.HasAny(c, Lex.VerbRemove) && !c.Has("get") || c.HasPhrase("take off") || c.HasPhrase("takes off") || c.HasPhrase("take it off");
		int personNoun = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			string f = c.Toks[i].Fold;
			if (c.Toks[i].Kind == TokKind.Word && Lex.NounPerson.Contains(f))
			{
				personNoun = i;
				if (Lex.SexWords.TryGetValue(f, out FigureSex sx) && !forEdit)
				{
					p.Set["sex"] = sx.ToString();
				}
				else if (Lex.SexWords.TryGetValue(f, out FigureSex sx2) && forEdit && !OpHelp.IsDefiniteBefore(c, i))
				{
					p.Set["sex"] = sx2.ToString();
				}
				c.Consume(i, i);
			}
		}
		// age
		bool ageGiven = false;
		foreach (Quantity q in c.Quantities.ToList())
		{
			if (OpHelp.InsideRelative(c, q))
			{
				continue;
			}
			if (q.Kind == UnitKind.Duration)
			{
				if (q.Ambiguous)
				{
					p.Question = OpHelp.NumberAmbiguity(q, "age", "years", "ans", v => OpHelp.Format(v));
					return p;
				}
				p.Set["age"] = TextTools.Num(Math.Round(q.Si, 4));
				ageGiven = true;
				c.Consume(q.First, q.Last);
			}
			else if ((q.Kind == UnitKind.None || q.Kind == UnitKind.Count) && q.First > 0 && (c.Fold(q.First - 1) == "of" || c.Fold(q.First - 1) == "de" || c.Fold(q.First - 1) == "aged" || c.Fold(q.First - 1) == "age" || c.Fold(q.First - 1) == "agee" || c.Fold(q.First - 1) == "d") && personNoun >= 0 && q.First > personNoun)
			{
				if (q.Ambiguous)
				{
					p.Question = OpHelp.NumberAmbiguity(q, "age", "years", "ans", v => OpHelp.Format(v));
					return p;
				}
				p.Set["age"] = TextTools.Num(q.Value);
				ageGiven = true;
				c.Consume(q.First - 1, q.Last);
			}
		}
		if (!ageGiven && personNoun >= 0)
		{
			for (int i = 0; i < c.Toks.Count; i++)
			{
				string f = c.Toks[i].Fold;
				if (Array.IndexOf(ChildWords, f) >= 0)
				{
					p.Set["age"] = "8";
					p.Assumptions.Add(OpHelp.B("a child is taken to be 8 years old (say an age to change it)", "un enfant est pris à 8 ans (indiquez un âge pour le changer)"));
				}
				else if (Array.IndexOf(YoungWords, f) >= 0 && !Lex.SexWords.ContainsKey(f) == false && false)
				{
				}
				else if (f == "teenager" || f == "teenagers" || f == "teen" || f == "adolescent" || f == "adolescente" || f == "adolescents" || f == "ado" || f == "ados")
				{
					p.Set["age"] = "15";
					p.Assumptions.Add(OpHelp.B("a teenager is taken to be 15 years old", "un adolescent est pris à 15 ans"));
				}
				else if (f == "baby" || f == "babies" || f == "bebe" || f == "bebes")
				{
					p.Set["age"] = "0.5";
					p.Assumptions.Add(OpHelp.B("a baby is taken to be 6 months old", "un bébé est pris à 6 mois"));
				}
				else if (f == "toddler" || f == "bambin")
				{
					p.Set["age"] = "2";
					p.Assumptions.Add(OpHelp.B("a toddler is taken to be 2 years old", "un petit enfant est pris à 2 ans"));
				}
				else if (Array.IndexOf(OldWords, f) >= 0 && i + 1 < c.Toks.Count && (Lex.NounPerson.Contains(c.Fold(i + 1)) || Lex.SexWords.ContainsKey(c.Fold(i + 1))) && !c.Toks.Skip(i + 1).Any(t => t.Fold == "years") || Array.IndexOf(OldWords, f) >= 0 && i > 0 && Lex.NounPerson.Contains(c.Fold(i - 1)) && (f == "agee" || f == "ages" || f == "agees" || f == "vieille"))
				{
					if (!p.Set.ContainsKey("age"))
					{
						p.Set["age"] = "70";
						p.Assumptions.Add(OpHelp.B("an old person is taken to be 70 years old", "une personne âgée est prise à 70 ans"));
					}
				}
				else
				{
					continue;
				}
				c.Consume(i, i);
				break;
			}
		}
		// height
		foreach (Quantity q in lengths)
		{
			if (q.Ambiguous)
			{
				p.Question = OpHelp.NumberAmbiguity(q, "height", "m", "m", v => OpHelp.Metres(v, false));
				return p;
			}
			p.Set["height"] = TextTools.Num(Math.Round(q.Si, 6));
			c.Consume(q.First, q.Last);
			for (int i = q.Last + 1; i < Math.Min(c.Toks.Count, q.Last + 3); i++)
			{
				string f = c.Fold(i);
				if (f == "tall" || f == "high" || f == "haut" || f == "haute" || f == "grand" || f == "grande" || f == "taille" || f == "tall" || f == "height" || f == "hauteur")
				{
					c.Consume(i, i);
				}
			}
			if (q.First > 0 && (c.Fold(q.First - 1) == "de" || c.Fold(q.First - 1) == "d" || c.Fold(q.First - 1) == "of"))
			{
				c.Consume(q.First - 1, q.First - 1);
			}
		}
		// activity
		if (Lex.FindActivity(c, out FigureActivity act, out int af, out int al, out bool amb))
		{
			if (amb)
			{
				p.Question = OpHelp.Choose("which-sit", "Where should the person sit?", "Où la personne doit-elle s'asseoir ?",
					("bench", "On a bench", "Sur un banc", "activity", "SitBench"), ("chair", "On a chair", "Sur une chaise", "activity", "SitChair"), ("ground", "On the ground", "Par terre", "activity", "SitGround"));
				return p;
			}
			if (NegatedActivityCue(c, af, al) >= 0 && !removal)
			{
				// "a person who is not walking" says what the person does not do, not what the person does: ask
				List<(string id, string en, string fr, string slot, string value)> options = new List<(string id, string en, string fr, string slot, string value)>();
				if (act != FigureActivity.Stand)
				{
					options.Add(("stand", "Standing", "Debout", "activity", "Stand"));
				}
				if (act != FigureActivity.SitBench)
				{
					options.Add(("bench", "Sitting on a bench", "Assis sur un banc", "activity", "SitBench"));
				}
				if (act != FigureActivity.SitChair)
				{
					options.Add(("chair", "Sitting on a chair", "Assis sur une chaise", "activity", "SitChair"));
				}
				if (act != FigureActivity.Walk)
				{
					options.Add(("walk", "Walking", "En marche", "activity", "Walk"));
				}
				p.Question = OpHelp.Choose("not-activity", "You said what the person does not do. What should the person do instead?", "Vous avez dit ce que la personne ne fait pas. Que doit-elle faire à la place ?", options.ToArray());
				return p;
			}
			p.Set["activity"] = act.ToString();
			c.Consume(af, al);
		}
		ReadClothes(c, p, removal);
		return p;
	}

	/// <summary>The index of a "not" / "ne ... pas" that negates the activity found at first..last, or -1.</summary>
	private static int NegatedActivityCue(Clause c, int first, int last)
	{
		for (int k = first - 1; k >= 0 && k >= first - 3; k--)
		{
			string f = c.Fold(k);
			if (c.Toks[k].Kind == TokKind.Word && (f == "not" || f == "never" || f == "isn't" || f == "isnt" || f == "doesn't" || f == "aren't" || f == "ne" || f == "n"))
			{
				return k;
			}
		}
		return last + 1 < c.Toks.Count && (c.Fold(last + 1) == "pas" || c.Fold(last + 1) == "jamais") ? first : -1;
	}

	private static bool IsClothesColour(string f) => Lex.ClothesColours.ContainsKey(f);

	private static void ReadClothes(Clause c, PersonSlots p, bool removal)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			Tok t = c.Toks[i];
			if (t.Kind != TokKind.Word)
			{
				continue;
			}
			string f = t.Fold;
			// glasses, backpack
			if (Lex.GlassesWords.Contains(f))
			{
				int cue = Negation.CueBefore(c, i);
				p.Set["glasses"] = (cue >= 0 || removal) ? "false" : "true";
				c.Consume(cue >= 0 ? cue : i, i);
				continue;
			}
			if (Lex.BackpackWords.Contains(f) || (f == "sac" && i + 2 < c.Toks.Count && c.Fold(i + 1) == "a" && c.Fold(i + 2) == "dos") || f == "backpack")
			{
				int end = Lex.BackpackWords.Contains(f) ? i : i + 2;
				int cue = Negation.CueBefore(c, i);
				p.Set["backpack"] = (cue >= 0 || removal) ? "false" : "true";
				c.Consume(cue >= 0 ? cue : i, end);
				continue;
			}
			if (Lex.Hats.TryGetValue(f, out string hat))
			{
				int cue = Negation.CueBefore(c, i);
				int first = cue >= 0 ? cue : i;
				if (cue >= 0 || removal)
				{
					p.Set["hat"] = "None";
					c.Consume(first, i);
					continue;
				}
				if (hat == "?")
				{
					bool wide = (i > 0 && (c.Fold(i - 1) == "wide" || c.Fold(i - 1) == "brimmed" || c.Fold(i - 1) == "large")) || c.HasPhrase("a large bord") || c.HasPhrase("a bord large") || c.HasPhrase("wide brimmed");
					if (wide)
					{
						hat = "WideHat";
						c.Consume(Math.Max(0, i - 2), i);
						for (int k = i + 1; k < Math.Min(c.Toks.Count, i + 4); k++)
						{
							if (c.Fold(k) == "bord" || c.Fold(k) == "large" || c.Fold(k) == "a" && c.Fold(k + 1) == "large" || c.Fold(k) == "brimmed")
							{
								c.Consume(k, k);
							}
						}
					}
					else
					{
						p.Question = OpHelp.Choose("which-hat", "Which kind of hat?", "Quel type de chapeau ?", ("cap", "A cap", "Une casquette", "hat", "Cap"), ("beanie", "A beanie", "Un bonnet", "hat", "Beanie"), ("wide", "A wide-brimmed hat", "Un chapeau à large bord", "hat", "WideHat"));
						return;
					}
				}
				p.Set["hat"] = hat;
				c.Consume(i, i);
				// a colour next to the hat
				continue;
			}
			bool frShort = f == "short" && c.Lang == Lang.Fr;
			if (Lex.Garments.TryGetValue(f, out (string part, string value) g) && f != "t" && (f != "short" || frShort) && !(f == "tank" && false))
			{
				if (f == "shoe" || f == "shoes" || f == "chaussures")
				{
					// shoes are rarely the point of a request; still read them when a colour is given
				}
				int cue = Negation.CueBefore(c, i);
				string colour = null;
				int colourIdx = -1;
				if (i > 0 && IsClothesColour(c.Fold(i - 1)) && c.Toks[i - 1].Kind == TokKind.Word)
				{
					colour = Lex.ClothesColours[c.Fold(i - 1)];
					colourIdx = i - 1;
				}
				else
				{
					int k = i + 1;
					if (k < c.Toks.Count && (c.Fold(k) == "en" || c.Fold(k) == "in" || c.Fold(k) == "to" || c.Fold(k) == "de" || c.Fold(k) == "d"))
					{
						k++;
					}
					if (k < c.Toks.Count && IsClothesColour(c.Fold(k)) && c.Toks[k].Kind == TokKind.Word)
					{
						// "bleu marine" / "sky blue" are not read; the plain colour is
						colour = Lex.ClothesColours[c.Fold(k)];
						colourIdx = k;
					}
				}
				if (removal || cue >= 0)
				{
					p.Set[g.part] = g.part == "shoes" ? "Barefoot" : "None";
					c.Consume(cue >= 0 ? cue : i, i);
					continue;
				}
				p.Set[g.part] = g.value;
				c.Consume(i, i);
				if (colour != null)
				{
					string key = g.part == "top" ? "topColour" : g.part == "bottom" ? "bottomColour" : "shoeColour";
					p.Set[key] = colour;
					c.Consume(Math.Min(i, colourIdx), Math.Max(i, colourIdx));
				}
				continue;
			}
		}
		// hair
		for (int i = 0; i < c.Toks.Count; i++)
		{
			string f = c.Fold(i);
			if (c.Toks[i].Kind == TokKind.Word && (f == "hair" || f == "cheveux" || f == "chevelure"))
			{
				string colour = null;
				int idx = -1;
				for (int k = Math.Max(0, i - 2); k <= Math.Min(c.Toks.Count - 1, i + 2); k++)
				{
					if (k != i && c.Toks[k].Kind == TokKind.Word && Lex.HairColours.TryGetValue(c.Fold(k), out string hc) && !c.Consumed.Contains(k))
					{
						colour = hc;
						idx = k;
						break;
					}
				}
				if (colour != null)
				{
					p.Set["hairColour"] = colour;
					c.Consume(Math.Min(i, idx), Math.Max(i, idx));
				}
			}
		}
	}

	/// <summary>A colour name in the language. French colour names are written lower case and used after "en" (invariant: "veste en noir", "robe en bleu"), so that no agreement in gender is needed.</summary>
	internal static string ColourWord(string id, Lang lang)
	{
		string w = OpHelp.EnumName("colour", id, lang);
		return lang == Lang.Fr && !w.StartsWith("#", StringComparison.Ordinal) ? w.ToLowerInvariant() : w;
	}

	internal static string ColourPhrase(string id, Lang lang)
	{
		return (lang == Lang.Fr ? " en " : " ") + ColourWord(id, lang);
	}

	public static string DescribeSlots(IntentCall call, Lang lang)
	{
		bool fr = lang == Lang.Fr;
		List<string> parts = new List<string>();
		if (call.Has("sex"))
		{
			parts.Add(call.Str("sex") == "Female" ? (fr ? "femme" : "female") : (fr ? "homme" : "male"));
		}
		if (call.Has("age"))
		{
			parts.Add(OpHelp.Format(call.Num("age")) + (fr ? " ans" : " years old"));
		}
		if (call.Has("height"))
		{
			parts.Add(OpHelp.Metres(call.Num("height"), fr) + (fr ? " de haut" : " tall"));
		}
		if (call.Has("activity") && Enum.TryParse(call.Str("activity"), out FigureActivity a))
		{
			parts.Add(OpHelp.ActivityName(a, lang));
		}
		if (call.Has("top"))
		{
			parts.Add(OpHelp.EnumName("top", call.Str("top"), lang) + (call.Has("topColour") ? ColourPhrase(call.Str("topColour"), lang) : ""));
		}
		else if (call.Has("topColour"))
		{
			parts.Add((fr ? "haut" : "top") + ColourPhrase(call.Str("topColour"), lang));
		}
		if (call.Has("bottom"))
		{
			parts.Add(OpHelp.EnumName("bottom", call.Str("bottom"), lang) + (call.Has("bottomColour") ? ColourPhrase(call.Str("bottomColour"), lang) : ""));
		}
		else if (call.Has("bottomColour"))
		{
			parts.Add((fr ? "bas" : "bottom") + ColourPhrase(call.Str("bottomColour"), lang));
		}
		if (call.Has("hairColour"))
		{
			parts.Add(fr ? "couleur des cheveux : " + ColourWord(call.Str("hairColour"), lang) : "hair " + call.Str("hairColour"));
		}
		if (call.Has("hat"))
		{
			parts.Add(call.Str("hat") == "None" ? (fr ? "sans chapeau" : "no hat") : fr ? OpHelp.EnumName("hat", call.Str("hat"), lang).ToLowerInvariant() : "hat " + call.Str("hat"));
		}
		if (call.Has("glasses"))
		{
			parts.Add(call.Bool("glasses") ? (fr ? "avec lunettes" : "with glasses") : (fr ? "sans lunettes" : "no glasses"));
		}
		if (call.Has("backpack"))
		{
			parts.Add(call.Bool("backpack") ? (fr ? "avec sac à dos" : "with a backpack") : (fr ? "sans sac à dos" : "no backpack"));
		}
		return string.Join(", ", parts);
	}

	public static FigurePersonOptions ToOptions(IntentCall call, List<Msg> messages)
	{
		FigurePersonOptions o = new FigurePersonOptions();
		if (call.Has("age"))
		{
			o.Age = call.Num("age");
		}
		if (call.Has("sex") && Enum.TryParse(call.Str("sex"), out FigureSex sx))
		{
			o.Sex = sx;
		}
		if (call.Has("height"))
		{
			o.HeightCm = call.Num("height") * 100.0;
		}
		if (call.Has("activity") && Enum.TryParse(call.Str("activity"), out FigureActivity a))
		{
			o.Activity = a;
		}
		if (call.Has("hat") && Enum.TryParse(call.Str("hat"), out FigureHat h))
		{
			o.Hat = h;
		}
		if (call.Has("glasses"))
		{
			o.Glasses = call.Bool("glasses");
		}
		if (call.Has("backpack"))
		{
			o.Backpack = call.Bool("backpack");
		}
		if (call.Has("top") && Enum.TryParse(call.Str("top"), out FigureTop t))
		{
			o.Top = t;
		}
		if (call.Has("topColour"))
		{
			o.TopColour = call.Str("topColour");
		}
		if (call.Has("bottom") && Enum.TryParse(call.Str("bottom"), out FigureBottom b))
		{
			o.Bottom = b;
		}
		if (call.Has("bottomColour"))
		{
			o.BottomColour = call.Str("bottomColour");
		}
		if (call.Has("shoeColour"))
		{
			o.ShoeColour = call.Str("shoeColour");
		}
		if (call.Has("shoes") && Enum.TryParse(call.Str("shoes"), out FigureShoes s))
		{
			o.Shoes = s;
		}
		if (call.Has("hairColour"))
		{
			o.HairColour = call.Str("hairColour");
		}
		return PersonSpecs.Normalize(o, messages);
	}

	public static readonly string[] Activities = Enum.GetNames(typeof(FigureActivity));
}

public sealed class FigureAddPersonOp : IntentOperation
{
	public override string Id => "figure.add_person";

	public override string Module => "Figures";

	public override Bilingual Name => new Bilingual("Add a person", "Ajouter une personne");

	public override string[] ExamplesEn => new[] { "add a woman of 35 walking", "put a 6 ft tall man in the scene", "add two children playing football" };

	public override string[] ExamplesFr => new[] { "ajoute une femme de 35 ans qui marche", "mets un homme de 1,80 m", "ajoute deux enfants qui jouent au football" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("count", SlotType.Integer).Range(1, 500), new SlotSpec("age", SlotType.Number).Range(0, 100).In("years"), new SlotSpec("height", SlotType.Number).Range(0.4, 2.4).In("m"),
		new SlotSpec("sex", SlotType.Choice).Of("Female", "Male"), new SlotSpec("activity", SlotType.Choice).Of(PersonReader.Activities),
		new SlotSpec("hat", SlotType.Choice).Of(Enum.GetNames(typeof(FigureHat))), new SlotSpec("glasses", SlotType.Bool), new SlotSpec("backpack", SlotType.Bool),
		new SlotSpec("top", SlotType.Choice).Of(Enum.GetNames(typeof(FigureTop))), new SlotSpec("topColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("bottom", SlotType.Choice).Of(Enum.GetNames(typeof(FigureBottom))),
		new SlotSpec("bottomColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("hairColour", SlotType.Choice).Of(FigureColours.Hair), new SlotSpec("shoeColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("shoes", SlotType.Choice).Of(Enum.GetNames(typeof(FigureShoes)))
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		int noun = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.NounPerson.Contains(c.Toks[i].Fold) && !Lex.NounCrowd.Contains(c.Toks[i].Fold))
			{
				noun = i;
				break;
			}
		}
		if (noun < 0 || OpHelp.HasAny(c, Lex.NounCrowd))
		{
			return null;
		}
		bool add = OpHelp.HasAny(c, Lex.VerbAdd) && !OpHelp.HasAny(c, Lex.VerbRemove);
		bool edit = OpHelp.HasAny(c, Lex.VerbMake) && !add || OpHelp.HasAny(c, Lex.VerbRemove) || OpHelp.HasAny(c, Lex.VerbRotate);
		if (OpHelp.IsDefiniteBefore(c, noun) || edit && !add)
		{
			return null;
		}
		// many people with nothing individual to say are a crowd
		OpHelp.CountBefore(c, noun, out int count, out Quantity cq);
		OpHelp.CountWordKind cw = OpHelp.CountWordKind.None;
		int cwFirst = -1, cwLast = -1;
		if (add && cq == null)
		{
			cw = OpHelp.CountWord(c, noun, out cwFirst, out cwLast);
		}
		double score = add ? 0.9 : 0.55;
		int verb = OpHelp.IndexOfAny(c, Lex.VerbAdd);
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (cq != null)
		{
			c.Consume(cq.First, cq.Last);
		}
		else
		{
			for (int k = noun - 1; k >= 0 && k >= noun - 2; k--)
			{
				if (c.Fold(k) == "a" || c.Fold(k) == "an" || c.Fold(k) == "un" || c.Fold(k) == "une" || c.Fold(k) == "another")
				{
					c.Consume(k, k);
				}
			}
		}
		IntentCall call = new IntentCall { Operation = Id };
		OpHelp.ConsumePlaceHint(c, call);
		PersonSlots ps = PersonReader.Read(c, false);
		if (ps.Question != null)
		{
			return Make(score, call, ps.Question);
		}
		foreach (KeyValuePair<string, string> kv in ps.Set)
		{
			call.Slots[kv.Key] = kv.Value;
		}
		call.Assumptions.AddRange(ps.Assumptions);
		if (cq != null && cq.Ambiguous)
		{
			return Make(score, call, OpHelp.NumberAmbiguity(cq, "count", "", "", v => OpHelp.Format(v)));
		}
		// QC-8 M4: zero, a vague amount and a million are asked about, a couple and a pair are two
		if (cw == OpHelp.CountWordKind.Pair)
		{
			c.Consume(cwFirst, cwLast);
			count = 2;
		}
		else if (cw != OpHelp.CountWordKind.None)
		{
			c.Consume(cwFirst, cwLast);
			return Make(score, call, OpHelp.AskCount("people", "personnes", 5000, cw == OpHelp.CountWordKind.Zero ? "Nobody cannot be added." : ""));
		}
		else if (add && cq != null && cq.IsInteger && count < 1)
		{
			return Make(score, call, OpHelp.AskCount("people", "personnes", 5000, "Zero people cannot be added."));
		}
		if (count > 1)
		{
			if (cq != null && !cq.IsInteger)
			{
				return Make(score, call, OpHelp.Choose("count-whole", "A number of people must be whole.", "Un nombre de personnes doit être entier."));
			}
			call.Set("count", count);
		}
		bool individual = ps.Set.Keys.Any(k => k != "count");
		if (count > 10 && !individual)
		{
			return null;
		}
		if (call.Has("age") && (call.Num("age") < 0 || call.Num("age") > 100))
		{
			return Make(score, call, OpHelp.Choose("age-range", "An age of " + OpHelp.Format(call.Num("age")) + " years cannot be drawn; people are shown from 0 to 100 years.", "Un âge de " + OpHelp.Format(call.Num("age")) + " ans ne peut pas être dessiné ; les personnes vont de 0 à 100 ans."));
		}
		if (call.Has("height") && (call.Num("height") < 0.4 || call.Num("height") > 2.4))
		{
			return Make(score, call, OpHelp.Choose("height-range", "A height of " + OpHelp.Format(call.Num("height")) + " m is outside what a person can be (0.4 to 2.4 m).", "Une taille de " + OpHelp.Format(call.Num("height")) + " m sort de ce que peut être une personne (0,4 à 2,4 m)."));
		}
		c.Consume(noun, noun);
		return Make(score, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		List<Msg> messages = new List<Msg>();
		FigurePersonOptions spec;
		try
		{
			spec = PersonReader.ToOptions(call, messages);
		}
		catch (TerraException ex)
		{
			return PlanPart.Fail(OpHelp.FromMsgFull(ex.Msg));
		}
		int count = call.Has("count") ? (int)call.Num("count") : 1;
		string d = PersonReader.DescribeSlots(call, Lang.En), dfr = PersonReader.DescribeSlots(call, Lang.Fr);
		PlanStep step = new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B((count == 1 ? "Add a person" : "Add " + count + " people") + (d.Length > 0 ? " (" + d + ")" : "") + "; you click where to put " + (count == 1 ? "them" : "each one") + ".", (count == 1 ? "Ajouter une personne" : "Ajouter " + count + " personnes") + (dfr.Length > 0 ? " (" + dfr + ")" : "") + " ; vous cliquez à l'endroit voulu."),
			Run = host =>
			{
				IFigureIntentHost h = host.Service<IFigureIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot place people.", "Cette session ne peut pas placer de personnes."));
				}
				int n = h.AddPeople(spec, count);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Added " + n + " person(s).", n + " personne(s) ajoutée(s).")) : StepResult.Fail(OpHelp.B("Nobody was added.", "Personne n'a été ajouté."));
			}
		};
		PlanPart part = PlanPart.Of(step);
		foreach (Msg m in messages)
		{
			part.Warnings.Add(OpHelp.FromMsg(m));
		}
		return part;
	}
}

public sealed class FigureAddAnimalOp : IntentOperation
{
	public override string Id => "figure.add_animal";

	public override string Module => "Figures";

	public override Bilingual Name => new Bilingual("Add an animal", "Ajouter un animal");

	public override string[] ExamplesEn => new[] { "add a dog sitting", "put two horses grazing", "add 5 pigeons" };

	public override string[] ExamplesFr => new[] { "ajoute un chat qui dort", "mets deux chevaux qui broutent", "ajoute 5 pigeons" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("count", SlotType.Integer).Range(1, 500), new SlotSpec("species", SlotType.Choice).Of(Enum.GetNames(typeof(AnimalSpecies))), new SlotSpec("pose", SlotType.Choice).Of(Enum.GetNames(typeof(AnimalPose)))
	};

	/// <summary>"add a zebra": the library has twelve animals; a request for another one is answered with the list, not with nothing (QC-8 m1).</summary>
	private OpMatch UnsupportedAnimal(Clause c)
	{
		int u = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.UnsupportedAnimals.Contains(c.Toks[i].Fold) && !c.Excluded.Contains(c.Toks[i].Fold))
			{
				u = i;
				break;
			}
		}
		if (u < 0 || !OpHelp.HasAny(c, Lex.VerbAdd) || OpHelp.HasAny(c, Lex.VerbRemove))
		{
			return null;
		}
		string word = c.Toks[u].Raw;
		string[] names = Enum.GetNames(typeof(AnimalSpecies));
		(string id, string en, string fr, string slot, string value)[] options = names.Select(n => (n.ToLowerInvariant(), OpHelp.EnumName("species", n, Lang.En), OpHelp.EnumName("species", n, Lang.Fr), "species", n)).ToArray();
		string listEn = string.Join(", ", options.Select(o => o.en.ToLowerInvariant()));
		string listFr = string.Join(", ", options.Select(o => o.fr.ToLowerInvariant()));
		Question q = OpHelp.Choose("which-animal", "I cannot draw \"" + word + "\" yet. These animals are available: " + listEn + ". Which one do you want?", "Je ne sais pas encore dessiner « " + word + " ». Ces animaux existent : " + listFr + ". Lequel voulez-vous ?", options);
		IntentCall call = new IntentCall { Operation = Id };
		c.Consume(u, u);
		return Make(0.8, call, q);
	}

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		int noun = -1;
		AnimalSpecies sp = AnimalSpecies.Dog;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.AnimalWords.TryGetValue(c.Toks[i].Fold, out sp))
			{
				noun = i;
				break;
			}
		}
		if (noun < 0)
		{
			return UnsupportedAnimal(c);
		}
		if (c.Excluded.Contains(c.Toks[noun].Fold) || Lex.NounCrowd.Count > 0 && OpHelp.HasAny(c, Lex.NounCrowd) && false)
		{
			return null;
		}
		bool add = OpHelp.HasAny(c, Lex.VerbAdd) && !OpHelp.HasAny(c, Lex.VerbRemove);
		if (OpHelp.IsDefiniteBefore(c, noun) && !add || OpHelp.HasAny(c, Lex.VerbRemove))
		{
			return null;
		}
		double score = add ? 0.9 : 0.6;
		int verb = OpHelp.IndexOfAny(c, Lex.VerbAdd);
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		IntentCall call = new IntentCall { Operation = Id };
		call.Set("species", sp.ToString());
		c.Consume(noun, noun);
		OpHelp.ConsumePlaceHint(c, call);
		OpHelp.CountBefore(c, noun, out int count, out Quantity cq);
		if (cq != null)
		{
			c.Consume(cq.First, cq.Last);
			if (cq.Ambiguous)
			{
				return Make(score, call, OpHelp.NumberAmbiguity(cq, "count", "", "", v => OpHelp.Format(v)));
			}
			if (cq.IsInteger && count < 1)
			{
				return Make(score, call, OpHelp.AskCount("animals", "animaux", 500, "Zero animals cannot be added."));
			}
			if (count > 1)
			{
				call.Set("count", count);
			}
		}
		else if (add)
		{
			OpHelp.CountWordKind cw = OpHelp.CountWord(c, noun, out int cwFirst, out int cwLast);
			if (cw == OpHelp.CountWordKind.Pair)
			{
				c.Consume(cwFirst, cwLast);
				call.Set("count", 2);
			}
			else if (cw != OpHelp.CountWordKind.None)
			{
				c.Consume(cwFirst, cwLast);
				return Make(score, call, OpHelp.AskCount("animals", "animaux", 500, cw == OpHelp.CountWordKind.Zero ? "Nothing cannot be added." : ""));
			}
		}
		for (int k = noun - 1; k >= 0 && k >= noun - 3; k--)
		{
			string f = c.Fold(k);
			if (f == "a" || f == "an" || f == "un" || f == "une" || f == "flock" || f == "herd" || f == "troupeau" || f == "of" || f == "de" || f == "d" || f == "pack" || f == "group" || f == "groupe")
			{
				c.Consume(k, k);
			}
		}
		if (Lex.FindAnimalPose(c, out AnimalPose pose, out int pf, out int pl))
		{
			call.Set("pose", pose.ToString());
			c.Consume(pf, pl);
		}
		return Make(score, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		FigureAnimalOptions o = new FigureAnimalOptions();
		if (Enum.TryParse(call.Str("species"), out AnimalSpecies sp))
		{
			o.Species = sp;
		}
		if (Enum.TryParse(call.Str("pose"), out AnimalPose pose))
		{
			o.Pose = pose;
		}
		int count = call.Has("count") ? (int)call.Num("count") : 1;
		string spEn = OpHelp.EnumName("species", o.Species.ToString(), Lang.En).ToLowerInvariant(), spFr = OpHelp.EnumName("species", o.Species.ToString(), Lang.Fr).ToLowerInvariant();
		string poseEn = call.Has("pose") ? ", " + OpHelp.EnumName("pose", o.Pose.ToString(), Lang.En).ToLowerInvariant() : "", poseFr = call.Has("pose") ? ", " + OpHelp.EnumName("pose", o.Pose.ToString(), Lang.Fr).ToLowerInvariant() : "";
		PlanStep step = new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B("Add " + count + " × " + spEn + poseEn + "; you click where to put it.", "Ajouter " + count + " × " + spFr + poseFr + " ; vous cliquez à l'endroit voulu."),
			Run = host =>
			{
				IFigureIntentHost h = host.Service<IFigureIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot place animals.", "Cette session ne peut pas placer d'animaux."));
				}
				int n = h.AddAnimals(o, count);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Added " + n + " animal(s).", n + " animal(aux) ajouté(s).")) : StepResult.Fail(OpHelp.B("No animal was added.", "Aucun animal n'a été ajouté."));
			}
		};
		return PlanPart.Of(step);
	}
}

public sealed class FigureAddCrowdOp : IntentOperation
{
	public override string Id => "figure.add_crowd";

	public override string Module => "Figures";

	public override Bilingual Name => new Bilingual("Add a crowd", "Ajouter une foule");

	public override string[] ExamplesEn => new[] { "add a crowd of 50 people", "place 200 people", "add a queue of 12 people" };

	public override string[] ExamplesFr => new[] { "ajoute une foule de 50 personnes", "place 200 personnes", "ajoute une file d'attente de 12 personnes" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("count", SlotType.Integer).Range(1, 5000), new SlotSpec("profile", SlotType.Choice).Of(Enum.GetNames(typeof(CrowdProfile))), new SlotSpec("arrangement", SlotType.Choice).Of(Enum.GetNames(typeof(CrowdArrangement)))
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		int crowd = OpHelp.IndexOfAny(c, Lex.NounCrowd);
		bool queuePhrase = c.HasPhrase("file d attente") || c.HasPhrase("waiting line");
		if (crowd >= 0 && (c.Fold(crowd) == "file" && !queuePhrase || c.Fold(crowd) == "queue" && false))
		{
			crowd = -1;
		}
		int people = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && (c.Fold(i) == "people" || c.Fold(i) == "persons" || c.Fold(i) == "personnes" || c.Fold(i) == "gens" || c.Fold(i) == "persons" || c.Fold(i) == "children" || c.Fold(i) == "enfants" || c.Fold(i) == "kids" || c.Fold(i) == "pedestrians" || c.Fold(i) == "pietons"))
			{
				people = i;
				break;
			}
		}
		if (crowd < 0 && people < 0)
		{
			return null;
		}
		bool add = OpHelp.HasAny(c, Lex.VerbAdd);
		if (!add && crowd < 0 || OpHelp.HasAny(c, Lex.VerbRemove))
		{
			return null;
		}
		// the count: "crowd of 50 people", "200 people", "a dozen people"
		int count = 0;
		Quantity cq = null;
		foreach (Quantity q in c.Quantities)
		{
			if ((q.Kind == UnitKind.None || q.Kind == UnitKind.Count) && !OpHelp.InsideRelative(c, q) && (people >= 0 && q.Last < people && people - q.Last <= 2 || crowd >= 0 && q.First > crowd && q.First - crowd <= 3))
			{
				cq = q;
				count = (int)Math.Round(q.Value);
				break;
			}
		}
		if (crowd < 0 && (cq == null || count <= 10))
		{
			return null;
		}
		bool individual = false;
		if (crowd < 0)
		{
			// attributes of single people mean they are not a crowd
			Clause probe = c;
			HashSet<int> keep = new HashSet<int>(c.Consumed);
			PersonSlots ps = PersonReader.Read(probe, false);
			individual = ps.Set.Keys.Any(k => k != "age" && k != "sex") && !(ps.Set.Count == 0);
			c.Consumed.Clear();
			foreach (int x in keep)
			{
				c.Consumed.Add(x);
			}
			if (individual)
			{
				return null;
			}
		}
		IntentCall call = new IntentCall { Operation = Id };
		double score = crowd >= 0 ? 0.95 : 0.8;
		int verb = OpHelp.IndexOfAny(c, Lex.VerbAdd);
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (crowd >= 0)
		{
			c.Consume(crowd, queuePhrase ? crowd + 2 : crowd);
		}
		if (people >= 0)
		{
			c.Consume(people, people);
		}
		for (int k = 0; k < c.Toks.Count; k++)
		{
			string f = c.Fold(k);
			if (f == "a" || f == "an" || f == "un" || f == "une" || f == "of" || f == "de" || f == "d")
			{
				c.Consume(k, k);
			}
		}
		if (cq != null)
		{
			c.Consume(cq.First, cq.Last);
			if (cq.Ambiguous)
			{
				return Make(score, call, OpHelp.NumberAmbiguity(cq, "count", "", "", v => OpHelp.Format(v)));
			}
			if (!cq.IsInteger)
			{
				return Make(score, call, OpHelp.Choose("count-whole", "A number of people must be a whole number.", "Un nombre de personnes doit être un nombre entier."));
			}
			if (count < 1 || count > 5000)
			{
				return Make(score, call, OpHelp.Choose("count-range", "A crowd can hold 1 to 5000 people.", "Une foule peut compter de 1 à 5000 personnes."));
			}
			call.Set("count", count);
		}
		if (c.Has("children", "enfants", "kids"))
		{
			call.Set("profile", "Children");
		}
		else if (c.Has("elderly", "seniors", "ages", "agees", "senior"))
		{
			call.Set("profile", "Ageing");
		}
		if (c.Has("queue") || queuePhrase || c.HasPhrase("waiting line"))
		{
			call.Set("arrangement", "Queue");
		}
		else if (c.Has("gathering", "rassemblement", "attroupement"))
		{
			call.Set("arrangement", "Gathering");
		}
		return Make(score, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		FigureCrowdOptions o = new FigureCrowdOptions();
		if (call.Has("count"))
		{
			o.Count = (int)call.Num("count");
		}
		if (Enum.TryParse(call.Str("profile"), out CrowdProfile p))
		{
			o.Profile = p;
		}
		if (Enum.TryParse(call.Str("arrangement"), out CrowdArrangement a))
		{
			o.Arrangement = a;
		}
		string what = call.Has("count") ? call.Str("count") + " people" : "a crowd (the number follows the density)";
		string whatFr = call.Has("count") ? call.Str("count") + " personnes" : "une foule (le nombre suit la densité)";
		PlanStep step = new PlanStep
		{
			Operation = Id,
			NeedsPick = true,
			Text = OpHelp.B("Add " + what + (call.Has("profile") ? ", " + call.Str("profile") : "") + (call.Has("arrangement") ? ", " + call.Str("arrangement") : "") + "; you pick the area.", "Ajouter " + whatFr + (call.Has("profile") ? ", " + call.Str("profile") : "") + (call.Has("arrangement") ? ", " + call.Str("arrangement") : "") + " ; vous choisissez la zone."),
			Run = host =>
			{
				IFigureIntentHost h = host.Service<IFigureIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot place crowds.", "Cette session ne peut pas placer de foules."));
				}
				int n = h.AddCrowd(o);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Placed " + n + " people.", n + " personnes placées.")) : StepResult.Fail(OpHelp.B("Nobody was placed.", "Personne n'a été placé."));
			}
		};
		return PlanPart.Of(step);
	}
}

public sealed class FigureEditOp : IntentOperation
{
	public override string Id => "figure.edit";

	public override string Module => "Figures";

	public override Bilingual Name => new Bilingual("Change the selected person", "Modifier la personne sélectionnée");

	public override string[] ExamplesEn => new[] { "make him 2 years older", "make the person 20 percent taller", "give her a red jacket" };

	public override string[] ExamplesFr => new[] { "rends-le 2 ans plus vieux", "rends la personne 20 % plus grande", "donne-lui une veste rouge" };

	public override bool CanMerge => true;

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("age", SlotType.Number).Range(0, 100).In("years").Rel(), new SlotSpec("height", SlotType.Number).Range(0.4, 2.4).In("m").Rel(), new SlotSpec("sex", SlotType.Choice).Of("Female", "Male"),
		new SlotSpec("activity", SlotType.Choice).Of(PersonReader.Activities), new SlotSpec("hat", SlotType.Choice).Of(Enum.GetNames(typeof(FigureHat))), new SlotSpec("glasses", SlotType.Bool), new SlotSpec("backpack", SlotType.Bool),
		new SlotSpec("top", SlotType.Choice).Of(Enum.GetNames(typeof(FigureTop))), new SlotSpec("topColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("bottom", SlotType.Choice).Of(Enum.GetNames(typeof(FigureBottom))),
		new SlotSpec("bottomColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("hairColour", SlotType.Choice).Of(FigureColours.Hair), new SlotSpec("shoeColour", SlotType.Choice).Of(FigureColours.Clothes), new SlotSpec("shoes", SlotType.Choice).Of(Enum.GetNames(typeof(FigureShoes))),
		new SlotSpec("facing", SlotType.Number).Range(-360, 360).In("degrees")
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		Subject s = OpHelp.FindSubject(c, env.Context);
		if (OpHelp.IsMoveRequest(c))
		{
			return null;
		}
		if (s.Kind != SceneKind.Person && !(s.Kind == SceneKind.Unknown && (s.SelectionEmpty || env.Context.SelectedKinds.Contains(SceneKind.Person))))
		{
			return null;
		}
		if (s.Named && !(s.Kind == SceneKind.Person))
		{
			return null;
		}
		// something must say that this is about a person: the word, a pronoun for a person, a person in the selection, or a change that only a person has
		bool wearsSomething = c.Toks.Any(t => t.Kind == TokKind.Word && (Lex.Garments.ContainsKey(t.Fold) && t.Fold != "t" || Lex.Hats.ContainsKey(t.Fold) || Lex.GlassesWords.Contains(t.Fold) || Lex.BackpackWords.Contains(t.Fold) || t.Fold == "hair" || t.Fold == "cheveux" || t.Fold == "sac"));
		bool personEvidence = s.Kind == SceneKind.Person || env.Context.SelectedKinds.Contains(SceneKind.Person) || c.Relatives.Any(r => r.Dim == Dim.Age) || wearsSomething;
		if (!personEvidence)
		{
			return null;
		}
		bool addVerb = OpHelp.HasAny(c, Lex.VerbAdd) && !OpHelp.HasAny(c, Lex.VerbMake);
		// "add a man" is not an edit: a person noun after an add verb introduces a new person
		if (s.Named && s.Kind == SceneKind.Person && addVerb && !OpHelp.IsDefiniteBefore(c, s.NounIndex) && !Lex.AdjSelected.Overlaps(c.Toks.Select(t => t.Fold)))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		double score = 0.0;
		// relative changes of the person
		bool personal = s.Kind == SceneKind.Person;
		List<RelativeChange> rels = c.Relatives.Where(r => r.Dim == Dim.Age || r.Dim == Dim.Height || r.Dim == Dim.Size).ToList();
		foreach (RelativeChange r in rels)
		{
			if (r.Dim == Dim.Age)
			{
				personal = true;
			}
		}
		Question needSel = OpHelp.NeedSelection(s, SceneKind.Person, "a person", "une personne");
		foreach (RelativeChange r in rels)
		{
			string key = r.Dim == Dim.Age ? "age" : "height";
			if (r.NeedsValue)
			{
				return Make(0.85, call, OpHelp.Choose("how-much-" + key, "By how much? For example 2 years older, or 20 percent taller.", "De combien ? Par exemple 2 ans de plus, ou 20 % plus grand."));
			}
			if (r.UnitMismatch || r.UnitMissing)
			{
				return Make(0.85, call, OpHelp.Choose("unit-" + key, r.UnitMissing ? "Please give a unit (years, cm, m, percent)." : "That unit does not fit " + key + ". Use years for age and metres or feet for height.", r.UnitMissing ? "Précisez une unité (ans, cm, m, pour cent)." : "Cette unité ne convient pas ici. Utilisez des ans pour l'âge et des mètres ou pieds pour la taille."));
			}
			if (r.Ambiguous)
			{
				return Make(0.85, call, Questions.Missing("ambiguous-number", "A number in your request can be read two ways; please write it without separators.", "Un nombre de votre demande peut se lire de deux façons ; écrivez-le sans séparateur."));
			}
			if (r.Mode == RelMode.Add)
			{
				call.Set(key + ".add", r.Value);
				if (key == "age" && Math.Abs(r.Value) > 100)
				{
					return Make(0.85, call, OpHelp.Choose("age-range", "Changing the age by " + OpHelp.Format(r.Value) + " years is outside 0 to 100 years.", "Changer l'âge de " + OpHelp.Format(r.Value) + " ans sort de 0 à 100 ans."));
				}
				if (key == "height" && Math.Abs(r.Value) > 1.0)
				{
					return Make(0.85, call, OpHelp.Choose("height-range", "Changing the height by " + OpHelp.Format(r.Value) + " m is more than a person can change.", "Changer la taille de " + OpHelp.Format(r.Value) + " m dépasse ce qu'une personne peut changer."));
				}
			}
			else
			{
				call.Set(key + ".scale", r.Value);
				if (r.Value < 0.25 || r.Value > 4.0)
				{
					return Make(0.85, call, OpHelp.Choose(key + "-range", "A change by a factor of " + OpHelp.Format(r.Value) + " is too large for a person.", "Un changement d'un facteur " + OpHelp.Format(r.Value) + " est trop grand pour une personne."));
				}
			}
			c.Consume(r.First, r.Last);
			score = 0.92;
		}
		// absolute age and height
		int ageWord = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && (c.Fold(i) == "age" || c.Fold(i) == "l" && c.Fold(i + 1) == "age"))
			{
				ageWord = i;
				break;
			}
		}
		List<Quantity> free = c.Quantities.Where(q => !OpHelp.InsideRelative(c, q) && !c.Consumed.Contains(q.First)).ToList();
		List<Quantity> durations = free.Where(q => q.Kind == UnitKind.Duration || (ageWord >= 0 && q.Kind == UnitKind.None && q.First > ageWord)).ToList();
		if (durations.Count > 1)
		{
			return Make(0.85, call, OpHelp.Choose("which-age", "Two ages were given. Which one do you want?", "Deux âges sont donnés. Lequel voulez-vous ?"));
		}
		if (durations.Count == 1 && !call.Has("age.add") && !call.Has("age.scale"))
		{
			Quantity q = durations[0];
			if (q.Ambiguous)
			{
				return Make(0.85, call, OpHelp.NumberAmbiguity(q, "age", "years", "ans", v => OpHelp.Format(v)));
			}
			if (q.Kind == UnitKind.None && q.Value > 100 || q.Si > 100 || q.Si < 0)
			{
				return Make(0.85, call, OpHelp.Choose("age-range", "An age of " + OpHelp.Format(q.Si) + " is outside 0 to 100 years.", "Un âge de " + OpHelp.Format(q.Si) + " sort de 0 à 100 ans."));
			}
			call.Set("age", q.Si);
			c.Consume(q.First, q.Last);
			if (ageWord >= 0)
			{
				c.Consume(ageWord, ageWord);
			}
			score = Math.Max(score, 0.9);
		}
		List<Quantity> lengths = free.Where(q => q.Kind == UnitKind.Length && !c.Consumed.Contains(q.First)).ToList();
		if (lengths.Count == 1 && !call.Has("height.add") && !call.Has("height.scale"))
		{
			Quantity q = lengths[0];
			if (q.Ambiguous)
			{
				return Make(0.85, call, OpHelp.NumberAmbiguity(q, "height", "m", "m", v => OpHelp.Metres(v, false)));
			}
			if (q.Si < 0.4 || q.Si > 2.4)
			{
				return Make(0.85, call, OpHelp.Choose("height-range", "A height of " + OpHelp.Format(q.Si) + " m is outside what a person can be (0.4 to 2.4 m).", "Une taille de " + OpHelp.Format(q.Si) + " m sort de ce que peut être une personne (0,4 à 2,4 m)."));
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
			for (int i = Math.Max(0, q.First - 2); i < q.First; i++)
			{
				if (c.Fold(i) == "grand" || c.Fold(i) == "grande" || c.Fold(i) == "de" || c.Fold(i) == "d")
				{
					c.Consume(i, i);
				}
			}
			score = Math.Max(score, 0.9);
		}
		// facing
		List<Quantity> angles = c.Quantities.Where(q => q.Kind == UnitKind.Angle && !c.Consumed.Contains(q.First)).ToList();
		if (angles.Count == 1 && (c.Has("face", "facing", "regarde", "regardent", "orientee", "oriente", "orienter")))
		{
			call.Set("facing", angles[0].Si);
			c.Consume(angles[0].First, angles[0].Last);
			c.ConsumeWords("face", "facing", "regarde", "regardent", "orientee", "oriente", "orienter", "turn", "tourne", "pour", "qu", "elle", "il", "to");
			score = Math.Max(score, 0.9);
		}
		// activity, clothes and the rest
		PersonSlots ps = PersonReader.Read(c, true);
		if (ps.Question != null)
		{
			return Make(0.85, call, ps.Question);
		}
		foreach (KeyValuePair<string, string> kv in ps.Set)
		{
			if (kv.Key == "age" && call.Has("age"))
			{
				continue;
			}
			if (kv.Key == "age" || kv.Key == "height")
			{
				continue;
			}
			call.Slots[kv.Key] = kv.Value;
			score = Math.Max(score, personal || s.Kind == SceneKind.Person ? 0.9 : 0.7);
		}
		if (call.Slots.Count == 0)
		{
			return null;
		}
		if (!personal && !s.Named && !ps.Any && call.Slots.Keys.All(k => k.StartsWith("height", StringComparison.Ordinal)))
		{
			// "20 percent taller" with nothing to say that it is a person: the person is assumed only when a person is selected
			if (!env.Context.SelectedKinds.Contains(SceneKind.Person) && env.Context.SelectedKinds.Count > 0)
			{
				return null;
			}
		}
		if (needSel != null)
		{
			return Make(Math.Min(score, 0.7), call, needSel);
		}
		// trigger words
		int verb = OpHelp.IndexOfAny(c, Lex.VerbMake);
		if (verb < 0)
		{
			verb = OpHelp.IndexOfAny(c, Lex.VerbRemove);
		}
		if (verb < 0)
		{
			verb = OpHelp.IndexOfAny(c, Lex.VerbAdd);
		}
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		if (c.HasPhrase("take off") || c.HasPhrase("takes off") || c.HasPhrase("take it off"))
		{
			c.ConsumeWords("take", "takes", "off");
		}
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && (Lex.NounPerson.Contains(c.Fold(i)) || Lex.Pronouns.Contains(c.Fold(i)) || c.Fold(i) == "his" || c.Fold(i) == "her" || c.Fold(i) == "lui" || c.Fold(i) == "should"))
			{
				c.Consume(i, i);
			}
		}
		foreach (string w in new[] { "selected", "selectionnee", "selectionne" })
		{
			c.ConsumeWords(w);
		}
		// "change the jacket": a garment is named but not what it should become
		if (c.Has("change", "changer", "change", "switch", "swap", "echange") && !call.Slots.Keys.Any(k => k.EndsWith("Colour", StringComparison.Ordinal) || k == "hat" || k == "age" || k == "height") && call.Slots.Keys.Any(k => k == "top" || k == "bottom" || k == "shoes"))
		{
			return Make(0.85, call, OpHelp.Choose("change-to-what", "Change it to what? Give a colour or a kind of clothing, for example a red jacket.", "Le changer en quoi ? Donnez une couleur ou un type de vêtement, par exemple une veste rouge."));
		}
		// mark the quantity words that remain from attributes
		call.Assumptions.AddRange(ps.Assumptions);
		return Make(score, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		List<FigureEdit> edits = Edits(call);
		List<SceneItem> people = ctx.Selection.Where(s => s.Kind == SceneKind.Person).ToList();
		PlanPart part = new PlanPart();
		List<string> en = new List<string>(), fr = new List<string>();
		foreach (FigureEdit e in edits)
		{
			en.Add(DescribeEdit(e, Lang.En, people));
			fr.Add(DescribeEdit(e, Lang.Fr, people));
		}
		foreach (SceneItem p in people.Where(x => x.Person != null))
		{
			try
			{
				FigurePersonOptions o = p.Person;
				foreach (FigureEdit e in edits)
				{
					o = FigureEditor.Apply(o, e);
				}
				List<Msg> msgs = new List<Msg>();
				PersonSpecs.Normalize(o, msgs);
				foreach (Msg m in msgs)
				{
					part.Warnings.Add(OpHelp.FromMsg(m));
				}
			}
			catch (TerraException ex)
			{
				return PlanPart.Fail(OpHelp.FromMsgFull(ex.Msg));
			}
		}
		string who = people.Count > 1 ? people.Count + " selected people" : "the selected person";
		string whoFr = people.Count > 1 ? people.Count + " personnes sélectionnées" : "la personne sélectionnée";
		PlanStep step = new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Change " + who + ": " + string.Join("; ", en) + ".", "Modifier " + whoFr + " : " + string.Join(" ; ", fr) + "."),
			Run = host =>
			{
				IFigureIntentHost h = host.Service<IFigureIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot change people.", "Cette session ne peut pas modifier de personnes."));
				}
				int n = h.EditSelectedPeople(edits);
				return n > 0 ? StepResult.Done(n, OpHelp.B("Changed " + n + " person(s).", n + " personne(s) modifiée(s).")) : StepResult.Fail(OpHelp.B("No person was changed: select a figure made with TerrainFigure.", "Aucune personne n'a été modifiée : sélectionnez une figure faite avec TerrainFigure."));
			}
		};
		part.Steps.Add(step);
		return part;
	}

	public static List<FigureEdit> Edits(IntentCall call)
	{
		List<FigureEdit> list = new List<FigureEdit>();
		foreach (KeyValuePair<string, string> kv in call.Slots)
		{
			string key = kv.Key;
			EditMode mode = EditMode.Set;
			string prop = key;
			if (key.EndsWith(".add", StringComparison.Ordinal))
			{
				mode = EditMode.Add;
				prop = key.Substring(0, key.Length - 4);
			}
			else if (key.EndsWith(".scale", StringComparison.Ordinal))
			{
				mode = EditMode.Scale;
				prop = key.Substring(0, key.Length - 6);
			}
			double v = call.Num(key);
			switch (prop)
			{
			case "age":
				list.Add(new FigureEdit { Property = "Age", Mode = mode, Number = v });
				break;
			case "height":
				list.Add(new FigureEdit { Property = "HeightCm", Mode = mode, Number = mode == EditMode.Scale ? v : v * 100.0 });
				break;
			case "facing":
				list.Add(new FigureEdit { Property = "FacingDeg", Mode = EditMode.Set, Number = v });
				break;
			case "glasses":
				list.Add(new FigureEdit { Property = "Glasses", Mode = EditMode.Set, Number = kv.Value == "true" ? 1 : 0 });
				break;
			case "backpack":
				list.Add(new FigureEdit { Property = "Backpack", Mode = EditMode.Set, Number = kv.Value == "true" ? 1 : 0 });
				break;
			case "activity":
				list.Add(new FigureEdit { Property = "Activity", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "sex":
				list.Add(new FigureEdit { Property = "Sex", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "hat":
				list.Add(new FigureEdit { Property = "Hat", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "top":
				list.Add(new FigureEdit { Property = "Top", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "bottom":
				list.Add(new FigureEdit { Property = "Bottom", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "shoes":
				list.Add(new FigureEdit { Property = "Shoes", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "topColour":
				list.Add(new FigureEdit { Property = "TopColour", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "bottomColour":
				list.Add(new FigureEdit { Property = "BottomColour", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "shoeColour":
				list.Add(new FigureEdit { Property = "ShoeColour", Mode = EditMode.Set, Text = kv.Value });
				break;
			case "hairColour":
				list.Add(new FigureEdit { Property = "HairColour", Mode = EditMode.Set, Text = kv.Value });
				break;
			}
		}
		return list;
	}

	private static string DescribeEdit(FigureEdit e, Lang lang, List<SceneItem> people)
	{
		bool fr = lang == Lang.Fr;
		string before = "";
		SceneItem first = people.FirstOrDefault(p => p.Person != null);
		if (first != null && (e.Property == "Age" || e.Property == "HeightCm"))
		{
			try
			{
				FigurePersonOptions after = FigureEditor.Apply(first.Person, e);
				double b = e.Property == "Age" ? first.Person.Age : (first.Person.HeightCm > 0 ? first.Person.HeightCm : 0);
				double a = e.Property == "Age" ? after.Age : after.HeightCm;
				if (e.Property == "Age")
				{
					before = " (" + OpHelp.Format(b) + " → " + OpHelp.Format(a) + (fr ? " ans)" : " years)");
				}
				else if (b > 0)
				{
					before = " (" + OpHelp.Format(b, 0) + " → " + OpHelp.Format(a, 0) + " cm)";
				}
			}
			catch (TerraException)
			{
			}
		}
		switch (e.Property)
		{
		case "Age":
			return e.Mode == EditMode.Add ? (fr ? "âge " + Signed(e.Number) + " ans" : "age " + Signed(e.Number) + " years") + before : e.Mode == EditMode.Scale ? (fr ? "âge × " + OpHelp.Format(e.Number) : "age × " + OpHelp.Format(e.Number)) + before : (fr ? "âge " + OpHelp.Format(e.Number) + " ans" : "age " + OpHelp.Format(e.Number) + " years");
		case "HeightCm":
			return e.Mode == EditMode.Add ? (fr ? "taille " + Signed(e.Number) + " cm" : "height " + Signed(e.Number) + " cm") + before : e.Mode == EditMode.Scale ? (fr ? "taille × " + OpHelp.Format(e.Number) : "height × " + OpHelp.Format(e.Number)) + before : (fr ? "taille " + OpHelp.Format(e.Number, 0) + " cm" : "height " + OpHelp.Format(e.Number, 0) + " cm");
		case "FacingDeg":
			return (fr ? "orientation " : "facing ") + OpHelp.Format(e.Number) + "°";
		case "Activity":
			return Enum.TryParse(e.Text, out FigureActivity a2) ? (fr ? "activité " : "activity ") + OpHelp.ActivityName(a2, lang) : e.Text;
		case "Glasses":
			return e.Number != 0 ? (fr ? "lunettes" : "glasses") : (fr ? "sans lunettes" : "no glasses");
		case "Backpack":
			return e.Number != 0 ? (fr ? "sac à dos" : "backpack") : (fr ? "sans sac à dos" : "no backpack");
		case "Sex":
			return fr ? "sexe : " + (e.Text == "Female" ? "femme" : "homme") : "sex: " + (e.Text == "Female" ? "female" : "male");
		case "Hat":
			return fr ? OpHelp.EnumName("hat", e.Text, lang).ToLowerInvariant() : "hat " + e.Text;
		case "Top":
			return OpHelp.EnumName("top", e.Text, lang);
		case "Bottom":
			return OpHelp.EnumName("bottom", e.Text, lang);
		case "Shoes":
			return OpHelp.EnumName("shoes", e.Text, lang);
		case "TopColour":
			return (fr ? "haut" : "top") + PersonReader.ColourPhrase(e.Text, lang);
		case "BottomColour":
			return (fr ? "bas" : "bottom") + PersonReader.ColourPhrase(e.Text, lang);
		case "ShoeColour":
			return (fr ? "chaussures" : "shoes") + PersonReader.ColourPhrase(e.Text, lang);
		case "HairColour":
			return fr ? "couleur des cheveux : " + PersonReader.ColourWord(e.Text, lang) : "hair " + e.Text;
		default:
			return e.Property + " = " + (e.Text ?? OpHelp.Format(e.Number));
		}
	}

	private static string Signed(double v) => (v >= 0 ? "+" : "") + OpHelp.Format(v);
}
