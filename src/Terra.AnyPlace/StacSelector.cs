using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>STAC (SpatioTemporal Asset Catalog) searches: item-search APIs (swisstopo, Natural Resources Canada) and static catalogues (LINZ).</summary>
internal static class StacSelector
{
	private const RegexOptions Ro = RegexOptions.CultureInvariant;

	public static async Task<TileSelection> SelectAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		int limit = Int(p, "limit", 100);
		int maxPages = Int(p, "maxPages", 10);
		Regex assetFilter = Filter(p);
		Regex keyRx = KeyRegex(p);
		Dictionary<string, Candidate> best = new Dictionary<string, Candidate>(StringComparer.Ordinal);
		bool truncated = false;
		int skipped = 0;
		foreach (GeoBox part in area.Parts())
		{
			string url = p.Endpoint + (p.Endpoint.Contains("?") ? "&" : "?") + "bbox=" + Num.F(part.West, 7) + "," + Num.F(part.South, 7) + "," + Num.F(part.East, 7) + "," + Num.F(part.North, 7) + "&limit=" + limit.ToString(CultureInfo.InvariantCulture);
			int pages = 0;
			while (url != null)
			{
				if (pages >= maxPages)
				{
					truncated = true;
					break;
				}
				pages++;
				string body = await f.GetAsync(url, p.Id, ct).ConfigureAwait(false);
				JsonDocument doc = ParseJson(body, p);
				using (doc)
				{
					JsonElement root = doc.RootElement;
					JsonElement feats;
					if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("features", out feats) || feats.ValueKind != JsonValueKind.Array)
					{
						throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the answer is not a STAC item collection"));
					}
					foreach (JsonElement feat in feats.EnumerateArray())
					{
						Candidate c = ReadItem(feat, p, kind, assetFilter, null);
						if (c == null)
						{
							skipped++;
							continue;
						}
						if (c.Tile.Box.HasValue && !c.Tile.Box.Value.Intersects(area))
						{
							continue;
						}
						Keep(best, c, keyRx);
					}
					url = NextLink(root);
				}
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than " + maxPages.ToString(CultureInfo.InvariantCulture) + " pages of results; choose a smaller area"));
		}
		List<TileRef> tiles = best.Values.Select(c => c.Tile).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
		return new TileSelection(p, area, tiles, warnings, f.Requests, truncated, "", p.KeyRequired);
	}

	public static async Task<TileSelection> SelectStaticAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		int maxCollections = Int(p, "maxCollections", 300);
		int maxItems = Int(p, "maxItems", 400);
		Regex assetFilter = Filter(p);
		Regex collFilter = string.IsNullOrEmpty(p.Param("collectionFilter")) ? null : new Regex(p.Param("collectionFilter"), Ro | RegexOptions.CultureInvariant);
		Regex keyRx = KeyRegex(p);
		Dictionary<string, Candidate> best = new Dictionary<string, Candidate>(StringComparer.Ordinal);
		bool truncated = false;
		string rootUrl = p.Endpoint;
		string rootBody = await f.GetAsync(rootUrl, p.Id, ct).ConfigureAwait(false);
		List<string> children = new List<string>();
		using (JsonDocument rootDoc = ParseJson(rootBody, p))
		{
			foreach (string href in Links(rootDoc.RootElement, "child"))
			{
				string abs = Resolve(rootUrl, href);
				if (collFilter == null || collFilter.IsMatch(abs))
				{
					children.Add(abs);
				}
			}
		}
		int readCollections = 0;
		int readItems = 0;
		foreach (string collUrl in children)
		{
			if (readCollections >= maxCollections)
			{
				truncated = true;
				break;
			}
			readCollections++;
			string collBody = await f.GetAsync(collUrl, p.Id, ct).ConfigureAwait(false);
			List<string> itemUrls = new List<string>();
			using (JsonDocument cd = ParseJson(collBody, p))
			{
				GeoBox? ext = ExtentOf(cd.RootElement);
				if (ext.HasValue && !ext.Value.Intersects(area))
				{
					continue;
				}
				foreach (string href in Links(cd.RootElement, "item"))
				{
					itemUrls.Add(Resolve(collUrl, href));
				}
			}
			foreach (string itemUrl in itemUrls)
			{
				if (readItems >= maxItems)
				{
					truncated = true;
					break;
				}
				readItems++;
				string itemBody = await f.GetAsync(itemUrl, p.Id, ct).ConfigureAwait(false);
				using (JsonDocument idoc = ParseJson(itemBody, p))
				{
					Candidate c = ReadItem(idoc.RootElement, p, kind, assetFilter, itemUrl);
					if (c == null || (c.Tile.Box.HasValue && !c.Tile.Box.Value.Intersects(area)))
					{
						continue;
					}
					Keep(best, c, keyRx);
				}
			}
			if (truncated)
			{
				break;
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "the catalogue is large; only part of it was read (" + readCollections.ToString(CultureInfo.InvariantCulture) + " collections, " + readItems.ToString(CultureInfo.InvariantCulture) + " items). Choose a smaller area or search again, answers are kept"));
		}
		List<TileRef> tiles = best.Values.Select(c => c.Tile).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
		return new TileSelection(p, area, tiles, warnings, f.Requests, truncated);
	}

	// ------------------------------------------------------------------ item reading

	private sealed class Candidate
	{
		public TileRef Tile;
		public string Date;
		public string Key;
	}

	private static void Keep(Dictionary<string, Candidate> best, Candidate c, Regex keyRx)
	{
		string key = c.Key;
		Candidate old;
		if (!best.TryGetValue(key, out old) || string.CompareOrdinal(c.Date, old.Date) > 0)
		{
			best[key] = c;
		}
	}

	private static Candidate ReadItem(JsonElement feat, Provider p, ProviderKind kind, Regex assetFilter, string itemUrl)
	{
		if (feat.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		string id = Str(feat, "id");
		JsonElement assets;
		if (id.Length == 0 || !feat.TryGetProperty("assets", out assets) || assets.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		JsonElement props;
		string date = "";
		if (feat.TryGetProperty("properties", out props) && props.ValueKind == JsonValueKind.Object)
		{
			date = Str(props, "datetime");
			if (date.Length == 0)
			{
				date = Str(props, "start_datetime");
			}
		}
		GeoBox? box = null;
		JsonElement bb;
		if (feat.TryGetProperty("bbox", out bb) && bb.ValueKind == JsonValueKind.Array)
		{
			List<double> v = bb.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => e.GetDouble()).ToList();
			if (v.Count >= 4)
			{
				double w = v[0];
				double s = v[1];
				double e2 = v.Count >= 6 ? v[3] : v[2];
				double n = v.Count >= 6 ? v[4] : v[3];
				try
				{
					box = new GeoBox(w, s, e2, n);
				}
				catch (ArgumentException)
				{
				}
			}
		}
		List<KeyValuePair<string, JsonElement>> list = assets.EnumerateObject().Select(a => new KeyValuePair<string, JsonElement>(a.Name, a.Value)).OrderBy(a => a.Key, StringComparer.Ordinal).ToList();
		foreach (KeyValuePair<string, JsonElement> a in list)
		{
			string href = Str(a.Value, "href");
			if (href.Length == 0)
			{
				continue;
			}
			if (assetFilter != null && !assetFilter.IsMatch(href) && !assetFilter.IsMatch(a.Key))
			{
				continue;
			}
			string abs = itemUrl != null ? Resolve(itemUrl, href) : href;
			string sha = Sha256Of(a.Value);
			long size = -1;
			JsonElement sz;
			if (a.Value.TryGetProperty("file:size", out sz) && sz.ValueKind == JsonValueKind.Number)
			{
				size = sz.GetInt64();
			}
			string crs = "";
			JsonElement ep;
			if (a.Value.TryGetProperty("proj:epsg", out ep) && ep.ValueKind == JsonValueKind.Number)
			{
				crs = "EPSG:" + ep.GetInt64().ToString(CultureInfo.InvariantCulture);
			}
			Candidate c = new Candidate
			{
				Tile = new TileRef(id, abs, p.Id, kind, box, size, sha, date.Length >= 10 ? date.Substring(0, 10) : date, crs),
				Date = date,
				Key = TileKey(p, id)
			};
			return c;
		}
		return null;
	}

	private static string TileKey(Provider p, string id)
	{
		string rx = p.Param("tileKey");
		if (rx.Length > 0)
		{
			Match m = Regex.Match(id, rx, Ro | RegexOptions.CultureInvariant);
			if (m.Success)
			{
				return m.Groups.Count > 1 ? m.Groups[1].Value : m.Value;
			}
		}
		return id;
	}

	/// <summary>SHA-256 from a STAC checksum (multihash 1220..., or plain 64 hex characters), as lower-case hex; "" when absent or another algorithm.</summary>
	internal static string Sha256Of(JsonElement asset)
	{
		foreach (string name in new[] { "checksum:multihash", "file:checksum" })
		{
			string v = Str(asset, name);
			if (v.Length == 68 && v.StartsWith("1220", StringComparison.OrdinalIgnoreCase) && IsHex(v))
			{
				return v.Substring(4).ToLowerInvariant();
			}
		}
		return "";
	}

	private static bool IsHex(string s)
	{
		foreach (char c in s)
		{
			if (!Uri.IsHexDigit(c))
			{
				return false;
			}
		}
		return true;
	}

	// ------------------------------------------------------------------ helpers

	internal static JsonDocument ParseJson(string body, Provider p)
	{
		try
		{
			return JsonDocument.Parse(body);
		}
		catch (JsonException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the answer is not valid JSON (" + ex.Message + ")"));
		}
	}

	private static string NextLink(JsonElement root)
	{
		JsonElement links;
		if (!root.TryGetProperty("links", out links) || links.ValueKind != JsonValueKind.Array)
		{
			return null;
		}
		foreach (JsonElement l in links.EnumerateArray())
		{
			if (Str(l, "rel") == "next")
			{
				string method = Str(l, "method");
				if (method.Length > 0 && !method.Equals("GET", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string href = Str(l, "href");
				if (href.Length > 0)
				{
					return href;
				}
			}
		}
		return null;
	}

	private static IEnumerable<string> Links(JsonElement root, string rel)
	{
		JsonElement links;
		if (!root.TryGetProperty("links", out links) || links.ValueKind != JsonValueKind.Array)
		{
			yield break;
		}
		foreach (JsonElement l in links.EnumerateArray())
		{
			if (Str(l, "rel") == rel)
			{
				string href = Str(l, "href");
				if (href.Length > 0)
				{
					yield return href;
				}
			}
		}
	}

	private static GeoBox? ExtentOf(JsonElement coll)
	{
		JsonElement ext;
		JsonElement sp;
		JsonElement bb;
		if (coll.TryGetProperty("extent", out ext) && ext.ValueKind == JsonValueKind.Object && ext.TryGetProperty("spatial", out sp) && sp.TryGetProperty("bbox", out bb) && bb.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement b in bb.EnumerateArray())
			{
				if (b.ValueKind == JsonValueKind.Array)
				{
					List<double> v = b.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => e.GetDouble()).ToList();
					if (v.Count >= 4)
					{
						try
						{
							return new GeoBox(v[0], v[1], v.Count >= 6 ? v[3] : v[2], v.Count >= 6 ? v[4] : v[3]);
						}
						catch (ArgumentException)
						{
						}
					}
				}
			}
		}
		return null;
	}

	/// <summary>Resolves a possibly relative link against the address of the document that contains it.</summary>
	internal static string Resolve(string baseUrl, string href)
	{
		Uri b;
		Uri r;
		if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out b))
		{
			return href;
		}
		if (Uri.TryCreate(b, href, out r))
		{
			return r.AbsoluteUri;
		}
		return href;
	}

	private static Regex Filter(Provider p)
	{
		string rx = p.Param("assetFilter");
		return rx.Length == 0 ? null : new Regex(rx, Ro | RegexOptions.CultureInvariant);
	}

	private static Regex KeyRegex(Provider p)
	{
		string rx = p.Param("tileKey");
		return rx.Length == 0 ? null : new Regex(rx, Ro | RegexOptions.CultureInvariant);
	}

	private static int Int(Provider p, string key, int fallback)
	{
		int v;
		return int.TryParse(p.Param(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}

	internal static string Str(JsonElement e, string name)
	{
		JsonElement v;
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.String)
		{
			return v.GetString() ?? "";
		}
		return "";
	}
}
