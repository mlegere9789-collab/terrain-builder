using System;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m1: the Moon has a real position and phase (Meeus chapter 47 with parallax), checked against the worked example of the book, against two total solar eclipses (the Moon must stand on the Sun, which also proves the parallax) and against the published moments of the phases.</summary>
public sealed class LunarTests
{
	private static double Unix(int y, int mo, int d, int h, int mi, int s)
	{
		return SunTime.ToUnixExact(new DateTime(y, mo, d, h, mi, s, DateTimeKind.Utc));
	}

	private static double Separation(double az1, double el1, double az2, double el2)
	{
		double r = Math.PI / 180.0;
		double c = Math.Sin(el1 * r) * Math.Sin(el2 * r) + Math.Cos(el1 * r) * Math.Cos(el2 * r) * Math.Cos((az1 - az2) * r);
		return Math.Acos(Math.Max(-1.0, Math.Min(1.0, c))) / r;
	}

	[Fact]
	public void TheWorkedExampleOfTheBookIsReproduced()
	{
		// Meeus, Astronomical Algorithms 2nd ed., example 47.a: 1992 April 12, 0h TD (JDE 2448724.5), Delta T taken as 59 s
		double jde = 2448724.5;
		double unix = (jde - 2440587.5) * 86400.0 - 59.0;
		MoonPosition m = Lunar.At(new Observer(0, 0), unix, 59.0);
		Assert.InRange(m.EclipticLongitude, 133.162655 - 0.02, 133.162655 + 0.02);
		Assert.InRange(m.EclipticLatitude, -3.229126 - 0.02, -3.229126 + 0.02);
		Assert.InRange(m.DistanceKm, 368409.7 - 400.0, 368409.7 + 400.0);
		Assert.InRange(m.RightAscension, 134.688470 - 0.03, 134.688470 + 0.03);
		Assert.InRange(m.Declination, 13.768368 - 0.03, 13.768368 + 0.03);
	}

	[Theory]
	[InlineData(2024, 4, 8, 18, 42, 15, 32.7767, -96.7970, "Dallas, total solar eclipse 2024-04-08")]
	[InlineData(2017, 8, 21, 18, 20, 10, 37.7270, -89.2167, "Carbondale, total solar eclipse 2017-08-21")]
	public void AtTheMiddleOfATotalEclipseTheMoonStandsOnTheSun(int y, int mo, int d, int h, int mi, int s, double lat, double lon, string what)
	{
		Observer o = new Observer(lat, lon, 130.0);
		double unix = Unix(y, mo, d, h, mi, s);
		SunPosition sun = Solar.At(o, unix);
		MoonPosition moon = Lunar.At(o, unix);
		double sep = Separation(sun.Azimuth, sun.ElevationGeometric, moon.Azimuth, moon.ElevationGeometric);
		Assert.True(sep < 0.3, what + ": the Moon is " + sep.ToString("0.000") + " degrees from the Sun");
		Assert.True(moon.IlluminatedFraction < 0.01, what + " lit " + moon.IlluminatedFraction);
		Assert.True(moon.ElevationGeometric > 30.0);
	}

	[Theory]
	[InlineData(2024, 1, 11, 11, 57, 0.0, 0.01, "new moon")]
	[InlineData(2024, 1, 25, 17, 54, 1.0, 0.01, "full moon")]
	[InlineData(2024, 1, 18, 3, 53, 0.5, 0.03, "first quarter")]
	[InlineData(2024, 2, 2, 23, 18, 0.5, 0.03, "last quarter")]
	[InlineData(2025, 3, 14, 6, 55, 1.0, 0.01, "full moon of the 2025 lunar eclipse")]
	[InlineData(2025, 1, 29, 12, 36, 0.0, 0.01, "new moon 2025")]
	public void ThePhaseAtThePublishedMomentsIsRight(int y, int mo, int d, int h, int mi, double lit, double tol, string what)
	{
		MoonPosition m = Lunar.At(new Observer(0, 0), Unix(y, mo, d, h, mi, 0));
		Assert.InRange(m.IlluminatedFraction, lit - tol, lit + tol);
	}

	[Fact]
	public void ThePhaseGrowsAndShrinksOverAMonthAndTheMoonRisesLaterEachDay()
	{
		Observer o = new Observer(52.09, 5.12);
		double first = Unix(2024, 1, 11, 12, 0, 0);
		double prev = Lunar.At(o, first).IlluminatedFraction;
		bool grew = false, shrank = false;
		double maxK = 0;
		for (int day = 1; day <= 29; day++)
		{
			double k = Lunar.At(o, first + day * 86400.0).IlluminatedFraction;
			if (day <= 13 && k < prev - 1e-9)
			{
				Assert.Fail("not growing at day " + day);
			}
			if (day >= 17 && k > prev + 1e-9)
			{
				Assert.Fail("not shrinking at day " + day);
			}
			grew |= k > prev;
			shrank |= k < prev;
			maxK = Math.Max(maxK, k);
			prev = k;
		}
		Assert.True(grew && shrank);
		Assert.True(maxK > 0.98);
		// the Moon moves about 13 degrees a day eastwards among the stars: its hour angle falls behind the Sun's by about 12 degrees a day, so at the same clock time its azimuth is not the same
		double az0 = Lunar.At(o, first).Azimuth;
		double az1 = Lunar.At(o, first + 86400.0).Azimuth;
		Assert.True(Math.Abs(az1 - az0) > 5.0);
	}

	[Fact]
	public void TheMoonIsUpAboutHalfTheTimeAtAnyPlaceAndTheElevationIsContinuous()
	{
		foreach ((double lat, double lon) in new[] { (-1.29, 36.82), (-33.05, -71.62), (52.09, 5.12), (35.01, 135.77), (30.27, -97.74) })
		{
			Observer o = new Observer(lat, lon);
			double t0 = Unix(2026, 3, 1, 0, 0, 0);
			int up = 0, n = 0;
			double prev = double.NaN;
			for (int i = 0; i < 24 * 28 * 2; i++)
			{
				MoonPosition m = Lunar.At(o, t0 + i * 1800.0);
				up += m.IsUp ? 1 : 0;
				n++;
				if (!double.IsNaN(prev))
				{
					Assert.True(Math.Abs(m.ElevationGeometric - prev) < 9.0, "jump at " + lat);
				}
				prev = m.ElevationGeometric;
				Assert.InRange(m.Azimuth, 0.0, 360.0);
			}
			double share = up / (double)n;
			Assert.InRange(share, 0.4, 0.6);
		}
	}
}
