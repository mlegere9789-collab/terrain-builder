using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Core;

/// <summary>
/// The one way the plug-in builds a web client and reads an answer: no Windows credentials, redirects followed only by us (https, a host the caller allows),
/// the answer read up to a byte cap. Nothing else in the plug-in creates an <see cref="HttpClientHandler"/>.
/// </summary>
public static class SafeHttp
{
	public const int MaxRedirects = 5;

	/// <summary>A handler that never sends the user's Windows account (no UseDefaultCredentials) and does not follow redirects by itself.</summary>
	public static HttpClientHandler NewHandler()
	{
#if TERRA_NETFX
		System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
#endif
		HttpClientHandler h = new HttpClientHandler { AllowAutoRedirect = false, UseDefaultCredentials = false };
#if !TERRA_NETFX
		// a password-protected company proxy is answered with the user's sign-in; the destination server never receives it
		h.DefaultProxyCredentials = System.Net.CredentialCache.DefaultCredentials;
#endif
		return h;
	}

	/// <summary>A client on <see cref="NewHandler"/> that follows at most 5 redirects, each to https and to a host <paramref name="redirectOk"/> accepts (default: same site).</summary>
	public static HttpClient NewClient(TimeSpan timeout, Func<Uri, Uri, bool> redirectOk = null)
	{
		return new HttpClient(new CheckedRedirectHandler(NewHandler(), redirectOk ?? SameSiteHttps)) { Timeout = timeout };
	}

	private sealed class CheckedRedirectHandler : DelegatingHandler
	{
		private readonly Func<Uri, Uri, bool> _ok;

		public CheckedRedirectHandler(HttpMessageHandler inner, Func<Uri, Uri, bool> ok) : base(inner)
		{
			_ok = ok;
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			Uri origin = request.RequestUri;
			HttpResponseMessage resp = await base.SendAsync(request, ct).ConfigureAwait(false);
			for (int hop = 0; hop < MaxRedirects; hop++)
			{
				int status = (int)resp.StatusCode;
				if (!(status == 301 || status == 302 || status == 303 || status == 307 || status == 308) || resp.Headers.Location == null || request.Method != HttpMethod.Get)
				{
					return resp;
				}
				Uri next = resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(request.RequestUri, resp.Headers.Location);
				if (next.Scheme != Uri.UriSchemeHttps || !_ok(origin, next))
				{
					resp.Dispose();
					throw new HttpRequestException("the server redirected to a host that is not allowed (" + next.Host + ")");
				}
				resp.Dispose();
				HttpRequestMessage following = new HttpRequestMessage(HttpMethod.Get, next);
				foreach (KeyValuePair<string, IEnumerable<string>> h in request.Headers)
				{
					if (!string.Equals(h.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
					{
						following.Headers.TryAddWithoutValidation(h.Key, h.Value);
					}
				}
				request = following;
				resp = await base.SendAsync(request, ct).ConfigureAwait(false);
			}
			return resp;
		}
	}

	/// <summary>Same site (last two labels of the host) and https on both ends.</summary>
	public static bool SameSiteHttps(Uri from, Uri to)
	{
		if (from == null || to == null || to.Scheme != Uri.UriSchemeHttps)
		{
			return false;
		}
		return string.Equals(SiteOf(from.Host), SiteOf(to.Host), StringComparison.OrdinalIgnoreCase);
	}

	public static string SiteOf(string host)
	{
		string[] parts = (host ?? "").ToLowerInvariant().Split('.');
		if (parts.Length <= 2)
		{
			return string.Join(".", parts);
		}
		string sld = parts[parts.Length - 2];
		bool generic = parts[parts.Length - 1].Length == 2 && (sld == "co" || sld == "com" || sld == "gov" || sld == "gob" || sld == "org" || sld == "ac" || sld == "edu" || sld == "net");
		int take = generic ? 3 : 2;
		string[] last = new string[take];
		Array.Copy(parts, parts.Length - take, last, 0, take);
		return string.Join(".", last);
	}

	/// <summary>Reads the whole body but stops with an exception when it is larger than <paramref name="maxBytes"/> (declared or actual).</summary>
	/// <summary>The same, and <paramref name="onBytes"/> is told how many bytes have arrived so far after each block (for a progress line of a large download).</summary>
	public static async Task<byte[]> ReadCappedAsync(HttpContent content, long maxBytes, CancellationToken ct, Action<long> onBytes)
	{
		long? declared = content.Headers.ContentLength;
		if (declared.HasValue && declared.Value > maxBytes)
		{
			throw new HttpRequestException("the answer is larger than the limit of " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
		}
		using (Stream s = await content.ReadAsStreamAsync().ConfigureAwait(false))
		using (MemoryStream ms = new MemoryStream())
		{
			byte[] buf = new byte[81920];
			int n;
			while ((n = await s.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
			{
				if (ms.Length + n > maxBytes)
				{
					throw new HttpRequestException("the answer is larger than the limit of " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
				}
				ms.Write(buf, 0, n);
				onBytes?.Invoke(ms.Length);
			}
			return ms.ToArray();
		}
	}

	public static async Task<byte[]> ReadCappedAsync(HttpContent content, long maxBytes, CancellationToken ct)
	{
		long? declared = content.Headers.ContentLength;
		if (declared.HasValue && declared.Value > maxBytes)
		{
			throw new HttpRequestException("the answer is larger than the limit of " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
		}
		using (Stream s = await content.ReadAsStreamAsync().ConfigureAwait(false))
		using (MemoryStream ms = new MemoryStream())
		{
			byte[] buf = new byte[81920];
			int n;
			while ((n = await s.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
			{
				if (ms.Length + n > maxBytes)
				{
					throw new HttpRequestException("the answer is larger than the limit of " + maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
				}
				ms.Write(buf, 0, n);
			}
			return ms.ToArray();
		}
	}

	public static string Decode(byte[] bytes, HttpContent content)
	{
		string cs = content?.Headers.ContentType?.CharSet;
		Encoding enc = Encoding.UTF8;
		if (!string.IsNullOrWhiteSpace(cs))
		{
			try
			{
				enc = Encoding.GetEncoding(cs.Trim('"'));
			}
			catch (ArgumentException)
			{
				enc = Encoding.UTF8;
			}
		}
		return enc.GetString(bytes);
	}

	/// <summary>
	/// GET with at most <see cref="MaxRedirects"/> redirects, each checked by <paramref name="redirectOk"/> (https is always required), and the body capped.
	/// Returns the status, the final address and the body (empty for a non-200 answer).
	/// </summary>
	public static async Task<(int Status, string Body, Uri Final)> GetStringAsync(HttpClient http, Uri url, IReadOnlyDictionary<string, string> headers, long maxBytes, Func<Uri, Uri, bool> redirectOk, CancellationToken ct)
	{
		Uri current = url;
		for (int hop = 0; hop <= MaxRedirects; hop++)
		{
			if (current.Scheme != Uri.UriSchemeHttps)
			{
				throw new HttpRequestException("only https addresses are used (" + current.Host + ")");
			}
			using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, current))
			{
				foreach (KeyValuePair<string, string> h in headers)
				{
					req.Headers.TryAddWithoutValidation(h.Key, h.Value);
				}
				using (HttpResponseMessage resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
				{
					int status = (int)resp.StatusCode;
					if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
					{
						Uri next = resp.Headers.Location == null ? null : (resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(current, resp.Headers.Location));
						if (next == null || next.Scheme != Uri.UriSchemeHttps || redirectOk == null || !redirectOk(url, next))
						{
							throw new HttpRequestException("the server redirected to a host that is not allowed (" + (next == null ? "?" : next.Host) + ")");
						}
						current = next;
						continue;
					}
					if (status != 200)
					{
						return (status, "", current);
					}
					byte[] bytes = await ReadCappedAsync(resp.Content, maxBytes, ct).ConfigureAwait(false);
					return (status, Decode(bytes, resp.Content), current);
				}
			}
		}
		throw new HttpRequestException("too many redirects");
	}
}
