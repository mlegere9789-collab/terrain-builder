using System;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class PlaceResolverTests
{
	private const string Answer = "[{\"place_id\":1,\"lat\":\"47.4086\",\"lon\":\"8.5070\",\"display_name\":\"Hönggerberg, Zürich, Switzerland\",\"category\":\"boundary\",\"type\":\"administrative\",\"importance\":0.4,\"boundingbox\":[\"47.40\",\"47.42\",\"8.49\",\"8.52\"]},"
		+ "{\"place_id\":2,\"lat\":\"46.50\",\"lon\":\"7.00\",\"display_name\":\"Hönggerberg, Somewhere else\",\"category\":\"place\",\"type\":\"hamlet\",\"importance\":0.1,\"boundingbox\":[\"46.49\",\"46.51\",\"6.99\",\"7.01\"]}]";

	private static ResolveOptions Online(FakeHttp http)
	{
		return new ResolveOptions { OnlineAllowed = true, Http = http, Delay = (t, c) => Task.CompletedTask };
	}

	[Fact]
	public async Task CoordinatesAndKnownNamesNeverGoOnline()
	{
		FakeHttp http = new FakeHttp().When(u => true, "[]");
		PlaceFix a = await PlaceResolver.ResolveAsync("52.0907, 5.1214", Online(http));
		PlaceFix b = await PlaceResolver.ResolveAsync("Kyoto, Japan", Online(http));
		Assert.Equal(PlaceKind.Decimal, a.Kind);
		Assert.Equal(PlaceKind.Gazetteer, b.Kind);
		Assert.Empty(http.Requested);
	}

	[Fact]
	public async Task UnknownNameWithoutConsentIsE1041AndTouchesNoNetwork()
	{
		FakeHttp http = new FakeHttp().When(u => true, Answer);
		ResolveOptions o = new ResolveOptions { OnlineAllowed = false, Http = http };
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("Hönggerberg", o));
		Assert.Equal("E1041", ex.Msg.Code);
		Assert.Empty(http.Requested);
	}

	[Fact]
	public async Task UnknownNameWithConsentGoesToNominatimWorldWide()
	{
		FakeHttp http = new FakeHttp().When(u => u.Contains("nominatim.openstreetmap.org/search"), Answer);
		PlaceFix f = await PlaceResolver.ResolveAsync("Hönggerberg", Online(http));
		Assert.Single(http.Requested);
		Assert.DoesNotContain("countrycodes", http.Requested[0]); // no country is preferred
		Assert.Contains("q=H%C3%B6nggerberg", http.Requested[0]);
		Assert.Equal(PlaceKind.Online, f.Kind);
		Assert.Equal("CH", f.Country);
		Assert.Equal(47.4086, f.Lat, 4);
		Assert.Single(f.Alternatives);
		Assert.Contains(f.Warnings, w => w.Code == "W1042");
		Assert.True(f.AccuracyM > 500.0);
		Assert.Equal("en", http.Headers[http.Requested[0]]["Accept-Language"]);
		Assert.Contains("OpenStreetMap", GeocoderOptions.AttributionText);
	}

	[Fact]
	public async Task FrenchUsersAskInFrenchStillWorldWide()
	{
		FakeHttp http = new FakeHttp().When(u => true, Answer);
		ResolveOptions o = Online(http);
		o.French = true;
		await PlaceResolver.ResolveAsync("Hönggerberg", o);
		Assert.Equal("fr,en", http.Headers[http.Requested[0]]["Accept-Language"]);
		Assert.DoesNotContain("countrycodes", http.Requested[0]);
		ResolveOptions restricted = Online(new FakeHttp().When(u => true, Answer));
		restricted.CountryCodes = "ch,li";
		FakeHttp h2 = (FakeHttp)restricted.Http;
		await PlaceResolver.ResolveAsync("Hönggerberg", restricted);
		Assert.Contains("countrycodes=ch%2Cli", h2.Requested[0]);
	}

	[Fact]
	public async Task NoResultsAndServiceErrorsAreReportedNotGuessed()
	{
		FakeHttp none = new FakeHttp().When(u => true, "[]");
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("Qwxzyv", Online(none)));
		Assert.Equal("E1041", ex.Msg.Code);
		FakeHttp down = new FakeHttp();
		TerraException ex2 = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("Qwxzyv", Online(down)));
		Assert.Equal("E1045", ex2.Msg.Code);
	}

	[Fact]
	public async Task NonPlaceTextIsNeverSentAnywhere()
	{
		FakeHttp http = new FakeHttp().When(u => true, Answer);
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => PlaceResolver.ResolveAsync("12 34 56 78 90", Online(http)));
		Assert.Equal("E1040", ex.Msg.Code);
		Assert.Empty(http.Requested);
	}

	// ------------------------------------------------------------------ plans

	[Theory]
	[InlineData("Utrecht, Netherlands", "NL", "EPSG:32631", "nl-pdok-ahn-dtm")]
	[InlineData("Bern, Switzerland", "CH", "EPSG:32632", "ch-swisstopo-swissalti3d")]
	[InlineData("Valparaíso, Chile", "CL", "EPSG:32719", "cl-ciren-lidar")]
	[InlineData("Nairobi, Kenya", "KE", "EPSG:32737", "xx-copernicus-glo30")]
	[InlineData("Kyoto, Japan", "JP", "EPSG:32653", "jp-gsi-dem")]
	[InlineData("Austin, United States", "US", "EPSG:32614", "us-usgs-3dep-dem1m")]
	public void PlansNameCountryZoneAndSources(string text, string country, string crs, string firstDem)
	{
		PlacePlan plan = PlacePlan.For(PlaceParser.Parse(text), 500);
		Assert.Equal(country, plan.Country);
		Assert.Equal(crs, plan.AutoCrs.Epsg);
		Assert.Equal(firstDem, plan.Providers[ProviderKind.Dem][0].Id);
		Assert.Equal(CrsSource.AutoUtm, plan.AutoCrs.Source);
		string en = plan.Describe(false);
		string fr = plan.Describe(true);
		Assert.Contains("Automatic map zone: " + crs, en);
		Assert.Contains("Zone de carte automatique : " + crs, fr);
		Assert.Contains("Country: ", en);
		Assert.Contains("Pays : ", fr);
		Assert.Contains("Étendue : ", fr);
		Assert.DoesNotContain("IGN", crs == "EPSG:32631" && country == "NL" ? en : "");
	}

	[Fact]
	public void SuggestedPrefersWhatCanBeSearchedWithoutAPerson()
	{
		PlacePlan nl = PlacePlan.For(PlaceParser.Parse("Utrecht, Netherlands"), 500);
		Assert.Equal("nl-pdok-ahn-dtm", nl.Suggested(ProviderKind.Dem).Id);
		PlacePlan de = PlacePlan.For(PlaceParser.Parse("Munich, Germany"), 500);
		// Bavaria is a web page: the plug-in offers the world-wide automatic source first for a hands-off search
		Assert.NotEqual(AccessKind.Portal, de.Suggested(ProviderKind.Dem).AccessKind);
		Assert.Equal("de-by-opengeodata", de.Providers[ProviderKind.Dem][0].Id);
	}

	[Fact]
	public void AreasAtSeaOrAtThePoleStillGetAnAnswerOrAnHonestNone()
	{
		PlacePlan sea = PlacePlan.For(PlaceParser.Parse("-40.0 -140.0"), 1000);
		Assert.Equal("", sea.Country);
		Assert.Contains("at sea", sea.Describe(false));
		Assert.All(PlacePlan.Kinds, k => Assert.NotEmpty(sea.Providers[k])); // the world-wide sources answer everywhere
		PlacePlan pole = PlacePlan.For(PlaceParser.Parse("89.95 10"), 1000);
		Assert.Equal("EPSG:5041", pole.AutoCrs.Epsg);
		PlacePlan fiji = PlacePlan.For(PlaceParser.Parse("-16.85 -179.99"), 40000);
		Assert.True(fiji.Area.CrossesAntimeridian || fiji.Area.West < -179.0);
		Assert.NotEmpty(fiji.Providers[ProviderKind.Dem]);
		Assert.Throws<ArgumentException>(() => PlacePlan.For(PlaceParser.Parse("0 0"), 0));
	}

	[Fact]
	public void WorldwideCreditsComeFromTheChosenProvidersOnly()
	{
		PlacePlan plan = PlacePlan.For(PlaceParser.Parse("Nairobi, Kenya"), 500);
		var credits = ProviderRegistry.Credits(new[] { plan.Suggested(ProviderKind.Dem) });
		Assert.Single(credits);
		Assert.Contains("Copernicus", credits[0]);
		Assert.DoesNotContain("IGN", credits[0]);
	}
}
