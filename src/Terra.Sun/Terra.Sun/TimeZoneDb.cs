using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Terra.Sun;

/// <summary>One line of the IANA zone.tab: a representative place of a zone.</summary>
public sealed class ZoneAnchor
{
	public string Country { get; }
	public double Latitude { get; }
	public double Longitude { get; }
	public string Id { get; }
	public string Comment { get; }

	internal ZoneAnchor(string country, double lat, double lon, string id, string comment)
	{
		Country = country;
		Latitude = lat;
		Longitude = lon;
		Id = id;
		Comment = comment;
	}
}

/// <summary>How a zone was chosen for a place.</summary>
public enum ZoneChoiceKind
{
	/// <summary>The user or the document named the zone.</summary>
	Named,
	/// <summary>Nearest representative place of an IANA zone; reliable except close to a zone border.</summary>
	NearestZone,
	/// <summary>Whole-hour offset from the longitude, no daylight saving; used when no zone is known (open sea, no data).</summary>
	LongitudeOffset,
}

/// <summary>The result of choosing a time zone for a place.</summary>
public sealed class ZoneChoice
{
	public ZoneInfo Zone { get; }
	public ZoneChoiceKind Kind { get; }
	/// <summary>Distance in kilometres to the representative place when Kind is NearestZone, else 0.</summary>
	public double DistanceKm { get; }
	/// <summary>False when a different zone is nearly as close (within 40 km or 25 % of the distance) and has another UTC offset: the guess may be wrong and the user should confirm it.</summary>
	public bool Confident { get; }
	public ZoneAnchor Anchor { get; }

	internal ZoneChoice(ZoneInfo zone, ZoneChoiceKind kind, double distanceKm, bool confident, ZoneAnchor anchor)
	{
		Zone = zone;
		Kind = kind;
		DistanceKm = distanceKm;
		Confident = confident;
		Anchor = anchor;
	}
}

/// <summary>The bundled IANA time zone database (version in <see cref="Version"/>), read from the embedded resource Terra.Sun.tzdata.bin. No operating-system time zone data is used, so results are identical on every machine.</summary>
public static class TimeZoneDb
{
	private sealed class Data
	{
		public string Version = "";
		public byte[][] Blobs;
		public SortedDictionary<string, int> Names = new SortedDictionary<string, int>(StringComparer.Ordinal);
		public Dictionary<string, string> Lower = new Dictionary<string, string>(StringComparer.Ordinal);
		public Dictionary<string, ZoneInfo> Cache = new Dictionary<string, ZoneInfo>(StringComparer.Ordinal);
		public List<ZoneAnchor> Anchors = new List<ZoneAnchor>();
		public Dictionary<string, string> Countries = new Dictionary<string, string>(StringComparer.Ordinal);
	}

	private static readonly Lazy<Data> Db = new Lazy<Data>(Load);

	/// <summary>Version of the bundled tz database, for example 2026f.</summary>
	public static string Version => Db.Value.Version;

	/// <summary>Every IANA zone id, ordinal order.</summary>
	public static IReadOnlyList<string> Ids => Db.Value.Names.Keys.ToList();

	/// <summary>Zone ids that name a place (Region/City), the ones worth showing in a drop-down.</summary>
	public static IReadOnlyList<string> PlaceIds
	{
		get
		{
			var set = new HashSet<string>(StringComparer.Ordinal);
			foreach (ZoneAnchor a in Db.Value.Anchors)
			{
				set.Add(a.Id);
			}
			return set.OrderBy(s => s, StringComparer.Ordinal).ToList();
		}
	}

	/// <summary>The representative places of all zones (zone.tab).</summary>
	public static IReadOnlyList<ZoneAnchor> Anchors => Db.Value.Anchors;

	/// <summary>English country name for an ISO 3166 alpha-2 code, or the code itself.</summary>
	public static string CountryName(string code)
	{
		return Db.Value.Countries.TryGetValue(code ?? "", out string n) ? n : code ?? "";
	}

	private static Data Load()
	{
		var d = new Data();
		using (Stream raw = typeof(TimeZoneDb).Assembly.GetManifestResourceStream("Terra.Sun.tzdata.bin") ?? throw new InvalidOperationException("Missing resource Terra.Sun.tzdata.bin"))
		using (var gz = new GZipStream(raw, CompressionMode.Decompress))
		using (var ms = new MemoryStream())
		{
			gz.CopyTo(ms);
			byte[] b = ms.ToArray();
			int p = 0;
			if (b.Length < 8 || b[0] != (byte)'T' || b[1] != (byte)'Z' || b[2] != (byte)'B' || b[3] != (byte)'1')
			{
				throw new InvalidDataException("Terra.Sun.tzdata.bin has a wrong header");
			}
			p = 4;
			int vl = BitConverter.ToInt32(b, p);
			p += 4;
			d.Version = Encoding.UTF8.GetString(b, p, vl);
			p += vl;
			int bc = BitConverter.ToInt32(b, p);
			p += 4;
			d.Blobs = new byte[bc][];
			for (int i = 0; i < bc; i++)
			{
				int l = BitConverter.ToInt32(b, p);
				p += 4;
				d.Blobs[i] = new byte[l];
				Buffer.BlockCopy(b, p, d.Blobs[i], 0, l);
				p += l;
			}
			int nc = BitConverter.ToInt32(b, p);
			p += 4;
			for (int i = 0; i < nc; i++)
			{
				int l = BitConverter.ToInt32(b, p);
				p += 4;
				string name = Encoding.UTF8.GetString(b, p, l);
				p += l;
				d.Names[name] = BitConverter.ToInt32(b, p);
				p += 4;
				d.Lower[name.ToLowerInvariant()] = name;
			}
			string[] tabs = new string[3];
			for (int t = 0; t < 3; t++)
			{
				int l = BitConverter.ToInt32(b, p);
				p += 4;
				tabs[t] = Encoding.UTF8.GetString(b, p, l);
				p += l;
			}
			foreach (string line in tabs[0].Split('\n'))
			{
				if (line.Length == 0 || line[0] == '#')
				{
					continue;
				}
				string[] f = line.Split('\t');
				if (f.Length < 3 || !TryCoordinates(f[1], out double lat, out double lon))
				{
					continue;
				}
				d.Anchors.Add(new ZoneAnchor(f[0], lat, lon, f[2], f.Length > 3 ? f[3].Trim() : ""));
			}
			foreach (string line in tabs[1].Split('\n'))
			{
				if (line.Length == 0 || line[0] == '#')
				{
					continue;
				}
				string[] f = line.Split('\t');
				if (f.Length >= 2)
				{
					d.Countries[f[0]] = f[1].Trim();
				}
			}
		}
		return d;
	}

	/// <summary>Parses the ISO 6709 "+DDMM+DDDMM" / "+DDMMSS+DDDMMSS" coordinates of zone.tab.</summary>
	internal static bool TryCoordinates(string s, out double lat, out double lon)
	{
		lat = lon = 0;
		int i = s.IndexOfAny(new[] { '+', '-' }, 1);
		if (i < 0)
		{
			return false;
		}
		return Part(s.Substring(0, i), 2, out lat) && Part(s.Substring(i), 3, out lon);
	}

	private static bool Part(string s, int degDigits, out double v)
	{
		v = 0;
		double sign = s[0] == '-' ? -1.0 : 1.0;
		string digits = s.Substring(1);
		if (digits.Length != degDigits + 2 && digits.Length != degDigits + 4)
		{
			return false;
		}
		if (!int.TryParse(digits.Substring(0, degDigits), NumberStyles.None, CultureInfo.InvariantCulture, out int deg) || !int.TryParse(digits.Substring(degDigits, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int min))
		{
			return false;
		}
		int sec = 0;
		if (digits.Length == degDigits + 4 && !int.TryParse(digits.Substring(degDigits + 2, 2), NumberStyles.None, CultureInfo.InvariantCulture, out sec))
		{
			return false;
		}
		v = sign * (deg + min / 60.0 + sec / 3600.0);
		return true;
	}

	/// <summary>The zone with this IANA id (case-insensitive), or null.</summary>
	public static ZoneInfo Find(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		Data d = Db.Value;
		string key = id.Trim();
		if (!d.Names.ContainsKey(key) && !d.Lower.TryGetValue(key.ToLowerInvariant(), out key))
		{
			return TryFixedId(id.Trim());
		}
		lock (d.Cache)
		{
			if (!d.Cache.TryGetValue(key, out ZoneInfo z))
			{
				z = TzifReader.Read(key, d.Blobs[d.Names[key]]);
				d.Cache[key] = z;
			}
			return z;
		}
	}

	/// <summary>Accepts "UTC+05:30", "UTC-3", "+0530", "GMT+2" as fixed-offset zones.</summary>
	private static ZoneInfo TryFixedId(string id)
	{
		string s = id.Trim();
		if (s.StartsWith("UTC", StringComparison.OrdinalIgnoreCase) || s.StartsWith("GMT", StringComparison.OrdinalIgnoreCase))
		{
			s = s.Substring(3);
		}
		if (s.Length < 2 || (s[0] != '+' && s[0] != '-'))
		{
			return null;
		}
		int sign = s[0] == '-' ? -1 : 1;
		string t = s.Substring(1).Replace(":", "");
		if (t.Length == 0 || t.Length > 4 || !t.All(c => c >= '0' && c <= '9'))
		{
			return null;
		}
		int h, m = 0;
		if (t.Length <= 2)
		{
			h = int.Parse(t, CultureInfo.InvariantCulture);
		}
		else
		{
			h = int.Parse(t.Substring(0, t.Length - 2), CultureInfo.InvariantCulture);
			m = int.Parse(t.Substring(t.Length - 2), CultureInfo.InvariantCulture);
		}
		if (h > 14 || m > 59)
		{
			return null;
		}
		int off = sign * (h * 3600 + m * 60);
		return ZoneInfo.Fixed("UTC" + (off < 0 ? "-" : "+") + (Math.Abs(off) / 3600).ToString("00", CultureInfo.InvariantCulture) + ":" + ((Math.Abs(off) % 3600) / 60).ToString("00", CultureInfo.InvariantCulture), off);
	}

	/// <summary>A fixed whole-hour zone for a longitude (the nautical time zone): offset = round(longitude / 15) hours.</summary>
	public static ZoneInfo Nautical(double longitude)
	{
		double lon = longitude;
		lon = lon - 360.0 * Math.Ceiling((lon - 180.0) / 360.0); // (-180, 180]
		int h = (int)Math.Round(lon / 15.0, MidpointRounding.AwayFromZero);
		h = Math.Max(-12, Math.Min(12, h));
		return ZoneInfo.Fixed("UTC" + (h < 0 ? "-" : "+") + Math.Abs(h).ToString("00", CultureInfo.InvariantCulture) + ":00", h * 3600);
	}

	internal static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
	{
		double r = Math.PI / 180.0;
		double dLat = (lat2 - lat1) * r, dLon = (lon2 - lon1) * r;
		double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
		return 6371.0088 * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
	}

	/// <summary>Chooses a time zone for a place: the named zone when given, else the zone of the nearest representative place of the tz database, else the nautical zone when no anchor lies within 1500 km.
	/// "At" decides which instant the offset comparison uses (default 2026-06-01 and 2026-12-01 both).</summary>
	public static ZoneChoice Choose(double latitude, double longitude, string namedId = null)
	{
		ZoneInfo named = Find(namedId);
		if (named != null)
		{
			return new ZoneChoice(named, ZoneChoiceKind.Named, 0, true, null);
		}
		var ranked = Db.Value.Anchors.Select(a => new { a, km = DistanceKm(latitude, longitude, a.Latitude, a.Longitude) }).OrderBy(x => x.km).ThenBy(x => x.a.Id, StringComparer.Ordinal).Take(8).ToList();
		if (ranked.Count == 0 || ranked[0].km > 1500.0)
		{
			return new ZoneChoice(Nautical(longitude), ZoneChoiceKind.LongitudeOffset, 0, false, null);
		}
		var best = ranked[0];
		ZoneInfo z = Find(best.a.Id);
		bool confident = true;
		long t1 = SunTime.ToUnix(new DateTime(2026, 6, 1, 12, 0, 0)), t2 = SunTime.ToUnix(new DateTime(2026, 12, 1, 12, 0, 0));
		foreach (var other in ranked.Skip(1))
		{
			if (other.a.Id == best.a.Id)
			{
				continue;
			}
			ZoneInfo oz = Find(other.a.Id);
			bool differs = oz.OffsetAt(t1) != z.OffsetAt(t1) || oz.OffsetAt(t2) != z.OffsetAt(t2);
			if (differs && other.km < best.km * 1.25 + 40.0)
			{
				confident = false;
				break;
			}
		}
		if (best.km > 400.0)
		{
			confident = false;
		}
		return new ZoneChoice(z, ZoneChoiceKind.NearestZone, best.km, confident, best.a);
	}
}
