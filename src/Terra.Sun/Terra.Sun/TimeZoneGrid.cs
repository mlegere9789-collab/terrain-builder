using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Terra.Sun;

/// <summary>
/// The legal time zone of a place from zone boundary polygons (QC-8 finding M2: the nearest zone.tab place gave a wrong zone for about 1 city in 5, for example Beijing,
/// Delhi, Mumbai, Shiraz).
/// The data is the embedded resource <c>Terra.Sun.tzgrid.bin</c>: the polygons of timezone-boundary-builder 2026f (OpenStreetMap contributors, ODbL 1.0) rasterised on 10 x 10 degree
/// tiles of 1024 x 1024 pixels (0.00977 degrees, about 1.1 km) and stored as quadtrees by <c>tools/sun/gen_tzgrid.py</c>. A place is therefore correct to about one pixel (1.1 km) of
/// the legal border; <see cref="TimeZoneDb.Choose"/> says "not certain" when a zone with another clock lies within 20 km.
/// </summary>
internal static class TimeZoneGrid
{
	private sealed class Grid
	{
		public string Version = "";
		public string[] Names = new string[0];
		public int[] Kids = new int[0];
		public int[] Roots = new int[0];
		public int TileDeg;
		public int Pixels;
	}

	private static readonly Lazy<Grid> Data = new Lazy<Grid>(Load);

	/// <summary>The release of the polygon data, for example "tz 2026f".</summary>
	public static string Version => Data.Value.Version;

	/// <summary>Number of zones that the grid can return.</summary>
	public static int ZoneCount => Data.Value.Names.Length;

	/// <summary>Every zone id that appears in the grid (including the Etc/ zones of the open sea, which <see cref="Lookup"/> never returns).</summary>
	public static IReadOnlyList<string> ZoneIds => Data.Value.Names;

	private static Grid Load()
	{
		Grid g = new Grid();
		byte[] b;
		using (Stream raw = typeof(TimeZoneGrid).Assembly.GetManifestResourceStream("Terra.Sun.tzgrid.bin") ?? throw new InvalidOperationException("Missing resource Terra.Sun.tzgrid.bin"))
		using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
		using (MemoryStream ms = new MemoryStream())
		{
			gz.CopyTo(ms);
			b = ms.ToArray();
		}
		if (b.Length < 12 || b[0] != (byte)'T' || b[1] != (byte)'Z' || b[2] != (byte)'G' || b[3] != (byte)'1')
		{
			throw new InvalidDataException("Terra.Sun.tzgrid.bin has a wrong header");
		}
		int p = 4;
		int vl = BitConverter.ToUInt16(b, p);
		p += 2;
		g.Version = Encoding.UTF8.GetString(b, p, vl);
		p += vl;
		g.TileDeg = BitConverter.ToUInt16(b, p);
		g.Pixels = BitConverter.ToUInt16(b, p + 2);
		int nz = BitConverter.ToUInt16(b, p + 4);
		p += 6;
		g.Names = new string[nz];
		for (int i = 0; i < nz; i++)
		{
			int l = b[p++];
			g.Names[i] = Encoding.UTF8.GetString(b, p, l);
			p += l;
		}
		int n = BitConverter.ToInt32(b, p);
		p += 4;
		int end = p + n;
		List<int> kids = new List<int>(1 << 21);
		int tiles = (360 / g.TileDeg) * (180 / g.TileDeg);
		g.Roots = new int[tiles];
		for (int t = 0; t < tiles; t++)
		{
			g.Roots[t] = Parse(b, ref p, end, kids);
		}
		if (p != end)
		{
			throw new InvalidDataException("Terra.Sun.tzgrid.bin has trailing data");
		}
		g.Kids = kids.ToArray();
		return g;
	}

	/// <summary>A token is 0 (split into four) or v (a leaf: 1 = no land zone, v = 2 + zone index). A leaf is stored as -v, a split as the index of its four child slots.</summary>
	private static int Parse(byte[] b, ref int p, int end, List<int> kids)
	{
		int v = 0, shift = 0;
		while (true)
		{
			if (p >= end)
			{
				throw new InvalidDataException("Terra.Sun.tzgrid.bin is truncated");
			}
			byte x = b[p++];
			v |= (x & 0x7F) << shift;
			if ((x & 0x80) == 0)
			{
				break;
			}
			shift += 7;
		}
		if (v > 0)
		{
			return -v;
		}
		int baseIndex = kids.Count;
		kids.Add(0);
		kids.Add(0);
		kids.Add(0);
		kids.Add(0);
		for (int k = 0; k < 4; k++)
		{
			kids[baseIndex + k] = Parse(b, ref p, end, kids);
		}
		return baseIndex;
	}

	/// <summary>The zone id whose boundary contains the point, or null for the open sea (no land zone) and for a point outside the valid ranges.</summary>
	public static string Lookup(double latitude, double longitude)
	{
		if (double.IsNaN(latitude) || double.IsNaN(longitude) || double.IsInfinity(latitude) || double.IsInfinity(longitude) || latitude < -90.0 || latitude > 90.0)
		{
			return null;
		}
		Grid g = Data.Value;
		double lon = longitude - 360.0 * Math.Floor((longitude + 180.0) / 360.0);
		if (lon >= 180.0)
		{
			lon -= 360.0;
		}
		int cols = 360 / g.TileDeg, rows = 180 / g.TileDeg;
		int ti = Math.Min(cols - 1, Math.Max(0, (int)Math.Floor((lon + 180.0) / g.TileDeg)));
		int tj = Math.Min(rows - 1, Math.Max(0, (int)Math.Floor((90.0 - latitude) / g.TileDeg)));
		double lon0 = -180.0 + g.TileDeg * ti, lat1 = 90.0 - g.TileDeg * tj;
		int x = Math.Min(g.Pixels - 1, Math.Max(0, (int)Math.Floor((lon - lon0) / g.TileDeg * g.Pixels)));
		int y = Math.Min(g.Pixels - 1, Math.Max(0, (int)Math.Floor((lat1 - latitude) / g.TileDeg * g.Pixels)));
		int node = g.Roots[tj * cols + ti];
		int size = g.Pixels, x0 = 0, y0 = 0;
		while (node >= 0)
		{
			size >>= 1;
			int qx = x >= x0 + size ? 1 : 0, qy = y >= y0 + size ? 1 : 0;
			x0 += qx * size;
			y0 += qy * size;
			node = g.Kids[node + qy * 2 + qx];
		}
		int leaf = -node;
		return leaf <= 1 ? null : g.Names[leaf - 2];
	}
}
