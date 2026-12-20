using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m8: the GeoJSON files follow RFC 7946 by default (WGS 84 longitude and latitude, no crs member); the model's own coordinates with the old crs member are written only on request and say so.</summary>
[Collection("Localization")]
public sealed class GeoJsonTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-gj-" + Guid.NewGuid().ToString("N"));

	public GeoJsonTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	// the 50-node grid of each case starts at (x0, y0); the corners and the middle in WGS 84 were computed with PROJ (pyproj 3.8) from the EPSG definitions
	public static IEnumerable<object[]> Cases()
	{
		yield return new object[] { "EPSG:32631", 500000.0, 4500000.0, 1.0, 3.000000000, 40.650856516, 3.000591414, 40.651306953 };
		yield return new object[] { "EPSG:32719", 255328.8, 6340093.2, 1.0, -71.620274681, -33.050219480, -71.619726348, -33.049780182 };
		yield return new object[] { "EPSG:32653", 570231.0, 3874397.9, 1.0, 135.769724423, 35.009776481, 135.770276600, 35.010223836 };
		yield return new object[] { "EPSG:28992", 136662.5, 455757.6, 1.0, 5.119636663, 52.089774385, 5.120363537, 52.090225436 };
	}

	private string Job(string crs, double x0, double y0, double cell)
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "g" + crs.Substring(5) + ".asc"), 50, x0, y0, cell, "-9999", null);
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = asc });
		job.Place.Crs = crs;
		job.Aoi = Aoi.Rect(x0 + 2 * cell, y0 + 2 * cell, x0 + 47 * cell, y0 + 47 * cell);
		job.AcknowledgeAllWarnings = true;
		string f = Path.Combine(_dir, "g" + crs.Substring(5) + ".terrajob");
		File.WriteAllText(f, job.ToJson());
		return f;
	}

	[Theory]
	[MemberData(nameof(Cases))]
	public void TheContourFileHoldsLongitudeAndLatitudeInWgs84WithNoCrsMember(string crs, double x0, double y0, double cell, double lonMin, double latMin, double lonMax, double latMax)
	{
		string job = Job(crs, x0, y0, cell);
		string outDir = Path.Combine(_dir, "o" + crs.Substring(5));
		(int code, string so, string se) = TestKit.RunTerra("contours", job, "--out", outDir, "--interval", "1", "--geojson");
		Assert.True(code == 0, so + se);
		string file = Path.Combine(outDir, "contours.geojson");
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
		JsonElement root = doc.RootElement;
		Assert.Equal("FeatureCollection", root.GetProperty("type").GetString());
		Assert.False(root.TryGetProperty("crs", out _), "RFC 7946 has no crs member");
		Assert.Equal(crs, root.GetProperty("sourceCrs").GetString());
		Assert.False(root.TryGetProperty("terraNote", out _));
		int points = 0;
		double tol = crs == "EPSG:28992" ? 4e-5 : 2e-6; // the Amersfoort datum shift without the national grid is good to about 2 m
		foreach (JsonElement f in root.GetProperty("features").EnumerateArray())
		{
			foreach (JsonElement c in f.GetProperty("geometry").GetProperty("coordinates").EnumerateArray())
			{
				double lon = c[0].GetDouble(), lat = c[1].GetDouble(), z = c[2].GetDouble();
				Assert.InRange(lon, lonMin - tol, lonMax + tol);
				Assert.InRange(lat, latMin - tol, latMax + tol);
				Assert.InRange(z, 99.0, 110.0);
				points++;
			}
		}
		Assert.True(points > 20, "points: " + points);
		Assert.DoesNotContain("urn:ogc", File.ReadAllText(file));
	}

	[Fact]
	public void TheNativeVariantIsOnlyWrittenOnRequestUnderAClearlyNonStandardNameAndSaysSo()
	{
		string job = Job("EPSG:32631", 500000, 4500000, 1);
		string outDir = Path.Combine(_dir, "on");
		(int code, string so, string se) = TestKit.RunTerra("contours", job, "--out", outDir, "--interval", "1", "--geojson");
		Assert.True(code == 0, so + se);
		Assert.False(File.Exists(Path.Combine(outDir, "contours.native.geojson")));
		(int code2, string so2, string se2) = TestKit.RunTerra("contours", job, "--out", outDir, "--interval", "1", "--geojson-native");
		Assert.True(code2 == 0, so2 + se2);
		string native = Path.Combine(outDir, "contours.native.geojson");
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(native));
		Assert.Equal("urn:ogc:def:crs:EPSG::32631", doc.RootElement.GetProperty("crs").GetProperty("properties").GetProperty("name").GetString());
		Assert.Contains("Not RFC 7946", doc.RootElement.GetProperty("terraNote").GetString());
		double x = doc.RootElement.GetProperty("features")[0].GetProperty("geometry").GetProperty("coordinates")[0][0].GetDouble();
		Assert.InRange(x, 500000, 500060);
	}

	[Fact]
	public void SpotHeightsFollowTheSameRuleAndNameNoNationalSystem()
	{
		string job = Job("EPSG:32719", 255328.8, 6340093.2, 1);
		string outDir = Path.Combine(_dir, "os");
		(int code, string so, string se) = TestKit.RunTerra("spot", job, "--out", outDir, "--geojson", "--geojson-native");
		Assert.True(code == 0, so + se);
		string rfc = File.ReadAllText(Path.Combine(outDir, "spot_heights.geojson"));
		Assert.DoesNotContain("2154", rfc);
		using JsonDocument doc = JsonDocument.Parse(rfc);
		Assert.False(doc.RootElement.TryGetProperty("crs", out _));
		Assert.Equal("EPSG:32719", doc.RootElement.GetProperty("sourceCrs").GetString());
		foreach (JsonElement f in doc.RootElement.GetProperty("features").EnumerateArray())
		{
			JsonElement c = f.GetProperty("geometry").GetProperty("coordinates");
			Assert.InRange(c[0].GetDouble(), -71.6203, -71.6197);
			Assert.InRange(c[1].GetDouble(), -33.0503, -33.0497);
		}
		string native = File.ReadAllText(Path.Combine(outDir, "spot_heights.native.geojson"));
		Assert.Contains("urn:ogc:def:crs:EPSG::32719", native);
		Assert.DoesNotContain("2154", native);
		Assert.Contains("Not RFC 7946", native);
	}

	[Fact]
	public void TheExportFormatGeojsonOfABuildIsRfc7946AlsoAndTheSourceNoLongerHoldsAFixedSystem()
	{
		string job = Job("EPSG:32653", 570231.0, 3874397.9, 1);
		string outDir = Path.Combine(_dir, "ob");
		(int code, string so, string se) = TestKit.RunTerra("build", job, "--out", outDir, "--export", "geojson");
		Assert.True(code == 0, so + se);
		string f = Directory.GetFiles(outDir, "*.geojson", SearchOption.AllDirectories).First(p => !p.EndsWith(".native.geojson", StringComparison.Ordinal));
		using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(f));
		Assert.False(doc.RootElement.TryGetProperty("crs", out _));
		JsonElement c = doc.RootElement.GetProperty("features")[0].GetProperty("geometry").GetProperty("coordinates")[0];
		Assert.InRange(c[0].GetDouble(), 135.7696, 135.7704);
		Assert.InRange(c[1].GetDouble(), 35.0097, 35.0103);
		string src = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src/Terra.Pipeline/Terra.Pipeline/DerivedCommands.cs"));
		Assert.DoesNotContain("EPSG::2154", src);
	}

	[Fact]
	public void AModelWithoutACoordinateSystemCannotBeGivenLongitudeAndLatitudeAndSaysSo()
	{
		Terra.IO.GisLine line = new Terra.IO.GisLine(10.0, false, new List<(double, double, double)> { (1, 2, 10), (3, 4, 10) }, false);
		TerraException ex = Assert.Throws<TerraException>(() => Terra.IO.GisExport.ToGeoJson(new[] { line }, "", true, ""));
		Assert.Equal("E201", ex.Msg.Code);
		string native = Terra.IO.GisExport.ToGeoJson(new[] { line }, "", true, "", Terra.IO.GeoJsonCoordinates.Native);
		Assert.Contains("crs_not_recorded", native);
		Assert.Contains("Not RFC 7946", native);
	}
}
