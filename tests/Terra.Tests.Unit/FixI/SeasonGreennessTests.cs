using System;
using System.Collections.Generic;
using Terra.Flora;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m8: the grass of the render changes smoothly with the latitude, with the same tropics as the trees (full up to 10 degrees from the equator, none from 20, smooth in between: one function, <see cref="Seasons.TropicalWeight(double)"/>);
/// before, the grass jumped from 1.0 to 0.5 at 12 degrees and from 0.5 to 0 at 25 degrees in winter. The southern calendar is half of the date's own year (365 or 366 days).
/// </summary>
public sealed class SeasonGreennessTests
{
	// labelled test-matrix cases: winter days of the two hemispheres
	public static IEnumerable<object[]> Winters()
	{
		yield return new object[] { new DateTime(2025, 1, 15), 1.0 };
		yield return new object[] { new DateTime(2025, 7, 15), -1.0 };
		yield return new object[] { new DateTime(2024, 2, 5), 1.0 };
		yield return new object[] { new DateTime(2024, 8, 10), -1.0 };
	}

	[Theory]
	[MemberData(nameof(Winters))]
	public void TheGreennessNeverJumpsWithTheLatitude(DateTime winter, double hemisphere)
	{
		double worst = 0.0;
		double at = 0.0;
		double step = 0.05;
		double previous = SeasonLook.Greenness(0.0, winter);
		for (double lat = step; lat <= 80.0; lat += step)
		{
			double g = SeasonLook.Greenness(hemisphere * lat, winter);
			double jump = Math.Abs(g - previous);
			if (jump > worst)
			{
				worst = jump;
				at = lat;
			}
			previous = g;
		}
		// the steepest honest slope is a few hundredths per step; the old jumps were 0.5
		Assert.True(worst < 0.04, "a jump of " + worst + " at " + at + " degrees");
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(5.0)]
	[InlineData(10.0)]
	public void TheTropicsStayGreenInEveryMonthAndTheTreesAgreeAboutWhereTheyEnd(double lat)
	{
		Assert.Equal(1.0, Seasons.TropicalWeight(lat), 12);
		for (int m = 1; m <= 12; m++)
		{
			Assert.Equal(1.0, SeasonLook.Greenness(lat, new DateTime(2025, m, 15)), 9);
			Assert.Equal(1.0, SeasonLook.Greenness(-lat, new DateTime(2025, m, 15)), 9);
		}
	}

	[Fact]
	public void BetweenTenAndTwentyDegreesTheGrassBlendsLikeTheTreesDo()
	{
		DateTime winter = new DateTime(2025, 1, 15);
		double previous = 1.0;
		for (double lat = 10.0; lat <= 20.0; lat += 0.5)
		{
			double g = SeasonLook.Greenness(lat, winter);
			double w = Seasons.TropicalWeight(lat);
			// never less green than the weight of the tropics says, and it falls as the tropics weaken
			Assert.True(g >= w - 1e-12, lat + " degrees: " + g + " below the tropical weight " + w);
			Assert.True(g <= previous + 1e-12, lat + " degrees: the grass got greener towards the pole");
			previous = g;
		}
		// 12 degrees (Lagos is at 6, Dakar at 14.7, Bangkok at 13.8): a winter day is still nearly green; at 20 it is the subtropical half
		Assert.True(SeasonLook.Greenness(12.0, winter) > 0.9);
		Assert.Equal(0.5, SeasonLook.Greenness(20.0, winter), 6);
		Assert.Equal(0.5, SeasonLook.Greenness(-20.0, new DateTime(2025, 7, 15)), 6);
	}

	[Fact]
	public void TheTemperateSeasonsAreUnchangedAndTheHemispheresAreInAntiphase()
	{
		// Utrecht (52 N) and Valparaiso (33 S), a January day and a July day
		DateTime jan = new DateTime(2025, 1, 15);
		DateTime jul = new DateTime(2025, 7, 15);
		Assert.True(SeasonLook.Greenness(52.09, jan) < 0.05);
		Assert.True(SeasonLook.Greenness(52.09, jul) > 0.95);
		Assert.True(SeasonLook.Greenness(-33.05, jan) > 0.95);
		Assert.True(SeasonLook.Greenness(-33.05, jul) < 0.05);
		Assert.True(SeasonLook.Greenness(60.0, jan) < SeasonLook.Greenness(40.0, jan) + 1e-9);
	}

	[Fact]
	public void TheSouthernCalendarIsHalfOfTheYearOfTheDatesOwnYearLeapOrNot()
	{
		// common year: 365 days, half 182.5; leap year: 366 days, half 183
		Assert.Equal(1.0, Seasons.EffectiveDay(new DateTime(2025, 1, 1), 40.0));
		Assert.Equal(1.0 + 182.5, Seasons.EffectiveDay(new DateTime(2025, 1, 1), -40.0));
		Assert.Equal(1.0 + 183.0, Seasons.EffectiveDay(new DateTime(2024, 1, 1), -40.0));
		// the last day of a leap year and the first of the next are neighbours in the southern calendar (the old fixed 182.5 left a gap of a day at the turn of a leap year)
		double lastLeap = Seasons.EffectiveDay(new DateTime(2024, 12, 31), -40.0);
		double firstNext = Seasons.EffectiveDay(new DateTime(2025, 1, 1), -40.0);
		Assert.InRange(Math.Abs(firstNext - lastLeap), 0.0, 1.0 + 1e-9);
		Assert.Equal(183.0, lastLeap, 9);
	}
}
