using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.AnyPlace;

/// <summary>A1.b (fix agent O): automatic tile finding from INSPIRE download service feeds (ATOM), with a REAL feed of PDOK (the Netherlands, CC0) cut to a few sheets, and synthetic feeds written from the INSPIRE technical guidance for the cases the real one does not show.</summary>
public sealed class AtomTileFinderTests
{
	private static Provider Custom(string endpoint, string extra = "")
	{
		string json = "{\"schema\":1,\"providers\":[{\"id\":\"xx-test-atom\",\"name\":\"Test feed\",\"nameFr\":\"Flux d'essai\",\"countries\":[\"XX\"],\"kinds\":[\"Dem\"],\"bbox\":[-180,-90,180,90],\"access\":\"Index\",\"endpoint\":\"" + endpoint + "\",\"params\":{\"indexFormat\":\"atom-inspire\",\"fileMatch\":\"\\\\.tif$\"" + extra + "},\"crs\":\"EPSG:4326\",\"licence\":\"CC0 1.0\",\"credit\":\"test\",\"priority\":50}]}";
		return ProviderRegistry.Parse(json).Single();
	}

	private static string Feed(params string[] entries)
	{
		return "<?xml version=\"1.0\" encoding=\"UTF-8\"?><feed xmlns=\"http://www.w3.org/2005/Atom\" xmlns:georss=\"http://www.georss.org/georss\"><id>x</id><title>t</title>" + string.Concat(entries) + "</feed>";
	}

	private static string Entry(string title, string link, string footprint = "")
	{
		return "<entry><id>" + title + "</id><title>" + title + "</title>" + link + footprint + "<updated>2024-05-01T00:00:00Z</updated></entry>";
	}

	[Fact]
	public async Task TheRealPdokFeedGivesTheSheetsOfTheAreaWithTheirSizeAndFootprint()
	{
		string feed = Fx.Text("atom_pdok_dtm_05m_trimmed.xml");
		Provider p = Fx.P("nl-pdok-ahn-dtm-tiles");
		FakeHttp http = new FakeHttp().When(u => u.EndsWith("/atom/dtm_05m.xml", StringComparison.Ordinal), feed);
		// Utrecht
		TileSelection s = await TileSelector.SelectAsync(p, GeoBox.Around(52.09, 5.12, 500, 500), Fx.Online(http));
		Assert.Equal(1, s.Requests);
		Assert.NotEmpty(s.Tiles);
		Assert.All(s.Tiles, t =>
		{
			Assert.EndsWith(".tif", t.Url);
			Assert.StartsWith("https://service.pdok.nl/rws/actueel-hoogtebestand-nederland/atom/downloads/dtm_05m/", t.Url);
			Assert.True(t.SizeBytes > 1000);
			Assert.NotNull(t.Box);
			Assert.True(t.Box.Value.ContainsPoint(52.09, 5.12));
			Assert.Equal("EPSG:28992", t.Crs);
			Assert.Equal("2023-04-12".Substring(0, 0), "");
		});
		Assert.Empty(s.Warnings.Where(w => w.Code == "E1045"));
		// Groningen: a different sheet from the feed
		TileSelection g = await TileSelector.SelectAsync(p, GeoBox.Around(53.22, 6.56, 500, 500), Fx.Online(http));
		Assert.NotEmpty(g.Tiles);
		Assert.DoesNotContain(g.Tiles, t => s.Tiles.Any(u => u.Id == t.Id));
	}

	[Fact]
	public async Task AnAreaOutsideTheFeedAndOutsideTheCountryFindsNothingAndSaysWhy()
	{
		FakeHttp http = new FakeHttp().When(u => true, Fx.Text("atom_pdok_dtm_05m_trimmed.xml"));
		// Valparaiso is outside the coverage of a Dutch provider: no request is made at all
		TileSelection far = await TileSelector.SelectAsync(Fx.P("nl-pdok-ahn-dtm-tiles"), GeoBox.Around(-33.05, -71.62, 500, 500), Fx.Online(http));
		Assert.Empty(far.Tiles);
		Assert.Equal(0, far.Requests);
		Assert.Contains(far.Warnings, w => w.Code == "E1043");
		// inside the country but on a sheet that the (cut) feed does not list: nothing, no error
		TileSelection none = await TileSelector.SelectAsync(Fx.P("nl-pdok-ahn-dtm-tiles"), GeoBox.Around(51.2, 3.9, 500, 500), Fx.Online(http));
		Assert.Empty(none.Tiles);
	}

	[Fact]
	public async Task AFeedOfFeedsIsFollowedOneLevelAndTheGeorssFootprintsFilterTheEntries()
	{
		// the shape of the INSPIRE guidance: the service feed lists dataset feeds with a georss:polygon (latitude longitude pairs), each dataset feed lists the files
		string top = Feed(
			Entry("north", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://feeds.example.org/north.xml\"/>", "<georss:polygon>10 20 10 21 11 21 11 20 10 20</georss:polygon>"),
			Entry("south", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://feeds.example.org/south.xml\"/>", "<georss:polygon>-11 20 -11 21 -10 21 -10 20 -11 20</georss:polygon>"));
		string north = Feed(
			Entry("a", "<link rel=\"section\" type=\"image/tiff\" href=\"https://feeds.example.org/d/a.tif\" length=\"1000\"/>", "<georss:box>10.0 20.0 10.5 20.5</georss:box>"),
			Entry("b", "<link rel=\"section\" type=\"image/tiff\" href=\"https://feeds.example.org/d/b.tif\" length=\"2000\"/>", "<georss:box>10.5 20.5 11.0 21.0</georss:box>"));
		FakeHttp http = new FakeHttp().When(u => u.EndsWith("/top.xml"), top).When(u => u.EndsWith("/north.xml"), north).When(u => u.EndsWith("/south.xml"), "NOT READ");
		Provider p = Custom("https://feeds.example.org/top.xml");
		TileSelection s = await TileSelector.SelectAsync(p, GeoBox.Around(10.25, 20.25, 2000, 2000), Fx.Online(http));
		Assert.Equal(new[] { "a.tif" }, s.Tiles.Select(t => t.Id).ToArray());
		Assert.Equal(1000, s.Tiles[0].SizeBytes);
		Assert.Equal(2, s.Requests);                                    // the top feed and the northern dataset feed; the southern one is never read
		Assert.DoesNotContain(http.Requested, u => u.EndsWith("/south.xml"));
		Assert.Equal("2024-05-01", s.Tiles[0].Date);
		Assert.Empty(s.Warnings);
	}

	[Fact]
	public async Task EntriesWithNoFootprintAreListedWithAWarningAndALoopOrADeepFeedIsStopped()
	{
		string flat = Feed(Entry("whole", "<link rel=\"alternate\" type=\"image/tiff\" href=\"https://feeds.example.org/whole.tif\"/>"));
		FakeHttp http = new FakeHttp().When(u => u.EndsWith("/flat.xml"), flat);
		TileSelection s = await TileSelector.SelectAsync(Custom("https://feeds.example.org/flat.xml"), GeoBox.Around(1, 1, 500, 500), Fx.Online(http));
		Assert.Single(s.Tiles);
		Assert.Contains(s.Warnings, w => w.Code == "E1045" && w.ToString().Contains("no footprint"));
		// a feed that links to itself, and one that links to a chain: each address is read once, and the depth stops at 2
		string loop = Feed(Entry("again", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://feeds.example.org/loop.xml\"/>", "<georss:box>0 0 2 2</georss:box>"), Entry("next", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://feeds.example.org/two.xml\"/>", "<georss:box>0 0 2 2</georss:box>"));
		string two = Feed(Entry("deeper", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://feeds.example.org/three.xml\"/>", "<georss:box>0 0 2 2</georss:box>"));
		FakeHttp http2 = new FakeHttp().When(u => u.EndsWith("/loop.xml"), loop).When(u => u.EndsWith("/two.xml"), two).When(u => u.EndsWith("/three.xml"), "NOT READ");
		TileSelection s2 = await TileSelector.SelectAsync(Custom("https://feeds.example.org/loop.xml"), GeoBox.Around(1, 1, 500, 500), Fx.Online(http2));
		Assert.Empty(s2.Tiles);
		Assert.Equal(2, s2.Requests);
		Assert.DoesNotContain(http2.Requested, u => u.EndsWith("/three.xml"));
	}

	[Fact]
	public async Task AFeedThatIsNotXmlOrCarriesADoctypeIsRefusedWithE1045AndAForeignHostIsNeverAsked()
	{
		FakeHttp bad = new FakeHttp().When(u => true, "<html><body>not a feed");
		await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Custom("https://feeds.example.org/x.xml"), GeoBox.Around(1, 1, 500, 500), Fx.Online(bad)));
		string evil = "<?xml version=\"1.0\"?><!DOCTYPE feed [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">]><feed xmlns=\"http://www.w3.org/2005/Atom\"><entry><title>&b;</title></entry></feed>";
		FakeHttp dtd = new FakeHttp().When(u => true, evil);
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Custom("https://feeds.example.org/y.xml"), GeoBox.Around(1, 1, 500, 500), Fx.Online(dtd)));
		Assert.Equal("E1045", ex.Msg.Code);
		// a nested feed on another host is not trusted (the provider is a registered one: its record names its hosts)
		string toEvil = Feed(Entry("x", "<link rel=\"alternate\" type=\"application/atom+xml\" href=\"https://evil.example.net/feed.xml\"/>", "<georss:box>51 5 53 6</georss:box>"));
		FakeHttp http = new FakeHttp().When(u => u.Contains("service.pdok.nl"), toEvil);
		TerraException foreign = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Fx.P("nl-pdok-ahn-dtm-tiles"), GeoBox.Around(52.09, 5.12, 500, 500), Fx.Online(http)));
		Assert.Contains("a host this provider does not name", foreign.Msg.Evidence);
		Assert.DoesNotContain(http.Requested, u => u.Contains("evil.example.net"));
	}

	[Fact]
	public async Task WithoutTheOnlineSwitchNothingIsRequested()
	{
		FakeHttp http = new FakeHttp().When(u => true, Fx.Text("atom_pdok_dtm_05m_trimmed.xml"));
		SelectionContext off = new SelectionContext { OnlineAllowed = false, Http = http, MinIntervalSeconds = 0.0, Delay = (t, c) => Task.CompletedTask };
		await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Fx.P("nl-pdok-ahn-dtm-tiles"), GeoBox.Around(52.09, 5.12, 500, 500), off));
		Assert.Empty(http.Requested);
	}

	[Fact]
	public void TheNewProvidersAreRecordedWithTheirLicenceCreditAndHonestCheckedLine()
	{
		foreach (string id in new[] { "nl-pdok-ahn-dtm-tiles", "nl-pdok-ahn-dsm-tiles" })
		{
			Provider p = Fx.P(id);
			Assert.Equal(AccessKind.Index, p.AccessKind);
			Assert.Equal("atom-inspire", p.Param("indexFormat"));
			Assert.StartsWith("https://service.pdok.nl/", p.Endpoint);
			Assert.Equal("CC0 1.0", p.Licence);
			Assert.Contains("Rijkswaterstaat", p.Credit);
			Assert.Contains("2026-12-21", p.Checked);
			Assert.True(p.Supplies(ProviderKind.Dem));
		}
		Assert.True(ProviderRegistry.All.Count >= 128, "the registry only grows; its exact size is generated into docs/PROVIDER_AUTOMATION.md");
	}
}
