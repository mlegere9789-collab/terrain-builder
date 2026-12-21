using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Tests.FixK;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>QC-11 M-2 (STL read-back of a steep DEM / DSM) and M-3 (the area of a GeoTIFF export is read in the unit of the CRS like every other command).</summary>
[Collection("WorkingFolder")]
public sealed class FixSExportTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>An ESRI ASCII grid, n x n nodes of one metre (or one foot) with a block of the given height in the east half: a digital surface model with building walls.</summary>
	private static void WriteSteepTile(string dir, double x0, double y0, int n, double cell, double wall, double baseZ = 100.0)
	{
		var sb = new StringBuilder();
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", Inv)).Append("\nyllcorner ").Append(y0.ToString("R", Inv)).Append("\ncellsize ").Append(cell.ToString("R", Inv)).Append("\nNODATA_value -9999\n");
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++)
			{
				double z = baseZ + 0.02 * c + 0.01 * r;
				if (c >= n * 6 / 10 && c < n * 9 / 10 && r >= n / 5 && r < n * 4 / 5)
				{
					z += wall;
				}
				sb.Append(z.ToString("0.###", Inv)).Append(c == n - 1 ? "\n" : " ");
			}
		}
		File.WriteAllText(Path.Combine(dir, "dsm.asc"), sb.ToString());
	}

	private static string Job(double x0, double y0, int n, double cell, string crs, string extra = "")
	{
		double a = x0 + 4 * cell, b = y0 + 4 * cell, c = x0 + (n - 4) * cell, d = y0 + (n - 4) * cell;
		return "{\"Sources\":[{\"Path\":\"dsm.asc\",\"Crs\":\"" + crs + "\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + a.ToString("R", Inv) + ",\"YMin\":" + b.ToString("R", Inv) + ",\"XMax\":" + c.ToString("R", Inv) + ",\"YMax\":" + d.ToString("R", Inv) + "}" + extra + ",\"AcknowledgeAllWarnings\":true}";
	}

	[Theory]
	[InlineData(11.0, 1.0, 30.0)]
	[InlineData(11.0, 1.0, 100.0)]
	[InlineData(30.0, 1.0, 20.0)]
	[InlineData(11.0, 0.5, 30.0)]
	[InlineData(60.0, 2.0, 10.0)]
	public void StlOfASteepSurface_PassesItsOwnReadBack_WhenTheGeometryIsExact(double wall, double cell, double baseZ)
	{
		string dir = KTestKit.NewFolder("fixs-stl");
		try
		{
			double x0 = 400000.1234567, y0 = 5000000.4567891;
			int n = 130;
			WriteSteepTile(dir, x0, y0, n, cell, wall, baseZ);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), Job(x0, y0, n, cell, "EPSG:32631"));
			var r = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "obj,stl", "--out", "o");
			string all = r.Out + r.Err;
			Assert.True(r.Code == 0, "export of a surface with " + wall + " m walls:\n" + all);
			Assert.DoesNotContain("E403", all);
			Assert.True(Directory.GetFiles(Path.Combine(dir, "o"), "*.stl", SearchOption.AllDirectories).Length > 0);
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	// ------------------------------------------------------------------ M-3: one rule for the area of a job

	/// <summary>A 120 x 120 node tile of 2-foot cells in a state plane system counted in US survey feet (Texas Central), south-west corner at the given feet.</summary>
	private static (string Dir, double X0, double Y0, int N, double Cell) FootTile(string tag)
	{
		string dir = KTestKit.NewFolder(tag);
		double x0 = 3113838.5, y0 = 10069861.25;
		int n = 120;
		double cell = 2.0;
		var sb = new StringBuilder();
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", Inv)).Append("\nyllcorner ").Append(y0.ToString("R", Inv)).Append("\ncellsize ").Append(cell.ToString("R", Inv)).Append("\nNODATA_value -9999\n");
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++)
			{
				double z = 500.0 + 0.05 * c + 0.03 * r + 4.0 * Math.Sin(c / 9.0) * Math.Cos(r / 11.0);
				sb.Append(z.ToString("0.###", Inv)).Append(c == n - 1 ? "\n" : " ");
			}
		}
		File.WriteAllText(Path.Combine(dir, "tile.asc"), sb.ToString());
		File.WriteAllText(Path.Combine(dir, "tile.prj"), "EPSG:2277");
		// the area in the unit of the CRS: 100 x 100 feet in the middle
		double a = x0 + 10 * cell, b = y0 + 10 * cell, c2 = a + 100.0, d = b + 100.0;
		File.WriteAllText(Path.Combine(dir, "j.terrajob"), "{\"Sources\":[{\"Path\":\"tile.asc\",\"Crs\":\"EPSG:2277\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + a.ToString("R", Inv) + ",\"YMin\":" + b.ToString("R", Inv) + ",\"XMax\":" + c2.ToString("R", Inv) + ",\"YMax\":" + d.ToString("R", Inv) + "},\"AcknowledgeAllWarnings\":true}");
		return (dir, x0, y0, n, cell);
	}

	[Fact]
	public void TheAreaOfAFootJobIsReadInFeetByEveryCommand_GeoTiffIncluded()
	{
		var t = FootTile("fixs-feet");
		try
		{
			foreach (string[] args in new[]
			{
				new[] { "build", "j.terrajob", "--out", "b" },
				new[] { "export", "j.terrajob", "--format", "obj", "--out", "eo" },
				new[] { "export", "j.terrajob", "--format", "geotiff", "--out", "eg" },
				new[] { "export", "j.terrajob", "--format", "obj,geotiff", "--out", "eog" },
				new[] { "contours", "j.terrajob", "--geojson", "c.geojson" },
				new[] { "spot", "j.terrajob", "--csv", "s.csv" },
				new[] { "curvature", "j.terrajob", "--tif", "k.tif" },
				new[] { "grid", "j.terrajob", "--dxf", "g.dxf" },
			})
			{
				var r = KTestKit.RunTerra(t.Dir, args);
				Assert.True(r.Code == 0, string.Join(" ", args) + "\n" + r.Out + r.Err);
				Assert.DoesNotContain("E130", r.Out + r.Err);
			}
			// the GeoTIFF holds the 100 x 100 foot area (51 x 51 nodes of 2 feet = 0.6096 m), not 100 x 100 metres
			string tif = Directory.GetFiles(Path.Combine(t.Dir, "eg"), "*.tif", SearchOption.AllDirectories).First();
			using var src = new Terra.IO.GeoTiffSource(tif);
			Assert.InRange(src.Info.Cols, 49, 53);
			Assert.InRange(src.Info.Rows, 49, 53);
			Assert.Equal(2.0 * (1200.0 / 3937.0), src.Info.Dx, 6);
			string both = Directory.GetFiles(Path.Combine(t.Dir, "eog"), "*.*", SearchOption.AllDirectories).First(f => f.EndsWith(".obj"));
			Assert.True(new FileInfo(both).Length > 1000);
		}
		finally { try { Directory.Delete(t.Dir, true); } catch (IOException) { } }
	}


	[Fact]
	public void GeoTiffWithObjAndStlOnAPointCloudJob_IsWritten_InMetresAndInFeet()
	{
		// QC-11 m-2: obj,stl,geotiff on a point-cloud job wrote nothing: the geotiff step raised E130 and aborted the other formats
		string dir = KTestKit.NewFolder("fixs-cloud");
		try
		{
			var ps = new Terra.Core.PointSet();
			var rng = new Random(77);
			for (int i = 0; i < 40000; i++)
			{
				double x = 500000.0 + rng.NextDouble() * 200.0, y = 4800000.0 + rng.NextDouble() * 200.0;
				ps.Add(x, y, 100.0 + 0.03 * (x - 500000.0) + 0.02 * (y - 4800000.0) + rng.NextDouble() * 0.02, 2, 1, 1, 0);
			}
			Terra.Tests.City.LasTestWriter.Write(Path.Combine(dir, "c.las"), ps, 32631);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), "{\"Sources\":[{\"Path\":\"c.las\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":500050,\"XMax\":500150,\"YMin\":4800050,\"YMax\":4800150},\"AcknowledgeAllWarnings\":true}");
			var r = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "obj,stl,geotiff", "--out", "e");
			Assert.True(r.Code == 0, r.Out + r.Err);
			foreach (string ext in new[] { "*.obj", "*.stl", "*.tif" })
			{
				Assert.True(Directory.GetFiles(Path.Combine(dir, "e"), ext, SearchOption.AllDirectories).Length > 0, ext);
			}
			// the same on a cloud counted in feet (Oregon GIC Lambert, international feet): the area in feet
			File.Copy(global::Terra.Tests.FixG.CliHarness.AutzenLas, Path.Combine(dir, "a.las"));
			File.WriteAllText(Path.Combine(dir, "ja.terrajob"), "{\"Sources\":[{\"Path\":\"a.las\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":636300,\"XMax\":636500,\"YMin\":849000,\"YMax\":849200},\"AcknowledgeAllWarnings\":true}");
			var ra = KTestKit.RunTerra(dir, "export", "ja.terrajob", "--format", "obj,stl,geotiff", "--out", "ea");
			Assert.True(ra.Code == 0, ra.Out + ra.Err);
			Assert.DoesNotContain("E130", ra.Out + ra.Err);
			foreach (string ext in new[] { "*.obj", "*.stl", "*.tif" })
			{
				Assert.True(Directory.GetFiles(Path.Combine(dir, "ea"), ext, SearchOption.AllDirectories).Length > 0, ext);
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}
}
