using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.IO;
using Terra.Tests.FixG;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>The command line on a JPEG 2000 delivery: terra ingest, terra audit and terra build, and the proof that the same terrain stored as JPEG 2000 and as GeoTIFF builds to the same solid.</summary>
[Collection("WorkingFolder")]
public sealed class Jp2EndToEndTests
{
	private const string Job = "{\"Sources\":[{\"Path\":\"Lidar_Elevation_2013to2021.jp2\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":127091,\"YMin\":4750330,\"XMax\":127131,\"YMax\":4750350},\"Surface\":{\"Mode\":\"ExactGrid\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true,\"Style\":{\"ContourInterval\":0}}";

	private static string Prepare()
	{
		string d = CliHarness.NewFolder("jp2");
		Jp2Fixtures.CopyDir(Path.Combine(Jp2Fixtures.Dir, "massgis_like"), d);
		File.Delete(Path.Combine(d, "expected_sha256.txt"));
		File.Delete(Path.Combine(d, "expected_window_1020_0_80x40.bin"));
		File.WriteAllText(Path.Combine(d, "job.terrajob"), Job);
		return d;
	}

	[Fact]
	public void TerraIngestSaysWhatTheRasterIsAndWhatEachSidecarIsFor()
	{
		string d = Prepare();
		try
		{
			var r = CliHarness.Run(d, "ingest", ".");
			Assert.Equal(0, r.Code);
			Assert.Contains("Elevation  Lidar_Elevation_2013to2021.jp2", r.Out);
			Assert.Contains("JPEG 2000 raster, 1,400 x 900 cells, 1 band 16-bit signed, cell 0.5", r.Out);
			Assert.Contains("CRS EPSG:26919", r.Out);
			Assert.Contains("sidecar of Lidar_Elevation_2013to2021.jp2 (value attribute table: read to tell heights from classes)", r.Out);
			Assert.Contains("sidecar of Lidar_Elevation_2013to2021.jp2 (layer file (display style): a display style, not read)", r.Out);
			Assert.DoesNotContain("Files that will not be used", r.Out);
			Assert.Contains("elevation grids 1", r.Out);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TerraAuditReportsTheJpeg2000FactsTheNoDataTheUnitAndTheWholeMetreSteps()
	{
		string d = Prepare();
		try
		{
			var r = CliHarness.Run(d, "audit", "Lidar_Elevation_2013to2021.jp2");
			Assert.Equal(0, r.Code);
			Assert.Matches("J-01\\s+INFO\\s+JPEG 2000 raster: Lidar_Elevation_2013to2021.jp2: JPEG 2000 raster, 1,400 x 900 cells, 1 band 16-bit signed", r.Out);
			Assert.Matches("J-03\\s+INFO\\s+JPEG 2000 no-data: .*no-data value 1099 stated by", r.Out);
			Assert.Matches("J-04\\s+INFO\\s+JPEG 2000 height unit: .*heights are in metres", r.Out);
			Assert.Matches("J-06\\s+WARN\\s+Heights in whole units: .*Heights are stored as whole metres: the terrain will have 1 m steps\\. For a smooth site model use the original LiDAR point cloud or a floating-point DEM \\(for example USGS 3DEP 1 m\\)\\.", r.Out);
			Assert.Matches("J-08\\s+INFO\\s+Files that go with Lidar_Elevation_2013to2021.jp2", r.Out);
			Assert.Matches("A-02\\s+INFO\\s+CRS: .*EPSG:26919", r.Out);
			Assert.Matches("A-03\\s+PASS\\s+Vertical datum identified: EPSG:5703", r.Out);
			Assert.Matches("A-04\\s+PASS\\s+Grid step equal across tiles: 0\\.500 m", r.Out);
			Assert.DoesNotContain("BLOCK", r.Out);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TerraBuildOfAFewMetresOfAJpeg2000RasterGivesAVerifiedSolidFromTheNodesOfTheFile()
	{
		string d = Prepare();
		try
		{
			var r = CliHarness.Run(d, "build", "job.terrajob", "--out", "out");
			Assert.Equal(0, r.Code);
			Assert.Contains("VERIFIED", r.Out);
			Assert.Contains("vertices 3,200", r.Out);
			Assert.Contains("max |dz| 0 m", r.Out);
			Assert.Contains("AC-1 PASS  3,200 vertices on source nodes", r.Out);
			Assert.Contains("AC-6 PASS  closed=True manifold=True", r.Out);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheSameTerrainStoredAsJpeg2000AndAsGeoTiffBuildsToTheSameGeometryHash()
	{
		string d = Prepare();
		try
		{
			string hashJp2 = Hash(CliHarness.Run(d, "build", "job.terrajob", "--out", "out-jp2").Out);
			// the whole raster as a GeoTIFF of the same nodes (float, nodata -9999)
			string tif = Path.Combine(d, "same.tif");
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				GeoTiffWriter.Write(tif, s, s.Info.Full, true);
			}
			Directory.CreateDirectory(Path.Combine(d, "tifonly"));
			File.Move(tif, Path.Combine(d, "tifonly", "same.tif"));
			File.WriteAllText(Path.Combine(d, "job-tif.terrajob"), Job.Replace("Lidar_Elevation_2013to2021.jp2", "tifonly/same.tif"));
			var rt = CliHarness.Run(d, "build", "job-tif.terrajob", "--out", "out-tif");
			Assert.Equal(0, rt.Code);
			Assert.Contains("VERIFIED", rt.Out);
			Assert.Equal(hashJp2, Hash(rt.Out));
		}
		finally { Directory.Delete(d, true); }
	}

	private static string Hash(string output)
	{
		Match m = Regex.Match(output, "VERIFIED:?\\s+vertices [\\d,]+\\s+faces [\\d,]+\\s+max \\|dz\\| [^\\s]+ m\\s+hash ([0-9a-f]{16})");
		Assert.True(m.Success, "the build output has a geometry hash: " + output);
		return m.Groups[1].Value;
	}

	[Fact]
	public void ARasterOfClassesGivesABlockNotATerrain()
	{
		string d = CliHarness.NewFolder("jp2cls");
		try
		{
			File.Copy(Path.Combine(Jp2Fixtures.Dir, "formats", "classes_plain.jp2"), Path.Combine(d, "dem_classes.jp2"));
			File.WriteAllText(Path.Combine(d, "job.terrajob"), "{\"Sources\":[{\"Path\":\"dem_classes.jp2\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":136510,\"YMin\":456900,\"XMax\":136530,\"YMax\":456920},\"Surface\":{\"Mode\":\"ExactGrid\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true,\"Style\":{\"ContourInterval\":0}}");
			var r = CliHarness.Run(d, "build", "job.terrajob", "--out", "out");
			Assert.NotEqual(0, r.Code);
			Assert.Contains("This raster looks like classes, not heights", r.Out + r.Err);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ARasterThatDoesNotTouchTheAreaIsLeftOutAndTheBuildIsTheSame()
	{
		string d = Prepare();
		try
		{
			// a second raster of the same coordinate system 150 km away: the area is on the first one only
			File.Copy(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), Path.Combine(d, "far.jp2"));
			File.WriteAllText(Path.Combine(d, "far.j2w"), "0.5\n0\n0\n-0.5\n300000.25\n4900000.25\n");
			File.WriteAllText(Path.Combine(d, "far.prj"), "PROJCS[\"NAD83 / UTM zone 19N\",GEOGCS[\"NAD83\"],AUTHORITY[\"EPSG\",\"26919\"]]");
			File.WriteAllText(Path.Combine(d, "job2.terrajob"), Job.Replace("{\"Path\":\"Lidar_Elevation_2013to2021.jp2\"}", "{\"Path\":\"Lidar_Elevation_2013to2021.jp2\"},{\"Path\":\"far.jp2\"}"));
			var one = CliHarness.Run(d, "build", "job.terrajob", "--out", "out1");
			var two = CliHarness.Run(d, "build", "job2.terrajob", "--out", "out2");
			Assert.Contains("VERIFIED", two.Out);
			Assert.Equal(Hash(one.Out), Hash(two.Out));
		}
		finally { Directory.Delete(d, true); }
	}
}
