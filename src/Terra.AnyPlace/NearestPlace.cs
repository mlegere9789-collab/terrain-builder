using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>The populated place nearest to a point: the place, how far, and in which direction the point lies from it.</summary>
public sealed class NearestPlaceResult
{
	public GazetteerPlace Place { get; }

	/// <summary>Distance on the sphere between the point and the position of the place, in metres.</summary>
	public double DistanceM { get; }

	/// <summary>Direction of the point seen from the place, degrees clockwise from north (0 to 360): 225 means the point lies south-west of the place.</summary>
	public double BearingDeg { get; }

	/// <summary>"N", "NE", "E", "SE", "S", "SW", "W" or "NW".</summary>
	public string Compass { get; }

	public NearestPlaceResult(GazetteerPlace place, double distanceM, double bearingDeg, string compass)
	{
		Place = place;
		DistanceM = distanceM;
		BearingDeg = bearingDeg;
		Compass = compass;
	}
}

/// <summary>
/// "2.1 km SW of <place>": the populated place nearest to a point, offline, from the spatial index <c>placegrid.bin</c> of the places of <c>places.bin</c>
/// (cities, towns, villages, hamlets and other localities; neighbourhoods, administrative areas and landmarks are not populated places of their own). The nearest is the nearest
/// by distance: no weight for the number of inhabitants, no preference for a larger kind of place. The position of a place is good to about 100 m, so a distance under
/// 100 m means "at the place".
/// </summary>
public static class NearestPlace
{
	private const string ResourceName = "Terra.AnyPlace.placegrid.bin";

	private const int CachedTiles = 24;

	private const double EarthRadiusM = 6371008.8;

	/// <summary>The search stops at this distance: a point farther than this from every populated place has none.</summary>
	public const double DefaultMaxKm = 500.0;

	private sealed class TileInfo
	{
		public long Offset;

		public int Length;

		public int Count;
	}

	private sealed class Index
	{
		public readonly Dictionary<int, TileInfo> Tiles = new Dictionary<int, TileInfo>();

		public long BodyStart;

		public int Rows;

		public int Kept;
	}

	private static readonly Lazy<Index> IndexOnce = new Lazy<Index>(ReadIndex);

	private static readonly object Gate = new object();

	private static readonly Dictionary<int, byte[]> Cache = new Dictionary<int, byte[]>();

	private static readonly Queue<int> Order = new Queue<int>();

	/// <summary>How many populated places the index holds.</summary>
	public static int IndexedPlaces => IndexOnce.Value.Kept;

	/// <summary>The number of rows of places.bin the index was made from (it must be the number of rows of the list).</summary>
	internal static int IndexedRows => IndexOnce.Value.Rows;

	/// <summary>The numbers of the tiles that hold places (tile = iy * 180 + ix).</summary>
	internal static IReadOnlyList<int> TileIds
	{
		get
		{
			List<int> ids = new List<int>(IndexOnce.Value.Tiles.Keys);
			ids.Sort();
			return ids;
		}
	}

	/// <summary>The places of a tile as (ordinal, latitude, longitude), for the tests.</summary>
	internal static IReadOnlyList<KeyValuePair<int, double[]>> RecordsOfTile(int tile)
	{
		List<KeyValuePair<int, double[]>> list = new List<KeyValuePair<int, double[]>>();
		byte[] data = LoadTile(tile);
		if (data == null)
		{
			return list;
		}
		double latBase = (tile / 180) * 2.0 - 90.0, lonBase = (tile % 180) * 2.0 - 180.0;
		for (int i = 0; i < data.Length; i += 7)
		{
			list.Add(new KeyValuePair<int, double[]>(data[i + 4] | (data[i + 5] << 8) | (data[i + 6] << 16), new[] { latBase + (data[i] | (data[i + 1] << 8)) * (2.0 / 65535.0), lonBase + (data[i + 2] | (data[i + 3] << 8)) * (2.0 / 65535.0) }));
		}
		return list;
	}

	private static Stream Open()
	{
		Stream s = typeof(NearestPlace).Assembly.GetManifestResourceStream(ResourceName);
		if (s == null)
		{
			throw new InvalidOperationException("Missing embedded resource " + ResourceName);
		}
		return s;
	}

	private static void ReadFully(Stream s, byte[] buffer, int count)
	{
		int got = 0;
		while (got < count)
		{
			int n = s.Read(buffer, got, count - got);
			if (n <= 0)
			{
				throw new EndOfStreamException("placegrid.bin ends too early");
			}
			got += n;
		}
	}

	private static Index ReadIndex()
	{
		Index ix = new Index();
		using (Stream s = Open())
		{
			byte[] head = new byte[12];
			ReadFully(s, head, 12);
			if (head[0] != (byte)'T' || head[1] != (byte)'P' || head[2] != (byte)'N' || head[3] != (byte)'G' || head[4] != (byte)'1')
			{
				throw new InvalidOperationException("placegrid.bin is not a place grid");
			}
			int len = BitConverter.ToInt32(head, 8);
			byte[] idx = new byte[len];
			ReadFully(s, idx, len);
			ix.BodyStart = 12 + len;
			foreach (string line in Encoding.UTF8.GetString(idx).Split('\n'))
			{
				if (line.Length == 0)
				{
					continue;
				}
				string[] f = line.Split('|');
				if (f[0] == "#rows")
				{
					ix.Rows = int.Parse(f[1], CultureInfo.InvariantCulture);
				}
				else if (f[0] == "#kept")
				{
					ix.Kept = int.Parse(f[1], CultureInfo.InvariantCulture);
				}
				else if (f[0][0] != '#')
				{
					ix.Tiles[int.Parse(f[0], CultureInfo.InvariantCulture)] = new TileInfo { Offset = long.Parse(f[1], CultureInfo.InvariantCulture), Length = int.Parse(f[2], CultureInfo.InvariantCulture), Count = int.Parse(f[3], CultureInfo.InvariantCulture) };
				}
			}
		}
		return ix;
	}

	/// <summary>The records of one tile (7 bytes each: lat, lon, ordinal), or null when the tile holds no populated place.</summary>
	private static byte[] LoadTile(int tile)
	{
		byte[] hit;
		lock (Gate)
		{
			if (Cache.TryGetValue(tile, out hit))
			{
				return hit;
			}
		}
		TileInfo info;
		if (!IndexOnce.Value.Tiles.TryGetValue(tile, out info))
		{
			return null;
		}
		byte[] raw = new byte[info.Length];
		using (Stream s = Open())
		{
			s.Seek(IndexOnce.Value.BodyStart + info.Offset, SeekOrigin.Begin);
			ReadFully(s, raw, info.Length);
		}
		byte[] data = new byte[info.Count * 7];
		using (MemoryStream ms = new MemoryStream(raw))
		using (GZipStream gz = new GZipStream(ms, CompressionMode.Decompress))
		{
			ReadFully(gz, data, data.Length);
		}
		lock (Gate)
		{
			if (!Cache.ContainsKey(tile))
			{
				Cache[tile] = data;
				Order.Enqueue(tile);
				while (Order.Count > CachedTiles)
				{
					Cache.Remove(Order.Dequeue());
				}
			}
		}
		return data;
	}

	/// <summary>Great-circle distance in metres on a sphere of the mean radius of the Earth.</summary>
	internal static double DistanceM(double lat1, double lon1, double lat2, double lon2)
	{
		double p1 = Num.Rad(lat1), p2 = Num.Rad(lat2);
		double dp = p2 - p1, dl = Num.Rad(lon2 - lon1);
		double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
		return 2 * EarthRadiusM * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
	}

	/// <summary>Initial bearing from point 1 to point 2, degrees clockwise from north in [0, 360).</summary>
	internal static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
	{
		double p1 = Num.Rad(lat1), p2 = Num.Rad(lat2), dl = Num.Rad(lon2 - lon1);
		double y = Math.Sin(dl) * Math.Cos(p2);
		double x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
		double b = Math.Atan2(y, x) * 180.0 / Math.PI;
		b = (b % 360.0 + 360.0) % 360.0;
		return b >= 360.0 ? 0.0 : b;
	}

	/// <summary>"N", "NE", ... for a bearing in degrees (each of the eight points covers 45 degrees centred on it).</summary>
	public static string CompassPoint(double bearingDeg)
	{
		string[] points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
		double b = (bearingDeg % 360.0 + 360.0) % 360.0;
		return points[(int)Math.Floor((b + 22.5) / 45.0) % 8];
	}

	/// <summary>The populated place nearest to the point, or null when there is none within <paramref name="maxKm"/> (at sea, in the polar regions) or the point is not a position.</summary>
	public static NearestPlaceResult Find(double lat, double lon, double maxKm = DefaultMaxKm)
	{
		if (!Num.Finite(lat) || !Num.Finite(lon) || lat < -90.0 || lat > 90.0)
		{
			return null;
		}
		lon = Num.WrapLon(lon);
		double maxM = maxKm * 1000.0;
		int iy0 = Num.Clamp((int)Math.Floor((lat + 90.0) / 2.0), 0, 89);
		int ix0 = Num.Clamp((int)Math.Floor((lon + 180.0) / 2.0), 0, 179);
		double bestD = double.MaxValue;
		int bestOrdinal = -1;
		double bestLat = 0, bestLon = 0;
		for (int r = 0; r <= 180; r++)
		{
			// the tiles of the ring at Chebyshev distance r around the tile of the point (longitude wraps, latitude does not)
			for (int dy = -r; dy <= r; dy++)
			{
				int iy = iy0 + dy;
				if (iy < 0 || iy > 89)
				{
					continue;
				}
				bool edgeRow = dy == -r || dy == r;
				for (int dx = -r; dx <= r; dx++)
				{
					if (!edgeRow && dx != -r && dx != r)
					{
						continue;
					}
					int ix = ((ix0 + dx) % 180 + 180) % 180;
					if (2 * r + 1 > 180 && (dx < -90 || dx >= 90))
					{
						continue;   // the ring has gone round the Earth: this tile was seen from the other side
					}
					byte[] data = LoadTile(iy * 180 + ix);
					if (data == null)
					{
						continue;
					}
					double latBase = iy * 2.0 - 90.0, lonBase = ix * 2.0 - 180.0;
					for (int i = 0; i < data.Length; i += 7)
					{
						double plat = latBase + (data[i] | (data[i + 1] << 8)) * (2.0 / 65535.0);
						double plon = lonBase + (data[i + 2] | (data[i + 3] << 8)) * (2.0 / 65535.0);
						double d = DistanceM(lat, lon, plat, plon);
						int ordinal = data[i + 4] | (data[i + 5] << 8) | (data[i + 6] << 16);
						if (d < bestD || (d == bestD && ordinal < bestOrdinal))
						{
							bestD = d;
							bestOrdinal = ordinal;
							bestLat = plat;
							bestLon = plon;
						}
					}
				}
			}
			// nothing outside the block of tiles seen so far can be nearer than the distance to its edge
			double bound = BlockEdgeDistanceM(lat, lon, ix0, iy0, r);
			if (bestOrdinal >= 0 && bestD <= bound)
			{
				break;
			}
			if (bound > maxM)
			{
				break;
			}
			if (bound >= double.MaxValue)
			{
				break;   // the block is the whole Earth
			}
		}
		if (bestOrdinal < 0 || bestD > maxM)
		{
			return null;
		}
		GazetteerPlace place = Gazetteer.PlaceAtOrdinal(bestOrdinal);
		double bearing = BearingDeg(place.Lat, place.Lon, lat, lon);
		return new NearestPlaceResult(place, bestD, bearing, CompassPoint(bearing));
	}

	/// <summary>The nearest populated place to the centre of an area.</summary>
	public static NearestPlaceResult ForArea(GeoBox area, double maxKm = DefaultMaxKm)
	{
		return Find(area.CenterLat, area.CenterLon, maxKm);
	}

	/// <summary>
	/// The shortest distance from the point to anything outside the block of tiles of rings 0 to r around the tile of the point: the nearer of the way to the north or south edge (not at a pole,
	/// where the block reaches the end of the map) and the way to the west or east edge (not when the block has gone round the Earth). Never larger than the true distance.
	/// </summary>
	private static double BlockEdgeDistanceM(double lat, double lon, int ix0, int iy0, int r)
	{
		double bound = double.MaxValue;
		double south = (iy0 - r) * 2.0 - 90.0, north = (iy0 + r + 1) * 2.0 - 90.0;
		if (iy0 - r > 0)
		{
			bound = Math.Min(bound, Num.Rad(lat - south) * EarthRadiusM);
		}
		if (iy0 + r < 89)
		{
			bound = Math.Min(bound, Num.Rad(north - lat) * EarthRadiusM);
		}
		if (2 * r + 1 < 180)
		{
			double west = (ix0 - r) * 2.0 - 180.0, east = (ix0 + r + 1) * 2.0 - 180.0;
			double dw = lon - west, de = east - lon;
			double dMin = Math.Min(dw, de);
			// the distance from a point to the great circle of a meridian that lies dMin degrees of longitude away: asin(cos(lat) sin(dMin)), which no point of the meridian itself is nearer than
			double s = Math.Cos(Num.Rad(lat)) * Math.Abs(Math.Sin(Num.Rad(dMin)));
			bound = Math.Min(bound, Math.Asin(Math.Max(0.0, Math.Min(1.0, s))) * EarthRadiusM);
		}
		return bound;
	}

	/// <summary>"2.1 km", "640 m": the distance as a person says it (to 10 m under a kilometre, one decimal up to 10 km, whole kilometres beyond).</summary>
	public static string DistanceText(double metres)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		double m10 = Math.Round(metres / 10.0) * 10.0;
		if (m10 < 1000.0)
		{
			return m10.ToString("0", inv) + " m";
		}
		double km = metres / 1000.0;
		return (km < 9.95 ? km.ToString("0.0", inv) : Math.Round(km).ToString("0", inv)) + " km";
	}

	/// <summary>The place named the way the status line names places: "Name, State" in the United States, "Name, Region, Country" elsewhere.</summary>
	public static string PlaceName(GazetteerPlace p)
	{
		return p.ShortName;
	}

	/// <summary>"2.1 km SW of Name, Region", "at Name, Region" when the point is within 100 m of the place; French: "à 2,1 km au SO de Name, Region".</summary>
	public static string Describe(NearestPlaceResult r, bool french)
	{
		string name = PlaceName(r.Place);
		if (r.DistanceM < 100.0)
		{
			return (french ? "à " : "at ") + name;
		}
		string dist = DistanceText(r.DistanceM);
		if (french)
		{
			string[] fr = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };
			string[] en = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
			dist = dist.Replace('.', ',');
			return "à " + dist + " au " + fr[Array.IndexOf(en, r.Compass)] + " de " + name;
		}
		return dist + " " + r.Compass + " of " + name;
	}

	/// <summary>The line for a point: <see cref="Describe"/> of its nearest populated place, or "" when it has none within <paramref name="maxKm"/>.</summary>
	public static string Line(double lat, double lon, bool french, double maxKm = DefaultMaxKm)
	{
		NearestPlaceResult r = Find(lat, lon, maxKm);
		return r == null ? "" : Describe(r, french);
	}

	/// <summary>True for a position that was typed (coordinates, UTM, MGRS, a plus code, a map link): the kinds for which the box names the nearest place. A name or a postal code is a place already.</summary>
	public static bool IsTypedPosition(PlaceKind kind)
	{
		return kind != PlaceKind.Gazetteer && kind != PlaceKind.Online && kind != PlaceKind.PostalCode;
	}
}
