using System;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M2: the parts of the zone lookup that use the new boundary data (kind, border distance, W1220, the bundled grid).</summary>
public class FixRTimeZoneGridTests
{
	[Fact]
	public void AThreeKilometreWalkAcrossAClockBorderIsNotCertainAndSaysSo()
	{
		// Raxaul (India, +5:30) and Birgunj (Nepal, +5:45) are 3 km apart
		ZoneChoice india = TimeZoneDb.Choose(26.98, 84.85);
		ZoneChoice nepal = TimeZoneDb.Choose(27.01, 84.88);
		Assert.Equal("Asia/Kolkata", india.Zone.Id);
		Assert.Equal("Asia/Kathmandu", nepal.Zone.Id);
		Assert.False(india.Confident);
		Assert.False(nepal.Confident);
		Assert.InRange(india.BorderKm, 1.0, 20.0);
		SunSite s = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 26.98, Longitude = 84.85 } });
		Assert.Contains(s.Messages, m => m.Code == "W1220");
		SunSite delhi = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = 28.61, Longitude = 77.21 } });
		Assert.Equal("Asia/Kolkata", delhi.Zone.Id);
		Assert.DoesNotContain(delhi.Messages, m => m.Code == "W1220" || m.Code == "W1100");
	}

	[Fact]
	public void ABorderBetweenZonesWithTheSameClockIsNotAWarning()
	{
		// Switzerland / Germany near Basel: Europe/Zurich and Europe/Berlin both follow CET and CEST
		ZoneChoice c = TimeZoneDb.Choose(47.58, 7.59);
		Assert.True(c.Confident);
	}

	[Fact]
	public void TheOpenSeaStillFallsBackToTheLongitudeClock()
	{
		ZoneChoice c = TimeZoneDb.Choose(30.0, -40.0);
		Assert.Equal(ZoneChoiceKind.LongitudeOffset, c.Kind);
		Assert.False(c.Confident);
		Assert.Equal("UTC-03:00", c.Zone.Id);
	}

	[Fact]
	public void TheSouthPoleHasAClockAndTheAntimeridianWorks()
	{
		ZoneChoice pole = TimeZoneDb.Choose(-90.0, 0.0);
		Assert.NotNull(pole.Zone);
		ZoneChoice fiji = TimeZoneDb.Choose(-17.75, 179.9);
		ZoneChoice fiji2 = TimeZoneDb.Choose(-17.75, -179.9);
		Assert.NotNull(fiji.Zone);
		Assert.NotNull(fiji2.Zone);
		Assert.Equal(TimeZoneDb.Choose(10.0, 190.0).Zone.Id, TimeZoneDb.Choose(10.0, -170.0).Zone.Id);
		Assert.NotNull(TimeZoneDb.Choose(89.99, 0.0).Zone);
		Assert.NotNull(TimeZoneDb.Choose(double.NaN, 0.0).Zone);
	}

	[Fact]
	public void TheBundledGridNamesOnlyZonesOfTheBundledTzDatabaseAndIsSmall()
	{
		Assert.Contains("2026", TimeZoneGrid.Version);
		Assert.True(TimeZoneGrid.ZoneCount > 400);
		foreach (string id in TimeZoneGrid.ZoneIds)
		{
			Assert.NotNull(TimeZoneDb.Find(id));
		}
		string asm = typeof(TimeZoneDb).Assembly.Location;
		using (System.IO.Stream s = typeof(TimeZoneDb).Assembly.GetManifestResourceStream("Terra.Sun.tzgrid.bin"))
		{
			Assert.NotNull(s);
			Assert.InRange(s.Length, 100000, 2000000);
		}
	}

	[Fact]
	public void TheLookupIsFast()
	{
		Assert.NotNull(TimeZoneDb.Choose(10.0, 10.0));
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		for (int i = 0; i < 2000; i++)
		{
			TimeZoneDb.Choose(-60.0 + i * 0.06, -170.0 + i * 0.17);
		}
		Assert.True(sw.ElapsedMilliseconds < 5000, "2000 lookups took " + sw.ElapsedMilliseconds + " ms");
	}
}
