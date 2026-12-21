using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>
/// LiDAR and elevation data from anywhere (fix agent O): 26 synthetic tiles in 26 labelled places, each in its own coordinate system and height system (UTM north and south, state plane in US survey feet, national grids in metres,
/// a geographic system in degrees, polar stereographic, Lambert, Transverse and Oblique Mercator, a compound system, Gauss-Kruger, plane rectangular, Albers, polyconic) run through the audit, the build with its ten guarantees, the
/// export (OBJ and STL, read back by the exporter), and the three height modes. Where a national height system has no grid on this machine, the conversion stops with E342 naming the grid to fetch (never a country default); where the
/// grid is on this machine (the fixtures of the tests) it converts. Nothing in the program knows the place; the fixtures only prove that nothing depends on it.
/// </summary>
[Collection("NetworkGate")]
public sealed class WorldMatrixTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private sealed record Case(string Name, string Crs, string Vertical, double Lon, double Lat, double X, double Y, double Cell, string ModelCrs, string Expect);

	private static List<Case> Cases()
	{
		var list = new List<Case>();
		foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "world_matrix_cases.csv")).Skip(1))
		{
			if (line.Trim().Length == 0) { continue; }
			string[] f = line.Split(',');
			list.Add(new Case(f[0], f[1], f[2], double.Parse(f[3], Inv), double.Parse(f[4], Inv), double.Parse(f[5], Inv), double.Parse(f[6], Inv), double.Parse(f[7], Inv), f[8], f[9]));
		}
		return list;
	}

	public static IEnumerable<object[]> Names() => Cases().Select(c => new object[] { c.Name });

	private static string Tile(string dir, Case c, string vertical)
	{
		int n = 60;
		double x0 = c.X - n * c.Cell / 2.0;
		double y0 = c.Y - n * c.Cell / 2.0;
		var sb = new StringBuilder();
		sb.Append("ncols ").Append(n).Append("\nnrows ").Append(n).Append('\n');
		sb.Append("xllcorner ").Append(x0.ToString("R", Inv)).Append("\nyllcorner ").Append(y0.ToString("R", Inv)).Append("\ncellsize ").Append(c.Cell.ToString("R", Inv)).Append("\nNODATA_value -9999\n");
		for (int r = 0; r < n; r++)
		{
			for (int col = 0; col < n; col++)
			{
				double z = 100 + 8 * Math.Exp(-((col - n / 2.0) * (col - n / 2.0) + (r - n / 2.0) * (r - n / 2.0)) / (n * 2.0));
				sb.Append(z.ToString("0.###", Inv)).Append(col == n - 1 ? "\n" : " ");
			}
		}
		File.WriteAllText(Path.Combine(dir, "tile.asc"), sb.ToString());
		if (!c.Crs.Contains('+'))
		{
			File.WriteAllText(Path.Combine(dir, "tile.prj"), c.Crs);
		}
		bool geo = c.ModelCrs.Length > 0;
		double ax0, ay0, ax1, ay1;
		string place = "";
		if (geo)
		{
			var t = CrsTransformer.Create(CrsRegistry.Get("EPSG:4326"), CrsRegistry.Get(c.ModelCrs));
			(double ex, double ny) = ModelCrs.FromLonLat(c.ModelCrs, c.Lon, c.Lat);
			ax0 = ex - 50; ay0 = ny - 50; ax1 = ex + 50; ay1 = ny + 50;
			place = ",\"Place\":{\"Crs\":\"" + c.ModelCrs + "\"}";
		}
		else
		{
			ax0 = x0 + 5 * c.Cell; ay0 = y0 + 5 * c.Cell; ax1 = x0 + (n - 5) * c.Cell; ay1 = y0 + (n - 5) * c.Cell;
		}
		string job = "{\"Sources\":[{\"Path\":\"tile.asc\",\"Crs\":\"" + c.Crs + "\",\"Vertical\":\"" + vertical + "\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + ax0.ToString("R", Inv) + ",\"YMin\":" + ay0.ToString("R", Inv) + ",\"XMax\":" + ax1.ToString("R", Inv) + ",\"YMax\":" + ay1.ToString("R", Inv) + "}" + place + ",\"AcknowledgeAllWarnings\":true}";
		File.WriteAllText(Path.Combine(dir, "j.terrajob"), job);
		return Path.Combine(dir, "j.terrajob");
	}

	[Fact]
	public void TheMatrixHoldsThirtyFivePlacesInTwentyEightCoordinateSystemsAndTwelveHeightSystems()
	{
		var cases = Cases();
		Assert.Equal(35, cases.Count);   // 26 places of fix round O and the 9 border places of fix round T (QC10-03)
		Assert.True(cases.Select(c => c.Crs).Distinct().Count() >= 28);
		Assert.True(cases.Select(c => c.Vertical).Where(v => v.Length > 0).Distinct().Count() >= 11);
		foreach (string must in new[] { "EPSG:32631", "EPSG:32719", "EPSG:2277", "EPSG:28992", "EPSG:4326", "EPSG:3031", "EPSG:3413", "EPSG:31370", "EPSG:27700", "EPSG:2193", "EPSG:2056", "EPSG:3035", "EPSG:23700", "EPSG:4547", "EPSG:6674", "EPSG:5880", "EPSG:3338", "EPSG:28992+5709" })
		{
			Assert.Contains(cases, c => c.Crs == must);
		}
	}

	[Theory]
	[MemberData(nameof(Names))]
	public void EveryPlaceRunsThroughAuditBuildVerifyExportAndTheHeightModes(string name)
	{
		Case c = Cases().First(x => x.Name == name);
		string grids = Path.Combine(Path.GetTempPath(), "terra-matrix-grids-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(grids);
		string old = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", grids);
		GeoidStore.ForgetLoaded();
		string dir = global::Terra.Tests.FixK.KTestKit.NewFolder("wm");
		try
		{
			string job = Tile(dir, c, c.Vertical);
			// the audit reads the file: a plain grid with its coordinate system next to it is understood (a compound system is named by the job)
			var audit = global::Terra.Tests.FixK.KTestKit.RunTerra(dir, "audit", "tile.asc");
			if (!c.Crs.Contains('+'))
			{
				Assert.True(audit.Code == 0, c.Name + ": audit\n" + audit.Out + audit.Err);
			}
			// the build keeps the heights as supplied: ten guarantees, and the export is read back
			var asis = global::Terra.Tests.FixK.KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out_asis", "--export", "obj,stl");
			Assert.True(asis.Code == 0, c.Name + ": build as supplied\n" + asis.Out + asis.Err);
			Assert.Contains("VERIFIED", asis.Out);
			Assert.True(Directory.GetFiles(Path.Combine(dir, "out_asis"), "*.obj", SearchOption.AllDirectories).Any(), c.Name + ": no OBJ");
			Assert.True(Directory.GetFiles(Path.Combine(dir, "out_asis"), "*.stl", SearchOption.AllDirectories).Any(), c.Name + ": no STL");
			foreach (string mode in new[] { "EllipsoidalToIgn69", "Ign69ToEllipsoidal" })
			{
				if (c.Expect.StartsWith("ready:", StringComparison.Ordinal))
				{
					string file = c.Expect.Substring("ready:".Length);
					File.Copy(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "national_grids", file), Path.Combine(grids, file), true);
					GeoidStore.ForgetLoaded();
				}
				var r = global::Terra.Tests.FixK.KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out_" + mode, "--set", "Height.Mode=" + mode);
				string all = r.Out + r.Err;
				if (c.Expect == "ok" || c.Expect.StartsWith("ready:", StringComparison.Ordinal))
				{
					Assert.True(r.Code == 0, c.Name + ": " + mode + "\n" + all);
					Assert.DoesNotContain("RAF20", all);
					Assert.DoesNotContain("IGN69", all);
					Assert.Contains(c.Expect.StartsWith("ready:", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(c.Expect.Substring(6)) : "EGM96", all);
				}
				else if (c.Expect.StartsWith("download:", StringComparison.Ordinal))
				{
					// the national height system has no grid on this machine: the conversion stops and names the grid of the catalogue to fetch with consent, never a French one
					Assert.NotEqual(0, r.Code);
					Assert.Contains("E342", all);
					Assert.Contains(c.Expect.Substring("download:".Length), all);
					Assert.Contains("--online", all);
					Assert.DoesNotContain("RAF20", all);
				}
				else
				{
					// no grid is known for this height system at this place: E342 offers EGM96 by name as an approximation, and choosing it works and says so
					Assert.NotEqual(0, r.Code);
					Assert.Contains("E342", all);
					Assert.Contains("choose EGM96", all);
					if (c.Expect.StartsWith("approx:", StringComparison.Ordinal))
					{
						// the country's own grid belongs to another height system: it is named, so that a wrongly stated system is noticed
						Assert.Contains(c.Expect.Substring("approx:".Length), all);
					}
					var named = global::Terra.Tests.FixK.KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out_named_" + mode, "--set", "Height.Mode=" + mode, "--set", "Height.Grid=EGM96");
					Assert.True(named.Code == 0, c.Name + ": EGM96 by name\n" + named.Out + named.Err);
					Assert.Contains("approximation", named.Out + named.Err);
				}
			}
		}
		finally
		{
			Environment.SetEnvironmentVariable("TERRA_GRID_DIR", old);
			GeoidStore.ForgetLoaded();
			try { Directory.Delete(dir, true); } catch (IOException) { }
			try { Directory.Delete(grids, true); } catch (IOException) { }
		}
	}
}
