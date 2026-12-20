using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

[Collection("Localization")]
public class EnvUiAndDocSummaryTests
{
	private static EnvDialogModel Model(Action<EnvOptions> o = null, Action<EnvSiteInputs> s = null)
	{
		EnvOptions opt = new EnvOptions { PlaceMode = EnvPlaceMode.Manual, Latitude = 35.01, Longitude = 135.77 };
		o?.Invoke(opt);
		EnvDialogModel m = new EnvDialogModel(opt);
		s?.Invoke(m.Site);
		return m;
	}

	[Fact]
	public void TheWindowHasThreePagesAndBackIsOffOnTheFirst()
	{
		EnvDialogModel m = Model();
		Assert.Equal(EnvPage.Place, m.Page);
		Assert.False(m.CanBack);
		Assert.False(m.Back());
		Assert.True(m.TryNext(out bool fin));
		Assert.False(fin);
		Assert.Equal(EnvPage.Data, m.Page);
		Assert.True(m.CanBack);
		Assert.True(m.TryNext(out fin));
		Assert.Equal(EnvPage.Report, m.Page);
		Assert.Equal("env.ui.make", m.NextKey);
		Assert.True(m.TryNext(out fin));
		Assert.True(fin);
		Assert.True(m.Confirmed);
	}

	[Fact]
	public void BackGoesBackOnePageAtATimeAndKeepsTheSettings()
	{
		EnvDialogModel m = Model(o => o.Latitude = -33.04);
		m.TryNext(out _);
		m.TryNext(out _);
		Assert.True(m.Back());
		Assert.Equal(EnvPage.Data, m.Page);
		Assert.True(m.Back());
		Assert.Equal(EnvPage.Place, m.Page);
		Assert.Equal(-33.04, m.Options.Latitude);
	}

	[Fact]
	public void ExitAsksOnlyWhenSomethingWasChangedAndNothingWasMade()
	{
		EnvDialogModel m = Model();
		Assert.False(m.Exit());
		m.Dirty = true;
		Assert.True(m.Exit());
		m.TryNext(out _);
		m.TryNext(out _);
		m.TryNext(out _);
		Assert.False(m.Exit());
	}

	[Theory]
	[InlineData(95.0, 0.0)]
	[InlineData(0.0, 200.0)]
	public void AnImpossiblePlaceStopsTheFirstPageWithTheMessage(double lat, double lon)
	{
		EnvDialogModel m = Model(o => { o.Latitude = lat; o.Longitude = lon; });
		Assert.False(m.TryNext(out _));
		Assert.Equal(EnvPage.Place, m.Page);
		Assert.Equal("E1053", m.Problem.Code);
	}

	[Fact]
	public void ANameNotInTheListNeedsConsentOrCoordinates_AndSaysWhichInTheRightWords()
	{
		EnvDialogModel m = Model(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Zzyzxville Nowhere Qq"; });
		Assert.False(m.TryNext(out _));
		Assert.Equal("env.ui.need.search.consent", m.ProblemKey);
		Assert.Null(m.Problem);
		m.Options.OfflineMode = true;
		m.Options.OnlineConsent = true;
		Assert.False(m.TryNext(out _));
		Assert.Equal("env.ui.need.search.offline", m.ProblemKey);
		m.Options.OfflineMode = false;
		Assert.True(m.TryNext(out _));
		Assert.Equal("", m.ProblemKey);
	}

	[Fact]
	public void TheAnchorOfTheDocumentIsTheDefaultPlace()
	{
		EnvDialogModel m = Model(o => o.PlaceMode = EnvPlaceMode.Auto, s => { s.AnchorSet = true; s.AnchorLatitude = -1.29; s.AnchorLongitude = 36.82; });
		Assert.True(m.TryNext(out _));
		string live = m.LiveSummary(false, Fx.Now);
		Assert.Contains("1.2900° S", live);
		Assert.Contains("Africa/Nairobi", live);
		Assert.Contains("the Earth anchor point of the Rhino file", live);
	}

	[Fact]
	public void WithNoPlaceTheLiveLineIsTheMessage()
	{
		EnvDialogModel m = Model(o => o.PlaceMode = EnvPlaceMode.Auto);
		Assert.Contains("E1053", m.LiveSummary(false, Fx.Now));
		Assert.Contains("AVERTISSEMENT".Length > 0 ? "BLOCAGE" : "", m.LiveSummary(true, Fx.Now));
	}

	[Fact]
	public void ANameThatNeedsASearchIsSaidToBeLookedUpLater()
	{
		EnvDialogModel m = Model(o => { o.PlaceMode = EnvPlaceMode.ByName; o.PlaceName = "Zzyzxville Nowhere Qq"; });
		Assert.Contains("will be looked up", m.LiveSummary(false, Fx.Now));
		Assert.Contains("sera recherché", m.LiveSummary(true, Fx.Now));
	}

	[Fact]
	public void TheTopicsFollowTheSettings()
	{
		Assert.Equal(new[] { EnvTopic.Elevation, EnvTopic.Weather, EnvTopic.Climate, EnvTopic.Soil, EnvTopic.Hazards }, Model().Topics());
		Assert.Equal(new[] { EnvTopic.Place, EnvTopic.Elevation }, Model(o => { o.PlaceMode = EnvPlaceMode.ByName; o.IncludeWeather = o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = false; }).Topics());
		Assert.Equal(new[] { EnvTopic.Weather }, Model(o => { o.IncludeElevation = false; o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = false; }).Topics());
		Assert.Equal(new[] { EnvTopic.Weather }, Model(o => { o.ElevationMode = EnvElevationMode.Manual; o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = false; }).Topics());
		Assert.Empty(Model(o => { o.IncludeElevation = o.IncludeWeather = o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = false; }).Topics());
	}

	[Theory]
	[InlineData(false, false, "env.ui.plan.noconsent")]
	[InlineData(true, false, "env.ui.plan.online")]
	[InlineData(false, true, "env.ui.plan.offline")]
	[InlineData(true, true, "env.ui.plan.offline")]
	public void ThePlanLineSaysWhatWillHappen(bool consent, bool offline, string key)
	{
		EnvDialogModel m = Model(o => { o.OnlineConsent = consent; o.OfflineMode = offline; });
		foreach (bool fr in new[] { false, true })
		{
			string line = m.PlanLine(fr);
			if (key == "env.ui.plan.online")
			{
				Assert.Contains("api.open-meteo.com", line);
				Assert.Contains("rest.isric.org", line);
				Assert.DoesNotContain("{0}", line);
			}
			else
			{
				Assert.Equal(Localization.Table(fr ? "fr" : "en")[key], line);
			}
		}
	}

	[Fact]
	public void WithNothingToAskThePlanSaysSoWhateverTheConsent()
	{
		EnvDialogModel m = Model(o => { o.OnlineConsent = true; o.IncludeElevation = o.IncludeWeather = o.IncludeClimate = o.IncludeSoil = o.IncludeHazards = false; });
		Assert.Equal(Localization.Table("en")["env.ui.plan.local"], m.PlanLine(false));
	}

	[Fact]
	public void TheConsentTextOfTheWindowIsTheGeneratedStatement()
	{
		EnvDialogModel m = Model(o => o.PrivacyDecimals = 1);
		EnvPlan plan = m.Plan(false);
		Assert.Equal(EnvAccess.NoConsent, plan.Access);
		Assert.Equal(EnvNetworkStatement.Build(m.Topics(), 1, "", false), plan.Statement);
		Assert.Equal(5, plan.Providers.Count);
		foreach (EnvProvider p in plan.Providers)
		{
			Assert.Contains(p.Host, plan.Statement);
		}
		Assert.Contains("rounded to 1 decimal(s)", plan.Statement);
	}

	[Fact]
	public void ThePlaceFieldsFollowThePlaceMode()
	{
		Assert.Equal(new[] { "PlaceMode", "ElevationMode", "ElevationM", "TimeZone" }, EnvDialogModel.PlaceFields(EnvPlaceMode.Auto));
		Assert.Contains("Latitude", EnvDialogModel.PlaceFields(EnvPlaceMode.Manual));
		Assert.Contains("Longitude", EnvDialogModel.PlaceFields(EnvPlaceMode.Manual));
		Assert.Contains("PlaceName", EnvDialogModel.PlaceFields(EnvPlaceMode.ByName));
		Assert.DoesNotContain("Latitude", EnvDialogModel.PlaceFields(EnvPlaceMode.ByName));
		Assert.False(EnvDialogModel.ShowElevation(new EnvOptions()));
		Assert.True(EnvDialogModel.ShowElevation(new EnvOptions { ElevationMode = EnvElevationMode.Manual }));
	}

	[Fact]
	public void EveryOptionIsOnAPageOrInTheSearchableAdvancedPanel_NeverBoth_NeverNeither()
	{
		string[] all = typeof(EnvOptions).GetProperties().Select(p => p.Name).ToArray();
		string[] onPages = EnvDialogModel.PlaceFields(EnvPlaceMode.Auto).Concat(EnvDialogModel.PlaceFields(EnvPlaceMode.Manual)).Concat(EnvDialogModel.PlaceFields(EnvPlaceMode.ByName)).Concat(EnvDialogModel.DataFields).Concat(EnvDialogModel.ReportFields).Distinct().ToArray();
		IReadOnlyList<string> adv = EnvDialogModel.AdvancedPaths();
		Assert.All(onPages, n => Assert.Contains(n, all));
		foreach (string n in all)
		{
			Assert.True(onPages.Contains(n) ^ adv.Contains("Env." + n), n);
		}
		Assert.All(adv, a => Assert.NotNull(SettingsCatalog.Find(a)));
	}

	[Fact]
	public void TheZoneListStartsWithTheZoneOfThePlaceAndHasNoDuplicates()
	{
		IReadOnlyList<string> z = EnvDialogModel.ZoneChoices(-1.29, 36.82);
		Assert.Equal("Africa/Nairobi", z[0]);
		Assert.Equal(z.Count, z.Distinct().Count());
		Assert.InRange(z.Count, 5, 14);
		Assert.All(z, id => Assert.NotNull(Terra.Sun.TimeZoneDb.Find(id)));
	}

	[Fact]
	public void TheDefaultsOfTheWindowKeepTheNetworkClosed()
	{
		EnvDialogModel m = new EnvDialogModel(new EnvOptions());
		Assert.False(m.Options.OnlineConsent);
		Assert.Equal(EnvAction.Report, m.Action);
		Assert.Equal(EnvAccess.NoConsent, m.Plan(false).Access);
	}

	// ----------------------------------------------------------------- the summary kept in the Rhino file
	private static SiteData Data()
	{
		using (TempDir dir = new TempDir())
		{
			return EnvRunner.Run(Run.Request(Fx.Find("Valparaiso"), new FixtureTransport(), dir), CancellationToken.None).Data;
		}
	}

	[Fact]
	public void TheSummaryRoundTrips()
	{
		SiteData d = Data();
		EnvDocSummary s = EnvDocSummary.From(d);
		Assert.Equal("America/Santiago", s.TimeZone);
		Assert.Equal("Csb", s.Koppen);
		Assert.Equal(40.0, s.ElevationM);
		string json = s.ToJson();
		EnvDocSummary back = EnvDocSummary.FromJson(json);
		Assert.NotNull(back);
		Assert.Equal(s.Latitude, back.Latitude);
		Assert.Equal(s.Longitude, back.Longitude);
		Assert.Equal(s.TimeZone, back.TimeZone);
		Assert.Equal(s.Koppen, back.Koppen);
		Assert.Equal(s.HardinessZone, back.HardinessZone);
		Assert.Equal(s.SoilTexture, back.SoilTexture);
		Assert.Equal("2026-12-20T10:00:00Z", back.GeneratedUtc);
		Assert.Equal(json, back.ToJson());
	}

	[Fact]
	public void TheSummaryCarriesTheMonthlyNormalsThatTheTreesAndLawnsToolTakesAsMeasuredNormals()
	{
		SiteData d = Data();
		EnvDocSummary back = EnvDocSummary.FromJson(EnvDocSummary.From(d).ToJson());
		Assert.Equal(12, back.TminC.Length);
		Terra.Flora.MonthlyClimate c = back.ToMonthlyClimate();
		Assert.NotNull(c);
		Assert.Null(c.Validate());
		Assert.Equal(Math.Round(d.Climate.TmaxC[0], 2), c.TmaxC[0]);
		Assert.Equal(Math.Round(d.Climate.PrecipMm[6], 1), c.PrecipMm[6]);
		Assert.Equal(-33.04, c.Latitude);
		Assert.Equal("Csb", c.Zone);
		// the module that makes lawn plans accepts them and finds the same Koppen zone again
		Assert.Equal("Csb", Terra.Flora.Koppen.Classify(c.TmeanC, c.PrecipMm, c.Latitude));
	}

	[Fact]
	public void ASummaryWithoutAClimateOrWithAnIncompleteOneGivesNoMonthlyClimate()
	{
		Assert.Null(new EnvDocSummary { Latitude = 1, Longitude = 2 }.ToMonthlyClimate());
		string broken = "{\"format\":1,\"latitude\":1,\"longitude\":2,\"tminC\":[1,2,3],\"tmaxC\":[1,2,3],\"precipMm\":[1,2,3]}";
		Assert.Null(EnvDocSummary.FromJson(broken).ToMonthlyClimate());
		string inverted = "{\"format\":1,\"latitude\":1,\"longitude\":2,\"tminC\":[10,10,10,10,10,10,10,10,10,10,10,10],\"tmaxC\":[0,0,0,0,0,0,0,0,0,0,0,0],\"precipMm\":[1,1,1,1,1,1,1,1,1,1,1,1]}";
		Assert.Null(EnvDocSummary.FromJson(inverted).ToMonthlyClimate());
	}

	[Fact]
	public void TheSummaryOfASiteWithNoClimateHasNullsNotZeros()
	{
		using (TempDir dir = new TempDir())
		{
			SiteData d = EnvRunner.Run(Run.Request(Fx.Find("Cairo"), new ForbiddenTransport(), dir, o => o.OnlineConsent = false), CancellationToken.None).Data;
			string json = EnvDocSummary.From(d).ToJson();
			Assert.Contains("\"meanTempC\":null", json);
			Assert.Contains("\"elevationM\":null", json);
			EnvDocSummary back = EnvDocSummary.FromJson(json);
			Assert.True(double.IsNaN(back.MeanTempC));
			Assert.Equal("", back.Koppen);
		}
	}

	[Theory]
	[InlineData("")]
	[InlineData("not json")]
	[InlineData("[]")]
	[InlineData("{\"format\":2,\"latitude\":1,\"longitude\":1}")]
	[InlineData("{\"format\":1,\"latitude\":91,\"longitude\":1}")]
	[InlineData("{\"format\":1,\"longitude\":1}")]
	[InlineData("{\"latitude\":1,\"longitude\":1}")]
	public void ASummaryThisVersionDoesNotUnderstandIsIgnored(string json)
	{
		Assert.Null(EnvDocSummary.FromJson(json));
	}

	[Fact]
	public void TheKeysAreTheOnesOtherToolsRead()
	{
		Assert.Equal("Terra.Env.Summary", EnvDocSummary.Key);
		Assert.Equal("Terra.Site.TimeZone", EnvDocSummary.ZoneKey);
	}

	[Fact]
	public void TheNoteHasThePlaceTheZoneAndTheClimateInBothLanguages()
	{
		SiteData d = Data();
		string en = EnvDocSummary.NoteText(d, false);
		string fr = EnvDocSummary.NoteText(d, true);
		Assert.Contains("America/Santiago", en);
		Assert.Contains("Csb", en);
		Assert.Contains("Site data of 2026-12-20", en);
		Assert.Contains("Données du site du 2026-12-20", fr);
		Assert.Contains("Fuseau horaire", fr);
		Assert.Equal(en, EnvDocSummary.NoteText(d, false));
	}
}
