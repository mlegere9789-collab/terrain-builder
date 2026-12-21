using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Core;

public static class MessageLocalization
{
	private static readonly Dictionary<string, Regex?> Patterns = new Dictionary<string, Regex>();

	public static IEnumerable<string> TranslatedCodes => from k in Localization.Table("fr").Keys
		where k.StartsWith("msg.") && k.EndsWith(".text")
		select k.Substring(4, k.Length - 5 - 4);

	private static IEnumerable<string> Variants(string code)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		for (int i = 1; i < 20; i++)
		{
			string text = ((i == 1) ? "" : ("#" + i));
			if (!en.ContainsKey("msg." + code + ".en" + text))
			{
				break;
			}
			yield return text;
		}
	}

	private static Regex? PatternFor(string code, string sfx)
	{
		lock (Patterns)
		{
			string key = code + sfx;
			if (Patterns.TryGetValue(key, out Regex value))
			{
				return value;
			}
			Regex regex = null;
			if (Localization.Table("en").TryGetValue("msg." + code + ".en" + sfx, out string value2))
			{
				string input = Regex.Escape(value2);
				input = Regex.Replace(input, "\\\\\\{(\\d+)\\}", (Match m) => "(?<n" + m.Groups[1].Value + ">.*?)", RegexOptions.CultureInvariant);
				regex = new Regex("^" + input + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
			}
			return Patterns[key] = regex;
		}
	}

	public static Msg Localize(Msg m)
	{
		return Localize(m, Localization.French);
	}

	/// <summary>The message in English or in French whatever the language of the session is (the natural-language layer keeps both texts of a plan).</summary>
	public static Msg Localize(Msg m, bool french)
	{
		if (!french)
		{
			return Plurals.HasMark(m.Text) || Plurals.HasMark(m.Fix) || Plurals.HasMark(m.Evidence) ? m with
			{
				Text = Plurals.Resolve(m.Text, french: false),
				Evidence = Plurals.Resolve(m.Evidence, french: false),
				Fix = Plurals.Resolve(m.Fix, french: false)
			} : m;
		}
		IReadOnlyDictionary<string, string> readOnlyDictionary = Localization.Table("fr");
		IReadOnlyDictionary<string, string> readOnlyDictionary2 = Localization.Table("en");
		foreach (string item in Variants(m.Code))
		{
			if (!readOnlyDictionary.TryGetValue("msg." + m.Code + ".text" + item, out var value))
			{
				continue;
			}
			Match match = PatternFor(m.Code, item)?.Match(m.Text);
			if (match != null && match.Success)
			{
				string text = Regex.Replace(value, "\\{(\\d+)\\}", delegate(Match x)
				{
					Group group = match.Groups["n" + x.Groups[1].Value];
					// the numbers of a message are written with the invariant format when the message is made ("110,000", "1.8"); the French sentence shows them the French way ("110 000", "1,8")
					return (group == null || !group.Success) ? x.Value : FrenchPhrases.Translate(FrFormat.FromInvariantNumber(group.Value));
				}, RegexOptions.CultureInvariant);
				string fix = m.Fix;
				if (readOnlyDictionary.TryGetValue("msg." + m.Code + ".fix" + item, out var value2) && readOnlyDictionary2.TryGetValue("msg." + m.Code + ".fixen" + item, out var value3) && value3 == m.Fix)
				{
					fix = value2;
				}
				return m with
				{
					Text = Plurals.Resolve(text, french: true),
					Evidence = Plurals.Resolve(m.Evidence, french: true),
					Fix = Plurals.Resolve(fix, french: true)
				};
			}
		}
		return Plurals.HasMark(m.Text) || Plurals.HasMark(m.Fix) || Plurals.HasMark(m.Evidence) ? m with
		{
			Text = Plurals.Resolve(m.Text, french: true),
			Evidence = Plurals.Resolve(m.Evidence, french: true),
			Fix = Plurals.Resolve(m.Fix, french: true)
		} : m;
	}
}
