using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using Terra.Audit;
using GeoBox = Terra.AnyPlace.GeoBox;
using Provider = Terra.AnyPlace.Provider;
using ProviderKind = Terra.AnyPlace.ProviderKind;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.IO.Download;

internal static class PointsCli
{
	private static string Opt(string[] a, string name, string dflt)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	private static bool Flag(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static double[] Nums(string s)
	{
		return (from x in s.Split(',', StringSplitOptions.RemoveEmptyEntries)
			select double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
	}

	public static int Download(string[] a)
	{
		if (Opt(a, "--product", "").Equals("imagery", StringComparison.OrdinalIgnoreCase))
		{
			return ImageryCli.Run(a);
		}
		string text = Opt(a, "--bbox", "");
		string text2 = Opt(a, "--out", "");
		if (text.Length == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra download --bbox xmin,ymin,xmax,ymax --crs EPSG:n|4326 [--provider id] --out <dir> [--product pointcloud|mnt|mns|mnh|imagery] [--list] [--online] [--cache <dir>]");
			return 2;
		}
		double[] array = Nums(text);
		if (array.Length != 4)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.err.bbox4"));
			return 2;
		}
		double xmin = array[0];
		double ymin = array[1];
		double xmax = array[2];
		double ymax = array[3];
		// the box is read in the coordinate system the person names (no default), the place decides the provider, and the provider's own system is used for its service
		GeoBox? geoBox = PlaceDownload.BoxOf(Opt(a, "--crs", ""), array, out string boxProblem);
		if (!geoBox.HasValue)
		{
			Console.Error.WriteLine(boxProblem);
			return 2;
		}
		ProviderKind wanted = PlaceDownload.KindOf(Opt(a, "--product", "pointcloud"));
		Provider chosen = PlaceDownload.Choose(a, geoBox.Value, wanted, out string chooseProblem);
		if (chosen == null)
		{
			Console.Error.WriteLine(chooseProblem);
			return 2;
		}
		if (!PlaceDownload.IsIgnService(chosen))
		{
			return PlaceDownload.Generic(a, chosen, geoBox.Value, wanted);
		}
		Console.WriteLine(Localization.F("cli.download.provider", chosen.Id, chosen.Name, chosen.Crs));
		(xmin, ymin, xmax, ymax) = IgnTileIndexClient.BoxFromWgs84(geoBox.Value.South, geoBox.Value.West, geoBox.Value.North, geoBox.Value.East);
		IgnProduct ignProduct = Opt(a, "--product", "pointcloud").ToLowerInvariant() switch
		{
			"mnt" => IgnProduct.Mnt, 
			"mns" => IgnProduct.Mns, 
			"mnh" => IgnProduct.Mnh, 
			_ => IgnProduct.PointCloud, 
		};
		bool allowInsecureHttp = Flag(a, "--allow-http");
		bool offline = Flag(a, "--offline");
		if (!offline && !Flag(a, "--online"))
		{
			Console.Error.WriteLine(NetworkGate.Refused("data.geopf.fr").ToString() + "  (add --online to allow the request, or --offline to use saved copies only)");
			return 2;
		}
		if (!offline)
		{
			NetworkGate.SetOnlineDataSource(() => true);
		}
		IgnServiceOptions ignServiceOptions = new IgnServiceOptions
		{
			AllowInsecureHttp = allowInsecureHttp
		};
		string text3 = Opt(a, "--wfs", "");
		if (text3 != null && text3.Length > 0)
		{
			if (!NetworkGate.IsIgnEndpoint(text3))
			{
				Console.Error.WriteLine(ImageryMessages.E1121(text3).ToString());
				return 2;
			}
			ignServiceOptions.WfsUrl = text3;
		}
		string text4 = Opt(a, "--layer", "");
		if (text4 != null && text4.Length > 0)
		{
			ignServiceOptions.Layers[ignProduct] = text4;
		}
		using HttpClient http = SafeHttp.NewClient(TimeSpan.FromSeconds(120.0), (Uri from, Uri to) => NetworkGate.IsIgnEndpoint(to.AbsoluteUri) || SafeHttp.SameSiteHttps(from, to));
		string cacheDir = Opt(a, "--cache", Path.Combine((text2.Length > 0) ? text2 : ".", ".terra-index"));
		string text5 = Opt(a, "--max-rate", "");
		RequestThrottle throttle = new RequestThrottle((text5 != null && text5.Length > 0) ? double.Parse(text5, CultureInfo.InvariantCulture) : new DownloadOptions().MaxRequestsPerSecond);
		IgnTileIndexClient ignTileIndexClient = new IgnTileIndexClient(http, ignServiceOptions, throttle)
		{
			CacheDir = cacheDir,
			Offline = offline
		};
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			Console.CancelKeyPress += delegate(object? _, ConsoleCancelEventArgs e)
			{
				e.Cancel = true;
				cts.Cancel();
			};
			IReadOnlyList<IgnTile> result;
			try
			{
				result = ignTileIndexClient.QueryAsync(ignProduct, xmin, ymin, xmax, ymax, cts.Token).GetAwaiter().GetResult();
			}
			catch (IgnDownloadException ex)
			{
				Console.Error.WriteLine(ex.Msg);
				return 2;
			}
			long bytes = result.Sum((IgnTile t) => t.Size.GetValueOrDefault());
			foreach (IgnTile item in result)
			{
				object[] obj = new object[4] { item.Name, null, null, null };
				long? size = item.Size;
				object obj2;
				if (size.HasValue)
				{
					long valueOrDefault = size.GetValueOrDefault();
					obj2 = System.FormattableString.Invariant($"{(double)valueOrDefault / 1000000.0:F1} MB");
				}
				else
				{
					obj2 = "size unknown";
				}
				obj[1] = obj2;
				obj[2] = ((item.Sha256 != null) ? "sha256 published" : "no published checksum");
				obj[3] = item.Url;
				Console.WriteLine(FormattableString.Invariant(FormattableStringFactory.Create("{0}  {1}  {2}  {3}", obj)));
			}
			Console.WriteLine(DownloadMessages.I607(result.Count, bytes));
			if (result.Count == 0)
			{
				return 0;
			}
			if (Flag(a, "--list") || text2.Length == 0)
			{
				if (text2.Length == 0 && !Flag(a, "--list"))
				{
					Console.Error.WriteLine("Nothing downloaded: give --out <dir> to download.");
				}
				return 0;
			}
			DownloadOptions downloadOptions = new DownloadOptions
			{
				AllowInsecureHttp = allowInsecureHttp,
				Offline = offline
			};
			string text6 = Opt(a, "--max-rate", "");
			if (text6 != null && text6.Length > 0)
			{
				downloadOptions.MaxRequestsPerSecond = double.Parse(text6, CultureInfo.InvariantCulture);
			}
			string text7 = Opt(a, "--bandwidth", "");
			if (text7 != null && text7.Length > 0)
			{
				downloadOptions.MaxBytesPerSecond = long.Parse(text7, CultureInfo.InvariantCulture);
			}
			string text8 = Opt(a, "--attempts", "");
			if (text8 != null && text8.Length > 0)
			{
				downloadOptions.MaxAttempts = int.Parse(text8, CultureInfo.InvariantCulture);
			}
			IgnDownloader ignDownloader = new IgnDownloader(http, downloadOptions, null, null, throttle);
			IReadOnlyList<DownloadResult> result2;
			try
			{
				result2 = ignDownloader.DownloadAsync(result, text2, delegate(DownloadProgress p)
				{
					TextWriter error = Console.Error;
					object[] obj3 = new object[4]
					{
						p.Name,
						p.Phase,
						(double)p.Bytes / 1000000.0,
						null
					};
					long? total = p.Total;
					object obj4;
					if (total.HasValue)
					{
						long valueOrDefault2 = total.GetValueOrDefault();
						obj4 = ((double)valueOrDefault2 / 1000000.0).ToString("F1", CultureInfo.InvariantCulture);
					}
					else
					{
						obj4 = "?";
					}
					obj3[3] = obj4;
					error.Write(FormattableString.Invariant(FormattableStringFactory.Create("\r{0} {1} {2:F1}/{3} MB   ", obj3)));
				}, cts.Token).GetAwaiter().GetResult();
			}
			catch (OperationCanceledException)
			{
				Console.Error.WriteLine("\nCancelled. Partial files (.part) are kept: run the same command again to resume.");
				return 130;
			}
			Console.Error.WriteLine();
			foreach (DownloadResult item2 in result2)
			{
				Console.WriteLine(FormattableString.Invariant(FormattableStringFactory.Create("{0,-14} {1}  {2:F1} MB  sha256 {3}  {4}{5}", item2.Status, item2.Tile.Name, (double)item2.Bytes / 1000000.0, item2.Sha256 ?? "-", item2.ChecksumVerified ? "verified" : "not verified", (item2.Message != null) ? ("  " + item2.Message) : "")));
			}
			Console.WriteLine("Data credit: IGN - Programme LiDAR HD, Licence Ouverte / Etalab 2.0.");
			return (!result2.All(delegate(DownloadResult r)
			{
				DownloadStatus status = r.Status;
				return (uint)status <= 2u;
			})) ? 5 : 0;
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
	}

	/// <summary>The name of the coordinate system that a LAS file defines by WKT text without an EPSG code ("" when it has none or is not a LAS file).</summary>
	private static string WktNameOf(string path)
	{
		try
		{
			using PointCloudFile p = PointCloudFile.Open(path);
			string wkt = Terra.City.FilePointProvider.WktOf(p);
			if (wkt.Length == 0)
			{
				return "";
			}
			System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(wkt, "(?:PROJCRS|PROJCS|COMPD_CS|COMPOUNDCRS)\\[\"([^\"]+)\"", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
			return m.Success ? m.Groups[1].Value : "WKT";
		}
		catch (Exception ex) when (ex is IOException || ex is TerraException || ex is InvalidDataException)
		{
			return "";
		}
	}

	public static int Points(string[] a)
	{
		List<string> list = new List<string>();
		for (int j = 1; j < a.Length; j++)
		{
			if (a[j].StartsWith("--"))
			{
				if (a[j] != "--all-classes")
				{
					j++;
				}
			}
			else
			{
				list.Add(a[j]);
			}
		}
		if (list.Count == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra points <file.las|laz|copc.laz|ply|pcd|e57|xyz|csv|txt ...> [--bbox xmin,ymin,xmax,ymax] [--classes 2,66,9] [--set Input.TextColumns=x,y,z,intensity,class ...]");
			return 2;
		}
		Job job = new Job();
		OptionsCli.Apply(job, a);
		HashSet<int> hashSet = Opt(a, "--classes", "2,66,9").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
		// the coordinate system of a file that states none is the one the user names (--crs, or Place.Crs through --set); nothing is ever assumed
		string namedCrs = Opt(a, "--crs", "");
		if (string.IsNullOrWhiteSpace(namedCrs))
		{
			namedCrs = job.Place.Crs ?? "";
		}
		namedCrs = namedCrs.Trim();
		using PointCloudSet pointCloudSet = PointCloudSet.Open(list, census: true, default(CancellationToken), job.Input, (string _) => (Crs: namedCrs, Vertical: ""));
		int missingCrs = 0;
		foreach (CloudInfo info in pointCloudSet.Infos)
		{
			if (info.LoadError != null)
			{
				Console.WriteLine($"{info.Name}: {info.LoadError}");
				continue;
			}
			string wktName = (info.Crs.Length == 0) ? WktNameOf(info.Path) : "";
			if (info.Crs.Length == 0 && wktName.Length == 0)
			{
				missingCrs++;
			}
			PointBounds value = info.Bounds.Value;
			string crsText = (info.Crs.Length > 0) ? info.Crs : ((wktName.Length > 0) ? (Localization.French ? ("défini dans le fichier par un texte WKT sans code EPSG : " + wktName) : ("defined in the file by a WKT text without an EPSG code: " + wktName)) : (Localization.French ? "aucun (le fichier n'en indique pas)" : "none (the file states none)"));
			string classText = info.HasClassification ? (Localization.French ? "classé" : "classified") : (Localization.French ? ("sans classification (traité comme classe " + info.ClasslessAs + ")") : ("no classification (treated as class " + info.ClasslessAs + ")"));
			string assumed = info.CrsAssumed ? (Localization.French ? " (nommé par vous : le fichier n'en indique pas)" : " (named by you: the file states none)") : "";
			string vertical = (info.Vertical.Length > 0) ? (" + " + info.Vertical) : "";
			string pointsLine = Localization.French
				? FrFormat.Invariant($"{info.Name} : {info.Format}, {info.PointCount:N0} points, SCR {crsText}{assumed}{vertical}, étendue {value.MinX:F2} ; {value.MinY:F2} à {value.MaxX:F2} ; {value.MaxY:F2}, z {value.MinZ:F2}..{value.MaxZ:F2}, {classText}, sha256 {info.Sha256.Substring(0, 16)}...")
				: FormattableString.Invariant($"{info.Name}: {info.Format}, {info.PointCount:N0} points, CRS {crsText}{assumed}{vertical}, extent {value.MinX:F2},{value.MinY:F2} to {value.MaxX:F2},{value.MaxY:F2}, z {value.MinZ:F2}..{value.MaxZ:F2}, {classText}, sha256 {info.Sha256.Substring(0, 16)}...");
			Console.WriteLine(pointsLine);
		}
		List<AuditItem> list2 = PointCloudAudit.Census(pointCloudSet.Infos.Where((CloudInfo i) => i.LoadError == null).ToList(), new AuditOptions(), hashSet);
		foreach (AuditItem item in list2)
		{
			Console.WriteLine($"{item.Id,-6} {item.Status,-6} {(Localization.French ? AuditNamesFr.Of(item.Name) : item.Name)}: {item.Evidence}");
		}
		if (missingCrs > 0)
		{
			Console.Error.WriteLine(InputMessages.E1151(string.Join(", ", pointCloudSet.Infos.Where((CloudInfo i) => i.LoadError == null && i.Crs.Length == 0 && WktNameOf(i.Path).Length == 0).Select((CloudInfo i) => i.Name))));
			return 2;
		}
		string text = Opt(a, "--bbox", "");
		if (text != null && text.Length > 0)
		{
			double[] array = Nums(text);
			PointQuery q = new PointQuery
			{
				XMin = array[0],
				YMin = array[1],
				XMax = array[2],
				YMax = array[3],
				Classes = hashSet
			};
			PointSet pointSet = pointCloudSet.Read(q);
			Console.WriteLine(Localization.French ? FrFormat.Invariant($"{pointSet.Count:N0} points des classes {string.Join(",", hashSet.OrderBy((int x) => x))} dans la boîte") : System.FormattableString.Invariant($"{pointSet.Count:N0} points of classes {string.Join(",", hashSet.OrderBy((int x) => x))} in the box"));
		}
		return (list2.Any((AuditItem i) => i.Status == "BLOCK") || pointCloudSet.Infos.Any((CloudInfo i) => i.LoadError != null)) ? 2 : 0;
	}
}
