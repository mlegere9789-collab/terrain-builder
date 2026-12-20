using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m5 and m6: RFC 7946 section 3.1.9: a line or a polygon that crosses the antimeridian is cut at 180 degrees (a MultiLineString, a MultiPolygon) so that no reader draws it across the whole map; the writers of the
/// program (contours, the terrain under buildings, the footprints of TerrainFootprint) all follow RFC 7946, with no legacy crs member.
/// </summary>
public sealed class GeoJsonAntimeridianTests
{
	private static (double x, double y, double z) At(string crs, double lon, double lat, double z)
	{
		var (x, y) = ModelCrs.FromLonLat(crs, lon, lat);
		return (x, y, z);
	}

	private static List<double[]> Positions(JsonElement coordinates)
	{
		return coordinates.EnumerateArray().Select(p => p.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToList();
	}

	// labelled test-matrix cases: a Fiji map grid, a UTM zone of Chukotka (Russia) across the antimeridian, a UTM zone of Tonga/Samoa
	[Theory]
	[InlineData("EPSG:3460", 179.9, -179.9, -16.5)]
	[InlineData("EPSG:32660", 179.95, -179.95, 64.7)]
	[InlineData("EPSG:32701", 179.9, -179.9, -21.2)]
	[InlineData("EPSG:32601", -179.9, 179.9, 51.9)]
	public void ALineAcrossTheAntimeridianIsCutAt180WithTheCrossingInterpolated(string crs, double lon0, double lon1, double lat)
	{
		var a = At(crs, lon0, lat, 10.0);
		var b = At(crs, lon1, lat, 30.0);
		string json = GisExport.ToGeoJson(new[] { new GisLine(100.0, false, new[] { a, b }, false) }, "", true, crs);
		using JsonDocument doc = JsonDocument.Parse(json);
		JsonElement geom = doc.RootElement.GetProperty("features")[0].GetProperty("geometry");
		Assert.Equal("MultiLineString", geom.GetProperty("type").GetString());
		JsonElement lines = geom.GetProperty("coordinates");
		Assert.Equal(2, lines.GetArrayLength());
		List<double[]> west = Positions(lines[0]);
		List<double[]> east = Positions(lines[1]);
		double edge = lon0 > 0 ? 180.0 : -180.0;
		// the first part ends on the meridian the line reaches first, the second starts on the other side of it, at the same latitude and height
		Assert.Equal(edge, west[west.Count - 1][0], 9);
		Assert.Equal(-edge, east[0][0], 9);
		Assert.Equal(west[west.Count - 1][1], east[0][1], 9);
		Assert.Equal(west[west.Count - 1][2], east[0][2], 9);
		Assert.InRange(west[west.Count - 1][2], 10.0, 30.0);
		// no part spans more than the 0.2 degrees that the line itself spans
		foreach (double[] p in west.Concat(east))
		{
			Assert.InRange(p[0], -180.0, 180.0);
		}
		Assert.True(Math.Abs(west[west.Count - 1][0] - west[0][0]) < 1.0);
		Assert.True(Math.Abs(east[east.Count - 1][0] - east[0][0]) < 1.0);
		// the heights and latitudes of the ends are the line's own
		Assert.Equal(lat, west[0][1], 6);
		Assert.Equal(10.0, west[0][2], 9);
		Assert.Equal(30.0, east[east.Count - 1][2], 9);
	}

	[Fact]
	public void ALineThatDoesNotCrossStaysOneLineStringAndALineThatCrossesSeveralTimesGivesSeveralParts()
	{
		const string utrecht = "EPSG:32631";
		var p = new[] { At(utrecht, 5.10, 52.08, 1), At(utrecht, 5.12, 52.09, 2), At(utrecht, 5.14, 52.10, 3) };
		using (JsonDocument doc = JsonDocument.Parse(GisExport.ToGeoJson(new[] { new GisLine(1, false, p, false) }, "", true, utrecht)))
		{
			JsonElement g = doc.RootElement.GetProperty("features")[0].GetProperty("geometry");
			Assert.Equal("LineString", g.GetProperty("type").GetString());
			Assert.Equal(3, g.GetProperty("coordinates").GetArrayLength());
		}
		const string zone60 = "EPSG:32660";
		var zig = new[] { At(zone60, 179.9, 64.0, 0), At(zone60, -179.9, 64.1, 1), At(zone60, 179.8, 64.2, 2), At(zone60, -179.8, 64.3, 3) };
		using JsonDocument d2 = JsonDocument.Parse(GisExport.ToGeoJson(new[] { new GisLine(1, false, zig, false) }, "", true, zone60));
		JsonElement g2 = d2.RootElement.GetProperty("features")[0].GetProperty("geometry");
		Assert.Equal("MultiLineString", g2.GetProperty("type").GetString());
		Assert.Equal(4, g2.GetProperty("coordinates").GetArrayLength());
	}

	[Fact]
	public void TheNativeVariantIsNotCutBecauseItsPositionsAreNotLongitudes()
	{
		const string zone60 = "EPSG:32660";
		var line = new[] { At(zone60, 177.0, 64.0, 5), At(zone60, 177.1, 64.1, 5) };
		using JsonDocument doc = JsonDocument.Parse(GisExport.ToGeoJson(new[] { new GisLine(1, false, line, false) }, "", true, zone60, GeoJsonCoordinates.Native));
		Assert.Equal("LineString", doc.RootElement.GetProperty("features")[0].GetProperty("geometry").GetProperty("type").GetString());
	}

	private static double SignedArea(List<double[]> ring)
	{
		double s = 0.0;
		for (int i = 0; i < ring.Count - 1; i++)
		{
			s += ring[i][0] * ring[i + 1][1] - ring[i + 1][0] * ring[i][1];
		}
		return s / 2.0;
	}

	[Theory]
	[InlineData("EPSG:32660", 64.7)]
	[InlineData("EPSG:32701", -21.2)]
	public void APolygonAcrossTheAntimeridianIsCutIntoOnePolygonOnEachSideWithTheSameArea(string crs, double lat)
	{
		// a quadrilateral from 179.5 to -179.5 (1 degree wide, 0.4 high)
		var corners = new[] { (179.5, lat), (-179.5, lat), (-179.5, lat + 0.4), (179.5, lat + 0.4) };
		double[] xy = corners.SelectMany(c => { var (x, y) = ModelCrs.FromLonLat(crs, c.Item1, c.Item2); return new[] { x, y }; }).ToArray();
		List<string> parts = GeoJsonSpace.PolygonParts(crs, GeoJsonCoordinates.Wgs84, xy, Array.Empty<double[]>());
		Assert.Equal(2, parts.Count);
		double total = 0.0;
		var sides = new List<double>();
		foreach (string part in parts)
		{
			using JsonDocument doc = JsonDocument.Parse(part);
			List<double[]> ring = Positions(doc.RootElement[0]);
			Assert.Equal(ring[0][0], ring[ring.Count - 1][0]);
			Assert.Equal(ring[0][1], ring[ring.Count - 1][1]);
			foreach (double[] p in ring)
			{
				Assert.InRange(p[0], -180.0, 180.0);
			}
			// every part lies on one side of the antimeridian
			Assert.True(ring.All(p => p[0] >= 0.0) || ring.All(p => p[0] <= 0.0), "a part crosses the meridian");
			sides.Add(ring.Average(p => p[0]));
			total += Math.Abs(SignedArea(ring));
		}
		Assert.True(sides.Min() < 0 && sides.Max() > 0);
		// the two parts together cover the 1.0 x 0.4 degree quadrilateral (a little less than 0.4 square degrees on the sphere, the sides are straight in longitude and latitude)
		Assert.InRange(total, 0.39, 0.41);
	}

	[Fact]
	public void APolygonThatDoesNotCrossIsOnePolygonInTheFormatOfBefore()
	{
		const string crs = "EPSG:32719";
		var corners = new[] { (-71.64, -33.04), (-71.60, -33.04), (-71.60, -33.00), (-71.64, -33.00) };
		double[] xy = corners.SelectMany(c => { var (x, y) = ModelCrs.FromLonLat(crs, c.Item1, c.Item2); return new[] { x, y }; }).ToArray();
		List<string> parts = GeoJsonSpace.PolygonParts(crs, GeoJsonCoordinates.Wgs84, xy, Array.Empty<double[]>());
		Assert.Single(parts);
		Assert.StartsWith("[[[-71.64", parts[0]);
		using JsonDocument doc = JsonDocument.Parse(parts[0]);
		Assert.Equal(5, doc.RootElement[0].GetArrayLength());
	}

	[Fact]
	public void TheTerrainUnderBuildingsFileCutsItsRegionAtTheAntimeridianToo()
	{
		const string crs = "EPSG:32660";
		double[] ring = new[] { (179.9, 64.0), (-179.9, 64.0), (-179.9, 64.1), (179.9, 64.1) }.SelectMany(c => { var (x, y) = ModelCrs.FromLonLat(crs, c.Item1, c.Item2); return new[] { x, y }; }).ToArray();
		// counter-clockwise as an outer ring is
		if (UnderBuildingRegion.SignedArea(ring) < 0)
		{
			ring = Enumerable.Range(0, ring.Length / 2).Reverse().SelectMany(i => new[] { ring[2 * i], ring[2 * i + 1] }).ToArray();
		}
		var region = new UnderBuildingRegion(1, "UnderBuilding", "", 4, 100.0, 40.0, 0, 0, 1, 1, 0, 0, 0.5, 1, 2, 1.5, new List<double[]> { ring });
		UnderBuildingResult r = new UnderBuildingResult { Crs = crs };
		r.Regions.Add(region);
		using JsonDocument doc = JsonDocument.Parse(UnderBuildingStage.ToGeoJson(r));
		JsonElement geom = doc.RootElement.GetProperty("features")[0].GetProperty("geometry");
		Assert.Equal("MultiPolygon", geom.GetProperty("type").GetString());
		Assert.Equal(2, geom.GetProperty("coordinates").GetArrayLength());
		foreach (JsonElement polygon in geom.GetProperty("coordinates").EnumerateArray())
		{
			foreach (double[] p in Positions(polygon[0]))
			{
				Assert.InRange(p[0], -180.0, 180.0);
			}
		}
	}

	// ------------------------------------------------------------------ m6: the footprints file

	[Theory]
	[InlineData("EPSG:32631", 5.11, 52.09)]
	[InlineData("EPSG:32719", -71.62, -33.02)]
	[InlineData("EPSG:32737", 36.82, -1.29)]
	[InlineData("EPSG:32654", 135.77, 35.01)]
	public void TheFootprintFileIsRfc7946AndReadsBackToTheSamePlaces(string crs, double lon, double lat)
	{
		var (x0, y0) = ModelCrs.FromLonLat(crs, lon, lat);
		double[] xy = { x0, y0, x0 + 30, y0, x0 + 30, y0 + 20, x0, y0 + 20 };
		string json = FootprintGeoJson.Build(crs, new[] { ("house " + "\"A\"", xy) }, out int count);
		Assert.Equal(1, count);
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			JsonElement root = doc.RootElement;
			Assert.False(root.TryGetProperty("crs", out _), "a legacy crs member");
			Assert.Equal(crs, root.GetProperty("sourceCrs").GetString());
			JsonElement ring = root.GetProperty("features")[0].GetProperty("geometry").GetProperty("coordinates")[0];
			Assert.Equal(5, ring.GetArrayLength());
			double lo = ring[0][0].GetDouble();
			Assert.InRange(lo, lon - 0.01, lon + 0.01);
			Assert.Equal("house \"A\"", root.GetProperty("features")[0].GetProperty("properties").GetProperty("name").GetString());
		}
		// the reader of the program converts it back to the model's coordinates
		List<FootprintPolygon> back = FootprintReader.ReadGeoJson(json, crs);
		Assert.Single(back);
		var outer = back[0].Outer;
		Assert.Contains(outer, p => Math.Abs(p.Item1 - x0) < 0.01 && Math.Abs(p.Item2 - y0) < 0.01);
		Assert.Contains(outer, p => Math.Abs(p.Item1 - (x0 + 30)) < 0.01 && Math.Abs(p.Item2 - (y0 + 20)) < 0.01);
	}

	[Fact]
	public void AFootprintAcrossTheAntimeridianIsAMultiPolygonAndTheOldWriterIsGone()
	{
		const string crs = "EPSG:32660";
		double[] xy = new[] { (179.99, 64.0), (-179.99, 64.0), (-179.99, 64.01), (179.99, 64.01) }.SelectMany(c => { var (x, y) = ModelCrs.FromLonLat(crs, c.Item1, c.Item2); return new[] { x, y }; }).ToArray();
		string json = FootprintGeoJson.Build(crs, new[] { ("pond", xy) }, out int count);
		Assert.Equal(1, count);
		using JsonDocument doc = JsonDocument.Parse(json);
		Assert.Equal("MultiPolygon", doc.RootElement.GetProperty("features")[0].GetProperty("geometry").GetProperty("type").GetString());
		// a polygon with fewer than three corners is left out
		string none = FootprintGeoJson.Build(crs, new[] { ("line", new[] { 1.0, 2.0, 3.0, 4.0 }) }, out int zero);
		Assert.Equal(0, zero);
		// the command no longer writes the file itself with the legacy member
		string repo = AppContext.BaseDirectory;
		while (repo != null && !System.IO.File.Exists(System.IO.Path.Combine(repo, "Terrain.sln")))
		{
			repo = System.IO.Path.GetDirectoryName(repo);
		}
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(repo, "src", "Terra.Plugin", "Terra.Plugin", "TerrainFootprint.cs"));
		Assert.DoesNotContain("urn:ogc:def:crs", src);
		Assert.DoesNotContain("\\\"crs\\\"", src);
		Assert.Contains("FootprintGeoJson.Build", src);
	}
}
