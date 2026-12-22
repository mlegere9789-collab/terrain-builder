using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Providers that publish a list of their tiles: directory listings, bucket listings, GeoJSON outlines, WFS indexes and the USGS products API.</summary>
internal static class IndexSelectors
{
	private const RegexOptions Ro = RegexOptions.CultureInvariant;

	public static async Task<TileSelection> IndexAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		string format = p.Param("indexFormat");
		switch (format)
		{
		case "opengeodata-xml":
			return await DirectoryXmlAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		case "s3-list":
			return await S3ListAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		case "geojson-polygons":
			return await GeoJsonPolygonsAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		case "wfs-geojson":
			return await WfsTilesAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		case "wfs-features":
			return WfsFeatureRequest(p, area, kind, warnings, f);
		case "atom-inspire":
			return await AtomAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		case "arcgis-features":
			return await ArcGisFeaturesAsync(p, area, kind, warnings, f, ct).ConfigureAwait(false);
		default:
			throw new TerraException(AnyPlaceMessages.E1045(p.Id, "unknown index format '" + format + "' in the provider record"));
		}
	}

	// ------------------------------------------------------------------ INSPIRE download service feeds (ATOM)

	/// <summary>One link of an ATOM download feed: a file to download, or another feed to read.</summary>
	internal sealed class AtomLink
	{
		public string Href = "";
		public string Title = "";
		public string Type = "";
		public string Rel = "";
		public long Length = -1;
		public GeoBox? Box;
		public string Updated = "";

		public bool IsFeed => Type.IndexOf("atom+xml", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static readonly System.Xml.Linq.XNamespace AtomNs = "http://www.w3.org/2005/Atom";
	private static readonly System.Xml.Linq.XNamespace GeoRssNs = "http://www.georss.org/georss";

	/// <summary>
	/// Reads the links of an INSPIRE download service feed (https://inspire.ec.europa.eu, "Technical Guidance for INSPIRE Download Services", ATOM). Each entry may carry a footprint as georss:box (south west north east),
	/// georss:polygon (latitude longitude pairs) or, as some servers do, a bbox attribute "west south east north" on the link itself; the footprint of the link wins over that of the entry.
	/// </summary>
	internal static List<AtomLink> ParseAtom(string xml, Provider p)
	{
		List<AtomLink> list = new List<AtomLink>();
		System.Xml.Linq.XDocument doc;
		try
		{
			XmlReaderSettings s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
			using (XmlReader r = XmlReader.Create(new System.IO.StringReader(xml), s))
			{
				doc = System.Xml.Linq.XDocument.Load(r);
			}
		}
		catch (XmlException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the download feed is not valid XML (" + ex.Message + ")"));
		}
		foreach (System.Xml.Linq.XElement entry in doc.Descendants(AtomNs + "entry"))
		{
			GeoBox? entryBox = AtomBox(entry);
			string updated = (string)entry.Element(AtomNs + "updated") ?? "";
			foreach (System.Xml.Linq.XElement link in entry.Elements(AtomNs + "link"))
			{
				string href = (string)link.Attribute("href") ?? "";
				string rel = (string)link.Attribute("rel") ?? "alternate";
				if (href.Length == 0 || !(rel == "alternate" || rel == "section" || rel == "enclosure" || rel == "related"))
				{
					continue;
				}
				string type = (string)link.Attribute("type") ?? "";
				if (type.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0 && type.IndexOf("atom", StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}
				long length;
				if (!long.TryParse((string)link.Attribute("length") ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out length))
				{
					length = -1;
				}
				GeoBox? box = entryBox;
				string bb = (string)link.Attribute("bbox") ?? "";
				if (bb.Length > 0)
				{
					string[] n = bb.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
					double w, so, e, no;
					if (n.Length == 4 && double.TryParse(n[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w) && double.TryParse(n[1], NumberStyles.Float, CultureInfo.InvariantCulture, out so) && double.TryParse(n[2], NumberStyles.Float, CultureInfo.InvariantCulture, out e) && double.TryParse(n[3], NumberStyles.Float, CultureInfo.InvariantCulture, out no))
					{
						box = new GeoBox(w, so, e, no);
					}
				}
				list.Add(new AtomLink { Href = href, Title = (string)link.Attribute("title") ?? (string)entry.Element(AtomNs + "title") ?? "", Type = type, Rel = rel, Length = length, Box = box, Updated = updated });
			}
		}
		return list;
	}

	private static GeoBox? AtomBox(System.Xml.Linq.XElement entry)
	{
		string box = (string)entry.Element(GeoRssNs + "box") ?? "";
		string poly = (string)entry.Element(GeoRssNs + "polygon") ?? "";
		List<double> n = new List<double>();
		foreach (string t in (box.Length > 0 ? box : poly).Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
		{
			double v;
			if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
			{
				return null;
			}
			n.Add(v);
		}
		if (n.Count < 4 || n.Count % 2 != 0)
		{
			return null;
		}
		// georss lists latitude then longitude
		double minLat = double.MaxValue, maxLat = double.MinValue, minLon = double.MaxValue, maxLon = double.MinValue;
		for (int i = 0; i < n.Count; i += 2)
		{
			minLat = Math.Min(minLat, n[i]);
			maxLat = Math.Max(maxLat, n[i]);
			minLon = Math.Min(minLon, n[i + 1]);
			maxLon = Math.Max(maxLon, n[i + 1]);
		}
		return new GeoBox(minLon, minLat, maxLon, maxLat);
	}

	private static async Task<TileSelection> AtomAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		int maxDepth = (int)Dbl(p, "maxDepth", 2);
		Regex only = p.Param("fileMatch").Length > 0 ? new Regex(p.Param("fileMatch"), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase) : null;
		Dictionary<string, TileRef> found = new Dictionary<string, TileRef>(StringComparer.Ordinal);
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		int noBox = 0;
		await AtomWalkAsync(p, p.Endpoint, 1, maxDepth, area, kind, only, found, seen, f, ct, () => noBox++).ConfigureAwait(false);
		if (noBox > 0)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, noBox.ToString(CultureInfo.InvariantCulture) + " entries of the feed state no footprint: they are listed unfiltered, check them against the area"));
		}
		return new TileSelection(p, area, found.Values.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(), warnings, f.Requests, false);
	}

	private static async Task AtomWalkAsync(Provider p, string feedUrl, int depth, int maxDepth, GeoBox area, ProviderKind kind, Regex only, Dictionary<string, TileRef> found, HashSet<string> seen, Fetcher f, CancellationToken ct, Action noBox)
	{
		if (!seen.Add(feedUrl))
		{
			return;
		}
		string body = await f.GetAsync(feedUrl, p.Id, ct).ConfigureAwait(false);
		foreach (AtomLink l in ParseAtom(body, p))
		{
			if (l.Box.HasValue && !l.Box.Value.Intersects(area))
			{
				continue;
			}
			string url = l.Href;
			if (!l.Box.HasValue && !l.IsFeed)
			{
				noBox();
			}
			if (l.IsFeed)
			{
				if (depth < maxDepth)
				{
					await AtomWalkAsync(p, url, depth + 1, maxDepth, area, kind, only, found, seen, f, ct, noBox).ConfigureAwait(false);
				}
				continue;
			}
			if (only != null && !only.IsMatch(url))
			{
				continue;
			}
			string name = url;
			int q = name.IndexOfAny(new[] { '?', '#' });
			if (q >= 0)
			{
				name = name.Substring(0, q);
			}
			name = name.Substring(name.LastIndexOf('/') + 1);
			string id = name.Length == 0 ? l.Title : name;
			if (!found.ContainsKey(id))
			{
				found[id] = new TileRef(id, url, p.Id, kind, l.Box, l.Length, "", l.Updated.Length >= 10 ? l.Updated.Substring(0, 10) : l.Updated, p.Param("tileCrs", p.Crs));
			}
		}
	}

	// ------------------------------------------------------------------ directory listing (NRW open geodata)

	/// <summary>Reads &lt;file name=".." size=".."/&gt; entries from an open-geodata directory index.</summary>
	internal static List<(string Name, long Size)> ParseDirectoryXml(string xml, Provider p)
	{
		List<(string, long)> list = new List<(string, long)>();
		XmlReaderSettings s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
		try
		{
			using (XmlReader r = XmlReader.Create(new System.IO.StringReader(xml), s))
			{
				while (r.Read())
				{
					if (r.NodeType == XmlNodeType.Element && r.LocalName == "file")
					{
						string name = r.GetAttribute("name") ?? "";
						long size;
						if (!long.TryParse(r.GetAttribute("size") ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out size))
						{
							size = -1;
						}
						if (name.Length > 0)
						{
							list.Add((name, size));
						}
					}
				}
			}
		}
		catch (XmlException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the directory index is not valid XML (" + ex.Message + ")"));
		}
		return list;
	}

	private static async Task<TileSelection> DirectoryXmlAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		string body = await f.GetAsync(p.Endpoint, p.Id, ct).ConfigureAwait(false);
		List<(string Name, long Size)> files = ParseDirectoryXml(body, p);
		Regex rx = NameRegex(p);
		return FilterByName(p, area, kind, warnings, f.Requests, files.Select(x => (x.Name, x.Size, p.Endpoint.TrimEnd('/') + "/" + x.Name)), rx);
	}

	/// <summary>Turns file names that carry their tile coordinates into tiles inside the area, keeping the newest year of each tile.</summary>
	internal static TileSelection FilterByName(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, int requests, IEnumerable<(string Name, long Size, string Url)> entries, Regex rx)
	{
		double tile = Dbl(p, "tileSizeM", 1000.0);
		bool nw = p.Param("anchor", "sw").StartsWith("n", StringComparison.OrdinalIgnoreCase);
		double unit = p.Param("unit", "m") == "km" ? 1000.0 : 1.0;
		string crs = p.Param("tileCrs", p.Crs);
		bool osGrid = p.Param("gridRef") == "os";
		Projector proj = new Projector(crs);
		List<double[]> boxes = proj.BoxesOf(area);
		Dictionary<string, (TileRef Tile, string Year)> best = new Dictionary<string, (TileRef, string)>(StringComparer.Ordinal);
		foreach ((string name, long size, string url) in entries)
		{
			Match m = rx.Match(name);
			if (!m.Success)
			{
				continue;
			}
			double x;
			double y;
			double w;
			double h;
			string key;
			if (osGrid)
			{
				try
				{
					(double gx, double gy, double gs) = OsGrid.Parse(m.Groups["grid"].Value);
					x = gx;
					y = gy;
					w = gs;
					h = gs;
					key = m.Groups["grid"].Value.ToUpperInvariant();
				}
				catch (FormatException)
				{
					continue;
				}
			}
			else
			{
				double ax = double.Parse(m.Groups["x"].Value, CultureInfo.InvariantCulture) * unit;
				double ay = double.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture) * unit;
				x = ax;
				y = nw ? ay - tile : ay;
				w = tile;
				h = tile;
				key = m.Groups["x"].Value + "_" + m.Groups["y"].Value;
			}
			bool hit = false;
			foreach (double[] b in boxes)
			{
				if (x < b[2] && x + w > b[0] && y < b[3] && y + h > b[1])
				{
					hit = true;
					break;
				}
			}
			if (!hit)
			{
				continue;
			}
			string year = m.Groups["year"].Success ? m.Groups["year"].Value : "";
			TileRef t = new TileRef(name, url, p.Id, kind, proj.FootprintOf(x, y, x + w, y + h), size, "", year, crs);
			(TileRef Tile, string Year) old;
			if (!best.TryGetValue(key, out old) || string.CompareOrdinal(year, old.Year) > 0)
			{
				best[key] = (t, year);
			}
		}
		List<TileRef> tiles = best.Values.Select(v => v.Tile).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
		return new TileSelection(p, area, tiles, warnings, requests, false);
	}

	// ------------------------------------------------------------------ S3 bucket listing (Scotland)

	internal static (List<(string Key, long Size)> Keys, string Next) ParseS3List(string xml, Provider p)
	{
		List<(string, long)> keys = new List<(string, long)>();
		string next = null;
		XmlReaderSettings s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
		try
		{
			using (XmlReader r = XmlReader.Create(new System.IO.StringReader(xml), s))
			{
				string key = null;
				while (!r.EOF)
				{
					if (r.NodeType != XmlNodeType.Element)
					{
						r.Read();
						continue;
					}
					switch (r.LocalName)
					{
					case "Key":
						key = r.ReadElementContentAsString();
						continue;
					case "Size":
						{
							long size = r.ReadElementContentAsLong();
							if (key != null)
							{
								keys.Add((key, size));
								key = null;
							}
							continue;
						}
					case "NextContinuationToken":
						next = r.ReadElementContentAsString();
						continue;
					default:
						r.Read();
						break;
					}
				}
			}
		}
		catch (XmlException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the bucket listing is not valid XML (" + ex.Message + ")"));
		}
		catch (FormatException ex)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the bucket listing has a bad number (" + ex.Message + ")"));
		}
		return (keys, next);
	}

	private static async Task<TileSelection> S3ListAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		string baseUrl = p.Param("urlBase", p.Endpoint);
		string prefix = p.Param("prefix");
		int maxPages = (int)Dbl(p, "maxPages", 30);
		List<(string Name, long Size, string Url)> entries = new List<(string, long, string)>();
		string token = null;
		bool truncated = false;
		for (int page = 0; ; page++)
		{
			if (page >= maxPages)
			{
				truncated = true;
				break;
			}
			string url = baseUrl.TrimEnd('/') + "/?list-type=2&prefix=" + Uri.EscapeDataString(prefix) + "&max-keys=1000" + (token != null ? "&continuation-token=" + Uri.EscapeDataString(token) : "");
			string body = await f.GetAsync(url, p.Id, ct).ConfigureAwait(false);
			(List<(string Key, long Size)> keys, string next) = ParseS3List(body, p);
			foreach ((string key, long size) in keys)
			{
				entries.Add((key, size, baseUrl.TrimEnd('/') + "/" + key));
			}
			if (next == null)
			{
				break;
			}
			token = next;
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "the bucket listing is longer than " + maxPages.ToString(CultureInfo.InvariantCulture) + " pages"));
		}
		TileSelection r = FilterByName(p, area, kind, warnings, f.Requests, entries, NameRegex(p));
		return new TileSelection(p, area, r.Tiles, warnings, f.Requests, truncated);
	}

	// ------------------------------------------------------------------ GeoJSON outlines (USGS 3DEP EPT projects)

	private static async Task<TileSelection> GeoJsonPolygonsAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		string body = await f.GetAsync(p.Endpoint, p.Id, ct).ConfigureAwait(false);
		return FromGeoJson(p, area, kind, warnings, body, f.Requests);
	}

	internal static TileSelection FromGeoJson(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, string body, int requests)
	{
		string nameField = p.Param("nameField", "name");
		string urlField = p.Param("urlField", "url");
		List<TileRef> tiles = new List<TileRef>();
		using (JsonDocument doc = StacSelector.ParseJson(body, p))
		{
			JsonElement feats;
			if (!doc.RootElement.TryGetProperty("features", out feats) || feats.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the answer is not a GeoJSON feature collection"));
			}
			foreach (JsonElement feat in feats.EnumerateArray())
			{
				JsonElement props;
				JsonElement geom;
				if (!feat.TryGetProperty("geometry", out geom) || geom.ValueKind != JsonValueKind.Object)
				{
					continue;
				}
				string name = "";
				string url = "";
				long size = -1;
				if (feat.TryGetProperty("properties", out props) && props.ValueKind == JsonValueKind.Object)
				{
					name = StacSelector.Str(props, nameField);
					url = StacSelector.Str(props, urlField);
					JsonElement cnt;
					if (props.TryGetProperty("count", out cnt) && cnt.ValueKind == JsonValueKind.Number)
					{
						size = -1;
					}
				}
				GeoBox? fb;
				if (!GeoJsonGeometry.Intersects(geom, area, out fb))
				{
					continue;
				}
				if (name.Length == 0)
				{
					name = url;
				}
				tiles.Add(new TileRef(name, url, p.Id, kind, fb, size, "", "", p.Param("tileCrs", p.Crs)));
			}
		}
		tiles = tiles.OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
		return new TileSelection(p, area, tiles, warnings, requests, false);
	}

	// ------------------------------------------------------------------ ArcGIS REST feature layer used as a tile index (state tile indexes)

	/// <summary>
	/// The address that asks an ArcGIS REST feature layer for the tiles that touch a box (longitude/latitude): GeoJSON features with geometry, only the name and address fields.
	/// The endpoint of the record is the layer (".../FeatureServer/0"); params: nameField, urlField (a field with the address of the file), pageSize (the layer's maximum record count, 1000 by default).
	/// </summary>
	internal static string ArcGisQueryUrl(Provider p, GeoBox part, int offset)
	{
		string nameField = p.Param("nameField", "name");
		string urlField = p.Param("urlField", "url");
		int pageSize = (int)Dbl(p, "pageSize", 1000);
		string fields = nameField == urlField ? nameField : nameField + "," + urlField;
		return p.Endpoint.TrimEnd('/') + "/query?where=" + Uri.EscapeDataString(p.Param("where", "1=1")) + "&geometry=" + Num7(part.West) + "," + Num7(part.South) + "," + Num7(part.East) + "," + Num7(part.North)
			+ "&geometryType=esriGeometryEnvelope&inSR=4326&spatialRel=esriSpatialRelIntersects&outFields=" + Uri.EscapeDataString(fields) + "&outSR=4326&returnGeometry=true&f=geojson&resultOffset="
			+ offset.ToString(CultureInfo.InvariantCulture) + "&resultRecordCount=" + pageSize.ToString(CultureInfo.InvariantCulture);
	}

	private static async Task<TileSelection> ArcGisFeaturesAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		int pageSize = (int)Dbl(p, "pageSize", 1000);
		Dictionary<string, TileRef> found = new Dictionary<string, TileRef>(StringComparer.Ordinal);
		bool truncated = false;
		foreach (GeoBox part in area.Parts())
		{
			int offset = 0;
			for (int page = 0; page < 20; page++)
			{
				string body = await f.GetAsync(ArcGisQueryUrl(p, part, offset), p.Id, ct).ConfigureAwait(false);
				TileSelection one = FromGeoJson(p, part, kind, new List<Msg>(), body, f.Requests);
				foreach (TileRef t in one.Tiles)
				{
					if (t.Url.Length > 0 && !found.ContainsKey(t.Id))
					{
						found[t.Id] = t;
					}
				}
				int raw = CountFeatures(body);
				if (raw < pageSize)
				{
					break;
				}
				offset += raw;
				if (page == 19)
				{
					truncated = true;
				}
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than 20000 tiles for this area; choose a smaller area"));
		}
		return new TileSelection(p, area, found.Values.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(), warnings, f.Requests, truncated);
	}

	private static int CountFeatures(string body)
	{
		using (JsonDocument doc = JsonDocument.Parse(body))
		{
			JsonElement feats;
			return doc.RootElement.TryGetProperty("features", out feats) && feats.ValueKind == JsonValueKind.Array ? feats.GetArrayLength() : 0;
		}
	}

	// ------------------------------------------------------------------ WFS tile index (IGN LiDAR HD)

	internal static string WfsUrl(Provider p, double[] box, int start, string typeNames)
	{
		string srs = p.Param("srs", p.Crs);
		int count = (int)Dbl(p, "pageSize", 500);
		string bbox = string.Join(",", box.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))) + "," + srs;
		return p.Endpoint + "?SERVICE=WFS&VERSION=2.0.0&REQUEST=GetFeature&TYPENAMES=" + Uri.EscapeDataString(typeNames) + "&OUTPUTFORMAT=application%2Fjson&SRSNAME=" + Uri.EscapeDataString(srs)
			+ "&BBOX=" + Uri.EscapeDataString(bbox).Replace("%2C", ",") + "&COUNT=" + count.ToString(CultureInfo.InvariantCulture) + "&STARTINDEX=" + start.ToString(CultureInfo.InvariantCulture);
	}

	private static async Task<TileSelection> WfsTilesAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		string layer = p.Param("layer");
		string urlField = p.Param("urlField", "url");
		string nameField = p.Param("nameField", "name");
		int pageSize = (int)Dbl(p, "pageSize", 500);
		string srs = p.Param("srs", p.Crs);
		Projector proj = new Projector(srs);
		Dictionary<string, TileRef> found = new Dictionary<string, TileRef>(StringComparer.Ordinal);
		bool truncated = false;
		foreach (double[] b in proj.BoxesOf(area))
		{
			int start = 0;
			for (int page = 0; page < 200; page++)
			{
				string body = await f.GetAsync(WfsUrl(p, b, start, layer), p.Id, ct).ConfigureAwait(false);
				int raw = 0;
				using (JsonDocument doc = StacSelector.ParseJson(body, p))
				{
					JsonElement feats;
					if (!doc.RootElement.TryGetProperty("features", out feats) || feats.ValueKind != JsonValueKind.Array)
					{
						throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the answer is not a GeoJSON feature collection"));
					}
					foreach (JsonElement feat in feats.EnumerateArray())
					{
						raw++;
						JsonElement props;
						if (!feat.TryGetProperty("properties", out props) || props.ValueKind != JsonValueKind.Object)
						{
							continue;
						}
						string url = StacSelector.Str(props, urlField);
						string name = StacSelector.Str(props, nameField);
						if (url.Length == 0)
						{
							continue;
						}
						if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
						{
							Uri u;
							if (Uri.TryCreate(url, UriKind.Absolute, out u) && p.Param("upgradeHttpHosts").Split(';').Contains(u.Host))
							{
								url = "https://" + url.Substring(7);
							}
						}
						if (name.Length == 0)
						{
							name = url;
						}
						if (!found.ContainsKey(name))
						{
							found[name] = new TileRef(name, url, p.Id, kind, null, -1, "", "", srs);
						}
					}
				}
				if (raw < pageSize)
				{
					break;
				}
				start += raw;
				if (page == 199)
				{
					truncated = true;
				}
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "the tile index has more than 100000 entries for this area"));
		}
		return new TileSelection(p, area, found.Values.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(), warnings, f.Requests, truncated);
	}

	private static TileSelection WfsFeatureRequest(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f)
	{
		string layer = p.Param("layer");
		string srs = p.Param("srs", p.Crs);
		Projector proj = new Projector(srs);
		List<TileRef> list = new List<TileRef>();
		int i = 0;
		foreach (double[] b in proj.BoxesOf(area))
		{
			i++;
			list.Add(new TileRef(layer + (i > 1 ? "_part" + i.ToString(CultureInfo.InvariantCulture) : ""), WfsUrl(p, b, 0, layer), p.Id, kind, proj.FootprintOf(b[0], b[1], b[2], b[3]), -1, "", "", srs));
		}
		return new TileSelection(p, area, list, warnings, 0, false);
	}

	// ------------------------------------------------------------------ USGS National Map products

	internal static List<TileRef> ParseTnm(string json, Provider p, ProviderKind kind, out int total)
	{
		List<TileRef> list = new List<TileRef>();
		total = 0;
		using (JsonDocument doc = StacSelector.ParseJson(json, p))
		{
			JsonElement items;
			JsonElement t;
			if (doc.RootElement.TryGetProperty("total", out t) && t.ValueKind == JsonValueKind.Number)
			{
				total = t.GetInt32();
			}
			if (!doc.RootElement.TryGetProperty("items", out items) || items.ValueKind != JsonValueKind.Array)
			{
				throw new TerraException(AnyPlaceMessages.E1045(p.Name, "the answer has no list of products"));
			}
			foreach (JsonElement it in items.EnumerateArray())
			{
				string url = StacSelector.Str(it, "downloadURL");
				if (url.Length == 0)
				{
					continue;
				}
				string title = StacSelector.Str(it, "title");
				long size = -1;
				JsonElement sz;
				if (it.TryGetProperty("sizeInBytes", out sz) && sz.ValueKind == JsonValueKind.Number)
				{
					size = sz.GetInt64();
				}
				GeoBox? box = null;
				JsonElement bb;
				if (it.TryGetProperty("boundingBox", out bb) && bb.ValueKind == JsonValueKind.Object)
				{
					double w;
					double s;
					double e;
					double n;
					if (Num(bb, "minX", out w) && Num(bb, "minY", out s) && Num(bb, "maxX", out e) && Num(bb, "maxY", out n))
					{
						try
						{
							box = new GeoBox(w, s, e, n);
						}
						catch (ArgumentException)
						{
						}
					}
				}
				string date = StacSelector.Str(it, "publicationDate");
				string id = url.Substring(url.LastIndexOf('/') + 1);
				list.Add(new TileRef(id.Length > 0 ? id : title, url, p.Id, kind, box, size, "", date, ""));
			}
		}
		return list;
	}

	private static bool Num(JsonElement e, string name, out double v)
	{
		JsonElement x;
		v = 0;
		if (e.TryGetProperty(name, out x) && x.ValueKind == JsonValueKind.Number)
		{
			v = x.GetDouble();
			return true;
		}
		return false;
	}

	public static async Task<TileSelection> TnmAsync(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, Fetcher f, CancellationToken ct)
	{
		int max = (int)Dbl(p, "max", 100);
		Dictionary<string, TileRef> found = new Dictionary<string, TileRef>(StringComparer.Ordinal);
		bool truncated = false;
		foreach (GeoBox part in area.Parts())
		{
			int offset = 0;
			for (int page = 0; page < 20; page++)
			{
				string url = p.Endpoint + "?datasets=" + Uri.EscapeDataString(p.Param("dataset")) + "&bbox=" + Num7(part.West) + "," + Num7(part.South) + "," + Num7(part.East) + "," + Num7(part.North)
					+ "&prodFormats=" + Uri.EscapeDataString(p.Param("format", "GeoTIFF")) + "&max=" + max.ToString(CultureInfo.InvariantCulture) + "&offset=" + offset.ToString(CultureInfo.InvariantCulture);
				string body = await f.GetAsync(url, p.Id, ct).ConfigureAwait(false);
				int total;
				List<TileRef> got = ParseTnm(body, p, kind, out total);
				foreach (TileRef t in got)
				{
					if (!found.ContainsKey(t.Id))
					{
						found[t.Id] = t;
					}
				}
				offset += max;
				if (offset >= total || got.Count == 0)
				{
					break;
				}
				if (page == 19)
				{
					truncated = true;
				}
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than 2000 products for this area; choose a smaller area"));
		}
		return new TileSelection(p, area, found.Values.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(), warnings, f.Requests, truncated);
	}

	private static string Num7(double v)
	{
		return v.ToString("0.#######", CultureInfo.InvariantCulture);
	}

	private static Regex NameRegex(Provider p)
	{
		string rx = p.Param("nameRegex");
		if (rx.Length == 0)
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Id, "the file name pattern is missing in the provider record"));
		}
		return new Regex(rx, Ro | RegexOptions.CultureInvariant);
	}

	private static double Dbl(Provider p, string key, double fallback)
	{
		double v;
		return double.TryParse(p.Param(key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}
}
