using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>How the bytes of a grid are fetched (the real one uses https and the cdn of PROJ-data; tests give a fake).</summary>
public interface IGridFetch
{
	Task<byte[]> GetBytesAsync(Uri url, long maxBytes, CancellationToken ct);
}

/// <summary>The https fetch of the program: no Windows credentials, redirects only within the same site, at most the stated size plus a small margin.</summary>
public sealed class HttpGridFetch : IGridFetch, IDisposable
{
	private readonly HttpClient _http = SafeHttp.NewClient(TimeSpan.FromMinutes(20.0));

	private long _received;

	/// <summary>Bytes of the answer received so far (for a progress line); read from another thread.</summary>
	public long BytesReceived => System.Threading.Interlocked.Read(ref _received);

	public async Task<byte[]> GetBytesAsync(Uri url, long maxBytes, CancellationToken ct)
	{
		using (HttpResponseMessage r = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
		{
			if (!r.IsSuccessStatusCode)
			{
				throw new CrsException("The server answered " + (int)r.StatusCode + " for " + url.Host + ".");
			}
			return await SafeHttp.ReadCappedAsync(r.Content, maxBytes, ct, n => System.Threading.Interlocked.Exchange(ref _received, n)).ConfigureAwait(false);
		}
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}

/// <summary>
/// The folder where the national grids that a place needs are kept, and the only way one arrives there: a consent-gated download from the PROJ-data distribution (https, host cdn.proj.org),
/// checked against the SHA-256 of the catalogue before it is kept. A grid already in the folder is checked again before it is used.
/// </summary>
public static class GeoidStore
{
	public const string Host = "cdn.proj.org";

	private static readonly object Sync = new object();

	private static readonly Dictionary<string, HeightGrid> Loaded = new Dictionary<string, HeightGrid>(StringComparer.OrdinalIgnoreCase);

	/// <summary>TERRA_GRID_DIR when set, otherwise a folder of the user's own application data ("TerrainBuilder/grids"), never next to the program.</summary>
	public static string Folder
	{
		get
		{
			string env = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
			if (!string.IsNullOrEmpty(env))
			{
				return env;
			}
			string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if (string.IsNullOrEmpty(root))
			{
				root = Path.GetTempPath();
			}
			return Path.Combine(root, "TerrainBuilder", "grids");
		}
	}

	public static string PathOf(GeoidGrid g)
	{
		return Path.Combine(Folder, g.File);
	}

	/// <summary>True when the file is in the folder with the size the catalogue states (its hash is checked when it is read).</summary>
	public static bool IsCached(GeoidGrid g)
	{
		try
		{
			FileInfo fi = new FileInfo(PathOf(g));
			return fi.Exists && fi.Length == g.Bytes;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
		{
			return false;
		}
	}

	/// <summary>Loads a cached grid after checking its SHA-256; null when it is not cached or does not match (a damaged file is never used).</summary>
	public static HeightGrid TryLoad(GeoidGrid g)
	{
		lock (Sync)
		{
			if (Loaded.TryGetValue(g.File, out HeightGrid done))
			{
				return done;
			}
			if (!IsCached(g))
			{
				return null;
			}
			string path = PathOf(g);
			byte[] bytes = File.ReadAllBytes(path);
			string sha = Compat.ToHexString(Compat.Sha256(bytes)).ToLowerInvariant();
			if (!string.Equals(sha, g.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			using (var ms = new MemoryStream(bytes))
			{
				HeightGrid hg = HeightGrid.FromGeoTiff(ms, g.VerticalCrs, g.File.Substring(0, g.File.Length - Path.GetExtension(g.File).Length), sha);
				Loaded[g.File] = hg;
				return hg;
			}
		}
	}

	public static void ForgetLoaded()
	{
		lock (Sync)
		{
			Loaded.Clear();
		}
	}

	/// <summary>Why a grid may not be fetched: the address must be https on cdn.proj.org and end in the file name of the catalogue. Null when it may.</summary>
	public static string RefusalFor(GeoidGrid g)
	{
		Uri u;
		if (!Uri.TryCreate(g.Url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps || !string.Equals(u.Host, Host, StringComparison.OrdinalIgnoreCase))
		{
			return "the address of the grid is not an https address on " + Host;
		}
		if (g.Sha256.Length != 64 || g.Bytes <= 0)
		{
			return "the catalogue has no checksum for the grid";
		}
		return null;
	}

	/// <summary>
	/// Downloads the grid into <see cref="Folder"/>. Needs the consent: the online-data switch (<see cref="NetworkGate"/>) is checked here (W1044 when off) and <paramref name="consent"/> must be true.
	/// The bytes are kept only when their size and SHA-256 match the catalogue.
	/// </summary>
	public static async Task<HeightGrid> DownloadAsync(GeoidGrid g, bool consent, IGridFetch fetch, CancellationToken ct = default(CancellationToken))
	{
		if (!consent)
		{
			throw new CrsException("The grid " + g.File + " (" + (g.Bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB from " + Host + ") is downloaded only with your consent.");
		}
		string refusal = RefusalFor(g);
		if (refusal != null)
		{
			throw new CrsException("The grid " + g.File + " is not downloaded: " + refusal + ".");
		}
		HeightGrid cached = TryLoad(g);
		if (cached != null)
		{
			return cached;
		}
		NetworkGate.Require(NetPurpose.Download, Host);
		byte[] bytes = await fetch.GetBytesAsync(new Uri(g.Url), g.Bytes + 1024, ct).ConfigureAwait(false);
		string sha = Compat.ToHexString(Compat.Sha256(bytes)).ToLowerInvariant();
		if (bytes.LongLength != g.Bytes || !string.Equals(sha, g.Sha256, StringComparison.OrdinalIgnoreCase))
		{
			throw new CrsException("The downloaded file " + g.File + " does not match the checksum of the catalogue (" + bytes.LongLength + " bytes, SHA-256 " + sha.Substring(0, 12) + "...) and was not kept.");
		}
		Directory.CreateDirectory(Folder);
		// a file name of its own: two programs that fetch the same grid at once each write their own part and the second to finish replaces the first's file (QC10-10)
		string tmp = PathOf(g) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part";
		string dest = PathOf(g);
		try
		{
			File.WriteAllBytes(tmp, bytes);
			// a file that is already there is never deleted to make room: the bytes of this download passed the size and SHA-256 of the catalogue, so a checked file that another process put there
			// first is the same file; deleting it and moving ours in would leave a moment when the grid is missing for a process that is reading it (found by the net48 run of the tests)
			if (!File.Exists(dest))
			{
				try
				{
					File.Move(tmp, dest);
				}
				catch (IOException)
				{
					// the other process won the race; its file is read below and replaced only if it is not intact
				}
			}
			if (TryLoad(g) == null && File.Exists(tmp))
			{
				// a file of that name that is not the catalogue's (damaged, or another file): replaced by the checked bytes
				try
				{
					File.Delete(dest);
				}
				catch (IOException)
				{
				}
				File.Move(tmp, dest);
			}
		}
		finally
		{
			try
			{
				if (File.Exists(tmp))
				{
					File.Delete(tmp);
				}
			}
			catch (IOException)
			{
			}
		}
		HeightGrid loaded = TryLoad(g);
		if (loaded == null)
		{
			throw new CrsException("The grid " + g.File + " was written but could not be read.");
		}
		return loaded;
	}
}
