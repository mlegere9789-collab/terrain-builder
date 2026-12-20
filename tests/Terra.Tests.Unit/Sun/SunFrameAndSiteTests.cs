using System;
using System.Linq;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunFrameAndSiteTests
{
	[Theory]
	[InlineData(0.0, 0.0, 1.0)]
	[InlineData(0.0, 90.0, 0.0)]
	[InlineData(0.0, 180.0, -1.0)]
	[InlineData(0.0, 270.0, 0.0)]
	public void DirectionsOfTheCompassWhenModelYIsNorth(double north, double az, double dy)
	{
		var f = new SunFrame(north);
		Vec3 d = f.Direction(az, 0.0);
		Assert.Equal(dy, d.Y, 9);
		Assert.Equal(Math.Sin(az * Math.PI / 180.0), d.X, 9);
		Assert.Equal(0.0, d.Z, 9);
	}

	[Fact]
	public void NorthAngleIsCounterClockwiseFromModelY()
	{
		var f = new SunFrame(90.0); // true north points to model -X
		Assert.Equal(-1.0, f.North.X, 9);
		Assert.Equal(0.0, f.North.Y, 9);
		Assert.Equal(0.0, f.East.X, 9);
		Assert.Equal(1.0, f.East.Y, 9);
		Assert.Equal(180.0, new SunFrame(90.0).RhinoNorthDegrees, 9); // Rhino measures north from +X: -X is 180
		Assert.Equal(90.0, new SunFrame(0).RhinoNorthDegrees, 9);
		Assert.Equal(0.0, new SunFrame(-90.0).RhinoNorthDegrees, 9);
		Assert.Equal(-170.0, new SunFrame(190.0).NorthAngleDeg, 9);
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(33.3, 12.5)]
	[InlineData(-120, 80)]
	[InlineData(179, -5)]
	[InlineData(250, 45)]
	public void SkyAnglesRoundTripThroughModelVectors(double north, double az)
	{
		var f = new SunFrame(north);
		foreach (double el in new[] { -20.0, 0.0, 7.5, 45.0, 89.0 })
		{
			Vec3 d = f.Direction(az, el);
			Assert.Equal(1.0, d.Length, 9);
			f.ToSky(d, out double a, out double e);
			Assert.Equal(el, e, 7);
			Assert.True(Math.Abs(SpaTests.AngleDiff(a, az)) < 1e-6 || Math.Abs(el) > 88.99, $"az {a} vs {az}");
		}
	}

	[Fact]
	public void ModelNorthVectorGivesTheFrameAndMatchesRhinoAnchorConvention()
	{
		// the Earth anchor of a Terrain Builder model: ModelNorth = (-sin t, cos t) with t = rotation + convergence
		foreach (double t in new[] { 0.0, 3.2, -17.0, 90.0, 135.0, -179.0 })
		{
			double r = t * Math.PI / 180.0;
			var f = SunFrame.FromModelNorth(-Math.Sin(r), Math.Cos(r));
			Assert.Equal(t, f.NorthAngleDeg, 7);
			Assert.Equal(-Math.Sin(r), f.North.X, 9);
			Assert.Equal(Math.Cos(r), f.North.Y, 9);
		}
		Assert.Equal(0.0, SunFrame.FromModelNorth(0, 0).NorthAngleDeg);
		Assert.Equal(7.0, SunFrame.FromGrid(4.0, 3.0).NorthAngleDeg, 9);
	}

	[Fact]
	public void GridConvergenceOfLambert93AtMentonMatchesTheDocumentedValue()
	{
		// docs/recovered_1.0.0: about +3.2 degrees at Menton in Lambert-93
		double conv = Terra.Geodesy.ModelCrs.GridConvergenceDeg("EPSG:2154", 1043000, 6296000);
		Assert.InRange(conv, 3.0, 3.4);
		SunFrame f = SunFrame.FromCrs("EPSG:2154", 1043000, 6296000, 0.0);
		Assert.Equal(conv, f.NorthAngleDeg, 9);
		// at the central meridian (3 E) the convergence vanishes
		Assert.Equal(0.0, Terra.Geodesy.ModelCrs.GridConvergenceDeg("EPSG:2154", 700000, 6600000), 6);
		// a model turned 20 degrees counter-clockwise has its north 20 + convergence from +Y
		Assert.Equal(20.0 + conv, SunFrame.FromCrs("EPSG:2154", 1043000, 6296000, 20.0).NorthAngleDeg, 9);
	}

	[Fact]
	public void ConvergenceMovesTheSunInTheModelBySameAngle()
	{
		var o = new Observer(43.78, 7.5);
		ZoneInfo z = TimeZoneDb.Find("Europe/Paris");
		SunPosition p = Solar.AtLocal(o, z, new DateTime(2026, 6, 21, 15, 0, 0));
		Vec3 a = new SunFrame(0).SunDirection(p), b = new SunFrame(10).SunDirection(p);
		double angle = Math.Atan2(b.Y, b.X) - Math.Atan2(a.Y, a.X);
		Assert.Equal(10.0, angle * 180.0 / Math.PI, 6);
		Assert.Equal(a.Z, b.Z, 12);
	}

	private static SiteInputs Manual(double lat, double lon, string zone = "")
	{
		return new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = lat, Longitude = lon, TimeZone = zone } };
	}

	[Theory]
	[InlineData(46.95, 7.45, "Europe/Zurich")]
	[InlineData(52.09, 5.12, "Europe/Amsterdam")]
	[InlineData(-33.05, -71.6, "America/Santiago")]
	[InlineData(-1.29, 36.82, "Africa/Nairobi")]
	[InlineData(35.01, 135.77, "Asia/Tokyo")]
	public void ManualPlaceResolvesTheZoneOfAnyCityInTheWorld(double lat, double lon, string zone)
	{
		SunSite s = SunSiteResolver.Resolve(Manual(lat, lon));
		Assert.True(s.Ok);
		Assert.Equal(zone, s.Zone.Id);
		Assert.Equal(SiteSource.Settings, s.PlaceSource);
		Assert.Equal(SiteSource.Nearest, s.ZoneSource);
		Assert.DoesNotContain(s.Messages, m => m.Code == "W1100");
		Assert.Equal(SiteSource.Assumed, s.NorthSource);
		Assert.Contains(s.Messages, m => m.Code == "W1106");
	}

	[Fact]
	public void NamedZoneAndManualNorthWin()
	{
		var i = Manual(46.95, 7.45, "Asia/Tokyo");
		i.Options.NorthMode = SunNorthMode.Manual;
		i.Options.NorthAngleDeg = 25;
		SunSite s = SunSiteResolver.Resolve(i);
		Assert.Equal("Asia/Tokyo", s.Zone.Id);
		Assert.Equal(SiteSource.Settings, s.ZoneSource);
		Assert.Equal(25.0, s.Frame.NorthAngleDeg, 9);
		Assert.Equal(SiteSource.Settings, s.NorthSource);
		Assert.DoesNotContain(s.Messages, m => m.Code == "W1106");
	}

	[Fact]
	public void AnchorOfTheRhinoFileIsUsedInAutoMode()
	{
		var i = new SiteInputs
		{
			Options = new SunOptions(),
			AnchorSet = true,
			AnchorLatitude = -33.05,
			AnchorLongitude = -71.6,
			AnchorElevationM = 40,
			AnchorNorthX = -Math.Sin(12.0 * Math.PI / 180.0),
			AnchorNorthY = Math.Cos(12.0 * Math.PI / 180.0),
		};
		SunSite s = SunSiteResolver.Resolve(i);
		Assert.True(s.Ok);
		Assert.Equal(SiteSource.EarthAnchor, s.PlaceSource);
		Assert.Equal(-33.05, s.Observer.Latitude);
		Assert.Equal(40.0, s.Observer.ElevationM);
		Assert.Equal(12.0, s.Frame.NorthAngleDeg, 7);
		Assert.Equal(SiteSource.EarthAnchor, s.NorthSource);
		Assert.Equal("America/Santiago", s.Zone.Id);
		// the manual place overrides the anchor
		i.Options.PlaceMode = SunPlaceMode.Manual;
		i.Options.Latitude = 52.09;
		i.Options.Longitude = 5.12;
		Assert.Equal("Europe/Amsterdam", SunSiteResolver.Resolve(i).Zone.Id);
	}

	[Fact]
	public void TerrainBuilderStampGivesPlaceAndNorthWhenThereIsNoAnchor()
	{
		var i = new SiteInputs { Options = new SunOptions(), HasStamp = true, StampCrs = "EPSG:2154", StampOriginX = 1043000, StampOriginY = 6296000, StampRotationDeg = 0 };
		SunSite s = SunSiteResolver.Resolve(i);
		Assert.True(s.Ok);
		Assert.Equal(SiteSource.TerrainModel, s.PlaceSource);
		Assert.InRange(s.Observer.Latitude, 43.5, 44.0); // the Menton region of the French Riviera
		Assert.InRange(s.Observer.Longitude, 6.9, 7.8);
		Assert.InRange(s.Frame.NorthAngleDeg, 3.0, 3.4);
		Assert.Equal(SiteSource.TerrainModel, s.NorthSource);
	}

	[Fact]
	public void UnknownPlaceIsABlockingMessageNotACountryDefault()
	{
		SunSite s = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions() });
		Assert.False(s.Ok);
		Assert.Equal("E1104", s.Error.Code);
		Assert.Equal("E1104", SunSiteResolver.Resolve(Manual(95, 0)).Error.Code);
		Assert.Equal("E1104", SunSiteResolver.Resolve(Manual(0, 200)).Error.Code);
		Assert.Equal("E1104", SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions(), HasStamp = true, StampCrs = "EPSG:99999999", StampOriginX = 1, StampOriginY = 1 }).Error.Code);
	}

	[Fact]
	public void BadZoneNameFallsBackToTheNearestAndSaysSo()
	{
		SunSite s = SunSiteResolver.Resolve(Manual(46.95, 7.45, "Mars/Olympus"));
		Assert.True(s.Ok);
		Assert.Equal("Europe/Zurich", s.Zone.Id);
		Assert.Contains(s.Messages, m => m.Code == "W1100");
	}

	[Fact]
	public void OpenSeaUsesTheLongitudeAndWarns()
	{
		SunSite s = SunSiteResolver.Resolve(Manual(-45.0, -120.0));
		Assert.True(s.Ok);
		Assert.Equal(SiteSource.Longitude, s.ZoneSource);
		Assert.Contains(s.Messages, m => m.Code == "W1101");
		Assert.Equal(-8 * 3600, s.Zone.OffsetAt(0));
	}

	[Fact]
	public void DocumentZoneIsUsedWhenTheSettingIsEmpty()
	{
		var i = Manual(46.95, 7.45);
		i.DocumentTimeZone = "Europe/Rome";
		SunSite s = SunSiteResolver.Resolve(i);
		Assert.Equal("Europe/Rome", s.Zone.Id);
		Assert.Equal(SiteSource.Document, s.ZoneSource);
	}

	[Fact]
	public void PolesAndTheAntimeridianAreValidPlaces()
	{
		foreach (var p in new[] { (90.0, 0.0), (-90.0, 0.0), (0.0, 180.0), (0.0, -180.0), (-77.85, 166.67), (89.99, -179.99) })
		{
			SunSite s = SunSiteResolver.Resolve(Manual(p.Item1, p.Item2));
			Assert.True(s.Ok, p.ToString());
			SunPosition pos = Solar.AtLocal(s.Observer, s.Zone, new DateTime(2026, 6, 21, 12, 0, 0));
			Assert.InRange(pos.Elevation, -90.0, 90.0);
			Assert.InRange(pos.Azimuth, 0.0, 360.0);
		}
	}
}
