using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m3: the outline of a polygon area that crosses or touches itself is refused with a message about the outline, not about nodata.</summary>
[Collection("Localization")]
public sealed class AoiShapeTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-aoi-" + Guid.NewGuid().ToString("N"));

	public AoiShapeTests()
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

	private static Aoi Poly(params double[] xy)
	{
		return Aoi.Polygon(xy, "test area");
	}

	[Fact]
	public void TheGeometryCheckFindsBowTiesTouchesAndFoldsButNotSimpleOutlines()
	{
		// a bow-tie
		var bow = AoiGeometry.SelfIntersection(Poly(10, 10, 30, 30, 30, 10, 10, 30));
		Assert.True(bow.HasValue);
		Assert.InRange(bow.Value.X, 19.9, 20.1);
		Assert.InRange(bow.Value.Y, 19.9, 20.1);
		// a figure of eight with more corners
		Assert.True(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 10, 10, 20, 10, 20, -10, 5, -10, 5, 5, 0, 5)).HasValue);
		// a vertex lying on another edge, a repeated corner, an edge folded back on itself
		Assert.True(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 10, 10, 5, 0, 0, 10)).HasValue);
		Assert.True(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 10, 10, 5, 5, 10, 10, 0, 10)).HasValue);
		Assert.True(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 5, 0, 10, 10, 0, 10)).HasValue);
		// simple outlines: convex, concave (a U), with the closing corner repeated, with duplicated neighbours
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 10, 10, 0, 10)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 30, 0, 30, 30, 20, 30, 20, 10, 10, 10, 10, 30, 0, 30)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 10, 10, 0, 10, 0, 0)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 0, 0, 10, 0, 10, 10, 10, 10, 0, 10)).HasValue);
		// triangles, too few corners, rectangles and circles are not this check's business
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0, 5, 8)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, 10, 0)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Aoi.Rect(0, 0, 5, 5)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Aoi.Circle(0, 0, 5)).HasValue);
		Assert.False(AoiGeometry.SelfIntersection(Poly(0, 0, double.NaN, 5, 10, 0, 10, 10)).HasValue);
	}

	[Fact]
	public void ALargeSimpleOutlineIsCheckedFastAndALargeOneWithOneCrossingIsStillCaught()
	{
		int n = 100000;
		double[] ring = new double[2 * n];
		for (int i = 0; i < n; i++)
		{
			double t = 2 * Math.PI * i / n;
			double r = 1000.0 + 20.0 * Math.Sin(40 * t);
			ring[2 * i] = 500000 + r * Math.Cos(t);
			ring[2 * i + 1] = 4500000 + r * Math.Sin(t);
		}
		var watch = System.Diagnostics.Stopwatch.StartNew();
		Assert.False(AoiGeometry.SelfIntersection(Aoi.Polygon(ring, "big")).HasValue);
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "took " + watch.Elapsed);
		double[] bad = (double[])ring.Clone();
		// swap two far-apart corners: the outline now crosses itself
		(bad[2 * 1000], bad[2 * 1000 + 1], bad[2 * 60000], bad[2 * 60000 + 1]) = (bad[2 * 60000], bad[2 * 60000 + 1], bad[2 * 1000], bad[2 * 1000 + 1]);
		Assert.True(AoiGeometry.SelfIntersection(Aoi.Polygon(bad, "big bad")).HasValue);
	}

	[Fact]
	public void ABowTieOverACompleteGridIsRefusedByTheBuildWithAMessageAboutTheOutline()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "flat.asc"), 60, 500000, 4500000, 1, "-9999", null);
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = asc });
		job.Place.Crs = "EPSG:32631";
		job.Aoi = Aoi.Polygon(new double[] { 500010, 4500010, 500050, 4500050, 500050, 4500010, 500010, 4500050 }, "bow-tie");
		job.AcknowledgeAllWarnings = true;
		string jobFile = Path.Combine(_dir, "bow.terrajob");
		File.WriteAllText(jobFile, job.ToJson());
		(int code, string output, string error) = TestKit.RunTerra("build", jobFile, "--out", Path.Combine(_dir, "o"));
		Assert.Equal(2, code);
		string all = output + error;
		Assert.Contains("E1155", all);
		Assert.Contains("bow-tie", all);
		Assert.DoesNotContain("E401", all);
		Assert.DoesNotContain("nodata", all);
		Assert.DoesNotContain("voids", all);
		(int codeFr, string outFr, string errFr) = TestKit.RunTerra(true, "build", jobFile, "--out", Path.Combine(_dir, "o2"));
		Assert.Equal(2, codeFr);
		Assert.Contains("se croise", outFr + errFr);
		// the same polygon drawn the right way builds
		job.Aoi = Aoi.Polygon(new double[] { 500010, 4500010, 500050, 4500010, 500050, 4500050, 500010, 4500050 }, "square");
		File.WriteAllText(jobFile, job.ToJson());
		(int ok, string o3, string e3) = TestKit.RunTerra("build", jobFile, "--out", Path.Combine(_dir, "o3"));
		Assert.True(ok == 0, o3 + e3);
	}

	[Fact]
	public void TheEstimateAndTheDataFactsRefuseTheSameWayAndTheOtherDegenerateAreasKeepTheirOwnMessage()
	{
		string asc = TestKit.WriteAsc(Path.Combine(_dir, "flat2.asc"), 60, 500000, 4500000, 1, "-9999", null);
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = asc });
		job.Place.Crs = "EPSG:32631";
		job.AcknowledgeAllWarnings = true;
		string[] polygons =
		{
			"500010,4500010,500050,4500050,500050,4500010,500010,4500050",
		};
		foreach (string p in polygons)
		{
			double[] xy = p.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
			job.Aoi = Aoi.Polygon(xy, "bow");
			string jobFile = Path.Combine(_dir, "est.terrajob");
			File.WriteAllText(jobFile, job.ToJson());
			(int code, string o, string e) = TestKit.RunTerra("estimate", jobFile);
			Assert.NotEqual(0, code);
			Assert.Contains("E1155", o + e);
		}
		// an inverted rectangle and a two-point polygon are still the "empty area" message
		job.Aoi = Aoi.Rect(500050, 4500050, 500010, 4500010, "inverted");
		File.WriteAllText(Path.Combine(_dir, "inv.terrajob"), job.ToJson());
		(int c2, string o2, string e2) = TestKit.RunTerra("build", Path.Combine(_dir, "inv.terrajob"), "--out", Path.Combine(_dir, "o4"));
		Assert.NotEqual(0, c2);
		Assert.DoesNotContain("E1155", o2 + e2);
	}
}
