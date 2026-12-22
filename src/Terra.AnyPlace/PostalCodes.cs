using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.AnyPlace;

/// <summary>One country's reading of a typed postal code: where it is and how it was found.</summary>
public sealed class PostalMatch
{
	public string Iso2 { get; }

	/// <summary>The row of the table that was found (the code, or its first characters for the countries whose table is cut, or the outward part of a UK or Irish code).</summary>
	public string Key { get; }

	/// <summary>The code as the person typed it, in capitals ("a full UK postcode").</summary>
	public string Typed { get; }

	public double Lat { get; }

	public double Lon { get; }

	/// <summary>The name of a place that has the code.</summary>
	public string Place { get; }

	/// <summary>The region code of the table (a US state, a Canadian province, an Australian state, a UK nation, or the national one), "" when none.</summary>
	public string Region { get; }

	/// <summary>True when the table row is the centre of an area that is larger than the code (a UK outward part, a Canadian forward sortation area, a cut table).</summary>
	public bool Approximate { get; }

	public string CountryName => Countries.ByIso2(Iso2)?.NameEn ?? Iso2;

	public string RegionName
	{
		get
		{
			Region r = Region.Length > 0 ? Regions.Find(Iso2, Region) : null;
			return r == null ? "" : r.Name;
		}
	}

	/// <summary>The place in full: "Name, Region name, Country name".</summary>
	public string DisplayName => Place + (RegionName.Length > 0 ? ", " + RegionName : "") + ", " + CountryName;

	public PostalMatch(string iso2, string key, string typed, double lat, double lon, string place, string region, bool approximate)
	{
		Iso2 = iso2;
		Key = key;
		Typed = typed;
		Lat = lat;
		Lon = lon;
		Place = place;
		Region = region;
		Approximate = approximate;
	}
}

/// <summary>
/// Postal codes of the world, offline: a typed code (and, when the code is used by several countries, the country or a region) gives a position.
/// The table (Data/postal.txt.gz) is made from the GeoNames postal-code data by tools/postal/build_postal.py; docs/POSTAL_COVERAGE.md lists the countries and the precision of each.
/// A code that identifies its country by its shape (the UK, Canada, Ireland, a hyphenated code ...) needs no country word; a number that several countries use
/// is answered with every country it fits, never with one of them chosen for the person.
/// </summary>
public static class PostalCodes
{
	private sealed class Row
	{
		public double Lat;
		public double Lon;
		public string Place;
		public string Region;
	}

	private sealed class Meta
	{
		public string Iso2;
		public int KeyLen;
		public int FullLen;
		public string[] Masks;
		public HashSet<int> Seps;
		public int Start;
		public int End;
		public Dictionary<string, Row> Table;
	}

	private static readonly object Gate = new object();

	private static byte[] _data;

	private static Dictionary<string, Meta> _meta;

	private static readonly Regex Gb = new Regex(@"^([A-Z]{1,2}[0-9][A-Z0-9]?)([0-9][A-Z]{2})?$", RegexOptions.CultureInvariant);

	private static readonly Regex Ca = new Regex(@"^([A-Z][0-9][A-Z])([0-9][A-Z][0-9])?$", RegexOptions.CultureInvariant);

	private static readonly Regex Ie = new Regex(@"^([A-Z][0-9]{2}|D6W)([A-Z0-9]{4})?$", RegexOptions.CultureInvariant);

	private static readonly Regex Nl = new Regex(@"^([0-9]{4})([A-Z]{2})$", RegexOptions.CultureInvariant);

	private static readonly Regex UsPlus4 = new Regex(@"^([0-9]{5})([0-9]{4})$", RegexOptions.CultureInvariant);

	private static void EnsureLoaded()
	{
		if (_meta != null)
		{
			return;
		}
		lock (Gate)
		{
			if (_meta != null)
			{
				return;
			}
			byte[] data;
			using (Stream s = typeof(PostalCodes).Assembly.GetManifestResourceStream("Terra.AnyPlace.postal.txt.gz"))
			{
				if (s == null)
				{
					throw new InvalidOperationException("Missing embedded resource Terra.AnyPlace.postal.txt.gz");
				}
				using (GZipStream gz = new GZipStream(s, CompressionMode.Decompress))
				using (MemoryStream ms = new MemoryStream(12 * 1024 * 1024))
				{
					gz.CopyTo(ms);
					data = ms.ToArray();
				}
			}
			Dictionary<string, Meta> meta = new Dictionary<string, Meta>(StringComparer.Ordinal);
			Meta current = null;
			int pos = 0;
			while (pos < data.Length)
			{
				int end = Array.IndexOf(data, (byte)'\n', pos);
				if (end < 0)
				{
					end = data.Length;
				}
				if (data[pos] == (byte)'#')
				{
					if (current != null)
					{
						current.End = pos;
					}
					string[] f = Encoding.UTF8.GetString(data, pos + 1, end - pos - 1).Split('|');
					current = new Meta
					{
						Iso2 = f[0],
						KeyLen = int.Parse(f[1], CultureInfo.InvariantCulture),
						FullLen = int.Parse(f[2], CultureInfo.InvariantCulture),
						Masks = f[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
						Seps = new HashSet<int>(f[4].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, CultureInfo.InvariantCulture))),
						Start = Math.Min(end + 1, data.Length)
					};
					current.End = data.Length;
					meta[current.Iso2] = current;
				}
				pos = end + 1;
			}
			_data = data;
			_meta = meta;
		}
	}

	/// <summary>The countries (ISO 3166 alpha-2) whose postal codes are in the table.</summary>
	public static IReadOnlyList<string> BundledCountries
	{
		get
		{
			EnsureLoaded();
			return _meta.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
		}
	}

	/// <summary>How many rows the table holds for a country (0 when the country is not bundled).</summary>
	public static int RowsOf(string iso2)
	{
		EnsureLoaded();
		Meta m;
		return _meta.TryGetValue(iso2, out m) ? Table(m).Count : 0;
	}

	/// <summary>The characters of a code that the table keeps for a country: all of them, or the first ones for a country whose table is cut ("" when not bundled).</summary>
	public static int KeyLength(string iso2)
	{
		EnsureLoaded();
		Meta m;
		return _meta.TryGetValue(iso2, out m) ? m.KeyLen : 0;
	}

	public static int FullLength(string iso2)
	{
		EnsureLoaded();
		Meta m;
		return _meta.TryGetValue(iso2, out m) ? m.FullLen : 0;
	}

	private static Dictionary<string, Row> Table(Meta m)
	{
		lock (Gate)
		{
			if (m.Table != null)
			{
				return m.Table;
			}
			Dictionary<string, Row> d = new Dictionary<string, Row>(StringComparer.Ordinal);
			string text = Encoding.UTF8.GetString(_data, m.Start, m.End - m.Start);
			foreach (string line in text.Split('\n'))
			{
				if (line.Length == 0 || line[0] == '#')
				{
					continue;
				}
				string[] f = line.Split('|');
				if (f.Length < 6)
				{
					continue;
				}
				d[f[1]] = new Row { Lat = double.Parse(f[2], CultureInfo.InvariantCulture), Lon = double.Parse(f[3], CultureInfo.InvariantCulture), Place = f[4], Region = f[5] };
			}
			m.Table = d;
			return d;
		}
	}

	private static bool HasDigit(string s)
	{
		return s.Any(c => c >= '0' && c <= '9');
	}

	private static string MaskOf(string s)
	{
		StringBuilder sb = new StringBuilder(s.Length);
		foreach (char c in s)
		{
			sb.Append(c >= '0' && c <= '9' ? '9' : 'A');
		}
		return sb.ToString();
	}

	/// <summary>
	/// Reads a text that holds a postal code. The text may also name the country or a region of it ("a code with its country", "the country before the code", "a code, a comma and the country", "Name, ST code") and a place name that must be the name of the place of the code.
	/// Returns every country the code fits, in the order of the country names; empty when the text holds no postal code that the table knows.
	/// </summary>
	public static IReadOnlyList<PostalMatch> Find(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return new PostalMatch[0];
		}
		EnsureLoaded();
		string[] tokens = Regex.Split(text.Trim().ToUpperInvariant(), @"[\s,;]+", RegexOptions.CultureInvariant).Where(t => t.Length > 0).ToArray();
		if (!tokens.Any(HasDigit) || tokens.Length > 12)
		{
			return new PostalMatch[0];
		}
		List<int[]> windows = new List<int[]>();
		for (int i = 0; i + 1 < tokens.Length; i++)
		{
			if (HasDigit(tokens[i]) || HasDigit(tokens[i + 1]))
			{
				windows.Add(new[] { i, 2 });
			}
		}
		for (int i = 0; i < tokens.Length; i++)
		{
			if (HasDigit(tokens[i]))
			{
				windows.Add(new[] { i, 1 });
			}
		}
		foreach (int[] w in windows)
		{
			string raw = string.Join(" ", tokens.Skip(w[0]).Take(w[1]));
			List<PostalMatch> found = MatchCode(raw);
			if (found.Count == 0)
			{
				continue;
			}
			List<string> rest = tokens.Take(w[0]).Concat(tokens.Skip(w[0] + w[1])).ToList();
			found = Narrow(found, rest);
			if (found.Count > 0)
			{
				return found.OrderBy(m => m.CountryName, StringComparer.Ordinal).ThenBy(m => m.Place, StringComparer.Ordinal).ToList();
			}
		}
		return new PostalMatch[0];
	}

	/// <summary>The words around the code: a country or a region keeps the countries it names; any other word must be the name of the place that has the code.</summary>
	private static List<PostalMatch> Narrow(List<PostalMatch> found, List<string> rest)
	{
		List<PlaceQualifier> quals = new List<PlaceQualifier>();
		List<string> words = new List<string>();
		int i = 0;
		while (i < rest.Count)
		{
			bool taken = false;
			for (int n = Math.Min(7, rest.Count - i); n >= 1 && !taken; n--)
			{
				PlaceQualifier q = PlaceQualifier.Of(string.Join(" ", rest.Skip(i).Take(n)));
				if (q.Understood)
				{
					quals.Add(q);
					i += n;
					taken = true;
				}
			}
			if (!taken)
			{
				words.Add(rest[i]);
				i++;
			}
		}
		IEnumerable<PostalMatch> r = found;
		foreach (PlaceQualifier q in quals)
		{
			PlaceQualifier qq = q;
			r = r.Where(m => qq.CountryCodes.Contains(m.Iso2, StringComparer.OrdinalIgnoreCase) || qq.Regions.Any(x => string.Equals(x.Iso2, m.Iso2, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Code, m.Region, StringComparison.OrdinalIgnoreCase)));
		}
		if (words.Count > 0)
		{
			string key = Gazetteer.Key(string.Join(" ", words));
			r = r.Where(m => Gazetteer.Key(m.Place).StartsWith(key, StringComparison.Ordinal) || key.StartsWith(Gazetteer.Key(m.Place), StringComparison.Ordinal));
		}
		return r.ToList();
	}

	private static List<PostalMatch> MatchCode(string raw)
	{
		StringBuilder cb = new StringBuilder();
		List<int> typedSeps = new List<int>();
		foreach (char c in raw)
		{
			if (char.IsLetterOrDigit(c) && c < 128)
			{
				cb.Append(c);
			}
			else if ((c == ' ' || c == '-') && cb.Length > 0)
			{
				typedSeps.Add(cb.Length);
			}
			else if (c != ' ' && c != '-')
			{
				return new List<PostalMatch>();
			}
		}
		string t = cb.ToString();
		List<PostalMatch> result = new List<PostalMatch>();
		if (t.Length < 2 || t.Length > 10 || (t.Length < 3 && t.All(char.IsDigit)))
		{
			return result;
		}
		string mask = MaskOf(t);
		foreach (Meta m in _meta.Values)
		{
			string key = null;
			bool approx = false;
			HashSet<int> allowed = m.Seps;
			Match g;
			switch (m.Iso2)
			{
			case "GB":
			case "JE":
			case "GG":
			case "IM":
				g = Gb.Match(t);
				if (!g.Success)
				{
					continue;
				}
				key = g.Groups[1].Value;
				approx = g.Groups[2].Success;
				allowed = new HashSet<int> { key.Length };
				break;
			case "CA":
				g = Ca.Match(t);
				if (!g.Success)
				{
					continue;
				}
				key = g.Groups[1].Value;
				approx = g.Groups[2].Success;
				allowed = new HashSet<int> { 3 };
				break;
			case "IE":
				g = Ie.Match(t);
				if (!g.Success)
				{
					continue;
				}
				key = g.Groups[1].Value;
				approx = g.Groups[2].Success;
				allowed = new HashSet<int> { 3 };
				break;
			case "NL":
				g = Nl.Match(t);
				if (g.Success)
				{
					key = g.Groups[1].Value;
					approx = true;
					allowed = new HashSet<int> { 4 };
				}
				break;
			case "US":
				g = UsPlus4.Match(t);
				if (g.Success)
				{
					key = g.Groups[1].Value;
					approx = true;
					allowed = new HashSet<int> { 5 };
				}
				break;
			}
			if (key == null)
			{
				if (t.Length == m.KeyLen && m.KeyLen == m.FullLen && m.Masks.Any(fm => fm.Length >= m.KeyLen && fm.Substring(0, m.KeyLen) == mask))
				{
					key = t;
					approx = m.KeyLen < m.FullLen;
				}
				else if (t.Length > m.KeyLen && m.Masks.Contains(mask))
				{
					key = t.Substring(0, m.KeyLen);
					approx = m.KeyLen < t.Length;
				}
				else
				{
					continue;
				}
			}
			if (typedSeps.Any(p => !allowed.Contains(p)))
			{
				continue;
			}
			Row row;
			if (!Table(m).TryGetValue(key, out row))
			{
				// an outward part that ends in a letter may be a finer part than the table keeps ("W1A" against "W1")
				if ((m.Iso2 == "GB" || m.Iso2 == "JE" || m.Iso2 == "GG" || m.Iso2 == "IM") && key.Length > 2 && char.IsLetter(key[key.Length - 1]) && Table(m).TryGetValue(key.Substring(0, key.Length - 1), out row))
				{
					key = key.Substring(0, key.Length - 1);
				}
				else
				{
					continue;
				}
			}
			result.Add(new PostalMatch(m.Iso2, key, raw.Trim(), row.Lat, row.Lon, row.Place, row.Region, approx));
		}
		return result;
	}
}
