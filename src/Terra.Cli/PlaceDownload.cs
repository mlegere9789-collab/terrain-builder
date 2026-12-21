using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;

/// <summary>
/// `terra download` and `terra imagery` for any place: the box is read in the coordinate system the person names (there is no default), the PLACE decides the provider (the registry, or --provider), and the
/// provider's own coordinate system and service are used for the request. Nothing here is specific to a country.
/// </summary>
internal static class PlaceDownload
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string Opt(string[] a, string name, string def)
	{
		for (int i = 0; i < a.Length - 1; i++)
		{
			if (a[i] == name)
			{
				return a[i + 1];
			}
		}
		return def;
	}

	private static bool Flag(string[] a, string name)
	{
		return a.Contains(name);
	}

	/// <summary>The kind of data a product name asks for (pointcloud: lidar; mnt, mns, mnh, dem: elevation; imagery).</summary>
	public static ProviderKind KindOf(string product)
	{
		switch ((product ?? "").ToLowerInvariant())
		{
		case "mnt":
		case "mns":
		case "mnh":
		case "dem":
		case "elevation":
			return ProviderKind.Dem;
		case "imagery":
			return ProviderKind.Imagery;
		case "buildings":
			return ProviderKind.Buildings;
		default:
			return ProviderKind.Lidar;
		}
	}

	/// <summary>
	/// The box in longitude and latitude. <paramref name="crs"/> is required: "4326" (or EPSG:4326, wgs84) reads the numbers as west, south, east, north in degrees; any other system is read through the coordinate-system library.
	/// Null with the message when the system is empty or unknown.
	/// </summary>
	public static GeoBox? BoxOf(string crs, double[] n, out string problem)
	{
		problem = null;
		if (string.IsNullOrWhiteSpace(crs))
		{
			problem = Localization.T("cli.err.crsrequired");
			return null;
		}
		string c = crs.Trim();
		if (c == "4326" || c.Equals("EPSG:4326", StringComparison.OrdinalIgnoreCase) || c.Equals("wgs84", StringComparison.OrdinalIgnoreCase))
		{
			return new GeoBox(Math.Min(n[0], n[2]), Math.Min(n[1], n[3]), Math.Max(n[0], n[2]), Math.Max(n[1], n[3]));
		}
		if (c.All(char.IsDigit))
		{
			c = "EPSG:" + c;
		}
		try
		{
			var corners = new[] { (n[0], n[1]), (n[2], n[1]), (n[0], n[3]), (n[2], n[3]) };
			var lonlat = corners.Select(p => ModelCrs.ToLonLat(c, p.Item1, p.Item2)).ToList();
			return new GeoBox(lonlat.Min(p => p.Lon), lonlat.Min(p => p.Lat), lonlat.Max(p => p.Lon), lonlat.Max(p => p.Lat));
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is TerraException)
		{
			problem = Localization.F("cli.err.crsunknown", crs, ex.Message);
			return null;
		}
	}

	/// <summary>The provider that serves the box for the kind: the one named by --provider, otherwise the first of the registry for the place (country providers before world ones); null with the reason when none.</summary>
	public static Provider Choose(string[] a, GeoBox box, ProviderKind kind, out string problem)
	{
		problem = null;
		string id = Opt(a, "--provider", "");
		if (id.Length > 0)
		{
			Provider p = ProviderRegistry.ById(id);
			if (p == null || !p.Supplies(kind))
			{
				problem = Localization.F("cli.download.badprovider", id);
				return null;
			}
			return p;
		}
		Provider first = ProviderRegistry.For(box, kind).FirstOrDefault();
		if (first == null)
		{
			problem = Localization.F("cli.download.noprovider", box.CenterLon.ToString("0.####", Inv), box.CenterLat.ToString("0.####", Inv));
		}
		return first;
	}

	/// <summary>True for the providers that the IGN-specific downloader serves (its own service, resumable downloads, checksums).</summary>
	public static bool IsIgnService(Provider p)
	{
		return p.Id.StartsWith("fr-ign-", StringComparison.Ordinal) && (p.AccessKind == AccessKind.Index || p.AccessKind == AccessKind.Wcs);
	}

	/// <summary>
	/// Lists (and with --out downloads) the tiles of any registered provider for the box: the same selection and download as `terra tiles`, with the box given in the coordinate system of the person.
	/// </summary>
	public static int Generic(string[] a, Provider p, GeoBox box, ProviderKind kind)
	{
		bool online = Flag(a, "--online");
		NetworkGate.SetOnlineDataSource(() => online);
		Console.WriteLine(Localization.F("cli.download.provider", p.Id, p.Name, string.Join(",", p.Crs.Split(' '))));
		TileSelection sel;
		using (HttpClientGet http = new HttpClientGet(null, ProviderHosts.RedirectAllowed))
		{
			SelectionContext ctx = new SelectionContext { OnlineAllowed = online, Http = http, CacheDir = Opt(a, "--cache", "") };
			sel = TileSelector.SelectAsync(p, box, ctx, default(System.Threading.CancellationToken), kind).GetAwaiter().GetResult();
		}
		foreach (Msg w in sel.Warnings)
		{
			Console.WriteLine(w.ToString());
		}
		Console.WriteLine(PlaceWorkflow.DescribeSelection(sel, Localization.French));
		foreach (TileRef t in sel.Tiles)
		{
			Console.WriteLine(t.Id + "  " + (t.SizeBytes >= 0 ? t.SizeBytes.ToString(Inv) + " bytes" : "size unknown") + "  " + t.Url);
		}
		string outDir = Opt(a, "--out", "");
		if (Flag(a, "--list") || outDir.Length == 0 || sel.Tiles.Count == 0)
		{
			if (sel.Tiles.Count == 0 && !string.IsNullOrEmpty(sel.PortalUrl))
			{
				Console.WriteLine(Localization.F("cli.download.pageonly", sel.PortalUrl));
			}
			return 0;
		}
		if (!online)
		{
			Console.WriteLine(AnyPlaceMessages.W1044("").ToString());
			return 2;
		}
		IReadOnlyList<DownloadOutcome> r;
		using (HttpBlobGet blob = new HttpBlobGet())
		{
			r = TileDownloader.DownloadAsync(sel.Tiles, new DownloadSettings { OnlineAllowed = online, Http = blob, Folder = outDir, OnProgress = pr => Console.Error.Write("\r" + pr.Index.ToString(Inv) + "/" + pr.Count.ToString(Inv) + " " + pr.File + "   ") }).GetAwaiter().GetResult();
		}
		Console.Error.WriteLine();
		foreach (DownloadOutcome o in r)
		{
			Console.WriteLine(o.State.ToString().PadRight(12) + " " + TileDownloader.StoreName(o.Tile) + (o.Sha256.Length > 0 ? "  sha256 " + o.Sha256 : "") + (o.Problem != null ? "  " + o.Problem : ""));
		}
		Console.WriteLine(Localization.F("cli.download.credit", p.Credit, p.Licence));
		return r.Any(o => o.Problem != null) ? 2 : 0;
	}
}
