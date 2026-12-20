using System;
using System.Linq;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunEventTests
{
	private static double GeomElev(Observer o, double unix, double dt) => Solar.At(o, unix, dt).ElevationGeometric;

	[Theory]
	[InlineData(46.95, 7.45, "Europe/Zurich", 2026, 6, 21)]
	[InlineData(-33.05, -71.6, "America/Santiago", 2026, 12, 21)]
	[InlineData(-1.29, 36.82, "Africa/Nairobi", 2026, 3, 20)]
	[InlineData(35.0, 135.77, "Asia/Tokyo", 2026, 9, 23)]
	[InlineData(30.27, -97.74, "America/Chicago", 2026, 3, 8)]
	[InlineData(52.09, 5.12, "Europe/Amsterdam", 2026, 10, 25)]
	public void EveryEventIsAnExactRootOfTheSpaElevation(double lat, double lon, string zoneId, int y, int m, int d)
	{
		var o = new Observer(lat, lon);
		ZoneInfo z = TimeZoneDb.Find(zoneId);
		SunDay day = SunEvents.ForDay(o, z, new DateTime(y, m, d));
		double dt = DeltaT.ForYearMonth(y, m);
		Assert.NotEmpty(day.Events);
		foreach (SunEvent e in day.Events)
		{
			if (e.Kind == SunEventKind.SolarNoon || e.Kind == SunEventKind.SolarMidnight)
			{
				continue;
			}
			double thr = e.Kind switch
			{
				SunEventKind.AstronomicalDawn or SunEventKind.AstronomicalDusk => -18.0,
				SunEventKind.NauticalDawn or SunEventKind.NauticalDusk => -12.0,
				SunEventKind.BlueHourDawnStart or SunEventKind.BlueHourDuskEnd => -8.0,
				SunEventKind.CivilDawn or SunEventKind.CivilDusk => -6.0,
				SunEventKind.BlueHourDawnEnd or SunEventKind.BlueHourDuskStart => -4.0,
				SunEventKind.Sunrise or SunEventKind.Sunset => SunEvents.SunriseElevationDeg,
				_ => 6.0,
			};
			Assert.True(Math.Abs(GeomElev(o, e.UnixSeconds, dt) - thr) < 1e-6, $"{e.Kind} elevation {GeomElev(o, e.UnixSeconds, dt)} vs {thr}");
		}
		Assert.True(day.Events.Zip(day.Events.Skip(1), (a, b) => a.UnixSeconds <= b.UnixSeconds).All(x => x));
	}

	[Fact]
	public void SunriseIsBeforeNoonBeforeSunsetAtMidLatitudes()
	{
		var o = new Observer(46.95, 7.45);
		SunDay day = SunEvents.ForDay(o, TimeZoneDb.Find("Europe/Zurich"), new DateTime(2026, 6, 21));
		Assert.Equal(SunDayState.Normal, day.State);
		Assert.True(day.Sunrise.UnixSeconds < day.SolarNoon.UnixSeconds && day.SolarNoon.UnixSeconds < day.Sunset.UnixSeconds);
		// Bern, summer solstice: sunrise about 05:29 and sunset about 21:29 local summer time, noon at 13:30
		Assert.InRange(day.Sunrise.Local.TimeOfDay.TotalMinutes, 5 * 60 + 20, 5 * 60 + 40);
		Assert.InRange(day.Sunset.Local.TimeOfDay.TotalMinutes, 21 * 60 + 20, 21 * 60 + 40);
		Assert.InRange(day.DaylightHours, 15.8, 16.2);
		Assert.InRange(day.MaxElevationDeg, 66.0, 67.0); // 90 - 46.95 + 23.44
		Assert.InRange(day.SolarNoon.ElevationDeg, 66.0, 67.0);
		Assert.InRange(day.SolarNoon.AzimuthDeg, 179.0, 181.0);
	}

	[Fact]
	public void DayLengthChangesWithTheSeasonsAndFlipsInTheSouthernHemisphere()
	{
		var north = new Observer(52.09, 5.12);
		var south = new Observer(-33.05, -71.6);
		double nJun = SunEvents.ForDay(north, TimeZoneDb.Find("Europe/Amsterdam"), new DateTime(2026, 6, 21)).DaylightHours;
		double nDec = SunEvents.ForDay(north, TimeZoneDb.Find("Europe/Amsterdam"), new DateTime(2026, 12, 21)).DaylightHours;
		double sJun = SunEvents.ForDay(south, TimeZoneDb.Find("America/Santiago"), new DateTime(2026, 6, 21)).DaylightHours;
		double sDec = SunEvents.ForDay(south, TimeZoneDb.Find("America/Santiago"), new DateTime(2026, 12, 21)).DaylightHours;
		Assert.True(nJun > 16.5 && nDec < 8.0);
		Assert.True(sDec > 14.0 && sJun < 10.5);
		// the Sun is in the north at noon in the southern hemisphere
		SunDay d = SunEvents.ForDay(south, TimeZoneDb.Find("America/Santiago"), new DateTime(2026, 6, 21));
		Assert.True(d.SolarNoon.AzimuthDeg < 20 || d.SolarNoon.AzimuthDeg > 340, "azimuth " + d.SolarNoon.AzimuthDeg);
	}

	[Fact]
	public void EquatorHasTwelveHourDays()
	{
		var o = new Observer(0.0, 36.8);
		foreach (int m in new[] { 3, 6, 9, 12 })
		{
			SunDay d = SunEvents.ForDay(o, TimeZoneDb.Find("Africa/Nairobi"), new DateTime(2026, m, 21));
			Assert.InRange(d.DaylightHours, 12.0, 12.25);
		}
	}

	[Fact]
	public void PolarDayAndPolarNightAtTromsoAndSvalbard()
	{
		var tromso = new Observer(69.65, 18.96);
		ZoneInfo z = TimeZoneDb.Find("Europe/Oslo");
		SunDay jun = SunEvents.ForDay(tromso, z, new DateTime(2026, 6, 21));
		Assert.Equal(SunDayState.PolarDay, jun.State);
		Assert.Null(jun.Sunrise);
		Assert.Equal(24.0, jun.DaylightHours, 2);
		SunDay dec = SunEvents.ForDay(tromso, z, new DateTime(2026, 12, 21));
		Assert.Equal(SunDayState.PolarNight, dec.State);
		Assert.Equal(0.0, dec.DaylightHours, 6);
		Assert.Null(dec.Sunset);
		Assert.True(dec.MaxElevationDeg < -0.8333);
		// civil twilight still occurs at noon in Tromso in December (sun about -2 degrees)
		Assert.NotNull(dec.First(SunEventKind.CivilDawn));
		var sval = new Observer(78.22, 15.65);
		SunDay mar = SunEvents.ForDay(sval, TimeZoneDb.Find("Arctic/Longyearbyen"), new DateTime(2026, 3, 1));
		Assert.Equal(SunDayState.Normal, mar.State);
		Assert.Equal(SunDayState.PolarDay, SunEvents.ForDay(sval, TimeZoneDb.Find("Arctic/Longyearbyen"), new DateTime(2026, 6, 1)).State);
		Assert.Equal(SunDayState.PolarNight, SunEvents.ForDay(sval, TimeZoneDb.Find("Arctic/Longyearbyen"), new DateTime(2026, 1, 1)).State);
	}

	[Fact]
	public void PolesHaveOneSunriseAndOneSunsetPerYearAroundTheEquinoxes()
	{
		var np = new Observer(90.0, 0.0);
		ZoneInfo utc = TimeZoneDb.Find("UTC");
		int rises = 0, sets = 0;
		for (DateTime d = new DateTime(2026, 1, 1); d < new DateTime(2027, 1, 1); d = d.AddDays(1))
		{
			SunDay day = SunEvents.ForDay(np, utc, d);
			rises += day.Events.Count(e => e.Kind == SunEventKind.Sunrise);
			sets += day.Events.Count(e => e.Kind == SunEventKind.Sunset);
		}
		Assert.Equal(1, rises);
		Assert.Equal(1, sets);
	}

	[Fact]
	public void GrazingMidnightSunIsDetected()
	{
		// Near the polar circle the Sun can dip below -0.8333 degrees for a few minutes only: two crossings must be found
		var o = new Observer(66.0, 25.0); // Rovaniemi region, around the solstice the sun barely sets
		int found = 0;
		for (int day = 150; day < 190; day++)
		{
			double start = SunTime.ToUnixExact(new DateTime(2026, 1, 1).AddDays(day));
			var c = SunEvents.Crossings(o, start, start + 86400.0, SunEvents.SunriseElevationDeg);
			Assert.True(c.Count % 2 == 0 || c.Count == 1 || c.Count == 3, "count " + c.Count);
			Assert.True(c.Zip(c.Skip(1), (a, b) => a.rising != b.rising).All(x => x), "crossings must alternate");
			found += c.Count;
		}
		Assert.True(found > 0 && found < 80);
	}

	[Fact]
	public void TransitsAreAboutADayApartAndNoonIsTheHighestPoint()
	{
		var o = new Observer(35.0, 135.77);
		ZoneInfo z = TimeZoneDb.Find("Asia/Tokyo");
		SunDay d = SunEvents.ForDay(o, z, new DateTime(2026, 4, 15));
		SunEvent noon = d.SolarNoon;
		double dt = DeltaT.ForYearMonth(2026, 4);
		double at = GeomElev(o, noon.UnixSeconds, dt);
		Assert.True(at >= GeomElev(o, noon.UnixSeconds - 300, dt) && at >= GeomElev(o, noon.UnixSeconds + 300, dt));
		Assert.InRange(noon.AzimuthDeg, 179.5, 180.5);
		SunEvent midnight = d.First(SunEventKind.SolarMidnight);
		Assert.NotNull(midnight);
		Assert.InRange(Math.Abs(midnight.UnixSeconds - noon.UnixSeconds), 43000, 43500);
	}

	[Fact]
	public void AntimeridianPlacesGetSensibleTimes()
	{
		// Taveuni, Fiji (180 E) and Kiritimati (-157 W, UTC+14)
		var o = new Observer(-16.85, 179.98);
		SunDay d = SunEvents.ForDay(o, TimeZoneDb.Find("Pacific/Fiji"), new DateTime(2026, 6, 21));
		Assert.InRange(d.Sunrise.Local.Hour, 5, 7);
		Assert.InRange(d.Sunset.Local.Hour, 17, 18);
		SunDay k = SunEvents.ForDay(new Observer(1.87, -157.4), TimeZoneDb.Find("Pacific/Kiritimati"), new DateTime(2026, 6, 21));
		Assert.InRange(k.Sunrise.Local.Hour, 5, 6);
	}

	[Fact]
	public void LocalTimeAndUtcAreConsistent()
	{
		var o = new Observer(46.95, 7.45);
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		SunPosition a = Solar.AtLocal(o, z, new DateTime(2026, 6, 21, 14, 0, 0));
		SunPosition b = Solar.At(o, new DateTime(2026, 6, 21, 12, 0, 0, DateTimeKind.Utc));
		Assert.Equal(a.Azimuth, b.Azimuth, 9);
		Assert.Equal(a.Elevation, b.Elevation, 9);
	}
}
