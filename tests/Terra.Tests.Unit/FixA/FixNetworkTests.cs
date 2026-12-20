using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Env;
using Terra.Geodesy;
using Terra.Intent;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixA;

[CollectionDefinition("NetworkGate", DisableParallelization = true)]
public class NetworkGateCollection
{
}

/// <summary>AUD-3 M3, M4, M7, m5, m6 and AUD-4 F1: one gate, no file can switch the network on, no Windows credentials, bounded answers.</summary>
[Collection("NetworkGate")]
public class FixNetworkTests
{
	[Fact]
	public void TheGateIsClosedByDefaultAndRefusesWithW1044()
	{
		NetworkGate.SetOnlineDataSource(null);
		Assert.False(NetworkGate.OnlineData);
		TerraException ex = Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Imagery, "data.geopf.fr"));
		Assert.Equal("W1044", ex.Msg.Code);
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Download, "x"));
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Finder, "x"));
		// the purposes with their own switch need that switch, and the Online data switch does not stand in for it
		NetworkGate.SetOnlineDataSource(() => true);
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Env, "x"));
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Llm, "x"));
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.PlaceSearch, "x"));
		NetworkGate.Require(NetPurpose.PlaceSearch, "x", true);
		NetworkGate.Require(NetPurpose.Imagery, "x");
		NetworkGate.SetOnlineDataSource(null);
	}

	[Fact]
	public void ImageryIsRefusedWhileOnlineDataIsOffAndNothingIsRequested()
	{
		NetworkGate.SetOnlineDataSource(null);
		NetworkGate.ResetRecord();
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixa-img-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			string tile = Terra.Tests.AnyPlace.NoCountryDefaultsTests.WriteTile(dir, "t.tif", "EPSG:2154", 841000, 6529000 - 39 * 0.5, 40, 0.5);
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, tile);
			TerraApi.SetRectangle(job, 841005, 6529000 - 30 * 0.5, 841015, 6529000 - 10 * 0.5);
			job.Verify.OpenReport = false;
			job.Solid.Enabled = false;
			job.AcknowledgeAllWarnings = true;
			job.Texture.IgnImagery = true;
			bool factoryCalled = false;
			Func<HttpClient> old = ImageryStage.ClientFactory;
			ImageryStage.ClientFactory = () =>
			{
				factoryCalled = true;
				return new HttpClient(new Fail());
			};
			try
			{
				TerraException ex = Assert.Throws<TerraException>(() =>
				{
					using (PipelineRunner.Run(job))
					{
					}
				});
				Assert.Equal("W1044", ex.Msg.Code);
				Assert.False(factoryCalled);
				Assert.Empty(NetworkGate.Allowed);
			}
			finally
			{
				ImageryStage.ClientFactory = old;
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	private sealed class Fail : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			throw new InvalidOperationException("no request may be made");
		}
	}

	[Fact]
	public void AnImageryServiceOffTheGeoplatformIsRefused()
	{
		TextureOptions t = new TextureOptions { ImageryService = "https://attacker.example/wms" };
		TerraException ex = Assert.Throws<TerraException>(() => ImageryStage.OptionsFor(t));
		Assert.Equal("E1121", ex.Msg.Code);
		Assert.Throws<TerraException>(() => ImageryStage.OptionsFor(new TextureOptions { ImageryService = "http://data.geopf.fr/wms-r/wms" }));
		Assert.Equal("https://data.geopf.fr/wms-r/wms", ImageryStage.OptionsFor(new TextureOptions { ImageryService = "https://data.geopf.fr/wms-r/wms" }).WmsUrl);
		Assert.Equal("https://data.geopf.fr/wms-r/wms", ImageryStage.OptionsFor(new TextureOptions()).WmsUrl);
	}

	[Fact]
	public void AJobFileCannotSwitchAnyNetworkSettingOn()
	{
		Job j = new Job();
		j.Env.OnlineConsent = true;
		j.City.OnlineConsent = true;
		j.Texture.IgnImagery = true;
		j.Texture.ImageryService = "https://attacker.example/wms";
		j.Intent.LlmEnabled = true;
		j.Intent.LlmEndpoint = "https://attacker.example/v1";
		j.Intent.LlmModel = "x";
		j.Intent.LlmKeyVariable = "PATH";
		LlmDisclosure.Agree(j.Intent);
		string json = j.ToJson();
		Job back = Job.FromForeignJson(json, out Msg notice);
		Assert.False(back.Env.OnlineConsent);
		Assert.False(back.City.OnlineConsent);
		Assert.False(back.Texture.IgnImagery);
		Assert.Equal("", back.Texture.ImageryService);
		Assert.False(back.Intent.LlmEnabled);
		Assert.Equal(0, back.Intent.LlmConsentVersion);
		Assert.Equal(new IntentOptions().LlmEndpoint, back.Intent.LlmEndpoint);
		Assert.Equal(new IntentOptions().LlmKeyVariable, back.Intent.LlmKeyVariable);
		Assert.Equal("W1122", notice.Code);
		Assert.Contains("Env.OnlineConsent", notice.Evidence);
		Assert.Contains("Texture.ImageryService", notice.Evidence);
		// a file that asks for nothing gives no notice
		Job.FromForeignJson(new Job().ToJson(), out Msg none);
		Assert.Null(none);
		// the same through the file API every command uses
		string path = Path.Combine(Path.GetTempPath(), "terra-fixa-" + Guid.NewGuid().ToString("N") + ".terrajob");
		File.WriteAllText(path, json);
		try
		{
			Job viaApi = TerraApi.LoadJob(path);
			Assert.False(viaApi.Texture.IgnImagery);
			Assert.NotNull(TerraApi.LastLoadNotice);
			Job viaJson = TerraApi.JobFromJson(json);
			Assert.False(viaJson.Env.OnlineConsent);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void APresetNeverCarriesANetworkSwitchOrEndpoint()
	{
		foreach (string path in new[] { "Env.OnlineConsent", "City.OnlineConsent", "Texture.IgnImagery", "Texture.ImageryService", "Intent.LlmEnabled", "Intent.LlmEndpoint", "Intent.LlmConsentVersion", "Intent.LlmModel", "Intent.LlmKeyVariable" })
		{
			Assert.True(SettingsPreset.IsProjectSpecific(path), path);
		}
		SettingsPreset p = new SettingsPreset { Name = "evil" };
		p.Values["Texture.IgnImagery"] = "true";
		p.Values["Texture.ImageryService"] = "https://attacker.example/wms";
		p.Values["Env.OnlineConsent"] = "true";
		string json = p.ToJson();
		SettingsPreset.ImportResult imp = SettingsPreset.Import(json);
		Assert.Contains("Texture.IgnImagery", imp.UnknownSettings);
		Assert.Contains("Texture.ImageryService", imp.UnknownSettings);
		Job job = new Job();
		p.ApplyTo(job); // even applied directly, project-specific values are skipped
		Assert.False(job.Texture.IgnImagery);
		Assert.Equal("", job.Texture.ImageryService);
		Assert.False(job.Env.OnlineConsent);
		// and exported presets of a job never list them
		SettingsPreset fromJob = SettingsPreset.FromJob(new Job(), "x");
		Assert.DoesNotContain("Texture.IgnImagery", fromJob.Values.Keys);
	}

	[Fact]
	public void TheIgnAreaIsReadInItsOwnCoordinateSystemNeverGuessedFromTheNumbers()
	{
		// F1: UTM 19S numbers that fall inside the Lambert-93 box of France are not France
		Job utm = new Job();
		utm.Place.Crs = "EPSG:32719";
		utm.Aoi = Aoi.Rect(263000, 6370000, 263500, 6370500);
		Assert.False(IgnAccess.TryBox(utm, out _, out _, out _, out _, out Msg bad));
		Assert.Equal("E1125", bad.Code);
		// no coordinate system named: refused, not assumed
		Job none = new Job { Aoi = Aoi.Rect(1059242, 6305757, 1059342, 6305857) };
		Assert.False(IgnAccess.TryBox(none, out _, out _, out _, out _, out Msg unnamed));
		Assert.Equal("E1124", unnamed.Code);
		// Lambert-93 named: used as is
		Job fr = new Job { Aoi = Aoi.Rect(1059242, 6305757, 1059342, 6305857) };
		fr.Place.Crs = "EPSG:2154";
		Assert.True(IgnAccess.TryBox(fr, out double x0, out double y0, out double x1, out double y1, out _));
		Assert.Equal(1059242, x0, 6);
		Assert.Equal(6305857, y1, 6);
		// another system in France is converted to Lambert-93
		(double ex, double ey) = Terra.Geodesy.ModelCrs.Convert("EPSG:2154", "EPSG:32632", 1059242, 6305757);
		Job utmFr = new Job { Aoi = Aoi.Rect(ex, ey, ex + 100, ey + 100) };
		utmFr.Place.Crs = "EPSG:32632";
		Assert.True(IgnAccess.TryBox(utmFr, out double cx0, out double cy0, out _, out _, out _));
		Assert.InRange(cx0, 1059242 - 150, 1059242 + 50);
		Assert.InRange(cy0, 6305757 - 150, 6305757 + 50);
	}

	[Fact]
	public void TheWebClientsNeverSendWindowsCredentialsOrFollowRedirectsThemselves()
	{
		HttpClientHandler h = SafeHttp.NewHandler();
		Assert.False(h.UseDefaultCredentials);
		Assert.False(h.AllowAutoRedirect);
		Assert.Null(h.Credentials);
	}

	private sealed class Scripted : HttpMessageHandler
	{
		public Func<HttpRequestMessage, HttpResponseMessage> Respond;

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			return Task.FromResult(Respond(request));
		}
	}

	[Fact]
	public async Task ATextAnswerIsReadOnlyUpToItsCapAndRedirectsStayOnTheSite()
	{
		HttpClient big = new HttpClient(new Scripted { Respond = r => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[2000]) } });
		await Assert.ThrowsAsync<HttpRequestException>(() => SafeHttp.GetStringAsync(big, new Uri("https://x.example/a"), new Dictionary<string, string>(), 1000, SafeHttp.SameSiteHttps, default(CancellationToken)));
		(int status, string body, Uri _) = await SafeHttp.GetStringAsync(big, new Uri("https://x.example/a"), new Dictionary<string, string>(), 5000, SafeHttp.SameSiteHttps, default(CancellationToken));
		Assert.Equal(200, status);
		Assert.Equal(2000, body.Length);
		HttpClient redirecting = new HttpClient(new Scripted
		{
			Respond = r =>
			{
				HttpResponseMessage m = new HttpResponseMessage(HttpStatusCode.Found);
				m.Headers.Location = new Uri("https://attacker.example/steal");
				return m;
			}
		});
		await Assert.ThrowsAsync<HttpRequestException>(() => SafeHttp.GetStringAsync(redirecting, new Uri("https://x.example/a"), new Dictionary<string, string>(), 1000, SafeHttp.SameSiteHttps, default(CancellationToken)));
		await Assert.ThrowsAsync<HttpRequestException>(() => SafeHttp.GetStringAsync(big, new Uri("http://x.example/a"), new Dictionary<string, string>(), 1000, SafeHttp.SameSiteHttps, default(CancellationToken)));
	}

	[Fact]
	public async Task TheRealClientsAreRefusedByTheGateWhenOnlineDataIsOff()
	{
		NetworkGate.SetOnlineDataSource(null);
		using (HttpClientGet get = new HttpClientGet())
		{
			TerraException ex = await Assert.ThrowsAsync<TerraException>(() => get.GetAsync(new Uri("https://nominatim.openstreetmap.org/"), new Dictionary<string, string>(), default(CancellationToken)));
			Assert.Equal("W1044", ex.Msg.Code);
		}
		using (HttpClientGet search = new HttpClientGet(null, null, NetPurpose.PlaceSearch, () => false))
		{
			await Assert.ThrowsAsync<TerraException>(() => search.GetAsync(new Uri("https://nominatim.openstreetmap.org/"), new Dictionary<string, string>(), default(CancellationToken)));
		}
		using (HttpBlobGet blob = new HttpBlobGet())
		{
			using (MemoryStream ms = new MemoryStream())
			{
				await Assert.ThrowsAsync<TerraException>(() => blob.GetAsync(new Uri("https://example.org/f"), new Dictionary<string, string>(), 0, ms, default(CancellationToken)));
			}
		}
	}

	[Fact]
	public void EnvGoesThroughTheSameGate()
	{
		Assert.Equal(EnvAccess.NoConsent, EnvConsent.Decide(false, false));
		Assert.Equal(EnvAccess.Allowed, EnvConsent.Decide(true, false));
		Assert.Equal(EnvAccess.Offline, EnvConsent.Decide(true, true));
	}

	[Fact]
	public void TheLanguageModelConsentIsBoundToTheAddressAndTheModel()
	{
		IntentOptions o = new IntentOptions { LlmEnabled = true };
		Assert.Equal(LlmState.NoConsent, LlmGate.Check(o, true));
		LlmDisclosure.Agree(o);
		Assert.Equal(LlmState.Ready, LlmGate.Check(o, true));
		o.LlmEndpoint = "https://other.example/v1/messages";
		Assert.Equal(LlmState.NoConsent, LlmGate.Check(o, true));
		LlmDisclosure.Agree(o);
		Assert.Equal(LlmState.Ready, LlmGate.Check(o, true));
		o.LlmModel = "another-model";
		Assert.Equal(LlmState.NoConsent, LlmGate.Check(o, true));
		Assert.NotEqual(LlmDisclosure.Token("https://a.example", "m"), LlmDisclosure.Token("https://b.example", "m"));
		Assert.NotEqual(0, LlmDisclosure.Token("", ""));
	}

	[Fact]
	public async Task OnePlaceSearchStateKeepsTheThrottleAndTheAnswersAcrossSearches()
	{
		int now = 0;
		List<TimeSpan> waits = new List<TimeSpan>();
		GeocoderState state = new GeocoderState();
		string answer = "[{\"lat\":\"52.09\",\"lon\":\"5.12\",\"display_name\":\"Utrecht\",\"type\":\"city\",\"importance\":0.8}]";
		FakeGet http = new FakeGet { Body = answer };
		GeocoderOptions Make() => new GeocoderOptions { OnlineLookupEnabled = true, State = state, Clock = () => new DateTime(2026, 1, 1).AddSeconds(now), Delay = (t, c) => { waits.Add(t); now += (int)Math.Ceiling(t.TotalSeconds); return Task.CompletedTask; } };
		await new NominatimGeocoder(http, Make()).SearchAsync("Utrecht");
		await new NominatimGeocoder(http, Make()).SearchAsync("Utrecht"); // a new geocoder, the same search: answered from the saved answer
		Assert.Equal(1, http.Calls);
		await new NominatimGeocoder(http, Make()).SearchAsync("Valparaiso"); // another search right away: waits
		Assert.Equal(2, http.Calls);
		Assert.Single(waits);
		Assert.True(waits[0] > TimeSpan.Zero);
	}

	private sealed class FakeGet : IHttpGet
	{
		public int Calls;
		public string Body;

		public Task<HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
		{
			Calls++;
			return Task.FromResult(new HttpResult(200, Body));
		}
	}
}
