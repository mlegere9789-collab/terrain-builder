using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

/// <summary>The consent gate: what may leave the computer, when, and what is answered from saved copies.</summary>
public class EnvClientTests
{
	private const string Url = "https://api.open-meteo.com/v1/forecast?latitude=52.09&longitude=5.12";

	private sealed class Setup : IDisposable
	{
		public TempDir Dir = new TempDir();
		public EnvCache Cache;
		public DateTime Clock = Fx.Now;
		public List<int> Sleeps = new List<int>();
		public EnvClientOptions Options;

		public Setup(IEnvTransport t, bool consent, bool offline, bool refresh = false)
		{
			Cache = new EnvCache(Dir.Path);
			Options = new EnvClientOptions { OnlineConsent = consent, OfflineMode = offline, RefreshData = refresh, Cache = Cache, Transport = t, UtcNow = () => Clock, Sleep = ms => { Sleeps.Add(ms); Clock = Clock.AddMilliseconds(ms); } };
		}

		public EnvClient Client => new EnvClient(Options);

		public void Dispose() { Dir.Dispose(); }

		public void Save(string url, string body, DateTime when, string provider = "open-meteo-forecast")
		{
			Cache.Put(new EnvCacheEntry { ProviderId = provider, Url = url, Body = body, RetrievedUtc = EnvCacheEntry.Stamp(when) });
		}
	}

	private static string Ok => Fx.ForecastJson(Fx.Find("Utrecht"));

	// ------------------------------------------------------------- the gate matrix
	// consent, offline, saved copy (none / fresh / old) -> what happens and how many requests go out
	[Theory]
	[InlineData(false, false, "none", "E1050", 0)]
	[InlineData(false, false, "fresh", "cache", 0)]
	[InlineData(false, false, "old", "stale", 0)]
	[InlineData(true, true, "none", "E1051", 0)]
	[InlineData(true, true, "fresh", "cache", 0)]
	[InlineData(true, true, "old", "stale", 0)]
	[InlineData(false, true, "none", "E1051", 0)]
	[InlineData(false, true, "fresh", "cache", 0)]
	[InlineData(false, true, "old", "stale", 0)]
	[InlineData(true, false, "none", "network", 1)]
	[InlineData(true, false, "fresh", "cache", 0)]
	[InlineData(true, false, "old", "network", 1)]
	public void TheGateDecidesFromConsentOfflineModeAndTheSavedCopy(bool consent, bool offline, string copy, string expected, int calls)
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, consent, offline))
		{
			if (copy == "fresh")
			{
				s.Save(Url, "FRESH-BODY", Fx.Now.AddMinutes(-10));
			}
			if (copy == "old")
			{
				s.Save(Url, "OLD-BODY", Fx.Now.AddDays(-3));
			}
			EnvClient c = s.Client;
			if (expected.StartsWith("E", StringComparison.Ordinal))
			{
				TerraException ex = Assert.Throws<TerraException>(() => c.Get(Url, "weather", 0, CancellationToken.None));
				Assert.Equal(expected, ex.Msg.Code);
			}
			else
			{
				EnvFetch f = c.Get(Url, "weather", 0, CancellationToken.None);
				Assert.Equal(expected == "cache" ? EnvOrigin.Cache : (expected == "stale" ? EnvOrigin.StaleCache : EnvOrigin.Network), f.Origin);
				if (expected == "cache")
				{
					Assert.Equal("FRESH-BODY", f.Body);
				}
				if (expected == "stale")
				{
					Assert.Equal("OLD-BODY", f.Body);
					Assert.Equal("W1056", f.Warning.Code);
				}
				if (expected == "network")
				{
					Assert.Equal(Ok, f.Body);
					Assert.Null(f.Warning);
				}
			}
			Assert.Equal(calls, t.Calls.Count);
			Assert.Equal(calls, c.NetworkCalls);
		}
	}

	[Fact]
	public void WithoutConsentTheTransportIsNeverReached_EvenForEveryProvider()
	{
		ForbiddenTransport t = new ForbiddenTransport();
		using (Setup s = new Setup(t, false, false))
		{
			EnvClient c = s.Client;
			foreach (EnvProvider p in EnvProviderRegistry.Builtin)
			{
				Assert.Throws<TerraException>(() => c.Get(p.ExampleUrl, "x", 0, CancellationToken.None));
			}
			Assert.Equal(0, t.Calls);
			Assert.All(c.Log, r => Assert.Equal("blocked-no-consent", r.Outcome));
			Assert.Equal(EnvProviderRegistry.Builtin.Count, c.Log.Count);
		}
	}

	[Fact]
	public void InOfflineModeTheTransportIsNeverReached_EvenWithConsent()
	{
		ForbiddenTransport t = new ForbiddenTransport();
		using (Setup s = new Setup(t, true, true))
		{
			EnvClient c = s.Client;
			foreach (EnvProvider p in EnvProviderRegistry.Builtin)
			{
				TerraException e = Assert.Throws<TerraException>(() => c.Get(p.ExampleUrl, "x", 0, CancellationToken.None));
				Assert.Equal("E1051", e.Msg.Code);
			}
			Assert.Equal(0, t.Calls);
		}
	}

	[Fact]
	public void TheNoConsentMessageNamesTheServiceAndItsHost_AndTheOfflineMessageNamesTheTopic()
	{
		using (Setup s = new Setup(new ForbiddenTransport(), false, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Contains("Open-Meteo forecast", e.Msg.Text);
			Assert.Contains("api.open-meteo.com", e.Msg.Text);
			Assert.Contains("not allowed", e.Msg.Text);
			Assert.NotEmpty(e.Msg.Fix);
		}
		using (Setup s = new Setup(new ForbiddenTransport(), false, true))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Contains("Offline mode is on", e.Msg.Text);
			Assert.Contains("weather", e.Msg.Text);
		}
	}

	// ------------------------------------------------------------- what is allowed to be asked at all
	[Theory]
	[InlineData("http://api.open-meteo.com/v1/forecast?latitude=1")]
	[InlineData("https://example.com/anything")]
	[InlineData("https://api.open-meteo.com.evil.example/v1/forecast")]
	[InlineData("https://api.open-meteo.com:444/v1/forecast")]
	[InlineData("file:///etc/passwd")]
	[InlineData("ftp://api.open-meteo.com/v1/forecast")]
	[InlineData("not an address")]
	[InlineData("")]
	public void AnAddressThatNoProviderOwnsIsRefusedBeforeAnythingIsSent(string url)
	{
		ForbiddenTransport t = new ForbiddenTransport();
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(url, "x", 0, CancellationToken.None));
			Assert.Equal("E1055", e.Msg.Code);
			Assert.Equal(0, t.Calls);
		}
	}

	[Fact]
	public void AVeryLongAddressIsRefused()
	{
		using (Setup s = new Setup(new ForbiddenTransport(), true, false))
		{
			Assert.Equal("E1055", Assert.Throws<TerraException>(() => s.Client.Get("https://api.open-meteo.com/v1/forecast?x=" + new string('a', 5000), "x", 0, CancellationToken.None)).Msg.Code);
			Assert.Throws<TerraException>(() => s.Client.Get(null, "x", 0, CancellationToken.None));
		}
	}

	[Fact]
	public void ARedirectIsNotFollowed()
	{
		FixtureTransport t = new FixtureTransport { Custom = u => new EnvHttpResponse { Status = 302, Body = "moved" } };
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Equal("E1054", e.Msg.Code);
			Assert.Contains("redirect", e.Msg.Text);
			Assert.Single(t.Calls);
		}
	}

	[Fact]
	public void TheClientNameIsGenericAndCarriesNothingOfThePerson()
	{
		EnvClientOptions o = new EnvClientOptions();
		Assert.Equal("TerrainBuilder-Env/" + Terra.Core.ProductVersion.Short, o.UserAgent);
		Assert.DoesNotContain(Environment.UserName, o.UserAgent, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain(Environment.MachineName, o.UserAgent, StringComparison.OrdinalIgnoreCase);
		FixtureTransportWithAgent t = new FixtureTransportWithAgent();
		using (Setup s = new Setup(t, true, false))
		{
			s.Client.Get(Url, "weather", 0, CancellationToken.None);
		}
		Assert.Equal("TerrainBuilder-Env/" + Terra.Core.ProductVersion.Short, t.Agent);
	}

	private sealed class FixtureTransportWithAgent : IEnvTransport
	{
		public string Agent;

		public EnvHttpResponse Get(Uri url, string userAgent, int timeoutSeconds, long maxBytes, CancellationToken ct)
		{
			Agent = userAgent;
			return new EnvHttpResponse { Status = 200, Body = "{}" };
		}
	}

	// ------------------------------------------------------------- copies, age, refresh
	[Fact]
	public void ACopyIsFreshForTheHoursOfTheProvider()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			s.Save(Url, "COPY", Fx.Now.AddMinutes(-59));
			Assert.Equal(EnvOrigin.Cache, s.Client.Get(Url, "weather", 0, CancellationToken.None).Origin);
			s.Save(Url, "COPY", Fx.Now.AddMinutes(-61));
			Assert.Equal(EnvOrigin.Network, s.Client.Get(Url, "weather", 0, CancellationToken.None).Origin);
		}
	}

	[Fact]
	public void TheCallerCanChooseHowLongACopyIsFresh()
	{
		using (Setup s = new Setup(new FixtureTransport(), true, false))
		{
			s.Save(Url, "COPY", Fx.Now.AddHours(-5));
			Assert.Equal(EnvOrigin.Cache, s.Client.Get(Url, "weather", 6, CancellationToken.None).Origin);
			s.Save(Url, "COPY", Fx.Now.AddHours(-7));
			Assert.Equal(EnvOrigin.Network, s.Client.Get(Url, "weather", 6, CancellationToken.None).Origin);
		}
	}

	[Fact]
	public void ACopyFromTheFutureIsNotTrusted()
	{
		using (Setup s = new Setup(new FixtureTransport(), true, false))
		{
			s.Save(Url, "COPY", Fx.Now.AddHours(5));
			Assert.Equal(EnvOrigin.Network, s.Client.Get(Url, "weather", 0, CancellationToken.None).Origin);
		}
	}

	[Fact]
	public void RefreshAsksAgainEvenWhenTheCopyIsFresh_ButOnlyWithConsent()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false, true))
		{
			s.Save(Url, "COPY", Fx.Now.AddMinutes(-1));
			Assert.Equal(EnvOrigin.Network, s.Client.Get(Url, "weather", 0, CancellationToken.None).Origin);
			Assert.Single(t.Calls);
		}
		ForbiddenTransport f = new ForbiddenTransport();
		using (Setup s = new Setup(f, false, false, true))
		{
			s.Save(Url, "COPY", Fx.Now.AddMinutes(-1));
			Assert.Equal(EnvOrigin.StaleCache, s.Client.Get(Url, "weather", 0, CancellationToken.None).Origin);
			Assert.Equal(0, f.Calls);
		}
	}

	[Fact]
	public void AnAnswerIsSavedWithItsDate_AndTheSecondAskIsAnsweredFromTheCopy()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			EnvClient c = s.Client;
			EnvFetch a = c.Get(Url, "weather", 0, CancellationToken.None);
			EnvFetch b = c.Get(Url, "weather", 0, CancellationToken.None);
			Assert.Equal(EnvOrigin.Network, a.Origin);
			Assert.Equal(EnvOrigin.Cache, b.Origin);
			Assert.Equal(a.Body, b.Body);
			Assert.Equal(Fx.Now, b.RetrievedUtc);
			Assert.Single(t.Calls);
			Assert.True(s.Cache.TryGet("open-meteo-forecast", Url, out EnvCacheEntry e));
			Assert.Equal("2026-12-20T10:00:00Z", e.RetrievedUtc);
		}
	}

	[Fact]
	public void ACopyServesAnotherClientAndAnotherSession()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			s.Client.Get(Url, "weather", 0, CancellationToken.None);
			ForbiddenTransport none = new ForbiddenTransport();
			s.Options.Transport = none;
			s.Options.OnlineConsent = false;
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None);
			Assert.Equal(EnvOrigin.Cache, f.Origin);
			Assert.Equal(0, none.Calls);
		}
	}

	// ------------------------------------------------------------- failures
	[Fact]
	public void ANetworkFailureWithoutACopyIsE1054()
	{
		FixtureTransport t = new FixtureTransport();
		t.Failing.Add("open-meteo.com");
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Equal("E1054", e.Msg.Code);
			Assert.Contains("connection failed", e.Msg.Text);
		}
	}

	[Fact]
	public void ANetworkFailureWithAnOldCopyGivesTheCopyAndAWarning_NeverAnError()
	{
		FixtureTransport t = new FixtureTransport();
		t.Failing.Add("open-meteo.com");
		using (Setup s = new Setup(t, true, false))
		{
			s.Save(Url, "OLD", Fx.Now.AddDays(-30));
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None);
			Assert.Equal(EnvOrigin.StaleCache, f.Origin);
			Assert.Equal("OLD", f.Body);
			Assert.Equal("W1056", f.Warning.Code);
			Assert.Contains("2026-11-20", f.Warning.Text);
			Assert.Contains("connection failed", f.Warning.Text);
		}
	}

	[Theory]
	[InlineData(400)]
	[InlineData(404)]
	[InlineData(401)]
	public void AClientErrorIsNotRetriedAndCarriesTheReasonOfTheService(int status)
	{
		FixtureTransport t = new FixtureTransport();
		t.FailingStatus["open-meteo.com"] = status;
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Contains("HTTP " + status, e.Msg.Text);
			Assert.Contains("fixture says no", e.Msg.Text);
			Assert.Single(t.Calls);
			Assert.Empty(s.Sleeps);
		}
	}

	[Theory]
	[InlineData(429)]
	[InlineData(500)]
	[InlineData(503)]
	public void TooManyRequestsAndServerErrorsAreRetriedOnceAfterAPause(int status)
	{
		int n = 0;
		FixtureTransport t = new FixtureTransport { Custom = u => ++n == 1 ? new EnvHttpResponse { Status = status, Body = "busy" } : null };
		using (Setup s = new Setup(t, true, false))
		{
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None);
			Assert.Equal(EnvOrigin.Network, f.Origin);
			Assert.Equal(2, t.Calls.Count);
			Assert.Contains(2000, s.Sleeps);
		}
	}

	[Fact]
	public void AServerThatKeepsFailingGivesUpAfterTheRetries()
	{
		FixtureTransport t = new FixtureTransport();
		t.FailingStatus["open-meteo.com"] = 503;
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Equal("E1054", e.Msg.Code);
			Assert.Equal(2, t.Calls.Count);
		}
	}

	[Fact]
	public void AnEmptyAnswerIsAFailure()
	{
		FixtureTransport t = new FixtureTransport { Custom = u => new EnvHttpResponse { Status = 200, Body = "  " } };
		using (Setup s = new Setup(t, true, false))
		{
			TerraException e = Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None));
			Assert.Contains("empty", e.Msg.Text);
			Assert.Equal(0, s.Cache.Count());
		}
	}

	// ------------------------------------------------------------- accept (reading before saving)
	[Fact]
	public void AnAnswerThatCannotBeReadIsNotSaved()
	{
		FixtureTransport t = new FixtureTransport { Custom = u => new EnvHttpResponse { Status = 200, Body = "<html>captive portal</html>" } };
		using (Setup s = new Setup(t, true, false))
		{
			Assert.Throws<TerraException>(() => s.Client.Get(Url, "weather", 0, CancellationToken.None, body => EnvApis.ParseForecast(body)));
			Assert.Equal(0, s.Cache.Count());
		}
	}

	[Fact]
	public void ACopyThatCannotBeReadIsDeletedAndTheServiceIsAsked()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			s.Save(Url, "garbage that is not json", Fx.Now.AddMinutes(-1));
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None, body => EnvApis.ParseForecast(body));
			Assert.Equal(EnvOrigin.Network, f.Origin);
			Assert.Single(t.Calls);
			Assert.True(s.Cache.TryGet("open-meteo-forecast", Url, out EnvCacheEntry e));
			Assert.NotEqual("garbage that is not json", e.Body);
		}
	}

	[Fact]
	public void WhenTheNewAnswerCannotBeReadTheOldReadableCopyIsUsed()
	{
		FixtureTransport t = new FixtureTransport { Custom = u => new EnvHttpResponse { Status = 200, Body = "not json" } };
		using (Setup s = new Setup(t, true, false))
		{
			s.Save(Url, Ok, Fx.Now.AddDays(-2));
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None, body => EnvApis.ParseForecast(body));
			Assert.Equal(EnvOrigin.StaleCache, f.Origin);
			Assert.Equal(Ok, f.Body);
			Assert.Equal("W1056", f.Warning.Code);
		}
	}

	[Fact]
	public void AcceptIsCalledOnTheBodyThatIsReturned()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			string seen = null;
			EnvFetch f = s.Client.Get(Url, "weather", 0, CancellationToken.None, body => seen = body);
			Assert.Equal(f.Body, seen);
		}
	}

	// ------------------------------------------------------------- politeness
	[Fact]
	public void TwoRequestsToTheSameHostAreSpacedByTheProvidersInterval()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			EnvClient c = s.Client;
			c.Get(Url, "weather", 0, CancellationToken.None);
			c.Get("https://api.open-meteo.com/v1/elevation?latitude=1&longitude=2", "elevation", 0, CancellationToken.None);
			Assert.Single(s.Sleeps);
			Assert.Equal(1000, s.Sleeps[0]);
		}
	}

	[Fact]
	public void RequestsToOtherHostsAreNotDelayed_AndTheSoilServiceHasItsLongerInterval()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			EnvClient c = s.Client;
			c.Get(Url, "weather", 0, CancellationToken.None);
			c.Get(EnvProviderRegistry.Find("usgs-earthquakes").ExampleUrl, "hazards", 0, CancellationToken.None);
			Assert.Empty(s.Sleeps);
			c.Get(EnvApis.SoilUrl(new EnvPlace { Latitude = 52.09, Longitude = 5.12 }), "soil", 0, CancellationToken.None);
			c.Get(EnvApis.SoilUrl(new EnvPlace { Latitude = 52.1, Longitude = 5.12 }), "soil", 0, CancellationToken.None);
			Assert.Single(s.Sleeps);
			Assert.Equal(12000, s.Sleeps[0]);
		}
	}

	[Fact]
	public void ACancelledRequestSendsNothing()
	{
		ForbiddenTransport t = new ForbiddenTransport();
		using (Setup s = new Setup(t, true, false))
		{
			CancellationTokenSource cts = new CancellationTokenSource();
			cts.Cancel();
			Assert.Throws<OperationCanceledException>(() => s.Client.Get(Url, "weather", 0, cts.Token));
			Assert.Equal(0, t.Calls);
		}
	}

	[Fact]
	public void TheLogRecordsWhatWasSentAndWhatWasNot()
	{
		FixtureTransport t = new FixtureTransport();
		using (Setup s = new Setup(t, true, false))
		{
			EnvClient c = s.Client;
			c.Get(Url, "weather", 0, CancellationToken.None);
			c.Get(Url, "weather", 0, CancellationToken.None);
			Assert.Throws<TerraException>(() => c.Get("https://example.com/", "x", 0, CancellationToken.None));
			Assert.Equal(new[] { "network", "cache", "refused" }, c.Log.Select(r => r.Outcome));
			Assert.Equal("open-meteo-forecast", c.Log[0].ProviderId);
			Assert.Equal("api.open-meteo.com", c.Log[0].Host);
			Assert.Equal(Url, c.Log[0].Url);
			Assert.Equal("2026-12-20T10:00:00Z", c.Log[0].Utc.Substring(0, 11) + "10:00:00Z");
		}
	}

	[Fact]
	public void ReasonReadsTheErrorBodiesOfTheServices()
	{
		Assert.Equal(": Parameter 'latitude' is out of range", EnvClient.Reason("{\"error\":true,\"reason\":\"Parameter 'latitude' is out of range\"}"));
		Assert.Equal(": bad", EnvClient.Reason("{\"message\":\"bad\"}"));
		Assert.Equal("", EnvClient.Reason("<html>"));
		Assert.Equal("", EnvClient.Reason(""));
		Assert.Equal("", EnvClient.Reason("[1,2]"));
		string long200 = EnvClient.Reason("{\"reason\":\"" + new string('x', 500) + "\"}");
		Assert.True(long200.Length <= 204);
		Assert.Equal(": a b", EnvClient.Reason("{\"reason\":\"a\\nb\"}"));
	}

	[Fact]
	public void TheLimitedStreamStopsAnAnswerThatGrowsPastTheLimit()
	{
		using (LimitedStream ms = new LimitedStream(10))
		{
			ms.Write(new byte[10], 0, 10);
			Assert.Throws<EnvTransportException>(() => ms.Write(new byte[1], 0, 1));
		}
	}
}
