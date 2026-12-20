using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

/// <summary>The real transport code (HttpEnvTransport over the place module's HttpBlobGet and System.Net.Http) driven through an in-process message handler: no socket is opened and no byte leaves the machine, but the real HTTP client code reads status and body, limits the size, times out, and refuses what it must.</summary>
[Collection(TimingCollection.Name)]
public class EnvTransportTests
{
	private sealed class Stub : HttpMessageHandler
	{
		public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Handler = (rq, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });

		public readonly List<HttpRequestMessage> Requests = new List<HttpRequestMessage>();

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(request);
			return Handler(request, cancellationToken);
		}
	}

	private static HttpEnvTransport Transport(Stub s)
	{
		return new HttpEnvTransport(new HttpBlobGet(new HttpClient(s) { Timeout = System.Threading.Timeout.InfiniteTimeSpan }, null, 0));
	}

	private static readonly Uri Url = new Uri("https://api.open-meteo.com/v1/forecast?latitude=1&longitude=2");

	private static HttpResponseMessage Reply(HttpStatusCode code, string body)
	{
		return new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
	}

	[Fact]
	public void ItReadsStatusAndBody_WithAccentsIntact()
	{
		Stub s = new Stub { Handler = (rq, ct) => Task.FromResult(Reply(HttpStatusCode.OK, "{\"name\":\"Valparaíso\",\"v\":1}")) };
		EnvHttpResponse r = Transport(s).Get(Url, "TerrainBuilder-Env/1.0", 5, 1 << 20, CancellationToken.None);
		Assert.Equal(200, r.Status);
		Assert.Equal("{\"name\":\"Valparaíso\",\"v\":1}", r.Body);
		Assert.Single(s.Requests);
		Assert.Equal(Url, s.Requests[0].RequestUri);
		Assert.Equal(HttpMethod.Get, s.Requests[0].Method);
	}

	[Fact]
	public void ItSendsTheGivenGenericClientNameAndJsonAcceptHeaderAndNothingElse()
	{
		Stub s = new Stub();
		Transport(s).Get(Url, "TerrainBuilder-Env/1.0", 5, 1 << 20, CancellationToken.None);
		HttpRequestMessage rq = s.Requests[0];
		Assert.Equal("TerrainBuilder-Env/1.0", rq.Headers.UserAgent.ToString());
		Assert.Equal("application/json", rq.Headers.Accept.ToString());
		Assert.Null(rq.Headers.Authorization);
		Assert.False(rq.Headers.Contains("Cookie"));
		Assert.False(rq.Headers.Contains("Referer"));
		Assert.Null(rq.Content);
	}

	[Theory]
	[InlineData(400)]
	[InlineData(404)]
	[InlineData(429)]
	[InlineData(500)]
	[InlineData(503)]
	public void AnErrorStatusIsNotAnException_TheClientDecides(int status)
	{
		Stub s = new Stub { Handler = (rq, ct) => Task.FromResult(Reply((HttpStatusCode)status, "{\"error\":true}")) };
		Assert.Equal(status, Transport(s).Get(Url, "x", 5, 1 << 20, CancellationToken.None).Status);
	}

	[Fact]
	public void ARedirectIsReportedNotFollowed()
	{
		Stub s = new Stub
		{
			Handler = (rq, ct) =>
			{
				HttpResponseMessage m = new HttpResponseMessage(HttpStatusCode.Found);
				m.Headers.Location = new Uri("https://evil.example/");
				return Task.FromResult(m);
			}
		};
		EnvHttpResponse r = Transport(s).Get(Url, "x", 5, 1 << 20, CancellationToken.None);
		Assert.Equal(302, r.Status);
		Assert.Single(s.Requests);
	}

	[Fact]
	public void TheRealClientIsBuiltWithoutAutomaticRedirects()
	{
		Assert.False(HttpEnvTransport.CreateHandler().AllowAutoRedirect);
	}

	[Fact]
	public void AnAnswerLargerThanTheLimitIsRefusedWhileItIsRead_AndAnAnswerWithinItIsKept()
	{
		Stub s = new Stub { Handler = (rq, ct) => Task.FromResult(Reply(HttpStatusCode.OK, new string('x', 5000))) };
		EnvTransportException e = Assert.Throws<EnvTransportException>(() => Transport(s).Get(Url, "x", 5, 1024, CancellationToken.None));
		Assert.Contains("larger than the limit", e.Message);
		Assert.Equal(5000, Transport(s).Get(Url, "x", 5, 8000, CancellationToken.None).Body.Length);
	}

	[Fact]
	public void AnAnswerWithNoLengthIsLimitedToo()
	{
		Stub s = new Stub { Handler = (rq, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new MemoryStream(new byte[20000])) }) };
		Assert.Throws<EnvTransportException>(() => Transport(s).Get(Url, "x", 5, 4096, CancellationToken.None));
	}

	[Fact]
	public void AnAnswerThatNeverComesTimesOutWithAClearSentence()
	{
		Stub s = new Stub { Handler = async (rq, ct) => { await Task.Delay(10000, ct); return Reply(HttpStatusCode.OK, "{}"); } };
		DateTime t0 = DateTime.UtcNow;
		EnvTransportException e = Assert.Throws<EnvTransportException>(() => Transport(s).Get(Url, "x", 1, 1 << 20, CancellationToken.None));
		Assert.Contains("no answer within 1 seconds", e.Message);
		// the reply the handler would give after 10 s is a 200: the exception above already proves the time-out fired; the bound only guards against waiting the whole delay on a busy machine
		Assert.True((DateTime.UtcNow - t0).TotalSeconds < 9.5);
	}

	[Fact]
	public void ACancelledRequestEndsAsCancelled_NotAsATimeout()
	{
		Stub s = new Stub { Handler = async (rq, ct) => { await Task.Delay(10000, ct); return Reply(HttpStatusCode.OK, "{}"); } };
		CancellationTokenSource cts = new CancellationTokenSource(200);
		Assert.ThrowsAny<OperationCanceledException>(() => Transport(s).Get(Url, "x", 30, 1 << 20, cts.Token));
	}

	[Fact]
	public void AFailedConnectionIsATransportFailureWithTheReasonOfTheSystem()
	{
		Stub s = new Stub { Handler = (rq, ct) => throw new HttpRequestException("Name or service not known", new IOException("host unreachable")) };
		EnvTransportException e = Assert.Throws<EnvTransportException>(() => Transport(s).Get(Url, "x", 5, 1 << 20, CancellationToken.None));
		Assert.Contains("host unreachable", e.Message);
	}

	[Fact]
	public void TheSharedHttpLayerRefusesAnAddressThatIsNotHttps()
	{
		Stub s = new Stub();
		EnvTransportException e = Assert.Throws<EnvTransportException>(() => Transport(s).Get(new Uri("http://api.open-meteo.com/v1/forecast"), "x", 5, 1 << 20, CancellationToken.None));
		Assert.Contains("not https", e.Message);
	}

	[Fact]
	public void ThroughTheGateTheRealTransportFlowsFromRegistryToCacheToReport()
	{
		using (TempDir dir = new TempDir())
		{
			FixturePlace p = Fx.Find("Nairobi");
			Stub s = new Stub { Handler = (rq, ct) => Task.FromResult(Reply(HttpStatusCode.OK, Fx.ForecastJson(p))) };
			EnvClient c = new EnvClient(new EnvClientOptions { OnlineConsent = true, Cache = new EnvCache(dir.Path), Transport = Transport(s), Sleep = ms => { }, UtcNow = () => Fx.Now });
			EnvFetch f = c.Get(EnvApis.ForecastUrl(new EnvPlace { Latitude = p.Lat, Longitude = p.Lon }, 7), "weather", 0, CancellationToken.None, body => EnvApis.ParseForecast(body));
			Assert.Equal(EnvOrigin.Network, f.Origin);
			Assert.Equal("Africa/Nairobi", EnvApis.ParseForecast(f.Body).Timezone);
			EnvFetch g = c.Get(EnvApis.ForecastUrl(new EnvPlace { Latitude = p.Lat, Longitude = p.Lon }, 7), "weather", 0, CancellationToken.None);
			Assert.Equal(EnvOrigin.Cache, g.Origin);
			Assert.Single(s.Requests);
		}
	}

	[Fact]
	public void ADefaultTransportNeverTouchesTheNetworkUntilTheGateAllowsIt()
	{
		using (TempDir dir = new TempDir())
		{
			EnvClient c = new EnvClient(new EnvClientOptions { OnlineConsent = false, Cache = new EnvCache(dir.Path), Transport = new HttpEnvTransport() });
			Terra.Core.TerraException e = Assert.Throws<Terra.Core.TerraException>(() => c.Get(Url.AbsoluteUri, "weather", 0, CancellationToken.None));
			Assert.Equal("E1050", e.Msg.Code);
		}
	}
}
