using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

/// <summary>What a clause is about: a thing it names, or a thing it points at ("it", "him", "le") that must be found in the selection.</summary>
public sealed class Subject
{
	public SceneKind Kind = SceneKind.Unknown;

	/// <summary>The clause names the thing ("the tree", "la personne").</summary>
	public bool Named;

	/// <summary>The clause points at it with a pronoun.</summary>
	public bool Pronoun;

	/// <summary>The thing names every one of its kind ("all the trees", "tous les arbres").</summary>
	public bool All;

	public int NounIndex = -1;

	public bool SelectionEmpty;

	public bool SelectionMixed;

	public List<SceneItem> Items = new List<SceneItem>();
}

internal static class OpHelp
{
	public static Bilingual B(string en, string fr) => new Bilingual(en, fr);

	/// <summary>The request moves something ("move the tree 2 m west"): the objects' own edit operations leave it to geom.move.</summary>
	public static bool IsMoveRequest(Clause c)
	{
		return IndexOfAny(c, Lex.VerbMoveObject) >= 0;
	}

	/// <summary>The words the user wrote, put back together for a quotation: the apostrophe of l' / d' and the hyphen of "rends-le" are kept.</summary>
	public static string Spoken(IEnumerable<Tok> toks)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		Tok prev = null;
		foreach (Tok t in toks)
		{
			if (prev != null && !prev.Elided && !t.Joined)
			{
				sb.Append(' ');
			}
			if (t.Joined)
			{
				sb.Append('-');
			}
			sb.Append(t.Raw);
			if (t.Elided)
			{
				sb.Append('\'');
			}
			prev = t;
		}
		return sb.ToString();
	}

	private static readonly string[] PlaceStarts = { "near", "nearby", "beside", "next to", "close to", "in front of", "behind", "opposite", "around", "at the foot of", "pres de", "pres du", "pres d", "a cote de", "a cote du", "a cote d", "devant", "derriere", "en face de", "en face du", "autour de", "autour du", "au pied de", "au pied du", "along", "alongside", "le long de", "le long du", "le long des", "le long d", "on the", "on a", "sur le", "sur la", "sur les", "sur l" };

	private static readonly HashSet<string> PlaceStops = new HashSet<string>(StringComparer.Ordinal) { "with", "wearing", "who", "that", "which", "and", "or", "but", "avec", "qui", "et", "ou", "mais", "en", "sans", "without", "in", "on", "sitting", "walking", "standing", "assis", "assise", "debout" };

	/// <summary>
	/// "near the fountain", "next to the bench", "près de la gare": where the thing should go is picked with a click, so the words only say where to click.
	/// They are used up (not left unexplained) and the plan says so. Returns true when a place hint was found.
	/// </summary>
	public static bool ConsumePlaceHint(Clause c, IntentCall call)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind != TokKind.Word || c.Consumed.Contains(i))
			{
				continue;
			}
			int len = 0;
			foreach (string start in PlaceStarts)
			{
				if (c.HasPhraseAt(i, start))
				{
					len = start.Split(' ').Length;
					break;
				}
			}
			if (len == 0)
			{
				continue;
			}
			int k = i + len;
			int last = -1;
			while (k < c.Toks.Count && k < i + len + 5 && c.Toks[k].Kind == TokKind.Word && !c.Consumed.Contains(k) && !PlaceStops.Contains(c.Fold(k)) && !Lex.Garments.ContainsKey(c.Fold(k)) && !Lex.ClothesColours.ContainsKey(c.Fold(k)))
			{
				last = k;
				k++;
			}
			// the phrase needs a noun after the article: "near the" alone is nothing
			if (last < 0 || Clause.IsFiller(c.Fold(last)) || c.Fold(last) == "the" || c.Fold(last) == "le" || c.Fold(last) == "la" || c.Fold(last) == "les" || c.Fold(last) == "l")
			{
				continue;
			}
			string said = Spoken(c.Toks.Skip(i).Take(last - i + 1));
			c.Consume(i, last);
			call.Assumptions.Add(B("\"" + said + "\" only says where to click: you pick the place, nothing is looked up in the model", "« " + said + " » dit seulement où cliquer : vous choisissez l'endroit, rien n'est cherché dans le modèle"));
			return true;
		}
		return false;
	}

	public static bool HasAny(Clause c, HashSet<string> set)
	{
		return IndexOfAny(c, set) >= 0;
	}

	public static int IndexOfAny(Clause c, HashSet<string> set)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && set.Contains(c.Toks[i].Fold))
			{
				return i;
			}
		}
		return -1;
	}

	/// <summary>True when the quantity lies inside a relative expression ("2 years older").</summary>
	public static bool InsideRelative(Clause c, Quantity q)
	{
		return c.Relatives.Any(r => q.First >= r.First && q.Last <= r.Last);
	}

	public static List<Quantity> Free(Clause c, UnitKind kind)
	{
		return c.Quantities.Where(q => q.Kind == kind && !InsideRelative(c, q)).ToList();
	}

	/// <summary>The count written just before a noun: "3 men", "two horses", "20 olive trees". Returns false when none.</summary>
	public static bool CountBefore(Clause c, int nounIndex, out int count, out Quantity q)
	{
		count = 1;
		q = null;
		foreach (Quantity cand in c.Quantities)
		{
			if ((cand.Kind == UnitKind.None || cand.Kind == UnitKind.Count) && cand.Last < nounIndex && nounIndex - cand.Last <= 3 && !InsideRelative(c, cand))
			{
				// words between the number and the noun must be adjectives, not another construction ("of", "years")
				bool clean = true;
				for (int i = cand.Last + 1; i < nounIndex; i++)
				{
					string f = c.Toks[i].Fold;
					if (c.Toks[i].Kind != TokKind.Word || (f == "of" || f == "de" || f == "d") && !cand.Spelled || f == "to" || f == "at" || f == "a" || f == "et" || f == "and" || f == "by" || NumberWords.IsNumberWord(f))
					{
						clean = false;
					}
				}
				if (clean)
				{
					q = cand;
					count = (int)Math.Round(cand.Value);
					return true;
				}
			}
		}
		return false;
	}

	/// <summary>What a word before a noun says about how many (QC-8 M4): nothing, "a couple of" / "a pair of" (two), none at all (zero), a vague amount ("some", "a flock of", "plusieurs") or a number too big to name ("a million").</summary>
	public enum CountWordKind
	{
		None,
		Pair,
		Zero,
		Vague,
		Huge
	}

	private static readonly HashSet<string> PairWords = new HashSet<string>(StringComparer.Ordinal) { "pair", "couple", "paire", "duo" };

	private static readonly HashSet<string> VagueWords = new HashSet<string>(StringComparer.Ordinal)
	{
		"some", "several", "many", "few", "lots", "lot", "bunch", "handful", "flock", "herd", "pack", "group", "gang", "swarm", "troop", "tons", "plenty", "numerous",
		"quelques", "plusieurs", "beaucoup", "troupeau", "groupe", "meute", "bande", "horde", "troupe", "tas", "foule", "essaim", "nombreux", "nombreuses", "paquet"
	};

	private static readonly HashSet<string> HugeWords = new HashSet<string>(StringComparer.Ordinal) { "million", "millions", "billion", "billions", "milliard", "milliards", "trillion" };

	/// <summary>
	/// Looks at the up to four words before a noun for a quantity word that is not a number: "a couple of", "a pair of", "no", "some", "several", "a flock of", "a million". Returns the kind and the first and last token
	/// of the phrase (to consume), or <see cref="CountWordKind.None"/> when there is none (a numeral is read by <see cref="CountBefore"/>, which is looked at first).
	/// </summary>
	public static CountWordKind CountWord(Clause c, int nounIndex, out int first, out int last)
	{
		first = last = -1;
		for (int k = nounIndex - 1; k >= 0 && k >= nounIndex - 4; k--)
		{
			if (c.Toks[k].Kind != TokKind.Word)
			{
				return CountWordKind.None;
			}
			string f = c.Toks[k].Fold;
			CountWordKind kind = PairWords.Contains(f) ? CountWordKind.Pair : HugeWords.Contains(f) ? CountWordKind.Huge : VagueWords.Contains(f) ? CountWordKind.Vague : f == "no" || f == "aucun" || f == "aucune" || f == "zero" ? CountWordKind.Zero : CountWordKind.None;
			if (kind == CountWordKind.None)
			{
				if (f == "add" || f == "put" || f == "place" || f == "plant" || f == "ajoute" || f == "mets" || f == "ajouter" || f == "show" || f == "montre")
				{
					return CountWordKind.None;
				}
				continue;
			}
			first = k;
			last = k;
			if (k + 1 < nounIndex && (c.Fold(k + 1) == "of" || c.Fold(k + 1) == "de" || c.Fold(k + 1) == "d"))
			{
				last = k + 1;
			}
			string before = k > 0 ? c.Fold(k - 1) : "";
			if (before == "a" || before == "an" || before == "un" || before == "une" || before == "the")
			{
				first = k - 1;
			}
			return kind;
		}
		return CountWordKind.None;
	}

	/// <summary>A message of a module in both languages: the English text and the French text from the message catalog (QC-8 m3: a French plan showed the English warning text).</summary>
	public static Bilingual FromMsg(Msg m)
	{
		return new Bilingual(MessageLocalization.Localize(m, false).Text, MessageLocalization.Localize(m, true).Text);
	}

	/// <summary>A message with its code, evidence and fix, as <see cref="Msg.ToString"/> writes it, in both languages.</summary>
	public static Bilingual FromMsgFull(Msg m)
	{
		return new Bilingual(Describe(MessageLocalization.Localize(m, false), false), Describe(MessageLocalization.Localize(m, true), true));
	}

	private static string Describe(Msg msg, bool french)
	{
		string sev = french ? (msg.Severity == Severity.Info ? "INFO" : msg.Severity == Severity.Warn ? "AVERTISSEMENT" : "BLOCAGE") : msg.Severity.ToString().ToUpperInvariant();
		return "[" + msg.Code + " " + sev + "] " + msg.Text + (msg.Evidence.Length > 0 ? " (" + msg.Evidence + ")" : "") + (msg.Fix.Length == 0 ? "" : (french ? " Correction : " : " Fix: ") + msg.Fix);
	}

	/// <summary>"How many dogs?" with a free answer: the next message that is a number fills the count (QC-8 M4).</summary>
	public static Question AskCount(string nounEn, string nounFr, int max, string why = "")
	{
		Question q = Choose("how-many", (why.Length > 0 ? why + " " : "") + "How many " + nounEn + "? Give a whole number from 1 to " + max.ToString(CultureInfo.InvariantCulture) + ", for example 3.", (why.Length > 0 ? why + " " : "") + "Combien de " + nounFr + " ? Donnez un nombre entier de 1 à " + max.ToString(CultureInfo.InvariantCulture) + ", par exemple 3.");
		q.FreeSlot = "count";
		return q;
	}

	/// <summary>Words that start a place or a manner of placing, not a name: along, near, beside, le long, autour, dans ...</summary>
	public static bool IsPlaceWord(string fold)
	{
		switch (fold)
		{
		case "along":
		case "long":
		case "near":
		case "pres":
		case "beside":
		case "next":
		case "around":
		case "autour":
		case "behind":
		case "derriere":
		case "between":
		case "entre":
		case "across":
		case "inside":
		case "outside":
		case "dehors":
		case "dans":
		case "sur":
		case "sous":
		case "under":
		case "above":
		case "on":
		case "at":
		case "in":
		case "by":
		case "devant":
		case "front":
		case "beyond":
		case "alongside":
			return true;
		default:
			return false;
		}
	}

	public static bool IsDefiniteBefore(Clause c, int idx)
	{
		for (int k = idx - 1; k >= 0 && k >= idx - 3; k--)
		{
			string f = c.Toks[k].Fold;
			if (f == "the" || f == "le" || f == "la" || f == "les" || f == "l" || f == "this" || f == "ce" || f == "cette" || f == "cet" || f == "that" || f == "ces" || f == "these" || Lex.AdjSelected.Contains(f))
			{
				return true;
			}
			if (f == "a" || f == "an" || f == "un" || f == "une" || f == "another" || f == "des" || c.Toks[k].Kind == TokKind.Number)
			{
				return false;
			}
		}
		return false;
	}

	private static readonly Dictionary<SceneKind, HashSet<string>> NounSets = new Dictionary<SceneKind, HashSet<string>>();

	/// <summary>Finds what the clause is about. A noun names it; a pronoun or nothing points at the selection.</summary>
	public static Subject FindSubject(Clause c, IntentContext ctx)
	{
		Subject s = new Subject();
		int bestIdx = int.MaxValue;
		void Try(HashSet<string> set, SceneKind kind)
		{
			for (int i = 0; i < c.Toks.Count; i++)
			{
				if (c.Toks[i].Kind == TokKind.Word && set.Contains(c.Toks[i].Fold) && i < bestIdx)
				{
					bestIdx = i;
					s.Kind = kind;
					s.NounIndex = i;
					s.Named = true;
				}
			}
		}
		Try(Lex.NounTree, SceneKind.Tree);
		Try(Lex.NounLawn, SceneKind.Lawn);
		Try(Lex.NounBuilding, SceneKind.Building);
		Try(Lex.NounPerson, SceneKind.Person);
		Try(Lex.NounFence, SceneKind.Part);
		Try(Lex.NounPart, SceneKind.Part);
		Try(Lex.NounRoof, SceneKind.Roof);
		Try(Lex.NounWall, SceneKind.Wall);
		s.All = c.Has("all", "every", "tous", "toutes", "tout", "toute");
		if (!s.Named)
		{
			int pron = -1;
			for (int i = 0; i < c.Toks.Count; i++)
			{
				string f = c.Toks[i].Fold;
				if (c.Toks[i].Kind == TokKind.Word && (Lex.Pronouns.Contains(f) || f == "his" || f == "her" || f == "lui"))
				{
					pron = i;
					break;
				}
			}
			s.Pronoun = pron >= 0 || true;
			string pf = pron >= 0 ? c.Toks[pron].Fold : "";
			if (pf == "him" || pf == "her" || pf == "he" || pf == "she" || pf == "lui" || pf == "elle" || pf == "il")
			{
				s.Kind = SceneKind.Person;
				s.Pronoun = true;
				s.NounIndex = pron;
			}
		}
		List<SceneItem> sel = ctx.Selection.ToList();
		s.SelectionEmpty = sel.Count == 0;
		if (s.Kind == SceneKind.Unknown)
		{
			List<SceneKind> kinds = sel.Select(x => x.Kind).Distinct().ToList();
			if (kinds.Count == 1)
			{
				s.Kind = kinds[0];
			}
			else if (kinds.Count > 1)
			{
				s.SelectionMixed = true;
			}
		}
		s.Items = sel.Where(x => KindMatches(s.Kind, x.Kind)).ToList();
		return s;
	}

	public static bool KindMatches(SceneKind wanted, SceneKind have)
	{
		if (wanted == have)
		{
			return true;
		}
		if (wanted == SceneKind.Building && (have == SceneKind.Roof || have == SceneKind.Wall))
		{
			return true;
		}
		if (wanted == SceneKind.Roof && have == SceneKind.Building)
		{
			return true;
		}
		return false;
	}

	/// <summary>Null when the selection holds what the operation needs; else the question to ask.</summary>
	public static Question NeedSelection(Subject s, SceneKind kind, string what, string whatFr, bool allowAll = false)
	{
		if (allowAll && s.All)
		{
			return null;
		}
		if (s.Items.Count > 0 && s.Items.Any(i => KindMatches(kind, i.Kind)))
		{
			return null;
		}
		if (s.SelectionEmpty)
		{
			return Questions.SelectFirst(what, whatFr);
		}
		return new Question { Id = "wrong-selection", Code = "E1114", Text = B("The selected object is not " + what.Replace("a ", "a ").Replace("an ", "a ") + ". Select " + what + " first.", "L'objet sélectionné n'est pas celui-là. Sélectionnez d'abord " + whatFr + ".") };
	}

	public static Question Choose(string id, string en, string fr, params (string id, string en, string fr, string slot, string value)[] options)
	{
		Question q = new Question { Id = id, Code = "W1110", Text = B(en, fr) };
		foreach ((string oid, string oen, string ofr, string slot, string value) in options)
		{
			ChoiceOption o = new ChoiceOption { Id = oid, Label = B(oen, ofr) };
			if (slot.Length > 0)
			{
				o.Set[slot] = value;
			}
			q.Options.Add(o);
		}
		return q;
	}

	/// <summary>A number for a sentence: the decimal point is a mark that <see cref="Bilingual"/> turns into a point (English) or a comma (French). Only for text that is wrapped in a Bilingual.</summary>
	public static string Format(double v, int decimals = 2)
	{
		return Math.Round(v, decimals).ToString("0.##", CultureInfo.InvariantCulture).Replace('.', Bilingual.DecimalMark);
	}

	/// <summary>A quantity as the person wrote it, for a question: the digits as typed (decimal comma in French) and the unit in the language of the sentence ("-3 years" / "-3 ans").</summary>
	public static string QuantityText(Quantity q, bool fr)
	{
		string digits = q.Text.Length > 0 ? q.Text : TextTools.Num(q.Value);
		if (fr)
		{
			digits = digits.Replace('.', ',');
		}
		string unit = fr ? UnitTable.LocalName(q.UnitText) : q.UnitText;
		return digits + (unit.Length > 0 ? " " + unit : "");
	}

	public static string Metres(double v, bool fr)
	{
		return Format(v, v < 10 ? 2 : 1) + " m";
	}

	public static string ActivityName(FigureActivity a, Lang lang)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table(lang == Lang.Fr ? "fr" : "en");
		string key = "fig.activity." + a;
		return t.TryGetValue(key, out string v) && v.Length > 0 ? v : a.ToString();
	}

	public static string EnumName(string group, string value, Lang lang)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table(lang == Lang.Fr ? "fr" : "en");
		string key = "fig." + group + "." + value;
		return t.TryGetValue(key, out string v) && v.Length > 0 ? v : value;
	}

	public static Bilingual ByLang(Func<Lang, string> f) => new Bilingual(f(Lang.En), f(Lang.Fr));

	public static string Join(IEnumerable<string> parts) => string.Join(", ", parts.Where(p => p.Length > 0));

	/// <summary>Marks a notation that can be read two ways as a question with both readings as options.</summary>
	public static Question NumberAmbiguity(Quantity q, string slot, string unitEn, string unitFr, Func<double, string> format)
	{
		Question qs = new Question { Id = "ambiguous-number", Code = "W1113", Text = B("\"" + q.Text + "\" can be read two ways. Which one do you mean?", "« " + q.Text + " » peut se lire de deux façons. Laquelle voulez-vous ?") };
		qs.Options.Add(new ChoiceOption { Id = "first", Label = B(format(q.Si), format(q.Si)) });
		if (!double.IsNaN(q.AlternativeSi))
		{
			qs.Options.Add(new ChoiceOption { Id = "second", Label = B(format(q.AlternativeSi), format(q.AlternativeSi)) });
		}
		qs.FreeSlot = slot;
		return qs;
	}
}
