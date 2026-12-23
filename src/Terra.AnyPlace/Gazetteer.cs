using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.AnyPlace;

public sealed class GazetteerPlace
{
	public string Name { get; }

	public string Iso2 { get; }

	public double Lat { get; }

	public double Lon { get; }

	/// <summary>1 (village) to 5 (world city); larger places win a name that several places share.</summary>
	public int Rank { get; }

	public IReadOnlyList<string> Alternatives { get; }

	/// <summary>The first-level region where the list has it: a US state or DC, a Canadian province, an Australian state, a UK nation (England, Scotland, Wales, Northern Ireland); else "".</summary>
	public string Region { get; }

	/// <summary>Inhabitants in thousands, 0 when not known; it orders the places that share a name.</summary>
	public int PopK { get; }

	/// <summary>What the place is: c city, t town, v village, h hamlet, l other locality, a local administrative area, o county, r region (state, province), y country, n neighbourhood, m macro-neighbourhood, i micro-neighbourhood, p anything else.</summary>
	public char Kind { get; }

	/// <summary>How prominent the kind of place is, 0 (a city) to 12 (a country): a city is above the towns, villages and hamlets of the same name, which are above the neighbourhoods and the administrative areas.</summary>
	public int Tier
	{
		get
		{
			switch (Kind)
			{
			case 'c': return 0;
			case 't': return 1;
			case 'v': return 2;
			case 'h': return 3;
			case 'l': return 4;
			case 'a': return 5;
			case 'p': return 6;
			case 'n': return 7;
			case 'm': return 8;
			case 'i': return 9;
			case 'o': return 10;
			case 'r': return 11;
			default: return 12;
			}
		}
	}

	/// <summary>Inhabitants in thousands for ordering: the listed population, or, for a place whose population is not listed, the usual size of its rank.</summary>
	public int SortPop => PopK > 0 ? PopK : (Rank >= 5 ? 3000 : (Rank == 4 ? 800 : (Rank == 3 ? 200 : (Rank == 2 ? 60 : 20))));

	public GazetteerPlace(string name, string iso2, double lat, double lon, int rank, IReadOnlyList<string> alt, string region = "", int popK = 0, char kind = 'p')
	{
		Kind = kind;
		Name = name;
		Iso2 = iso2;
		Lat = lat;
		Lon = lon;
		Rank = rank;
		Alternatives = alt;
		Region = region ?? "";
		PopK = popK;
	}

	/// <summary>Two rows are the same place when the name, the country, the region, the kind and the position are the same (a shard read again gives new objects).</summary>
	public override bool Equals(object obj)
	{
		GazetteerPlace o = obj as GazetteerPlace;
		return o != null && o.Iso2 == Iso2 && o.Kind == Kind && o.Lat == Lat && o.Lon == Lon && o.Region == Region && string.Equals(o.Name, Name, StringComparison.Ordinal);
	}

	public override int GetHashCode()
	{
		return unchecked(((Name.GetHashCode() * 31 + Iso2.GetHashCode()) * 31 + Lat.GetHashCode()) * 31 + Lon.GetHashCode());
	}

	public static bool operator ==(GazetteerPlace a, GazetteerPlace b)
	{
		return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b));
	}

	public static bool operator !=(GazetteerPlace a, GazetteerPlace b)
	{
		return !(a == b);
	}

	public override string ToString()
	{
		return Name + ", " + (Region.Length > 0 ? Region + ", " : "") + Iso2;
	}

	/// <summary>
	/// The lines of a short list of places: each place as <see cref="ToString"/> (or, with <paramref name="full"/>, as <see cref="DisplayName"/>); two places that would read the same get their position added,
	/// so that no two lines of a list are alike ("Name, ST, US (41.20, -90.10)").
	/// </summary>
	public static IReadOnlyList<string> ListLines(IReadOnlyList<GazetteerPlace> shown, bool full)
	{
		List<string> lines = shown.Select(p => full ? p.DisplayName : p.ToString()).ToList();
		for (int i = 0; i < lines.Count; i++)
		{
			string text = lines[i];
			if (lines.Count(l => l == text) > 1)
			{
				lines[i] = text + " (" + shown[i].Lat.ToString("F2", CultureInfo.InvariantCulture) + ", " + shown[i].Lon.ToString("F2", CultureInfo.InvariantCulture) + ")";
			}
		}
		return lines;
	}

	/// <summary>The place as a person says it in full: "Portland, Maine, United States" (the region and the country in English).</summary>
	public string DisplayName
	{
		get
		{
			Country c = Countries.ByIso2(Iso2);
			Region r = Region.Length > 0 ? Regions.Find(Iso2, Region) : null;
			return Name + (r != null ? ", " + r.Name : "") + ", " + (c != null ? c.NameEn : Iso2);
		}
	}

	/// <summary>The place named shortly, the way a person lists alternatives: "Name, State" in the United States, "Name, Region, Country" elsewhere.</summary>
	public string ShortName
	{
		get
		{
			Region r = Region.Length > 0 ? Regions.Find(Iso2, Region) : null;
			if (Iso2 == "US" && r != null)
			{
				return Name + ", " + r.Name;
			}
			return DisplayName;
		}
	}

	/// <summary>What to type to name exactly this place: "Name, ST" (a state, province or territory), "Name, England" (a UK nation) or "Name, Country".</summary>
	public string TypedForm
	{
		get
		{
			Country c = Countries.ByIso2(Iso2);
			if (Region.Length > 0)
			{
				Region r = Regions.Find(Iso2, Region);
				return Name + ", " + (Iso2 == "GB" && r != null ? r.Name : Region);
			}
			return Name + ", " + (c != null ? c.NameEn : Iso2);
		}
	}
}

/// <summary>
/// The built-in list of named places of the whole Earth: about 5 million localities (cities, towns, villages, hamlets), local administrative areas, neighbourhoods, counties, regions and countries (see
/// docs/PLACES_COVERAGE.md for the sources, the licences and the number of places of each country). The list is the file Data/places.bin, cut into shards by the first two characters of the matching key of a name and
/// compressed shard by shard: a name is looked up by reading and decompressing one shard (a few thousand places), so start-up is instant and the memory stays small.
/// Coordinates are the position of the place to about 100 m; type coordinates for anything more exact.
/// </summary>
public static class Gazetteer
{
	private sealed class ShardInfo
	{
		public long Offset;

		public int Length;

		public int Rows;
	}

	private sealed class Entry
	{
		public string Key;

		public GazetteerPlace Place;
	}

	private sealed class Store
	{
		public readonly Dictionary<string, ShardInfo> Shards = new Dictionary<string, ShardInfo>(StringComparer.Ordinal);

		public readonly Dictionary<string, int> Countries = new Dictionary<string, int>(StringComparer.Ordinal);

		public long BodyStart;

		public int Total;
	}

	private const string ResourceName = "Terra.AnyPlace.places.bin";

	private const int CachedShards = 48;

	private static readonly Lazy<Store> StoreOnce = new Lazy<Store>(ReadIndex);

	private static readonly object Gate = new object();

	private static readonly Dictionary<string, Entry[]> Cache = new Dictionary<string, Entry[]>(StringComparer.Ordinal);

	private static readonly Queue<string> Order = new Queue<string>();

	private static System.IO.Stream Open()
	{
		System.IO.Stream s = typeof(Gazetteer).Assembly.GetManifestResourceStream(ResourceName);
		if (s == null)
		{
			throw new InvalidOperationException("Missing embedded resource " + ResourceName);
		}
		return s;
	}

	private static Store ReadIndex()
	{
		Store st = new Store();
		using (System.IO.Stream s = Open())
		{
			byte[] head = new byte[12];
			ReadFully(s, head, 12);
			if (head[0] != (byte)'T' || head[1] != (byte)'P' || head[2] != (byte)'L' || head[3] != (byte)'C' || head[4] != (byte)'1')
			{
				throw new InvalidOperationException("places.bin is not a place list");
			}
			int len = BitConverter.ToInt32(head, 8);
			byte[] idx = new byte[len];
			ReadFully(s, idx, len);
			st.BodyStart = 12 + len;
			foreach (string line in System.Text.Encoding.UTF8.GetString(idx).Split('\n'))
			{
				if (line.Length == 0)
				{
					continue;
				}
				string[] f = line.Split('|');
				if (f[0] == "#country")
				{
					int n = int.Parse(f[2], CultureInfo.InvariantCulture);
					st.Countries[f[1]] = n;
					st.Total += n;
				}
				else if (f[0][0] != '#')
				{
					st.Shards[f[0]] = new ShardInfo { Offset = long.Parse(f[1], CultureInfo.InvariantCulture), Length = int.Parse(f[2], CultureInfo.InvariantCulture), Rows = int.Parse(f[3], CultureInfo.InvariantCulture) };
				}
			}
		}
		return st;
	}

	private static void ReadFully(System.IO.Stream s, byte[] buffer, int count)
	{
		int got = 0;
		while (got < count)
		{
			int n = s.Read(buffer, got, count - got);
			if (n <= 0)
			{
				throw new System.IO.EndOfStreamException("places.bin ends too early");
			}
			got += n;
		}
	}

	/// <summary>How many places the list holds.</summary>
	public static int Count => StoreOnce.Value.Total;

	/// <summary>How many places the list holds for a country (ISO 3166 alpha-2), 0 when it has none.</summary>
	public static int CountOf(string iso2)
	{
		int n;
		return StoreOnce.Value.Countries.TryGetValue(iso2 ?? "", out n) ? n : 0;
	}

	/// <summary>The countries that have places in the list, with their numbers of places.</summary>
	public static IReadOnlyDictionary<string, int> CountsByCountry => StoreOnce.Value.Countries;

	/// <summary>The shard of a key: its first two characters (a letter or digit and a letter or digit), "x_" for a key of one character, "x-" when the second one is not a letter or digit, "u" and the hexadecimal Unicode block for another script.</summary>
	public static string ShardOf(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return "";
		}
		char a = key[0];
		if (IsAsciiAlnum(a))
		{
			if (key.Length == 1)
			{
				return a + "_";
			}
			return IsAsciiAlnum(key[1]) ? key.Substring(0, 2) : a + "-";
		}
		return "u" + ((int)a >> 8).ToString("x", CultureInfo.InvariantCulture);
	}

	private static bool IsAsciiAlnum(char c)
	{
		return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z');
	}

	private static Entry[] Load(string shard, bool cache, bool fileOrder = false)
	{
		Entry[] hit;
		lock (Gate)
		{
			if (!fileOrder && Cache.TryGetValue(shard, out hit))
			{
				return hit;
			}
		}
		ShardInfo info;
		if (!StoreOnce.Value.Shards.TryGetValue(shard, out info))
		{
			return new Entry[0];
		}
		byte[] raw = new byte[info.Length];
		using (System.IO.Stream s = Open())
		{
			s.Seek(StoreOnce.Value.BodyStart + info.Offset, System.IO.SeekOrigin.Begin);
			ReadFully(s, raw, info.Length);
		}
		string text;
		using (System.IO.MemoryStream ms = new System.IO.MemoryStream(raw))
		using (System.IO.Compression.GZipStream gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Decompress))
		using (System.IO.StreamReader r = new System.IO.StreamReader(gz, new System.Text.UTF8Encoding(false)))
		{
			text = r.ReadToEnd();
		}
		List<Entry> list = new List<Entry>(info.Rows);
		string[] none = new string[0];
		foreach (string line in text.Split('\n'))
		{
			if (line.Length == 0)
			{
				continue;
			}
			string[] f = line.Split('|');
			if (f.Length < 8)
			{
				continue;
			}
			// a name with a comma in it ("Compound Veng, D Phailian") could not be typed back (the comma separates the name from its state or country): the comma is dropped
			GazetteerPlace p = new GazetteerPlace(f[0].IndexOf(',') < 0 ? f[0] : f[0].Replace(", ", " ").Replace(",", " "), f[1], double.Parse(f[3], CultureInfo.InvariantCulture), double.Parse(f[4], CultureInfo.InvariantCulture), int.Parse(f[6], CultureInfo.InvariantCulture), f.Length > 8 && f[8].Length > 0 ? f[8].Split(';') : none, f[2], int.Parse(f[5], CultureInfo.InvariantCulture), f[7].Length > 0 ? f[7][0] : 'p');
			list.Add(new Entry { Key = cache ? Key(f[0]) : null, Place = p });
		}
		// a lookup needs the keys, sorted; a pass over every place (the tests, the tools) does not
		Entry[] arr = cache ? list.OrderBy(e => e.Key, StringComparer.Ordinal).ToArray() : list.ToArray();
		if (cache)
		{
			lock (Gate)
			{
				if (!Cache.ContainsKey(shard))
				{
					Cache[shard] = arr;
					Order.Enqueue(shard);
					while (Order.Count > CachedShards)
					{
						Cache.Remove(Order.Dequeue());
					}
				}
			}
		}
		return arr;
	}

	/// <summary>Every place of the list, shard by shard (nothing is kept in memory): for the tests and the tools; a lookup uses <see cref="Find"/>.</summary>
	public static IEnumerable<GazetteerPlace> Enumerate()
	{
		foreach (string shard in StoreOnce.Value.Shards.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
		{
			foreach (Entry e in Load(shard, false))
			{
				yield return e.Place;
			}
		}
	}

	private static readonly Lazy<KeyValuePair<string, int>[]> ShardStarts = new Lazy<KeyValuePair<string, int>[]>(delegate
	{
		List<KeyValuePair<string, int>> starts = new List<KeyValuePair<string, int>>();
		int at = 0;
		foreach (string shard in StoreOnce.Value.Shards.Keys.OrderBy(k => k, StringComparer.Ordinal))
		{
			starts.Add(new KeyValuePair<string, int>(shard, at));
			at += StoreOnce.Value.Shards[shard].Rows;
		}
		return starts.ToArray();
	});

	/// <summary>The place that <see cref="Enumerate"/> gives at this position (0 is the first): the way the spatial index (placegrid.bin) names a place without repeating it. Reads one shard.</summary>
	internal static GazetteerPlace PlaceAtOrdinal(int ordinal)
	{
		KeyValuePair<string, int>[] starts = ShardStarts.Value;
		int lo = 0, hi = starts.Length - 1;
		if (ordinal < 0 || starts.Length == 0 || ordinal >= Count)
		{
			throw new ArgumentOutOfRangeException(nameof(ordinal));
		}
		while (lo < hi)
		{
			int mid = (lo + hi + 1) >> 1;
			if (starts[mid].Value <= ordinal)
			{
				lo = mid;
			}
			else
			{
				hi = mid - 1;
			}
		}
		Entry[] rows = Load(starts[lo].Key, false, true);
		return rows[ordinal - starts[lo].Value].Place;
	}

	/// <summary>The number of rows <see cref="Enumerate"/> gives (the sum of the rows of the shards; it is <see cref="Count"/>).</summary>
	internal static int EnumeratedRows => StoreOnce.Value.Shards.Values.Sum(s => s.Rows);

	/// <summary>All places with this name, the most populous first (a place without a population after the ones that have one, a larger kind of place before a smaller), optionally restricted to one country.</summary>
	public static IReadOnlyList<GazetteerPlace> Find(string name, string iso2 = null)
	{
		string key = Key(name);
		if (key.Length == 0)
		{
			return new GazetteerPlace[0];
		}
		Entry[] rows = Load(ShardOf(key), true);
		int lo = 0, hi = rows.Length;
		while (lo < hi)
		{
			int mid = (lo + hi) >> 1;
			if (string.CompareOrdinal(rows[mid].Key, key) < 0)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid;
			}
		}
		List<GazetteerPlace> found = new List<GazetteerPlace>();
		for (int i = lo; i < rows.Length && string.Equals(rows[i].Key, key, StringComparison.Ordinal); i++)
		{
			if (iso2 == null || string.Equals(rows[i].Place.Iso2, iso2, StringComparison.OrdinalIgnoreCase))
			{
				found.Add(rows[i].Place);
			}
		}
		return found.OrderByDescending(p => p.SortPop).ThenByDescending(p => p.Rank).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Region, StringComparer.Ordinal).ThenBy(p => p.Lat).ThenBy(p => p.Lon).ToList();
	}

	/// <summary>Places whose matching key starts with the typed text (for a type-ahead list), best first.</summary>
	public static IReadOnlyList<GazetteerPlace> Suggest(string prefix, int max = 8)
	{
		string k = Key(prefix);
		if (k.Length == 0)
		{
			return new GazetteerPlace[0];
		}
		IEnumerable<string> shards = k.Length >= 2 ? new[] { ShardOf(k) } : StoreOnce.Value.Shards.Keys.Where(s => s.StartsWith(k, StringComparison.Ordinal)).ToList();
		List<GazetteerPlace> hits = new List<GazetteerPlace>();
		foreach (string sh in shards)
		{
			foreach (Entry e in Load(sh, true))
			{
				if (e.Key.StartsWith(k, StringComparison.Ordinal))
				{
					hits.Add(e.Place);
				}
			}
		}
		return hits.Distinct().OrderByDescending(p => p.Rank).ThenByDescending(p => p.SortPop).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Region, StringComparer.Ordinal).Take(max).ToList();
	}

	/// <summary>
	/// The form of a name used for matching: case, accents, spaces and punctuation do not count, and "Saint", "Mount" and "Fort"
	/// are the same as "St", "Mt" and "Ft" ("St. Louis" = "Saint Louis", "Mt Pleasant" = "Mount Pleasant").
	/// </summary>
	public static string Key(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length);
		int start = -1;
		for (int i = 0; i <= s.Length; i++)
		{
			bool letter = i < s.Length && (char.IsLetterOrDigit(s[i]) || char.GetUnicodeCategory(s[i]) == UnicodeCategory.NonSpacingMark);
			if (letter && start < 0)
			{
				start = i;
			}
			else if (!letter && start >= 0)
			{
				string w = Countries.Fold(s.Substring(start, i - start));
				sb.Append(w == "saint" ? "st" : (w == "sainte" ? "ste" : (w == "mount" ? "mt" : (w == "fort" ? "ft" : w))));
				start = -1;
			}
		}
		return sb.ToString();
	}
}
