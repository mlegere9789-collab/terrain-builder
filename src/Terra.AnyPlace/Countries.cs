using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.AnyPlace;

public sealed class Country
{
	public string Iso2 { get; }

	public string Iso3 { get; }

	public string NameEn { get; }

	public string NameFr { get; }

	public IReadOnlyList<string> Aliases { get; }

	public Country(string iso2, string iso3, string en, string fr, IReadOnlyList<string> aliases)
	{
		Iso2 = iso2;
		Iso3 = iso3;
		NameEn = en;
		NameFr = fr;
		Aliases = aliases;
	}

	public string Name(bool french)
	{
		return french ? NameFr : NameEn;
	}
}

/// <summary>ISO 3166-1 countries with English and French names (and common aliases), for "city, country" text.</summary>
public static class Countries
{
	private static readonly Lazy<IReadOnlyList<Country>> All_ = new Lazy<IReadOnlyList<Country>>(Load);

	private static readonly Lazy<Dictionary<string, Country>> ByKey = new Lazy<Dictionary<string, Country>>(BuildIndex);

	public static IReadOnlyList<Country> All => All_.Value;

	private static IReadOnlyList<Country> Load()
	{
		List<Country> list = new List<Country>();
		foreach (string[] f in Resources.ReadTable("Terra.AnyPlace.countries.txt", 4))
		{
			string[] aliases = f.Length > 4 && f[4].Length > 0 ? f[4].Split(';') : new string[0];
			list.Add(new Country(f[0], f[1], f[2], f[3], aliases));
		}
		return list;
	}

	private static Dictionary<string, Country> BuildIndex()
	{
		Dictionary<string, Country> d = new Dictionary<string, Country>(StringComparer.Ordinal);
		foreach (Country c in All)
		{
			Add(d, c.Iso2, c);
			Add(d, c.Iso3, c);
			Add(d, c.NameEn, c);
			Add(d, c.NameFr, c);
			foreach (string a in c.Aliases)
			{
				Add(d, a, c);
			}
		}
		return d;
	}

	private static void Add(Dictionary<string, Country> d, string key, Country c)
	{
		string k = Fold(key);
		if (k.Length > 0 && !d.ContainsKey(k))
		{
			d[k] = c;
		}
	}

	/// <summary>Lower-case, accent-free, letters and digits only form of a name, for matching.</summary>
	public static string Fold(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		string d = s.Normalize(NormalizationForm.FormD);
		StringBuilder sb = new StringBuilder(d.Length);
		foreach (char ch in d)
		{
			UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
			if (cat == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}
			if (char.IsLetterOrDigit(ch))
			{
				sb.Append(char.ToLowerInvariant(ch));
			}
			else if (ch == 'ø' || ch == 'Ø')
			{
				sb.Append('o');
			}
		}
		return sb.ToString().Replace("ø", "o").Replace("ß", "ss").Replace("æ", "ae").Replace("œ", "oe").Replace("ł", "l").Replace("đ", "d").Replace("ı", "i");
	}

	public static bool TryFind(string text, out Country country)
	{
		return ByKey.Value.TryGetValue(Fold(text), out country);
	}

	public static Country ByIso2(string iso2)
	{
		return All.FirstOrDefault(c => string.Equals(c.Iso2, iso2, StringComparison.OrdinalIgnoreCase));
	}
}
