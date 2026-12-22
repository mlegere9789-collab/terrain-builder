using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Tests.AnyPlace;
using Xunit;

namespace Terra.Tests.FixAB;

/// <summary>
/// Fix round AB: every state, the District of Columbia and the five territories of the United States have their official GIS portal in the provider registry (and their LiDAR page where one exists),
/// the federal programs are listed, and the list for a place puts the state first, then the country, then the world (a place in Rutland, Massachusetts finds MassGIS first).
/// </summary>
public sealed class FixABProviderTests
{
	/// <summary>The states, the district and the territories with their capital (labelled test data: each capital is a test case, never a default).</summary>
	public static readonly (string Code, string Name, double Lat, double Lon)[] Capitals =
	{
		("AL", "Montgomery", 32.3772, -86.3000), ("AK", "Juneau", 58.3019, -134.4197), ("AZ", "Phoenix", 33.4484, -112.0740), ("AR", "Little Rock", 34.7465, -92.2896), ("CA", "Sacramento", 38.5816, -121.4944),
		("CO", "Denver", 39.7392, -104.9903), ("CT", "Hartford", 41.7658, -72.6734), ("DE", "Dover", 39.1582, -75.5244), ("FL", "Tallahassee", 30.4383, -84.2807), ("GA", "Atlanta", 33.7490, -84.3880),
		("HI", "Honolulu", 21.3069, -157.8583), ("ID", "Boise", 43.6150, -116.2023), ("IL", "Springfield", 39.7817, -89.6501), ("IN", "Indianapolis", 39.7684, -86.1581), ("IA", "Des Moines", 41.5868, -93.6250),
		("KS", "Topeka", 39.0473, -95.6752), ("KY", "Frankfort", 38.2009, -84.8733), ("LA", "Baton Rouge", 30.4515, -91.1871), ("ME", "Augusta", 44.3106, -69.7795), ("MD", "Annapolis", 38.9784, -76.4922),
		("MA", "Boston", 42.3601, -71.0589), ("MI", "Lansing", 42.7325, -84.5555), ("MN", "Saint Paul", 44.9537, -93.0900), ("MS", "Jackson", 32.2988, -90.1848), ("MO", "Jefferson City", 38.5767, -92.1735),
		("MT", "Helena", 46.5891, -112.0391), ("NE", "Lincoln", 40.8136, -96.7026), ("NV", "Carson City", 39.1638, -119.7674), ("NH", "Concord", 43.2081, -71.5376), ("NJ", "Trenton", 40.2171, -74.7429),
		("NM", "Santa Fe", 35.6870, -105.9378), ("NY", "Albany", 42.6526, -73.7562), ("NC", "Raleigh", 35.7796, -78.6382), ("ND", "Bismarck", 46.8083, -100.7837), ("OH", "Columbus", 39.9612, -82.9988),
		("OK", "Oklahoma City", 35.4676, -97.5164), ("OR", "Salem", 44.9429, -123.0351), ("PA", "Harrisburg", 40.2732, -76.8867), ("RI", "Providence", 41.8240, -71.4128), ("SC", "Columbia", 34.0007, -81.0348),
		("SD", "Pierre", 44.3683, -100.3510), ("TN", "Nashville", 36.1627, -86.7816), ("TX", "Austin", 30.2672, -97.7431), ("UT", "Salt Lake City", 40.7608, -111.8910), ("VT", "Montpelier", 44.2601, -72.5754),
		("VA", "Richmond", 37.5407, -77.4360), ("WA", "Olympia", 47.0379, -122.9007), ("WV", "Charleston", 38.3498, -81.6326), ("WI", "Madison", 43.0731, -89.4012), ("WY", "Cheyenne", 41.1400, -104.8202),
		("DC", "Washington", 38.9000, -77.0200), ("PR", "San Juan", 18.4655, -66.1057), ("VI", "Charlotte Amalie", 18.3419, -64.9307), ("GU", "Hagatna", 13.4757, 144.7489), ("AS", "Pago Pago", -14.2756, -170.7020),
		("MP", "Saipan", 15.2123, 145.7545)
	};

	private static readonly ProviderKind[] Four = { ProviderKind.Lidar, ProviderKind.Dem, ProviderKind.Imagery, ProviderKind.Buildings };

	private static string RegionOf(string code)
	{
		return "US-" + code;
	}

	[Fact]
	public void EveryStateTheDistrictAndTheFiveTerritoriesHaveAnOfficialPortalRecord()
	{
		Assert.Equal(56, Capitals.Length);
		Assert.Equal(56, Capitals.Select(c => c.Code).Distinct().Count());
		foreach ((string code, string name, double lat, double lon) in Capitals)
		{
			Provider p = ProviderRegistry.ById("us-" + code.ToLowerInvariant() + "-gis");
			Assert.True(p != null, "no portal record for " + code);
			Assert.Equal(RegionOf(code), p.Region);
			Assert.StartsWith("https://", p.Homepage);
			Assert.StartsWith("https://", p.LicenceUrl);
			Assert.Equal(AccessKind.Portal, p.AccessKind);
			Assert.All(Four, k => Assert.True(p.Supplies(k), code + " supplies " + k));
			Assert.False(string.IsNullOrWhiteSpace(p.Credit));
			Assert.Contains("see the portal", p.Licence);   // the licence text of the portal was not read: the record says so
			Assert.True(p.Covers(lat, lon), code + " portal does not cover its capital " + name);
			Assert.Equal("", p.Checked);                      // not one of these hosts answered from the build machine: 'from documentation'
		}
	}

	[Fact]
	public void TheRegionOfEveryRecordIsKnownAndItsRectangleHoldsTheCapital()
	{
		IReadOnlyList<string> known = RegionLocator.Known;
		Assert.Equal(56, known.Count);
		foreach (Provider p in ProviderRegistry.All.Where(p => p.IsRegional))
		{
			Assert.Contains(p.Region, known);
			(string code, string name, double lat, double lon) = Capitals.Single(c => RegionOf(c.Code) == p.Region);
			Assert.True(p.Coverage.ContainsPoint(lat, lon), p.Id + " rectangle misses " + name);
			Assert.Matches("^us-[a-z]{2}-", p.Id.StartsWith("us-usgs-ak", StringComparison.Ordinal) ? "us-ak-" : p.Id);
		}
	}

	[Fact]
	public void ACapitalFindsItsOwnRegionsProvidersFirstForEveryKind()
	{
		foreach ((string code, string name, double lat, double lon) in Capitals)
		{
			foreach (ProviderKind k in Four)
			{
				IReadOnlyList<Provider> list = ProviderRegistry.For(lat, lon, k);
				Assert.True(list.Count > 0, name + " " + k);
				Assert.True(list[0].Region == RegionOf(code), name + " " + k + ": first is " + list[0].Id + " (" + list[0].Region + ")");
				// state first, then the rest of the country, then the world: the group never goes back
				int tier = 0;
				foreach (Provider p in list)
				{
					int t = ProviderRegistry.Tier(p, RegionOf(code));
					Assert.True(t >= tier, name + " " + k + ": " + p.Id + " is out of order");
					tier = t;
				}
				Assert.DoesNotContain(list, p => p.IsRegional && p.Region != RegionOf(code));
			}
		}
	}

	[Fact]
	public void RutlandMassachusettsListsMassGisFirstThenTheFederalSourcesWithPlainLabels()
	{
		double lat = 42.3704;
		double lon = -71.9467;
		PlacePlan plan = PlacePlan.For(new PlaceFix(lat, lon, PlaceKind.Decimal, "42.3704 -71.9467", 1.0), 500);
		Assert.Equal("US", plan.Country);
		Assert.Equal("US-MA", plan.Region);
		IReadOnlyList<Provider> lidar = plan.Providers[ProviderKind.Lidar];
		IReadOnlyList<Provider> dem = plan.Providers[ProviderKind.Dem];
		IReadOnlyList<Provider> img = plan.Providers[ProviderKind.Imagery];
		IReadOnlyList<Provider> bld = plan.Providers[ProviderKind.Buildings];
		Assert.Equal("us-ma-lidar", lidar[0].Id);
		Assert.Contains(lidar, p => p.Id == "us-ma-gis");
		Assert.All(new[] { "us-usgs-3dep-ept", "us-usgs-tnm-lpc", "us-noaa-coastal-lidar", "us-usgs-tnm-downloads", "us-usgs-lidar-explorer", "us-usace-ncmp-topobathy" }, id => Assert.Contains(lidar, p => p.Id == id));
		Assert.Contains(dem, p => p.Id == "us-ma-lidar");
		Assert.Equal("US-MA", dem[0].Region);
		Assert.All(new[] { "us-ma-massgis-hub", "us-usgs-3dep-dem1m", "us-usgs-tnm-opr-dem", "us-usgs-3dep-dem13", "us-noaa-coastal-lidar", "xx-copernicus-glo30" }, id => Assert.Contains(dem, p => p.Id == id));
		Assert.Equal("us-ma-massgis-ortho", img[0].Id);
		Assert.Equal(AccessKind.Index, img[0].AccessKind);
		Assert.Contains(img, p => p.Id == "us-naip");
		Assert.Contains(bld, p => p.Id == "us-ma-gis");
		Assert.Contains(bld, p => p.Id == "us-ms-buildings");
		// the automatic one the plug-in can search without a person is a federal one for LiDAR and the MassGIS index for images
		Assert.Equal("us-usgs-3dep-ept", plan.Suggested(ProviderKind.Lidar).Id);
		Assert.Equal("us-ma-massgis-ortho", plan.Suggested(ProviderKind.Imagery).Id);
		// flood hazard, boundaries and the rest are listed as more data (web pages)
		Assert.All(new[] { "us-fema-nfhl", "us-census-tiger", "us-nrcs-geospatial-gateway", "us-usfs-geodata-clearinghouse", "us-nps-open-data", "us-epa-geospatial", "us-hifld-open" }, id => Assert.Contains(plan.More, p => p.Id == id));
		Assert.All(plan.More, p => Assert.Equal(ProviderKind.None, p.KindFlags));
		Assert.DoesNotContain(plan.More, p => p.IsRegional && p.Region != "US-MA");
		Assert.Contains("EPSG:26986", plan.NativeCrs);
		Assert.Contains("EPSG:2249", plan.NativeCrs);
		string en = plan.Describe(false);
		string fr = plan.Describe(true);
		Assert.Contains("Region: Massachusetts (US-MA)", en);
		Assert.Contains("Région : Massachusetts (US-MA)", fr);
		Assert.Contains("MassGIS Data: LiDAR Terrain Data", en);
		Assert.Contains("[Massachusetts, web page]", en);
		Assert.Contains("[Massachusetts, automatic]", en);
		Assert.Contains("[Massachusetts, page web]", fr);
		Assert.Contains("[Massachusetts, automatique]", fr);
		Assert.Contains("More data for this place (web pages):", en);
		Assert.Contains("Autres données pour ce lieu (pages web) :", fr);
		Assert.Contains("FEMA National Flood Hazard Layer", en);
		Assert.Contains("Flood and hazard maps", en);
		Assert.Contains("Cartes d'inondation et de risques", fr);
		Assert.True(en.IndexOf("MassGIS Data: LiDAR Terrain Data", StringComparison.Ordinal) < en.IndexOf("USGS 3DEP LiDAR point clouds", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData(42.10, -72.60, "US-MA")]   // Hampden County, Massachusetts
	[InlineData(41.90, -72.60, "US-CT")]   // Connecticut, 15 km south of the line
	[InlineData(43.30, -72.65, "US-VT")]   // west of the Connecticut River
	[InlineData(43.30, -72.15, "US-NH")]   // east of it
	[InlineData(31.00, -94.20, "US-TX")]   // east Texas
	[InlineData(31.00, -93.30, "US-LA")]   // west Louisiana
	[InlineData(46.50, -120.50, "US-WA")]
	[InlineData(44.50, -120.50, "US-OR")]
	[InlineData(40.4862, -74.4518, "US-NJ")]   // New Brunswick
	[InlineData(40.7891, -73.1350, "US-NY")]   // Long Island
	[InlineData(39.50, -77.40, "US-MD")]   // north of the Potomac
	[InlineData(38.90, -78.00, "US-VA")]   // south of it
	[InlineData(35.60, -88.80, "US-TN")]   // Jackson, Tennessee
	[InlineData(34.40, -89.50, "US-MS")]   // Oxford, Mississippi
	public void PointsOnEitherSideOfABorderGetTheirOwnNeighbour(double lat, double lon, string region)
	{
		Assert.Equal(region, RegionLocator.Locate(lat, lon));
		IReadOnlyList<Provider> dem = ProviderRegistry.For(lat, lon, ProviderKind.Dem);
		Assert.Equal(region, dem[0].Region);
		Assert.DoesNotContain(dem, p => p.IsRegional && p.Region != region);
	}

	[Fact]
	public void AreaNearAStateLineListsTheNeighbourAfterTheCountryAndTheHomeStateFirst()
	{
		// a box that straddles the Massachusetts / Connecticut line near Enfield, Connecticut
		GeoBox box = GeoBox.Around(42.003, -72.55, 6000, 6000);
		IReadOnlyList<Provider> list = ProviderRegistry.For(box, ProviderKind.Dem);
		string home = RegionLocator.Locate(box.CenterLat, box.CenterLon);
		Assert.Contains(list, p => p.Region == "US-MA");
		Assert.Contains(list, p => p.Region == "US-CT");
		int tier = 0;
		foreach (Provider p in list)
		{
			int t = ProviderRegistry.Tier(p, home);
			Assert.True(t >= tier);
			tier = t;
		}
		Assert.Equal(home, list[0].Region);
		Assert.True(list.ToList().FindIndex(p => p.Id == "us-usgs-3dep-dem1m") < list.ToList().FindIndex(p => p.Region != home && p.IsRegional));
	}

	[Theory]
	[InlineData(43.6532, -79.3832)]   // Toronto
	[InlineData(49.2827, -123.1207)]  // Vancouver
	[InlineData(32.5149, -117.0382)]  // Tijuana
	[InlineData(45.4215, -75.6972)]   // Ottawa
	[InlineData(42.9849, -81.2453)]   // London, Ontario
	[InlineData(43.1594, -79.2469)]   // St. Catharines, Ontario
	[InlineData(48.4284, -123.3656)]  // Victoria
	[InlineData(25.6866, -100.3161)]  // Monterrey
	[InlineData(-1.2921, 36.8219)]
	[InlineData(46.9481, 7.4474)]
	public void NoPlaceOutsideTheUnitedStatesGetsAStateOrTerritoryProvider(double lat, double lon)
	{
		Assert.Equal("", RegionLocator.Locate(lat, lon));
		foreach (ProviderKind k in Four)
		{
			Assert.DoesNotContain(ProviderRegistry.For(lat, lon, k), p => p.IsRegional);
			Assert.DoesNotContain(ProviderRegistry.For(GeoBox.Around(lat, lon, 500, 500), k), p => p.IsRegional);
		}
		Assert.DoesNotContain(ProviderRegistry.ForTopics(GeoBox.Around(lat, lon, 500, 500)), p => p.Countries.Contains("US") && !p.IsWorldWide);
	}

	[Fact]
	public void TheStatePlaneZonesOfTheStateAreOfferedAsChoicesAndAreKnownToTheCoordinateRegistry()
	{
		foreach (Provider p in ProviderRegistry.All.Where(p => p.Id.StartsWith("us-", StringComparison.Ordinal)))
		{
			foreach (string c in p.Param("crsChoices").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				Assert.True(Terra.Geodesy.CrsRegistry.TryGet(c, out _), p.Id + ": " + c + " is not in the coordinate registry");
			}
			if (p.Crs.Length > 0)
			{
				Assert.True(Terra.Geodesy.CrsRegistry.TryGet(p.Crs, out _), p.Id + " " + p.Crs);
			}
		}
		Assert.Equal(new[] { "EPSG:26986", "EPSG:2249", "EPSG:26919", "EPSG:26918" }, ProviderRegistry.NativeCrsChoices(42.3704, -71.9467).Take(4).ToArray());
		Assert.Contains("EPSG:32119", ProviderRegistry.NativeCrsChoices(35.7796, -78.6382));
		Assert.Contains("EPSG:3338", ProviderRegistry.NativeCrsChoices(58.3019, -134.4197));
	}

	[Fact]
	public void TopicsAreKnownWordsAndAProviderWithoutKindsIsListedUnderMoreData()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			Assert.All(p.Topics ?? new string[0], t => Assert.True(ProviderTopics.IsKnown(t), p.Id + " topic " + t));
			Assert.True(p.KindFlags != ProviderKind.None || (p.Topics != null && p.Topics.Length > 0), p.Id + " supplies nothing");
			foreach (string k in p.Kinds)
			{
				Assert.True(Enum.TryParse(k, true, out ProviderKind _), p.Id + " kind " + k);
			}
		}
		foreach (string t in ProviderTopics.Keys)
		{
			Assert.True(ProviderTopics.Name(t, false).Length > 3 && ProviderTopics.Name(t, true).Length > 3);
			Assert.NotEqual(ProviderTopics.Name(t, false), ProviderTopics.Name(t, true));
		}
		Assert.All(ProviderRegistry.All.Where(p => p.KindFlags == ProviderKind.None), p => Assert.NotEmpty(p.Topics));
	}

	[Fact]
	public void TheFederalProvidersAreListedWithPublicDomainLicenceAndTheirOwnCredit()
	{
		string[] federal = { "us-usgs-3dep-ept", "us-usgs-3dep-dem1m", "us-usgs-3dep-dem13", "us-usgs-tnm-lpc", "us-usgs-tnm-opr-dem", "us-usgs-tnm-downloads", "us-usgs-lidar-explorer", "us-noaa-coastal-lidar", "us-noaa-ngs-coastal-mapping",
			"us-noaa-ngs-emergency-response", "us-usace-ncmp-topobathy", "us-naip", "us-fsa-aerial-photography", "us-fema-nfhl", "us-fema-msc", "us-fema-openfema", "us-census-tiger", "us-nrcs-geospatial-gateway", "us-nrcs-soil-data-access",
			"us-usfs-geodata-clearinghouse", "us-blm-geoplatform", "us-nps-open-data", "us-epa-geospatial", "us-hifld-open", "us-mrlc-nlcd", "us-usgs-3dhp", "us-usgs-topoview", "xx-usgs-earthexplorer", "xx-nasa-earthdata-search" };
		foreach (string id in federal)
		{
			Provider p = ProviderRegistry.ById(id);
			Assert.True(p != null, id);
			Assert.False(p.IsRegional && id != "us-usgs-ak-ifsar5m");
			Assert.StartsWith("https://", p.Homepage);
			Assert.False(string.IsNullOrWhiteSpace(p.Credit), id);
		}
		Assert.Equal("Public domain (US Government work)", ProviderRegistry.ById("us-usgs-tnm-lpc").Licence);
		Assert.Contains("U.S. Geological Survey", ProviderRegistry.ById("us-usgs-tnm-lpc").Credit);
		Assert.Contains("FEMA", ProviderRegistry.ById("us-fema-nfhl").Name);
		// the territories are served by the federal programs too
		foreach (string iso in new[] { "PR", "VI", "GU", "AS", "MP" })
		{
			Assert.Contains(iso, ProviderRegistry.ById("us-usgs-tnm-downloads").Countries);
			Assert.Contains(iso, ProviderRegistry.ById("us-fema-nfhl").Countries);
		}
	}

	[Theory]
	[InlineData(61.2181, -149.9003, "US-AK", "us-usgs-ak-ifsar5m")]   // Anchorage: the radar elevation model of the state first (automatic)
	[InlineData(21.3069, -157.8583, "US-HI", "us-hi-gis")]
	[InlineData(18.4655, -66.1057, "US-PR", "us-pr-gis")]
	[InlineData(13.4757, 144.7489, "US-GU", "us-gu-gis")]
	[InlineData(-14.2756, -170.7020, "US-AS", "us-as-gis")]
	[InlineData(15.2123, 145.7545, "US-MP", "us-mp-gis")]
	[InlineData(18.3419, -64.9307, "US-VI", "us-vi-gis")]
	public void AlaskaHawaiiAndTheTerritoriesResolveAndAreServedByTheFederalPrograms(double lat, double lon, string region, string firstDem)
	{
		Assert.Equal(region, RegionLocator.Locate(lat, lon));
		IReadOnlyList<Provider> dem = ProviderRegistry.For(lat, lon, ProviderKind.Dem);
		Assert.Equal(firstDem, dem[0].Id);
		Assert.Contains(dem, p => p.Id == "us-usgs-tnm-opr-dem");
		Assert.Contains(ProviderRegistry.For(lat, lon, ProviderKind.Lidar), p => p.Id == "us-usgs-tnm-lpc");
		Assert.Contains(ProviderRegistry.ForTopics(GeoBox.Around(lat, lon, 500, 500)), p => p.Id == "us-fema-nfhl");
	}

	// ------------------------------------------------------------------ the two automatic finders that were read from the real services

	[Fact]
	public async Task TheMassGisImageIndexListsTheTilesOfTheAreaFromARealAnswer()
	{
		Provider p = Fx.P("us-ma-massgis-ortho");
		Assert.Equal(AccessKind.Index, p.AccessKind);
		Assert.Equal("arcgis-features", p.Param("indexFormat"));
		FakeHttp http = new FakeHttp().When(u => u.Contains("/FeatureServer/0/query?", StringComparison.Ordinal), Fx.Text("massgis_ortho_index_rutland.json"));
		GeoBox area = GeoBox.Around(42.3704, -71.9467, 500, 500);
		TileSelection s = await TileSelector.SelectAsync(p, area, Fx.Online(http), default(System.Threading.CancellationToken), ProviderKind.Imagery);
		Assert.Equal(1, s.Requests);
		Assert.NotEmpty(s.Tiles);
		Assert.All(s.Tiles, t =>
		{
			Assert.StartsWith("https://s3.dualstack.us-east-1.amazonaws.com/download.massgis.digital.mass.gov/images/coq2025_jp2/oq25_19TBG", t.Url);
			Assert.EndsWith(".zip", t.Url);
			Assert.Matches("^19TBG[0-9]{6}$", t.Id);
			Assert.NotNull(t.Box);
		});
		string asked = http.Requested.Single();
		Assert.StartsWith("https://services1.arcgis.com/hGdibHYSPO59RG1h/arcgis/rest/services/Color_2025_Aerial_Imagery_Index/FeatureServer/0/query?where=1%3D1&geometry=", asked);
		Assert.Contains("&geometryType=esriGeometryEnvelope&inSR=4326&spatialRel=esriSpatialRelIntersects&outFields=TILE_NAME%2CURL&outSR=4326&returnGeometry=true&f=geojson&resultOffset=0&resultRecordCount=1000", asked);
		// a place in Connecticut is outside the Massachusetts record: nothing is asked
		FakeHttp none = new FakeHttp().When(u => true, "{}");
		TileSelection ct = await TileSelector.SelectAsync(p, GeoBox.Around(41.7658, -72.6734, 500, 500), Fx.Online(none), default(System.Threading.CancellationToken), ProviderKind.Imagery);
		Assert.Empty(ct.Tiles);
		Assert.Empty(none.Requested);
		Assert.Contains(ct.Warnings, w => w.Code == "E1043");
	}

	[Fact]
	public async Task TheNationalMapPointCloudFinderAsksForLazFilesAndReadsTheDownloadAddresses()
	{
		Provider p = Fx.P("us-usgs-tnm-lpc");
		FakeHttp http = new FakeHttp().When(u => u.StartsWith("https://tnmaccess.nationalmap.gov/api/v1/products?", StringComparison.Ordinal), Fx.Text("tnm_lpc_rutland.json"));
		TileSelection s = await TileSelector.SelectAsync(p, GeoBox.Around(42.3704, -71.9467, 500, 500), Fx.Online(http), default(System.Threading.CancellationToken), ProviderKind.Lidar);
		Assert.Equal(3, s.Tiles.Count);
		Assert.All(s.Tiles, t =>
		{
			Assert.StartsWith("https://rockyweb.usgs.gov/vdelivery/Datasets/Staged/Elevation/LPC/Projects/", t.Url);
			Assert.EndsWith(".laz", t.Url);
		});
		string asked = http.Requested[0];
		Assert.Contains("datasets=Lidar%20Point%20Cloud%20%28LPC%29", asked);
		Assert.Contains("&prodFormats=LAZ&", asked);
		Assert.Contains("rockyweb.usgs.gov", ProviderHosts.Of(p));
	}

	[Fact]
	public void TheArcGisQueryAddressIsExactAndPagesByOffset()
	{
		Provider p = Fx.P("us-ma-massgis-ortho");
		string u = IndexSelectors.ArcGisQueryUrl(p, new GeoBox(-71.97, 42.36, -71.93, 42.4), 2000);
		Assert.Equal("https://services1.arcgis.com/hGdibHYSPO59RG1h/arcgis/rest/services/Color_2025_Aerial_Imagery_Index/FeatureServer/0/query?where=1%3D1&geometry=-71.97,42.36,-71.93,42.4&geometryType=esriGeometryEnvelope&inSR=4326&spatialRel=esriSpatialRelIntersects&outFields=TILE_NAME%2CURL&outSR=4326&returnGeometry=true&f=geojson&resultOffset=2000&resultRecordCount=1000", u);
	}

	[Fact]
	public void TheRegionOutlinesPutTheCoastAndTheBordersInTheRightState()
	{
		// the sea within about 20 km of a coast belongs to the coast's state; 100 km out it belongs to nobody
		Assert.Equal("US-MA", RegionLocator.Locate(42.05, -70.15));      // Cape Cod Bay
		Assert.Equal("", RegionLocator.Locate(40.0, -68.0));
		Assert.Equal("US-HI", RegionLocator.Locate(20.80, -156.30));     // Maui
		Assert.Equal("US-AK", RegionLocator.Locate(64.84, -147.72));     // Fairbanks
		Assert.Equal("US-FL", RegionLocator.Locate(25.76, -80.19));      // Miami
		Assert.Equal("US-DC", RegionLocator.Locate(38.8899, -77.0091));  // the Capitol
		Assert.Equal("US-MI", RegionLocator.Locate(46.50, -87.40));      // Upper Peninsula
		Assert.Equal("US-MI", RegionLocator.Locate(42.28, -83.74));      // Ann Arbor
		Assert.Equal("US-RI", RegionLocator.Locate(41.50, -71.30));      // Newport
		Assert.Equal("US-NY", RegionLocator.Locate(40.75, -73.00));      // Long Island
		Assert.Equal("US-PR", RegionLocator.Locate(18.2, -66.5));
		Assert.Equal("Massachusetts", RegionLocator.Name("US-MA"));
		Assert.Equal("Porto Rico", RegionLocator.Name("US-PR", true));
	}
}
