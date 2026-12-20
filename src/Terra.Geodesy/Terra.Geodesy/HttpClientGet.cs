using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public sealed class HttpClientGet : IHttpGet, IDisposable
{
	private readonly HttpClient _http;

	public HttpClientGet(TimeSpan? timeout = null)
	{
		_http = new HttpClient(new HttpClientHandler
		{
			UseDefaultCredentials = true
		})
		{
			Timeout = (timeout ?? TimeSpan.FromSeconds(15.0))
		};
	}

	public async Task<HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
	{
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
		foreach (KeyValuePair<string, string> header in headers)
		{
			req.Headers.TryAddWithoutValidation(header.Key, header.Value);
		}
		using HttpResponseMessage resp = await _http.SendAsync(req, ct).ConfigureAwait(continueOnCapturedContext: false);
		int statusCode = (int)resp.StatusCode;
		return new HttpResult(statusCode, await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(continueOnCapturedContext: false));
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}
