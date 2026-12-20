using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.IO.Download;

public sealed class IgnDownloader
{
	private sealed record PartMeta(string? ETag, string? LastModified, long? Total);

	/// <summary>A tile that goes over its byte cap, or a disk that fills up: the file is dropped and the tile is not tried again.</summary>
	private sealed class LimitException : Exception
	{
		public Msg Problem { get; }

		public LimitException(Msg problem) : base(problem.ToString())
		{
			Problem = problem;
		}
	}

	/// <summary>The most a tile may have: the announced size plus the slack, or the cap for a tile of unknown size.</summary>
	public static long CapFor(IgnTile tile, DownloadOptions opt)
	{
		return tile.Size.HasValue ? tile.Size.Value + Math.Max(0, opt.SlackBytes) : opt.MaxUnknownBytes;
	}

	/// <summary>The bytes that must be free before a tile is requested: its announced size plus the space to keep.</summary>
	public static long SpaceNeeded(IgnTile tile, DownloadOptions opt)
	{
		return (tile.Size.HasValue ? tile.Size.Value : 0) + Math.Max(0, opt.KeepFreeBytes);
	}

	private readonly HttpClient _http;

	private readonly DownloadOptions _opt;

	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	private readonly Func<DateTime> _now;

	private long _bytesWindow;

	private DateTime _windowStart;

	private readonly RequestThrottle _throttle;

	public IgnDownloader(HttpClient http, DownloadOptions? options = null, Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTime>? now = null, RequestThrottle? throttle = null)
	{
		_http = http;
		_opt = options ?? new DownloadOptions();
		_delay = delay ?? ((Func<TimeSpan, CancellationToken, Task>)((TimeSpan t, CancellationToken ct) => Task.Delay(t, ct)));
		_now = now ?? ((Func<DateTime>)(() => DateTime.UtcNow));
		_windowStart = _now();
		_throttle = throttle ?? new RequestThrottle(_opt.MaxRequestsPerSecond, _delay, _now);
	}

	public static string SafeFileName(string name)
	{
		string fileName = Path.GetFileName(name.Replace('\\', '/'));
		if (fileName.Length == 0 || fileName != name || fileName.StartsWith(".") || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains(".."))
		{
			throw new IgnDownloadException(DownloadMessages.E604(name));
		}
		return fileName;
	}

	private Task ThrottleRequestAsync(CancellationToken ct)
	{
		return _throttle.WaitAsync(ct);
	}

	private async Task ThrottleBytesAsync(int n, CancellationToken ct)
	{
		if (_opt.MaxBytesPerSecond > 0)
		{
			_bytesWindow += n;
			double num = (double)_bytesWindow / (double)_opt.MaxBytesPerSecond;
			double totalSeconds = (_now() - _windowStart).TotalSeconds;
			if (num > totalSeconds + 0.05)
			{
				await _delay(TimeSpan.FromSeconds(num - totalSeconds), ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			if (_bytesWindow > _opt.MaxBytesPerSecond * 10)
			{
				_bytesWindow = 0L;
				_windowStart = _now();
			}
		}
	}

	public static string HashFile(string path, string algorithm)
	{
		using FileStream data = File.OpenRead(path);
		return Compat.ToHexString((algorithm == "md5") ? Compat.Md5(data) : Compat.Sha256(data)).ToLowerInvariant();
	}

	private static bool Matches(string path, IgnTile t, out string sha, out bool verified)
	{
		sha = HashFile(path, "sha256");
		verified = false;
		if (t.Sha256 != null)
		{
			verified = true;
			return string.Equals(sha, t.Sha256, StringComparison.OrdinalIgnoreCase);
		}
		if (t.Md5 != null)
		{
			verified = true;
			return string.Equals(HashFile(path, "md5"), t.Md5, StringComparison.OrdinalIgnoreCase);
		}
		if (!t.Size.HasValue || new FileInfo(path).Length == t.Size)
		{
			return ContentProblem(t.Name, path) == null;
		}
		return false;
	}

	public static string? ContentProblem(string name, string path)
	{
		string text = Path.GetExtension(name).ToLowerInvariant();
		bool flag;
		switch (text)
		{
		case ".tif":
		case ".tiff":
		case ".laz":
		case ".las":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return null;
		}
		byte[] array = new byte[4];
		int num;
		using (FileStream fileStream = File.OpenRead(path))
		{
			num = fileStream.Read(array, 0, 4);
		}
		if ((text == ".laz" || text == ".las") ? true : false)
		{
			if (num != 4 || array[0] != 76 || array[1] != 65 || array[2] != 83 || array[3] != 70)
			{
				return "it does not start with the LASF signature of a LAS / LAZ file";
			}
			return null;
		}
		bool num2 = num == 4 && array[0] == 73 && array[1] == 73 && (array[2] == 42 || array[2] == 43) && array[3] == 0;
		bool flag2 = num == 4 && array[0] == 77 && array[1] == 77 && array[2] == 0 && (array[3] == 42 || array[3] == 43);
		if (!(num2 || flag2))
		{
			return "it does not start with the header of a TIFF file";
		}
		return null;
	}

	public async Task<IReadOnlyList<DownloadResult>> DownloadAsync(IEnumerable<IgnTile> tiles, string outDir, Action<DownloadProgress>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		Directory.CreateDirectory(outDir);
		List<DownloadResult> results = new List<DownloadResult>();
		foreach (IgnTile t2 in tiles.OrderBy<IgnTile, string>((IgnTile t) => t.Name, StringComparer.Ordinal))
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				List<DownloadResult> list = results;
				list.Add(await DownloadOneAsync(t2, outDir, progress, ct).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (IgnDownloadException ex)
			{
				results.Add(new DownloadResult(t2, DownloadStatus.Failed, null, null, 0L, ChecksumVerified: false, 0, ex.Msg));
			}
		}
		return results;
	}

	public async Task<DownloadResult> DownloadOneAsync(IgnTile tile, string outDir, Action<DownloadProgress>? progress, CancellationToken ct)
	{
		string name = SafeFileName(tile.Name);
		string final = Path.Combine(outDir, name);
		string part = final + ".part";
		string meta = final + ".part.json";
		if (!Uri.TryCreate(tile.Url, UriKind.Absolute, out Uri uri) || (!(uri.Scheme == Uri.UriSchemeHttps) && (!_opt.AllowInsecureHttp || !(uri.Scheme == Uri.UriSchemeHttp))))
		{
			return new DownloadResult(tile, DownloadStatus.Failed, null, null, 0L, ChecksumVerified: false, 0, DownloadMessages.E604(tile.Url));
		}
		if (File.Exists(final) && Matches(final, tile, out string sha, out bool verified))
		{
			return new DownloadResult(tile, DownloadStatus.AlreadyPresent, final, sha, new FileInfo(final).Length, verified, 0, verified ? null : DownloadMessages.W606(name));
		}
		if (_opt.Offline)
		{
			return new DownloadResult(tile, DownloadStatus.Offline, null, null, 0L, ChecksumVerified: false, 0, DownloadMessages.E605(name));
		}
		if (File.Exists(final))
		{
			File.Delete(final);
		}
		long spaceNeeded = SpaceNeeded(tile, _opt) - (File.Exists(part) ? new FileInfo(part).Length : 0);
		if (_opt.HasSpace != null && !_opt.HasSpace(Math.Max(0, spaceNeeded), outDir))
		{
			return new DownloadResult(tile, DownloadStatus.Failed, null, null, 0L, ChecksumVerified: false, 0, DownloadMessages.E601("not enough free disk space (" + SpaceNeeded(tile, _opt).ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes needed)", name));
		}
		Msg last = null;
		bool resumedAny = false;
		for (int attempt = 1; attempt <= _opt.MaxAttempts; attempt++)
		{
			ct.ThrowIfCancellationRequested();
			TimeSpan? retryAfter = null;
			try
			{
				await ThrottleRequestAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
				(bool, bool, int, TimeSpan?, Msg) obj = await FetchOnceAsync(tile, uri, part, meta, attempt, progress, ct).ConfigureAwait(continueOnCapturedContext: false);
				bool item = obj.Item1;
				bool item2 = obj.Item2;
				int item3 = obj.Item3;
				TimeSpan? item4 = obj.Item4;
				Msg item5 = obj.Item5;
				resumedAny = resumedAny || item2;
				retryAfter = item4;
				string text;
				bool flag;
				if (item)
				{
					text = HashFile(part, "sha256");
					flag = false;
					if (tile.Sha256 != null)
					{
						flag = true;
						if (string.Equals(text, tile.Sha256, StringComparison.OrdinalIgnoreCase))
						{
							goto IL_04bd;
						}
						last = DownloadMessages.E602(name, tile.Sha256, text);
						DeletePart(part, meta);
					}
					else if (tile.Md5 != null)
					{
						flag = true;
						string text2 = HashFile(part, "md5");
						if (string.Equals(text2, tile.Md5, StringComparison.OrdinalIgnoreCase))
						{
							goto IL_04bd;
						}
						last = DownloadMessages.E602(name, tile.Md5, text2);
						DeletePart(part, meta);
					}
					else
					{
						if (!tile.Size.HasValue || new FileInfo(part).Length == tile.Size)
						{
							goto IL_04bd;
						}
						last = DownloadMessages.E601($"size {new FileInfo(part).Length} instead of {tile.Size}", name);
						DeletePart(part, meta);
					}
				}
				else
				{
					last = item5;
					if (item3 >= 400 && item3 < 500 && item3 != 408 && item3 != 429 && item3 != 416)
					{
						break;
					}
				}
				goto end_IL_01d7;
				IL_04bd:
				if (flag)
				{
					goto IL_0501;
				}
				string text3 = ContentProblem(name, part);
				if (text3 == null)
				{
					goto IL_0501;
				}
				last = DownloadMessages.E608(name, text3);
				DeletePart(part, meta);
				goto end_IL_01d7;
				IL_0501:
				Compat.MoveFile(part, final, overwrite: true);
				if (File.Exists(meta))
				{
					File.Delete(meta);
				}
				progress?.Invoke(new DownloadProgress(name, new FileInfo(final).Length, new FileInfo(final).Length, attempt, "done"));
				return new DownloadResult(tile, resumedAny ? DownloadStatus.Resumed : DownloadStatus.Downloaded, final, text, new FileInfo(final).Length, flag, attempt, flag ? null : DownloadMessages.W606(name));
				end_IL_01d7:;
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw;
			}
			catch (LimitException limit)
			{
				DeletePart(part, meta);
				return new DownloadResult(tile, DownloadStatus.Failed, null, null, 0L, ChecksumVerified: false, attempt, limit.Problem);
			}
			catch (HttpRequestException ex2)
			{
				last = DownloadMessages.E601(ex2.Message, name);
			}
			catch (IOException ex3)
			{
				last = DownloadMessages.E601(ex3.Message, name);
			}
			catch (TaskCanceledException)
			{
				last = DownloadMessages.E601("timeout", name);
			}
			if (attempt < _opt.MaxAttempts)
			{
				TimeSpan arg = retryAfter ?? TimeSpan.FromSeconds(Math.Min(_opt.BackoffMax.TotalSeconds, _opt.BackoffBase.TotalSeconds * Math.Pow(2.0, attempt - 1)));
				progress?.Invoke(new DownloadProgress(name, File.Exists(part) ? new FileInfo(part).Length : 0, tile.Size, attempt, System.FormattableString.Invariant($"retry in {arg.TotalSeconds:F1} s")));
				await _delay(arg, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		return new DownloadResult(tile, DownloadStatus.Failed, null, null, File.Exists(part) ? new FileInfo(part).Length : 0, ChecksumVerified: false, _opt.MaxAttempts, last);
	}

	private static void DeletePart(string part, string meta)
	{
		try
		{
			if (File.Exists(part))
			{
				File.Delete(part);
			}
			if (File.Exists(meta))
			{
				File.Delete(meta);
			}
		}
		catch (IOException)
		{
		}
	}

	private async Task<(bool ok, bool resumed, int status, TimeSpan? retryAfter, Msg? msg)> FetchOnceAsync(IgnTile tile, Uri uri, string part, string meta, int attempt, Action<DownloadProgress>? progress, CancellationToken ct)
	{
		string fileName = Path.GetFileName(part);
		string name = fileName.Substring(0, fileName.Length - 5);
		long have = (File.Exists(part) ? new FileInfo(part).Length : 0);
		PartMeta partMeta = null;
		if (have > 0 && File.Exists(meta))
		{
			try
			{
				partMeta = JsonSerializer.Deserialize<PartMeta>(File.ReadAllText(meta));
			}
			catch (JsonException)
			{
			}
		}
		if (have > 0 && partMeta == null)
		{
			DeletePart(part, meta);
			have = 0L;
		}
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, uri);
		req.Headers.UserAgent.ParseAdd(_opt.UserAgent);
		if (have > 0)
		{
			req.Headers.Range = new RangeHeaderValue(have, null);
			if (partMeta.ETag != null)
			{
				req.Headers.TryAddWithoutValidation("If-Range", partMeta.ETag);
			}
			else if (partMeta.LastModified != null)
			{
				req.Headers.TryAddWithoutValidation("If-Range", partMeta.LastModified);
			}
		}
		using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(continueOnCapturedContext: false);
		int code = (int)resp.StatusCode;
		TimeSpan? timeSpan = null;
		RetryConditionHeaderValue retryAfter = resp.Headers.RetryAfter;
		if (retryAfter != null)
		{
			timeSpan = retryAfter.Delta ?? (retryAfter.Date.HasValue ? new TimeSpan?(retryAfter.Date.Value - new DateTimeOffset(_now())) : null);
		}
		if (timeSpan < TimeSpan.Zero)
		{
			timeSpan = TimeSpan.Zero;
		}
		if (code == 416 && have > 0)
		{
			if (resp.Content.Headers.ContentRange?.Length == have)
			{
				return (ok: true, resumed: true, status: code, retryAfter: null, msg: null);
			}
			DeletePart(part, meta);
			return (ok: false, resumed: false, status: code, retryAfter: TimeSpan.Zero, msg: DownloadMessages.E601("HTTP 416", name));
		}
		if (!resp.IsSuccessStatusCode)
		{
			return (ok: false, resumed: false, status: code, retryAfter: timeSpan, msg: DownloadMessages.E601($"HTTP {code}", name));
		}
		bool resumed = false;
		FileMode mode = FileMode.Create;
		if (code == 206 && have > 0)
		{
			ContentRangeHeaderValue? contentRange = resp.Content.Headers.ContentRange;
			if (contentRange == null || contentRange.From != have)
			{
				DeletePart(part, meta);
				return (ok: false, resumed: false, status: code, retryAfter: TimeSpan.Zero, msg: DownloadMessages.E601("the server resumed at the wrong offset", name));
			}
			mode = FileMode.Append;
			resumed = true;
		}
		else if (have > 0)
		{
			DeletePart(part, meta);
			have = 0L;
		}
		long? num = resp.Content.Headers.ContentRange?.Length;
		long? obj;
		if (!num.HasValue)
		{
			long? contentLength = resp.Content.Headers.ContentLength;
			if (contentLength.HasValue)
			{
				long cl = contentLength.GetValueOrDefault();
				obj = cl + ((mode == FileMode.Append) ? have : 0);
			}
			else
			{
				obj = null;
			}
		}
		else
		{
			obj = num;
		}
		long? totalLen = obj;
		long cap = CapFor(tile, _opt);
		if (totalLen.HasValue && totalLen.Value > cap)
		{
			throw new LimitException(DownloadMessages.E601("the server announces " + totalLen.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes, more than the limit of " + cap.ToString(System.Globalization.CultureInfo.InvariantCulture), name));
		}
		File.WriteAllText(meta, JsonSerializer.Serialize(new PartMeta(resp.Headers.ETag?.ToString(), resp.Content.Headers.LastModified?.ToString("R", System.Globalization.CultureInfo.InvariantCulture), totalLen)));
		using Stream net = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		using FileStream fs = new FileStream(part, mode, FileAccess.Write, FileShare.Read, _opt.BufferSize, FileOptions.Asynchronous);
		byte[] buf = new byte[_opt.BufferSize];
		long written = ((mode == FileMode.Append) ? have : 0);
		long sinceSpaceCheck = 0;
		try
		{
			while (true)
			{
				int num2;
				int i = (num2 = await net.ReadAsync(buf.AsMemory(0, buf.Length), ct).ConfigureAwait(continueOnCapturedContext: false));
				if (num2 <= 0)
				{
					break;
				}
				if (written + i > cap)
				{
					throw new LimitException(DownloadMessages.E601("the answer is larger than announced (the limit is " + cap.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes)", name));
				}
				sinceSpaceCheck += i;
				if (sinceSpaceCheck >= 64L * 1024 * 1024)
				{
					sinceSpaceCheck = 0;
					if (_opt.HasSpace != null && !_opt.HasSpace(Math.Max(0, _opt.KeepFreeBytes), Path.GetDirectoryName(part) ?? "."))
					{
						throw new LimitException(DownloadMessages.E601("the disk is full (less than " + Math.Max(0, _opt.KeepFreeBytes).ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes left)", name));
					}
				}
				await fs.WriteAsync(buf.AsMemory(0, i), ct).ConfigureAwait(continueOnCapturedContext: false);
				written += i;
				progress?.Invoke(new DownloadProgress(name, written, totalLen ?? tile.Size, attempt, resumed ? "resuming" : "downloading"));
				await ThrottleBytesAsync(i, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		finally
		{
			await fs.FlushAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
		}
		if (totalLen.HasValue && written != totalLen)
		{
			return (ok: false, resumed: resumed, status: code, retryAfter: null, msg: DownloadMessages.E601($"the connection ended after {written} of {totalLen} bytes", name));
		}
		return (ok: true, resumed: resumed, status: code, retryAfter: null, msg: null);
	}
}
