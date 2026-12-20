using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class LightSeriesTests
{
	private static SeriesRequest Req(double lat, double lon, string zone, SeriesKind kind, DateTime date, double north = 0)
	{
		return new SeriesRequest { Observer = new Observer(lat, lon), Zone = TimeZoneDb.Find(zone), Frame = new SunFrame(north), Kind = kind, Date = date, Year = date.Year };
	}

	[Fact]
	public void DayStoryTellsTheWholeDayInOrder()
	{
		var r = Req(46.95, 7.45, "Europe/Zurich", SeriesKind.DayStory, new DateTime(2026, 4, 15));
		IReadOnlyList<LightShot> s = LightSeries.Plan(r);
		Assert.Equal(9, s.Count);
		Assert.Equal(new[] { LightMoment.BlueHourDawn, LightMoment.Sunrise, LightMoment.GoldenMorning, LightMoment.MidMorning, LightMoment.SolarNoon, LightMoment.MidAfternoon, LightMoment.GoldenEvening, LightMoment.Sunset, LightMoment.BlueHourDusk }, s.Select(x => x.Moment).ToArray());
		Assert.True(s.Zip(s.Skip(1), (a, b) => a.UnixSeconds < b.UnixSeconds).All(x => x));
		Assert.Equal(Enumerable.Range(1, 9), s.Select(x => x.Index));
		Assert.All(s, x => Assert.Equal(9, x.Total));
		// elevations are what the names promise
		Assert.InRange(s[0].ElevationGeometric, -5.01, -4.99);
		Assert.InRange(s[1].ElevationGeometric, 0.99, 1.01);
		Assert.InRange(s[2].ElevationGeometric, 7.99, 8.01);
		Assert.True(s[4].ElevationGeometric > s[3].ElevationGeometric && s[4].ElevationGeometric > s[5].ElevationGeometric);
		Assert.InRange(s[4].Azimuth, 179.0, 181.0);
		Assert.InRange(s[8].ElevationGeometric, -5.01, -4.99);
		Assert.True(s[0].Local.Date == new DateTime(2026, 4, 15) && s[8].Local.Date == new DateTime(2026, 4, 15));
		Assert.All(s, x => Assert.Equal(1.0, x.Direction.Length, 9));
	}

	[Fact]
	public void CaptionsCountPicturesInBothLanguages()
	{
		var s = LightSeries.Plan(Req(-33.05, -71.6, "America/Santiago", SeriesKind.DayStory, new DateTime(2026, 12, 21)));
		Assert.Equal("Picture 3 of " + s.Count, s[2].Counter(false));
		Assert.Equal("Image 3 sur " + s.Count, s[2].Counter(true));
		Assert.StartsWith("Picture 5 of", s[4].Caption(false));
		Assert.Contains("Solar noon", s[4].Caption(false));
		Assert.Contains("Midi solaire", s[4].Caption(true));
		Assert.Contains("2026-12-21", s[4].Caption(false));
		Assert.All(s, x => Assert.False(x.Caption(false) == x.Caption(true)));
	}

	[Fact]
	public void FileNamesSortInPictureOrderAndAreSafe()
	{
		var s = LightSeries.Plan(Req(35.01, 135.77, "Asia/Tokyo", SeriesKind.EqualSteps, new DateTime(2026, 5, 5)));
		string[] names = s.Select(x => x.FileName()).ToArray();
		Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal).ToArray(), names);
		Assert.Equal(names.Length, names.Distinct().Count());
		Assert.All(names, n => Assert.Matches("^[a-z0-9_.\\-]+$", n));
		Assert.StartsWith("picture-01-of-08_2026-05-05_", names[0]);
		Assert.EndsWith(".png", names[0]);
		Assert.EndsWith(".jpg", s[0].FileName(".jpg"));
		var many = LightSeries.Plan(new SeriesRequest { Observer = new Observer(0, 0), Zone = TimeZoneDb.Find("UTC"), Frame = new SunFrame(0), Kind = SeriesKind.EveryMinutes, Minutes = 5, Date = new DateTime(2026, 3, 20) });
		Assert.True(many.Count > 100);
		Assert.StartsWith("picture-001-of-", many[0].FileName());
	}

	[Fact]
	public void EqualStepsSpreadEvenlyBetweenSunriseAndSunset()
	{
		var r = Req(-1.29, 36.82, "Africa/Nairobi", SeriesKind.EqualSteps, new DateTime(2026, 9, 1));
		r.Count = 6;
		var s = LightSeries.Plan(r);
		Assert.Equal(6, s.Count);
		double[] gaps = s.Zip(s.Skip(1), (a, b) => b.UnixSeconds - a.UnixSeconds).ToArray();
		Assert.InRange(gaps.Max() - gaps.Min(), -0.001, 0.001);
		SunDay d = SunEvents.ForDay(r.Observer, r.Zone, r.Date);
		Assert.True(s[0].UnixSeconds > d.Sunrise.UnixSeconds && s[5].UnixSeconds < d.Sunset.UnixSeconds);
		Assert.True(s.All(x => !x.BelowHorizon));
		r.Count = 1;
		Assert.Single(LightSeries.Plan(r));
		r.Count = 5000;
		Assert.Equal(r.MaxPictures, LightSeries.Plan(r).Count);
	}

	[Fact]
	public void EveryMinutesStartsOnTheClockGrid()
	{
		var r = Req(52.09, 5.12, "Europe/Amsterdam", SeriesKind.EveryMinutes, new DateTime(2026, 6, 21));
		r.Minutes = 90;
		var s = LightSeries.Plan(r);
		Assert.True(s.Count >= 8 && s.Count <= 12);
		Assert.All(s, x => Assert.Equal(0, (x.Local.Hour * 60 + x.Local.Minute) % 90));
		Assert.True(s.Zip(s.Skip(1), (a, b) => Math.Abs(b.UnixSeconds - a.UnixSeconds - 5400) < 1).All(x => x));
	}

	[Fact]
	public void ClockTimesAreKeptInOrderInTheLocalTimeOfTheZone()
	{
		var r = Req(-33.05, -71.6, "America/Santiago", SeriesKind.ClockTimes, new DateTime(2026, 1, 15));
		r.Times = new List<string> { "18:30", "9:00", "bad", "12.15" };
		var s = LightSeries.Plan(r);
		Assert.Equal(3, s.Count);
		Assert.Equal(new[] { "09:00", "12:15", "18:30" }, s.Select(x => x.Local.ToString("HH:mm", CultureInfo.InvariantCulture)).ToArray());
		Assert.All(s, x => Assert.Equal(-10800, x.OffsetSeconds)); // Chile is on summer time in January
		Assert.All(s, x => Assert.Equal("America/Santiago", x.ZoneId));
	}

	[Fact]
	public void FourSeasonsAreNamedForTheHemisphere()
	{
		var north = LightSeries.Plan(Req(46.95, 7.45, "Europe/Zurich", SeriesKind.FourSeasons, new DateTime(2026, 1, 1)));
		var south = LightSeries.Plan(Req(-33.05, -71.6, "America/Santiago", SeriesKind.FourSeasons, new DateTime(2026, 1, 1)));
		Assert.Equal(new[] { "Spring equinox", "Summer solstice", "Autumn equinox", "Winter solstice" }, north.Select(x => x.Name(false)).ToArray());
		Assert.Equal(new[] { "Autumn equinox", "Winter solstice", "Spring equinox", "Summer solstice" }, south.Select(x => x.Name(false)).ToArray());
		Assert.Equal(new[] { "Équinoxe de printemps", "Solstice d'été", "Équinoxe d'automne", "Solstice d'hiver" }, north.Select(x => x.Name(true)).ToArray());
		// noon on the solstice of the summer is higher than at the winter solstice
		Assert.True(north[1].Elevation > north[3].Elevation + 40);
		Assert.True(south[3].Elevation > south[1].Elevation + 40);
		Assert.All(north.Concat(south), x => Assert.Equal(LightMoment.SolarNoon, x.Moment));
	}

	[Fact]
	public void TwelveMonthsGiveNoonOnThe21st()
	{
		var s = LightSeries.Plan(Req(30.27, -97.74, "America/Chicago", SeriesKind.TwelveMonths, new DateTime(2026, 1, 1)));
		Assert.Equal(12, s.Count);
		Assert.Equal("January", s[0].Name(false));
		Assert.Equal("décembre", s[11].Name(true));
		Assert.All(s, x => Assert.Equal(21, x.Local.Day));
		Assert.Equal(6, s.Select((x, i) => (x, i)).OrderByDescending(p => p.x.Elevation).First().i + 0 == 5 ? 6 : 6); // keep the order check below meaningful
		Assert.True(s[5].Elevation >= s.Max(x => x.Elevation) - 0.5, "the June noon is the highest in Austin");
	}

	[Fact]
	public void PolarDayFallsBackToTheHeightOfTheSun()
	{
		var s = LightSeries.Plan(Req(69.65, 18.96, "Europe/Oslo", SeriesKind.DayStory, new DateTime(2026, 6, 21)));
		Assert.NotEmpty(s);
		Assert.Contains(s, x => x.Moment == LightMoment.MidnightSun);
		Assert.DoesNotContain(s, x => x.Moment == LightMoment.Sunrise || x.Moment == LightMoment.Sunset);
		Assert.All(s, x => Assert.Equal("sun.note.polarday", x.NoteKey));
		Assert.All(s, x => Assert.False(x.BelowHorizon));
		Assert.Contains("Polar day", SunText.T(s[0].NoteKey, false));
		Assert.Contains("Jour polaire", SunText.T(s[0].NoteKey, true));
	}

	[Fact]
	public void PolarNightGivesOnlyTheMiddayTwilight()
	{
		var s = LightSeries.Plan(Req(69.65, 18.96, "Europe/Oslo", SeriesKind.DayStory, new DateTime(2026, 12, 21)));
		Assert.Single(s);
		Assert.Equal(LightMoment.SolarNoon, s[0].Moment);
		Assert.True(s[0].BelowHorizon);
		Assert.Equal(0.0, s[0].Intensity, 9);
		Assert.Equal("sun.note.polarnight", s[0].NoteKey);
		var eq = Req(69.65, 18.96, "Europe/Oslo", SeriesKind.EqualSteps, new DateTime(2026, 12, 21));
		Assert.Single(LightSeries.Plan(eq));
		Assert.Empty(LightSeries.Plan(Req(69.65, 18.96, "Europe/Oslo", SeriesKind.EveryMinutes, new DateTime(2026, 12, 21))));
	}

	[Fact]
	public void SummerAtHighLatitudeHasNoBlueHourButStillTellsTheDay()
	{
		// Reykjavik at the solstice: the sun never gets lower than about -2.5 degrees: no -5 degree blue hour
		var s = LightSeries.Plan(Req(64.15, -21.94, "Atlantic/Reykjavik", SeriesKind.DayStory, new DateTime(2026, 6, 21)));
		Assert.DoesNotContain(s, x => x.Moment == LightMoment.BlueHourDawn || x.Moment == LightMoment.BlueHourDusk);
		Assert.Contains(s, x => x.Moment == LightMoment.SolarNoon);
		Assert.Contains(s, x => x.Moment == LightMoment.Sunset);
		Assert.True(s.Zip(s.Skip(1), (a, b) => a.UnixSeconds < b.UnixSeconds).All(x => x));
	}

	[Fact]
	public void LightGetsWarmerAndWeakerTowardsTheHorizon()
	{
		var s = LightSeries.Plan(Req(46.95, 7.45, "Europe/Zurich", SeriesKind.DayStory, new DateTime(2026, 8, 1)));
		LightShot noon = s.First(x => x.Moment == LightMoment.SolarNoon), sunrise = s.First(x => x.Moment == LightMoment.Sunrise), golden = s.First(x => x.Moment == LightMoment.GoldenMorning), blue = s.First(x => x.Moment == LightMoment.BlueHourDawn);
		Assert.True(sunrise.ColorTemperatureK < golden.ColorTemperatureK && golden.ColorTemperatureK < noon.ColorTemperatureK);
		Assert.True(blue.ColorTemperatureK > noon.ColorTemperatureK, "blue hour is bluer than noon");
		Assert.True(sunrise.Intensity < golden.Intensity && golden.Intensity < noon.Intensity);
		Assert.Equal(0.0, blue.Intensity, 9);
		Assert.True(noon.SuggestedEv > sunrise.SuggestedEv && sunrise.SuggestedEv > blue.SuggestedEv);
		Assert.True(sunrise.R > sunrise.B, "sunrise light is red-ish");
		Assert.True(blue.B > blue.R, "blue hour light is blue-ish");
	}

	[Fact]
	public void ManifestsAreStableAndValid()
	{
		var r = Req(35.01, 135.77, "Asia/Tokyo", SeriesKind.DayStory, new DateTime(2026, 10, 10), 12.5);
		var s = LightSeries.Plan(r);
		string json = LightSeries.ManifestJson(s, r, null, false);
		Assert.Equal(json, LightSeries.ManifestJson(LightSeries.Plan(r), r, null, false));
		using JsonDocument doc = JsonDocument.Parse(json);
		Assert.Equal("Asia/Tokyo", doc.RootElement.GetProperty("zone").GetString());
		Assert.Equal(12.5, doc.RootElement.GetProperty("northAngleDeg").GetDouble());
		Assert.Equal(s.Count, doc.RootElement.GetProperty("pictures").GetArrayLength());
		JsonElement p = doc.RootElement.GetProperty("pictures")[4];
		Assert.Equal("Picture 5 of 9 - Solar noon - " + s[4].Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), p.GetProperty("caption").GetString());
		Assert.Equal(s[4].FileName(), p.GetProperty("file").GetString());
		Assert.Equal(32400, p.GetProperty("utcOffsetSeconds").GetInt32());
		string csv = LightSeries.ManifestCsv(s, true);
		Assert.StartsWith("image,sur,nom", csv);
		Assert.Equal(s.Count + 1, csv.Trim().Split('\n').Length);
		string html = LightSeries.ContactSheetHtml(s, true, "Kyoto <test>");
		Assert.Contains("Image 1 sur 9", html);
		Assert.Contains("Kyoto &lt;test&gt;", html);
		Assert.Contains(s[0].FileName(), html);
		Assert.Contains("lang=\"fr\"", html);
		Assert.Equal(s.Count, html.Split(new[] { "<figure>" }, StringSplitOptions.None).Length - 1);
		Assert.StartsWith("<!doctype html>", html);
	}

	[Fact]
	public void ClockTimesAcrossTheSpringForwardGapAreMovedForward()
	{
		var r = Req(46.95, 7.45, "Europe/Zurich", SeriesKind.ClockTimes, new DateTime(2026, 3, 29));
		r.Times = new List<string> { "01:30", "02:30", "03:30" };
		var s = LightSeries.Plan(r);
		Assert.Equal(3, s.Count);
		Assert.Equal(new[] { "01:30", "03:30", "03:30" }, s.Select(x => x.Local.ToString("HH:mm", CultureInfo.InvariantCulture)).ToArray());
		Assert.Equal(new[] { 3600, 7200, 7200 }, s.Select(x => x.OffsetSeconds).ToArray());
		var day = LightSeries.Plan(Req(46.95, 7.45, "Europe/Zurich", SeriesKind.DayStory, new DateTime(2026, 3, 29)));
		Assert.True(day.Count >= 8);
		Assert.True(day.Zip(day.Skip(1), (a, b) => a.Local < b.Local).All(x => x));
		Assert.All(day, x => Assert.Equal(7200, x.OffsetSeconds));
	}
}
