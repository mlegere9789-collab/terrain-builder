using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvApisTests
{
	private static EnvPlace Pl(double lat, double lon, double? elev = null)
	{
		return new EnvPlace { Latitude = lat, Longitude = lon, ElevationM = elev };
	}

	// ----------------------------------------------------------------- addresses
	[Fact]
	public void TheForecastAddressHasTheCoordinatesTheUnitsAndTheTimeZoneSetting()
	{
		string u = EnvApis.ForecastUrl(Pl(52.09, 5.12), 7);
		Assert.StartsWith("https://api.open-meteo.com/v1/forecast?latitude=52.09&longitude=5.12&current=", u);
		Assert.Contains("&daily=", u);
		Assert.Contains("&timezone=auto", u);
		Assert.Contains("&wind_speed_unit=ms", u);
		Assert.Contains("&forecast_days=7", u);
		Assert.DoesNotContain("&elevation=", u);
		foreach (string v in new[] { "temperature_2m", "relative_humidity_2m", "wind_gusts_10m", "weather_code", "uv_index_max", "sunrise", "sunset" })
		{
			Assert.Contains(v, u);
		}
	}

	[Theory]
	[InlineData(0, 1)]
	[InlineData(1, 1)]
	[InlineData(16, 16)]
	[InlineData(40, 16)]
	[InlineData(-3, 1)]
	public void TheForecastDaysAreLimitedToWhatTheServiceAllows(int asked, int sent)
	{
		Assert.Contains("&forecast_days=" + sent, EnvApis.ForecastUrl(Pl(1, 2), asked));
	}

	[Fact]
	public void AGivenElevationIsPassedSoThatTheValuesFitThatHeight()
	{
		Assert.Contains("&elevation=541", EnvApis.ForecastUrl(Pl(46.95, 7.45, 540.6), 7));
		Assert.Contains("&elevation=-4", EnvApis.ForecastUrl(Pl(52.0, 5.0, -4.2), 7));
		Assert.Contains("&elevation=541", EnvApis.ArchiveUrl(Pl(46.95, 7.45, 540.6), 10, Fx.Now, out _, out _));
	}

	[Theory]
	[InlineData(-33.0456, -71.6197, "latitude=-33.0456&longitude=-71.6197")]
	[InlineData(0.0, 0.0, "latitude=0&longitude=0")]
	[InlineData(-0.00001, 0.00001, "latitude=0&longitude=0")]
	[InlineData(35.5, 135.0, "latitude=35.5&longitude=135")]
	[InlineData(-17.7, -179.9, "latitude=-17.7&longitude=-179.9")]
	public void CoordinatesAreWrittenWithThePointAndNoNegativeZero(double lat, double lon, string expected)
	{
		Assert.Contains(expected, EnvApis.ForecastUrl(Pl(lat, lon), 3));
	}

	[Fact]
	public void TheAddressesDoNotDependOnTheCultureOfTheComputer()
	{
		CultureInfo before = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			string a = EnvApis.ForecastUrl(Pl(52.09, 5.12, 12.5), 7);
			Assert.Contains("latitude=52.09&", a);
			Assert.DoesNotContain("52,09", a);
			Assert.Contains("minmagnitude=4.5", EnvApis.QuakeUrl(Pl(1, 2), 100, 4.5, 30, Fx.Now));
			CultureInfo.CurrentCulture = new CultureInfo("en-US");
			Assert.Equal(a, EnvApis.ForecastUrl(Pl(52.09, 5.12, 12.5), 7));
		}
		finally
		{
			CultureInfo.CurrentCulture = before;
		}
	}

	[Theory]
	[InlineData(2026, 10, 2016, 2025)]
	[InlineData(2026, 30, 1996, 2025)]
	[InlineData(2026, 1, 2025, 2025)]
	[InlineData(2024, 3, 2021, 2023)]
	[InlineData(2026, 0, 2025, 2025)]
	public void TheHistoryIsWholeYearsEndingWithTheLastCompleteOne(int thisYear, int years, int first, int last)
	{
		string u = EnvApis.ArchiveUrl(Pl(1, 2), years, new DateTime(thisYear, 6, 1), out int f, out int l);
		Assert.Equal(first, f);
		Assert.Equal(last, l);
		Assert.Contains("&start_date=" + first + "-01-01&end_date=" + last + "-12-31", u);
	}

	[Fact]
	public void TheHistoryAddressIsTheSameAllYearSoOneSavedCopyServesAllYear()
	{
		string a = EnvApis.ArchiveUrl(Pl(1, 2), 10, new DateTime(2026, 1, 1), out _, out _);
		string b = EnvApis.ArchiveUrl(Pl(1, 2), 10, new DateTime(2026, 12, 31), out _, out _);
		Assert.Equal(a, b);
		Assert.NotEqual(a, EnvApis.ArchiveUrl(Pl(1, 2), 10, new DateTime(2027, 1, 1), out _, out _));
	}

	[Fact]
	public void TheHistoryAsksForTheSevenSeriesTheAnalysisNeeds()
	{
		string u = EnvApis.ArchiveUrl(Pl(1, 2), 10, Fx.Now, out _, out _);
		foreach (string v in new[] { "temperature_2m_max", "temperature_2m_min", "precipitation_sum", "wind_speed_10m_max", "wind_gusts_10m_max", "wind_direction_10m_dominant", "shortwave_radiation_sum" })
		{
			Assert.Contains(v, u);
		}
		Assert.Contains("timezone=auto", u);
	}

	[Fact]
	public void TheElevationAddressIsShort()
	{
		Assert.Equal("https://api.open-meteo.com/v1/elevation?latitude=47.37&longitude=8.54", EnvApis.ElevationUrl(Pl(47.37, 8.54)));
	}

	[Fact]
	public void TheSoilAddressAsksForTheEightPropertiesAndThreeDepthsAsTheMean()
	{
		string u = EnvApis.SoilUrl(Pl(5.5, -75.25));
		Assert.StartsWith("https://rest.isric.org/soilgrids/v2.0/properties/query?lon=-75.25&lat=5.5", u);
		Assert.Equal(8, u.Split('&').Count(x => x.StartsWith("property=", StringComparison.Ordinal)));
		Assert.Equal(3, u.Split('&').Count(x => x.StartsWith("depth=", StringComparison.Ordinal)));
		Assert.EndsWith("&value=mean", u);
	}

	[Theory]
	[InlineData(100, 4.5, 30, 2026, "maxradiuskm=100&minmagnitude=4.5&starttime=1996-01-01")]
	[InlineData(5, 4.5, 30, 2026, "maxradiuskm=5&minmagnitude=4.5")]
	[InlineData(1000, 2.5, 100, 2026, "maxradiuskm=500&minmagnitude=2.5&starttime=1926-01-01")]
	[InlineData(0, 6, 1, 2026, "maxradiuskm=1&minmagnitude=6.0&starttime=2025-01-01")]
	[InlineData(100, 4.55, 200, 2026, "starttime=1900-01-01")]
	public void TheEarthquakeAddressLimitsTheRadiusAndHasNoEndDate(double radius, double mag, int years, int thisYear, string expected)
	{
		string u = EnvApis.QuakeUrl(Pl(35, 135), radius, mag, years, new DateTime(thisYear, 3, 3));
		Assert.Contains(expected, u);
		Assert.DoesNotContain("endtime", u);
		Assert.Contains("format=geojson", u);
		Assert.EndsWith("&orderby=magnitude&limit=20000", u);
	}

	[Fact]
	public void EveryAddressBelongsToAProviderOfTheRegistry()
	{
		EnvPlace p = Pl(35, 135);
		string[] urls =
		{
			EnvApis.ForecastUrl(p, 7), EnvApis.ArchiveUrl(p, 10, Fx.Now, out _, out _), EnvApis.ElevationUrl(p), EnvApis.SoilUrl(p), EnvApis.QuakeUrl(p, 100, 4.5, 30, Fx.Now)
		};
		string[] ids = { "open-meteo-forecast", "open-meteo-archive", "open-meteo-elevation", "isric-soilgrids", "usgs-earthquakes" };
		for (int i = 0; i < urls.Length; i++)
		{
			Assert.Equal(ids[i], EnvProviderRegistry.Owner(new Uri(urls[i])).Id);
		}
	}

	// ----------------------------------------------------------------- readers
	[Fact]
	public void TheForecastIsRead()
	{
		FixturePlace p = Fx.Find("Kyoto");
		WeatherSnapshot w = EnvApis.ParseForecast(Fx.ForecastJson(p));
		Assert.Equal(p.Lat, w.Latitude, 6);
		Assert.Equal("Asia/Tokyo", w.Timezone);
		Assert.Equal(3600, w.UtcOffsetSeconds);
		Assert.Equal(p.ElevationM, w.ElevationM);
		Assert.Equal("2026-12-20T11:00", w.Current.Time);
		Assert.Equal(71.0, w.Current.HumidityPct);
		Assert.Equal(250.0, w.Current.WindDirDeg);
		Assert.Equal(9.1, w.Current.GustMs);
		Assert.Equal(1011.4, w.Current.PressureHpa);
		Assert.Equal(3, w.Current.WeatherCode);
		Assert.Equal(7, w.Days.Count);
		Assert.Equal("2026-12-20", w.Days[0].Date);
		Assert.Equal(61, w.Days[0].WeatherCode);
		Assert.Equal(3, w.Days[1].WeatherCode);
		Assert.Equal(20.0, w.Days[2].PrecipProbPct);
		Assert.Equal("2026-12-22T07:50", w.Days[2].Sunrise);
	}

	[Fact]
	public void AMissingValueOfTheForecastIsNaN_NotZero()
	{
		string json = "{\"latitude\":1,\"longitude\":2,\"elevation\":3,\"timezone\":\"UTC\",\"current\":{\"time\":\"2026-01-01T00:00\",\"temperature_2m\":null},\"daily\":{\"time\":[\"2026-01-01\",\"2026-01-02\"],\"temperature_2m_max\":[5.5,null]}}";
		WeatherSnapshot w = EnvApis.ParseForecast(json);
		Assert.True(double.IsNaN(w.Current.TemperatureC));
		Assert.True(double.IsNaN(w.Current.WindMs));
		Assert.Equal(-1, w.Current.WeatherCode);
		Assert.Equal(5.5, w.Days[0].TmaxC);
		Assert.True(double.IsNaN(w.Days[1].TmaxC));
		Assert.True(double.IsNaN(w.Days[0].TminC));
	}

	[Theory]
	[InlineData("")]
	[InlineData("not json")]
	[InlineData("[]")]
	[InlineData("{}")]
	[InlineData("{\"latitude\":1,\"longitude\":2}")]
	[InlineData("{\"error\":true,\"reason\":\"Latitude must be in range of -90 to 90\"}")]
	public void ABadForecastIsE1052(string json)
	{
		TerraException e = Assert.Throws<TerraException>(() => EnvApis.ParseForecast(json));
		Assert.Equal("E1052", e.Msg.Code);
		Assert.Contains("Open-Meteo forecast", e.Msg.Text);
	}

	[Fact]
	public void TheReasonOfAServiceErrorIsInTheMessage()
	{
		TerraException e = Assert.Throws<TerraException>(() => EnvApis.ParseForecast("{\"error\":true,\"reason\":\"Latitude must be in range of -90 to 90\"}"));
		Assert.Contains("Latitude must be in range", e.Msg.Text);
	}

	[Fact]
	public void TheArchiveIsReadWithEverySeries()
	{
		FixturePlace p = Fx.Find("Nairobi");
		ClimateDaily c = EnvApis.ParseArchive(Fx.ArchiveJson(p, 2020, 2022));
		Assert.Equal(365 * 3 + 1, c.Count);
		Assert.Equal(new DateTime(2020, 1, 1), c.Dates[0]);
		Assert.Equal(new DateTime(2022, 12, 31), c.Dates[c.Count - 1]);
		Assert.Equal("Africa/Nairobi", c.Timezone);
		for (int i = 0; i < c.Count; i += 97)
		{
			Assert.Equal(Math.Round(p.Tmean(c.Dates[i]) + p.Diurnal / 2, 2), c.TmaxC[i], 6);
			Assert.Equal(Math.Round(p.Rain(c.Dates[i]), 2), c.PrecipMm[i], 6);
			Assert.Equal(Math.Round(p.Dir(c.Dates[i]), 2), c.WindDirDeg[i], 6);
		}
	}

	[Fact]
	public void NullsInTheArchiveBecomeNaN()
	{
		FixturePlace p = Fx.Find("Bern");
		ClimateDaily c = EnvApis.ParseArchive(Fx.ArchiveJson(p, 2020, 2021, (d, salt) => salt == 3 && d.Month == 7));
		Assert.True(double.IsNaN(c.PrecipMm[Array.FindIndex(c.Dates.ToArray(), d => d.Month == 7 && d.Day == 4)]));
		Assert.False(double.IsNaN(c.TmaxC[Array.FindIndex(c.Dates.ToArray(), d => d.Month == 7 && d.Day == 4)]));
	}

	[Fact]
	public void AnArchiveTooShortForAClimateIsRefused()
	{
		TerraException e = Assert.Throws<TerraException>(() => EnvApis.ParseArchive("{\"daily\":{\"time\":[\"2020-01-01\",\"2020-01-02\"],\"temperature_2m_max\":[1,2]}}"));
		Assert.Contains("365", e.Msg.Text);
	}

	[Theory]
	[InlineData("{\"daily\":{\"time\":[\"2020-13-01\"]}}")]
	[InlineData("{\"daily\":{\"time\":[\"2020-01-02\",\"2020-01-01\"]}}")]
	[InlineData("{\"daily\":{}}")]
	[InlineData("{\"nothing\":1}")]
	[InlineData("garbage")]
	public void ABadArchiveIsE1052(string json)
	{
		Assert.Equal("E1052", Assert.Throws<TerraException>(() => EnvApis.ParseArchive(json)).Msg.Code);
	}

	[Theory]
	[InlineData("{\"elevation\":[432.0]}", 432.0)]
	[InlineData("{\"elevation\":[-4.5]}", -4.5)]
	[InlineData("{\"elevation\":3.0}", 3.0)]
	[InlineData("{\"elevation\":[3500.25,1]}", 3500.25)]
	public void TheElevationIsRead(string json, double v)
	{
		Assert.Equal(v, EnvApis.ParseElevation(json));
	}

	[Theory]
	[InlineData("{\"elevation\":[]}")]
	[InlineData("{\"elevation\":[null]}")]
	[InlineData("{\"elevation\":[\"high\"]}")]
	[InlineData("{\"elevation\":[12000]}")]
	[InlineData("{\"elevation\":[-2000]}")]
	[InlineData("{}")]
	public void ABadElevationIsE1052(string json)
	{
		Assert.Equal("E1052", Assert.Throws<TerraException>(() => EnvApis.ParseElevation(json)).Msg.Code);
	}

	[Fact]
	public void TheSoilIsReadAndTheServiceScalingFactorIsApplied()
	{
		FixturePlace p = Fx.Find("Valparaiso");
		SoilProfile s = EnvApis.ParseSoil(Fx.SoilJson(p));
		Assert.Equal(8, s.Properties.Count);
		Assert.Equal(p.Lat, s.Latitude, 6);
		Assert.Equal(p.ClayPct, s.Find("clay").Mean(), 6);
		Assert.Equal(p.Ph, s.Find("phh2o").Mean(), 6);
		Assert.Equal("%", s.Find("clay").Unit);
		Assert.Equal("pH", s.Find("phh2o").Unit);
		Assert.Equal(3, s.Find("clay").Layers.Count);
		Assert.Equal(1.3, s.Find("bdod").Layers[0].Value, 6);
		Assert.False(s.Empty);
	}

	[Fact]
	public void TheSoilMeanIsWeightedByThicknessOfTheLayers()
	{
		SoilProperty pr = new SoilProperty { Name = "x" };
		pr.Layers.Add(new SoilLayer { TopCm = 0, BottomCm = 5, Value = 10 });
		pr.Layers.Add(new SoilLayer { TopCm = 5, BottomCm = 15, Value = 20 });
		pr.Layers.Add(new SoilLayer { TopCm = 15, BottomCm = 30, Value = 30 });
		Assert.Equal((5 * 10.0 + 10 * 20.0 + 15 * 30.0) / 30.0, pr.Mean(), 9);
		pr.Layers[2].Value = double.NaN;
		Assert.Equal((5 * 10.0 + 10 * 20.0) / 15.0, pr.Mean(), 9);
		pr.Layers[0].Value = double.NaN;
		pr.Layers[1].Value = double.NaN;
		Assert.True(double.IsNaN(pr.Mean()));
	}

	[Fact]
	public void ASoilMapWithNoValuesIsEmpty()
	{
		SoilProfile s = EnvApis.ParseSoil(Fx.SoilJson(Fx.Find("Bern"), true));
		Assert.True(s.Empty);
	}

	[Theory]
	[InlineData("{}")]
	[InlineData("{\"properties\":{}}")]
	[InlineData("{\"properties\":{\"layers\":[]}}")]
	[InlineData("{\"properties\":{\"layers\":\"x\"}}")]
	[InlineData("<html>")]
	public void ABadSoilAnswerIsE1052(string json)
	{
		Assert.Equal("E1052", Assert.Throws<TerraException>(() => EnvApis.ParseSoil(json)).Msg.Code);
	}

	[Fact]
	public void TheEarthquakesAreRead_AndNonEarthquakesLeftOut()
	{
		IReadOnlyList<QuakeEvent> q = EnvApis.ParseQuakes(Fx.QuakeJson(Fx.Find("Kyoto"), 5, 6.4, true));
		Assert.Equal(5, q.Count);
		Assert.Equal(6.4, q[0].Magnitude);
		Assert.Equal(new DateTime(2017, 7, 14, 2, 40, 0, DateTimeKind.Utc), q[0].TimeUtc);
		Assert.Equal(10.0, q[0].DepthKm);
		Assert.Contains("km N of fixture", q[0].Place);
	}

	[Fact]
	public void AnEmptyCatalogueIsNotAnError()
	{
		Assert.Empty(EnvApis.ParseQuakes("{\"type\":\"FeatureCollection\",\"features\":[]}"));
	}

	[Theory]
	[InlineData("{}")]
	[InlineData("{\"features\":\"x\"}")]
	[InlineData("nope")]
	public void ABadCatalogueIsE1052(string json)
	{
		Assert.Equal("E1052", Assert.Throws<TerraException>(() => EnvApis.ParseQuakes(json)).Msg.Code);
	}

	[Fact]
	public void EventsWithMissingFieldsAreSkipped()
	{
		string json = "{\"features\":[{\"properties\":{\"mag\":null,\"time\":1,\"type\":\"earthquake\"},\"geometry\":{\"coordinates\":[1,2,3]}},{\"properties\":{\"mag\":5,\"time\":1},\"geometry\":{\"coordinates\":[500,2,3]}},{\"properties\":{\"mag\":5,\"time\":1},\"geometry\":{\"coordinates\":[10,20,3]}},{\"nothing\":1}]}";
		IReadOnlyList<QuakeEvent> q = EnvApis.ParseQuakes(json);
		Assert.Single(q);
		Assert.Equal(20.0, q[0].Latitude);
		Assert.Equal(10.0, q[0].Longitude);
	}
}
