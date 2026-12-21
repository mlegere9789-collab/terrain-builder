using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>G-03 (fix agent O): the world geoid EGM96 comes with Terra, so ellipsoidal and orthometric heights convert for any place; the place chooses between it and a national grid.</summary>
[Collection("Localization")]
public sealed class WorldGeoidTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static List<(string Label, double Lon, double Lat, double N)> Reference()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "world_geoid_proj_reference.csv");
		var rows = new List<(string, double, double, double)>();
		foreach (string line in File.ReadAllLines(path))
		{
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("label,", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			string[] f = line.Split(',');
			rows.Add((f[0], double.Parse(f[1], Inv), double.Parse(f[2], Inv), double.Parse(f[3], Inv)));
		}
		return rows;
	}

	[Fact]
	public void TheEmbeddedWorldGridAgreesWithProjAtNinetyThreePointsWorldwideIncludingPolesAntimeridianAndOcean()
	{
		var rows = Reference();
		Assert.True(rows.Count >= 90, "points: " + rows.Count);
		IHeightModel world = HeightModels.World;
		Assert.Equal("EPSG:5773", world.VerticalCrsId);
		double worst = 0.0;
		foreach (var r in rows)
		{
			Assert.True(world.TryGetSeparation(r.Lon, r.Lat, out double n), r.Label + " refused");
			worst = Math.Max(worst, Math.Abs(n - r.N));
		}
		Assert.True(worst < 0.001, "largest difference to PROJ: " + worst.ToString("0.000000", Inv) + " m");
		Assert.Contains(rows, r => r.Lat == 90.0) ;
		Assert.Contains(rows, r => r.Lat == -90.0);
		Assert.Contains(rows, r => Math.Abs(r.Lon) == 180.0);
		Assert.True(rows.Count(r => r.Label.StartsWith("random", StringComparison.Ordinal)) >= 50);
	}

	[Fact]
	public void TheWorldGridGivesTheValuesNgaPublishesForTheEgm96Anchors()
	{
		IHeightModel world = HeightModels.World;
		world.TryGetSeparation(0, 90, out double northPole);
		world.TryGetSeparation(0, -90, out double southPole);
		world.TryGetSeparation(0, 0, out double origin);
		Assert.Equal(13.606, northPole, 2);
		Assert.Equal(-29.534, southPole, 2);
		Assert.Equal(17.16, origin, 2);
		// the pole is one point: every longitude gives the same value
		foreach (double lon in new[] { -180.0, -90.0, 45.0, 179.9 })
		{
			world.TryGetSeparation(lon, 90, out double n);
			Assert.Equal(northPole, n, 6);
		}
	}

	[Fact]
	public void TheWorldGridWrapsAtTheAntimeridianInsteadOfRefusingTheLastQuarterDegree()
	{
		HeightGrid world = (HeightGrid)HeightModels.World;
		Assert.True(world.WrapsLongitude);
		foreach (double lat in new[] { -60.0, -17.0, 0.0, 38.0, 65.0 })
		{
			Assert.True(world.TryGetSeparation(179.9, lat, out double west));
			Assert.True(world.TryGetSeparation(179.99, lat, out double nearEdge));
			Assert.True(world.TryGetSeparation(180.0, lat, out double edge));
			Assert.True(world.TryGetSeparation(-180.0, lat, out double edgeEast));
			Assert.True(world.TryGetSeparation(-179.99, lat, out double east));
			Assert.Equal(edge, edgeEast, 9);
			// continuous across the line (a quarter degree is about 28 km; the geoid changes by well under a metre per 0.01 degree)
			Assert.True(Math.Abs(nearEdge - edge) < 0.05, lat + ": " + nearEdge + " vs " + edge);
			Assert.True(Math.Abs(east - edge) < 0.05, lat + ": " + east + " vs " + edge);
			// longitudes outside -180..180 are the same places
			Assert.True(world.TryGetSeparation(190.0, lat, out double a));
			Assert.True(world.TryGetSeparation(-170.0, lat, out double b));
			Assert.Equal(b, a, 9);
			Assert.True(world.TryGetSeparation(-360.0 + 10.0, lat, out double c));
			Assert.Equal(world.TryGetSeparation(10.0, lat, out double d) ? d : double.NaN, c, 9);
		}
		Assert.False(world.TryGetSeparation(0, 90.5, out _));
		Assert.False(world.TryGetSeparation(0, double.NaN, out _));
	}

	[Theory]
	[InlineData(2.35, 48.85, "EPSG:5720", "RAF20")]        // Paris
	[InlineData(3.06, 50.63, "EPSG:5720", "RAF20")]        // Lille
	[InlineData(-1.55, 47.22, "EPSG:5720", "RAF20")]       // Nantes
	[InlineData(8.74, 41.92, "EPSG:5721", "RAC23")]        // Ajaccio, Corsica
	[InlineData(4.35, 50.85, "EPSG:5773", "EGM96")]        // Brussels (the neighbour is not France)
	[InlineData(-3.70, 40.42, "EPSG:5773", "EGM96")]       // Madrid
	[InlineData(-71.62, -33.05, "EPSG:5773", "EGM96")]     // Valparaiso
	[InlineData(135.77, 35.01, "EPSG:5773", "EGM96")]      // Kyoto
	[InlineData(36.82, -1.29, "EPSG:5773", "EGM96")]       // Nairobi
	[InlineData(-61.5, 16.2, "EPSG:5773", "EGM96")]        // Guadeloupe (overseas: no national grid ships for it)
	[InlineData(-30.0, 20.0, "EPSG:5773", "EGM96")]        // open ocean
	[InlineData(0.0, 90.0, "EPSG:5773", "EGM96")]          // pole
	public void ThePlaceChoosesTheModelAndNothingIsADefault(double lon, double lat, string vertical, string name)
	{
		IHeightModel m = HeightModels.ForPlace(lon, lat);
		Assert.Equal(vertical, m.VerticalCrsId);
		Assert.Equal(name, m.Name);
		Assert.True(m.TryGetSeparation(lon, lat, out double n));
		Assert.InRange(n, -110.0, 90.0);
	}

	[Fact]
	public void AFrenchLocalGridAndTheWorldGridAgreeWithinTheWorldModelAccuracyOverFrance()
	{
		IHeightModel raf = HeightModels.Find("EPSG:5720");
		IHeightModel world = HeightModels.World;
		double worst = 0.0;
		foreach ((double lon, double lat) in new[] { (2.35, 48.85), (-1.55, 47.22), (5.37, 43.3), (7.75, 48.58), (-4.49, 48.39), (1.44, 43.6), (3.88, 43.61), (6.03, 45.19) })
		{
			Assert.True(raf.TryGetSeparation(lon, lat, out double a));
			Assert.True(world.TryGetSeparation(lon, lat, out double b));
			worst = Math.Max(worst, Math.Abs(a - b));
		}
		// the national quasi-geoid and the EGM96 geoid differ by up to about a metre over France (1.2 m at the worst of these points): that is what "about 0.5 to 1 m" covers, and why the local grid is kept
		Assert.True(worst < 1.5, "difference " + worst.ToString("0.00", Inv));
		Assert.True(worst > 0.01, "identical values would mean one of them is not what it says");
	}

	private static ArraySource Heights(string crs, string vertical, double x0, double y0)
	{
		GridInfo info = new GridInfo(x0, y0 + 20.0, 2.0, -2.0, 11, 11, -9999f, crs, vertical);
		return new ArraySource(info, Enumerable.Repeat(100f, 11 * 11).ToArray());
	}

	[Theory]
	[InlineData("EPSG:32719", 360000.0, 6340000.0, -71.6, -33.05)]   // Valparaiso (UTM 19 south)
	[InlineData("EPSG:32735", 420000.0, 7210000.0, 26.2, -28.1)]     // inland southern Africa (UTM 35 south)
	[InlineData("EPSG:32631", 600000.0, 5750000.0, 4.5, 51.9)]       // the Netherlands (UTM 31 north)
	[InlineData("EPSG:32654", 560000.0, 3880000.0, 135.0, 35.0)]     // Kyoto (UTM 54 north)
	public void HeightsWithNoStatedSystemAreConvertedWithTheWorldGeoidAnywhere(string crs, double x0, double y0, double lon, double lat)
	{
		var o = new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69 };
		HeightHandling.Applied applied = HeightHandling.Apply(o, Heights(crs, "", x0, y0), Aoi.Rect(x0 + 4, y0 + 4, x0 + 16, y0 + 16));
		Assert.Contains("EGM96", applied.Description);
		Assert.DoesNotContain("IGN", applied.Description);
		Assert.Equal("EPSG:5773", applied.Source.Info.Vertical);
		float[] node = new float[1];
		applied.Source.Read(new GridWindow(5, 5, 1, 1), node);
		(double lo, double la) = ModelCrs.ToLonLat(crs, x0 + 10.0, y0 + 10.0);
		Assert.True(HeightModels.World.TryGetSeparation(lo, la, out double n));
		Assert.Equal(100.0 - n, node[0], 2);
		Assert.InRange(Math.Abs(n), 0.0, 110.0);
		// and back: altitudes stated as EGM96 heights become ellipsoidal ones with the same model
		HeightHandling.Applied back = HeightHandling.Apply(new HeightOptions { Mode = HeightMode.Ign69ToEllipsoidal }, Heights(crs, "EPSG:5773", x0, y0), Aoi.Rect(x0 + 4, y0 + 4, x0 + 16, y0 + 16));
		float[] up = new float[1];
		back.Source.Read(new GridWindow(5, 5, 1, 1), up);
		Assert.Equal(100.0 + n, up[0], 2);
	}

	[Fact]
	public void FrenchHeightsWithNoStatedSystemStillUseTheNationalGridBecauseThePlaceIsFrance()
	{
		var o = new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69 };
		// Lambert-93 coordinates of central Paris: RAF20 is chosen by the place
		HeightHandling.Applied applied = HeightHandling.Apply(o, Heights("EPSG:2154", "", 652000.0, 6862000.0), Aoi.Rect(652004, 6862004, 652016, 6862016));
		Assert.Contains("RAF20", applied.Description);
		Assert.Equal("EPSG:5720", applied.Source.Info.Vertical);
	}

	[Fact]
	public void ANationalHeightSystemWithNoGridIsRefusedByNameAndNeverReplacedByTheWorldModelSilently()
	{
		HeightModels.Clear();
		try
		{
			var ex = Assert.Throws<TerraException>(() => HeightHandling.Apply(new HeightOptions { Mode = HeightMode.Ign69ToEllipsoidal }, Heights("EPSG:32719", "EPSG:5703", 360000.0, 6340000.0), Aoi.Rect(360004, 6340004, 360016, 6340016)));
			Assert.Equal("E342", ex.Msg.Code);
			Assert.Contains("EPSG:5703", ex.Msg.Evidence);
			Assert.Contains("EPSG:5773", ex.Msg.Evidence);
		}
		finally { HeightModels.Clear(); }
	}

	[Fact]
	public void TheHeightCommandUsesThePlaceInBothLanguagesAndTheWorldAccuracyIsStatedHonestly()
	{
		(int c1, string o1, string e1) = global::Terra.Tests.FixF.TestKit.RunTerra("height", "-71.62", "-33.05", "100");
		Assert.True(c1 == 0, o1 + e1);
		Assert.Contains("EPSG:5773", o1);
		Assert.Contains("EGM96", o1);
		Assert.Contains("0.5 to 1 m", o1);
		Assert.DoesNotContain("RAF20", o1);
		Assert.Contains("zeta (EGM96) = 20.9", o1);
		(int c2, string o2, _) = global::Terra.Tests.FixF.TestKit.RunTerra(true, "height", "135.77", "35.01", "100");
		Assert.Equal(0, c2);
		Assert.Contains("EGM96", o2);
		Assert.Contains("0,5 à 1 m", o2);
		(int c3, string o3, _) = global::Terra.Tests.FixF.TestKit.RunTerra("height", "2.35", "48.85", "100");
		Assert.Equal(0, c3);
		Assert.Contains("RAF20", o3);
		// the antimeridian and the pole work from the command line
		Assert.Equal(0, global::Terra.Tests.FixF.TestKit.RunTerra("height", "179.95", "-17", "10").Item1);
		Assert.Equal(0, global::Terra.Tests.FixF.TestKit.RunTerra("height", "0", "-90", "10").Item1);
	}

	[Fact]
	public void TheDatumNotesWithoutArgumentsNameNoCountryAndWithAPlaceNameThatPlacesModel()
	{
		(int c, string o, string e) = global::Terra.Tests.FixF.TestKit.RunTerra("datumnotes");
		Assert.True(c == 0, o + e);
		foreach (string word in new[] { "France", "IGN", "Lambert", "RAF20", "2154" })
		{
			Assert.DoesNotContain(word, o);
		}
		(int c2, string o2, _) = global::Terra.Tests.FixF.TestKit.RunTerra(true, "datumnotes");
		Assert.Equal(0, c2);
		foreach (string word in new[] { "France", "IGN", "Lambert", "RAF20", "2154" })
		{
			Assert.DoesNotContain(word, o2);
		}
		(int c3, string o3, _) = global::Terra.Tests.FixF.TestKit.RunTerra("datumnotes", "--lon", "-71.62", "--lat", "-33.05");
		Assert.Equal(0, c3);
		Assert.Contains("EGM96", o3);
		Assert.Contains("0.5 to 1 m", o3);
		Assert.DoesNotContain("IGN", o3);
		(int c4, string o4, _) = global::Terra.Tests.FixF.TestKit.RunTerra("datumnotes", "--lon", "2.35", "--lat", "48.85");
		Assert.Equal(0, c4);
		Assert.Contains("RAF20", o4);
		Assert.Contains("IGN69", o4);
	}

	[Fact]
	public void TheWorldGridIsTheNgaFileOfThePublicDomainAndItsHashIsRecorded()
	{
		string path = Path.Combine(KTestRoot(), "src", "Terra.Geodesy", "world_nga_EGM96_15.tif");
		string sha = BitConverter.ToString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
		Assert.Equal("db493027562c9b004d7220fa881f5603adada4e1c5029b933fa7de4547b0e78d", sha);
		foreach (string doc in new[] { "docs/THIRD-PARTY-NOTICES.md", "docs/PROVENANCE.md", "docs/HEIGHT_GRIDS.md" })
		{
			string text = File.ReadAllText(Path.Combine(KTestRoot(), doc.Replace('/', Path.DirectorySeparatorChar)));
			Assert.Contains("EGM96", text);
			Assert.Contains(sha, text);
		}
		Assert.Contains("Public Domain", File.ReadAllText(Path.Combine(KTestRoot(), "docs", "THIRD-PARTY-NOTICES.md")));
		// the accuracy is stated as it is
		string grids = File.ReadAllText(Path.Combine(KTestRoot(), "docs", "HEIGHT_GRIDS.md"));
		Assert.Contains("0.5 to 1 m", grids);
		Assert.DoesNotContain("No world geoid (EGM2008, EGM96) is bundled", grids);
	}

	private static string KTestRoot() => global::Terra.Tests.Ux.RepoRoot.Path;
}
