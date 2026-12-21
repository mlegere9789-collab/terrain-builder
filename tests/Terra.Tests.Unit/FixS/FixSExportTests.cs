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
}
