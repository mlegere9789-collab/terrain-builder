using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class TileSelectorTests
{
	private static GeoBox Around(double lat, double lon, double m = 500)
	{
		return GeoBox.Around(lat, lon, m, m);
	}

	// ------------------------------------------------------------------ STAC (swisstopo, Natural Resources Canada) with recorded real answers

	[Fact]
	public async Task SwisstopoStacKeepsNewestPerTileAndTheRightAsset()
	{
		// the recorded answer was cut at 3 items and carries a "next" link: the second page is empty
		FakeHttp http = new FakeHttp().When(u => u.Contains("cursor="), "{\"type\":\"FeatureCollection\",\"features\":[]}").When(u => u.Contains("swissalti3d/items"), Fx.Text("swiss_alti3d_items.json"));
		TileSelection s = await TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(46.9475, 7.440), Fx.Online(http));
		Assert.Equal(2, s.Requests);
		Assert.Equal(2, s.Tiles.Count); // three items: two tiles, one of them in two years
		TileRef t = s.Tiles.Single(x => x.Id.EndsWith("2599-1199", StringComparison.Ordinal));
		Assert.Equal("swissalti3d_2025_2599-1199", t.Id); // the 2025 version replaces the 2019 one
		Assert.EndsWith("_0.5_2056_5728.tif", t.Url);
		Assert.StartsWith("https://data.geo.admin.ch/", t.Url);
		Assert.Equal("EPSG:2056", t.Crs);
		Assert.Equal(64, t.Sha256.Length);
		Assert.Matches("^[0-9a-f]{64}$", t.Sha256);
		Assert.Equal("2025", t.Date.Substring(0, 4));
		Assert.NotNull(t.Box);
		Assert.True(t.Box.Value.ContainsPoint(46.946, 7.43));
		Assert.Contains("bbox=7.43", http.Requested[0]);
		Assert.Contains("limit=100", http.Requested[0]);
		Assert.Equal("TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (AnyPlace data finder)", http.Headers[http.Requested[0]]["User-Agent"]);
	}

	[Fact]
	public async Task SwisstopoPointCloudAndBuildingsPickTheirAssets()
	{
		FakeHttp http = new FakeHttp().When(u => u.Contains("cursor="), "{\"type\":\"FeatureCollection\",\"features\":[]}").When(u => u.Contains("swisssurface3d/items"), Fx.Text("swiss_surface3d_items.json"));
		TileSelection s = await TileSelector.SelectAsync(Fx.P("ch-swisstopo-surface3d-pointcloud"), Around(46.9475, 7.440), Fx.Online(http));
		Assert.Single(s.Tiles);
		Assert.EndsWith(".las.zip", s.Tiles[0].Url);
		Assert.Equal(ProviderKind.Lidar, s.Tiles[0].Kind);
	}

	[Fact]
	public async Task CanadaStacFollowsNextLinkAndPicksTheTerrainAsset()
	{
		string page1 = Fx.Text("canada_hrdem_items.json");
		string page2 = "{\"type\":\"FeatureCollection\",\"features\":[],\"links\":[]}";
		FakeHttp http = new FakeHttp().When(u => u.Contains("token=next"), page2).When(u => u.Contains("hrdem-lidar/items"), page1);
		TileSelection s = await TileSelector.SelectAsync(Fx.P("ca-nrcan-hrdem"), Around(45.425, -75.695), Fx.Online(http));
		Assert.Equal(2, s.Requests);
		Assert.Contains("token=next", http.Requested[1]);
		Assert.Single(s.Tiles);
		Assert.Contains("dtm", s.Tiles[0].Url, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("dsm", s.Tiles[0].Url, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task StacPageLimitIsReportedNotHidden()
	{
		string page = Fx.Text("canada_hrdem_items.json");
		FakeHttp http = new FakeHttp().When(u => true, page);
		Provider p = Fx.P("ca-nrcan-hrdem");
		Provider q = new Provider { Id = p.Id, Name = p.Name, Countries = p.Countries, Bbox = p.Bbox, Kinds = p.Kinds, Access = p.Access, Endpoint = p.Endpoint, Crs = p.Crs, Licence = p.Licence, Credit = p.Credit, Params = new Dictionary<string, string>(p.Params) { ["maxPages"] = "2" } };
		TileSelection s = await TileSelector.SelectAsync(q, Around(45.425, -75.695), Fx.Online(http));
		Assert.True(s.Truncated);
		Assert.Equal(2, s.Requests);
		Assert.Contains(s.Warnings, w => w.Code == "E1045");
	}

	[Fact]
	public async Task AntimeridianBoxSearchesBothSides()
	{
		FakeHttp http = new FakeHttp().When(u => true, "{\"type\":\"FeatureCollection\",\"features\":[]}");
		Provider p = new Provider { Id = "t", Name = "t", Countries = new[] { "XX" }, Kinds = new[] { "Dem" }, Access = "Stac", Endpoint = "https://stac.example.test/items", Params = new Dictionary<string, string>() };
		TileSelection s = await TileSelector.SelectAsync(p, new GeoBox(179.5, -17.5, -179.5, -16.5), Fx.Online(http));
		Assert.Equal(2, http.Requested.Count);
		Assert.Contains("bbox=179.5000000,-17.5000000,180.0000000", http.Requested[0]);
		Assert.Contains("bbox=-180.0000000,-17.5000000,-179.5000000", http.Requested[1]);
		Assert.Empty(s.Tiles);
	}

	// ------------------------------------------------------------------ directory index (NRW), bucket listing (Scotland), GeoJSON outlines (USGS)

	[Fact]
	public async Task NrwIndexFindsTheTilesOfTheArea()
	{
		FakeHttp http = new FakeHttp().When(u => u.Contains("dgm1_tiff"), Fx.Text("nrw_dgm1_head.xml"));
		(double lat, double lon) = UtmGrid.ToLonLat(new UtmGrid.Position(32, false, 280500, 5652500));
		TileSelection s = await TileSelector.SelectAsync(Fx.P("de-nrw-dgm1"), Around(lat, lon, 400), Fx.Online(http));
		Assert.Single(s.Tiles);
		Assert.StartsWith("dgm1_32_280_5652_1_nw", s.Tiles[0].Id);
		Assert.EndsWith(".tif", s.Tiles[0].Url);
		Assert.StartsWith("https://www.opengeodata.nrw.de/produkte/geobasis/hm/dgm1_tiff/dgm1_tiff/", s.Tiles[0].Url);
		Assert.True(s.Tiles[0].SizeBytes > 1000000);
		Assert.Equal("EPSG:25832", s.Tiles[0].Crs);
		// an area on the corner of four tiles gets four
		(double lat2, double lon2) = UtmGrid.ToLonLat(new UtmGrid.Position(32, false, 281000, 5653000));
		TileSelection s4 = await TileSelector.SelectAsync(Fx.P("de-nrw-dgm1"), Around(lat2, lon2, 100), Fx.Online(new FakeHttp().When(u => true, Fx.Text("nrw_dgm1_head.xml"))));
		Assert.Equal(4, s4.Tiles.Count);
		Assert.Equal(new[] { "280", "280", "281", "281" }, s4.Tiles.Select(t => t.Id.Split('_')[2]).OrderBy(x => x, StringComparer.Ordinal).ToArray().Take(2).Concat(s4.Tiles.Select(t => t.Id.Split('_')[2]).OrderBy(x => x, StringComparer.Ordinal).Skip(2)).ToArray());
	}

	[Fact]
	public void DirectoryIndexKeepsTheNewestYear()
	{
		Provider p = Fx.P("de-nrw-dgm1");
		string xml = "<opengeodata><datasets><dataset><files>"
			+ "<file name=\"dgm1_32_300_5600_1_nw_2019.tif\" size=\"10\" />"
			+ "<file name=\"dgm1_32_300_5600_1_nw_2022.tif\" size=\"20\" />"
			+ "<file name=\"dgm1_32_300_5600_1_nw_2021.tif\" size=\"30\" />"
			+ "<file name=\"dgm1_32_301_5600_1_nw_2022.tif\" size=\"40\" />"
			+ "<file name=\"readme.txt\" size=\"1\" />"
			+ "</files></dataset></datasets></opengeodata>";
		List<(string Name, long Size)> files = IndexSelectors.ParseDirectoryXml(xml, p);
		Assert.Equal(5, files.Count);
		(double lat, double lon) = UtmGrid.ToLonLat(new UtmGrid.Position(32, false, 300500, 5600500));
		TileSelection s = IndexSelectors.FilterByName(p, Around(lat, lon, 200), ProviderKind.Dem, new List<Msg>(), 1,
			files.Select(f => (f.Name, f.Size, "https://x.test/" + f.Name)), new System.Text.RegularExpressions.Regex(p.Param("nameRegex")));
		Assert.Single(s.Tiles);
		Assert.Equal("dgm1_32_300_5600_1_nw_2022.tif", s.Tiles[0].Id);
		Assert.Equal(20, s.Tiles[0].SizeBytes);
	}

	[Fact]
	public void DirectoryIndexRefusesDoctypeAndBrokenXml()
	{
		Provider p = Fx.P("de-nrw-dgm1");
		Assert.Throws<TerraException>(() => IndexSelectors.ParseDirectoryXml("<!DOCTYPE x [<!ENTITY a \"b\">]><x/>", p));
		TerraException ex = Assert.Throws<TerraException>(() => IndexSelectors.ParseDirectoryXml("<opengeodata><file name=", p));
		Assert.Equal("E1045", ex.Msg.Code);
	}

	[Fact]
	public async Task ScotlandGridTilesComeFromTheBucketListingAndOsGridNames()
	{
		FakeHttp http = new FakeHttp().When(u => u.Contains("list-type=2"), Fx.Text("scotland_phase1_list.xml"));
		(double x, double y, double size) = OsGrid.Parse("HY20");
		Assert.Equal(10000.0, size);
		Projector pr = new Projector("EPSG:27700");
		(double lon, double lat) = pr.ToLonLat(x + 5000, y + 5000);
		TileSelection s = await TileSelector.SelectAsync(Fx.P("gb-scotland-lidar-phase-1-dtm"), Around(lat, lon, 1000), Fx.Online(http));
		Assert.Single(s.Tiles);
		Assert.Equal("lidar/phase-1/dtm/27700/gridded/HY20_1M_DTM_PHASE1.tif", s.Tiles[0].Id);
		Assert.Equal("https://srsp-open-data.s3.eu-west-2.amazonaws.com/lidar/phase-1/dtm/27700/gridded/HY20_1M_DTM_PHASE1.tif", s.Tiles[0].Url);
		Assert.True(s.Tiles[0].SizeBytes > 1000000);
		Assert.Contains("prefix=lidar%2Fphase-1%2Fdtm%2F27700%2Fgridded%2F", http.Requested[0]);
	}

	[Fact]
	public void BucketListingParsesKeysSizesAndContinuation()
	{
		string xml = "<ListBucketResult xmlns=\"http://s3.amazonaws.com/doc/2006-03-01/\"><NextContinuationToken>abc+/=</NextContinuationToken><Contents><Key>a/b.tif</Key><Size>12</Size></Contents><Contents><Key>a/c.tif</Key><Size>34</Size></Contents></ListBucketResult>";
		(List<(string Key, long Size)> keys, string next) = IndexSelectors.ParseS3List(xml, Fx.P("gb-scotland-lidar-phase-1-dtm"));
		Assert.Equal(2, keys.Count);
		Assert.Equal(("a/c.tif", 34L), keys[1]);
		Assert.Equal("abc+/=", next);
	}

	[Fact]
	public async Task BucketListingPagesAreFollowedAndCapped()
	{
		string page1 = "<ListBucketResult><NextContinuationToken>t1</NextContinuationToken><Contents><Key>lidar/phase-1/dtm/27700/gridded/NT27_1M_DTM_PHASE1.tif</Key><Size>5</Size></Contents></ListBucketResult>";
		string page2 = "<ListBucketResult><Contents><Key>lidar/phase-1/dtm/27700/gridded/NT37_1M_DTM_PHASE1.tif</Key><Size>6</Size></Contents></ListBucketResult>";
		FakeHttp http = new FakeHttp().When(u => u.Contains("continuation-token=t1"), page2).When(u => u.Contains("list-type=2"), page1);
		Projector pr = new Projector("EPSG:27700");
		(double lon, double lat) = pr.ToLonLat(335000, 675000);
		GeoBox area = new GeoBox(lon - 0.1, lat - 0.05, lon + 0.1, lat + 0.05);
		TileSelection s = await TileSelector.SelectAsync(Fx.P("gb-scotland-lidar-phase-1-dtm"), area, Fx.Online(http));
		Assert.Equal(2, s.Requests);
		Assert.Equal(2, s.Tiles.Count);
		Assert.False(s.Truncated);
	}

	[Theory]
	[InlineData("TQ", 500000, 100000, 100000)]
	[InlineData("NT", 300000, 600000, 100000)]
	[InlineData("NT27", 320000, 670000, 10000)]
	[InlineData("HY20", 320000, 1000000, 10000)]
	[InlineData("SU", 400000, 100000, 100000)]
	[InlineData("NS16NE", 215000, 665000, 5000)]
	[InlineData("NN80SW", 280000, 700000, 5000)]
	[InlineData("HY2407", 324000, 1007000, 1000)]
	[InlineData("SV", 0, 0, 100000)]
	[InlineData("HP", 400000, 1200000, 100000)]
	public void OsGridParsesKnownSquares(string reference, double x, double y, double size)
	{
		(double gx, double gy, double gs) = OsGrid.Parse(reference);
		Assert.Equal(x, gx);
		Assert.Equal(y, gy);
		Assert.Equal(size, gs);
		if (reference.Length <= 6 && !reference.EndsWith("E") && !reference.EndsWith("W"))
		{
			Assert.StartsWith(reference.Substring(0, 2), OsGrid.Format(gx + 1, gy + 1, size));
		}
	}

	[Fact]
	public void OsGridFormatRoundTrips()
	{
		for (double x = 0; x < 700000; x += 53000)
		{
			for (double y = 0; y < 1300000; y += 61000)
			{
				string r = OsGrid.Format(x, y, 10000);
				(double gx, double gy, double gs) = OsGrid.Parse(r);
				Assert.True(x >= gx && x < gx + gs && y >= gy && y < gy + gs, r);
			}
		}
	}

	[Theory]
	[InlineData("")]
	[InlineData("I1")]
	[InlineData("NT2")]
	[InlineData("NT2A")]
	public void OsGridRefusesBadReferences(string r)
	{
		Assert.Throws<FormatException>(() => OsGrid.Parse(r));
	}

	[Fact]
	public async Task UsgsProjectsComeFromTheOutlineFile()
	{
		string json = Fx.Text("usgs_3dep_resources_trimmed.geojson");
		FakeHttp http = new FakeHttp().When(u => u.Contains("resources.geojson"), json);
		TileSelection austin = await TileSelector.SelectAsync(Fx.P("us-usgs-3dep-ept"), Around(30.2672, -97.7431, 1000), Fx.Online(http));
		Assert.Single(austin.Tiles);
		Assert.Equal("USGS_LPC_TX_Central_B1_2017_LAS_2019", austin.Tiles[0].Id);
		Assert.EndsWith("/ept.json", austin.Tiles[0].Url);
		TileSelection seattle = await TileSelector.SelectAsync(Fx.P("us-usgs-3dep-ept"), Around(47.60, -122.33, 1000), Fx.Online(http));
		Assert.Contains(seattle.Tiles, t => t.Id == "WA_KingCo_1_2021");
		TileSelection sea = await TileSelector.SelectAsync(Fx.P("us-usgs-3dep-ept"), Around(35.0, -150.0, 1000), Fx.Online(http));
		Assert.Empty(sea.Tiles);
	}

	[Fact]
	public void PolygonBoxIntersectionHandlesAllCases()
	{
		List<(double X, double Y)> ring = new List<(double, double)> { (0, 0), (10, 0), (10, 10), (0, 10), (0, 0) };
		Assert.True(GeoJsonGeometry.RingTouchesBox(ring, new GeoBox(4, 4, 6, 6))); // box inside, no polygon vertex in box
		Assert.True(GeoJsonGeometry.RingTouchesBox(ring, new GeoBox(-5, -5, 5, 5))); // overlap at the corner
		Assert.True(GeoJsonGeometry.RingTouchesBox(ring, new GeoBox(-5, 4, 15, 6))); // a band crossing the whole polygon (edges cross only)
		Assert.True(GeoJsonGeometry.RingTouchesBox(ring, new GeoBox(-5, -5, 15, 15))); // polygon inside the box
		Assert.False(GeoJsonGeometry.RingTouchesBox(ring, new GeoBox(11, 4, 12, 6)));
		// L shaped polygon: the box sits in the notch
		List<(double X, double Y)> l = new List<(double, double)> { (0, 0), (10, 0), (10, 4), (4, 4), (4, 10), (0, 10), (0, 0) };
		Assert.False(GeoJsonGeometry.RingTouchesBox(l, new GeoBox(6, 6, 9, 9)));
		Assert.True(GeoJsonGeometry.RingTouchesBox(l, new GeoBox(3, 3, 5, 5)));
	}

	// ------------------------------------------------------------------ static STAC (LINZ)

	private FakeHttp NzHttp()
	{
		const string root = "https://nz-elevation.s3.ap-southeast-2.amazonaws.com/";
		return new FakeHttp().When(u => u.StartsWith(root, StringComparison.Ordinal), u =>
		{
			string rel = u.Substring(root.Length);
			try
			{
				return Fx.Text("nz/" + (rel == "catalog.json" ? "catalog.json" : rel));
			}
			catch (InvalidOperationException)
			{
				return null;
			}
		});
	}

	[Fact]
	public async Task NewZealandStaticCatalogueWalksOnlyWhatOverlaps()
	{
		FakeHttp http = NzHttp();
		TileSelection s = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), Around(-36.20, 174.44, 300), Fx.Online(http));
		Assert.NotEmpty(s.Tiles);
		Assert.All(s.Tiles, t => Assert.StartsWith("AY30_10000_", t.Id));
		Assert.All(s.Tiles, t => Assert.EndsWith(".tiff", t.Url));
		Assert.All(s.Tiles, t => Assert.StartsWith("https://nz-elevation.s3.ap-southeast-2.amazonaws.com/auckland/auckland-north_2016-2018/dem_1m/2193/", t.Url));
		Assert.All(s.Tiles, t => Assert.Equal(64, t.Sha256.Length));
		Assert.DoesNotContain(http.Requested, u => u.Contains("/dsm_1m/")); // the collection filter keeps surface models out of a terrain search
		Assert.DoesNotContain(http.Requested, u => u.Contains("hutt-city") && !u.EndsWith("collection.json", StringComparison.Ordinal)); // the other region's items are never fetched
		Assert.True(s.Tiles.All(t => t.Box.Value.Intersects(Around(-36.20, 174.44, 300))));
	}

	[Fact]
	public async Task NewZealandCatalogueReadsAreCachedOnDisk()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-anyplace-" + Guid.NewGuid().ToString("N"));
		try
		{
			FakeHttp http = NzHttp();
			SelectionContext ctx = Fx.Online(http);
			ctx.CacheDir = dir;
			TileSelection a = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), Around(-36.20, 174.44, 300), ctx);
			int first = http.Requested.Count;
			Assert.True(first >= 3);
			FakeHttp http2 = NzHttp();
			SelectionContext ctx2 = Fx.Online(http2);
			ctx2.CacheDir = dir;
			TileSelection b = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), Around(-36.20, 174.44, 300), ctx2);
			Assert.Empty(http2.Requested);
			Assert.Equal(a.Tiles.Select(t => t.Url), b.Tiles.Select(t => t.Url));
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Fact]
	public async Task RequestCapStopsALargeCatalogueWalkAndSaysSo()
	{
		FakeHttp http = NzHttp();
		SelectionContext ctx = Fx.Online(http);
		ctx.MaxRequests = 2;
		TileSelection s = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), Around(-36.20, 174.44, 300), ctx);
		Assert.True(s.Truncated);
		Assert.Equal(2, http.Requested.Count);
		Assert.Contains(s.Warnings, w => w.Code == "E1045");
	}

	// ------------------------------------------------------------------ USGS National Map products

	[Fact]
	public async Task NationalMapProductsAreParsed()
	{
		FakeHttp http = new FakeHttp().When(u => u.Contains("tnmaccess"), Fx.Text("tnm_products.json"));
		TileSelection s = await TileSelector.SelectAsync(Fx.P("us-usgs-3dep-dem1m"), Around(30.265, -97.745, 1000), Fx.Online(http));
		Assert.Single(s.Tiles);
		TileRef t = s.Tiles[0];
		Assert.EndsWith("USGS_one_meter_x62y335_TX_Central_B1_2017.tif", t.Url);
		Assert.Equal(392324710L, t.SizeBytes);
		Assert.Contains("datasets=Digital%20Elevation%20Model%20%28DEM%29%201%20meter", http.Requested[0].Replace("(", "%28").Replace(")", "%29"));
		Assert.Contains("prodFormats=GeoTIFF", http.Requested[0]);
	}

	// ------------------------------------------------------------------ names computed offline

	[Fact]
	public async Task ProjectedGridNamesNeedNoInternet()
	{
		Provider p = new Provider
		{
			Id = "test-ign-like", Name = "grid", Countries = new[] { "FR" }, Kinds = new[] { "Lidar" }, Access = "Grid", Crs = "EPSG:2154",
			Endpoint = "https://example.test/lidar/LHD_FXX_{xkm:0000}_{ykm:0000}_PTS.copc.laz", Bbox = new double[] { -5.5, 41.2, 9.8, 51.2 },
			Params = new Dictionary<string, string> { ["tileSizeM"] = "1000", ["anchor"] = "nw", ["tileCrs"] = "EPSG:2154" }
		};
		Projector pr = new Projector("EPSG:2154");
		(double lon, double lat) = pr.ToLonLat(1059291.97, 6305807.22);
		TileSelection s = await TileSelector.SelectAsync(p, Around(lat, lon, 100), new SelectionContext());
		Assert.Equal(0, s.Requests);
		Assert.Single(s.Tiles);
		Assert.Equal("https://example.test/lidar/LHD_FXX_1059_6306_PTS.copc.laz", s.Tiles[0].Url); // north-west corner in km
		(double lon2, double lat2) = pr.ToLonLat(1060000, 6306000);
		TileSelection four = await TileSelector.SelectAsync(p, Around(lat2, lon2, 100), new SelectionContext());
		Assert.Equal(new[] { "x1059000_y6306000", "x1059000_y6307000", "x1060000_y6306000", "x1060000_y6307000" }.Length, four.Tiles.Count);
		Assert.Equal(new[] { "1059_6306", "1059_6307", "1060_6306", "1060_6307" }, four.Tiles.Select(t => System.Text.RegularExpressions.Regex.Match(t.Url, "FXX_(\\d+_\\d+)").Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray());
	}

	[Fact]
	public async Task GridWithSouthWestAnchorAndLargeAreaIsCapped()
	{
		Provider p = new Provider
		{
			Id = "test-sw", Name = "grid", Countries = new[] { "CH" }, Kinds = new[] { "Dem" }, Access = "Grid", Crs = "EPSG:2056", Bbox = new double[] { 5.9, 45.8, 10.5, 47.9 },
			Endpoint = "https://example.test/t_{xkm}-{ykm}.tif", Params = new Dictionary<string, string> { ["tileSizeM"] = "1000", ["anchor"] = "sw", ["maxTiles"] = "10" }
		};
		Projector pr = new Projector("EPSG:2056");
		(double lon, double lat) = pr.ToLonLat(2600500, 1199500);
		TileSelection s = await TileSelector.SelectAsync(p, Around(lat, lon, 200), new SelectionContext());
		Assert.Equal("https://example.test/t_2600-1199.tif", s.Tiles.Single().Url);
		TileSelection big = await TileSelector.SelectAsync(p, new GeoBox(7.0, 46.5, 8.0, 47.0), new SelectionContext());
		Assert.True(big.Truncated);
		Assert.Equal(10, big.Tiles.Count);
	}

	[Theory]
	[InlineData(-1.2921, 36.8219, "xx-copernicus-glo30", "Copernicus_DSM_COG_10_S02_00_E036_00_DEM")] // Nairobi
	[InlineData(-33.0472, -71.6127, "xx-copernicus-glo30", "Copernicus_DSM_COG_10_S34_00_W072_00_DEM")] // Valparaiso
	[InlineData(52.0907, 5.1214, "xx-copernicus-glo30", "Copernicus_DSM_COG_10_N52_00_E005_00_DEM")] // Utrecht
	[InlineData(35.0116, 135.7681, "xx-copernicus-glo30", "Copernicus_DSM_COG_10_N35_00_E135_00_DEM")] // Kyoto
	[InlineData(46.9481, 7.4474, "xx-srtm-skadi", "N46E007.hgt.gz")] // Bern
	[InlineData(-33.0472, -71.6127, "xx-srtm-skadi", "S34W072.hgt.gz")]
	[InlineData(30.2672, -97.7431, "us-usgs-3dep-dem13", "USGS_13_n31w098.tif")] // Austin: named by its north-west corner
	public async Task DegreeTilesAreNamedLikeTheirServers(double lat, double lon, string provider, string expected)
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P(provider), Around(lat, lon, 1000), new SelectionContext());
		Assert.Equal(0, s.Requests);
		Assert.Single(s.Tiles);
		Assert.Contains(expected, s.Tiles[0].Url);
		Assert.True(s.Tiles[0].Box.Value.ContainsPoint(lat, lon));
	}

	[Fact]
	public async Task DegreeTilesAcrossTheEquatorGreenwichAndAntimeridian()
	{
		Provider p = Fx.P("xx-copernicus-glo30");
		TileSelection eq = await TileSelector.SelectAsync(p, new GeoBox(-0.5, -0.5, 0.5, 0.5), new SelectionContext());
		Assert.Equal(4, eq.Tiles.Count);
		Assert.Equal(new[] { "N00E000", "N00W001", "S01E000", "S01W001" }, eq.Tiles.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray());
		TileSelection am = await TileSelector.SelectAsync(p, new GeoBox(179.5, -17.5, -179.5, -16.5), new SelectionContext());
		Assert.Equal(new[] { "S17E179", "S17W180", "S18E179", "S18W180" }, am.Tiles.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray());
		Assert.Contains("S18_00_W180_00", am.Tiles.Single(t => t.Id == "S18W180").Url);
	}

	[Fact]
	public async Task DegreeTilesRespectTheCoverageOfTheProvider()
	{
		// SRTM stops at 60 N: Longyearbyen (78 N) has no SRTM tile, the Copernicus tile exists
		TileSelection srtm = await TileSelector.SelectAsync(Fx.P("xx-srtm-skadi"), Around(78.2232, 15.6267, 1000), new SelectionContext());
		Assert.Empty(srtm.Tiles);
		Assert.Contains(srtm.Warnings, w => w.Code == "E1043");
		TileSelection cop = await TileSelector.SelectAsync(Fx.P("xx-copernicus-glo30"), Around(78.2232, 15.6267, 1000), new SelectionContext());
		Assert.Single(cop.Tiles);
		Assert.Contains("N78_00_E015_00", cop.Tiles[0].Url);
	}

	[Fact]
	public void SlippyTilesMatchTheStandardNumbering()
	{
		Assert.Equal((511, 340), GridSelectors.TileOf(51.5074, -0.1278, 10)); // London, the textbook example
		Assert.Equal((0, 0), GridSelectors.TileOf(85.0, -179.99, 1));
		Assert.Equal((1, 1), GridSelectors.TileOf(-85.0, 179.99, 1));
		GeoBox b = GridSelectors.TileBox(511, 340, 10);
		Assert.True(b.ContainsPoint(51.5074, -0.1278));
		Assert.Equal(0.3515625, b.Width, 9);
	}

	[Fact]
	public async Task MapTilesPickTheFinestZoomThatFitsTheTileBudget()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("xx-aws-terrain-terrarium"), Around(51.5074, -0.1278, 2000), new SelectionContext());
		Assert.NotEmpty(s.Tiles);
		Assert.True(s.Tiles.Count <= 64);
		Assert.StartsWith("15/", s.Tiles[0].Id);
		Assert.StartsWith("https://s3.amazonaws.com/elevation-tiles-prod/terrarium/15/", s.Tiles[0].Url);
		TileSelection wide = await TileSelector.SelectAsync(Fx.P("xx-aws-terrain-terrarium"), new GeoBox(-10, 40, 10, 60), new SelectionContext());
		Assert.True(wide.Tiles.Count <= 64);
		Assert.True(int.Parse(wide.Tiles[0].Id.Split('/')[0]) < 8);
		TileSelection am = await TileSelector.SelectAsync(Fx.P("jp-gsi-dem"), new GeoBox(179.0, 40, -179.0, 41), new SelectionContext());
		Assert.NotNull(am); // outside Japan: nothing, with a warning, no crash
		Assert.Empty(am.Tiles);
	}

	[Fact]
	public async Task WebCoverageRequestsAreCutIntoPixelAlignedBlocks()
	{
		Provider p = Fx.P("nl-pdok-ahn-dtm");
		Projector pr = new Projector("EPSG:28992");
		(double lon, double lat) = pr.ToLonLat(155000, 463000);
		TileSelection s = await TileSelector.SelectAsync(p, Around(lat, lon, 1000), new SelectionContext());
		Assert.Equal(0, s.Requests);
		Assert.Single(s.Tiles);
		string u = s.Tiles[0].Url;
		Assert.StartsWith("https://service.pdok.nl/rws/ahn/wcs/v1_0?SERVICE=WCS&VERSION=2.0.1&REQUEST=GetCoverage&COVERAGEID=dtm_05m", u);
		Assert.Contains("FORMAT=image%2Ftiff", u);
		Assert.Contains("SUBSET=x(", u);
		Assert.Contains("SUBSET=y(", u);
		System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(u, "SUBSET=x\\(([\\d.]+),([\\d.]+)\\)&SUBSET=y\\(([\\d.]+),([\\d.]+)\\)");
		Assert.True(m.Success, u);
		double x0 = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
		double x1 = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
		double y0 = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
		double y1 = double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
		Assert.True(x0 <= 155000 - 400 && x1 >= 155000 + 400 && y0 <= 463000 - 400 && y1 >= 463000 + 400);
		Assert.Equal(0.0, (x0 * 2) % 1.0); // multiples of the 0.5 m pixel
		Assert.Equal(0.0, (y1 * 2) % 1.0);
		TileSelection big = await TileSelector.SelectAsync(p, Around(lat, lon, 5000), new SelectionContext());
		Assert.InRange(big.Tiles.Count, 4, 16); // 5 km at 0.5 m is more than one 4000 x 4000 pixel request
		Assert.All(big.Tiles, t => Assert.True(t.Url.Length > 100));
	}

	[Fact]
	public async Task WebCoverageHugeAreaIsTruncatedWithAWarning()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("nl-pdok-ahn-dtm"), new GeoBox(4.0, 51.5, 6.0, 53.0), new SelectionContext());
		Assert.True(s.Truncated);
		Assert.Equal(100, s.Tiles.Count);
		Assert.Contains(s.Warnings, w => w.Code == "E1045");
	}

	[Fact]
	public async Task BoxRequestsBuildOneAddressAndGuardTheAreaAndKey()
	{
		Provider osm = Fx.P("xx-osm-overpass");
		TileSelection s = await TileSelector.SelectAsync(osm, Around(52.0907, 5.1214, 1000), new SelectionContext());
		Assert.Single(s.Tiles);
		Assert.Contains("overpass-api.de", s.Tiles[0].Url);
		Assert.Contains("%28way%5B%22building%22%5D%2852.0", s.Tiles[0].Url.Replace("(", "%28"));
		TileSelection big = await TileSelector.SelectAsync(osm, Around(52.0907, 5.1214, 10000), new SelectionContext());
		Assert.True(big.Truncated);
		Assert.Empty(big.Tiles);
		Assert.Contains(big.Warnings, w => w.Code == "E1045");
		Provider ot = Fx.P("xx-opentopography-globaldem");
		TileSelection nokey = await TileSelector.SelectAsync(ot, Around(-1.2921, 36.8219, 5000), new SelectionContext());
		Assert.True(nokey.NeedsKey);
		Assert.Contains("{key}", nokey.Tiles.Single().Url);
		SelectionContext withKey = new SelectionContext();
		withKey.ApiKeys[ot.Id] = "abc123";
		TileSelection ok = await TileSelector.SelectAsync(ot, Around(-1.2921, 36.8219, 5000), withKey);
		Assert.False(ok.NeedsKey);
		// the key itself is never in the stored address: the downloader puts it in for the request only
		Assert.Contains("API_Key=" + TileDownloader.KeyPlaceholder, ok.Tiles.Single().Url);
		Assert.DoesNotContain("abc123", ok.Tiles.Single().Url);
		Assert.Contains("demtype=COP30", ok.Tiles.Single().Url);
		TileSelection am = await TileSelector.SelectAsync(osm, new GeoBox(179.999, -0.001, -179.999, 0.001), new SelectionContext());
		Assert.Equal(2, am.Tiles.Count);
	}

	[Fact]
	public async Task PortalProvidersGiveThePageNotATileList()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("de-by-opengeodata"), Around(48.1351, 11.5820, 1000), new SelectionContext());
		Assert.Empty(s.Tiles);
		Assert.StartsWith("https://", s.PortalUrl);
	}

	[Fact]
	public async Task OutsideTheCoverageIsAnE1043Not()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(-33.0, -71.6, 500), new SelectionContext { OnlineAllowed = true });
		Assert.Empty(s.Tiles);
		Assert.Contains(s.Warnings, w => w.Code == "E1043");
		Assert.Equal(0, s.Requests);
	}

	// ------------------------------------------------------------------ consent, https, errors

	[Fact]
	public async Task OnlineSearchWithoutConsentDoesNotTouchTheNetwork()
	{
		FakeHttp http = new FakeHttp().When(u => true, "{}");
		SelectionContext ctx = new SelectionContext { OnlineAllowed = false, Http = http };
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(46.9475, 7.44), ctx));
		Assert.Equal("W1044", ex.Msg.Code);
		Assert.Empty(http.Requested);
	}

	[Fact]
	public async Task PlainHttpAddressesAreRefused()
	{
		Provider p = new Provider { Id = "t", Name = "t", Countries = new[] { "XX" }, Kinds = new[] { "Dem" }, Access = "Stac", Endpoint = "http://insecure.example.test/items", Params = new Dictionary<string, string>() };
		FakeHttp http = new FakeHttp().When(u => true, "{}");
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(p, Around(10, 10), Fx.Online(http)));
		Assert.Equal("E1045", ex.Msg.Code);
		Assert.Empty(http.Requested);
	}

	[Theory]
	[InlineData("not json at all")]
	[InlineData("{\"type\":\"FeatureCollection\"}")]
	[InlineData("[1,2,3]")]
	public async Task GarbageAnswersGiveE1045(string body)
	{
		FakeHttp http = new FakeHttp().When(u => true, body);
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(46.9475, 7.44), Fx.Online(http)));
		Assert.Equal("E1045", ex.Msg.Code);
	}

	[Fact]
	public async Task ServiceErrorsGiveE1045WithTheStatus()
	{
		FakeHttp http = new FakeHttp();
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(46.9475, 7.44), Fx.Online(http)));
		Assert.Equal("E1045", ex.Msg.Code);
		Assert.Contains("404", ex.Msg.Evidence);
	}

	[Fact]
	public async Task RequestsAreThrottled()
	{
		List<TimeSpan> waits = new List<TimeSpan>();
		DateTime t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		FakeHttp http = new FakeHttp().When(u => u.Contains("token=next"), "{\"type\":\"FeatureCollection\",\"features\":[]}").When(u => true, Fx.Text("canada_hrdem_items.json"));
		SelectionContext ctx = new SelectionContext
		{
			OnlineAllowed = true, Http = http, MinIntervalSeconds = 1.5, Now = () => t,
			Delay = (d, c) => { waits.Add(d); t = t.Add(d); return Task.CompletedTask; }
		};
		await TileSelector.SelectAsync(Fx.P("ca-nrcan-hrdem"), Around(45.425, -75.695), ctx);
		Assert.Equal(2, http.Requested.Count);
		Assert.Single(waits);
		Assert.Equal(1.5, waits[0].TotalSeconds, 6);
	}

	[Fact]
	public async Task CancellationIsHonoured()
	{
		FakeHttp http = new FakeHttp().When(u => true, "{}");
		using (System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource())
		{
			cts.Cancel();
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TileSelector.SelectAsync(Fx.P("ch-swisstopo-swissalti3d"), Around(46.9475, 7.44), Fx.Online(http), cts.Token));
		}
	}

	[Fact]
	public async Task LicenceWarningForShareAlikeAndNonCommercial()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("xx-fabdem"), Around(46.9, 7.4), new SelectionContext());
		Assert.Contains(s.Warnings, w => w.Code == "W1049");
		TileSelection osm = await TileSelector.SelectAsync(Fx.P("xx-osm-overpass"), Around(52.09, 5.12), new SelectionContext());
		Assert.Contains(osm.Warnings, w => w.Code == "W1049");
		TileSelection ok = await TileSelector.SelectAsync(Fx.P("xx-copernicus-glo30"), Around(52.09, 5.12), new SelectionContext());
		Assert.DoesNotContain(ok.Warnings, w => w.Code == "W1049");
	}

	[Fact]
	public void WfsAddressesCarryTheBoxAndPage()
	{
		Provider p = Fx.P("fr-ign-lidarhd");
		string u = IndexSelectors.WfsUrl(p, new[] { 1059000.0, 6305000.0, 1060000.0, 6306000.0 }, 500, p.Param("layer"));
		Assert.StartsWith("https://data.geopf.fr/wfs/ows?SERVICE=WFS&VERSION=2.0.0&REQUEST=GetFeature&TYPENAMES=IGNF_LIDAR-HD_METADONNEE%3Ametadata", u);
		Assert.Contains("BBOX=1059000,6305000,1060000,6306000,EPSG%3A2154", u);
		Assert.Contains("STARTINDEX=500", u);
		Assert.Contains("COUNT=500", u);
	}

	[Fact]
	public async Task WfsTileIndexReadsUrlFieldsAndUpgradesHttp()
	{
		string page = "{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"Feature\",\"properties\":{\"name\":\"LHD_A\",\"url_npl\":\"http://data.geopf.fr/telechargement/a.copc.laz\"}},{\"type\":\"Feature\",\"properties\":{\"name\":\"LHD_B\",\"url_npl\":\"https://data.geopf.fr/telechargement/b.copc.laz\"}},{\"type\":\"Feature\",\"properties\":{\"name\":\"LHD_C\"}}]}";
		FakeHttp http = new FakeHttp().When(u => u.Contains("data.geopf.fr/wfs"), page);
		TileSelection s = await TileSelector.SelectAsync(Fx.P("fr-ign-lidarhd"), Around(48.8566, 2.3522, 500), Fx.Online(http));
		Assert.Equal(1, s.Requests);
		Assert.Equal(new[] { "LHD_A", "LHD_B" }, s.Tiles.Select(t => t.Id).ToArray());
		Assert.All(s.Tiles, t => Assert.StartsWith("https://data.geopf.fr/", t.Url));
	}

	[Fact]
	public async Task WfsFeatureProviderGivesOneRequestAddress()
	{
		TileSelection s = await TileSelector.SelectAsync(Fx.P("fr-ign-bdtopo"), Around(48.8566, 2.3522, 500), new SelectionContext());
		Assert.Single(s.Tiles);
		Assert.Contains("TYPENAMES=BDTOPO_V3%3Abatiment", s.Tiles[0].Url);
	}
}
