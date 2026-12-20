using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Intent;

/// <summary>How sure the layer is. The model never reports "confident" for a request with words it could not explain, a notation that can be read two ways, or two operations that fit equally well.</summary>
public static class ConfidenceModel
{
	public const double ConfidentAt = 0.85;

	public const double ProbableAt = 0.55;

	/// <summary>Multiplier for the content words that no part of the operation explained.</summary>
	public static double Coverage(int unexplained)
	{
		switch (unexplained)
		{
		case 0:
			return 1.0;
		case 1:
			return 0.75;
		case 2:
			return 0.6;
		default:
			return 0.45;
		}
	}

	public static double Margin(double best, double second)
	{
		double gap = best - second;
		if (second < 0.4 || gap >= 0.3)
		{
			return 1.0;
		}
		if (gap >= 0.15)
		{
			return 0.85;
		}
		return 0.6;
	}

	public static double Flag(string flag)
	{
		switch (flag)
		{
		case "negation-unclaimed":
			return 0.5;
		case "inherited-verb":
			return 0.95;
		case "far-range":
			return 0.7;
		case "guessed":
			return 0.8;
		case "llm":
			return 0.8;
		default:
			return 1.0;
		}
	}

	public static double Compose(double trigger, int unexplained, double margin, IEnumerable<string> flags)
	{
		double v = trigger * Coverage(unexplained) * margin;
		foreach (string f in flags)
		{
			v *= Flag(f);
		}
		return Math.Max(0, Math.Min(1, v));
	}
}

/// <summary>Reads a request in English or French and says what it means: operations with values, a question, nothing, or "not available yet".</summary>
public static class IntentParser
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static readonly Regex AmPm = new Regex(@"(?<=\d)\s*([ap])\.\s?m\.?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

	public static ParseResult Parse(string text, IntentContext ctx, OperationRegistry registry)
	{
		ctx = ctx ?? new IntentContext();
		registry = registry ?? OperationRegistry.CreateDefault();
		ParseResult res = new ParseResult { Input = text ?? "" };
		string cleaned = AmPm.Replace(text ?? "", m => " " + m.Groups[1].Value.ToLowerInvariant() + "m");
		Lang lang = TextTools.Detect(cleaned, ctx.Lang);
		res.Language = lang;
		ParseEnv env = new ParseEnv { Context = ctx, Lang = lang, Registry = registry };
		List<Tok> toks = Tokenizer.Tokenize(cleaned, lang);
		if (toks.Count == 0 || toks.All(t => t.Kind == TokKind.Symbol))
		{
			res.Decision = Decision.Nothing;
			res.Code = "W1110";
			res.Trace.Add("empty request");
			return res;
		}
		List<Fragment> frags = ClauseSplitter.Split(toks);
		List<Clause> clauses = new List<Clause>();
		List<List<string>> pendingExclusions = new List<List<string>>();
		List<string> carry = new List<string>();
		foreach (Fragment f in frags)
		{
			if (f.Kind == FragmentKind.Exclusion)
			{
				List<string> words = f.Toks.Where(t => t.Kind == TokKind.Word && !Clause.IsFiller(t.Fold) && !ClauseSplitter.IsNegationCue(t)).Select(t => t.Fold).ToList();
				res.Trace.Add("exclusion: " + OpHelp.Spoken(f.Toks));
				if (clauses.Count > 0)
				{
					clauses[clauses.Count - 1].Excluded.AddRange(words);
				}
				else
				{
					carry.AddRange(words);
				}
				if (clauses.Count == 0 && frags.All(x => x.Kind == FragmentKind.Exclusion))
				{
					res.Notes.Add(new Bilingual("You said what you do not want (" + OpHelp.Spoken(f.Toks) + "); nothing was done.", "Vous avez dit ce que vous ne voulez pas (" + OpHelp.Spoken(f.Toks) + ") ; rien n'a été fait."));
				}
				continue;
			}
			Clause c = BuildClause(f.Toks, lang, ctx, clauses.Count);
			c.InheritedVerb = f.InheritedVerb;
			c.Excluded.AddRange(carry);
			carry.Clear();
			clauses.Add(c);
		}
		if (clauses.Count == 0)
		{
			res.Decision = Decision.Nothing;
			res.Code = "W1111";
			return res;
		}
		List<IntentCall> calls = new List<IntentCall>();
		List<double> confs = new List<double>();
		List<Question> questions = new List<Question>();
		List<string> unknown = new List<string>();
		List<string> unavailable = new List<string>();
		bool anyNegated = false;
		bool anyMeta = false;
		foreach (Clause c in clauses)
		{
			if (!MetaCancelOp.IsCancel(c) && Negation.IsProhibition(c, out int cue))
			{
				c.Negated = true;
				anyNegated = true;
				string said = OpHelp.Spoken(c.Toks);
				res.Notes.Add(new Bilingual("You said not to (\"" + said + "\"), so I did nothing for it.", "Vous avez dit de ne pas le faire (« " + said + " »), je n'ai donc rien fait pour cela."));
				res.Trace.Add("negated: " + said);
				continue;
			}
			ClauseOutcome o = Understand(c, env, res);
			if (o.Meta)
			{
				anyMeta = true;
			}
			if (o.Question != null)
			{
				o.Question.CallIndex = calls.Count;
				questions.Add(o.Question);
			}
			if (o.Call != null)
			{
				calls.Add(o.Call);
				confs.Add(o.Confidence);
			}
			if (o.UnavailableId != null)
			{
				unavailable.Add(o.UnavailableId);
			}
			if (o.NotUnderstood)
			{
				unknown.Add(string.Join(" ", c.Toks.Select(t => t.Raw)));
			}
		}
		// several calls of an operation that can merge become one
		List<IntentCall> merged = new List<IntentCall>();
		List<double> mergedConf = new List<double>();
		for (int i = 0; i < calls.Count; i++)
		{
			IntentCall call = calls[i];
			IntentOperation op = registry.Find(call.Operation);
			IntentCall last = merged.Count > 0 ? merged[merged.Count - 1] : null;
			if (last != null && op != null && op.CanMerge && last.Operation == call.Operation && last.Str("scope") == call.Str("scope") && last.Str("peers") == call.Str("peers"))
			{
				string conflict = call.Slots.Where(kv => last.Slots.ContainsKey(kv.Key) && last.Slots[kv.Key] != kv.Value).Select(kv => kv.Key).FirstOrDefault();
				if (conflict != null)
				{
					questions.Add(Questions.Conflict(op, conflict));
					continue;
				}
				op.Merge(last, call);
				mergedConf[mergedConf.Count - 1] = Math.Min(mergedConf[mergedConf.Count - 1], confs[i]);
				continue;
			}
			merged.Add(call);
			mergedConf.Add(confs[i]);
		}
		res.Calls = merged;
		// decision
		if (anyMeta && (merged.Count + unavailable.Count > 1 || merged.Count == 1 && merged[0].Operation.StartsWith("meta.", StringComparison.Ordinal) && clauses.Count > 1 && clauses.Count(c => !c.Negated) > 1))
		{
			res.Decision = Decision.Ask;
			res.Code = "W1110";
			res.Question = Questions.OneThing();
			res.Calls = new List<IntentCall>();
			res.Confidence = 0.3;
			return res;
		}
		if (questions.Count > 0)
		{
			res.Decision = Decision.Ask;
			res.Question = questions[0];
			res.Code = questions[0].Code.Length > 0 ? questions[0].Code : "W1110";
			res.Confidence = Math.Min(0.5, mergedConf.Count > 0 ? mergedConf.Min() : 0.5);
			return res;
		}
		if (unknown.Count > 0 && (merged.Count > 0 || unavailable.Count > 0))
		{
			res.Decision = Decision.Ask;
			res.Question = Questions.NotUnderstoodPart(unknown[0]);
			res.Code = "W1110";
			res.Confidence = 0.4;
			return res;
		}
		if (merged.Count > 0)
		{
			res.Decision = Decision.Act;
			res.Confidence = mergedConf.Min();
			if (res.Confidence < ConfidenceModel.ProbableAt)
			{
				res.Decision = Decision.Ask;
				res.Question = Questions.Confirm(merged[0], env.Registry.Find(merged[0].Operation));
				res.Code = "W1110";
			}
			foreach (string u in unavailable)
			{
				res.Unavailable.Add(u);
			}
			return res;
		}
		if (unavailable.Count > 0)
		{
			res.Decision = Decision.Unavailable;
			res.Unavailable = unavailable.Distinct().ToList();
			res.Confidence = 0.9;
			res.Code = "E1112";
			return res;
		}
		if (anyNegated || res.Notes.Count > 0)
		{
			res.Decision = Decision.Nothing;
			res.Code = "W1111";
			return res;
		}
		res.Decision = Decision.Nothing;
		res.Code = "W1110";
		return res;
	}

	public static Clause BuildClause(List<Tok> toks, Lang lang, IntentContext ctx, int index)
	{
		Clause c = new Clause { Lang = lang, Index = index };
		for (int i = 0; i < toks.Count; i++)
		{
			toks[i].Index = i;
		}
		c.Toks = toks;
		c.Text = string.Join(" ", toks.Select(t => t.Raw));
		c.Quantities = QuantityFinder.Find(toks);
		c.Clocks = Temporal.FindClocks(toks, lang);
		c.Dates = Temporal.FindDates(toks, ctx.Today, lang);
		c.Relatives = RelativeFinder.Find(toks, c.Quantities);
		c.BuildJoined();
		return c;
	}

	/// <summary>A verb with nothing but pronouns, colours and numbers after it: the request is real but has no object.</summary>
	private static bool IsBareRequest(Clause c)
	{
		int v = -1;
		for (int i = 0; i < c.Toks.Count && i < 3; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && Lex.VerbStarters.Contains(c.Fold(i)))
			{
				v = i;
				break;
			}
		}
		if (v != 0)
		{
			return false;
		}
		for (int i = 1; i < c.Toks.Count; i++)
		{
			Tok t = c.Toks[i];
			if (t.Kind == TokKind.Word && !(Clause.IsFiller(t.Fold) || Lex.Pronouns.Contains(t.Fold) || Lex.ClothesColours.ContainsKey(t.Fold) || t.Fold == "red" || t.Fold == "rouge" || t.Fold == "something" || t.Fold == "anything" || t.Fold == "quelque" || t.Fold == "chose" || t.Fold == "quelquechose"))
			{
				return false;
			}
		}
		return true;
	}

	private sealed class ClauseOutcome
	{
		public IntentCall Call;

		public double Confidence;

		public Question Question;

		public string UnavailableId;

		public bool NotUnderstood;

		public bool Meta;
	}

	private static readonly Regex NonWord = new Regex("[^a-z0-9' ]+", RegexOptions.CultureInvariant);

	private static ClauseOutcome Understand(Clause c, ParseEnv env, ParseResult res)
	{
		ClauseOutcome o = new ClauseOutcome();
		List<OpMatch> matches = new List<OpMatch>();
		foreach (IntentOperation op in env.Registry.All)
		{
			Clause copy = c; // operations only add to Consumed of the clause they are given; run each on a fresh view
			HashSet<int> before = new HashSet<int>(c.Consumed);
			OpMatch m;
			try
			{
				m = op.Match(c, env);
			}
			finally
			{
			}
			if (m != null && m.Score > 0.0)
			{
				m.Flags.Add("consumed:" + string.Join(",", c.Consumed.Except(before).OrderBy(x => x)));
				matches.Add(m);
			}
			c.Consumed.Clear();
			foreach (int x in before)
			{
				c.Consumed.Add(x);
			}
		}
		if (matches.Count == 0 && c.Relatives.Count > 0 && env.Context.Selection.Count() == 0)
		{
			// "make it taller" with nothing selected: say what is missing instead of "not understood"
			o.Question = Questions.SelectFirst("the object to change", "l'objet à modifier");
			res.Trace.Add("a relative change without anything selected");
			return o;
		}
		if (matches.Count == 0 && IsBareRequest(c))
		{
			// "add", "make it red": a request with nothing to apply it to
			o.Question = Questions.Missing("what-to-do", "What exactly? Say what you want, for example \"add a dog\", \"make the wall red brick\" or \"set the sun to 5 pm\".", "Quoi exactement ? Dites ce que vous voulez, par exemple « ajoute un chien », « mets le mur en brique rouge » ou « mets le soleil à 17 h ».");
			res.Trace.Add("a request without an object: " + c.Text);
			return o;
		}
		if (matches.Count == 0 && c.Toks.Any(t => t.Kind == TokKind.Word && Lex.VerbRemove.Contains(t.Fold) && t.Fold != "get") && c.Has("everything", "all", "tout", "tous", "toutes", "toute"))
		{
			o.Question = Questions.Missing("delete-what", "I do not delete everything at once. Select what to delete, for example a building, and say \"delete the selected building\".", "Je ne supprime pas tout d'un coup. Sélectionnez ce qu'il faut supprimer, par exemple un bâtiment, et dites « supprime le bâtiment sélectionné ».");
			res.Trace.Add("delete everything refused");
			return o;
		}
		if (matches.Count == 0)
		{
			o.NotUnderstood = true;
			res.Trace.Add("no operation fits: " + c.Text);
			return o;
		}
		matches = matches.OrderByDescending(m => m.Score).ToList();
		OpMatch best = matches[0];
		if (best.Score < 0.4)
		{
			o.NotUnderstood = true;
			res.Trace.Add("best " + best.Op.Id + " only " + best.Score.ToString("0.00", Inv));
			return o;
		}
		OpMatch second = matches.Skip(1).FirstOrDefault(m => m.Op.Id != best.Op.Id);
		// rerun the winner to mark what it used, so that the unexplained words are known
		c.Consumed.Clear();
		OpMatch final = best.Op.Match(c, env);
		if (final == null)
		{
			o.NotUnderstood = true;
			return o;
		}
		o.Meta = final.Op.Module == "Intent";
		res.Trace.Add(best.Op.Id + " score " + final.Score.ToString("0.00", Inv) + (second != null ? ", next " + second.Op.Id + " " + second.Score.ToString("0.00", Inv) : ""));
		if (second != null && second.Score >= 0.5 && best.Score - second.Score < 0.1 && final.Question == null && !final.Unavailable)
		{
			Question q = Questions.WhichOperation(best.Op, second.Op, c.Text);
			q.Source = c.Text;
			o.Question = q;
			return o;
		}
		if (final.Unavailable)
		{
			o.UnavailableId = final.Op.Id;
			return o;
		}
		if (final.Question != null && final.Question.Id.StartsWith("count", StringComparison.Ordinal))
		{
			// "2-3 people": the middle is not a whole number: ask which end (F-15)
			Quantity rq = c.Quantities.FirstOrDefault(x => x.IsRange && x.Kind == UnitKind.None && Math.Abs(x.Value - Math.Round(x.Value)) > 1e-9);
			if (rq != null)
			{
				string loS = TextTools.Num(Math.Floor(rq.Value)), hiS = TextTools.Num(Math.Ceiling(rq.Value));
				final.Question = OpHelp.Choose("range-whole", "\"" + rq.Text + "\" is a range. How many exactly: " + loS + " or " + hiS + "?", "« " + rq.Text + " » est une fourchette. Combien exactement : " + loS + " ou " + hiS + " ?", ("low", loS, loS, "count", loS), ("high", hiS, hiS, "count", hiS));
			}
		}
		if (final.Question != null)
		{
			o.Question = final.Question;
			o.Question.Partial = final.Call;
			o.Question.Source = c.Text;
			if (o.Question.Code.Length == 0)
			{
				o.Question.Code = "W1110";
			}
			return o;
		}
		Question quantityQuestion = QuantityGuard.Check(c, final);
		if (quantityQuestion != null)
		{
			o.Question = quantityQuestion;
			o.Question.Partial = final.Call;
			o.Question.Source = c.Text;
			res.Trace.Add("a signed or ranged quantity: " + quantityQuestion.Id);
			return o;
		}
		List<int> cues = Negation.UnclaimedCues(c);
		List<string> flags = final.Flags.Where(f => !f.StartsWith("consumed:", StringComparison.Ordinal)).ToList();
		if (cues.Count > 0)
		{
			flags.Add("negation-unclaimed");
		}
		if (c.InheritedVerb)
		{
			flags.Add("inherited-verb");
		}
		int unexplained = c.Unexplained().Count;
		double margin = ConfidenceModel.Margin(final.Score, second != null ? second.Score : 0);
		double conf = ConfidenceModel.Compose(final.Score, unexplained, margin, flags);
		if (cues.Count > 0 && conf < ConfidenceModel.ConfidentAt)
		{
			res.Trace.Add("a negation word was not understood: " + c.Toks[cues[0]].Raw);
		}
		final.Call.Source = c.Text;
		final.Call.Evidence = conf;
		o.Call = final.Call;
		o.Confidence = conf;
		if (unexplained > 0)
		{
			res.Trace.Add("unexplained: " + string.Join(" ", c.Unexplained()));
			if (conf < ConfidenceModel.ProbableAt)
			{
				o.Call = null;
				o.Question = Questions.Confirm(final.Call, final.Op);
				o.Question.Code = "W1110";
			}
		}
		else if (cues.Count > 0 && conf < ConfidenceModel.ProbableAt)
		{
			o.Call = null;
			o.Question = Questions.Confirm(final.Call, final.Op);
			o.Question.Code = "W1111";
		}
		return o;
	}
}

/// <summary>The questions the layer asks, in both languages.</summary>
public static class Questions
{
	public static Question OneThing()
	{
		return new Question { Id = "one-thing", Code = "W1110", Text = new Bilingual("Please ask for undo, cancel or help on its own, one thing at a time.", "Demandez l'annulation, l'abandon ou l'aide séparément, une chose à la fois.") };
	}

	public static Question NotUnderstoodPart(string part)
	{
		return new Question { Id = "part-not-understood", Code = "W1110", Text = new Bilingual("I did not understand \"" + part + "\". Please say that part again in other words; nothing was done.", "Je n'ai pas compris « " + part + " ». Dites cette partie autrement ; rien n'a été fait.") };
	}

	/// <summary>"Did you mean ...?" names what the request looked like in words (never the internal operation id).</summary>
	public static Question Confirm(IntentCall call, IntentOperation op)
	{
		Bilingual what = op != null ? op.Name : new Bilingual("something else", "autre chose");
		return new Question
		{
			Id = "confirm",
			Code = "W1110",
			Text = new Bilingual("I am not sure I understood. Did you mean \"" + what.En + "\"? Please say it in other words.", "Je ne suis pas sûr d'avoir compris. Vouliez-vous dire « " + what.Fr + " » ? Dites-le autrement, s'il vous plaît.")
		};
	}

	public static Question Conflict(IntentOperation op, string slot)
	{
		return new Question { Id = "conflict", Code = "W1110", Text = new Bilingual("Two parts of your request give different values for " + slot + ". Which one do you want?", "Deux parties de votre demande donnent des valeurs différentes pour " + slot + ". Laquelle voulez-vous ?") };
	}

	public static Question WhichOperation(IntentOperation a, IntentOperation b, string text)
	{
		Question q = new Question { Id = "which-operation", Code = "W1110", Text = new Bilingual("Your request could mean two things. Which one?", "Votre demande peut signifier deux choses. Laquelle ?") };
		q.Options.Add(new ChoiceOption { Id = a.Id, Label = a.Name });
		q.Options.Add(new ChoiceOption { Id = b.Id, Label = b.Name });
		return q;
	}

	public static Question SelectFirst(string what, string whatFr, string id = "need-selection")
	{
		return new Question { Id = id, Code = "E1114", Text = new Bilingual("Select " + what + " first, then ask again.", "Sélectionnez d'abord " + whatFr + ", puis redemandez.") };
	}

	public static Question Missing(string id, string en, string fr)
	{
		return new Question { Id = id, Code = "W1110", Text = new Bilingual(en, fr) };
	}
}


/// <summary>
/// Signs and ranges (F-04, F-15). A minus sign is kept on the number all the way into the call; where the slot cannot be negative (a height,
/// an age, a count) or the comparative contradicts it ("-3 years older") the layer asks instead of planning. "20-30" is a range: the middle
/// is used with a stated assumption when it is a whole number where a whole number is needed, otherwise the person chooses.
/// </summary>
internal static class QuantityGuard
{
	private static bool Same(string slotValue, double v)
	{
		if (!double.TryParse(slotValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
		{
			return false;
		}
		return Math.Abs(Math.Abs(d) - Math.Abs(v)) <= 1e-6 + 1e-6 * Math.Abs(v);
	}

	public static Question Check(Clause c, OpMatch final)
	{
		foreach (Quantity q in c.Quantities)
		{
			if (q.Vague && c.Consumed.Contains(q.Last))
			{
				// "dozens of people", "des centaines d'arbres": there is no number to use
				return OpHelp.Choose("vague-count", "\"" + q.Text + "\" is not a number. How many exactly?", "« " + q.Text + " » n'est pas un nombre. Combien exactement ?");
			}
			if (q.Approximate && c.Consumed.Contains(q.Last))
			{
				final.Call.Assumptions.Add(OpHelp.B("\"" + q.Text + "\" means about " + OpHelp.Format(q.Value) + "; exactly " + OpHelp.Format(q.Value) + " are used (say a number to change it).", "« " + q.Text + " » veut dire environ " + OpHelp.Format(q.Value) + " ; exactement " + OpHelp.Format(q.Value) + " sont utilisés (donnez un nombre pour le changer)."));
			}
			if (!q.Negative && !q.IsRange)
			{
				continue;
			}
			bool matched = false;
			bool rangeNoted = false;
			string digits = q.Text.TrimStart('-');
			foreach (KeyValuePair<string, string> kv in final.Call.Slots.ToList())
			{
				string plain = Math.Abs(q.Value).ToString("0.######", CultureInfo.InvariantCulture);
				if (digits.Length > 0 && kv.Value != null && (kv.Value.IndexOf(digits, StringComparison.Ordinal) >= 0 || kv.Value.IndexOf(plain, StringComparison.Ordinal) >= 0) && !double.TryParse(kv.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double _))
				{
					matched = true;
				}
				string key = kv.Key;
				string baseKey = key;
				bool add = key.EndsWith(".add", StringComparison.Ordinal);
				bool scale = key.EndsWith(".scale", StringComparison.Ordinal);
				if (add || scale)
				{
					baseKey = key.Substring(0, key.LastIndexOf('.'));
				}
				SlotSpec spec = final.Op.Slots.FirstOrDefault(sp => sp.Key == baseKey);
				if (spec == null || spec.Type != SlotType.Number && spec.Type != SlotType.Integer || scale)
				{
					continue;
				}
				double val = q.Si;
				if (!Same(kv.Value, val) && !Same(kv.Value, q.Value))
				{
					continue;
				}
				matched = true;
				double.TryParse(kv.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double slotVal);
				string pretty = q.Text.Length > 0 ? q.Text + (q.UnitText.Length > 0 ? " " + q.UnitText : "") : TextTools.Num(q.Value);
				string prettyFr = OpHelp.QuantityText(q, true);
				if (q.Negative && add)
				{
					// "make her -3 years older": the sign and the comparative disagree
					double mag = Math.Abs(slotVal);
					return OpHelp.Choose("negative-relative", "\"" + pretty + "\" has a minus sign and a comparative that disagree. Which do you mean?", "« " + prettyFr + " » a un signe moins et un comparatif qui se contredisent. Que voulez-vous dire ?",
						("up", "Increase by " + OpHelp.Format(mag), "Augmenter de " + OpHelp.Format(mag), key, TextTools.Num(mag)), ("down", "Decrease by " + OpHelp.Format(mag), "Diminuer de " + OpHelp.Format(mag), key, TextTools.Num(-mag)));
				}
				if (q.Negative && !add && spec.Min >= 0)
				{
					double mag = Math.Abs(slotVal);
					string what = baseKey == "angle" ? "angle" : baseKey;
					return OpHelp.Choose("negative-not-allowed", "A " + what + " cannot be negative (" + pretty + "). Did you mean " + OpHelp.Format(mag) + "?", "Une valeur de " + what + " ne peut pas être négative (" + prettyFr + "). Vouliez-vous dire " + OpHelp.Format(mag) + " ?",
						("positive", OpHelp.Format(mag), OpHelp.Format(mag), key, TextTools.Num(mag)));
				}
				if (q.IsRange && !add)
				{
					bool whole = spec.Type == SlotType.Integer;
					double lo = q.RangeLow, hi = q.RangeHigh;
					double f = q.Value == 0 ? 1.0 : q.Si / q.Value;
					if (whole && Math.Abs(slotVal - Math.Round(slotVal)) > 1e-9)
					{
						string loS = TextTools.Num(Math.Floor(slotVal)), hiS = TextTools.Num(Math.Ceiling(slotVal));
						return OpHelp.Choose("range-whole", "\"" + q.Text + "\" is a range. How many exactly: " + loS + " or " + hiS + "?", "« " + q.Text + " » est une fourchette. Combien exactement : " + loS + " ou " + hiS + " ?",
							("low", loS, loS, key, loS), ("high", hiS, hiS, key, hiS));
					}
					final.Call.Assumptions.Add(OpHelp.B("The range " + q.Text + " was read as its middle, " + OpHelp.Format(slotVal) + ".", "La fourchette " + q.Text + " a été lue comme son milieu, " + OpHelp.Format(slotVal) + "."));
					rangeNoted = true;
				}
			}
			if (q.IsRange && !rangeNoted && c.Consumed.Contains(q.Last))
			{
				string mid = OpHelp.Format(q.Value) + (q.UnitText.Length > 0 ? " " + q.UnitText : "");
				string midFr = OpHelp.Format(q.Value) + (q.UnitText.Length > 0 ? " " + UnitTable.LocalName(q.UnitText) : "");
				final.Call.Assumptions.Add(OpHelp.B("The range " + q.Text + " was read as its middle, " + mid + ".", "La fourchette " + q.Text.Replace('.', ',') + " a été lue comme son milieu, " + midFr + "."));
			}
			if (q.Negative && !matched && c.Consumed.Contains(q.Last))
			{
				// the operation took the number but dropped it (a count of -3 is no count): never plan something else instead
				double mag = Math.Abs(q.Value);
				SlotSpec countSpec = final.Op.Slots.FirstOrDefault(sp => sp.Key == "count" && sp.Min >= 0);
				string pretty = q.Text;
				string prettyFr = q.Text.Replace('.', ',');
				if (countSpec != null && !final.Call.Has("count"))
				{
					return OpHelp.Choose("negative-count", "\"" + pretty + "\" cannot be a number of things. Did you mean " + OpHelp.Format(mag) + "?", "« " + prettyFr + " » ne peut pas être un nombre d'éléments. Vouliez-vous dire " + OpHelp.Format(mag) + " ?",
						("positive", OpHelp.Format(mag), OpHelp.Format(mag), "count", TextTools.Num(mag)));
				}
				return OpHelp.Choose("negative-unused", "There is a minus sign in \"" + pretty + "\" but a negative number does not fit this request. Please say it again without the minus sign, or in other words.", "Il y a un signe moins dans « " + prettyFr + " » mais un nombre négatif ne convient pas à cette demande. Dites-le à nouveau sans le signe moins, ou autrement.");
			}
		}
		return null;
	}
}
