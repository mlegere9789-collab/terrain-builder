using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>
/// Which provider serves an area for a kind of data, decided by the PLACE (G-S1): the area is read in the coordinate system that names it (never an assumed one), the registry chooses the provider (or the job does),
/// and only the providers that the IGN-specific downloader serves go to it. Used by `terra download`, `terra imagery` and the Rhino command TerrainDownload.
/// </summary>
public static class DownloadRouting
{
	/// <summary>The area of a job in longitude and latitude; null with E201 when the job does not name its coordinate system.</summary>
	public static GeoBox? AreaOf(Job job, out Msg problem)
	{
		problem = null;
		if (job == null || job.Aoi == null)
		{
			problem = new Msg("E130", Severity.Block, "No area of interest in the job.", "", "Choose an area first.");
			return null;
		}
		string crs = (job.Place.Crs ?? "").Trim();
		if (crs.Length == 0)
		{
			problem = new Msg("E201", Severity.Block, "The coordinate system of the area is not named, so the provider of the place cannot be chosen.", "", "Name it in 'Coordinate system you name for the model', or use Find data for a place anywhere on Earth.");
			return null;
		}
		try
		{
			var a = job.Aoi;
			var corners = new[] { (a.XMin, a.YMin), (a.XMax, a.YMin), (a.XMin, a.YMax), (a.XMax, a.YMax) };
			var ll = corners.Select(p => ModelCrs.ToLonLat(crs, p.Item1, p.Item2)).ToList();
			return new GeoBox(ll.Min(p => p.Lon), ll.Min(p => p.Lat), ll.Max(p => p.Lon), ll.Max(p => p.Lat));
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is TerraException)
		{
			problem = new Msg("E201", Severity.Block, "The coordinate system of the area cannot be used.", crs + ": " + ex.Message, "Name a coordinate system of the registry (terra crs find), or use Find data for a place anywhere on Earth.");
			return null;
		}
	}

	/// <summary>The provider for the kind at the area: the one the job names, otherwise the first of the registry for the place; null when none covers it.</summary>
	public static Provider ProviderFor(Job job, GeoBox area, ProviderKind kind)
	{
		string id;
		switch (kind)
		{
		case ProviderKind.Lidar:
			id = job.Place.LidarSource;
			break;
		case ProviderKind.Dem:
			id = job.Place.ElevationSource;
			break;
		case ProviderKind.Buildings:
			id = job.Place.BuildingsSource;
			break;
		default:
			id = job.Place.ImagerySource;
			break;
		}
		if (!string.IsNullOrWhiteSpace(id))
		{
			Provider named = ProviderRegistry.ById(id.Trim());
			if (named != null && named.Supplies(kind))
			{
				return named;
			}
		}
		return ProviderRegistry.For(area, kind).FirstOrDefault();
	}

	/// <summary>True for the providers that the IGN-specific downloader serves (its own index, resumable downloads, published checksums).</summary>
	public static bool IsIgnService(Provider p)
	{
		return p != null && p.Id.StartsWith("fr-ign-", StringComparison.Ordinal) && (p.AccessKind == AccessKind.Index || p.AccessKind == AccessKind.Wcs);
	}

	/// <summary>Finds the tiles of any provider for the area (names that can be computed need no internet; the others need the online switch).</summary>
	public static Task<TileSelection> SelectAsync(Provider p, GeoBox area, ProviderKind kind, bool online, string cacheDir, CancellationToken ct)
	{
		return Task.Run(async () =>
		{
			using (HttpClientGet http = new HttpClientGet(null, ProviderHosts.RedirectAllowed))
			{
				SelectionContext ctx = new SelectionContext { OnlineAllowed = online, Http = http, CacheDir = cacheDir ?? "" };
				return await TileSelector.SelectAsync(p, area, ctx, ct, kind).ConfigureAwait(false);
			}
		}, ct);
	}

	/// <summary>Downloads the selected tiles into the folder (checksums kept, existing files skipped), reporting each file.</summary>
	public static Task<IReadOnlyList<DownloadOutcome>> DownloadAsync(IReadOnlyList<TileRef> tiles, string folder, bool online, Action<string> progress, CancellationToken ct)
	{
		return Task.Run(async () =>
		{
			using (HttpBlobGet blob = new HttpBlobGet())
			{
				return await TileDownloader.DownloadAsync(tiles, new DownloadSettings { OnlineAllowed = online, Http = blob, Folder = folder, OnProgress = pr => progress?.Invoke(pr.Index.ToString(CultureInfo.InvariantCulture) + "/" + pr.Count.ToString(CultureInfo.InvariantCulture) + " " + pr.File) }, ct).ConfigureAwait(false);
			}
		}, ct);
	}
}
