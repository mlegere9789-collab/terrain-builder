using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

[Collection("Localization")]
public class EnvProvidersTests
{
	[Fact]
	public void TheBuiltInProvidersHaveEverythingTheConsentTextAndTheCreditsNeed()
	{
		Assert.True(EnvProviderRegistry.Builtin.Count >= 6);
		foreach (EnvProvider p in EnvProviderRegistry.Builtin)
		{
			Assert.Matches("^[a-z0-9-]+$", p.Id);
			Assert.Matches("^[a-z0-9.-]+$", p.Host);
			Assert.StartsWith("/", p.PathPrefix);
			Assert.NotEmpty(p.Name);
			Assert.NotEmpty(p.PurposeEn);
			Assert.NotEmpty(p.PurposeFr);
			Assert.NotEmpty(p.Licence);
			Assert.StartsWith("https://", p.LicenceUrl);
			Assert.StartsWith("https://", p.TermsUrl);
			Assert.StartsWith("https://" + p.Host, p.ExampleUrl);
			Assert.NotEmpty(p.Credit);
			Assert.True(p.MinIntervalMs >= 1000);
			Assert.True(p.MaxBytes >= 1024);
			Assert.True(p.FreshHours > 0);
			Assert.Equal(p.UseNoteEn.Length == 0, p.UseNoteFr.Length == 0);
			Assert.NotEqual(p.PurposeEn, p.PurposeFr);
			Assert.True(p.Global);
			Assert.Equal("", p.Checked);
		}
	}

	[Fact]
	public void ProviderIdsAreUniqueAndEveryTopicHasOne()
	{
		Assert.Equal(EnvProviderRegistry.Builtin.Count, EnvProviderRegistry.Builtin.Select(p => p.Id).Distinct().Count());
		foreach (EnvTopic t in Enum.GetValues(typeof(EnvTopic)))
		{
			Assert.NotEmpty(EnvProviderRegistry.ForTopic(t));
		}
	}

	[Fact]
	public void NothingInTheRegistryNamesACountry()
	{
		foreach (EnvProvider p in EnvProviderRegistry.Builtin)
		{
			Assert.True(p.Global, p.Id);
		}
	}

	[Theory]
	[InlineData("https://api.open-meteo.com/v1/forecast?latitude=1&longitude=2", "open-meteo-forecast")]
	[InlineData("https://api.open-meteo.com/v1/elevation?latitude=1&longitude=2", "open-meteo-elevation")]
	[InlineData("https://archive-api.open-meteo.com/v1/archive?x=1", "open-meteo-archive")]
	[InlineData("https://rest.isric.org/soilgrids/v2.0/properties/query?lon=1", "isric-soilgrids")]
	[InlineData("https://earthquake.usgs.gov/fdsnws/event/1/query?format=geojson", "usgs-earthquakes")]
	[InlineData("https://nominatim.openstreetmap.org/search?q=Kyoto", "osm-nominatim")]
	[InlineData("https://API.Open-Meteo.com/v1/forecast?latitude=1", "open-meteo-forecast")]
	public void Owner_FindsTheProviderOfARegisteredAddress(string url, string id)
	{
		Assert.Equal(id, EnvProviderRegistry.Owner(new Uri(url)).Id);
	}

	[Theory]
	[InlineData("http://api.open-meteo.com/v1/forecast?latitude=1")]
	[InlineData("https://api.open-meteo.com.evil.example/v1/forecast")]
	[InlineData("https://evil-api.open-meteo.com/v1/forecast")]
	[InlineData("https://api.open-meteo.com/v2/forecast")]
	[InlineData("https://api.open-meteo.com/")]
	[InlineData("https://api.open-meteo.com:8443/v1/forecast")]
	[InlineData("https://user:pw@api.open-meteo.com/v1/forecast")]
	[InlineData("https://example.com/v1/forecast")]
	[InlineData("https://earthquake.usgs.gov/other")]
	[InlineData("ftp://api.open-meteo.com/v1/forecast")]
	[InlineData("https://nominatim.openstreetmap.org/reverse?lat=1")]
	public void Owner_RefusesEverythingElse(string url)
	{
		Assert.Null(EnvProviderRegistry.Owner(new Uri(url)));
	}

	[Fact]
	public void Owner_RefusesNullAndRelativeAddresses()
	{
		Assert.Null(EnvProviderRegistry.Owner(null));
		Assert.Null(EnvProviderRegistry.Owner(new Uri("/v1/forecast", UriKind.Relative)));
	}

	[Fact]
	public void Register_AddsAProviderOfAnotherModuleAndUnregisterRemovesIt()
	{
		EnvProvider p = new EnvProvider { Id = "test-weather-service", Name = "Test", Topic = EnvTopic.Weather, Host = "data.example.org", PathPrefix = "/api/", Licence = "CC0", Credit = "Test credit" };
		try
		{
			EnvProviderRegistry.Register(p);
			Assert.NotNull(EnvProviderRegistry.Find("test-weather-service"));
			Assert.Equal("test-weather-service", EnvProviderRegistry.Owner(new Uri("https://data.example.org/api/x")).Id);
			Assert.Contains("data.example.org", EnvNetworkStatement.Build(new[] { EnvTopic.Weather }, 2, "", false));
			Assert.Contains("Test credit", EnvNetworkStatement.Credits(new[] { "test-weather-service" }));
		}
		finally
		{
			Assert.True(EnvProviderRegistry.Unregister("test-weather-service"));
		}
		Assert.Null(EnvProviderRegistry.Find("test-weather-service"));
		Assert.Null(EnvProviderRegistry.Owner(new Uri("https://data.example.org/api/x")));
		Assert.False(EnvProviderRegistry.Unregister("test-weather-service"));
	}

	[Theory]
	[InlineData("", "x.example.org")]
	[InlineData("a", "")]
	[InlineData("a", "host/path")]
	[InlineData("a", "host:8080")]
	[InlineData("open-meteo-forecast", "x.example.org")]
	public void Register_RefusesBadRecords(string id, string host)
	{
		Assert.Throws<ArgumentException>(() => EnvProviderRegistry.Register(new EnvProvider { Id = id, Host = host }));
	}

	[Fact]
	public void Register_RefusesNull()
	{
		Assert.Throws<ArgumentException>(() => EnvProviderRegistry.Register(null));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void TheConsentTextNamesEveryServiceItWouldContact_GeneratedFromTheRegistry(bool french)
	{
		EnvTopic[] all = { EnvTopic.Place, EnvTopic.Elevation, EnvTopic.Weather, EnvTopic.Climate, EnvTopic.Soil, EnvTopic.Hazards };
		string text = EnvNetworkStatement.Build(all, 2, "/tmp/cache-folder", french);
		foreach (EnvProvider p in EnvNetworkStatement.ProvidersFor(all))
		{
			Assert.Contains(p.Host, text);
			Assert.Contains(p.Name, text);
			Assert.Contains(p.Licence, text);
			Assert.Contains(p.TermsUrl, text);
			Assert.Contains(p.Purpose(french), text);
		}
		Assert.Contains("/tmp/cache-folder", text);
		Assert.Contains(french ? "Rien d'autre n'est envoyé" : "Nothing else is sent", text);
		Assert.DoesNotMatch(@"\{\d+\}", text);
	}

	[Fact]
	public void TheConsentTextMentionsOnlyTheHostsOfTheChosenTopics()
	{
		string text = EnvNetworkStatement.Build(new[] { EnvTopic.Soil }, 2, "", false);
		Assert.Contains("rest.isric.org", text);
		Assert.DoesNotContain("earthquake.usgs.gov", text);
		Assert.DoesNotContain("open-meteo.com", text);
		Assert.DoesNotContain("nominatim", text);
	}

	[Fact]
	public void WithNoTopicTheTextSaysNothingNeedsTheInternet()
	{
		string text = EnvNetworkStatement.Build(new EnvTopic[0], 2, "", false);
		Assert.Contains("Nothing you have chosen needs the internet", text);
		Assert.DoesNotContain("https://", text);
	}

	[Theory]
	[InlineData(0, "111.3")]
	[InlineData(1, "11.1")]
	[InlineData(2, "1.1")]
	[InlineData(3, "0.111")]
	public void TheConsentTextStatesHowCoarseTheSentCoordinatesAre(int decimals, string km)
	{
		string text = EnvNetworkStatement.Build(new[] { EnvTopic.Weather }, decimals, "", false);
		Assert.Contains("rounded to " + decimals + " decimal(s) (about " + km + " km)", text);
	}

	[Fact]
	public void ThePlaceSearchIsSaidToSendTheTypedNameNotCoordinates()
	{
		string text = EnvNetworkStatement.Build(new[] { EnvTopic.Place }, 2, "", false);
		Assert.Contains("the place name you typed (no coordinates)", text);
		string fr = EnvNetworkStatement.Build(new[] { EnvTopic.Place }, 2, "", true);
		Assert.Contains("le nom de lieu que vous avez saisi (sans coordonnées)", fr);
	}

	[Fact]
	public void TheUseNotesOfTheProvidersAreShown()
	{
		string text = EnvNetworkStatement.Build(new[] { EnvTopic.Weather, EnvTopic.Soil }, 2, "", false);
		Assert.Contains("non-commercial", text);
		Assert.Contains("foundation or geotechnical design", text);
	}

	[Fact]
	public void CreditsComeFromTheProvidersThatWereUsedOnly_SortedAndWithoutDuplicates()
	{
		IReadOnlyList<string> c = EnvNetworkStatement.Credits(new[] { "usgs-earthquakes", "open-meteo-forecast", "open-meteo-forecast", "nope" });
		Assert.Equal(2, c.Count);
		Assert.Contains("Open-Meteo.com", c[0]);
		Assert.Contains("U.S. Geological Survey", c[1]);
		Assert.Empty(EnvNetworkStatement.Credits(new string[0]));
	}

	[Fact]
	public void TheDefaultSettingsNeverAllowTheNetwork()
	{
		EnvOptions o = new EnvOptions();
		Assert.False(o.OnlineConsent);
		Assert.False(o.OfflineMode);
		Assert.Equal(EnvAccess.NoConsent, EnvConsent.Decide(o));
	}

	[Theory]
	[InlineData(false, false, EnvAccess.NoConsent)]
	[InlineData(true, false, EnvAccess.Allowed)]
	[InlineData(false, true, EnvAccess.Offline)]
	[InlineData(true, true, EnvAccess.Offline)]
	public void OfflineModeBeatsConsent(bool consent, bool offline, EnvAccess expected)
	{
		Assert.Equal(expected, EnvConsent.Decide(consent, offline));
	}
}
