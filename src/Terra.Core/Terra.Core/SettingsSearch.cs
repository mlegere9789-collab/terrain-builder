using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Terra.Core;

public static class SettingsSearch
{
	private sealed class Index
	{
		public SettingEntry Entry;

		public string[] LabelEn;

		public string[] LabelFr;

		public string[] TipEn;

		public string[] TipFr;

		public string[] PathWords;

		public string[] NameWords;

		public string NameFolded;

		public string GroupFolded;

		public string[] KwEn;

		public string[] KwFr;

		public string[][] KwEnWords;

		public string[][] KwFrWords;

		public string PathFolded;
	}

	private const double LabelExact = 100.0;

	private const double LabelPrefix = 80.0;

	private const double LabelInside = 40.0;

	private const double KeywordExact = 90.0;

	private const double KeywordPrefix = 70.0;

	private const double KeywordInside = 35.0;

	private const double PathExact = 85.0;

	private const double PathPrefix = 65.0;

	private const double PathInside = 30.0;

	private const double TipExact = 20.0;

	private const double TipPrefix = 15.0;

	private const double TipInside = 8.0;

	private const double NameIsWord = 40.0;

	private const double NameStartsWithWord = 15.0;

	private const double GroupIsWord = 15.0;

	private const double OtherFieldShare = 0.2;

	private const double PhraseKeywordFactor = 0.9;

	private const double LabelFirstWord = 10.0;

	private const double CommonBonus = 30.0;

	private const double ExactPath = 1000.0;

	private const double CurrentLanguage = 1.05;

	private static readonly Lazy<Index[]> Idx = new Lazy<Index[]>(() => SettingsCatalog.All.Select(Make).ToArray());

	public static IReadOnlyList<SearchHit> Search(string query, int max = 0, bool? french = null)
	{
		string[] array = Words(Fold(query));
		if (array.Length == 0)
		{
			return Array.Empty<SearchHit>();
		}
		bool fr = french ?? Localization.French;
		string whole = Fold(query).Trim();
		List<(SearchHit hit, int order)> list = new List<(SearchHit hit, int order)>();
		Index[] value = Idx.Value;
		for (int i = 0; i < value.Length; i++)
		{
			double num = Score(value[i], array, whole, fr);
			if (num > 0.0)
			{
				list.Add((new SearchHit(value[i].Entry, Math.Round(num, 6)), i));
			}
		}
		IEnumerable<SearchHit> enumerable = from h in list
			orderby h.hit.Score descending, h.hit.Entry.Tier, h.order
			select h.hit;
		return ((max > 0) ? enumerable.Take(max) : enumerable).ToList();
	}

	private static double Score(Index ix, string[] words, string whole, bool fr)
	{
		if (ix.PathFolded == whole)
		{
			return 1000.0;
		}
		double num = ((ix.Entry.Tier == SettingTier.Common) ? 30.0 : 0.0);
		foreach (string w in words)
		{
			double num2 = TokenScore(ix, w, fr);
			if (num2 <= 0.0)
			{
				return 0.0;
			}
			num += num2;
		}
		return num;
	}

	private static double TokenScore(Index ix, string w, bool fr)
	{
		double num = Math.Max(Label(ix.LabelEn, w) * (fr ? 1.0 : 1.05), Label(ix.LabelFr, w) * (fr ? 1.05 : 1.0));
		double num2 = Math.Max(Keyword(ix.KwEn, ix.KwEnWords, w) * (fr ? 1.0 : 1.05), Keyword(ix.KwFr, ix.KwFrWords, w) * (fr ? 1.05 : 1.0));
		double num3 = Field(ix.PathWords, w, 85.0, 65.0, 30.0);
		double num4 = Math.Max(Field(ix.TipEn, w, 20.0, 15.0, 8.0), Field(ix.TipFr, w, 20.0, 15.0, 8.0));
		double num5 = Math.Max(Math.Max(num, num2), Math.Max(num3, num4));
		if (num5 <= 0.0)
		{
			return 0.0;
		}
		double num6 = num + num2 + num3 + num4 - num5;
		double num7 = num5 + 0.2 * num6;
		if (ix.NameWords.Length != 0)
		{
			if (ix.NameFolded == w || (ix.NameWords.Length == 1 && ix.NameWords[0] == w))
			{
				num7 += 40.0;
			}
			else if (ix.NameWords[0].StartsWith(w, StringComparison.Ordinal))
			{
				num7 += 15.0;
			}
		}
		if (ix.GroupFolded.Length > 0 && ix.GroupFolded == w)
		{
			num7 += 15.0;
		}
		return num7;
	}

	private static double Label(string[] words, string w)
	{
		double num = Field(words, w, 100.0, 80.0, 40.0);
		if (!(num > 0.0) || words.Length == 0 || (!(words[0] == w) && !words[0].StartsWith(w, StringComparison.Ordinal)))
		{
			return num;
		}
		return num + 10.0;
	}

	private static double Field(string[] words, string w, double exact, double prefix, double inside)
	{
		double num = 0.0;
		foreach (string text in words)
		{
			if (text == w)
			{
				return exact;
			}
			if (text.StartsWith(w, StringComparison.Ordinal))
			{
				num = Math.Max(num, prefix);
			}
			else if (num < inside && w.Length >= 3 && text.IndexOf(w, StringComparison.Ordinal) >= 0)
			{
				num = Math.Max(num, inside);
			}
		}
		return num;
	}

	private static double Keyword(string[] phrases, string[][] words, string w)
	{
		double num = 0.0;
		for (int i = 0; i < phrases.Length; i++)
		{
			if (phrases[i] == w)
			{
				return 90.0;
			}
			string[] array = words[i];
			foreach (string text in array)
			{
				if (text == w)
				{
					num = Math.Max(num, 81.0);
				}
				else if (text.StartsWith(w, StringComparison.Ordinal))
				{
					num = Math.Max(num, 70.0);
				}
				else if (w.Length >= 3 && text.IndexOf(w, StringComparison.Ordinal) >= 0)
				{
					num = Math.Max(num, 35.0);
				}
			}
		}
		return num;
	}

	private static Index Make(SettingEntry e)
	{
		string[] array = KwFold(e.KeywordsEn);
		string[] array2 = KwFold(e.KeywordsFr);
		return new Index
		{
			Entry = e,
			LabelEn = Words(Fold(e.LabelEn)),
			LabelFr = Words(Fold(e.LabelFr)),
			TipEn = Words(Fold(e.TipEn)),
			TipFr = Words(Fold(e.TipFr)),
			PathWords = Words(Fold(CamelSplit(e.Path))).Concat(Words(Fold(e.Path))).Distinct().ToArray(),
			NameWords = Words(Fold(CamelSplit(e.Option.Name))),
			NameFolded = Fold(e.Option.Name),
			GroupFolded = LastSegment(e.Group),
			KwEn = array,
			KwFr = array2,
			KwEnWords = array.Select(Words).ToArray(),
			KwFrWords = array2.Select(Words).ToArray(),
			PathFolded = Fold(e.Path)
		};
		static string[] KwFold(IReadOnlyList<string> k)
		{
			return k.Select((string x) => string.Join(" ", Words(Fold(x)))).ToArray();
		}
	}

	private static string LastSegment(string group)
	{
		int num = group.LastIndexOf('.');
		return string.Join("", Words(Fold((num < 0) ? group : group.Substring(num + 1))));
	}

	private static string CamelSplit(string s)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			if (i > 0 && char.IsUpper(c) && (char.IsLower(s[i - 1]) || char.IsDigit(s[i - 1]) || (char.IsUpper(s[i - 1]) && i + 1 < s.Length && char.IsLower(s[i + 1]))))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append((c == '.') ? ' ' : c);
		}
		return stringBuilder.ToString();
	}

	private static string[] Words(string folded)
	{
		List<string> list = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in folded)
		{
			if (char.IsLetterOrDigit(c))
			{
				stringBuilder.Append(c);
			}
			else if (stringBuilder.Length > 0)
			{
				list.Add(Stem(stringBuilder.ToString()));
				stringBuilder.Clear();
			}
		}
		if (stringBuilder.Length > 0)
		{
			list.Add(Stem(stringBuilder.ToString()));
		}
		return list.ToArray();
	}

	private static string Stem(string w)
	{
		if (w.Length <= 3 || w[w.Length - 1] != 's' || w[w.Length - 2] == 's' || w[w.Length - 2] == 'u' || w[w.Length - 2] == 'i')
		{
			return w;
		}
		return w.Substring(0, w.Length - 1);
	}

	public static string Fold(string s)
	{
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		for (int i = 0; i < s.Length; i++)
		{
			char c = char.ToLowerInvariant(s[i]);
			switch (c)
			{
			case 'à':
			case 'á':
			case 'â':
			case 'ã':
			case 'ä':
			case 'å':
				stringBuilder.Append('a');
				break;
			case 'ç':
				stringBuilder.Append('c');
				break;
			case 'è':
			case 'é':
			case 'ê':
			case 'ë':
				stringBuilder.Append('e');
				break;
			case 'ì':
			case 'í':
			case 'î':
			case 'ï':
				stringBuilder.Append('i');
				break;
			case 'ñ':
				stringBuilder.Append('n');
				break;
			case 'ò':
			case 'ó':
			case 'ô':
			case 'õ':
			case 'ö':
				stringBuilder.Append('o');
				break;
			case 'ù':
			case 'ú':
			case 'û':
			case 'ü':
				stringBuilder.Append('u');
				break;
			case 'ý':
			case 'ÿ':
				stringBuilder.Append('y');
				break;
			case 'œ':
				stringBuilder.Append("oe");
				break;
			case 'æ':
				stringBuilder.Append("ae");
				break;
			case '‘':
			case '’':
				stringBuilder.Append('\'');
				break;
			default:
				stringBuilder.Append(c);
				break;
			}
		}
		return stringBuilder.ToString();
	}
}
