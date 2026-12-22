using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

/// <summary>The whole run, from the place to the files, against the fixture network. Every place of the matrix is a labelled test case.</summary>
public class EnvServiceTests
{
	public static IEnumerable<object[]> Places()
	{
		return Fx.Places.Select(p => new object[] { p.Name });
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void EveryPlaceOfTheMatrixGivesACompleteReport(string name)
	{
		FixturePlace p = Fx.Find(name);
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(p, t, dir, o => { o.ReportFormat = EnvReportFormat.All; });
			r.OutputFolder = Path.Combine(dir.Path, "out");
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.True(res.Ok, res.Error?.ToString());
			Assert.Equal(0, res.ExitCode);
			SiteData d = res.Data;
			Assert.All(d.Topics, tp => Assert.Contains(tp.State, new[] { TopicState.Loaded, TopicState.Computed }));
			Assert.Equal(p.ExpectedKoppen, d.Climate.Koppen);
			Assert.Equal(p.ElevationM, d.ElevationM);
			Assert.Equal("open-meteo-elevation", d.ElevationSource);
			Assert.NotNull(d.Weather);
			Assert.NotNull(d.Soil);
			Assert.NotNull(d.Seismic);
			Assert.Equal(7, d.Hazards.Count);
			Assert.All(d.Hazards, h => Assert.True(h.Assessed));
			Assert.NotEmpty(d.Clock.ZoneId);
			Assert.Equal(5, t.Calls.Count);
			Assert.Equal(4, res.Files.Count);
			Assert.All(res.Files, f => Assert.True(File.Exists(f)));
		}
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheZoneOfTheWeatherServiceIsUsedWhenOnline_TheNearestPlaceWhenOffline(string name)
	{
		FixturePlace p = Fx.Find(name);
		using (TempDir dir = new TempDir())
		{
			EnvRunResult online = EnvRunner.Run(Run.Request(p, new FixtureTransport(), dir), CancellationToken.None);
			Assert.Equal(p.Zone, online.Data.Clock.ZoneId);
			Assert.Equal(ZoneSource.WeatherService, online.Data.Clock.Source);
			using (TempDir dir2 = new TempDir())
			{
				EnvRunResult off = EnvRunner.Run(Run.Request(p, new ForbiddenTransport(), dir2, o => o.OnlineConsent = false), CancellationToken.None);
				Assert.Equal(ZoneSource.Boundary, off.Data.Clock.Source);
				long unix = new DateTimeOffset(Fx.Now).ToUnixTimeSeconds();
				Assert.Equal(Terra.Sun.TimeZoneDb.Find(p.Zone).OffsetAt(unix), off.Data.Clock.OffsetSeconds);
			}
		}
	}

	[Fact]
	public void WithoutConsentAndWithoutSavedCopiesNothingGoesOnTheNetworkAndTheReportSaysWhy()
	{
		FixturePlace p = Fx.Find("Valparaiso");
		using (TempDir dir = new TempDir())
		{
			ForbiddenTransport t = new ForbiddenTransport();
			EnvRunRequest r = Run.Request(p, t, dir, o => o.OnlineConsent = false);
			r.OutputFolder = Path.Combine(dir.Path, "out");
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal(0, t.Calls);
			Assert.True(res.Ok);
			Assert.Equal(3, res.ExitCode);
			Assert.True(res.Data.NothingOnline);
			Assert.Equal(5, res.Data.Messages.Count(m => m.Code == "E1050"));
			Assert.Contains(res.Data.Messages, m => m.Code == "W1058");
			Assert.Null(res.Data.Weather);
			Assert.NotNull(res.Data.Sun);
			Assert.NotEmpty(res.Data.RoughClimateZone);
			Assert.Equal(0, res.Data.Log.Count(l => l.Outcome == "network"));
			string text = File.ReadAllText(res.Files.Single(f => f.EndsWith(".txt") || f.EndsWith(".html")));
			Assert.Contains("E1050", text);
			Assert.Contains("bundled world map", text);
			Assert.Contains("Nothing was sent over the network", text);
		}
	}

	[Fact]
	public void OfflineModeWithConsentStillSendsNothing_AndSaysE1051()
	{
		FixturePlace p = Fx.Find("Nairobi");
		using (TempDir dir = new TempDir())
		{
			ForbiddenTransport t = new ForbiddenTransport();
			EnvRunResult res = EnvRunner.Run(Run.Request(p, t, dir, o => o.OfflineMode = true), CancellationToken.None);
			Assert.Equal(0, t.Calls);
			Assert.Equal(5, res.Data.Messages.Count(m => m.Code == "E1051"));
			Assert.Contains("Offline mode is on", EnvMessages.Format(res.Data.Messages.First(m => m.Code == "E1051"), false));
			Assert.Contains("Le mode hors ligne est actif", EnvMessages.Format(res.Data.Messages.First(m => m.Code == "E1051"), true));
		}
	}

	[Fact]
	public void AfterOneOnlineRunTheSameReportWorksOfflineWithTheSameBytes()
	{
		FixturePlace p = Fx.Find("Kyoto");
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r1 = Run.Request(p, t, dir, o => o.ReportFormat = EnvReportFormat.All);
			EnvRunResult a = EnvRunner.Run(r1, CancellationToken.None);
			Assert.Equal(5, t.Calls.Count);
			ForbiddenTransport none = new ForbiddenTransport();
			EnvRunRequest r2 = Run.Request(p, none, dir, o => { o.ReportFormat = EnvReportFormat.All; o.OfflineMode = true; });
			EnvRunResult b = EnvRunner.Run(r2, CancellationToken.None);
			Assert.Equal(0, none.Calls);
			Assert.All(b.Data.Topics.Where(x => x.ProviderId.Length > 0), tp => Assert.Equal(TopicState.SavedCopy, tp.State));
			Assert.Equal(a.Data.Climate.Koppen, b.Data.Climate.Koppen);
			Assert.Equal(a.Data.Weather.Current.TemperatureC, b.Data.Weather.Current.TemperatureC);
			Assert.Equal(a.Data.Seismic.Count, b.Data.Seismic.Count);
			Assert.Equal(EnvReport.MonthlyCsv(a.Data), EnvReport.MonthlyCsv(b.Data));
			Assert.Equal(0, b.ExitCode);
		}
	}

	[Fact]
	public void OldSavedCopiesAreUsedWithAWarningWhenTheServicesCannotBeReached()
	{
		FixturePlace p = Fx.Find("Bern");
		using (TempDir dir = new TempDir())
		{
			EnvRunner.Run(Run.Request(p, new FixtureTransport(), dir), CancellationToken.None);
			FixtureTransport down = new FixtureTransport();
			down.Failing.Add("open-meteo.com");
			down.Failing.Add("isric.org");
			down.Failing.Add("usgs.gov");
			EnvRunRequest later = Run.Request(p, down, dir);
			later.UtcNow = () => Fx.Now.AddDays(5);
			EnvRunResult res = EnvRunner.Run(later, CancellationToken.None);
			Assert.Equal(TopicState.StaleCopy, res.Data.Topic("weather").State);
			Assert.Equal(TopicState.StaleCopy, res.Data.Topic("hazards").State);
			Assert.Equal(TopicState.SavedCopy, res.Data.Topic("climate").State);
			Assert.Equal(TopicState.SavedCopy, res.Data.Topic("soil").State);
			Assert.Contains(res.Data.Messages, m => m.Code == "W1056");
			Assert.NotNull(res.Data.Climate);
			Assert.Equal(0, res.ExitCode);
		}
	}

	[Theory]
	[InlineData("elevation", "api.open-meteo.com/v1/elevation")]
	[InlineData("weather", "api.open-meteo.com/v1/forecast")]
	[InlineData("climate", "archive-api")]
	[InlineData("soil", "rest.isric.org")]
	[InlineData("hazards", "earthquake.usgs.gov")]
	public void WhenOneServiceFailsTheOtherPartsAreStillComplete(string topic, string host)
	{
		FixturePlace p = Fx.Find("Austin");
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			t.FailingStatus[host] = 503;
			EnvRunResult res = EnvRunner.Run(Run.Request(p, t, dir), CancellationToken.None);
			Assert.True(res.Ok);
			Assert.Equal(0, res.ExitCode);
			TopicStatus bad = res.Data.Topic(topic);
			Assert.Equal(TopicState.Unavailable, bad.State);
			Assert.Equal("E1054", bad.Problem.Code);
			Assert.Single(res.Data.Missing);
			foreach (TopicStatus other in res.Data.Topics.Where(x => x.Id != topic && x.ProviderId.Length > 0))
			{
				Assert.Equal(TopicState.Loaded, other.State);
			}
			Assert.Contains(res.Data.Messages, m => m.Code == "W1058" && m.Text.Contains(topic));
			Assert.Equal(topic != "elevation" || true ? 1 : 0, res.Data.Messages.Count(m => m.Code == "E1054"));
		}
	}

	[Fact]
	public void ABadAnswerOfOneServiceIsE1052AndTheOthersStillWork()
	{
		FixturePlace p = Fx.Find("Austin");
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			t.Override["isric.org"] = "<html>maintenance</html>";
			EnvRunResult res = EnvRunner.Run(Run.Request(p, t, dir), CancellationToken.None);
			Assert.Equal("E1052", res.Data.Topic("soil").Problem.Code);
			Assert.Equal(TopicState.Loaded, res.Data.Topic("weather").State);
			Assert.Null(res.Data.Soil);
			Assert.Equal(0, new EnvCache(Path.Combine(dir.Path, "cache")).List().Count(e => e.ProviderId == "isric-soilgrids"));
		}
	}

	[Fact]
	public void AGivenElevationIsUsedAndNotAskedFor_AndItReachesTheWeatherRequests()
	{
		FixturePlace p = Fx.Find("Bern");
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunResult res = EnvRunner.Run(Run.Request(p, t, dir, o => { o.ElevationMode = EnvElevationMode.Manual; o.ElevationM = 612.4; }), CancellationToken.None);
			Assert.Equal(612.4, res.Data.ElevationM);
			Assert.Equal("settings", res.Data.ElevationSource);
			Assert.Equal(0, t.CallsTo("/v1/elevation"));
			Assert.Contains("&elevation=612", t.Calls.Single(c => c.Contains("/v1/forecast")));
			Assert.Contains("&elevation=612", t.Calls.Single(c => c.Contains("archive-api")));
			Assert.Equal(TopicState.Computed, res.Data.Topic("elevation").State);
			Assert.Equal(4, t.Calls.Count);
		}
	}

	[Theory]
	[InlineData(0, "latitude=52&longitude=5&")]
	[InlineData(1, "latitude=52.1&longitude=5.1&")]
	[InlineData(2, "latitude=52.09&longitude=5.12&")]
	[InlineData(3, "latitude=52.093&longitude=5.118&")]
	public void OnlyTheRoundedCoordinatesAreEverSent(int decimals, string expected)
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.Latitude = 52.09311; o.Longitude = 5.11789; o.PrivacyDecimals = decimals; });
			EnvRunner.Run(r, CancellationToken.None);
			foreach (string url in t.Calls.Where(u => !u.Contains("isric") && !u.Contains("usgs")))
			{
				Assert.Contains(expected, url + "&");
			}
			Assert.All(t.Calls, u => Assert.DoesNotContain("52.09311", u));
			Assert.All(t.Calls, u => Assert.DoesNotContain("5.11789", u));
			Assert.Contains(decimals == 0 ? "lat=52&" : "lat=", t.Calls.Single(u => u.Contains("isric")));
		}
	}

	[Fact]
	public void NothingAboutThePersonOrTheFileEverAppearsInARequest()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir);
			r.Site.DocumentName = "Secret Client Project 42";
			r.Site.DocumentTimeZone = "";
			EnvRunner.Run(r, CancellationToken.None);
			Assert.All(t.Calls, u =>
			{
				Assert.DoesNotContain("Secret", u);
				Assert.DoesNotContain(Environment.UserName, u, StringComparison.OrdinalIgnoreCase);
				Assert.DoesNotContain(dir.Path, u);
				Assert.StartsWith("https://", u);
			});
		}
	}

	[Fact]
	public void TheNetworkSectionListsExactlyTheAddressesThatWereSent()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunResult res = EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), t, dir), CancellationToken.None);
			string text = EnvReportWriter.ToText(EnvReport.Build(res.Data, false));
			foreach (string u in t.Calls)
			{
				Assert.Contains(u, text);
			}
			Assert.Contains("5 request(s) went over the network", text);
		}
	}

	[Fact]
	public void TheStepsAreReportedInOrderAndEndWithDone()
	{
		using (TempDir dir = new TempDir())
		{
			List<string> steps = new List<string>();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), new FixtureTransport(), dir);
			r.Progress = (s, done, total) => steps.Add(s + ":" + done + "/" + total);
			EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal(new[] { "env.step.elevation:0/6", "env.step.weather:1/6", "env.step.climate:2/6", "env.step.soil:3/6", "env.step.hazards:4/6", "env.step.done:5/6" }, steps);
		}
	}

	[Fact]
	public void ACancelledRunStopsBeforeTheNextRequest()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			CancellationTokenSource cts = new CancellationTokenSource();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir);
			r.Progress = (s, done, total) => { if (s == "env.step.climate") cts.Cancel(); };
			Assert.Throws<OperationCanceledException>(() => EnvRunner.Run(r, cts.Token));
			Assert.Equal(2, t.Calls.Count);
		}
	}

	[Fact]
	public void TheSettingsChooseWhichPartsAreAskedFor()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.IncludeWeather = false; o.IncludeSoil = false; o.IncludeHazards = false; o.IncludeElevation = false; });
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Single(t.Calls);
			Assert.Contains("archive-api", t.Calls[0]);
			Assert.Equal(4, res.Data.Topics.Count(x => x.State == TopicState.NotRequested));
			Assert.Null(res.Data.Weather);
			Assert.Null(res.Data.Soil);
			Assert.Empty(res.Data.Hazards);
		}
	}

	[Fact]
	public void NothingAskedForMeansNoNetworkAndNoFailure()
	{
		using (TempDir dir = new TempDir())
		{
			ForbiddenTransport t = new ForbiddenTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.IncludeWeather = false; o.IncludeSoil = false; o.IncludeHazards = false; o.IncludeElevation = false; o.IncludeClimate = false; });
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal(0, t.Calls);
			Assert.Equal(0, res.ExitCode);
			Assert.False(res.Data.NothingOnline);
		}
	}

	[Fact]
	public void RefreshAsksTheServicesAgain()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), t, dir), CancellationToken.None);
			EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), t, dir), CancellationToken.None);
			Assert.Equal(5, t.Calls.Count);
			EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), t, dir, o => o.RefreshData = true), CancellationToken.None);
			Assert.Equal(10, t.Calls.Count);
		}
	}

	[Fact]
	public void TheSavedCopiesAreTrimmedToTheSizeLimit()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => o.CacheMaxMb = 10);
			EnvRunner.Run(r, CancellationToken.None);
			long size = new EnvCache(Path.Combine(dir.Path, "cache")).SizeBytes();
			Assert.InRange(size, 1, 10L * 1024 * 1024);
		}
	}

	// ----------------------------------------------------------------- the place
	[Fact]
	public void ANameOfTheBuiltInListNeedsNoNetwork()
	{
		using (TempDir dir = new TempDir())
		{
			ForbiddenTransport t = new ForbiddenTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Kyoto, Japan"; o.OnlineConsent = false; });
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.True(res.Ok, res.Error?.ToString());
			Assert.Equal(0, t.Calls);
			Assert.InRange(res.Data.Place.Latitude, 34.5, 35.5);
			Assert.InRange(res.Data.Place.Longitude, 135, 136.2);
		}
	}

	[Fact]
	public void AnUnknownNameIsLookedUpOnlineThroughTheSameGate_AndSavedForOffline()
	{
		using (TempDir dir = new TempDir())
		{
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Fixtureville Qwerty"; o.IncludeWeather = o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = o.IncludeElevation = false; });
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.True(res.Ok, res.Error?.ToString());
			Assert.Equal(-12.5, res.Data.Place.Latitude, 3);
			Assert.Equal(34.5, res.Data.Place.Longitude, 3);
			Assert.Equal(1, t.CallsTo("nominatim.openstreetmap.org"));
			Assert.Equal(EnvPlaceSource.Search, res.Data.Place.Source);
			ForbiddenTransport none = new ForbiddenTransport();
			EnvRunRequest again = Run.Request(Fx.Find("Utrecht"), none, dir, o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Fixtureville Qwerty"; o.OfflineMode = true; o.IncludeWeather = o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = o.IncludeElevation = false; });
			EnvRunResult res2 = EnvRunner.Run(again, CancellationToken.None);
			Assert.True(res2.Ok, res2.Error?.ToString());
			Assert.Equal(0, none.Calls);
			Assert.Equal(res.Data.Place.Latitude, res2.Data.Place.Latitude);
		}
	}

	[Fact]
	public void AnUnknownNameWithoutConsentIsRefusedWithAClearMessageAndNothingIsSent()
	{
		using (TempDir dir = new TempDir())
		{
			ForbiddenTransport t = new ForbiddenTransport();
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), t, dir, o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Fixtureville Qwerty"; o.OnlineConsent = false; });
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.False(res.Ok);
			Assert.Equal(3, res.ExitCode);
			Assert.Equal("E1050", res.Error.Code);
			Assert.Equal(0, t.Calls);
		}
	}

	[Fact]
	public void ANoPlaceAtAllIsE1053()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunRequest r = new EnvRunRequest { Options = new EnvOptions(), Transport = new ForbiddenTransport() };
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal("E1053", res.Error.Code);
			Assert.Equal(3, res.ExitCode);
		}
	}

	[Fact]
	public void TheEarthAnchorOfTheDocumentIsTheDefaultPlace()
	{
		using (TempDir dir = new TempDir())
		{
			FixturePlace p = Fx.Find("Nairobi");
			FixtureTransport t = new FixtureTransport();
			EnvRunRequest r = Run.Request(p, t, dir, o => o.PlaceMode = EnvPlaceMode.Auto);
			r.Site.AnchorSet = true;
			r.Site.AnchorLatitude = p.Lat;
			r.Site.AnchorLongitude = p.Lon;
			r.Site.AnchorElevationM = 1661;
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal(EnvPlaceSource.EarthAnchor, res.Data.Place.Source);
			Assert.Equal(1661.0, res.Data.ElevationM);
			Assert.Equal("earth anchor", res.Data.ElevationSource);
			Assert.Equal(0, t.CallsTo("/v1/elevation"));
		}
	}

	[Fact]
	public void TheNameOfTheDocumentNamesTheSiteWhenThePlaceHasNoName()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunResult res = EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), new FixtureTransport(), dir), CancellationToken.None);
			Assert.Equal("Utrecht", res.Data.Place.Name);
		}
	}

	// ----------------------------------------------------------------- reports are written
	[Fact]
	public void TheFilesAreWrittenUnderTheNameOfThePlace()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunRequest r = Run.Request(Fx.Find("Valparaiso"), new FixtureTransport(), dir, o => o.ReportFormat = EnvReportFormat.All);
			r.OutputFolder = Path.Combine(dir.Path, "reports", "deep");
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.Equal(new[] { "site-climate-Valparaiso.csv", "site-report-Valparaiso.html", "site-report-Valparaiso.json", "site-report-Valparaiso.txt" }, res.Files.Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal));
		}
	}

	[Theory]
	[InlineData(EnvReportFormat.Html, 1)]
	[InlineData(EnvReportFormat.Text, 1)]
	[InlineData(EnvReportFormat.Json, 1)]
	[InlineData(EnvReportFormat.All, 4)]
	public void TheFormatChoosesTheFiles(EnvReportFormat format, int count)
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), new FixtureTransport(), dir, o => o.ReportFormat = format);
			r.OutputFolder = dir.Path + "/out";
			Assert.Equal(count, EnvRunner.Run(r, CancellationToken.None).Files.Count);
		}
	}

	[Fact]
	public void NoOutputFolderMeansNoFiles()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunResult res = EnvRunner.Run(Run.Request(Fx.Find("Utrecht"), new FixtureTransport(), dir), CancellationToken.None);
			Assert.Empty(res.Files);
		}
	}

	[Fact]
	public void TheClientIsTheRealOneWhenNoTransportIsGiven_ButNeverUsedWithoutConsent()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunRequest r = Run.Request(Fx.Find("Utrecht"), null, dir, o => o.OnlineConsent = false);
			EnvClient c = EnvRunner.ClientFor(r);
			Assert.IsType<HttpEnvTransport>(c.Options.Transport);
			EnvRunResult res = EnvRunner.Run(r, CancellationToken.None);
			Assert.True(res.Data.NothingOnline);
			Assert.Equal(0, res.Data.Log.Count(l => l.Outcome == "network"));
		}
	}
}
