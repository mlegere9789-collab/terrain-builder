using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>Settings and services for finding data: consent, the web, the cache, keys and limits.</summary>
public sealed class SelectionContext
{
	/// <summary>The user switched on online access. Without it, only names that can be computed offline are produced.</summary>
	public bool OnlineAllowed { get; set; }

	public IHttpGet Http { get; set; }

	/// <summary>Folder for answers worth keeping (listings, catalogues). Null = memory only.</summary>
	public string CacheDir { get; set; }

	/// <summary>Seconds to wait between two requests to the same service (politeness).</summary>
	public double MinIntervalSeconds { get; set; } = 0.25;

	/// <summary>Hard cap on web requests for one search.</summary>
	public int MaxRequests { get; set; } = 400;

	/// <summary>API keys by provider id (never stored by this class beyond the search).</summary>
	public IDictionary<string, string> ApiKeys { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (t, ct) => Task.Delay(t, ct);

	public Action<string> Progress { get; set; }

	public string UserAgent { get; set; } = "TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (AnyPlace data finder)";

	public int MaxAgeDays { get; set; } = 30;

	public Func<DateTime> Now { get; set; } = () => DateTime.UtcNow;

	/// <summary>The folder of the user's profile where answers are kept (never the shared temporary folder).</summary>
	public static string DefaultCacheFolder()
	{
		string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		if (string.IsNullOrEmpty(baseDir))
		{
			baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
		}
		return Path.Combine(baseDir, "TerrainBuilder", "finder-cache");
	}
}

/// <summary>Throttled, cached, https-only GET used by the selectors.</summary>
internal sealed class Fetcher
{
	private readonly SelectionContext _c;

	private readonly Dictionary<string, string> _memory = new Dictionary<string, string>(StringComparer.Ordinal);

	private DateTime _last = DateTime.MinValue;

	public int Requests { get; private set; }

	public bool CapReached { get; private set; }

	public Fetcher(SelectionContext c)
	{
		_c = c;
	}

	public static void RequireHttps(string url, string providerId)
	{
		Uri u;
		if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps)
		{
			throw new TerraException(AnyPlaceMessages.E1045(providerId, "only https addresses are used (" + url + ")"));
		}
	}

	/// <summary>Every address the finder asks for must be on a host the provider record names (a link handed back by a server is not trusted to point elsewhere).</summary>
	public static void RequireProviderHost(string url, string providerId)
	{
		Provider p = ProviderRegistry.ById(providerId);
		Uri u;
		if (p != null && Uri.TryCreate(url, UriKind.Absolute, out u) && !ProviderHosts.IsAllowedFor(p, u.Host))
		{
			throw new TerraException(AnyPlaceMessages.E1045(providerId, "the address is on " + u.Host + ", a host this provider does not name"));
		}
	}

	private const long MemoryCapBytes = 64L * 1024 * 1024;

	private long _memoryBytes;

	public void RequireOnline(string url)
	{
		if (!_c.OnlineAllowed || _c.Http == null)
		{
			string host = url;
			Uri u;
			if (Uri.TryCreate(url, UriKind.Absolute, out u))
			{
				host = u.Host;
			}
			throw new TerraException(AnyPlaceMessages.W1044(host));
		}
	}

	private static string BodyHash(string body)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return TileDownloader.Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(body ?? "")));
		}
	}

	private void Remember(string url, string body)
	{
		long size = (body ?? "").Length * 2L;
		if (_memoryBytes + size > MemoryCapBytes)
		{
			_memory.Clear();
			_memoryBytes = 0;
		}
		_memory[url] = body;
		_memoryBytes += size;
	}

	private string CachePath(string url)
	{
		byte[] h;
		using (SHA256 sha = SHA256.Create())
		{
			h = sha.ComputeHash(Encoding.UTF8.GetBytes(url));
		}
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < 12; i++)
		{
			sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
		}
		return Path.Combine(_c.CacheDir, sb.ToString() + ".txt");
	}

	/// <summary>Returns the body of the address; cached answers are used first and are not counted as requests.</summary>
	public async Task<string> GetAsync(string url, string providerId, CancellationToken ct, bool cache = true)
	{
		RequireHttps(url, providerId);
		RequireProviderHost(url, providerId);
		string body;
		if (_memory.TryGetValue(url, out body))
		{
			return body;
		}
		if (cache && !string.IsNullOrEmpty(_c.CacheDir))
		{
			string p = CachePath(url);
			try
			{
				if (File.Exists(p) && File.Exists(p + ".sha256") && (_c.Now() - File.GetLastWriteTimeUtc(p)).TotalDays <= _c.MaxAgeDays)
				{
					body = File.ReadAllText(p, Encoding.UTF8);
					// an answer is trusted only when it still has the checksum written with it (a file changed by someone else is ignored)
					if (string.Equals(BodyHash(body), File.ReadAllText(p + ".sha256", Encoding.UTF8).Trim(), StringComparison.OrdinalIgnoreCase))
					{
						Remember(url, body);
						return body;
					}
				}
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
		RequireOnline(url);
		if (Requests >= _c.MaxRequests)
		{
			CapReached = true;
			throw new RequestCapException();
		}
		ct.ThrowIfCancellationRequested();
		double wait = _c.MinIntervalSeconds - (_c.Now() - _last).TotalSeconds;
		if (wait > 0.0 && _last != DateTime.MinValue)
		{
			await _c.Delay(TimeSpan.FromSeconds(wait), ct).ConfigureAwait(false);
		}
		Requests++;
		_last = _c.Now();
		Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			["User-Agent"] = _c.UserAgent,
			["Accept"] = "application/json, application/xml, text/xml, */*"
		};
		HttpResult r;
		try
		{
			r = await _c.Http.GetAsync(new Uri(url), headers, ct).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex) when (ex is System.Net.Http.HttpRequestException || ex is IOException || ex is TimeoutException)
		{
			throw new TerraException(AnyPlaceMessages.E1045(providerId, ex.Message));
		}
		if (r == null || r.Status != 200 || r.Body == null)
		{
			throw new TerraException(AnyPlaceMessages.E1045(providerId, "HTTP " + (r == null ? "none" : r.Status.ToString(CultureInfo.InvariantCulture)) + " for " + url));
		}
		Remember(url, r.Body);
		if (cache && !string.IsNullOrEmpty(_c.CacheDir))
		{
			try
			{
				Directory.CreateDirectory(_c.CacheDir);
				File.WriteAllText(CachePath(url), r.Body, new UTF8Encoding(false));
				File.WriteAllText(CachePath(url) + ".sha256", BodyHash(r.Body), new UTF8Encoding(false));
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
		return r.Body;
	}
}

/// <summary>Thrown inside a search when the request cap is reached; caught by the selector, which marks the result as truncated.</summary>
internal sealed class RequestCapException : Exception
{
}
