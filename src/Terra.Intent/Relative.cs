using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Intent;

public enum Dim
{
	Unknown,
	Age,
	Height,
	/// <summary>"bigger", "plus grand": the overall size or height, depending on what is meant.</summary>
	Size,
	Length,
	Width
}

public enum RelMode
{
	Add,
	Scale
}

/// <summary>A change relative to what is there now: "2 years older" is Age, Add, 2; "20 percent taller" is Height, Scale, 1.2.</summary>
public sealed class RelativeChange
{
	public Dim Dim;

	public RelMode Mode;

	/// <summary>Years, metres or percent-free amount for Add (signed); the factor for Scale.</summary>
	public double Value;

	public UnitKind Unit;

	public int First;

	public int Last;

	/// <summary>"older" without how much.</summary>
	public bool NeedsValue;

	/// <summary>"2 years taller": the unit does not fit the word.</summary>
	public bool UnitMismatch;

	/// <summary>"20 taller": a number without a unit.</summary>
	public bool UnitMissing;

	public bool Ambiguous;

	public string Word = "";

	public override string ToString() => Dim + " " + Mode + " " + Value.ToString("R", CultureInfo.InvariantCulture);
}

public static class RelativeFinder
{
	private sealed class CompInfo
	{
		public Dim Dim;

		public int Sign;
	}

	private static readonly Dictionary<string, CompInfo> En = new Dictionary<string, CompInfo>(StringComparer.Ordinal)
	{
		{ "older", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "elder", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "younger", new CompInfo { Dim = Dim.Age, Sign = -1 } },
		{ "taller", new CompInfo { Dim = Dim.Height, Sign = 1 } }, { "shorter", new CompInfo { Dim = Dim.Height, Sign = -1 } },
		{ "higher", new CompInfo { Dim = Dim.Height, Sign = 1 } }, { "lower", new CompInfo { Dim = Dim.Height, Sign = -1 } },
		{ "bigger", new CompInfo { Dim = Dim.Size, Sign = 1 } }, { "larger", new CompInfo { Dim = Dim.Size, Sign = 1 } }, { "smaller", new CompInfo { Dim = Dim.Size, Sign = -1 } },
		{ "longer", new CompInfo { Dim = Dim.Length, Sign = 1 } }, { "wider", new CompInfo { Dim = Dim.Width, Sign = 1 } }, { "narrower", new CompInfo { Dim = Dim.Width, Sign = -1 } }
	};

	/// <summary>Adjectives after "plus" or "moins" in French; the sign is the direction of "plus".</summary>
	private static readonly Dictionary<string, CompInfo> Fr = new Dictionary<string, CompInfo>(StringComparer.Ordinal)
	{
		{ "age", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "agee", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "agees", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "ages", new CompInfo { Dim = Dim.Age, Sign = 1 } },
		{ "vieux", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "vieille", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "vieil", new CompInfo { Dim = Dim.Age, Sign = 1 } }, { "vieilles", new CompInfo { Dim = Dim.Age, Sign = 1 } },
		{ "jeune", new CompInfo { Dim = Dim.Age, Sign = -1 } }, { "jeunes", new CompInfo { Dim = Dim.Age, Sign = -1 } },
		{ "grand", new CompInfo { Dim = Dim.Size, Sign = 1 } }, { "grande", new CompInfo { Dim = Dim.Size, Sign = 1 } }, { "grands", new CompInfo { Dim = Dim.Size, Sign = 1 } }, { "grandes", new CompInfo { Dim = Dim.Size, Sign = 1 } },
		{ "petit", new CompInfo { Dim = Dim.Size, Sign = -1 } }, { "petite", new CompInfo { Dim = Dim.Size, Sign = -1 } }, { "petits", new CompInfo { Dim = Dim.Size, Sign = -1 } }, { "petites", new CompInfo { Dim = Dim.Size, Sign = -1 } },
		{ "haut", new CompInfo { Dim = Dim.Height, Sign = 1 } }, { "haute", new CompInfo { Dim = Dim.Height, Sign = 1 } }, { "hauts", new CompInfo { Dim = Dim.Height, Sign = 1 } }, { "hautes", new CompInfo { Dim = Dim.Height, Sign = 1 } },
		{ "bas", new CompInfo { Dim = Dim.Height, Sign = -1 } }, { "basse", new CompInfo { Dim = Dim.Height, Sign = -1 } },
		{ "court", new CompInfo { Dim = Dim.Height, Sign = -1 } }, { "courte", new CompInfo { Dim = Dim.Height, Sign = -1 } }, { "ras", new CompInfo { Dim = Dim.Height, Sign = -1 } },
		{ "long", new CompInfo { Dim = Dim.Length, Sign = 1 } }, { "longue", new CompInfo { Dim = Dim.Length, Sign = 1 } },
		{ "large", new CompInfo { Dim = Dim.Width, Sign = 1 } }, { "etroit", new CompInfo { Dim = Dim.Width, Sign = -1 } }, { "etroite", new CompInfo { Dim = Dim.Width, Sign = -1 } }
	};

	/// <summary>Adjectives after "as": "twice as old".</summary>
	private static readonly Dictionary<string, Dim> Positive = new Dictionary<string, Dim>(StringComparer.Ordinal)
	{
		{ "old", Dim.Age }, { "tall", Dim.Height }, { "high", Dim.Height }, { "big", Dim.Size }, { "large", Dim.Size }, { "long", Dim.Length }, { "wide", Dim.Width }
	};

	private static readonly Dictionary<string, Dim> Nouns = new Dictionary<string, Dim>(StringComparer.Ordinal)
	{
		{ "height", Dim.Height }, { "hauteur", Dim.Height }, { "taille", Dim.Size }, { "size", Dim.Size }, { "age", Dim.Age }, { "length", Dim.Length }, { "longueur", Dim.Length }, { "width", Dim.Width }, { "largeur", Dim.Width }
	};

	private static readonly Dictionary<string, double> Multipliers = new Dictionary<string, double>(StringComparer.Ordinal)
	{
		{ "twice", 2 }, { "double", 2 }, { "triple", 3 }, { "thrice", 3 }, { "half", 0.5 }, { "doubl", 2 }, { "moitie", 0.5 }, { "demi", 0.5 }
	};

	private sealed class VerbInfo
	{
		public Dim Dim;

		public int Sign;
	}

	private static readonly Dictionary<string, VerbInfo> Verbs = new Dictionary<string, VerbInfo>(StringComparer.Ordinal)
	{
		{ "increase", new VerbInfo { Dim = Dim.Size, Sign = 1 } }, { "enlarge", new VerbInfo { Dim = Dim.Size, Sign = 1 } }, { "expand", new VerbInfo { Dim = Dim.Size, Sign = 1 } },
		{ "reduce", new VerbInfo { Dim = Dim.Size, Sign = -1 } }, { "decrease", new VerbInfo { Dim = Dim.Size, Sign = -1 } }, { "shrink", new VerbInfo { Dim = Dim.Size, Sign = -1 } },
		{ "lower", new VerbInfo { Dim = Dim.Height, Sign = -1 } }, { "raise", new VerbInfo { Dim = Dim.Height, Sign = 1 } },
		{ "agrandis", new VerbInfo { Dim = Dim.Size, Sign = 1 } }, { "agrandir", new VerbInfo { Dim = Dim.Size, Sign = 1 } }, { "augmente", new VerbInfo { Dim = Dim.Size, Sign = 1 } },
		{ "reduis", new VerbInfo { Dim = Dim.Size, Sign = -1 } }, { "reduire", new VerbInfo { Dim = Dim.Size, Sign = -1 } }, { "diminue", new VerbInfo { Dim = Dim.Size, Sign = -1 } }, { "retrecis", new VerbInfo { Dim = Dim.Size, Sign = -1 } },
		{ "baisse", new VerbInfo { Dim = Dim.Height, Sign = -1 } }, { "baisser", new VerbInfo { Dim = Dim.Height, Sign = -1 } }, { "abaisse", new VerbInfo { Dim = Dim.Height, Sign = -1 } },
		{ "vieillis", new VerbInfo { Dim = Dim.Age, Sign = 1 } }, { "vieillir", new VerbInfo { Dim = Dim.Age, Sign = 1 } }, { "rajeunis", new VerbInfo { Dim = Dim.Age, Sign = -1 } }, { "rajeunir", new VerbInfo { Dim = Dim.Age, Sign = -1 } }
	};

	private static bool Compatible(Dim d, UnitKind u)
	{
		switch (d)
		{
		case Dim.Age:
			return u == UnitKind.Duration;
		default:
			return u == UnitKind.Length;
		}
	}

	private static RelativeChange FromQuantity(Quantity q, Dim dim, int sign, int first, int last, string word)
	{
		RelativeChange r = new RelativeChange { Dim = dim, First = first, Last = last, Word = word, Unit = q.Kind };
		if (q.Ambiguous)
		{
			r.Ambiguous = true;
		}
		if (q.Kind == UnitKind.Percent)
		{
			r.Mode = RelMode.Scale;
			r.Value = 1.0 + sign * q.Value / 100.0;
			if (r.Value <= 0)
			{
				r.UnitMismatch = true;
			}
			return r;
		}
		r.Mode = RelMode.Add;
		r.Value = sign * q.Si;
		if (q.Kind == UnitKind.None || q.Kind == UnitKind.Count)
		{
			r.UnitMissing = true;
		}
		else if (!Compatible(dim == Dim.Unknown ? Dim.Height : dim, q.Kind) && !(dim == Dim.Unknown && q.Kind == UnitKind.Duration))
		{
			r.UnitMismatch = true;
		}
		return r;
	}

	public static List<RelativeChange> Find(IList<Tok> toks, IList<Quantity> quants)
	{
		List<RelativeChange> list = new List<RelativeChange>();
		HashSet<int> usedQuant = new HashSet<int>();
		Quantity EndingAt(int idx) => quants.FirstOrDefault(q => q.Last == idx);
		Quantity StartingAt(int idx) => quants.FirstOrDefault(q => q.First == idx);
		for (int i = 0; i < toks.Count; i++)
		{
			Tok t = toks[i];
			if (t.Kind != TokKind.Word)
			{
				continue;
			}
			CompInfo ci = null;
			int compFirst = i, compLast = i;
			int sign = 1;
			if (En.TryGetValue(t.Fold, out CompInfo e))
			{
				ci = e;
				sign = e.Sign;
			}
			else if ((t.Fold == "plus" || t.Fold == "moins") && i + 1 < toks.Count && toks[i + 1].Kind == TokKind.Word && Fr.TryGetValue(toks[i + 1].Fold, out CompInfo f))
			{
				ci = f;
				sign = (t.Fold == "plus" ? 1 : -1) * f.Sign;
				compLast = i + 1;
			}
			if (ci != null)
			{
				RelativeChange r = null;
				// value before: quantity, or a multiplier ("deux fois plus", "twice as", "3 times")
				int p = compFirst - 1;
				Quantity qb = p >= 0 ? EndingAt(p) : null;
				if (qb != null && !usedQuant.Contains(quants.IndexOf(qb)) && !(p + 1 < toks.Count && toks[p + 1].Fold == "fois"))
				{
					r = FromQuantity(qb, ci.Dim, sign, qb.First, compLast, t.Fold);
					usedQuant.Add(quants.IndexOf(qb));
				}
				else if (p >= 1 && toks[p].Fold == "fois" && EndingAt(p - 1) != null)
				{
					Quantity n = EndingAt(p - 1);
					double factor = n.Value <= 0 ? 1 : (sign > 0 ? n.Value : 1.0 / n.Value);
					r = new RelativeChange { Dim = ci.Dim, Mode = RelMode.Scale, Value = factor, First = n.First, Last = compLast, Word = t.Fold };
					usedQuant.Add(quants.IndexOf(n));
				}
				else if (p >= 1 && toks[p].Fold == "times" && EndingAt(p - 1) != null)
				{
					Quantity n = EndingAt(p - 1);
					double factor = n.Value <= 0 ? 1 : (sign > 0 ? n.Value : 1.0 / n.Value);
					r = new RelativeChange { Dim = ci.Dim, Mode = RelMode.Scale, Value = factor, First = n.First, Last = compLast, Word = t.Fold };
					usedQuant.Add(quants.IndexOf(n));
				}
				else if (p >= 0 && Multipliers.TryGetValue(toks[p].Fold, out double mult) && toks[p].Kind == TokKind.Word)
				{
					double factor = sign > 0 ? mult : 1.0 / mult;
					if (toks[p].Fold == "half" || toks[p].Fold == "moitie" || toks[p].Fold == "demi")
					{
						// "moitié moins grand" / "half as short": half as much (0.5); "moitié plus grand": half as much again (1.5). It used to be 2 for "moins" (F-06).
						factor = sign > 0 ? 1.5 : 0.5;
					}
					r = new RelativeChange { Dim = ci.Dim, Mode = RelMode.Scale, Value = factor, First = p, Last = compLast, Word = t.Fold };
				}
				if (r == null)
				{
					// "older by 4 years", "plus age de 4 ans", "lower the building by 1 m"
					for (int a = compLast + 1; a < Math.Min(toks.Count, compLast + 5) && r == null; a++)
					{
						if (toks[a].Fold == "by" || toks[a].Fold == "de" || toks[a].Fold == "d" || toks[a].Fold == "of")
						{
							Quantity qa = StartingAt(a + 1);
							if (qa != null && !usedQuant.Contains(quants.IndexOf(qa)))
							{
								r = FromQuantity(qa, ci.Dim, sign, compFirst, qa.Last, t.Fold);
								usedQuant.Add(quants.IndexOf(qa));
							}
						}
					}
				}
				if (r == null && (t.Fold == "lower" || t.Fold == "higher" || t.Fold == "shorter" || t.Fold == "taller"))
				{
					// "lower the building to 14 m": an absolute value follows "to", this is not a comparative without an amount
					bool absoluteFollows = false;
					for (int a = compLast + 1; a < Math.Min(toks.Count, compLast + 6); a++)
					{
						if ((toks[a].Fold == "to" || toks[a].Fold == "at") && StartingAt(a + 1) != null && !usedQuant.Contains(quants.IndexOf(StartingAt(a + 1))))
						{
							absoluteFollows = true;
							break;
						}
					}
					if (absoluteFollows)
					{
						i = Math.Max(i, compLast);
						continue;
					}
				}
				if (r == null)
				{
					r = new RelativeChange { Dim = ci.Dim, Mode = RelMode.Scale, Value = 1, First = compFirst, Last = compLast, NeedsValue = true, Word = t.Fold };
				}
				list.Add(r);
				i = Math.Max(i, compLast);
				continue;
			}
			// "twice as old", "half as tall", "three times as tall"
			if (Positive.TryGetValue(t.Fold, out Dim pd) && i >= 2 && toks[i - 1].Fold == "as")
			{
				int m = i - 2;
				Quantity qn = EndingAt(m);
				if (m >= 0 && Multipliers.TryGetValue(toks[m].Fold, out double mv))
				{
					list.Add(new RelativeChange { Dim = pd, Mode = RelMode.Scale, Value = mv, First = m, Last = i, Word = t.Fold });
				}
				else if (qn != null && m + 1 < toks.Count && false)
				{
				}
				else if (m >= 1 && toks[m].Fold == "times" && EndingAt(m - 1) != null)
				{
					Quantity n = EndingAt(m - 1);
					list.Add(new RelativeChange { Dim = pd, Mode = RelMode.Scale, Value = n.Value, First = n.First, Last = i, Word = t.Fold });
					usedQuant.Add(quants.IndexOf(n));
				}
				continue;
			}
			// "twice the height", "deux fois la hauteur"
			if (Multipliers.TryGetValue(t.Fold, out double mv2) && i + 2 < toks.Count)
			{
				int k = i + 1;
				if (toks[k].Fold == "the" || toks[k].Fold == "la" || toks[k].Fold == "l" || toks[k].Fold == "le")
				{
					k++;
				}
				if (k < toks.Count && Nouns.TryGetValue(toks[k].Fold, out Dim nd))
				{
					list.Add(new RelativeChange { Dim = nd, Mode = RelMode.Scale, Value = mv2, First = i, Last = k, Word = toks[k].Fold });
					continue;
				}
			}
			// "20 percent more", "20 % de plus"
			if ((t.Fold == "plus" || t.Fold == "moins" || t.Fold == "more" || t.Fold == "less") && i >= 1)
			{
				int pi = i - 1;
				bool de = toks[pi].Fold == "de" || toks[pi].Fold == "d";
				if (de)
				{
					pi--;
				}
				Quantity qq = pi >= 0 ? EndingAt(pi) : null;
				bool nextIsAdj = i + 1 < toks.Count && toks[i + 1].Kind == TokKind.Word && (Fr.ContainsKey(toks[i + 1].Fold));
				if (qq != null && !nextIsAdj && !usedQuant.Contains(quants.IndexOf(qq)) && (de || t.Fold == "more" || t.Fold == "less"))
				{
					int s = (t.Fold == "plus" || t.Fold == "more") ? 1 : -1;
					Dim d = qq.Kind == UnitKind.Duration ? Dim.Age : (qq.Kind == UnitKind.Length ? Dim.Height : Dim.Unknown);
					RelativeChange r = FromQuantity(qq, d, s, qq.First, i, t.Fold);
					usedQuant.Add(quants.IndexOf(qq));
					list.Add(r);
					continue;
				}
			}
			// verbs of change with an amount: lower by 2 m, vieillis-le de 3 ans, reduce by 20 percent
			if (Verbs.TryGetValue(t.Fold, out VerbInfo vi))
			{
				int k = i + 1;
				Quantity qv = null;
				for (int look = k; look < Math.Min(toks.Count, k + 5); look++)
				{
					qv = StartingAt(look);
					if (qv != null)
					{
						break;
					}
				}
				bool absolute = false;
				if (qv != null)
				{
					for (int look = i + 1; look < qv.First; look++)
					{
						if (toks[look].Fold == "to" || toks[look].Fold == "a" && look == qv.First - 1 || toks[look].Fold == "jusqu")
						{
							absolute = true;
						}
					}
				}
				if (qv != null && !absolute && !usedQuant.Contains(quants.IndexOf(qv)))
				{
					bool by = false;
					for (int look = i + 1; look < qv.First; look++)
					{
						if (toks[look].Fold == "by" || toks[look].Fold == "de" || toks[look].Fold == "d" || toks[look].Fold == "of")
						{
							by = true;
						}
					}
					Dim d = vi.Dim;
					if (d == Dim.Size && qv.Kind == UnitKind.Duration)
					{
						d = Dim.Age;
					}
					RelativeChange r = FromQuantity(qv, d, vi.Sign, i, qv.Last, t.Fold);
					if (!by && qv.Kind != UnitKind.Percent && vi.Dim != Dim.Age)
					{
						// "reduce 20 percent" still means by 20 percent; "lower 2 m" means by
					}
					usedQuant.Add(quants.IndexOf(qv));
					list.Add(r);
				}
			}
		}
		return list;
	}
}
