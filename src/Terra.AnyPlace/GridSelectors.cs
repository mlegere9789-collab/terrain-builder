using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Tile names computed from coordinates: regular projected grids, whole-degree tiles and web-map tiles. No internet is needed.</summary>
internal static class GridSelectors
{
	private static int IntParam(Provider p, string key, int fallback)
	{
		int v;
		return int.TryParse(p.Param(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}

	private static double DblParam(Provider p, string key, double fallback)
	{
		double v;
		return double.TryParse(p.Param(key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}

	public static TileSelection Grid(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings)
	{
		double size = DblParam(p, "tileSizeM", 1000.0);
		if (!(size > 0.0))
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Id, "the tile size is missing in the provider record"));
		}
		string crs = p.Param("tileCrs", p.Crs);
		bool nw = p.Param("anchor", "sw").StartsWith("n", StringComparison.OrdinalIgnoreCase);
		double ox = DblParam(p, "originX", 0.0);
		double oy = DblParam(p, "originY", 0.0);
		int maxTiles = IntParam(p, "maxTiles", 2000);
		Projector proj = new Projector(crs);
		SortedDictionary<string, TileRef> found = new SortedDictionary<string, TileRef>(StringComparer.Ordinal);
		foreach (double[] b in proj.BoxesOf(area))
		{
			long ix0 = (long)Math.Floor((b[0] - ox) / size);
			long ix1 = (long)Math.Ceiling((b[2] - ox) / size) - 1;
			long iy0 = (long)Math.Floor((b[1] - oy) / size);
			long iy1 = (long)Math.Ceiling((b[3] - oy) / size) - 1;
			ix1 = Math.Max(ix0, ix1);
			iy1 = Math.Max(iy0, iy1);
			if ((ix1 - ix0 + 1) * (iy1 - iy0 + 1) > 1000000L)
			{
				throw new TerraException(AnyPlaceMessages.E1045(p.Id, "the area needs more than a million tiles"));
			}
			for (long ix = ix0; ix <= ix1; ix++)
			{
				for (long iy = iy0; iy <= iy1; iy++)
				{
					double x = ox + ix * size;
					double y = oy + iy * size;
					double ax = x;
					double ay = nw ? y + size : y;
					Dictionary<string, double> nums = new Dictionary<string, double>
					{
						["xm"] = ax,
						["ym"] = ay,
						["xkm"] = ax / 1000.0,
						["ykm"] = ay / 1000.0,
						["x10km"] = Math.Floor(ax / 10000.0),
						["y10km"] = Math.Floor(ay / 10000.0)
					};
					string url = TileSelector.Expand(p.Endpoint, nums, null);
					string id = "x" + ax.ToString("0", CultureInfo.InvariantCulture) + "_y" + ay.ToString("0", CultureInfo.InvariantCulture);
					GeoBox? foot = proj.FootprintOf(x, y, x + size, y + size);
					if (foot.HasValue && !p.Coverage.Intersects(foot.Value))
					{
						continue;
					}
					if (!found.ContainsKey(id))
					{
						found[id] = new TileRef(id, url, p.Id, kind, foot, -1, "", "", crs);
					}
				}
			}
		}
		return Finish(p, area, found.Values.ToList(), warnings, maxTiles, 0);
	}

	private static TileSelection Finish(Provider p, GeoBox area, List<TileRef> tiles, List<Msg> warnings, int maxTiles, int requests)
	{
		bool truncated = false;
		if (tiles.Count > maxTiles)
		{
			tiles = tiles.Take(maxTiles).ToList();
			truncated = true;
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than " + maxTiles.ToString(CultureInfo.InvariantCulture) + " tiles; choose a smaller area"));
		}
		return new TileSelection(p, area, tiles, warnings, requests, truncated, "", p.KeyRequired);
	}

	public static TileSelection DegreeGrid(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings)
	{
		double size = DblParam(p, "size", 1.0);
		bool nwCorner = p.Param("tileCorner", "sw").StartsWith("n", StringComparison.OrdinalIgnoreCase);
		int maxTiles = IntParam(p, "maxTiles", 2000);
		SortedDictionary<string, TileRef> found = new SortedDictionary<string, TileRef>(StringComparer.Ordinal);
		foreach (GeoBox part in area.Parts())
		{
			double south = Math.Max(part.South, p.Coverage.South);
			double north = Math.Min(part.North, p.Coverage.North);
			if (south > north)
			{
				continue;
			}
			long i0 = (long)Math.Floor(south / size);
			long i1 = Math.Max(i0, (long)Math.Ceiling(north / size) - 1);
			long j0 = (long)Math.Floor((part.West + 180.0) / size);
			long j1 = Math.Max(j0, (long)Math.Ceiling((part.East + 180.0) / size) - 1);
			j1 = Math.Min(j1, (long)Math.Ceiling(360.0 / size) - 1);
			for (long i = i0; i <= i1; i++)
			{
				for (long j = j0; j <= j1; j++)
				{
					double lat0 = i * size;
					double lon0 = j * size - 180.0;
					if (lat0 + size <= -90.0 || lat0 >= 90.0)
					{
						continue;
					}
					GeoBox tile = new GeoBox(lon0, lat0, lon0 + size, lat0 + size);
					if (!p.Coverage.Intersects(tile))
					{
						continue;
					}
					double cornerLat = nwCorner ? lat0 + size : lat0;
					bool nsNorth = nwCorner ? cornerLat > 0.0 || (cornerLat == 0.0 && lat0 >= 0.0) : lat0 >= 0.0;
					bool ewEast = lon0 >= 0.0;
					Dictionary<string, double> nums = new Dictionary<string, double>
					{
						["lat"] = Math.Abs(cornerLat),
						["lon"] = Math.Abs(lon0)
					};
					Dictionary<string, string> texts = new Dictionary<string, string>
					{
						["NS"] = nsNorth ? "N" : "S",
						["ns"] = nsNorth ? "n" : "s",
						["EW"] = ewEast ? "E" : "W",
						["ew"] = ewEast ? "e" : "w"
					};
					string url = TileSelector.Expand(p.Endpoint, nums, texts);
					string id = texts["NS"] + Math.Abs(cornerLat).ToString("00", CultureInfo.InvariantCulture) + texts["EW"] + Math.Abs(lon0).ToString("000", CultureInfo.InvariantCulture);
					if (!found.ContainsKey(id))
					{
						found[id] = new TileRef(id, url, p.Id, kind, tile, -1, "", "", p.Crs);
					}
				}
			}
		}
		return Finish(p, area, found.Values.ToList(), warnings, maxTiles, 0);
	}

	/// <summary>Slippy-map tile index of a position at a zoom level.</summary>
	public static (int X, int Y) TileOf(double lat, double lon, int zoom)
	{
		lat = Num.Clamp(lat, -85.0511287798, 85.0511287798);
		double n = Math.Pow(2.0, zoom);
		int x = (int)Math.Floor((Num.WrapLon(lon) + 180.0) / 360.0 * n);
		double r = Num.Rad(lat);
		int y = (int)Math.Floor((1.0 - Math.Log(Math.Tan(r) + 1.0 / Math.Cos(r)) / Math.PI) / 2.0 * n);
		return (Num.Clamp(x, 0, (int)n - 1), Num.Clamp(y, 0, (int)n - 1));
	}

	public static GeoBox TileBox(int x, int y, int zoom)
	{
		double n = Math.Pow(2.0, zoom);
		double west = x / n * 360.0 - 180.0;
		double east = (x + 1) / n * 360.0 - 180.0;
		double north = Math.Atan(Math.Sinh(Math.PI * (1.0 - 2.0 * y / n))) * 180.0 / Math.PI;
		double south = Math.Atan(Math.Sinh(Math.PI * (1.0 - 2.0 * (y + 1) / n))) * 180.0 / Math.PI;
		return new GeoBox(west, south, east, north);
	}

	public static TileSelection Xyz(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings)
	{
		int maxZoom = IntParam(p, "maxZoom", 14);
		int fixedZoom = IntParam(p, "zoom", -1);
		int maxTiles = IntParam(p, "maxTiles", 64);
		int zoom = fixedZoom >= 0 ? Math.Min(fixedZoom, maxZoom) : maxZoom;
		List<(int X, int Y)> tiles = null;
		for (; zoom >= 0; zoom--)
		{
			tiles = TilesAt(area, zoom);
			if (tiles.Count <= maxTiles || fixedZoom >= 0)
			{
				break;
			}
		}
		if (tiles == null)
		{
			tiles = new List<(int X, int Y)>();
		}
		bool truncated = false;
		if (tiles.Count > maxTiles && fixedZoom >= 0)
		{
			tiles = tiles.Take(maxTiles).ToList();
			truncated = true;
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than " + maxTiles.ToString(CultureInfo.InvariantCulture) + " map tiles at zoom " + zoom.ToString(CultureInfo.InvariantCulture)));
		}
		List<TileRef> list = new List<TileRef>();
		foreach ((int x, int y) in tiles)
		{
			Dictionary<string, double> nums = new Dictionary<string, double> { ["z"] = zoom, ["x"] = x, ["y"] = y };
			list.Add(new TileRef(zoom.ToString(CultureInfo.InvariantCulture) + "/" + x.ToString(CultureInfo.InvariantCulture) + "/" + y.ToString(CultureInfo.InvariantCulture), TileSelector.Expand(p.Endpoint, nums, null), p.Id, kind, TileBox(x, y, zoom), -1, "", "", "EPSG:3857"));
		}
		return new TileSelection(p, area, list, warnings, 0, truncated);
	}

	internal static List<(int X, int Y)> TilesAt(GeoBox area, int zoom)
	{
		SortedSet<(int X, int Y)> set = new SortedSet<(int X, int Y)>();
		foreach (GeoBox part in area.Parts())
		{
			(int x0, int yTop) = TileOf(part.North, part.West, zoom);
			(int x1, int yBottom) = TileOf(part.South, Math.Min(part.East, 179.9999999), zoom);
			if (part.East >= 180.0)
			{
				x1 = (1 << zoom) - 1;
			}
			// a box edge exactly on a tile boundary belongs to the tile on its inside
			double n = Math.Pow(2.0, zoom);
			double eastPos = (part.East + 180.0) / 360.0 * n;
			if (Math.Abs(eastPos - Math.Round(eastPos)) < 1e-12 && x1 > x0)
			{
				x1--;
			}
			for (int x = x0; x <= x1; x++)
			{
				for (int y = yTop; y <= yBottom; y++)
				{
					set.Add((x, y));
				}
			}
		}
		return set.ToList();
	}
}
