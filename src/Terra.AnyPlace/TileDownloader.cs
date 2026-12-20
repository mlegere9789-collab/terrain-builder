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

/// <summary>
/// The default <see cref="IBlobGet"/> on System.Net.Http. Redirects are followed by this class, not by the handler: at most 5, https only, and only to the
/// same site, a registered provider host or common open-data cloud storage (<see cref="ProviderHosts.RedirectAllowed"/>). No Windows credentials are sent.
/// </summary>
public sealed class HttpBlobGet : IBlobGet, IDisposable
{
	private readonly HttpClient _http;

	private readonly bool _own;

	private readonly Func<Uri, Uri, bool> _redirectOk;

	private readonly int _maxRedirects;

	private readonly NetPurpose _purpose;

	private readonly Func<bool> _ownSwitch;

	public HttpBlobGet(HttpClient http = null, Func<Uri, Uri, bool> redirectAllowed = null, int maxRedirects = 5, NetPurpose purpose = NetPurpose.Download, Func<bool> ownSwitch = null)
	{
		_purpose = purpose;
		_ownSwitch = ownSwitch;
		_maxRedirects = Math.Max(0, maxRedirects);
		_own = http == null;
		if (http == null)
		{
			HttpClientHandler h = new HttpClientHandler { AllowAutoRedirect = false, UseDefaultCredentials = false };
			http = new HttpClient(h) { Timeout = TimeSpan.FromMinutes(30) };
		}
		_http = http;
		_redirectOk = redirectAllowed ?? ProviderHosts.RedirectAllowed;
	}

	public async Task<BlobResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, long resumeFrom, Stream destination, CancellationToken ct)
	{
		if (_own)
		{
			// the real network: only through the one gate (a client handed in by the caller is the caller's own responsibility)
			NetworkGate.Require(_purpose, url.Host, _ownSwitch != null && _ownSwitch());
		}
		Uri current = url;
		for (int hop = 0; hop <= _maxRedirects; hop++)
		{
			if (current.Scheme != Uri.UriSchemeHttps)
			{
				return new BlobResult(495, -1);
			}
			using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, current))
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
					if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
					{
						Uri next = resp.Headers.Location == null ? null : (resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(current, resp.Headers.Location));
						if (next == null || _maxRedirects == 0)
						{
							return new BlobResult(status, -1);
						}
						if (!_redirectOk(url, next))
						{
							return new BlobResult(495, -1);
						}
						current = next;
						continue;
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
		return new BlobResult(310, -1); // too many redirects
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

	/// <summary>Free-space check (bytes needed, folder): return false to refuse. Default: the real free space of the drive that holds the folder.</summary>
	public Func<long, string, bool> HasSpace { get; set; } = DiskSpace.Has;

	/// <summary>Provider records by id, to write the credit and licence beside each file.</summary>
	public Func<string, Provider> ProviderOf { get; set; } = id => ProviderRegistry.ById(id);

	/// <summary>Extra bytes allowed above the size a provider announced (the announced size is a promise, not a limit to the byte).</summary>
	public long SlackBytes { get; set; } = 1024 * 1024;

	/// <summary>Cap for a file whose size nobody announced.</summary>
	public long MaxUnknownBytes { get; set; } = 20L * 1024 * 1024 * 1024;

	/// <summary>Free space that must remain after the file is written, and is checked again while it is written.</summary>
	public long KeepFreeBytes { get; set; } = 64L * 1024 * 1024;

	/// <summary>API keys by provider id; put into the address only for the request itself, never stored or printed.</summary>
	public IDictionary<string, string> ApiKeys { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	/// <summary>When set, a tile whose address is on a host the provider does not name (and that is not common open-data storage) is refused.</summary>
	public bool RestrictHosts { get; set; } = true;
}

/// <summary>Free space of the drive that holds a folder.</summary>
public static class DiskSpace
{
	/// <summary>True when the folder's drive has at least <paramref name="bytesNeeded"/> free, or when the free space cannot be read.</summary>
	public static bool Has(long bytesNeeded, string folder)
	{
		try
		{
			string full = Path.GetFullPath(folder);
			string root = Path.GetPathRoot(full);
			if (string.IsNullOrEmpty(root))
			{
				return true;
			}
			DriveInfo d = new DriveInfo(root);
			return d.AvailableFreeSpace >= bytesNeeded;
		}
		catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is NotSupportedException)
		{
			return true;
		}
	}
}

/// <summary>Thrown by the capped writer when a download exceeds its limit or the disk fills up.</summary>
public sealed class DownloadLimitException : Exception
{
	public bool DiskFull { get; }

	public DownloadLimitException(string message, bool diskFull) : base(message)
	{
		DiskFull = diskFull;
	}
}

/// <summary>A write-only stream that stops a download at a byte cap and re-checks the free space every 64 MB.</summary>
internal sealed class CappedStream : Stream
{
	private readonly Stream _inner;

	private readonly long _maxTotal;

	private readonly long _offset;

	private readonly Func<long, bool> _space;

	private long _written;

	private long _sinceCheck;

	public CappedStream(Stream inner, long alreadyThere, long maxTotal, Func<long, bool> space)
	{
		_inner = inner;
		_offset = alreadyThere;
		_maxTotal = maxTotal;
		_space = space;
	}

	public override bool CanRead => false;

	public override bool CanSeek => false;

	public override bool CanWrite => true;

	public override long Length => _offset + _written;

	public override long Position
	{
		get { return _offset + _written; }
		set { throw new NotSupportedException(); }
	}

	public override void Flush()
	{
		_inner.Flush();
	}

	public override Task FlushAsync(CancellationToken ct)
	{
		return _inner.FlushAsync(ct);
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}

	public override long Seek(long offset, SeekOrigin origin)
	{
		throw new NotSupportedException();
	}

	public override void SetLength(long value)
	{
		throw new NotSupportedException();
	}

	private void Account(int count)
	{
		if (_offset + _written + count > _maxTotal)
		{
			throw new DownloadLimitException("the server sent more than the " + _maxTotal.ToString(CultureInfo.InvariantCulture) + " bytes allowed for this file", false);
		}
		_written += count;
		_sinceCheck += count;
		if (_sinceCheck >= 64L * 1024 * 1024)
		{
			_sinceCheck = 0;
			if (_space != null && !_space(0))
			{
				throw new DownloadLimitException("the disk is almost full", true);
			}
		}
	}

	public override void Write(byte[] buffer, int offset, int count)
	{
		Account(count);
		_inner.Write(buffer, offset, count);
	}

	public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
	{
		Account(count);
		return _inner.WriteAsync(buffer, offset, count, ct);
	}
}

/// <summary>
/// Downloads the tiles found for an area: https only, only after the user's consent, throttled, resumable, checked against the published
/// checksum and size, with the credit and licence written beside each file. A file that fails its checksum is deleted, never kept.
/// Every file gets a name that is unique for its address; a file is "already there" only when the record beside it names the same address and checksum.
/// </summary>
public static class TileDownloader
{
	/// <summary>Stands for the API key in a stored address; replaced by the key when the request is made.</summary>
	public const string KeyPlaceholder = "TERRA-API-KEY";

	private static string RequestUrl(TileRef t, DownloadSettings s)
	{
		if (t.Url.IndexOf(KeyPlaceholder, StringComparison.Ordinal) < 0)
		{
			return t.Url;
		}
		string key;
		return s.ApiKeys.TryGetValue(t.ProviderId, out key) && !string.IsNullOrEmpty(key) ? t.Url.Replace(KeyPlaceholder, Uri.EscapeDataString(key)) : null;
	}

	private static readonly System.Text.RegularExpressions.Regex XyzId = new System.Text.RegularExpressions.Regex("^(\\d{1,2})/(\\d{1,9})/(\\d{1,9})$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	private static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

	public static string SafeName(string name)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char c in name ?? "")
		{
			sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
		}
		string s = sb.ToString().TrimStart('.').TrimEnd('.');
		if (s.Length == 0)
		{
			s = "file";
		}
		int dot = s.IndexOf('.');
		string stem = dot >= 0 ? s.Substring(0, dot) : s;
		if (Array.IndexOf(Reserved, stem.ToUpperInvariant()) >= 0)
		{
			s = "_" + s;
		}
		return s.Length > 120 ? s.Substring(0, 120) : s;
	}

	/// <summary>The name a tile is stored under: map tiles (z/x/y) get "provider_z_x_y.ext", anything else its last address segment.</summary>
	public static string StoreName(TileRef t)
	{
		System.Text.RegularExpressions.Match m = XyzId.Match(t.Id ?? "");
		if (m.Success)
		{
			string ext = Path.GetExtension(SafeName(t.FileName));
			if (ext.Length > 8)
			{
				ext = "";
			}
			return SafeName(t.ProviderId + "_" + m.Groups[1].Value + "_" + m.Groups[2].Value + "_" + m.Groups[3].Value) + ext;
		}
		return t.FileName;
	}

	/// <summary>A short, stable prefix made from the whole address, used when two different addresses would give the same file name.</summary>
	public static string UrlTag(string url)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(url ?? ""))).Substring(0, 10);
		}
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
			if (s.RestrictHosts)
			{
				Provider owner = s.ProviderOf == null ? null : s.ProviderOf(t.ProviderId);
				Uri tu = new Uri(t.Url);
				if (owner != null && !ProviderHosts.IsAllowedFor(owner, tu.Host))
				{
					list.Add(new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, "the address is on " + tu.Host + ", a host this provider does not name")));
					continue;
				}
			}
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
				s.OnProgress(new DownloadProgress { Index = i + 1, Count = tiles.Count, File = StoreName(t), BytesDone = o.Bytes });
			}
		}
		return list;
	}

	private static string HostOf(string url)
	{
		Uri u;
		return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host : url;
	}

	/// <summary>True when the file at the path is the copy of this tile: its record names this address, or it has the published checksum.</summary>
	private static bool IsOurs(string path, TileRef t)
	{
		ProvenanceFile pf = ProvenanceFile.TryRead(path);
		if (pf != null && string.Equals(pf.Url, t.Url, StringComparison.Ordinal))
		{
			return true;
		}
		return t.Sha256.Length > 0 && string.Equals(Sha256OfFile(path), t.Sha256, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>The file name for the tile in the folder: the plain name when it is free or already this tile's, else the name with a tag made from the address.</summary>
	internal static string ChooseName(TileRef t, string folder)
	{
		string plain = SafeName(StoreName(t));
		string path = Path.Combine(folder, plain);
		if (!File.Exists(path) || IsOurs(path, t))
		{
			return plain;
		}
		return SafeName(UrlTag(t.Url) + "_" + plain);
	}

	private static async Task<DownloadOutcome> OneAsync(TileRef t, DownloadSettings s, CancellationToken ct)
	{
		string folderFull = Path.GetFullPath(s.Folder);
		string name = ChooseName(t, s.Folder);
		string final = Path.Combine(s.Folder, name);
		string part = final + ".part";
		string marker = part + ".url";
		if (!Path.GetFullPath(final).StartsWith(folderFull, StringComparison.Ordinal))
		{
			return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, "unsafe file name " + t.FileName));
		}
		// already have it, and it is the same file: same address in its record, same checksum
		if (File.Exists(final))
		{
			string have = Sha256OfFile(final);
			long haveLen = new FileInfo(final).Length;
			ProvenanceFile rec = ProvenanceFile.TryRead(final);
			bool same = t.Sha256.Length > 0
				? string.Equals(have, t.Sha256, StringComparison.OrdinalIgnoreCase)
				: rec != null && string.Equals(rec.Url, t.Url, StringComparison.Ordinal) && string.Equals(rec.Sha256, have, StringComparison.OrdinalIgnoreCase) && (t.SizeBytes < 0 || t.SizeBytes == haveLen);
			if (same)
			{
				if (rec == null || !string.Equals(rec.Url, t.Url, StringComparison.Ordinal))
				{
					EnsureProvenance(t, final, have, t.Sha256.Length > 0, haveLen, s);
				}
				return new DownloadOutcome(t, DownloadState.AlreadyHave, final, have, haveLen);
			}
		}
		// a partial file of another address must never be continued with this one
		if (File.Exists(part) && File.Exists(marker) && !string.Equals(File.ReadAllText(marker, Encoding.UTF8).Trim(), t.Url, StringComparison.Ordinal))
		{
			File.Delete(part);
		}
		long cap = t.SizeBytes >= 0 ? t.SizeBytes + Math.Max(0, s.SlackBytes) : s.MaxUnknownBytes;
		long needed = (t.SizeBytes >= 0 ? t.SizeBytes : 0) + Math.Max(0, s.KeepFreeBytes);
		if (s.HasSpace != null && !s.HasSpace(needed, s.Folder))
		{
			return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, "not enough free disk space for " + name + " (" + needed.ToString(CultureInfo.InvariantCulture) + " bytes needed)"));
		}
		string requestUrl = RequestUrl(t, s);
		if (requestUrl == null)
		{
			return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, "this provider needs an API key and none was given"));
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
				File.WriteAllText(marker, t.Url, new UTF8Encoding(false));
				using (FileStream fs = new FileStream(part, resume > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
				using (CappedStream capped = new CappedStream(fs, resume, cap, b => s.HasSpace == null || s.HasSpace(Math.Max(0, s.KeepFreeBytes), s.Folder)))
				{
					r = await s.Http.GetAsync(new Uri(requestUrl), headers, resume, capped, ct).ConfigureAwait(false);
					await capped.FlushAsync(ct).ConfigureAwait(false);
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (DownloadLimitException ex)
			{
				SafeDelete(part);
				SafeDelete(marker);
				return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, AnyPlaceMessages.E1045(t.ProviderId, ex.Message + " (" + name + ")"));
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
					SafeDelete(marker);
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
				SafeDelete(marker);
				return new DownloadOutcome(t, DownloadState.Failed, "", sha, size, AnyPlaceMessages.E1048(name, (expected >= 0 && size != expected ? "size " + size.ToString(CultureInfo.InvariantCulture) + " instead of " + expected.ToString(CultureInfo.InvariantCulture) : "SHA-256 " + sha + " instead of " + t.Sha256)));
			}
			if (File.Exists(final))
			{
				File.Delete(final);
			}
			File.Move(part, final);
			SafeDelete(marker);
			EnsureProvenance(t, final, sha, t.Sha256.Length > 0, size, s);
			return new DownloadOutcome(t, DownloadState.Downloaded, final, sha, size);
		}
		return new DownloadOutcome(t, DownloadState.Failed, "", "", 0, lastProblem ?? AnyPlaceMessages.E1045(t.ProviderId, "no answer"));
	}

	private static void SafeDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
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
			DownloadedUtc = s.Now().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
			RecordChecked = p == null ? "" : p.Checked ?? ""
		};
		pf.Write(file);
	}
}
