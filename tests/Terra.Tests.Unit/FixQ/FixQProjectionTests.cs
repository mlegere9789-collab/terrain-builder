using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixQ;

/// <summary>
/// Fix round Q, finding 1: the 26 EPSG projected CRS that Terra reported as "valid, not implemented yet" (docs/CRS_NOT_IMPLEMENTED.md of round O) are implemented: Azimuthal
/// Equidistant (7, Equi7), Guam Projection (1), Modified Azimuthal Equidistant (1), Krovak Modified (4), New Zealand Map Grid (1), Laborde Oblique Mercator (2), Hyperbolic
/// Cassini-Soldner (1), Local Orthographic (1), Bonne (South Orientated) (2), Polar Stereographic variant C (2), Lambert Conic Near-Conformal (1), Tunisia Mining Grid (1) and
/// Transverse Mercator Zoned Grid System (2). The reference is PROJ 9.8.1 (<c>Geodesy/Data/fixq_proj_reference.csv</c>, written by tools/CrsRef/gen_fixq_reference.py: 278 points,
/// 3 random + 4 corner points of each area of use with the seed 4242 + code, and points near the origin and far from it); where PROJ has no string for the EPSG method, the number
/// of the EPSG Guidance Note 7-2 worked example (Polar Stereographic variant C, Lambert Conic Near-Conformal) or the formula of the Guidance Note is the reference, as each test says.
/// </summary>
public sealed class FixQProjectionTests
{
	private static readonly int[] AllCodes =
	{
		27701, 27702, 27703, 27704, 27705, 27706, 27707, 3993, 3295,
		5224, 5225, 5515, 5516, 27200, 8441, 29701, 3139, 10622,
		2963, 5017, 2985, 2986, 22700, 22300, 32600, 32700
	};

	private static readonly Dictionary<int, string> MethodOf = new Dictionary<int, string>
	{
		[27701] = "aeqd", [27702] = "aeqd", [27703] = "aeqd", [27704] = "aeqd", [27705] = "aeqd", [27706] = "aeqd", [27707] = "aeqd", [3295] = "aeqd", [3993] = "aeqd",
		[5224] = "mod_krovak", [5225] = "mod_krovak", [5515] = "mod_krovak", [5516] = "mod_krovak", [27200] = "nzmg", [8441] = "labrd", [29701] = "labrd",
		[3139] = "cass", [10622] = "ortho", [2963] = "bonne_south", [5017] = "bonne_south", [2985] = "stere_c", [2986] = "stere_c",
		[22700] = "lcc_nearconformal", [22300] = "tunisia_mining", [32600] = "tmerczoned", [32700] = "tmerczoned"
	};

	[Fact]
	public void TheTwentySixCrsAreRegisteredAndNothingIsReportedAsNotImplementedAnyMore()
	{
		Assert.Equal(26, AllCodes.Length);
		foreach (int code in AllCodes)
		{
			string id = "EPSG:" + code.ToString(CultureInfo.InvariantCulture);
			Assert.True(CrsRegistry.TryGet(id, out ICrs crs), id);
			ProjectedCrs p = Assert.IsType<ProjectedCrs>(crs);
			Assert.Equal(MethodOf[code], p.Projection.Method);
			Assert.False(CrsRegistry.TryGetNotImplemented(id, out _, out _), id);
			Assert.NotNull(CrsChoices.Check(id));
			Assert.True(CrsChoices.Check(id).Acceptable, id);
		}
		Assert.Empty(CrsRegistry.NotImplementedCodes());
		foreach (string method in new[] { "aeqd", "mod_krovak", "nzmg", "labrd", "ortho", "bonne", "bonne_south", "stere_c", "lcc_nearconformal", "tunisia_mining", "tmerczoned" })
		{
			Assert.Contains(method, Projection.SupportedMethods);
		}
	}

	[Fact]
	public void TheAxisOrdersAreThoseOfTheEpsgDefinitions()
	{
		Assert.Equal("SW", ((ProjectedCrs)CrsRegistry.Get("EPSG:5017")).AxisDirections);
		Assert.Equal("SW", ((ProjectedCrs)CrsRegistry.Get("EPSG:2963")).AxisDirections);
		Assert.Equal("SW", ((ProjectedCrs)CrsRegistry.Get("EPSG:5515")).AxisDirections);
		Assert.Equal("SW", ((ProjectedCrs)CrsRegistry.Get("EPSG:5224")).AxisDirections);
		Assert.Equal("EN", ((ProjectedCrs)CrsRegistry.Get("EPSG:5516")).AxisDirections);
		Assert.Equal("NE", ((ProjectedCrs)CrsRegistry.Get("EPSG:8441")).AxisDirections);
		Assert.Equal("NE", ((ProjectedCrs)CrsRegistry.Get("EPSG:3139")).AxisDirections);
		Assert.Equal(1000.0, ((ProjectedCrs)CrsRegistry.Get("EPSG:22300")).UnitToMetre);
		Assert.Equal(0.201168, ((ProjectedCrs)CrsRegistry.Get("EPSG:3139")).UnitToMetre, 12);
	}

	private static List<(int Code, string Mode, double Lon, double Lat, double X, double Y)> Reference()
	{
		var rows = new List<(int, string, double, double, double, double)>();
		var inv = CultureInfo.InvariantCulture;
		foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "fixq_proj_reference.csv")))
		{
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("code,", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			string[] f = line.Split(',');
			rows.Add((int.Parse(f[0], inv), f[1], double.Parse(f[2], inv), double.Parse(f[3], inv), double.Parse(f[4], inv), double.Parse(f[5], inv)));
		}
		return rows;
	}

	[Fact]
	public void TheTwentyFourCrsThatProjCanComputeAgreeWithItToFiveCentimetresForwardAndBack()
	{
		var rows = Reference();
		Assert.True(rows.Count >= 270, "points: " + rows.Count);
		Assert.Equal(24, rows.Select(r => r.Code).Distinct().Count());
		var worstForward = new Dictionary<int, double>();
		var worstBack = new Dictionary<int, double>();
		foreach (var g in rows.GroupBy(r => (r.Code, r.Mode)))
		{
			string target = "EPSG:" + g.Key.Code.ToString(CultureInfo.InvariantCulture);
			string source = g.Key.Mode == "wgs84" ? "EPSG:4326" : ((ProjectedCrs)CrsRegistry.Get(target)).Base.Id;
			CrsTransformer t = CrsTransformer.Create(source, target, new TransformOptions { AllowBallpark = true });
			foreach (var r in g)
			{
				(double x, double y, double _) = t.Transform(r.Lon, r.Lat);
				double d = Math.Sqrt((x - r.X) * (x - r.X) + (y - r.Y) * (y - r.Y));
				(double lon, double lat, double _) = t.Inverse.Transform(r.X, r.Y);
				double dlon = ((lon - r.Lon) + 540.0) % 360.0 - 180.0;
				double back = Math.Sqrt(Math.Pow(dlon * 111320.0 * Math.Cos(r.Lat * Math.PI / 180.0), 2) + Math.Pow((lat - r.Lat) * 110574.0, 2));
				worstForward[g.Key.Code] = Math.Max(worstForward.TryGetValue(g.Key.Code, out double a) ? a : 0.0, d);
				worstBack[g.Key.Code] = Math.Max(worstBack.TryGetValue(g.Key.Code, out double b) ? b : 0.0, back);
			}
		}
		foreach (int code in worstForward.Keys)
		{
			Assert.True(worstForward[code] < 0.05, "EPSG:" + code + " forward differs from PROJ by " + worstForward[code].ToString("0.0000", CultureInfo.InvariantCulture) + " m");
			Assert.True(worstBack[code] < 0.05, "EPSG:" + code + " inverse differs from PROJ by " + worstBack[code].ToString("0.0000", CultureInfo.InvariantCulture) + " m");
		}
	}

	[Fact]
	public void PolarStereographicVariantCReproducesTheWorkedExampleOfGuidanceNote7Dash2()
	{
		// Petrels 1972 / Terre Adelie Polar Stereographic, point 66 36 18.82 S, 140 04 17.04 E: E 303 169.52, N 244 055.72 (EPSG GN 7-2, method 9830; the figures as reproduced by an independent implementation)
		CrsTransformer t = CrsTransformer.Create("EPSG:4636", "EPSG:2985", new TransformOptions());
		(double x, double y, double _) = t.Transform(140.07140001, -66.605227791);
		Assert.Equal(303169.52, x, 2);
		Assert.Equal(244055.72, y, 2);
		(double lon, double lat, double _) = t.Inverse.Transform(303169.52, 244055.72);
		Assert.Equal(140.07140001, lon, 7);
		Assert.Equal(-66.605227791, lat, 7);
	}

	[Fact]
	public void LambertConicNearConformalReproducesTheWorkedExampleOfGuidanceNote7Dash2()
	{
		// Deir ez Zor / Levant Zone, point 37 31 17.62 N, 34 08 11.29 E: E 15 707.96, N 623 165.96 (EPSG GN 7-2, method 9817)
		CrsTransformer t = CrsTransformer.Create("EPSG:4227", "EPSG:22700", new TransformOptions());
		(double x, double y, double _) = t.Transform(34.136469742, 37.521562493);
		Assert.Equal(15707.96, x, 2);
		Assert.Equal(623165.96, y, 2);
		(double lon, double lat, double _) = t.Inverse.Transform(15707.96, 623165.96);
		Assert.Equal(34.136469742, lon, 7);
		Assert.Equal(37.521562493, lat, 7);
	}

	private static double[] Forward(string id, double lonDeg, double latDeg)
	{
		Projection p = ((ProjectedCrs)CrsRegistry.Get(id)).Projection;
		p.Forward(lonDeg * Math.PI / 180.0, latDeg * Math.PI / 180.0, out double x, out double y);
		return new[] { x, y };
	}

	[Fact]
	public void TheGuamAndHyperbolicVariantsAreFlaggedInTheParametersOfTheirProjection()
	{
		Assert.True(((ProjectedCrs)CrsRegistry.Get("EPSG:3993")).Projection.Parameters.ContainsKey("guam"));
		Assert.False(((ProjectedCrs)CrsRegistry.Get("EPSG:3295")).Projection.Parameters.ContainsKey("guam"));
		Assert.True(((ProjectedCrs)CrsRegistry.Get("EPSG:3139")).Projection.Parameters.ContainsKey("hyperbolic"));
	}

	[Fact]
	public void TheFalseOriginsMapToTheirFalseCoordinates()
	{
		// Polar variant C: the intersection of the standard parallel and the longitude of origin is the false origin
		double[] a = Forward("EPSG:2985", 140.0, -67.0);
		Assert.Equal(300000.0, a[0], 4);
		Assert.Equal(200000.0, a[1], 4);
		// Lambert near-conformal: the natural origin
		double[] b = Forward("EPSG:22700", 37.35, 34.65);
		Assert.Equal(300000.0, b[0], 4);
		Assert.Equal(300000.0, b[1], 4);
		// Bonne: the natural origin (Portugal Bonne New has the false values 0, 0)
		double[] c = Forward("EPSG:5017", -8.131906111111, 39.666666666667);
		Assert.Equal(0.0, c[0], 3);
		Assert.Equal(0.0, c[1], 3);
		// Hyperbolic Cassini-Soldner and New Zealand Map Grid and the Equi7 zones: the origin gives the false easting and northing in metres
		double[] d = Forward("EPSG:27200", 173.0, -41.0);
		Assert.Equal(2510000.0, d[0], 4);
		Assert.Equal(6023150.0, d[1], 4);
		double[] e = Forward("EPSG:27704", 24.0, 53.0);
		Assert.Equal(5837287.82, e[0], 4);
		Assert.Equal(2121415.696, e[1], 4);
		double[] f = Forward("EPSG:3993", 144.748750705556, 13.4724663527778);
		Assert.Equal(50000.0, f[0], 4);
		Assert.Equal(50000.0, f[1], 4);
	}

	[Fact]
	public void BonneSouthOrientatedCountsSouthAndWestAndIsTheMirrorOfBonne()
	{
		// Lisbon (38.737 N, 9.143 W) is south and west of the origin (39.667 N, 8.132 W): both coordinates of the grid are positive (the axes are southing and westing)
		CrsTransformer t = CrsTransformer.Create("EPSG:4666", "EPSG:5017", new TransformOptions());
		(double south, double west, double _) = t.Transform(-9.142685, 38.736946);
		Assert.InRange(south, 100000.0, 106000.0);
		Assert.InRange(west, 85000.0, 90000.0);
		(double lon, double lat, double _) = t.Inverse.Transform(south, west);
		Assert.Equal(-9.142685, lon, 8);
		Assert.Equal(38.736946, lat, 8);
		// EPSG:2963 is the same projection with the longitudes counted from the Lisbon meridian (9 07 54.862 W): the same grid coordinates
		CrsTransformer t2 = CrsTransformer.Create("EPSG:4904", "EPSG:2963", new TransformOptions());
		(double s2, double w2, double _) = t2.Transform(-9.142685 + 9.131906111111, 38.736946);
		Assert.Equal(south, s2, 3);
		Assert.Equal(west, w2, 3);
	}

	[Fact]
	public void TheZonedTransverseMercatorPutsTheZoneNumberIntoTheMillionsOfTheEasting()
	{
		// zone 1 starts at -180: -180 to -174 is zone 1 (central meridian -177), 12 E is zone 33 (central meridian 15), 179.999 is zone 60
		Assert.Equal(1.0, Math.Floor(Forward("EPSG:32600", -180.0, 10.0)[0] / 1.0E6));
		Assert.Equal(2.0, Math.Floor(Forward("EPSG:32600", -174.0, 10.0)[0] / 1.0E6));
		Assert.Equal(33.0, Math.Floor(Forward("EPSG:32600", 12.0, 56.0)[0] / 1.0E6));
		Assert.Equal(60.0, Math.Floor(Forward("EPSG:32600", 179.999, 30.0)[0] / 1.0E6));
		// on the central meridian the easting is the false easting
		Assert.Equal(33.0 * 1.0E6 + 500000.0, Forward("EPSG:32600", 15.0, 40.0)[0], 4);
		Assert.Equal(60.0 * 1.0E6 + 500000.0, Forward("EPSG:32700", 177.0, -30.0)[0], 4);
		// the southern grid has the false northing of 10 000 000 m
		Assert.InRange(Forward("EPSG:32700", 174.0, -44.0)[1], 5.0E6, 5.2E6);
		// the inverse takes the zone from the easting
		CrsTransformer t = CrsTransformer.Create("EPSG:4326", "EPSG:32600", new TransformOptions());
		(double x, double y, double _) = t.Transform(12.0, 56.0);
		(double lon, double lat, double _) = t.Inverse.Transform(x, y);
		Assert.Equal(12.0, lon, 9);
		Assert.Equal(56.0, lat, 9);
	}

	[Fact]
	public void TheTunisiaMiningGridIsTheRectangularGridOfTheGuidanceNote()
	{
		// Guidance Note 7-2, method 9816: 0.012185 grad of longitude per kilometre of easting; per kilometre of northing 0.010015 grad of latitude north of the false origin, 0.01002 grad south of it
		const double gradToDeg = 0.9;
		double lat0 = 36.5964 * gradToDeg;
		double lon0Paris = 7.83445 * gradToDeg;
		double lon0 = lon0Paris + 2.5969213 * gradToDeg;
		double[] o = Forward("EPSG:22300", lon0, lat0);
		Assert.Equal(270000.0, o[0], 2);
		Assert.Equal(360000.0, o[1], 2);
		double[] east = Forward("EPSG:22300", lon0 + 50.0 * 0.012185 * gradToDeg, lat0);
		Assert.Equal(320000.0, east[0], 2);
		double[] north = Forward("EPSG:22300", lon0, lat0 + 100.0 * 0.010015 * gradToDeg);
		Assert.Equal(460000.0, north[1], 2);
		double[] south = Forward("EPSG:22300", lon0, lat0 - 100.0 * 0.01002 * gradToDeg);
		Assert.Equal(260000.0, south[1], 2);
		// the CRS counts kilometres
		// the geographic CRS EPSG:4816 (Carthage (Paris)) is in grads, and a transformer reads and writes the units of the CRS
		CrsTransformer t = CrsTransformer.Create("EPSG:4816", "EPSG:22300", new TransformOptions());
		(double ex, double ny, double _) = t.Transform(7.83445, 36.5964);
		Assert.Equal(270.0, ex, 5);
		Assert.Equal(360.0, ny, 5);
	}

	[Theory]
	[InlineData(15.5, 49.8)]
	[InlineData(13.4, 50.1)]
	[InlineData(17.9, 48.9)]
	public void TheModifiedKrovakIsTheKrovakWithTheFalseOriginAndTheEtrs89PolynomialCorrectionOfAtMostAFewDecimetres(double lon, double lat)
	{
		// EPSG:5514 S-JTSK / Krovak East North has no false values; EPSG:5516 S-JTSK/05 / Modified Krovak East North has 5 000 000 m on both axes, counted the way PROJ does it
		// (E = -(westing + FE), N = -(southing + FN)) and the polynomial correction of the Guidance Note (C1 to C10), a few centimetres to a few decimetres inside the Czech Republic
		double[] plain = Forward("EPSG:5514", lon, lat);
		double[] mod = Forward("EPSG:5516", lon, lat);
		Assert.True(Math.Abs(mod[0] - (plain[0] - 5000000.0)) < 0.5, "easting: " + (mod[0] - (plain[0] - 5000000.0)).ToString("0.0000", CultureInfo.InvariantCulture));
		Assert.True(Math.Abs(mod[1] - (plain[1] - 5000000.0)) < 0.5, "northing: " + (mod[1] - (plain[1] - 5000000.0)).ToString("0.0000", CultureInfo.InvariantCulture));
		Assert.True(Math.Abs(mod[0] - (plain[0] - 5000000.0)) > 1.0E-4 || Math.Abs(mod[1] - (plain[1] - 5000000.0)) > 1.0E-4, "the correction is not zero");
	}

	private static MapProjection[] CoresAt(Ellipsoid el, double lat0Deg)
	{
		double lat0 = lat0Deg * Math.PI / 180.0;
		return new MapProjection[]
		{
			new AzimuthalEquidistant(el, lat0, false),
			new LocalOrthographic(el, lat0, 25.0 * Math.PI / 180.0, 0.9999)
		};
	}

	/// <summary>The modes that no EPSG system uses (the sphere, the equator, the poles) are the ones of PROJ strings and WKT that people write: every core must give back what it was given.</summary>
	[Fact]
	public void TheAzimuthalEquidistantAndTheOrthographicRoundTripInEveryModeIncludingTheSphereTheEquatorAndThePoles()
	{
		Random rnd = new Random(7);
		int checkedPoints = 0;
		foreach (Ellipsoid el in new[] { new Ellipsoid("WGS 84", 6378137.0, 298.257223563), new Ellipsoid("International 1924", 6378388.0, 297.0), Ellipsoid.Sphere(6371000.0) })
		{
			foreach (double lat0 in new[] { 0.0, 40.0, -35.0, 89.0, 90.0, -90.0 })
			{
				foreach (MapProjection core in CoresAt(el, lat0))
				{
					for (int i = 0; i < 60; i++)
					{
						double bearing = rnd.NextDouble() * 2.0 * Math.PI;
						double dist = (0.01 + rnd.NextDouble() * 0.9) * 1.0;   // radians of arc from the centre, up to about 50 degrees
						double phi0 = lat0 * Math.PI / 180.0;
						double phi = Math.Asin(Math.Sin(phi0) * Math.Cos(dist) + Math.Cos(phi0) * Math.Sin(dist) * Math.Cos(bearing));
						double lam = Math.Atan2(Math.Sin(bearing) * Math.Sin(dist) * Math.Cos(phi0), Math.Cos(dist) - Math.Sin(phi0) * Math.Sin(phi));
						if (Math.Abs(Math.Abs(phi0) - Math.PI / 2.0) < 1E-9)
						{
							lam = rnd.NextDouble() * 2.0 * Math.PI - Math.PI;
							phi = phi0 > 0 ? Math.PI / 2.0 - dist : -Math.PI / 2.0 + dist;
						}
						core.Forward(lam, phi, out double x, out double y);
						core.Inverse(x, y, out double lam2, out double phi2);
						double dl = Math.Abs(Math.IEEERemainder(lam2 - lam, 2.0 * Math.PI)) * Math.Cos(phi);
						Assert.True(Math.Abs(phi2 - phi) < 1E-9 && dl < 1E-9, core.Method + " on " + el.Name + " at lat0 " + lat0 + ": (" + lam + ", " + phi + ") came back as (" + lam2 + ", " + phi2 + ")");
						checkedPoints++;
					}
				}
			}
		}
		Assert.True(checkedPoints >= 2000, "points checked: " + checkedPoints);
	}

	[Fact]
	public void OnASphereTheAzimuthalEquidistantDistanceFromTheCentreIsTheGreatCircleDistanceAndOnTheEllipsoidTheGeodesicOne()
	{
		Ellipsoid sphere = Ellipsoid.Sphere(6371000.0);
		AzimuthalEquidistant s = new AzimuthalEquidistant(sphere, 30.0 * Math.PI / 180.0, false);
		s.Forward(0.0, 40.0 * Math.PI / 180.0, out double sx, out double sy);
		Assert.Equal(0.0, sx, 6);
		Assert.Equal(6371000.0 * 10.0 * Math.PI / 180.0, sy, 4);
		Ellipsoid wgs = new Ellipsoid("WGS 84", 6378137.0, 298.257223563);
		AzimuthalEquidistant e = new AzimuthalEquidistant(wgs, 47.0 * Math.PI / 180.0, false);
		GeodesicSolver g = new GeodesicSolver(wgs);
		double lam = 20.0 * Math.PI / 180.0;
		double phi = 12.0 * Math.PI / 180.0;
		e.Forward(lam, phi, out double ex, out double ey);
		g.Inverse(47.0 * Math.PI / 180.0, phi, lam, out double geodesic, out _);
		Assert.Equal(geodesic, Math.Sqrt(ex * ex + ey * ey), 6);
	}

	[Fact]
	public void AWktOrAProjStringWithTheMethodGivesTheSameAnswerAsTheRegistry()
	{
		void Same(string id, string definition, double lon, double lat, double tol = 0.001)
		{
			ICrs parsed = CrsParser.Parse(definition);
			ProjectedCrs mine = Assert.IsType<ProjectedCrs>(parsed);
			double[] reg = Forward(id, lon, lat);
			mine.Projection.Forward(lon * Math.PI / 180.0, lat * Math.PI / 180.0, out double x, out double y);
			Assert.True(Math.Abs(x - reg[0]) < tol && Math.Abs(y - reg[1]) < tol, definition + " at " + lon + "," + lat + ": " + x + "," + y + " against " + reg[0] + "," + reg[1]);
		}
		Same("EPSG:27703", "+proj=aeqd +lat_0=47 +lon_0=94 +x_0=4340913.848 +y_0=4812712.923 +datum=WGS84 +units=m +no_defs", 100.0, 50.0);
		Same("EPSG:27702", "+proj=aeqd +lat_0=-90 +lon_0=0 +x_0=3714266.977 +y_0=3402016.506 +datum=WGS84 +units=m +no_defs", 20.0, -75.0);
		Same("EPSG:3993", "+proj=aeqd +guam +lat_0=13.4724663527778 +lon_0=144.748750705556 +x_0=50000 +y_0=50000 +ellps=clrk66 +units=m +no_defs", 144.7, 13.4);
		Same("EPSG:3295", "+proj=aeqd +lat_0=9.54670833333333 +lon_0=138.168744444444 +x_0=40000 +y_0=60000 +ellps=clrk66 +units=m +no_defs", 138.2, 9.6);
		Same("EPSG:27200", "+proj=nzmg +lat_0=-41 +lon_0=173 +x_0=2510000 +y_0=6023150 +ellps=intl +units=m +no_defs", 174.7, -36.8);
		Same("EPSG:8441", "+proj=labrd +lat_0=-18.9 +lon_0=46.4372291666667 +azi=18.9 +k=0.9995 +x_0=400000 +y_0=800000 +ellps=intl +units=m +no_defs", 47.5, -19.0);
		Same("EPSG:3139", "+proj=cass +hyperbolic +lat_0=-16.25 +lon_0=179.333333333333 +x_0=251727.9155424 +y_0=334519.953768 +a=6378306.3696 +b=6356571.996 +units=m +no_defs", 179.9, -16.8);
		Same("EPSG:10622", "+proj=ortho +lat_0=37.6289686531 +lon_0=-122.3939412704 +alpha=27.7928209333 +k=0.9999968 +x_0=0 +y_0=0 +ellps=GRS80 +units=m +no_defs", -122.38, 37.62);
		Same("EPSG:32600", "+proj=tmerczoned +lon_0=-180 +width=6 +k_0=0.9996 +x_0=500000 +y_0=0 +datum=WGS84 +units=m +no_defs", 12.0, 56.0);
		Same("EPSG:5516", "+proj=mod_krovak +lat_0=49.5 +lon_0=24.8333333333333 +k=0.9999 +x_0=5000000 +y_0=5000000 +ellps=bessel +units=m +no_defs", 15.5, 49.8);
		string wktHead = "PROJCS[\"x\",GEOGCS[\"g\",DATUM[\"d\",SPHEROID[\"Clarke 1880 (IGN)\",6378249.2,293.4660212936269]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],";
		Same("EPSG:22700", wktHead + "PROJECTION[\"Lambert_Conic_Near-Conformal\"],PARAMETER[\"latitude_of_origin\",34.65],PARAMETER[\"central_meridian\",37.35],PARAMETER[\"scale_factor\",0.9996256],PARAMETER[\"false_easting\",300000],PARAMETER[\"false_northing\",300000],UNIT[\"metre\",1]]", 36.0, 35.0);
		string bessel = "PROJCS[\"x\",GEOGCS[\"g\",DATUM[\"d\",SPHEROID[\"Bessel 1841\",6377397.155,299.1528128]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],";
		Same("EPSG:5017", bessel + "PROJECTION[\"Bonne_South_Orientated\"],PARAMETER[\"latitude_of_origin\",39.666666666667],PARAMETER[\"central_meridian\",-8.131906111111],PARAMETER[\"false_easting\",0],PARAMETER[\"false_northing\",0],UNIT[\"metre\",1]]", -9.0, 38.8);
		string intl = "PROJCS[\"x\",GEOGCS[\"g\",DATUM[\"d\",SPHEROID[\"International 1924\",6378388,297]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],";
		Same("EPSG:2985", intl + "PROJECTION[\"Polar_Stereographic_variant_C\"],PARAMETER[\"latitude_of_standard_parallel\",-67],PARAMETER[\"longitude_of_origin\",140],PARAMETER[\"false_easting\",300000],PARAMETER[\"false_northing\",200000],UNIT[\"metre\",1]]", 140.5, -66.6);
	}
}
