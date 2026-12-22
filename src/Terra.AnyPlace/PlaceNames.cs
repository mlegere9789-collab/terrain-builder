using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.AnyPlace;

/// <summary>
/// What a person types after a city name (a two-letter state code, a state or province name, a country name or code): every country and every region the text can
/// mean. A place satisfies it when it is in one of them, so a code that is both a state and a country asks for the place that exists in one of the two.
/// </summary>
internal sealed class PlaceQualifier
{
	public string Text { get; }

	public IReadOnlyList<string> CountryCodes { get; }

	public IReadOnlyList<Region> Regions { get; }

	public bool Understood => CountryCodes.Count > 0 || Regions.Count > 0;

	private PlaceQualifier(string text, IReadOnlyList<string> countries, IReadOnlyList<Region> regions)
	{
		Text = text;
		CountryCodes = countries;
		Regions = regions;
	}

	public static PlaceQualifier Of(string text)
	{
		Country c;
		List<string> countries = new List<string>();
		if (Countries.TryFind(text, out c))
		{
			countries.Add(c.Iso2);
		}
		return new PlaceQualifier(text, countries, AnyPlace.Regions.Lookup(text));
	}

	public bool Matches(GazetteerPlace p)
	{
		if (CountryCodes.Contains(p.Iso2, StringComparer.OrdinalIgnoreCase))
		{
			return true;
		}
		foreach (Region r in Regions)
		{
			if (string.Equals(r.Iso2, p.Iso2, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Code, p.Region, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}

/// <summary>
/// Finds the places of the built-in list that a typed name can mean. "Name, ST", "Name ST", "NAME,State name", "Name ST Country" all name a city and where it is;
/// the case, the spaces and the points do not matter.
/// The answer is every place that fits, largest first: one place is an answer, several are a question for the person (never a guess).
/// </summary>
internal static class PlaceNames
{
	private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant);

	/// <summary>How many trailing words may be taken as a state or country: a state code and a country are two, a state name of three words is one.</summary>
	private const int MaxPeel = 2;

	private const int MaxWordsOfOne = 3;

	public static IReadOnlyList<GazetteerPlace> Lookup(string text)
	{
		bool qualified;
		return Lookup(text, out qualified);
	}

	/// <summary>The places a typed name can mean, and whether the text said where (a state, a province, a nation, a country): a name with no such word is never resolved to one place of several.</summary>
	public static IReadOnlyList<GazetteerPlace> Lookup(string text, out bool qualified)
	{
		IReadOnlyList<GazetteerPlace> found = Lookup(text, false, out qualified);
		// a postal code beside the name ("Name, ST 12345") is not part of any name: when the text as typed names nothing, the words with a digit are left out
		return found.Count > 0 || !(text ?? "").Any(char.IsDigit) ? found : Lookup(text, true, out qualified);
	}

	/// <summary>
	/// Of several places that fit a name and a state or country, the one that is of a higher kind than every other (a city among villages and hamlets of the same name), or null when the highest kind has several places.
	/// This is not a guess by size: a population is never looked at, only the kind of place, and two places of the highest kind are a list.
	/// </summary>
	public static GazetteerPlace OnlyOneOfTheHighestKind(IReadOnlyList<GazetteerPlace> found)
	{
		if (found.Count == 0)
		{
			return null;
		}
		int best = found.Min(p => p.Tier);
		List<GazetteerPlace> top = found.Where(p => p.Tier == best).ToList();
		return top.Count == 1 ? top[0] : null;
	}

	private static IReadOnlyList<GazetteerPlace> Lookup(string text, bool withoutDigitWords, out bool qualified)
	{
		qualified = false;
		string t = Regex.Replace(text ?? "", @"\s*\(([^)]*)\)\s*$", ", $1", RegexOptions.CultureInvariant).Trim();
		List<string> parts = t.Split(',').Select(p => string.Join(" ", Spaces.Split(p.Trim()).Where(w => w.Length > 0 && !(withoutDigitWords && w.Any(char.IsDigit))))).Where(p => p.Length > 0).ToList();
		if (parts.Count == 0)
		{
			return new GazetteerPlace[0];
		}
		if (withoutDigitWords && parts.Count == 1 && parts[0].Replace(" ", "").Length < 3)
		{
			return new GazetteerPlace[0];   // "6100000 il": what is left of a code with no place is a country code, not a name
		}
		List<PlaceQualifier> typed = parts.Skip(1).Select(PlaceQualifier.Of).ToList();
		bool used = false;
		IReadOnlyList<GazetteerPlace> result = Search(parts[0], typed, MaxPeel, ref used);
		qualified = used;
		return result;
	}

	private static IReadOnlyList<GazetteerPlace> Search(string name, List<PlaceQualifier> quals, int canPeel, ref bool used)
	{
		IReadOnlyList<GazetteerPlace> direct = Filter(name, quals, ref used);
		if (direct.Count > 0 || canPeel == 0)
		{
			return direct;
		}
		string[] words = Spaces.Split(name.Trim());
		for (int take = Math.Min(MaxWordsOfOne, words.Length - 1); take >= 1; take--)
		{
			PlaceQualifier q = PlaceQualifier.Of(string.Join(" ", words.Skip(words.Length - take)));
			if (!q.Understood)
			{
				continue;
			}
			List<PlaceQualifier> all = new List<PlaceQualifier>(quals) { q };
			bool inner = false;
			IReadOnlyList<GazetteerPlace> r = Search(string.Join(" ", words.Take(words.Length - take)), all, canPeel - 1, ref inner);
			if (r.Count > 0)
			{
				used = inner;
				return r;
			}
		}
		return new GazetteerPlace[0];
	}

	private static IReadOnlyList<GazetteerPlace> Filter(string name, List<PlaceQualifier> quals, ref bool used)
	{
		IReadOnlyList<GazetteerPlace> found = Gazetteer.Find(name);
		if (found.Count == 0)
		{
			return found;
		}
		List<PlaceQualifier> understood = quals.Where(q => q.Understood).ToList();
		if (quals.Count > 0 && understood.Count == 0)
		{
			// the only thing said about where it is, is something the list does not know: no guess
			return new GazetteerPlace[0];
		}
		used = used || understood.Count > 0;
		return found.Where(p => understood.All(q => q.Matches(p))).ToList();
	}
}
