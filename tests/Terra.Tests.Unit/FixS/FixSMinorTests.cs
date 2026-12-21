using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Tests.FixK;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>QC-11 minor findings m-1, m-3 (GeoTIFF), m-6, m-7 and m-8.</summary>
[Collection("WorkingFolder")]
public sealed class FixSMinorTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	[Fact]
	public void IngestOfAFolderOfPointCloudsOnly_ExitsZero_AndANonDataFolderStillFails()
	{
		string dir = KTestKit.NewFolder("fixs-ingest");
		try
		{
			File.Copy(global::Terra.Tests.FixG.CliHarness.AutzenLas, Path.Combine(dir, "a.las"));
			var ok = KTestKit.RunTerra(dir, "ingest", "a.las");
			Assert.True(ok.Code == 0, "a valid point cloud is not 'a wrong command line':\n" + ok.Out + ok.Err);
			Assert.Contains("point cloud", ok.Out);
			File.WriteAllText(Path.Combine(dir, "note.txt"), "nothing here");
			var none = KTestKit.RunTerra(dir, "ingest", "note.txt");
			Assert.NotEqual(0, none.Code);
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void HeightModeNamesAreNeutral_OldJobFilesAndSettingsStillRead_AndNewFilesWriteTheNewNames()
	{
		Assert.Equal(new[] { "AsSupplied", "EllipsoidalToGeoid", "GeoidToEllipsoidal" }, Enum.GetNames(typeof(HeightMode)));
		foreach (string legacy in HeightModeNames.LegacyNames)
		{
			Assert.DoesNotContain(legacy, Enum.GetNames(typeof(HeightMode)));
		}
		var pairs = new[] { ("Ign69AsSupplied", HeightMode.AsSupplied), ("EllipsoidalToIgn69", HeightMode.EllipsoidalToGeoid), ("Ign69ToEllipsoidal", HeightMode.GeoidToEllipsoidal), ("AsSupplied", HeightMode.AsSupplied), ("ellipsoidal-to-orthometric", HeightMode.EllipsoidalToGeoid), ("geoidtoellipsoidal", HeightMode.GeoidToEllipsoidal) };
		foreach ((string text, HeightMode want) in pairs)
		{
			// an old job file
			Job job = Job.FromJson("{\"Height\":{\"Mode\":\"" + text + "\"}}");
			Assert.Equal(want, job.Height.Mode);
			// the same through --set
			Job set = new Job();
			Assert.True(JobOptions.TrySet(set, "Height.Mode", text, out string err), err);
			Assert.Equal(want, set.Height.Mode);
			// and written with the new name only
			string written = job.ToJson();
			Assert.Contains("\"Mode\": \"" + want + "\"", written);
			Assert.DoesNotContain("Ign69", written);
		}
		Assert.False(JobOptions.TrySet(new Job(), "Height.Mode", "NotAMode", out string bad));
		Assert.Contains("AsSupplied", bad);
		Assert.Throws<System.Text.Json.JsonException>(() => Job.FromJson("{\"Height\":{\"Mode\":\"Nonsense\"}}"));
		// the provenance record of the datum context also writes the new names
		var ctx = new DatumContext("EPSG:32631", "EPSG:5773", HeightMode.GeoidToEllipsoidal);
		string json = System.Text.Json.JsonSerializer.Serialize(ctx);
		Assert.Contains("\"GeoidToEllipsoidal\"", json);
		Assert.Equal(HeightMode.GeoidToEllipsoidal, System.Text.Json.JsonSerializer.Deserialize<DatumContext>(json.Replace("GeoidToEllipsoidal", "Ign69ToEllipsoidal")).Mode);
	}

	[Fact]
	public void TheVerticalCodeOfAGeoTiffIsTheHeightSystemInTheUnitOfTheFile()
	{
		Assert.Equal(5703, GeoKeyCrs.VerticalCode("EPSG:5703"));
		Assert.Equal(5709, GeoKeyCrs.VerticalCode("EPSG:5709"));
		Assert.Equal(6360, GeoKeyCrs.VerticalCode("EPSG:6360"));        // heights still in US survey feet: the system of the file is the foot one
		Assert.Equal(5703, GeoKeyCrs.VerticalCode("EPSG:6360@m"));      // converted to metres: NAVD88 in metres
		Assert.Equal(5703, GeoKeyCrs.VerticalCode("EPSG:8228@m"));
		Assert.Equal(0, GeoKeyCrs.VerticalCode(""));
		Assert.Equal(0, GeoKeyCrs.VerticalCode(null));
		Assert.Equal(0, GeoKeyCrs.VerticalCode("not a crs"));
	}

	private static string FootTile(string dir, string vertical)
	{
		var sb = new System.Text.StringBuilder();
		int n = 60;
		double x0 = 3113838.5, y0 = 10069861.25, cell = 2.0;
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", Inv)).Append("\nyllcorner ").Append(y0.ToString("R", Inv)).Append("\ncellsize 2\nNODATA_value -9999\n");
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++) { sb.Append((500.0 + 0.05 * c + 0.03 * r).ToString("0.###", Inv)).Append(c == n - 1 ? "\n" : " "); }
		}
		File.WriteAllText(Path.Combine(dir, "tile.asc"), sb.ToString());
		double a = x0 + 10, b = y0 + 10;
		File.WriteAllText(Path.Combine(dir, "j.terrajob"), "{\"Sources\":[{\"Path\":\"tile.asc\",\"Crs\":\"EPSG:2277\",\"Vertical\":\"" + vertical + "\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + a.ToString("R", Inv) + ",\"YMin\":" + b.ToString("R", Inv) + ",\"XMax\":" + (a + 60).ToString("R", Inv) + ",\"YMax\":" + (b + 60).ToString("R", Inv) + "},\"AcknowledgeAllWarnings\":true}");
		return Path.Combine(dir, "j.terrajob");
	}

	[Fact]
	public void AGeoTiffExportStatesTheHeightSystemItsHeightsAreIn()
	{
		string dir = KTestKit.NewFolder("fixs-vert");
		try
		{
			FootTile(dir, "EPSG:6360");
			var r = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "geotiff", "--out", "eg");
			Assert.True(r.Code == 0, r.Out + r.Err);
			string tif = Directory.GetFiles(Path.Combine(dir, "eg"), "*.tif", SearchOption.AllDirectories).First();
			using var src = new GeoTiffSource(tif);
			// the heights were counted in US survey feet and are written in metres: NAVD88 in metres (VerticalCSTypeGeoKey 5703)
			Assert.Equal("EPSG:5703", src.Info.Vertical);
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void ACopcWhoseHeaderBoundsAreZero_IsReadFromItsOctreeCube_NotAsACloudOfZeroSize()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "copc_zero_bounds.copc.laz");
		using (PointCloudFile f = PointCloudFile.Open(path))
		{
			Assert.True(f.IsCopc);
			Assert.True(f.HeaderBoundsEmpty);
			Assert.False(f.BoundsUnknown);
			PointBounds b = f.Bounds;
			Assert.True(b.MinX <= 499950.5 && b.MaxX >= 500049.5 && b.MinY <= 5699950.5 && b.MaxY >= 5700049.5, "the cube holds every point: " + b);
			PointCensus c = f.Census();
			Assert.Equal(3000L, c.Total);
			Assert.InRange(c.AreaM2, 9000.0, 10100.0);   // the points measured: about 100 x 100 m
		}
		string dir = KTestKit.NewFolder("fixs-copc");
		try
		{
			File.Copy(path, Path.Combine(dir, "c.copc.laz"));
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), "{\"Sources\":[{\"Path\":\"c.copc.laz\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":499970,\"XMax\":500030,\"YMin\":5699970,\"YMax\":5700030},\"AcknowledgeAllWarnings\":true}");
			var audit = KTestKit.RunTerra(dir, "audit", "c.copc.laz");
			Assert.DoesNotContain("0 m2", audit.Out);
			Assert.DoesNotContain("0,0 to 0,0", audit.Out);
			var ing = KTestKit.RunTerra(dir, "ingest", "c.copc.laz");
			Assert.DoesNotContain("extent 0,0 to 0,0", ing.Out);
			var build = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "o");
			Assert.True(build.Code == 0, build.Out + build.Err);
			Assert.DoesNotContain("E130", build.Out + build.Err);
			Assert.Contains("VERIFIED", build.Out);
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}
}
