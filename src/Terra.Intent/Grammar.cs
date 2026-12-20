using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Intent;

public enum FragmentKind
{
	Normal,
	/// <summary>"not an oak", "instead of a dog", "pas un chat": says what is NOT wanted, belongs to the clause next to it.</summary>
	Exclusion
}

public sealed class Fragment
{
	public List<Tok> Toks = new List<Tok>();

	public FragmentKind Kind;

	public bool InheritedVerb;

	/// <summary>The word that started the fragment when it was cut at a conjunction.</summary>
	public string Joiner = "";
}

/// <summary>Cuts a request into clauses at sentence ends, "then", "and" before a new verb, "but", and before a negation after a comma.</summary>
public static class ClauseSplitter
{
	private static readonly HashSet<string> Thens = new HashSet<string>(StringComparer.Ordinal) { "then", "puis", "ensuite", "afterwards", "afterward" };

	private static readonly HashSet<string> Buts = new HashSet<string>(StringComparer.Ordinal) { "but", "mais" };

	private static readonly HashSet<string> Articles = new HashSet<string>(StringComparer.Ordinal) { "a", "an", "the", "another", "un", "une", "des", "le", "la", "les", "another", "autre", "some", "du", "de", "d" };

	private static readonly HashSet<string> LeadDiscourse = new HashSet<string>(StringComparer.Ordinal) { "no", "non", "yes", "oui", "ok", "okay", "hey", "hi", "hello", "bonjour", "salut", "well", "alors", "so", "bon" };

	public static bool IsNegationCue(Tok t)
	{
		if (t.Kind != TokKind.Word)
		{
			return false;
		}
		string f = t.Fold;
		return f == "not" || f == "no" || f == "never" || f == "don't" || f == "dont" || f == "doesn't" || f == "didn't" || f == "can't" || f == "cannot" || f == "won't" || f == "without" || f == "pas" || f == "jamais" || f == "sans" || f == "ne" || f == "plutot" || f == "instead" || f == "rather";
	}

	/// <summary>Words that open a refusal or an exclusion after a comma. "without" and "sans" are not here: they belong to the noun before them.</summary>
	public static bool IsRefusalStart(Tok t)
	{
		if (t.Kind != TokKind.Word)
		{
			return false;
		}
		string f = t.Fold;
		return f == "not" || f == "pas" || f == "ne" || f == "never" || f == "jamais" || f == "don't" || f == "dont" || f == "doesn't" || f == "didn't" || f == "can't" || f == "cannot" || f == "won't";
	}

	/// <summary>"a man with a beanie but no glasses": the "but" opens a description of the same person, not a new request.</summary>
	private static bool ButNoAccessory(IList<Tok> toks, int i)
	{
		if (i + 2 >= toks.Count || toks[i + 1].Kind != TokKind.Word)
		{
			return false;
		}
		string f = toks[i + 1].Fold;
		if (!(f == "no" || f == "without" || f == "sans" || f == "pas" || f == "aucun" || f == "aucune" || f == "with" || f == "avec"))
		{
			return false;
		}
		for (int k = i + 2; k < toks.Count && k <= i + 4; k++)
		{
			if (toks[k].Kind == TokKind.Word && Negation.IsAccessoryWord(toks[k].Fold))
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsVerbStart(Tok t) => t.Kind == TokKind.Word && Lex.VerbStarters.Contains(t.Fold);

	private static bool StartsNewRequest(IList<Tok> toks, int i)
	{
		int k = i;
		while (k < toks.Count && toks[k].Kind == TokKind.Word && (toks[k].Fold == "please" || toks[k].Fold == "also" || toks[k].Fold == "aussi" || toks[k].Fold == "then" || toks[k].Fold == "puis" || toks[k].Fold == "now"))
		{
			k++;
		}
		return k < toks.Count && (IsVerbStart(toks[k]) || IsRefusalStart(toks[k]) || toks[k].Fold == "instead");
	}

	public static List<Fragment> Split(List<Tok> toks)
	{
		List<Fragment> frags = new List<Fragment>();
		Fragment cur = new Fragment();
		int n = toks.Count;
		// leading discourse word: "no, add a dog"
		int start = 0;
		while (start + 1 < n && toks[start].Kind == TokKind.Word && LeadDiscourse.Contains(toks[start].Fold) && toks[start + 1].IsSym(","))
		{
			start += 2;
		}
		// "not the roof, the wall: red brick": a comma after a leading negation fragment ends it
		bool leadingNegation = start < n && IsNegationCue(toks[start]) && toks[start].Fold != "ne" && toks[start].Fold != "without" && toks[start].Fold != "sans";
		for (int i = start; i < n; i++)
		{
			Tok t = toks[i];
			bool boundary = false;
			bool drop = false;
			string joiner = "";
			if (t.Kind == TokKind.Symbol && (t.Raw == "." || t.Raw == "!" || t.Raw == "?" || t.Raw == ";"))
			{
				bool coordinates = t.Raw == ";" && i > 0 && i + 1 < n && toks[i - 1].Kind == TokKind.Number && (toks[i + 1].Kind == TokKind.Number || (toks[i + 1].IsSym("-") && i + 2 < n && toks[i + 2].Kind == TokKind.Number));
				boundary = i + 1 < n && !coordinates;
				drop = true;
				if (coordinates)
				{
					cur.Toks.Add(t);
					continue;
				}
			}
			else if (t.IsSym(","))
			{
				if (i + 1 < n && (StartsNewRequest(toks, i + 1) || (leadingNegation && frags.Count == 0 && cur.Toks.Count > 0)))
				{
					boundary = true;
					drop = true;
				}
			}
			else if (t.Kind == TokKind.Word && Thens.Contains(t.Fold))
			{
				boundary = true;
				drop = true;
			}
			else if (t.Kind == TokKind.Word && (t.Fold == "and" || t.Fold == "et") && i + 1 < n && StartsNewRequest(toks, i + 1) && cur.Toks.Count > 0)
			{
				boundary = true;
				drop = true;
				joiner = t.Fold;
			}
			else if (t.Kind == TokKind.Word && Buts.Contains(t.Fold) && cur.Toks.Count > 0 && !ButNoAccessory(toks, i))
			{
				boundary = true;
				drop = true;
			}
			else if (t.Kind == TokKind.Word && (t.Fold == "instead" || t.Fold == "rather" && i + 1 < n && toks[i + 1].Fold == "than" || t.Fold == "plutot" && i + 1 < n && (toks[i + 1].Fold == "que" || toks[i + 1].Fold == "qu") || t.Fold == "au" && i + 2 < n && toks[i + 1].Fold == "lieu" && toks[i + 2].Fold == "de") && cur.Toks.Count > 0)
			{
				boundary = true;
				drop = false;
			}
			if (boundary)
			{
				if (cur.Toks.Count > 0)
				{
					frags.Add(cur);
				}
				cur = new Fragment { Joiner = joiner };
				if (drop)
				{
					continue;
				}
			}
			cur.Toks.Add(t);
		}
		if (cur.Toks.Count > 0)
		{
			frags.Add(cur);
		}
		// trailing "and"/"et" noise and exclusion kinds
		foreach (Fragment f in frags)
		{
			while (f.Toks.Count > 0 && f.Toks[f.Toks.Count - 1].Kind == TokKind.Symbol && (f.Toks[f.Toks.Count - 1].Raw == "," || f.Toks[f.Toks.Count - 1].Raw == "." || f.Toks[f.Toks.Count - 1].Raw == "?" || f.Toks[f.Toks.Count - 1].Raw == "!"))
			{
				f.Toks.RemoveAt(f.Toks.Count - 1);
			}
			Tok first = f.Toks.FirstOrDefault(t => t.Kind != TokKind.Word || !Clause.IsFiller(t.Fold) || t.Fold == "de");
			if (first != null && IsExclusionStart(f.Toks))
			{
				f.Kind = FragmentKind.Exclusion;
			}
		}
		frags.RemoveAll(f => f.Toks.Count == 0);
		return ExpandCoordination(frags);
	}

	/// <summary>A fragment without a verb of its own that starts with "not", "pas", "instead of" ...: it only names something that is NOT wanted.</summary>
	private static bool IsExclusionStart(List<Tok> toks)
	{
		int k = 0;
		while (k < toks.Count && toks[k].Kind == TokKind.Word && (toks[k].Fold == "but" || toks[k].Fold == "mais" || toks[k].Fold == "please"))
		{
			k++;
		}
		if (k >= toks.Count)
		{
			return false;
		}
		string f = toks[k].Fold;
		bool cue = f == "not" || f == "pas" || f == "instead" || f == "plutot" || f == "au" && k + 1 < toks.Count && toks[k + 1].Fold == "lieu" || f == "rather" && k + 1 < toks.Count && toks[k + 1].Fold == "than" || f == "no" || f == "non";
		if (!cue)
		{
			return false;
		}
		// any verb after the cue means a whole request ("don't make ...") rather than a named exclusion
		for (int i = k + 1; i < toks.Count; i++)
		{
			if (IsVerbStart(toks[i]) && !(toks[i].Fold == "line" || toks[i].Fold == "set" && false))
			{
				return false;
			}
		}
		if (f == "no" || f == "non")
		{
			// "no trees please" is a request not to; "no" before a noun with nothing else is also an exclusion of that noun
			return false;
		}
		return true;
	}

	/// <summary>"add a dog and a cat" becomes "add a dog" and "add a cat".</summary>
	private static List<Fragment> ExpandCoordination(List<Fragment> frags)
	{
		List<Fragment> result = new List<Fragment>();
		foreach (Fragment f in frags)
		{
			if (f.Kind != FragmentKind.Normal || f.Toks.Count < 4)
			{
				result.Add(f);
				continue;
			}
			int v = 0;
			while (v < f.Toks.Count && f.Toks[v].Kind == TokKind.Word && (f.Toks[v].Fold == "please" || f.Toks[v].Fold == "now"))
			{
				v++;
			}
			if (v >= f.Toks.Count || !(Lex.VerbAdd.Contains(f.Toks[v].Fold) && f.Toks[v].Fold != "mets" && f.Toks[v].Fold != "met" || Lex.VerbPlant.Contains(f.Toks[v].Fold)))
			{
				result.Add(f);
				continue;
			}
			// the verb prefix runs up to the first article or number
			int p = v + 1;
			while (p < f.Toks.Count && !(f.Toks[p].Kind == TokKind.Number || f.Toks[p].Kind == TokKind.Word && (Articles.Contains(f.Toks[p].Fold) || NumberWords.IsNumberWord(f.Toks[p].Fold))))
			{
				p++;
			}
			// the places where a new thing to add starts: "and"/"et" or a comma, then a number or an article ("3 women, 2 men and a child")
			List<int> cuts = new List<int>();
			for (int i = p + 1; i < f.Toks.Count - 1; i++)
			{
				Tok t = f.Toks[i];
				Tok nx = f.Toks[i + 1];
				bool joiner = t.Kind == TokKind.Word && (t.Fold == "and" || t.Fold == "et") && !ContinuesNumber(f.Toks, i);
				bool comma = t.IsSym(",") && i > p + 1;
				if ((joiner || comma) && (nx.Kind == TokKind.Number || nx.Kind == TokKind.Word && (Articles.Contains(nx.Fold) && nx.Fold != "de" && nx.Fold != "d" || NumberWords.IsNumberWord(nx.Fold))))
				{
					cuts.Add(i);
				}
			}
			// a cut is kept when what follows it, up to the next cut, names something that can be added ("and a white shirt" only describes the first)
			List<int> kept = new List<int>();
			for (int k = 0; k < cuts.Count; k++)
			{
				int end = k + 1 < cuts.Count ? cuts[k + 1] : f.Toks.Count;
				if (HasHead(f.Toks.Skip(cuts[k] + 1).Take(end - cuts[k] - 1).ToList()))
				{
					kept.Add(cuts[k]);
				}
			}
			if (kept.Count == 0)
			{
				result.Add(f);
				continue;
			}
			result.Add(new Fragment { Kind = FragmentKind.Normal, Toks = f.Toks.Take(kept[0]).ToList() });
			for (int k = 0; k < kept.Count; k++)
			{
				int end = k + 1 < kept.Count ? kept[k + 1] : f.Toks.Count;
				result.Add(new Fragment { Kind = FragmentKind.Normal, InheritedVerb = true, Toks = f.Toks.Take(p).Concat(f.Toks.Skip(kept[k] + 1).Take(end - kept[k] - 1)).Select(Clone).ToList() });
			}
		}
		return result;
	}

	/// <summary>"one hundred and twenty people", "trois cent vingt et un personnes": the "and" is inside the number, not between two requests (F-14).</summary>
	private static bool ContinuesNumber(List<Tok> toks, int andIndex)
	{
		int start = andIndex - 1;
		while (start >= 0 && toks[start].Kind == TokKind.Word && (NumberWords.IsNumberWord(toks[start].Fold) || (start < andIndex - 1 && (toks[start].Fold == "and" || toks[start].Fold == "et")) || toks[start].Fold == "a" && start + 1 < toks.Count && (toks[start + 1].Fold == "hundred" || toks[start + 1].Fold == "dozen" || toks[start + 1].Fold == "thousand")))
		{
			start--;
		}
		start++;
		if (start >= andIndex)
		{
			return false;
		}
		if (!NumberWords.TryRead(toks, start, true, out double _, out int length))
		{
			return false;
		}
		return start + length > andIndex + 1;
	}

	/// <summary>The second part of "add a dog and a cat" must name something that can be added; "and a white shirt" only describes the first.</summary>
	private static bool HasHead(List<Tok> toks)
	{
		Clause probe = new Clause { Toks = toks };
		foreach (Tok t in toks)
		{
			if (t.Kind == TokKind.Word && (Lex.NounPerson.Contains(t.Fold) || Lex.AnimalWords.ContainsKey(t.Fold) || Lex.NounTree.Contains(t.Fold) || Lex.NounLawn.Contains(t.Fold) || Lex.NounCrowd.Contains(t.Fold)))
			{
				return true;
			}
		}
		return Lex.FindSpecies(probe).Count > 0;
	}

	private static Tok Clone(Tok t)
	{
		return new Tok { Kind = t.Kind, Raw = t.Raw, Low = t.Low, Fold = t.Fold, Start = t.Start, End = t.End, Num = t.Num, ClockHour = t.ClockHour, ClockMinute = t.ClockMinute, DateValue = t.DateValue, DateAlternative = t.DateAlternative, DateMonthFirstAmbiguous = t.DateMonthFirstAmbiguous, Joined = t.Joined, Elided = t.Elided };
	}
}

/// <summary>Prohibitions: requests that say NOT to do something. They are never carried out as if they were positive.</summary>
public static class Negation
{
	private static readonly HashSet<string> SkipEn = new HashSet<string>(StringComparer.Ordinal) { "please", "kindly", "i", "you", "just", "now", "would", "will", "i'd", "i'll", "pls", "we", "let's", "lets", "really", "actually", "also", "and" };

	private static readonly HashSet<string> SkipFr = new HashSet<string>(StringComparer.Ordinal) { "s", "il", "te", "plait", "svp", "stp", "je", "tu", "vous", "merci", "prefere", "preferes", "voudrais", "aimerais", "veuillez", "donc", "alors", "surtout", "maintenant", "j", "et", "mais" };

	private static readonly HashSet<string> CuesEn = new HashSet<string>(StringComparer.Ordinal) { "don't", "dont", "doesn't", "didn't", "can't", "cannot", "won't", "isn't", "shouldn't", "mustn't", "never", "no", "not", "without", "avoid", "neither", "nor" };

	/// <summary>True when the clause begins with a refusal: don't, never, stop adding, no trees, ne ... pas, jamais, sans, arrête d'ajouter.</summary>
	public static bool IsProhibition(Clause c, out int cueIndex)
	{
		cueIndex = -1;
		List<Tok> t = c.Toks;
		int i = 0;
		bool fr = c.Lang == Lang.Fr;
		while (i < t.Count && t[i].Kind == TokKind.Word && (SkipEn.Contains(t[i].Fold) || SkipFr.Contains(t[i].Fold)) && !(t[i].Fold == "i" && false))
		{
			i++;
		}
		if (i >= t.Count)
		{
			return false;
		}
		string f = t[i].Fold;
		if (f == "do" || f == "does" || f == "did" || f == "would" || f == "should" || f == "must" || f == "could")
		{
			if (i + 1 < t.Count && (t[i + 1].Fold == "not" || t[i + 1].Fold == "n't"))
			{
				cueIndex = i + 1;
				return true;
			}
			if (f == "would" && i + 2 < t.Count && t[i + 1].Fold == "rather" && t[i + 2].Fold == "not")
			{
				cueIndex = i + 2;
				return true;
			}
		}
		if (f == "rather" && i + 1 < t.Count && t[i + 1].Fold == "not")
		{
			cueIndex = i + 1;
			return true;
		}
		if ((f == "neither" || f == "no" || f == "ni" || f == "sans" || f == "pas" || f == "without") && OnlyRemovesAccessories(c, i))
		{
			return false;
		}
		if (CuesEn.Contains(f))
		{
			if (f == "without" && !(i + 1 < t.Count && IsGerund(t[i + 1].Fold) || i + 1 < t.Count && (t[i + 1].Fold == "anything" || t[i + 1].Fold == "any")))
			{
				return false;
			}
			cueIndex = i;
			return true;
		}
		if (f == "stop" || f == "arrete" || f == "arreter" || f == "evite" || f == "eviter" || f == "cesse")
		{
			// "stop adding trees" and "arrête d'ajouter" refuse; "stop the irrigation" and "arrête l'arrosage" name a thing to stop
			if (i + 1 < t.Count && IsGerund(t[i + 1].Fold))
			{
				cueIndex = i;
				return true;
			}
			if ((f == "arrete" || f == "arreter" || f == "evite" || f == "eviter" || f == "cesse") && i + 2 < t.Count && (t[i + 1].Fold == "de" || t[i + 1].Fold == "d") && IsInfinitive(t[i + 2].Fold))
			{
				cueIndex = i;
				return true;
			}
		}
		if (f == "ne" || f == "n")
		{
			if (i + 1 < t.Count && t[i + 1].Fold == "importe")
			{
				return false;
			}
			for (int k = i + 1; k < Math.Min(t.Count, i + 7); k++)
			{
				string w = t[k].Fold;
				if (w == "pas" || w == "jamais" || w == "rien" || w == "plus" || w == "aucun" || w == "aucune" || w == "point")
				{
					for (int q = k + 1; q < Math.Min(t.Count, k + 4); q++)
					{
						if (t[q].Fold == "que" && w != "pas")
						{
							return false;
						}
					}
					cueIndex = i;
					return true;
				}
			}
			return false;
		}
		if (f == "pas" || f == "jamais" || f == "sans" || f == "aucun" || f == "aucune" || f == "non" && fr)
		{
			if (f == "sans" && !(i + 1 < t.Count && (IsInfinitive(t[i + 1].Fold) || t[i + 1].Fold == "rien")))
			{
				return false;
			}
			cueIndex = i;
			return true;
		}
		return false;
	}

	private static bool IsGerund(string w) => w.Length > 4 && w.EndsWith("ing", StringComparison.Ordinal);

	private static bool IsInfinitive(string w) => w.Length > 3 && (w.EndsWith("er", StringComparison.Ordinal) || w.EndsWith("ir", StringComparison.Ordinal) || w.EndsWith("re", StringComparison.Ordinal));

	internal static bool IsAccessoryWord(string f) => Lex.Hats.ContainsKey(f) || Lex.GlassesWords.Contains(f) || Lex.BackpackWords.Contains(f) || f == "sac" || f == "dos";

	/// <summary>
	/// The index of a negation cue that sits just before the word (without a hat, sans lunettes, no glasses, pas de chapeau), or -1.
	/// The cue also reaches the later members of a list: "without a hat or glasses", "neither a hat nor glasses", "sans chapeau ni lunettes".
	/// </summary>
	public static int CueBefore(Clause c, int wordIndex)
	{
		bool crossedAnd = false;
		for (int k = wordIndex - 1; k >= 0 && k >= wordIndex - 8; k--)
		{
			string f = c.Toks[k].Fold;
			bool word = c.Toks[k].Kind == TokKind.Word;
			if (word && (f == "without" || f == "sans" || f == "neither" || f == "nor" || f == "ni"))
			{
				return k;
			}
			if (word && (f == "no" || f == "pas" || f == "aucun" || f == "aucune"))
			{
				// "no hat and a red dress": the "no" does not reach what comes after an "and"
				return crossedAnd ? -1 : k;
			}
			if (word && f == "with" && k + 1 < c.Toks.Count && c.Toks[k + 1].Fold == "no")
			{
				return crossedAnd ? -1 : k + 1;
			}
			if (word && f == "avec" && k + 1 < c.Toks.Count && (c.Toks[k + 1].Fold == "aucun" || c.Toks[k + 1].Fold == "aucune" || c.Toks[k + 1].Fold == "pas"))
			{
				return crossedAnd ? -1 : k + 1;
			}
			if (word && (f == "and" || f == "et"))
			{
				string after = k + 1 < c.Toks.Count ? c.Toks[k + 1].Fold : "";
				if (after == "a" || after == "an" || after == "the" || after == "un" || after == "une" || after == "le" || after == "la" || after == "des" || after == "his" || after == "her" || after == "sa" || after == "son" || Lex.ClothesColours.ContainsKey(after))
				{
					crossedAnd = true;
				}
				continue;
			}
			if (word && (f == "or" || f == "ou" || IsAccessoryWord(f)) || c.Toks[k].IsSym(","))
			{
				continue;
			}
			if (!word || !(Clause.IsFiller(f) || f == "any" || f == "a" || f == "an" || f == "the" || f == "his" || f == "her" || f == "ses" || f == "ses" || f == "de" || f == "d" || f == "pair"))
			{
				break;
			}
		}
		return -1;
	}

	/// <summary>"neither a hat nor glasses", "no hat and no glasses", "sans chapeau ni lunettes" with nothing else: it takes the accessories off, it is not a refusal to act.</summary>
	private static bool OnlyRemovesAccessories(Clause c, int from)
	{
		int accessories = 0;
		for (int k = from; k < c.Toks.Count; k++)
		{
			Tok t = c.Toks[k];
			if (t.Kind != TokKind.Word)
			{
				if (t.IsSym(","))
				{
					continue;
				}
				return false;
			}
			string f = t.Fold;
			if (IsAccessoryWord(f))
			{
				accessories++;
			}
			else if (!(f == "neither" || f == "nor" || f == "ni" || f == "no" || f == "pas" || f == "sans" || f == "without" || f == "and" || f == "et" || f == "or" || f == "ou" || f == "a" || f == "an" || f == "the" || f == "de" || f == "d" || f == "un" || f == "une" || f == "le" || f == "la" || f == "les" || f == "any" || f == "aucun" || f == "aucune" || f == "please" || f == "plait" || f == "s" || f == "il" || f == "te"))
			{
				return false;
			}
		}
		return accessories >= 2;
	}

	/// <summary>Negation cues anywhere in the clause that nobody has used.</summary>
	public static List<int> UnclaimedCues(Clause c)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < c.Toks.Count; i++)
		{
			Tok t = c.Toks[i];
			if (t.Kind != TokKind.Word || c.Consumed.Contains(i))
			{
				continue;
			}
			string f = t.Fold;
			if (f == "not" || f == "never" || f == "don't" || f == "dont" || f == "without" || f == "sans" || f == "jamais" || f == "pas" || f == "no" || f == "aucun" || f == "aucune" || f == "neither" || f == "nor" || f == "ni" || f == "excluding" || f == "except" || f == "sauf" || f == "cannot" || f == "can't")
			{
				if (f == "pas" && i > 0 && c.Toks[i - 1].Fold == "a" && false)
				{
					continue;
				}
				list.Add(i);
			}
			else if ((f == "ne" || f == "n") && i + 1 < c.Toks.Count && c.Toks[i + 1].Fold != "importe")
			{
				list.Add(i);
			}
		}
		return list;
	}
}
