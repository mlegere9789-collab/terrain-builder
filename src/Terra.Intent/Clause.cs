using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Intent;

/// <summary>What the Selection of the host holds, as far as the language layer needs to know.</summary>
public enum SceneKind
{
	Unknown,
	Person,
	Animal,
	Crowd,
	Tree,
	Lawn,
	Building,
	Wall,
	Roof,
	Ground,
	Water,
	Glass,
	Part,
	Other
}

/// <summary>One piece of a request, with everything the operations need to read it.</summary>
public sealed class Clause
{
	public string Text = "";

	public Lang Lang;

	public List<Tok> Toks = new List<Tok>();

	public List<Quantity> Quantities = new List<Quantity>();

	public List<ClockReading> Clocks = new List<ClockReading>();

	public List<DateReading> Dates = new List<DateReading>();

	public List<RelativeChange> Relatives = new List<RelativeChange>();

	/// <summary>The words of the clause, accent-free and lower case, one space between tokens (numbers shown as #).</summary>
	public string Joined = "";

	private int[] _start = new int[0];

	public HashSet<int> Consumed = new HashSet<int>();

	/// <summary>The clause as a whole was negated: it says not to do something.</summary>
	public bool Negated;

	public string NegationCue = "";

	/// <summary>Mentions this clause rules out ("not an oak", "instead of a dog").</summary>
	public List<string> Excluded = new List<string>();

	/// <summary>The clause was cut from a longer request and had no verb of its own; it took the verb of the clause before.</summary>
	public bool InheritedVerb;

	public int Index;

	public string Fold(int i) => i >= 0 && i < Toks.Count ? Toks[i].Fold : "";

	public bool Has(params string[] words)
	{
		foreach (Tok t in Toks)
		{
			if (t.Kind == TokKind.Word && Array.IndexOf(words, t.Fold) >= 0)
			{
				return true;
			}
		}
		return false;
	}

	public int IndexOfWord(params string[] words)
	{
		for (int i = 0; i < Toks.Count; i++)
		{
			if (Toks[i].Kind == TokKind.Word && Array.IndexOf(words, Toks[i].Fold) >= 0)
			{
				return i;
			}
		}
		return -1;
	}

	/// <summary>True when the phrase (folded words separated by spaces) occurs.</summary>
	public bool HasPhrase(string phrase)
	{
		return FindPhrase(phrase) >= 0;
	}

	/// <summary>True when the words of the phrase (folded) stand at token <paramref name="at"/> one after the other.</summary>
	public bool HasPhraseAt(int at, string phrase)
	{
		string[] w = phrase.Split(' ');
		if (at + w.Length > Toks.Count)
		{
			return false;
		}
		for (int k = 0; k < w.Length; k++)
		{
			if (Toks[at + k].Kind != TokKind.Word || Toks[at + k].Fold != w[k])
			{
				return false;
			}
		}
		return true;
	}

	public int FindPhrase(string phrase)
	{
		string[] w = phrase.Split(' ');
		for (int i = 0; i + w.Length <= Toks.Count; i++)
		{
			bool ok = true;
			for (int k = 0; k < w.Length; k++)
			{
				if (Toks[i + k].Fold != w[k])
				{
					ok = false;
					break;
				}
			}
			if (ok)
			{
				return i;
			}
		}
		return -1;
	}

	public void Consume(int first, int last)
	{
		for (int i = Math.Max(0, first); i <= last && i < Toks.Count; i++)
		{
			Consumed.Add(i);
		}
	}

	public void ConsumeWords(params string[] words)
	{
		for (int i = 0; i < Toks.Count; i++)
		{
			if (Toks[i].Kind == TokKind.Word && Array.IndexOf(words, Toks[i].Fold) >= 0)
			{
				Consumed.Add(i);
			}
		}
	}

	public int TokenAtChar(int pos)
	{
		int best = 0;
		for (int i = 0; i < _start.Length; i++)
		{
			if (_start[i] <= pos)
			{
				best = i;
			}
			else
			{
				break;
			}
		}
		return best;
	}

	public bool MatchRegex(Regex re, out int first, out int last)
	{
		first = last = -1;
		Match m = re.Match(Joined);
		if (!m.Success)
		{
			return false;
		}
		first = TokenAtChar(m.Index);
		last = TokenAtChar(Math.Max(m.Index, m.Index + m.Length - 1));
		return true;
	}

	public void BuildJoined()
	{
		StringBuilder sb = new StringBuilder();
		_start = new int[Toks.Count];
		for (int i = 0; i < Toks.Count; i++)
		{
			if (i > 0)
			{
				sb.Append(' ');
			}
			_start[i] = sb.Length;
			Tok t = Toks[i];
			sb.Append(t.Kind == TokKind.Number || t.Kind == TokKind.Clock || t.Kind == TokKind.Date ? "#" : t.Fold);
		}
		Joined = sb.ToString();
	}

	/// <summary>Words that carry no meaning of their own; unexplained words that are not in this list lower the confidence.</summary>
	private static readonly HashSet<string> Filler = new HashSet<string>(StringComparer.Ordinal)
	{
		"the", "a", "an", "of", "to", "in", "on", "at", "for", "with", "and", "or", "please", "it", "its", "this", "that", "these", "those", "selected", "now", "just", "me", "my", "i", "you", "can", "could", "would", "will", "want", "like",
		"need", "some", "any", "here", "there", "then", "also", "so", "as", "is", "are", "be", "by", "from", "up", "all", "one", "ones", "thing", "stuff", "kindly", "s", "t", "ll", "d", "m", "re", "ve", "us", "we", "our", "do", "does",
		"le", "la", "les", "l", "un", "une", "des", "du", "de", "au", "aux", "en", "et", "ou", "pour", "avec", "sur", "dans", "ce", "cette", "ces", "cet", "mon", "ma", "mes", "je", "tu", "te", "moi", "veux", "voudrais", "peux", "pourrais",
		"stp", "svp", "il", "elle", "lui", "y", "qui", "que", "qu", "d", "n", "j", "m", "ici", "la", "puis", "ensuite", "aussi", "alors", "donc", "selectionne", "selectionnee", "selectionnes", "selectionnees", "vers", "par", "est", "ca", "cela", "ceci",
		"plait", "s", "merci", "afin", "a", "ai", "as", "aussi", "tout", "toute", "toutes", "tous", "leur", "leurs", "son", "sa", "ses", "chose", "importe", "quel", "quelconque", "faire", "etre", "soit", "sont", "quelque", "quelques", "moi"
	};

	public static bool IsFiller(string fold) => Filler.Contains(fold);

	/// <summary>Content words nobody explained: each one may carry a condition the operation did not see.</summary>
	public List<string> Unexplained()
	{
		List<string> list = new List<string>();
		for (int i = 0; i < Toks.Count; i++)
		{
			if (Consumed.Contains(i))
			{
				continue;
			}
			Tok t = Toks[i];
			if (t.Kind == TokKind.Symbol)
			{
				continue;
			}
			if (t.Kind == TokKind.Word && (Filler.Contains(t.Fold) || t.Joined && Filler.Contains(t.Fold)))
			{
				continue;
			}
			list.Add(t.Raw);
		}
		return list;
	}
}
