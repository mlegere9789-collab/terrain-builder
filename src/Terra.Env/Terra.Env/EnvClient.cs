using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using Terra.Core;

namespace Terra.Env;

/// <summary>An answer of the network layer.</summary>
public sealed class EnvHttpResponse
{
	public int Status { get; set; }

	public string Body { get; set; } = "";

	/// <summary>The Retry-After header in seconds, or 0 when the transport does not report it.</summary>
	public int RetryAfterSeconds { get; set; }
}

/// <summary>A network failure (no connection, timeout, answer too big, bad certificate).</summary>
public sealed class EnvTransportException : Exception
{
	public EnvTransportException(string message)
		: base(message)
	{
	}
}

/// <summary>The only way bytes leave the computer. Tests replace it; the real one is <see cref="HttpEnvTransport"/>.</summary>
public interface IEnvTransport
{
	EnvHttpResponse Get(Uri url, string userAgent, int timeoutSeconds, long maxBytes, CancellationToken ct);
}

/// <summary>An answer that grows past the limit stops the download.</summary>
internal sealed class LimitedStream : MemoryStream
{
	private readonly long _max;

	public LimitedStream(long max)
	{
		_max = max;
	}

	public override void Write(byte[] buffer, int offset, int count)
	{
		if (Length + count > _max)
		{
			throw new EnvTransportException("the answer is larger than the limit of " + (_max / 1024).ToString(CultureInfo.InvariantCulture) + " KB");
		}
		base.Write(buffer, offset, count);
	}
}

/// <summary>
/// The real network layer: the place module's <see cref="Terra.AnyPlace.HttpBlobGet"/> (one HTTP implementation for the whole plug-in), on a client that
/// does not follow redirects, so that no request can leave for an address the registry does not know. A redirect is reported as a failure.
/// </summary>
public sealed class HttpEnvTransport : IEnvTransport
{
	private static readonly Lazy<Terra.AnyPlace.HttpBlobGet> Default = new Lazy<Terra.AnyPlace.HttpBlobGet>(() => new Terra.AnyPlace.HttpBlobGet(new System.Net.Http.HttpClient(CreateHandler()) { Timeout = Timeout.InfiniteTimeSpan }, null, 0, Terra.Core.NetPurpose.Env, () => true));

	private readonly Terra.AnyPlace.IBlobGet _blob;

	public HttpEnvTransport()
	{
		_blob = Default.Value;
	}

	/// <summary>For tests and hosts that bring their own HTTP stack (an in-process handler); the real one is <see cref="CreateHandler"/>.</summary>
	internal HttpEnvTransport(Terra.AnyPlace.IBlobGet blob)
	{
		_blob = blob;
	}

	/// <summary>The handler of the real client: no automatic redirects (a redirect is a failure), the system proxy.</summary>
	internal static System.Net.Http.HttpClientHandler CreateHandler()
	{
#if TERRA_NETFX
		System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
#endif
		return Terra.Core.SafeHttp.NewHandler();
	}

	public EnvHttpResponse Get(Uri url, string userAgent, int timeoutSeconds, long maxBytes, CancellationToken ct)
	{
		if (url == null || url.Scheme != Uri.UriSchemeHttps)
		{
			throw new EnvTransportException("the address is not https");
		}
		using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
		{
			timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)));
			try
			{
				using (LimitedStream ms = new LimitedStream(maxBytes))
				{
					Dictionary<string, string> headers = new Dictionary<string, string> { ["User-Agent"] = userAgent, ["Accept"] = "application/json" };
					Terra.AnyPlace.BlobResult r = _blob.GetAsync(url, headers, 0, ms, timeout.Token).GetAwaiter().GetResult();
					if (r.Status == 495)
					{
						throw new EnvTransportException("the service answered from an address that is not https");
					}
					return new EnvHttpResponse { Status = r.Status, Body = new UTF8Encoding(false).GetString(ms.ToArray()) };
				}
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				throw new EnvTransportException("no answer within " + timeoutSeconds.ToString(CultureInfo.InvariantCulture) + " seconds");
			}
			catch (HttpRequestException ex)
			{
				throw new EnvTransportException(ex.InnerException != null ? ex.InnerException.Message : ex.Message);
			}
			catch (IOException ex)
			{
				throw new EnvTransportException(ex.Message);
			}
		}
	}
}

/// <summary>Whether the network may be used.</summary>
public enum EnvAccess
{
	Allowed,
	NoConsent,
	Offline,
}

/// <summary>The rule of the consent gate: offline mode wins over consent, and no consent means no network.</summary>
public static class EnvConsent
{
	public static EnvAccess Decide(bool onlineConsent, bool offlineMode)
	{
		if (offlineMode)
		{
			return EnvAccess.Offline;
		}
		// the one gate of the plug-in: the site report's own switch decides for the site report
		return Terra.Core.NetworkGate.IsOpen(Terra.Core.NetPurpose.Env, onlineConsent) ? EnvAccess.Allowed : EnvAccess.NoConsent;
	}

	public static EnvAccess Decide(EnvOptions o)
	{
		return Decide(o.OnlineConsent, o.OfflineMode);
	}
}

/// <summary>Where an answer came from.</summary>
public enum EnvOrigin
{
	Network,
	/// <summary>A saved copy that is still fresh.</summary>
	Cache,
	/// <summary>A saved copy older than its freshness (offline, no consent, or the service did not answer).</summary>
	StaleCache,
}

/// <summary>An answer of a provider with where it came from.</summary>
public sealed class EnvFetch
{
	public string ProviderId { get; set; } = "";

	public string Url { get; set; } = "";

	public string Body { get; set; } = "";

	public EnvOrigin Origin { get; set; }

	public DateTime RetrievedUtc { get; set; }

	/// <summary>The warning that explains a stale copy, or null.</summary>
	public Msg Warning { get; set; }
}

/// <summary>One line of the network log: what was asked, of whom, and what came of it.</summary>
public sealed class EnvRequestRecord
{
	public string ProviderId { get; set; } = "";

	public string Host { get; set; } = "";

	public string Url { get; set; } = "";

	/// <summary>"network", "cache", "stale-cache", "blocked-no-consent", "blocked-offline", "refused" or "failed".</summary>
	public string Outcome { get; set; } = "";

	public string Detail { get; set; } = "";

	public string Utc { get; set; } = "";
}

/// <summary>What a client needs.</summary>
public sealed class EnvClientOptions
{
	public bool OnlineConsent { get; set; }

	public bool OfflineMode { get; set; }

	/// <summary>Ask again even when a fresh saved copy exists.</summary>
	public bool RefreshData { get; set; }

	public EnvCache Cache { get; set; }

	public IEnvTransport Transport { get; set; }

	public Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

	public Action<int> Sleep { get; set; } = (int ms) => Thread.Sleep(ms);

	public int TimeoutSeconds { get; set; } = 20;

	/// <summary>A generic client name; it never carries a name, an address or a path of the person.</summary>
	public string UserAgent { get; set; } = "TerrainBuilder-Env/" + Terra.Core.ProductVersion.Short;

	/// <summary>How many times a request is repeated after a 429 or a 5xx answer.</summary>
	public int Retries { get; set; } = 1;

	public static EnvClientOptions From(EnvOptions o, EnvCache cache, IEnvTransport transport)
	{
		return new EnvClientOptions
		{
			OnlineConsent = o.OnlineConsent,
			OfflineMode = o.OfflineMode,
			RefreshData = o.RefreshData,
			Cache = cache,
			Transport = transport,
			TimeoutSeconds = o.TimeoutSeconds
		};
	}
}

/// <summary>
/// The one gate of every online request of the module. A request goes out only when (1) its address belongs to a registered provider (https, exact host
/// and path prefix), (2) a fresh saved copy does not already answer it, (3) the person agreed to online use and offline mode is off. In every other
/// case the saved copy is used, even if old, and a clear message says why; with no saved copy the request fails with that message and nothing is sent.
/// </summary>
public sealed class EnvClient
{
	private readonly EnvClientOptions _o;

	private readonly Dictionary<string, DateTime> _last = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

	private readonly List<EnvRequestRecord> _log = new List<EnvRequestRecord>();

	public IReadOnlyList<EnvRequestRecord> Log => _log;

	/// <summary>How many requests really went to the network.</summary>
	public int NetworkCalls => _log.Count((EnvRequestRecord r) => r.Outcome == "network");

	public EnvClientOptions Options => _o;

	public EnvClient(EnvClientOptions options)
	{
		_o = options ?? throw new ArgumentNullException("options");
	}

	private void Record(EnvProvider p, string url, string outcome, string detail = "")
	{
		_log.Add(new EnvRequestRecord
		{
			ProviderId = p?.Id ?? "",
			Host = p?.Host ?? "",
			Url = url,
			Outcome = outcome,
			Detail = detail,
			Utc = EnvCacheEntry.Stamp(_o.UtcNow())
		});
	}

	/// <summary>Answers a request from the saved copies or the network, within the rules of the gate. Throws <see cref="TerraException"/> with a message of the module when it cannot.</summary>
	/// <param name="url">The full address.</param>
	/// <param name="topic">What the answer is for (named in messages).</param>
	/// <param name="freshHours">How long a saved copy counts as fresh; 0 uses the provider's value.</param>
	/// <param name="accept">Reads the body (and may keep what it reads). It runs on every body before the body is returned or saved; when it throws, a network answer is not saved and a saved copy is deleted.</param>
	public EnvFetch Get(string url, string topic, int freshHours, CancellationToken ct, Action<string> accept = null)
	{
		ct.ThrowIfCancellationRequested();
		Uri uri;
		if (url == null || url.Length > 4000 || !Uri.TryCreate(url, UriKind.Absolute, out uri))
		{
			Record(null, url ?? "", "refused", "not an address");
			throw new TerraException(EnvMessages.Refused("the address is not valid"));
		}
		EnvProvider p = EnvProviderRegistry.Owner(uri);
		if (p == null)
		{
			Record(null, uri.GetLeftPart(UriPartial.Path), "refused", "no provider owns this address");
			throw new TerraException(EnvMessages.Refused(uri.Host + " is not a registered data provider, or the address is not https"));
		}
		EnvCacheEntry entry = null;
		bool haveCopy = _o.Cache != null && _o.Cache.TryGet(p.Id, url, out entry);
		int hours = freshHours > 0 ? freshHours : p.FreshHours;
		DateTime now = _o.UtcNow();
		if (haveCopy && accept != null && !Readable(accept, entry.Body))
		{
			_o.Cache.Remove(p.Id, url);
			haveCopy = false;
			entry = null;
		}
		if (haveCopy && !_o.RefreshData && now - entry.Retrieved < TimeSpan.FromHours(hours) && now >= entry.Retrieved)
		{
			Record(p, url, "cache");
			return new EnvFetch { ProviderId = p.Id, Url = url, Body = entry.Body, Origin = EnvOrigin.Cache, RetrievedUtc = entry.Retrieved };
		}
		EnvAccess access = EnvConsent.Decide(_o.OnlineConsent, _o.OfflineMode);
		if (access != EnvAccess.Allowed)
		{
			if (haveCopy)
			{
				Record(p, url, "stale-cache", access == EnvAccess.Offline ? "offline mode" : "no consent");
				return Stale(p, url, entry, topic, access == EnvAccess.Offline ? "offline mode" : "online use is not allowed");
			}
			Record(p, url, access == EnvAccess.Offline ? "blocked-offline" : "blocked-no-consent");
			throw new TerraException(access == EnvAccess.Offline ? EnvMessages.Offline(topic) : EnvMessages.NoConsent(p.Name, p.Host));
		}
		if (_o.Transport == null)
		{
			throw new InvalidOperationException("no transport");
		}
		Terra.Core.NetworkGate.Record(Terra.Core.NetPurpose.Env, p.Host);
		string failure = "";
		Uri current = uri;
		EnvProvider owner = p;
		int attempts = 0;
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			Throttle(owner);
			EnvHttpResponse resp;
			try
			{
				resp = _o.Transport.Get(current, _o.UserAgent, _o.TimeoutSeconds, owner.MaxBytes, ct);
			}
			catch (EnvTransportException ex)
			{
				failure = ex.Message;
				break;
			}
			_last[owner.Host] = _o.UtcNow();
			if (resp.Status >= 300 && resp.Status < 400)
			{
				failure = "HTTP " + resp.Status.ToString(CultureInfo.InvariantCulture) + " (the service redirected; redirects are not followed)";
				break;
			}
			if (resp.Status >= 200 && resp.Status < 300)
			{
				if (string.IsNullOrWhiteSpace(resp.Body))
				{
					failure = "the answer was empty";
					break;
				}
				if (accept != null)
				{
					try
					{
						accept(resp.Body);
					}
					catch (TerraException)
					{
						Record(p, url, "failed", "the answer could not be read");
						if (haveCopy && Readable(accept, entry.Body))
						{
							return Stale(p, url, entry, topic, "the answer could not be read");
						}
						throw;
					}
				}
				Record(p, url, "network", resp.Body.Length.ToString(CultureInfo.InvariantCulture) + " characters");
				EnvCacheEntry e = new EnvCacheEntry { ProviderId = p.Id, Url = url, RetrievedUtc = EnvCacheEntry.Stamp(_o.UtcNow()), Status = resp.Status, Body = resp.Body };
				_o.Cache?.Put(e);
				return new EnvFetch { ProviderId = p.Id, Url = url, Body = resp.Body, Origin = EnvOrigin.Network, RetrievedUtc = e.Retrieved };
			}
			failure = "HTTP " + resp.Status.ToString(CultureInfo.InvariantCulture) + Reason(resp.Body);
			if ((resp.Status == 429 || resp.Status >= 500) && attempts < _o.Retries)
			{
				attempts++;
				_o.Sleep(Math.Min(10000, resp.RetryAfterSeconds > 0 ? resp.RetryAfterSeconds * 1000 : 2000));
				continue;
			}
			break;
		}
		Record(p, url, "failed", failure);
		if (haveCopy)
		{
			return Stale(p, url, entry, topic, failure);
		}
		throw new TerraException(EnvMessages.NetworkFailure(p.Name, failure));
	}

	private static bool Readable(Action<string> accept, string body)
	{
		try
		{
			accept(body);
			return true;
		}
		catch (TerraException)
		{
			return false;
		}
	}

	private EnvFetch Stale(EnvProvider p, string url, EnvCacheEntry entry, string topic, string why)
	{
		return new EnvFetch
		{
			ProviderId = p.Id,
			Url = url,
			Body = entry.Body,
			Origin = EnvOrigin.StaleCache,
			RetrievedUtc = entry.Retrieved,
			Warning = EnvMessages.StaleCopy(topic, entry.Retrieved.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), why)
		};
	}

	private void Throttle(EnvProvider p)
	{
		if (_last.TryGetValue(p.Host, out DateTime last))
		{
			int wait = p.MinIntervalMs - (int)(_o.UtcNow() - last).TotalMilliseconds;
			if (wait > 0)
			{
				_o.Sleep(wait);
			}
		}
	}

	/// <summary>The reason a service gives in an error body ({"error":true,"reason":"..."}), cut short and cleaned, or "".</summary>
	internal static string Reason(string body)
	{
		if (string.IsNullOrWhiteSpace(body))
		{
			return "";
		}
		try
		{
			using (JsonDocument d = JsonDocument.Parse(body))
			{
				if (d.RootElement.ValueKind == JsonValueKind.Object)
				{
					foreach (string name in new[] { "reason", "message", "error" })
					{
						if (d.RootElement.TryGetProperty(name, out JsonElement r) && r.ValueKind == JsonValueKind.String)
						{
							return ": " + Clean(r.GetString());
						}
					}
				}
			}
		}
		catch (JsonException)
		{
		}
		return "";
	}

	private static string Clean(string s)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char c in s ?? "")
		{
			sb.Append(char.IsControl(c) ? ' ' : c);
			if (sb.Length >= 200)
			{
				break;
			}
		}
		return sb.ToString().Trim();
	}
}

/// <summary>
/// Lets the place module's place search (<see cref="Terra.AnyPlace.PlaceResolver"/>, which asks OpenStreetMap Nominatim) go through the same gate as every
/// other request: registry, consent, offline mode, saved copies and throttling. The place module keeps its own parsing and its own rules.
/// </summary>
public sealed class EnvGateHttpGet : Terra.Geodesy.IHttpGet
{
	private readonly EnvClient _client;

	/// <summary>The message of the gate when it refused or could not answer the last request (no consent, offline mode, network failure), else null.</summary>
	public Msg LastRefusal { get; private set; }

	public EnvGateHttpGet(EnvClient client)
	{
		_client = client;
	}

	public System.Threading.Tasks.Task<Terra.Geodesy.HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
	{
		try
		{
			EnvFetch f = _client.Get(url.AbsoluteUri, "place search", 0, ct);
			return System.Threading.Tasks.Task.FromResult(new Terra.Geodesy.HttpResult(200, f.Body));
		}
		catch (TerraException ex)
		{
			LastRefusal = ex.Msg;
			throw new Terra.Geodesy.GeocoderException(ex.Msg.Text);
		}
	}
}
