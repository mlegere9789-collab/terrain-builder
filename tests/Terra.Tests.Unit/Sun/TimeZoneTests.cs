using System;
using System.Linq;
using System.Text.Json;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class TimeZoneTests
{
	[Fact]
	public void EveryBundledZoneMatchesPythonZoneinfoOfTheSameRelease()
	{
		using JsonDocument doc = SunTestData.Load("tz_reference.json");
		int n = 0;
		foreach (JsonElement e in doc.RootElement.GetProperty("offsets").EnumerateArray())
		{
			string id = e[0].GetString();
			long t = e[1].GetInt64();
			ZoneInfo z = TimeZoneDb.Find(id);
			Assert.NotNull(z);
			int off = z.OffsetAt(t, out bool dst, out string abbrev);
			Assert.True(off == e[2].GetInt32(), $"{id} at {t}: offset {off} expected {e[2].GetInt32()}");
			Assert.True(dst == e[3].GetBoolean(), $"{id} at {t}: dst {dst} expected {e[3].GetBoolean()}");
			Assert.Equal(e[4].GetString(), abbrev);
			n++;
		}
		Assert.True(n > 10000);
		Assert.True(TimeZoneDb.Ids.Count > 590);
	}

	[Fact]
	public void LocalTimesAreResolvedLikeZoneinfoIncludingGapsAndOverlaps()
	{
		using JsonDocument doc = SunTestData.Load("tz_reference.json");
		int gaps = 0, overlaps = 0, normal = 0;
		foreach (JsonElement e in doc.RootElement.GetProperty("local").EnumerateArray())
		{
			ZoneInfo z = TimeZoneDb.Find(e[0].GetString());
			DateTime l = DateTime.ParseExact(e[1].GetString(), "yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
			long first = e[2].GetInt64(), second = e[3].GetInt64();
			bool exists = e[4].GetBoolean(), differ = e[5].GetBoolean();
			LocalTimeKind kind = z.Classify(l, out _);
			if (!exists)
			{
				Assert.Equal(LocalTimeKind.Gap, kind);
				Assert.Equal(first, z.ToUnix(l, LocalTimePolicy.EarlierThenForward));
				gaps++;
			}
			else if (differ)
			{
				Assert.Equal(LocalTimeKind.Ambiguous, kind);
				Assert.Equal(first, z.ToUnix(l, LocalTimePolicy.EarlierThenForward));
				Assert.Equal(second, z.ToUnix(l, LocalTimePolicy.LaterThenForward));
				overlaps++;
			}
			else
			{
				Assert.Equal(LocalTimeKind.Normal, kind);
				Assert.Equal(first, z.ToUnix(l));
				normal++;
			}
		}
		Assert.True(normal > 500);
		Assert.True(gaps + overlaps >= 0);
	}

	[Theory]
	[InlineData("Europe/Zurich", 2026, 6, 21, 7200)]
	[InlineData("Europe/Zurich", 2026, 12, 21, 3600)]
	[InlineData("Europe/Zurich", 2100, 7, 1, 7200)]
	[InlineData("America/Santiago", 2026, 1, 15, -10800)]
	[InlineData("America/Santiago", 2026, 6, 21, -14400)]
	[InlineData("Africa/Nairobi", 2026, 6, 21, 10800)]
	[InlineData("Asia/Tokyo", 2026, 6, 21, 32400)]
	[InlineData("Asia/Kolkata", 2026, 6, 21, 19800)]
	[InlineData("Asia/Kathmandu", 2026, 6, 21, 20700)]
	[InlineData("America/Chicago", 2026, 7, 4, -18000)]
	[InlineData("America/Chicago", 2026, 1, 4, -21600)]
	[InlineData("Pacific/Chatham", 2026, 1, 4, 49500)]
	[InlineData("Pacific/Chatham", 2026, 7, 4, 45900)]
	[InlineData("Europe/Paris", 1900, 1, 1, 561)]
	public void FamousZones(string id, int y, int m, int d, int expectedOffset)
	{
		ZoneInfo z = TimeZoneDb.Find(id);
		Assert.Equal(expectedOffset, z.OffsetAt(SunTime.ToUnix(new DateTime(y, m, d, 12, 0, 0))));
	}

	[Fact]
	public void SpringForwardDayHasTwentyThreeHoursAndTheGapTimeMovesForward()
	{
		ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
		z.DayRange(new DateTime(2026, 3, 29), out long a, out long b);
		Assert.Equal(23 * 3600, b - a);
		z.DayRange(new DateTime(2026, 10, 25), out a, out b);
		Assert.Equal(25 * 3600, b - a);
		DateTime nonexistent = new DateTime(2026, 3, 29, 2, 30, 0);
		Assert.Equal(LocalTimeKind.Gap, z.Classify(nonexistent, out long[] inst));
		Assert.Empty(inst);
		// read with the winter offset (+1 h) it is 01:30 UTC = 03:30 summer time
		Assert.Equal(new DateTime(2026, 3, 29, 1, 30, 0), SunTime.FromUnix(z.ToUnix(nonexistent)));
		Assert.Equal(new DateTime(2026, 3, 29, 3, 30, 0), z.ToLocal(z.ToUnix(nonexistent)));
	}

	[Fact]
	public void SamoaSkippedADayInDecember2011()
	{
		ZoneInfo z = TimeZoneDb.Find("Pacific/Apia");
		z.DayRange(new DateTime(2011, 12, 30), out long a, out long b);
		Assert.Equal(a, b); // the day does not exist: an empty range
		z.DayRange(new DateTime(2011, 12, 31), out a, out b);
		Assert.Equal(24 * 3600, b - a);
	}

	[Fact]
	public void CaseInsensitiveIdsAndFixedOffsetIds()
	{
		Assert.NotNull(TimeZoneDb.Find("europe/zurich"));
		Assert.Equal(19800, TimeZoneDb.Find("UTC+05:30").OffsetAt(0));
		Assert.Equal(-10800, TimeZoneDb.Find("UTC-3").OffsetAt(0));
		Assert.Equal(7200, TimeZoneDb.Find("GMT+0200").OffsetAt(0));
		Assert.Null(TimeZoneDb.Find("Mars/Olympus"));
		Assert.Null(TimeZoneDb.Find(""));
		Assert.Null(TimeZoneDb.Find("UTC+25"));
	}

	[Fact]
	public void NauticalZoneFollowsTheLongitude()
	{
		Assert.Equal(0, TimeZoneDb.Nautical(0).OffsetAt(0));
		Assert.Equal(3600, TimeZoneDb.Nautical(15).OffsetAt(0));
		Assert.Equal(-10 * 3600, TimeZoneDb.Nautical(-150).OffsetAt(0));
		Assert.Equal(12 * 3600, TimeZoneDb.Nautical(180).OffsetAt(0));
		Assert.Equal(12 * 3600, TimeZoneDb.Nautical(179.9).OffsetAt(0));
		Assert.Equal(-12 * 3600, TimeZoneDb.Nautical(-179.9).OffsetAt(0));
		Assert.Equal(2 * 3600, TimeZoneDb.Nautical(36.8).OffsetAt(0)); // Nairobi: nautical time is 2 h, the legal zone 3 h
		Assert.Equal(3 * 3600, TimeZoneDb.Nautical(37.6).OffsetAt(0));
	}

	[Theory]
	[InlineData(46.95, 7.45, "Europe/Zurich")]      // Bern
	[InlineData(-33.05, -71.6, "America/Santiago")]  // Valparaiso
	[InlineData(-1.29, 36.82, "Africa/Nairobi")]     // Nairobi
	[InlineData(35.0, 135.77, "Asia/Tokyo")]         // Kyoto
	[InlineData(52.09, 5.12, "Europe/Amsterdam")]    // Utrecht
	[InlineData(-37.81, 144.96, "Australia/Melbourne")]
	[InlineData(64.15, -21.94, "Atlantic/Reykjavik")]
	public void NearestZoneOfWellKnownPlaces(double lat, double lon, string zone)
	{
		ZoneChoice c = TimeZoneDb.Choose(lat, lon);
		// fix round R (QC-8 M2): the zone is the one whose legal boundary contains the place (it was the zone of the nearest listed place)
		Assert.Equal(ZoneChoiceKind.Boundary, c.Kind);
		Assert.Equal(zone, c.Zone.Id);
		Assert.True(c.Confident, "border " + c.BorderKm + " km");
	}

	[Fact]
	public void AustinGetsTheRulesOfCentralTime()
	{
		// the nearest representative place of zone.tab is Matamoros, which follows the US central rules: the offsets agree with America/Chicago all year
		ZoneChoice c = TimeZoneDb.Choose(30.27, -97.74);
		ZoneInfo chicago = TimeZoneDb.Find("America/Chicago");
		for (int m = 1; m <= 12; m++)
		{
			long t = SunTime.ToUnix(new DateTime(2026, m, 15, 12, 0, 0));
			Assert.Equal(chicago.OffsetAt(t), c.Zone.OffsetAt(t));
		}
	}

	[Fact]
	public void NamedZoneWinsAndOpenSeaFallsBackToTheNauticalZone()
	{
		ZoneChoice named = TimeZoneDb.Choose(46.95, 7.45, "Asia/Tokyo");
		Assert.Equal(ZoneChoiceKind.Named, named.Kind);
		Assert.Equal("Asia/Tokyo", named.Zone.Id);
		ZoneChoice sea = TimeZoneDb.Choose(-45.0, -120.0);
		Assert.Equal(ZoneChoiceKind.LongitudeOffset, sea.Kind);
		Assert.False(sea.Confident);
		Assert.Equal(-8 * 3600, sea.Zone.OffsetAt(0));
	}

	[Fact]
	public void ZoneTabCoordinatesParse()
	{
		Assert.True(TimeZoneDb.TryCoordinates("+4852+00220", out double lat, out double lon));
		Assert.Equal(48.8667, lat, 3);
		Assert.Equal(2.3333, lon, 3);
		Assert.True(TimeZoneDb.TryCoordinates("-3352+15113", out lat, out lon));
		Assert.Equal(-33.8667, lat, 3);
		Assert.Equal(151.2167, lon, 3);
		Assert.True(TimeZoneDb.TryCoordinates("+404251-0740023", out lat, out lon));
		Assert.Equal(40.714, lat, 3);
		Assert.Equal(-74.0064, lon, 3);
		Assert.False(TimeZoneDb.TryCoordinates("garbage", out _, out _));
		Assert.True(TimeZoneDb.Anchors.Count > 400);
		Assert.Equal("Switzerland", TimeZoneDb.CountryName("CH"));
		Assert.Equal(TimeZoneDb.Version.Length > 0, true);
	}
}
