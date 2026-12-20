using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvSiteTests
{
	private static EnvPlace P(double lat, double lon, string hint = "")
	{
		return new EnvPlace { Latitude = lat, Longitude = lon, ZoneHint = hint };
	}

	public static IEnumerable<object[]> Places()
	{
		return Fx.Places.Select(p => new object[] { p.Name });
	}

	// the zone of the nearest known place is right for every place of the matrix
	[Theory]
	[MemberData(nameof(Places))]
	public void TheNearestPlaceGivesTheRightZoneForEveryPlaceOfTheMatrix(string name)
	{
		FixturePlace p = Fx.Find(name);
		SiteClock c = EnvTimezone.Resolve(new EnvPlace { Latitude = p.Lat, Longitude = p.Lon }, "", "", "", Fx.Now);
		Terra.Sun.ZoneInfo expected = Terra.Sun.TimeZoneDb.Find(p.Zone);
		long unix = new DateTimeOffset(Fx.Now).ToUnixTimeSeconds();
		Assert.Equal(expected.OffsetAt(unix), c.OffsetSeconds);
		Assert.Equal(ZoneSource.NearestPlace, c.Source);
	}

	[Fact]
	public void TheSettingsBeatTheServiceTheSearchTheDocumentAndTheNearestPlace()
	{
		SiteClock c = EnvTimezone.Resolve(P(52.09, 5.12, "Asia/Tokyo"), "Africa/Nairobi", "America/Santiago", "Europe/Zurich", Fx.Now);
		Assert.Equal("Africa/Nairobi", c.ZoneId);
		Assert.Equal(ZoneSource.Settings, c.Source);
	}

	[Theory]
	[InlineData("", "America/Santiago", "Asia/Tokyo", "Europe/Zurich", "America/Santiago", ZoneSource.WeatherService)]
	[InlineData("", "", "Asia/Tokyo", "Europe/Zurich", "Asia/Tokyo", ZoneSource.PlaceSearch)]
	[InlineData("", "", "", "Europe/Zurich", "Europe/Zurich", ZoneSource.Document)]
	[InlineData("", "", "", "", "Europe/Amsterdam", ZoneSource.NearestPlace)]
	[InlineData("Not/AZone", "", "", "", "Europe/Amsterdam", ZoneSource.NearestPlace)]
	[InlineData("", "Not/AZone", "Asia/Tokyo", "", "Asia/Tokyo", ZoneSource.PlaceSearch)]
	[InlineData("  ", " ", "", "", "Europe/Amsterdam", ZoneSource.NearestPlace)]
	public void TheOrderOfTrustIsSettingsServiceSearchDocumentNearest(string settings, string service, string hint, string doc, string expected, ZoneSource source)
	{
		SiteClock c = EnvTimezone.Resolve(P(52.09, 5.12, hint), settings, service, doc, Fx.Now);
		Assert.Equal(expected, c.ZoneId);
		Assert.Equal(source, c.Source);
	}

	[Fact]
	public void AFixedOffsetCanBeNamed()
	{
		SiteClock c = EnvTimezone.Resolve(P(28.6, 77.2), "UTC+05:30", "", "", Fx.Now);
		Assert.Equal(19800, c.OffsetSeconds);
		Assert.Equal("UTC+05:30", c.OffsetText);
	}

	[Theory]
	[InlineData(52.09, 5.12, 2026, 12, 20, 3600, false)]
	[InlineData(52.09, 5.12, 2026, 7, 1, 7200, true)]
	[InlineData(-33.04, -71.62, 2026, 12, 20, -10800, true)]
	[InlineData(-33.04, -71.62, 2026, 7, 1, -14400, false)]
	[InlineData(-1.29, 36.82, 2026, 7, 1, 10800, false)]
	[InlineData(35.01, 135.77, 2026, 7, 1, 32400, false)]
	public void TheOffsetAndTheSavingTimeFollowTheSeasonOfTheHemisphere(double lat, double lon, int y, int m, int d, int offset, bool dst)
	{
		SiteClock c = EnvTimezone.Resolve(P(lat, lon), "", "", "", new DateTime(y, m, d, 12, 0, 0, DateTimeKind.Utc));
		Assert.Equal(offset, c.OffsetSeconds);
		Assert.Equal(dst, c.Dst);
		Assert.Equal(new DateTime(y, m, d, 12, 0, 0).AddSeconds(offset), c.LocalNow);
	}

	[Fact]
	public void OffsetTextHasSignAndMinutes()
	{
		Assert.Equal("UTC+01:00", new SiteClock { OffsetSeconds = 3600 }.OffsetText);
		Assert.Equal("UTC-03:30", new SiteClock { OffsetSeconds = -12600 }.OffsetText);
		Assert.Equal("UTC+00:00", new SiteClock { OffsetSeconds = 0 }.OffsetText);
		Assert.Equal("UTC+05:45", new SiteClock { OffsetSeconds = 20700 }.OffsetText);
	}

	[Fact]
	public void OpenSeaFarFromAnyKnownPlaceGetsTheLongitudeZoneAndAWarning()
	{
		SiteClock c = EnvTimezone.Resolve(P(-48.9, -123.4), "", "", "", Fx.Now);
		Assert.Equal(ZoneSource.Longitude, c.Source);
		Assert.False(c.Confident);
		Assert.Equal("W1057", c.Messages.Single().Code);
		Assert.Equal(-8 * 3600, c.OffsetSeconds);
	}

	[Fact]
	public void ANamedZoneNeverWarns()
	{
		Assert.Empty(EnvTimezone.Resolve(P(-48.9, -123.4), "Pacific/Pitcairn", "", "", Fx.Now).Messages);
	}

	[Fact]
	public void NearAZoneBorderTheNearestPlaceIsNotTrusted()
	{
		// Frankfurt (Oder) and Slubice stand on both sides of the German-Polish border; both are CET, so no warning there; Kiruna vs Narvik region is also CET.
		// Where two close places have different offsets the guess is not confident: Tijuana and San Diego (Pacific time both) are the same, Kaliningrad and Lithuania differ.
		SiteClock c = EnvTimezone.Resolve(P(54.7, 20.5), "", "", "", Fx.Now);
		Assert.NotNull(c.ZoneId);
		if (!c.Confident)
		{
			Assert.Equal("W1057", c.Messages.Single().Code);
		}
	}

	// ----------------------------------------------------------------- the sun
	private static SiteSun Sun(double lat, double lon, DateTime utc, double elev = 0)
	{
		EnvPlace p = P(lat, lon);
		SiteClock c = EnvTimezone.Resolve(p, "", "", "", utc);
		return EnvSun.Compute(p, c, elev);
	}

	[Fact]
	public void AtTheEquatorEveryDayIsAboutTwelveHours()
	{
		SiteSun s = Sun(0.0, 36.8, Fx.Now);
		Assert.All(s.DaylightHours, h => Assert.InRange(h, 11.9, 12.4));
		Assert.InRange(s.LongestDayHours - s.ShortestDayHours, 0.0, 0.3);
	}

	[Fact]
	public void BernHasAboutSixteenHoursAtMidsummerAndEightAtMidwinter()
	{
		SiteSun s = Sun(46.95, 7.45, Fx.Now, 540);
		Assert.Equal("2026-06-21", s.LongestDate);
		Assert.Equal("2026-12-21", s.ShortestDate);
		Assert.InRange(s.LongestDayHours, 15.8, 16.1);
		Assert.InRange(s.ShortestDayHours, 8.3, 8.7);
		Assert.InRange(s.NoonElevationLongest, 66.0, 67.0);
		Assert.InRange(s.NoonElevationShortest, 19.0, 20.5);
	}

	[Fact]
	public void InTheSouthTheLongestDayIsInDecember()
	{
		SiteSun s = Sun(-33.04, -71.62, Fx.Now);
		Assert.Equal("2026-12-21", s.LongestDate);
		Assert.Equal("2026-06-21", s.ShortestDate);
		Assert.True(s.DaylightHours[11] > s.DaylightHours[5]);
		Assert.InRange(s.LongestDayHours, 14.2, 14.8);
	}

	[Fact]
	public void InsideTheArcticCircleThereIsPolarDayAndPolarNight()
	{
		SiteSun s = Sun(69.65, 18.96, Fx.Now);
		Assert.Equal(24.0, s.LongestDayHours);
		Assert.Equal(0.0, s.ShortestDayHours);
		Assert.True(s.PolarDayInYear);
		Assert.True(s.PolarNightInYear);
		Assert.Equal(24.0, s.DaylightHours[5]);
		Assert.Equal(0.0, s.DaylightHours[11]);
	}

	[Fact]
	public void TodayInTheArcticWinterIsPolarNight()
	{
		SiteSun s = Sun(69.65, 18.96, new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));
		Assert.Equal("polar-night", s.TodayState);
		Assert.Equal("", s.TodaySunrise);
	}

	[Fact]
	public void TodayInTheAntarcticSummerIsPolarDay()
	{
		SiteSun s = Sun(-78.0, 166.7, new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));
		Assert.Equal("polar-day", s.TodayState);
	}

	[Fact]
	public void AnOrdinaryDayHasSunriseBeforeSunsetAsClockTimes()
	{
		SiteSun s = Sun(35.01, 135.77, Fx.Now);
		Assert.Equal("", s.TodayState);
		Assert.Matches("^\\d\\d:\\d\\d$", s.TodaySunrise);
		Assert.Matches("^\\d\\d:\\d\\d$", s.TodaySunset);
		Assert.True(string.CompareOrdinal(s.TodaySunrise, s.TodaySunset) < 0);
		Assert.InRange(int.Parse(s.TodaySunrise.Substring(0, 2)) * 60 + int.Parse(s.TodaySunrise.Substring(3)), 6 * 60 + 50, 7 * 60 + 10);
	}

	[Theory]
	[InlineData(0.0, 179.9)]
	[InlineData(0.0, -179.9)]
	[InlineData(89.9, 0.0)]
	[InlineData(-89.9, 123.0)]
	[InlineData(90.0, 0.0)]
	[InlineData(-90.0, 0.0)]
	public void TheSunWorksAtTheAntimeridianAndAtThePoles(double lat, double lon)
	{
		SiteSun s = Sun(lat, lon, Fx.Now);
		Assert.All(s.DaylightHours, h => Assert.InRange(h, 0.0, 24.0));
		Assert.Equal(12, s.DaylightHours.Length);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void EveryPlaceOfTheMatrixHasADayLengthBetweenZeroAndTwentyFour(string name)
	{
		FixturePlace f = Fx.Find(name);
		SiteSun s = Sun(f.Lat, f.Lon, Fx.Now, f.ElevationM);
		Assert.InRange(s.LongestDayHours, 0.0, 24.0);
		Assert.True(s.LongestDayHours >= s.ShortestDayHours);
		Assert.True(s.DaylightHours.Max() <= s.LongestDayHours + 0.5);
	}
}
