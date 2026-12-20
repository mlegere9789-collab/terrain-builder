using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>
/// The plug-in's plain web GET for answers that are text (place search, finder listings): https only, no Windows credentials,
/// redirects only to the same site (or what the caller allows), at most <see cref="MaxBytes"/> read.
/// </summary>
public sealed class HttpClientGet : IHttpGet, IDisposable
{
	private readonly HttpClient _http;

	private readonly Func<Uri, Uri, bool> _redirectOk;

	private readonly NetPurpose _purpose;

	private readonly Func<bool> _ownSwitch;

	/// <summary>Largest answer that is read; a bigger one is an error (a finder listing is a few hundred KB at most).</summary>
	public long MaxBytes { get; set; } = 32L * 1024 * 1024;

	public HttpClientGet(TimeSpan? timeout = null, Func<Uri, Uri, bool> redirectAllowed = null, NetPurpose purpose = NetPurpose.Finder, Func<bool> ownSwitch = null)
	{
		_purpose = purpose;
		_ownSwitch = ownSwitch;
		_http = new HttpClient(SafeHttp.NewHandler())
		{
			Timeout = (timeout ?? TimeSpan.FromSeconds(15.0))
		};
		_redirectOk = redirectAllowed ?? SafeHttp.SameSiteHttps;
	}

	public async Task<HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
	{
		NetworkGate.Require(_purpose, url.Host, _ownSwitch != null && _ownSwitch());
		(int status, string body, Uri _) = await SafeHttp.GetStringAsync(_http, url, headers, MaxBytes, _redirectOk, ct).ConfigureAwait(false);
		return new HttpResult(status, body);
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}
