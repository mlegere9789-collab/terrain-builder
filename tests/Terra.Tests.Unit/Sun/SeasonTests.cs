using System;
using System.Linq;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SeasonTests
{
	// Published instants of the equinoxes and solstices (US Naval Observatory), UTC.
	[Theory]
	[InlineData(2024, SolarTerm.MarchEquinox, "2024-03-20T03:06:00")]
	[InlineData(2024, SolarTerm.JuneSolstice, "2024-06-20T20:51:00")]
	[InlineData(2024, SolarTerm.SeptemberEquinox, "2024-09-22T12:44:00")]
	[InlineData(2024, SolarTerm.DecemberSolstice, "2024-12-21T09:21:00")]
	[InlineData(2025, SolarTerm.MarchEquinox, "2025-03-20T09:01:00")]
	[InlineData(2025, SolarTerm.JuneSolstice, "2025-06-21T02:42:00")]
	[InlineData(2025, SolarTerm.SeptemberEquinox, "2025-09-22T18:19:00")]
	[InlineData(2025, SolarTerm.DecemberSolstice, "2025-12-21T15:03:00")]
	public void MatchesPublishedAstronomicalSeasons(int year, SolarTerm term, string expectedUtc)
	{
		double t = Seasons.TermInstant(year, term);
		DateTime got = SunTime.FromUnix((long)Math.Round(t));
		DateTime want = DateTime.ParseExact(expectedUtc, "yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
		Assert.True(Math.Abs((got - want).TotalMinutes) < 2.0, $"{term} {year}: {got:s} vs {want:s}");
	}

	[Fact]
	public void SouthernHemisphereHasOppositeSeasons()
	{
		var north = Seasons.Year(2026, 47.0);
		var south = Seasons.Year(2026, -33.0);
		Assert.Equal(Season.Spring, north[0].BeginsSeason);
		Assert.Equal(Season.Summer, north[1].BeginsSeason);
		Assert.Equal(Season.Autumn, north[2].BeginsSeason);
		Assert.Equal(Season.Winter, north[3].BeginsSeason);
		Assert.Equal(Season.Autumn, south[0].BeginsSeason);
		Assert.Equal(Season.Winter, south[1].BeginsSeason);
		Assert.Equal(Season.Spring, south[2].BeginsSeason);
		Assert.Equal(Season.Summer, south[3].BeginsSeason);
		Assert.Equal(north.Select(e => e.UnixSeconds), south.Select(e => e.UnixSeconds));
		Assert.True(north.Zip(north.Skip(1), (a, b) => a.UnixSeconds < b.UnixSeconds).All(x => x));
	}

	[Fact]
	public void SeasonAtADate()
	{
		Assert.Equal(Season.Summer, Seasons.At(new DateTime(2026, 7, 15), 47.0));
		Assert.Equal(Season.Winter, Seasons.At(new DateTime(2026, 7, 15), -33.0));
		Assert.Equal(Season.Winter, Seasons.At(new DateTime(2026, 1, 15), 47.0));
		Assert.Equal(Season.Summer, Seasons.At(new DateTime(2026, 1, 15), -33.0));
		Assert.Equal(Season.Spring, Seasons.At(new DateTime(2026, 4, 1), 47.0));
		Assert.Equal(Season.Autumn, Seasons.At(new DateTime(2026, 4, 1), -33.0));
		Assert.Equal(Season.Spring, Seasons.At(new DateTime(2026, 10, 1), -33.0));
		Assert.Equal(Season.Autumn, Seasons.At(new DateTime(2026, 10, 1), 47.0));
	}

	[Fact]
	public void SolsticeNoonSunHeightsDifferByFortySevenDegreesTilt()
	{
		var o = new Observer(47.0, 7.4);
		SunDay jun = SunEvents.ForDay(o, TimeZoneDb.Find("Europe/Zurich"), new DateTime(2026, 6, 21));
		SunDay dec = SunEvents.ForDay(o, TimeZoneDb.Find("Europe/Zurich"), new DateTime(2026, 12, 21));
		Assert.InRange(jun.MaxElevationDeg - dec.MaxElevationDeg, 46.7, 47.0);
	}

	[Fact]
	public void ZenithPassagesInTheTropics()
	{
		var nairobi = Seasons.ZenithPassages(2026, -1.29);
		Assert.Equal(2, nairobi.Count);
		var kyoto = Seasons.ZenithPassages(2026, 35.0);
		Assert.Empty(kyoto);
		var honolulu = Seasons.ZenithPassages(2026, 21.3);
		Assert.Equal(2, honolulu.Count);
		foreach (double t in honolulu)
		{
			Assert.Equal(21.3, Spa.Compute(t, 0, 0, 0, 0, 0, 69.0).Declination, 3);
			DateTime d = SunTime.FromUnix((long)t);
			Assert.True(d.Month == 5 || d.Month == 7 || d.Month == 8, "Honolulu zenith in May and July/August: " + d);
		}
	}
}
