using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Result of one blob request.</summary>
public sealed class BlobResult
{
	public int Status { get; }

	/// <summary>Total size of the file when the server says so (from Content-Range or Content-Length), else -1.</summary>
	public long TotalLength { get; }

	public BlobResult(int status, long totalLength)
	{
		Status = status;
		TotalLength = totalLength;
	}
}

/// <summary>Streams one address into a stream; a Range request resumes a partial download (status 206).</summary>
public interface IBlobGet
{
	Task<BlobResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, long resumeFrom, Stream destination, CancellationToken ct);
}

/// <summary>The default <see cref="IBlobGet"/> on System.Net.Http. Redirects are followed but only to https addresses.</summary>
public sealed class HttpBlobGet : IBlobGet, IDisposable
{
	private readonly HttpClient _http;

	private readonly bool _own;

	public HttpBlobGet(HttpClient http = null)
	{
		_own = http == null;
		if (http == null)
		{
			HttpClientHandler h = new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 };
			http = new HttpClient(h) { Timeout = TimeSpan.FromMinutes(30) };
		}
		_http = http;
	}

	public async Task<BlobResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, long resumeFrom, Stream destination, CancellationToken ct)
	{
		using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
		{
			foreach (KeyValuePair<string, string> h in headers)
			{
				req.Headers.TryAddWithoutValidation(h.Key, h.Value);
			}
			if (resumeFrom > 0)
			{
				req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(resumeFrom, null);
			}
			using (HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
			{
				int status = (int)resp.StatusCode;
				if (resp.RequestMessage != null && resp.RequestMessage.RequestUri != null && resp.RequestMessage.RequestUri.Scheme != Uri.UriSchemeHttps)
				{
					return new BlobResult(495, -1);
				}
				if (status != 200 && status != 206)
				{
					return new BlobResult(status, -1);
				}
				long total = -1;
				if (resp.Content.Headers.ContentRange != null && resp.Content.Headers.ContentRange.Length.HasValue)
				{
					total = resp.Content.Headers.ContentRange.Length.Value;
				}
				else if (resp.Content.Headers.ContentLength.HasValue)
				{
					total = resp.Content.Headers.ContentLength.Value + (status == 206 ? resumeFrom : 0);
				}
				using (Stream s = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
				{
					await s.CopyToAsync(destination, 81920, ct).ConfigureAwait(false);
				}
				return new BlobResult(status, total);
			}
		}
	}

	public void Dispose()
	{
		if (_own)
		{
			_http.Dispose();
		}
	}
}

public enum DownloadState
{
	Downloaded,
	AlreadyHave,
	Failed,
	Cancelled
}

public sealed class DownloadOutcome
{
	public TileRef Tile { get; }

	public DownloadState State { get; }

	public string Path { get; }

	public string Sha256 { get; }

	public long Bytes { get; }

	public Msg Problem { get; }

	public DownloadOutcome(TileRef tile, DownloadState state, string path, string sha256, long bytes, Msg problem = null)
	{
		Tile = tile;
		State = state;
		Path = path;
		Sha256 = sha256;
		Bytes = bytes;
		Problem = problem;
	}
}

public sealed class DownloadProgress
{
	public int Index { get; set; }

	public int Count { get; set; }

	public string File { get; set; }

	public long BytesDone { get; set; }
}

public sealed class DownloadSettings
{
	public bool OnlineAllowed { get; set; }

	public string Folder { get; set; }

	public IBlobGet Http { get; set; }

	public double MinIntervalSeconds { get; set; } = 0.5;

	public int MaxAttempts { get; set; } = 3;

	public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (t, ct) => Task.Delay(t, ct);

	public Func<DateTime> Now { get; set; } = () => DateTime.UtcNow;

	public string UserAgent { get; set; } = "TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (AnyPlace data finder)";

	/// <summary>Called after each file; the caller marshals to the UI thread (this class never creates a Progress object).</summary>
	public Action<DownloadProgress> OnProgress { get; set; }

	/// <summary>Free-space check (bytes needed, folder): return false to refuse. Default: always allowed.</summary>
	public Func<long, string, bool> HasSpace { get; set; }

	/// <summary>Provider records by id, to write the credit and licence beside each file.</summary>
	public Func<string, Provider> ProviderOf { get; set; } = id => ProviderRegistry.ById(id);
}

/// <summary>
/// Downloads the tiles found for an area: https only, only after the user's consent, throttled, resumable, checked against the published
/// checksum and size, with the credit and licence written beside each file. A file that fails its checksum is deleted, never kept.
/// </summary>
public static class TileDownloader
{
	public static string SafeName(string name)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char c in name ?? "")
		{
			sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
		}
		string s = sb.ToString().TrimStart('.');
		if (s.Length == 0)
		{
			s = "file";
		}
		return s.Length > 120 ? s.Substring(0, 120) : s;
	}

	public static string Hex(byte[] b)
	{
		StringBuilder sb = new StringBuilder(b.Length * 2);
		foreach (byte x in b)
		{
			sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
		}
		return sb.ToString();
	}

	public static string Sha256OfFile(string path)
	{
		using (SHA256 sha = SHA256.Create())
		using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			return Hex(sha.ComputeHash(fs));
		}
	}

	public static async Task<IReadOnlyList<DownloadOutcome>> DownloadAsync(IReadOnlyList<TileRef> tiles, DownloadSettings s, CancellationToken ct = default(CancellationToken))
	{
		if (!s.OnlineAllowed || s.Http == null)
		{
			throw new TerraException(AnyPlaceMessages.W1044(tiles.Count > 0 ? HostOf(tiles[0].Url) : ""));
		}
		if (string.IsNullOrWhiteSpace(s.Folder))
		{
			throw new TerraException(AnyPlaceMessages.E1045("download", "no folder was given"));
		}
		Directory.CreateDirectory(s.Folder);
		List<DownloadOutcome> list = new List<DownloadOutcome>();
		DateTime last = DateTime.MinValue;
		for (int i = 0; i < tiles.Count; i++)
		{
			TileRef t = tiles[i];
			if (ct.IsCancellationRequested)
			{
				list.Add(new DownloadOutcome(t, DownloadState.Cancelled, "", "", 0));
				continue;
			}
			Fetcher.RequireHttps(t.Url, t.ProviderId);
			double wait = s.MinIntervalSeconds - (s.Now() - last).TotalSeconds;
			if (last != DateTime.MinValue && wait > 0.0)
			{
				await s.Delay(TimeSpan.FromSeconds(wait), ct).ConfigureAwait(false);
			}
			last = s.Now();
			DownloadOutcome o;
			try
			{
				o = await OneAsync(t, s, ct).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				o = new DownloadOutcome(t, DownloadState.Cancelled, "", "", 0);
			}
			list.Add(o);
			if (s.OnProgress != null)
			{
				s.OnProgress(new DownloadProgress { Index = i + 1, Count = tiles.Count, File = t.FileName, BytesDone = o.Bytes });
			}
		}
		return list;
	}

	private static string HostOf(string url)
	{
		Uri u;
		return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host : url;
	}

	private static async Task<DownloadOutcome> OneAsync(TileRef t, DownloadSettings s, CancellationToken ct)
	{
		string name = SafeName(t.FileName);
		string final = Path.Combine(s.Folder, name);
		string part = final + ".part";
		string folderFull = Path.GetFullPath(s.Folder);
		if (!Path.GetFullPath(final).StartsWith(folderFull, StringComparison.Ordinal))
		{
			return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, "unsafe file name " + t.FileName));
		}
		// already have it, and it is the same file
		if (File.Exists(final))
		{
			string have = Sha256OfFile(final);
			if (t.Sha256.Length == 0 ? File.Exists(ProvenanceFile.PathFor(final)) : string.Equals(have, t.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				EnsureProvenance(t, final, have, t.Sha256.Length > 0, new FileInfo(final).Length, s);
				return new DownloadOutcome(t, DownloadState.AlreadyHave, final, have, new FileInfo(final).Length);
			}
		}
		Msg lastProblem = null;
		for (int attempt = 1; attempt <= Math.Max(1, s.MaxAttempts); attempt++)
		{
			ct.ThrowIfCancellationRequested();
			long resume = File.Exists(part) ? new FileInfo(part).Length : 0;
			Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["User-Agent"] = s.UserAgent };
			BlobResult r;
			try
			{
				using (FileStream fs = new FileStream(part, resume > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
				{
					r = await s.Http.GetAsync(new Uri(t.Url), headers, resume, fs, ct).ConfigureAwait(false);
					await fs.FlushAsync(ct).ConfigureAwait(false);
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is TimeoutException)
			{
				lastProblem = AnyPlaceMessages.E1045(t.ProviderId, ex.Message);
				if (attempt < s.MaxAttempts)
				{
					await s.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), ct).ConfigureAwait(false);
				}
				continue;
			}
			if (r.Status == 416 && resume > 0)
			{
				File.Delete(part); // the partial file is not a prefix of the current file: start again
				continue;
			}
			if (r.Status == 200 && resume > 0)
			{
				// the server ignored the range: the stream wrote the whole file after the old part, drop the old part
				string full = final + ".full";
				using (FileStream src = new FileStream(part, FileMode.Open, FileAccess.Read))
				using (FileStream dst = new FileStream(full, FileMode.Create, FileAccess.Write))
				{
					src.Seek(resume, SeekOrigin.Begin);
					await src.CopyToAsync(dst).ConfigureAwait(false);
				}
				File.Delete(part);
				File.Move(full, part);
			}
			if (r.Status != 200 && r.Status != 206)
			{
				lastProblem = AnyPlaceMessages.E1045(t.ProviderId, "HTTP " + r.Status.ToString(CultureInfo.InvariantCulture) + " for " + t.Url);
				if (File.Exists(part) && new FileInfo(part).Length == 0)
				{
					File.Delete(part);
				}
				if (r.Status >= 400 && r.Status < 500 && r.Status != 408 && r.Status != 429)
				{
					break;
				}
				if (attempt < s.MaxAttempts)
				{
					await s.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), ct).ConfigureAwait(false);
				}
				continue;
			}
			long size = new FileInfo(part).Length;
			long expected = t.SizeBytes >= 0 ? t.SizeBytes : r.TotalLength;
			if (expected >= 0 && size < expected && r.Status == 206)
			{
				continue;
			}
			string sha = Sha256OfFile(part);
			if ((expected >= 0 && size != expected) || (t.Sha256.Length > 0 && !string.Equals(sha, t.Sha256, StringComparison.OrdinalIgnoreCase)))
			{
				File.Delete(part);
				return new DownloadOutcome(t, DownloadState.Failed, "", sha, size, AnyPlaceMessages.E1048(name, (expected >= 0 && size != expected ? "size " + size.ToString(CultureInfo.InvariantCulture) + " instead of " + expected.ToString(CultureInfo.InvariantCulture) : "SHA-256 " + sha + " instead of " + t.Sha256)));
			}
			if (File.Exists(final))
			{
				File.Delete(final);
			}
			File.Move(part, final);
			EnsureProvenance(t, final, sha, t.Sha256.Length > 0, size, s);
			return new DownloadOutcome(t, DownloadState.Downloaded, final, sha, size);
		}
		return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, lastProblem ?? AnyPlaceMessages.E1045(t.ProviderId, "no answer"));
	}

	private static void EnsureProvenance(TileRef t, string file, string sha, bool published, long bytes, DownloadSettings s)
	{
		Provider p = s.ProviderOf == null ? null : s.ProviderOf(t.ProviderId);
		ProvenanceFile pf = new ProvenanceFile
		{
			Provider = t.ProviderId,
			Credit = p == null ? "" : p.Credit,
			Licence = p == null ? "" : p.Licence,
			LicenceUrl = p == null ? "" : p.LicenceUrl,
			Url = t.Url,
			Sha256 = sha,
			ChecksumPublished = published,
			Bytes = bytes,
			DownloadedUtc = s.Now().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
		};
		pf.Write(file);
	}
}
