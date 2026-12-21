using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Geodesy;
using Terra.Tests.FixK;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>
/// The any-place guarantee, kept tested (QC-11): 43 synthetic sites on every continent (Antarctica and both poles, both sides of the antimeridian, the Dead Sea at -430 m, Quito at 2850 m), metric and
/// foot systems (US survey foot, international foot), compound systems with the EGM96 height, ESRI-dialect WKT without identifiers, user-defined systems with no EPSG code, in the encodings LAS 1.2 with GeoKeys,
/// LAS 1.4 with WKT1 / WKT2 / ESRI WKT, LAZ, COPC, GeoTIFF and a LAS that states nothing (the job names the system). Every site is the same ground in local metres
/// (<c>FixS/Data/matrix/sites.json</c>, written by tools/CrsRef/gen_fixs_matrix.py from PROJ 9.8.1): the centre of the site in its system, the EGM96 separation N, the WKT of the file are PROJ's numbers,
/// the ground is an analytic surface. The tests check what the audit says about the system, that the build is VERIFIED, that the model is that ground (z RMS) in metres wherever it lies and in whatever unit
/// the data were counted, that the height conversion adds exactly PROJ's N, and that the coordinate transformation of the centre agrees with PROJ to 2 mm.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixSAnyPlaceMatrixTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private sealed class Site
	{
		public string Id, Country, HCrs, VCrs, Enc, Wkt, File;
		public double Lon, Lat, H0, Cx, Cy, HUnit, VUnit, N, LonBack, LatBack;
	}

	private static List<Site> Sites()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "matrix", "sites.json");
		using JsonDocument d = JsonDocument.Parse(File.ReadAllText(path));
		Assert.Contains("PROJ", d.RootElement.GetProperty("generated_by").GetString());
		var list = new List<Site>();
		foreach (JsonElement e in d.RootElement.GetProperty("sites").EnumerateArray())
		{
			list.Add(new Site
			{
				Id = e.GetProperty("id").GetString(), Country = e.GetProperty("country").GetString(), HCrs = e.GetProperty("hcrs").GetString(),
				VCrs = e.GetProperty("vcrs").ValueKind == JsonValueKind.Null ? "" : e.GetProperty("vcrs").GetString(), Enc = e.GetProperty("enc").GetString(), Wkt = e.GetProperty("wkt").GetString(),
				File = e.TryGetProperty("file", out JsonElement f) ? f.GetString() : "", Lon = e.GetProperty("lon").GetDouble(), Lat = e.GetProperty("lat").GetDouble(), H0 = e.GetProperty("h0").GetDouble(),
				Cx = e.GetProperty("cx").GetDouble(), Cy = e.GetProperty("cy").GetDouble(), HUnit = e.GetProperty("hunit").GetDouble(), VUnit = e.GetProperty("vunit").GetDouble(), N = e.GetProperty("n").GetDouble(),
				LonBack = e.GetProperty("lon_back").GetDouble(), LatBack = e.GetProperty("lat_back").GetDouble()
			});
		}
		return list;
	}

	public static IEnumerable<object[]> Names() => Sites().Select(s => new object[] { s.Id });

	private static double Ground(double dx, double dy, double h0) => h0 + 0.04 * dx + 0.025 * dy + 1.5 * Math.Sin(dx / 12.0) * Math.Cos(dy / 17.0);

	/// <summary>The data file of the site in its encoding; returns its name in dir.</summary>
	private static string Data(string dir, Site s)
	{
		if (s.File.Length > 0)
		{
			File.Copy(Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "matrix", s.File), Path.Combine(dir, s.File));
			return s.File;
		}
		var rng = new Random(777);
		int n = 4000;
		double[] x = new double[n], y = new double[n], z = new double[n];
		for (int i = 0; i < n; i++)
		{
			double dx = (rng.NextDouble() * 2 - 1) * 50.0, dy = (rng.NextDouble() * 2 - 1) * 50.0;
			double noise = Math.Sqrt(-2.0 * Math.Log(1.0 - rng.NextDouble())) * Math.Cos(2.0 * Math.PI * rng.NextDouble()) * 0.02;
			x[i] = s.Cx + dx / s.HUnit;
			y[i] = s.Cy + dy / s.HUnit;
			z[i] = (Ground(dx, dy, s.H0) + noise) / s.VUnit;
		}
		string name = "cloud.las";
		string path = Path.Combine(dir, name);
		if (s.Enc == "g12")
		{
			var keys = new List<int> { 1, 1, 0, 0, 1024, 0, 1, 1, 1025, 0, 1, 1, 3072, 0, 1, int.Parse(s.HCrs.Substring(5), Inv) };
			if (s.VCrs.Length > 0) { keys.AddRange(new[] { 4096, 0, 1, int.Parse(s.VCrs.Substring(5), Inv) }); }
			// the directory header is (version, revision, minor, key count); the writer adds it, so only the keys are passed
			SyntheticLas.Write(path, x, y, z, "1.2", null, keys.Skip(4).ToArray());
		}
		else if (s.Enc == "nocrs")
		{
			SyntheticLas.Write(path, x, y, z, "1.2", null, null);
		}
		else
		{
			SyntheticLas.Write(path, x, y, z, "1.4", s.Wkt, null);
		}
		return name;
	}

	private static string Job(Site s, string file, double half)
	{
		double h = half / s.HUnit;
		string src = "{\"Path\":\"" + file + "\"" + (s.Enc == "nocrs" ? ",\"Crs\":\"" + s.HCrs.Replace("\"", "\\\"") + "\"" : "") + "}";
		return "{\"Sources\":[" + src + "],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":" + (s.Cx - h).ToString("R", Inv) + ",\"YMin\":" + (s.Cy - h).ToString("R", Inv) + ",\"XMax\":" + (s.Cx + h).ToString("R", Inv) + ",\"YMax\":" + (s.Cy + h).ToString("R", Inv) + "},\"AcknowledgeAllWarnings\":true}";
	}

	/// <summary>The model's top surface read back from the OBJ: (world x - centre, world y - centre, z) in metres; the base of the solid is left out.</summary>
	private static List<(double X, double Y, double Z)> Model(string dir, string folder, Site s)
	{
		string obj = Directory.GetFiles(Path.Combine(dir, folder), "*.obj", SearchOption.AllDirectories).First();
		string prov = obj + ".provenance.json";
		using JsonDocument p = JsonDocument.Parse(File.ReadAllText(prov));
		double ox = p.RootElement.GetProperty("transform").GetProperty("OriginX").GetDouble();
		double oy = p.RootElement.GetProperty("transform").GetProperty("OriginY").GetDouble();
		var v = new List<(double, double, double)>();
		foreach (string line in File.ReadLines(obj))
		{
			if (!line.StartsWith("v ", StringComparison.Ordinal)) { continue; }
			string[] f = line.Split(' ');
			v.Add((ox + double.Parse(f[1], Inv) - s.Cx * s.HUnit, oy + double.Parse(f[2], Inv) - s.Cy * s.HUnit, double.Parse(f[3], Inv)));
		}
		double zmin = v.Min(t => t.Item3);
		int atBase = v.Count(t => t.Item3 == zmin);
		return atBase <= 8 ? v.Where(t => t.Item3 != zmin).ToList() : v;
	}

	[Fact]
	public void TheMatrixCoversEveryContinentTheEncodingsAndTheUnits()
	{
		List<Site> sites = Sites();
		Assert.True(sites.Count >= 40, "sites: " + sites.Count);
		Assert.True(sites.Select(x => x.Country).Distinct().Count() >= 30);
		foreach (string enc in new[] { "g12", "w1", "w2", "esri", "laz", "copc", "tif", "nocrs" }) { Assert.Contains(sites, x => x.Enc == enc); }
		Assert.Contains(sites, x => x.HUnit > 0.3048 && x.HUnit < 0.3049 && Math.Abs(x.HUnit - 1200.0 / 3937.0) < 1e-12);    // US survey foot
		Assert.Contains(sites, x => Math.Abs(x.HUnit - 0.3048) < 1e-12);                                                       // international foot
		Assert.Contains(sites, x => x.VCrs == "EPSG:5773");
		Assert.Contains(sites, x => x.Lat < -75.0);                                                                            // Antarctica
		Assert.Contains(sites, x => x.Lat > 88.0);                                                                             // the North Pole
		Assert.Contains(sites, x => x.Lon < -179.0);                                                                           // either side of the antimeridian
		Assert.Contains(sites, x => x.Lon > 179.0);
		Assert.Contains(sites, x => x.H0 < -400.0);                                                                            // below sea level
		Assert.Contains(sites, x => x.HCrs.StartsWith("+proj", StringComparison.Ordinal));                                    // a system with no EPSG code
	}

	[Theory]
	[MemberData(nameof(Names))]
	public void EverySiteIsIdentifiedBuiltVerifiedAndMatchesItsGroundAndPROJ(string id)
	{
		Site s = Sites().First(x => x.Id == id);
		string dir = KTestKit.NewFolder("fixs-site");
		try
		{
			// the coordinate transformation of the centre agrees with PROJ to 2 mm, in both directions (the worst of the 43 sites, Egypt 1907 / Red Belt, is 1.3 mm; the others are below 0.1 mm)
			CrsTransformer toCrs = CrsTransformer.Create("EPSG:4326", s.HCrs);
			(double x, double y, double _) = toCrs.Transform(s.Lon, s.Lat);
			Assert.True(Math.Abs(x - s.Cx) < 2e-3 && Math.Abs(y - s.Cy) < 2e-3, $"{id}: {x:F4},{y:F4} but PROJ says {s.Cx:F4},{s.Cy:F4}");
			(double lon, double lat, double _) = toCrs.Inverse.Transform(s.Cx, s.Cy);
			double dLon = Math.Min(Math.Abs(lon - s.LonBack), 360.0 - Math.Abs(lon - s.LonBack));
			Assert.True(dLon * 111320.0 * Math.Max(0.001, Math.Cos(s.Lat * Math.PI / 180.0)) < 2e-3 && Math.Abs(lat - s.LatBack) * 110574.0 < 2e-3, $"{id}: back to {lon:F9},{lat:F9} but PROJ says {s.LonBack:F9},{s.LatBack:F9}");

			string file = Data(dir, s);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), Job(s, file, 40.0));
			// the audit finds the system the file declares (a file that declares nothing is named by the job)
			var audit = KTestKit.RunTerra(dir, "audit", file);
			string a02 = audit.Out.Split('\n').FirstOrDefault(l => l.StartsWith("A-02", StringComparison.Ordinal) && l.Contains("CRS")) ?? "";
			if (s.Enc != "nocrs")
			{
				Assert.False(audit.Out.Contains("no coordinate system", StringComparison.OrdinalIgnoreCase), id + ": the file declares its system but the audit says it does not:\n" + audit.Out);
				Assert.True(a02.Contains(s.HCrs, StringComparison.Ordinal) || s.HCrs == "EPSG:5880" && a02.Contains("5880", StringComparison.Ordinal), id + ": A-02 should name " + s.HCrs + ": " + a02);
			}
			// the build keeps the heights as supplied: ten guarantees and the OBJ read back
			var build = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "o", "--export", "obj");
			Assert.True(build.Code == 0, id + ": build\n" + build.Out + build.Err);
			Assert.Contains("VERIFIED", build.Out);
			List<(double X, double Y, double Z)> m = Model(dir, "o", s);
			Assert.True(m.Count > 500, id + ": vertices " + m.Count);
			// the extent is the area asked: 80 x 80 metres
			Assert.InRange(m.Max(t => t.X) - m.Min(t => t.X), 78.0, 80.5);
			Assert.InRange(m.Max(t => t.Y) - m.Min(t => t.Y), 78.0, 80.5);
			double sq = 0.0, sum = 0.0;
			foreach ((double dx, double dy, double z) in m)
			{
				double d = z - Ground(dx, dy, s.H0);
				sq += d * d;
				sum += d;
			}
			double rms = Math.Sqrt(sq / m.Count);
			Assert.True(rms < 0.06, $"{id}: z RMS {rms:F4} m against the ground it was made from");
			if (s.VCrs == "EPSG:5773")
			{
				// heights stated above the EGM96 geoid, asked as ellipsoidal heights: every height rises by PROJ's N
				var up = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "oe", "--export", "obj", "--set", "Height.Mode=GeoidToEllipsoidal");
				Assert.True(up.Code == 0, id + ": GeoidToEllipsoidal\n" + up.Out + up.Err);
				List<(double X, double Y, double Z)> e = Model(dir, "oe", s);
				double mean = e.Average(t => t.Z - Ground(t.X, t.Y, s.H0)) ;
				Assert.True(Math.Abs(mean - s.N) < 0.03, $"{id}: heights moved by {mean:F4} m, PROJ says N = {s.N:F4} m");
				Assert.DoesNotContain("RAF20", up.Out + up.Err);
				Assert.DoesNotContain("IGN", up.Out + up.Err);
			}
			// nothing of another country is said at this place
			string all = audit.Out + build.Out + build.Err;
			if (s.Country != "France")
			{
				Assert.DoesNotContain("RAF20", all);
				Assert.DoesNotContain("Lambert-93", all);
			}
			// the same job as a point-cloud or elevation export of every format that needs a read-back
			if (s.Id == "NL-Utrecht" || s.Id == "US-Austin" || s.Id == "AQ-McMurdo")
			{
				var ex = KTestKit.RunTerra(dir, "export", "j.terrajob", "--format", "obj,stl,geotiff", "--out", "ex");
				Assert.True(ex.Code == 0, id + ": export\n" + ex.Out + ex.Err);
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}
}
