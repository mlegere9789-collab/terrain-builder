using System;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class CrsResolverTests
{
	[Theory]
	[InlineData(52.09, 5.12, 31, "EPSG:32631")]
	[InlineData(-33.05, -71.61, 19, "EPSG:32719")]
	[InlineData(-1.29, 36.82, 37, "EPSG:32737")]
	[InlineData(35.01, 135.77, 53, "EPSG:32653")]
	[InlineData(46.95, 7.45, 32, "EPSG:32632")]
	[InlineData(30.27, -97.74, 14, "EPSG:32614")]
	[InlineData(0.0, 0.0, 31, "EPSG:32631")]
	[InlineData(-0.001, 179.99, 60, "EPSG:32760")]
	[InlineData(40.0, -180.0, 1, "EPSG:32601")]
	[InlineData(40.0, 180.0, 1, "EPSG:32601")]
	[InlineData(40.0, 179.999, 60, "EPSG:32660")]
	public void AutoUtmPlain(double lat, double lon, int zone, string epsg)
	{
		Assert.Equal(zone, UtmZones.ZoneFor(lat, lon));
		CrsChoice c = CrsResolver.AutoUtm(lat, lon);
		Assert.Equal(epsg, c.Epsg);
		Assert.Equal(CrsSource.AutoUtm, c.Source);
		Assert.True(CrsRegistry.TryGet(c.Epsg, out _));
	}

	[Theory]
	[InlineData(60.0, 5.0, 32)] // Bergen, Norway exception: 32V is widened to 3-12 E
	[InlineData(63.9, 11.9, 32)]
	[InlineData(56.0, 3.0, 32)]
	[InlineData(55.99, 3.0, 31)]
	[InlineData(64.0, 5.0, 31)]
	[InlineData(60.0, 12.0, 33)]
	[InlineData(60.0, 2.99, 31)]
	[InlineData(78.22, 15.63, 33)] // Svalbard: Longyearbyen
	[InlineData(78.0, 8.99, 31)]
	[InlineData(78.0, 9.0, 33)]
	[InlineData(78.0, 20.99, 33)]
	[InlineData(78.0, 21.0, 35)]
	[InlineData(78.0, 32.99, 35)]
	[InlineData(78.0, 33.0, 37)]
	[InlineData(78.0, 41.99, 37)]
	[InlineData(72.0, 10.0, 33)]
	[InlineData(71.99, 10.0, 32)]
	[InlineData(83.9, 0.1, 31)]
	public void NorwayAndSvalbardExceptions(double lat, double lon, int zone)
	{
		Assert.Equal(zone, UtmZones.ZoneFor(lat, lon));
	}

	[Fact]
	public void SvalbardZonesThatDoNotExistAreNeverReturned()
	{
		int[] banned = { 32, 34, 36 };
		for (double lon = -180.0; lon < 180.0; lon += 0.25)
		{
			for (double lat = 72.0; lat <= 83.99; lat += 1.0)
			{
				Assert.DoesNotContain(UtmZones.ZoneFor(lat, lon), banned);
			}
		}
	}

	[Fact]
	public void EveryZoneRegistryEntryExists()
	{
		for (int z = 1; z <= 60; z++)
		{
			Assert.True(CrsRegistry.TryGet("EPSG:" + (32600 + z), out ICrs n), "north " + z);
			Assert.True(CrsRegistry.TryGet("EPSG:" + (32700 + z), out ICrs s), "south " + z);
		}
	}

	[Fact]
	public void PolarCapsUseUps()
	{
		CrsChoice n = CrsResolver.AutoUtm(87.0, 10.0);
		Assert.Equal(CrsResolver.UpsNorth, n.Epsg);
		CrsChoice s = CrsResolver.AutoUtm(-85.0, 100.0);
		Assert.Equal(CrsResolver.UpsSouth, s.Epsg);
		Assert.True(CrsRegistry.TryGet(n.Epsg, out _));
		Assert.True(CrsRegistry.TryGet(s.Epsg, out _));
		Assert.Equal(0, UtmZones.ZoneFor(84.5, 0.0));
		Assert.Equal(0, UtmZones.ZoneFor(-80.5, 0.0));
		Assert.NotEqual(0, UtmZones.ZoneFor(84.0, 0.0));
		Assert.NotEqual(0, UtmZones.ZoneFor(-80.0, 0.0));
		// a box across the cap boundary warns
		CrsChoice b = CrsResolver.AutoUtm(new GeoBox(0, 83.0, 20, 89.0));
		Assert.Equal(CrsResolver.UpsNorth, b.Epsg);
		Assert.Contains(b.Warnings, w => w.Code == "W1046");
	}

	[Fact]
	public void UpsRoundTripsThroughTheRegistry()
	{
		UtmGrid.Position p = UtmGrid.FromLonLat(88.0, 45.0);
		Assert.Equal(0, p.Zone);
		(double lat, double lon) = UtmGrid.ToLonLat(p);
		Assert.Equal(88.0, lat, 7);
		Assert.Equal(45.0, lon, 7);
		UtmGrid.Position q = UtmGrid.FromLonLat(-86.5, -120.0);
		Assert.Equal(0, q.Zone);
		(double lat2, double lon2) = UtmGrid.ToLonLat(q);
		Assert.Equal(-86.5, lat2, 7);
		Assert.Equal(-120.0, lon2, 7);
	}

	[Fact]
	public void AntimeridianBoxUsesCentreAndWarns()
	{
		GeoBox box = new GeoBox(179.5, -17.5, -179.5, -16.5); // Fiji / Taveuni region crossing 180
		Assert.True(box.CrossesAntimeridian);
		Assert.Equal(1.0, box.Width, 9);
		Assert.Equal(180.0, Math.Abs(box.CenterLon), 9);
		CrsChoice c = CrsResolver.AutoUtm(box);
		Assert.True(c.Epsg == "EPSG:32701" || c.Epsg == "EPSG:32660");
		Assert.Contains(c.Warnings, w => w.Code == "W1046");
		// a point either side of 180 gets neighbouring zones
		Assert.Equal(60, UtmZones.ZoneFor(-17.0, 179.9));
		Assert.Equal(1, UtmZones.ZoneFor(-17.0, -179.9));
	}

	[Fact]
	public void WideBoxWarnsNarrowDoesNot()
	{
		CrsChoice narrow = CrsResolver.AutoUtm(GeoBox.Around(52.09, 3.0, 2000, 2000));
		Assert.Empty(narrow.Warnings);
		Assert.True(narrow.MaxScaleVariationPpm < 100.0, narrow.MaxScaleVariationPpm.ToString());
		CrsChoice wide = CrsResolver.AutoUtm(new GeoBox(-2.0, 50.0, 8.0, 51.0));
		Assert.Contains(wide.Warnings, w => w.Code == "W1046");
	}

	[Fact]
	public void ScaleFactorMatchesTheProjection()
	{
		// relative scale between a point and the same latitude on the central meridian, measured in the CRS library
		double lat = 52.0;
		int zone = 32;
		double cm = UtmZones.CentralMeridian(zone);
		Assert.Equal(9.0, cm);
		double ratioAt(double lon)
		{
			UtmGrid.Position a = UtmGrid.FromLonLat(lat, lon, zone);
			UtmGrid.Position b = UtmGrid.FromLonLat(lat, lon + 0.0001, zone);
			double projected = Math.Sqrt(Math.Pow(b.Easting - a.Easting, 2) + Math.Pow(b.Northing - a.Northing, 2));
			return projected / PlaceParserTests.DistanceM(lat, lon, lat, lon + 0.0001);
		}
		foreach (double lon in new[] { 8.0, 6.5, 11.5, 7.0 })
		{
			double measured = ratioAt(lon) / ratioAt(cm);
			double formula = UtmZones.ScaleFactor(lat, lon, zone) / UtmZones.ScaleFactor(lat, cm, zone);
			Assert.Equal(measured, formula, 6);
		}
		Assert.Equal(0.9996, UtmZones.ScaleFactor(10.0, cm, zone), 12);
	}

	[Fact]
	public void NoCountryDefault()
	{
		TerraException ex = Assert.Throws<TerraException>(() => CrsResolver.Resolve("", "", false, null, "reading tile.tif"));
		Assert.Equal("E201", ex.Msg.Code);
		TerraException ex2 = Assert.Throws<TerraException>(() => CrsResolver.Resolve(null, null, false, new GeoBox(5, 52, 5.1, 52.1), "area"));
		Assert.Equal("E201", ex2.Msg.Code);
	}

	[Fact]
	public void NamedThenDataThenAuto()
	{
		GeoBox box = GeoBox.Around(-33.05, -71.61, 1000, 1000);
		Assert.Equal(CrsSource.Named, CrsResolver.Resolve("EPSG:32719", "EPSG:2154", true, box, "x").Source);
		Assert.Equal("EPSG:32719", CrsResolver.Resolve("EPSG:32719", "EPSG:2154", true, box, "x").Epsg);
		Assert.Equal("EPSG:2056", CrsResolver.Resolve("", "EPSG:2056", true, box, "x").Epsg);
		Assert.Equal(CrsSource.FromData, CrsResolver.Resolve("", "EPSG:2056", true, box, "x").Source);
		CrsChoice a = CrsResolver.Resolve("", "", true, box, "x");
		Assert.Equal("EPSG:32719", a.Epsg);
	}

	[Fact]
	public void BadNamedCrsIsE341()
	{
		TerraException ex = Assert.Throws<TerraException>(() => CrsResolver.Resolve("EPSG:99999999", "", false, null, "x"));
		Assert.Equal("E341", ex.Msg.Code);
	}

	[Theory]
	[InlineData(52.09, 5.12)]
	[InlineData(-33.05, -71.61)]
	[InlineData(60.0, 5.0)]
	[InlineData(78.2, 15.6)]
	[InlineData(35.0, 135.8)]
	public void UtmRoundTrip(double lat, double lon)
	{
		UtmGrid.Position p = UtmGrid.FromLonLat(lat, lon);
		(double la, double lo) = UtmGrid.ToLonLat(p);
		Assert.Equal(lat, la, 8);
		Assert.Equal(lon, lo, 8);
		Assert.InRange(p.Easting, 100000.0, 900000.0);
	}

	[Fact]
	public void BoxAroundHandlesPolesAndDateLine()
	{
		GeoBox b = GeoBox.Around(0.0, 180.0, 10000, 10000);
		Assert.True(b.CrossesAntimeridian);
		Assert.True(b.ContainsPoint(0.0, 179.99));
		Assert.True(b.ContainsPoint(0.0, -179.99));
		Assert.False(b.ContainsPoint(0.0, 0.0));
		GeoBox p = GeoBox.Around(89.99, 10.0, 10000, 10000);
		Assert.True(p.IsGlobalWidth);
		Assert.Equal(90.0, p.North, 9);
		Assert.Equal(2, b.Parts().Count);
		Assert.True(b.Intersects(new GeoBox(179.99, -1, 180, 1)));
		Assert.True(b.Intersects(new GeoBox(-180, -1, -179.99, 1)));
		Assert.False(b.Intersects(new GeoBox(10, -1, 11, 1)));
	}
}
