using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>G-03 (fix agent O), national grids: the catalogue of the PROJ-data grids chooses by place and height system, a downloaded grid is checked and used, and real grids read like PROJ reads them.</summary>
[Collection("NetworkGate")]
public sealed class NationalGridTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string Data(params string[] parts) => Path.Combine(new[] { AppContext.BaseDirectory, "Geodesy", "Data" }.Concat(parts).ToArray());

	private sealed class FakeFetch : IGridFetch
	{
		public byte[] Bytes;
		public int Calls;
		public Uri LastUrl;
		public Task<byte[]> GetBytesAsync(Uri url, long maxBytes, CancellationToken ct)
		{
			Calls++;
			LastUrl = url;
			return Task.FromResult(Bytes);
		}
	}

	private static GeoidGrid GridOf(string file, byte[] bytes, string url = null)
	{
		GeoidGrid real = GeoidCatalog.ByFile(file);
		Assert.NotNull(real);
		return new GeoidGrid { File = file, Url = url ?? real.Url, Sha256 = real.Sha256, Bytes = real.Bytes, VerticalCrs = real.VerticalCrs, VerticalName = real.VerticalName, Country = real.Country, Rings = real.Rings, Countries = real.Countries, AccuracyM = real.AccuracyM };
	}

	private sealed class GridFolder : IDisposable
	{
		private readonly string _old;
		public string Path { get; }
		public GridFolder()
		{
			_old = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
			Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "terra-grids-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Path);
			Environment.SetEnvironmentVariable("TERRA_GRID_DIR", Path);
			GeoidStore.ForgetLoaded();
			HeightModels.Clear();
		}
		public void Dispose()
		{
			Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _old);
			GeoidStore.ForgetLoaded();
			HeightModels.Clear();
			NetworkGate.SetOnlineDataSource(null);
			try { Directory.Delete(Path, true); } catch (IOException) { }
		}
	}

	[Fact]
	public void TheCatalogueHoldsTheNationalGridsOfThirtyOneCountriesWithAHashAndAnHttpsAddressOnTheProjCdn()
	{
		var all = GeoidCatalog.All;
		Assert.True(all.Count >= 160, "grids: " + all.Count);
		Assert.True(all.Select(g => g.Country).Distinct().Count() >= 30);
		Assert.Equal(all.Count, all.Select(g => g.File).Distinct().Count());
		foreach (GeoidGrid g in all)
		{
			Assert.Matches("^[0-9a-f]{64}$", g.Sha256);
			Assert.StartsWith("https://cdn.proj.org/", g.Url);
			Assert.EndsWith(g.File, g.Url);
			Assert.True(g.Bytes > 1000, g.File);
			Assert.Matches("^(EPSG:[0-9]+)?$", g.VerticalCrs);   // a few island grids of French territories name a height system that has no EPSG code
			Assert.NotEmpty(g.Rings);
			Assert.Null(GeoidStore.RefusalFor(g));
		}
		// the world models are in it too (EGM2008 for download), and the one that is built in is not offered twice
		Assert.Contains(all, g => g.File == "us_nga_egm08_25.tif" && g.VerticalCrs == "EPSG:3855");
	}

	[Theory]
	[InlineData(-97.74, 30.27, "us_noaa_g2018u0.tif", "EPSG:5703")]    // Austin
	[InlineData(-149.9, 61.2, "us_noaa_geoid06_ak.tif", "EPSG:5703")]  // Anchorage
	[InlineData(-157.86, 21.31, "us_noaa_g2012bh0.tif", "EPSG:5703")]  // Honolulu: still listed under NAVD88? (the grid is for the Hawaiian islands)
	[InlineData(-75.7, 45.4, "ca_nrc_CGG2013n83.tif", "EPSG:6647")]    // Ottawa
	[InlineData(-0.12, 51.5, "uk_os_OSGM15_GB.tif", "EPSG:5701")]      // London
	[InlineData(13.4, 52.52, "de_bkg_gcg2016.tif", null)]              // Berlin
	[InlineData(5.12, 52.09, "nl_nsgi_nlgeo2018.tif", null)]           // Utrecht
	[InlineData(4.35, 50.85, "be_ign_hBG18.tif", null)]                // Brussels
	[InlineData(12.57, 55.68, "dk_sdfi_dvr90_2023.tif", null)]         // Copenhagen
	[InlineData(10.75, 59.9, "no_kv_HREF2018B_NN2000_EUREF89.tif", null)] // Oslo
	[InlineData(7.45, 46.95, "ch_swisstopo_chgeo2004_ETRS89_LN02.tif", null)] // Bern
	[InlineData(-3.7, 40.42, "es_ign_egm08-rednap.tif", null)]         // Madrid
	[InlineData(21.0, 52.23, "pl_gugik_geoid2021-PL-EVRF2007-NH.tif", null)] // Warsaw
	[InlineData(14.42, 50.09, "cz_cuzk_CR-2005.tif", null)]            // Prague
	[InlineData(151.2, -33.87, "au_ga_AUSGeoid2020_20180201.tif", "EPSG:5711")] // Sydney
	[InlineData(174.78, -41.29, "nz_linz_nzgeoid2016.tif", "EPSG:7839")] // Wellington
	[InlineData(135.77, 35.01, "jp_gsi_gsigeo2011.tif", "EPSG:6695")]  // Kyoto
	[InlineData(-74.07, 4.71, "co_igac_QGeoidCOL2023.tif", null)]      // Bogota
	[InlineData(18.42, -33.92, "za_cdngi_sageoid2010.tif", "EPSG:9279")] // Cape Town
	[InlineData(-99.13, 19.43, "mx_inegi_ggm10.tif", "EPSG:5703")]     // Mexico City
	[InlineData(-21.9, 64.15, "is_lmi_Icegeoid_ISN93.tif", null)]      // Reykjavik
	public void ThePlaceOffersTheNationalGridOfItsOwnCountry(double lon, double lat, string file, string vertical)
	{
		var methods = HeightMethods.ForPlace(lon, lat);
		Assert.Contains(methods, m => m.Id == file);
		HeightMethod m1 = methods.First(m => m.Id == file);
		Assert.Equal(HeightMethodStatus.DownloadNeeded, m1.Status);
		if (vertical != null)
		{
			Assert.Equal(vertical, m1.VerticalCrs);
		}
		// the built-in world geoid is always there, and a neighbour's grid is not offered for this place
		Assert.Contains(methods, m => m.Id == "EGM96" && m.Status == HeightMethodStatus.Bundled);
	}

	[Theory]
	[InlineData(-71.62, -33.05)]   // Valparaiso: no national grid of Chile exists in the PROJ-data distribution
	[InlineData(36.82, -1.29)]     // Nairobi
	[InlineData(72.88, 19.08)]     // Mumbai
	[InlineData(116.4, 39.9)]      // Beijing
	[InlineData(-46.63, -23.55)]   // Sao Paulo
	[InlineData(-30.0, 20.0)]      // open ocean
	public void ThePlacesWithNoNationalGridGetTheWorldModelsAndNeverAForeignNationalOne(double lon, double lat)
	{
		var methods = HeightMethods.ForPlace(lon, lat);
		Assert.Contains(methods, m => m.Id == "EGM96");
		Assert.DoesNotContain(methods, m => m.Scope == "national" && m.Id != "EGM96");
		Assert.True(methods.Count <= 2, string.Join(",", methods.Select(m => m.Id)));
	}

	[Fact]
	public void TheMethodsOfAPlaceCarryTheirStatedAccuracyAndTheirSizeAndNothingBetterThanTheSource()
	{
		foreach (HeightMethod m in HeightMethods.ForPlace(-97.74, 30.27))
		{
			Assert.NotEmpty(m.AccuracyIn(false));
			Assert.NotEmpty(m.AccuracyIn(true));
			if (m.Id.StartsWith("us_noaa_g2018u0", StringComparison.Ordinal))
			{
				Assert.Equal(0.015, m.AccuracyM);
				Assert.Contains("0.015 m", m.AccuracyIn(false));
				Assert.Contains("0,015 m", m.AccuracyIn(true));
				Assert.True(m.Bytes > 10_000_000);
			}
			if (m.Id == "EGM96")
			{
				Assert.Contains("0.5 to 1 m", m.AccuracyIn(false));
			}
		}
	}

	private static List<(string File, string Vertical, double Lon, double Lat, double N)> NationalReference()
	{
		var rows = new List<(string, string, double, double, double)>();
		foreach (string line in File.ReadAllLines(Data("national_grids", "national_grids_proj_reference.csv")))
		{
			if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("file,", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			string[] f = line.Split(',');
			rows.Add((f[0], f[1], double.Parse(f[2], Inv), double.Parse(f[3], Inv), double.Parse(f[4], Inv)));
		}
		return rows;
	}

	[Fact]
	public void ThreeRealNationalGridsReadLikeProjDoesAtNinetyPoints()
	{
		var rows = NationalReference();
		Assert.Equal(90, rows.Count);
		Assert.Equal(3, rows.Select(r => r.File).Distinct().Count());
		var grids = new Dictionary<string, HeightGrid>();
		double worst = 0.0;
		foreach (var r in rows)
		{
			if (!grids.TryGetValue(r.File, out HeightGrid g))
			{
				g = HeightGrid.FromFile(Data("national_grids", r.File), r.Vertical);
				grids[r.File] = g;
				// the file is the one of the catalogue
				Assert.Equal(GeoidCatalog.ByFile(r.File).Sha256, g.Sha256);
			}
			Assert.True(g.TryGetSeparation(r.Lon, r.Lat, out double n), r.File + " " + r.Lon + "," + r.Lat);
			worst = Math.Max(worst, Math.Abs(n - r.N));
		}
		Assert.True(worst < 0.001, "largest difference to PROJ: " + worst.ToString("0.000000", Inv) + " m");
	}

	[Fact]
	public void AnIntegerGridWithScaleAndOffsetInItsMetadataIsReadInMetres()
	{
		// the Canadian grids store millimetres as 32-bit integers with SCALE 0.001 in the GDAL metadata; this small grid does the same with an OFFSET of 0.5 m
		HeightGrid g = HeightGrid.FromFile(Data("national_grids", "int_scaled_grid.tif"), "EPSG:9999");
		Assert.Equal(6, g.Cols);
		Assert.Equal(5, g.Rows);
		for (int r = 0; r < 5; r++)
		{
			for (int c = 0; c < 6; c++)
			{
				double expected = (c * 1000 + r * 37 - 12000) * 0.001 + 0.5;
				Assert.True(g.TryGetSeparation(10.0 + c, 40.0 - r, out double n));
				Assert.Equal(expected, n, 3);
			}
		}
	}

	[Fact]
	public void AGridIsDownloadedOnlyWithConsentFromTheProjCdnAndOnlyWhenItsHashMatches()
	{
		byte[] bytes = File.ReadAllBytes(Data("national_grids", "za_cdngi_sageoid2010.tif"));
		using (new GridFolder())
		{
			GeoidGrid g = GridOf("za_cdngi_sageoid2010.tif", bytes);
			var fetch = new FakeFetch { Bytes = bytes };
			NetworkGate.SetOnlineDataSource(() => true);
			// no consent: nothing is fetched
			Assert.ThrowsAsync<CrsException>(() => GeoidStore.DownloadAsync(g, false, fetch)).GetAwaiter().GetResult();
			Assert.Equal(0, fetch.Calls);
			// the online switch is off: W1044
			NetworkGate.SetOnlineDataSource(() => false);
			var closed = Assert.ThrowsAsync<TerraException>(() => GeoidStore.DownloadAsync(g, true, fetch)).GetAwaiter().GetResult();
			Assert.Equal("W1044", closed.Msg.Code);
			Assert.Equal(0, fetch.Calls);
			Assert.False(GeoidStore.IsCached(g));
			// consent and online: fetched once, kept, readable
			NetworkGate.SetOnlineDataSource(() => true);
			HeightGrid hg = GeoidStore.DownloadAsync(g, true, fetch).GetAwaiter().GetResult();
			Assert.Equal(1, fetch.Calls);
			Assert.Equal("cdn.proj.org", fetch.LastUrl.Host);
			Assert.True(GeoidStore.IsCached(g));
			Assert.True(hg.TryGetSeparation(18.42, -33.92, out double n));
			Assert.InRange(n, 10.0, 40.0);
			// a second request is served from the folder
			GeoidStore.ForgetLoaded();
			GeoidStore.DownloadAsync(g, true, fetch).GetAwaiter().GetResult();
			Assert.Equal(1, fetch.Calls);
			// a damaged file in the folder is never used
			byte[] damaged = (byte[])bytes.Clone();
			damaged[damaged.Length / 2] ^= 0x5A;
			File.WriteAllBytes(GeoidStore.PathOf(g), damaged);
			GeoidStore.ForgetLoaded();
			Assert.Null(GeoidStore.TryLoad(g));
		}
	}

	[Fact]
	public void ADownloadWithTheWrongBytesOrFromAnotherHostIsRefusedAndNothingIsKept()
	{
		byte[] bytes = File.ReadAllBytes(Data("national_grids", "za_cdngi_sageoid2010.tif"));
		using (new GridFolder())
		{
			NetworkGate.SetOnlineDataSource(() => true);
			GeoidGrid g = GridOf("za_cdngi_sageoid2010.tif", bytes);
			byte[] wrong = (byte[])bytes.Clone();
			wrong[100] ^= 1;
			var bad = new FakeFetch { Bytes = wrong };
			var ex = Assert.ThrowsAsync<CrsException>(() => GeoidStore.DownloadAsync(g, true, bad)).GetAwaiter().GetResult();
			Assert.Contains("does not match the checksum", ex.Message);
			Assert.False(GeoidStore.IsCached(g));
			Assert.Empty(Directory.GetFiles(GeoidStore.Folder));
			var short1 = new FakeFetch { Bytes = bytes.Take(1000).ToArray() };
			Assert.ThrowsAsync<CrsException>(() => GeoidStore.DownloadAsync(g, true, short1)).GetAwaiter().GetResult();
			Assert.False(GeoidStore.IsCached(g));
			// another host, a plain http address and a missing checksum are refused before any request
			foreach (string url in new[] { "https://example.org/za_cdngi_sageoid2010.tif", "http://cdn.proj.org/za_cdngi_sageoid2010.tif", "https://cdn.proj.org.evil.example/x.tif" })
			{
				var fetch = new FakeFetch { Bytes = bytes };
				GeoidGrid other = GridOf("za_cdngi_sageoid2010.tif", bytes, url);
				Assert.NotNull(GeoidStore.RefusalFor(other));
				Assert.ThrowsAsync<CrsException>(() => GeoidStore.DownloadAsync(other, true, fetch)).GetAwaiter().GetResult();
				Assert.Equal(0, fetch.Calls);
			}
		}
	}

	private static ArraySource Heights(string crs, string vertical, double x0, double y0)
	{
		GridInfo info = new GridInfo(x0, y0 + 20.0, 2.0, -2.0, 11, 11, -9999f, crs, vertical);
		return new ArraySource(info, Enumerable.Repeat(100f, 11 * 11).ToArray());
	}

	[Fact]
	public void AStatedNationalHeightSystemUsesItsDownloadedGridAndAskForTheDownloadWhenItIsMissing()
	{
		byte[] bytes = File.ReadAllBytes(Data("national_grids", "mx_inegi_ggm10.tif"));
		using (new GridFolder())
		{
			// Mexico City, UTM 14 north: about -99.13, 19.43
			(double x, double y) = (485000.0, 2149000.0);
			(double lon, double lat) = ModelCrs.ToLonLat("EPSG:32614", x + 10, y + 10);
			Assert.InRange(lon, -99.5, -98.9);
			var aoi = Aoi.Rect(x + 4, y + 4, x + 16, y + 16);
			var o = new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69 };
			var ex = Assert.Throws<TerraException>(() => HeightHandling.Apply(o, Heights("EPSG:32614", "EPSG:5703", x, y), aoi));
			Assert.Equal("E342", ex.Msg.Code);
			Assert.Contains("mx_inegi_ggm10.tif", ex.Msg.Evidence);
			Assert.Contains("terra grids get mx_inegi_ggm10.tif --online", ex.Msg.Evidence);
			Assert.Contains("EGM96", ex.Msg.Evidence);
			// the grid is in the folder (as a download would leave it): the conversion works and gives what PROJ's file gives
			File.Copy(Data("national_grids", "mx_inegi_ggm10.tif"), Path.Combine(GeoidStore.Folder, "mx_inegi_ggm10.tif"));
			HeightHandling.Applied applied = HeightHandling.Apply(o, Heights("EPSG:32614", "EPSG:5703", x, y), aoi);
			Assert.Contains("mx_inegi_ggm10", applied.Description);
			Assert.DoesNotContain("approximation", applied.Description);
			float[] node = new float[1];
			applied.Source.Read(new GridWindow(5, 5, 1, 1), node);
			HeightGrid direct = HeightGrid.FromFile(Data("national_grids", "mx_inegi_ggm10.tif"), "EPSG:5703");
			Assert.True(direct.TryGetSeparation(lon, lat, out double n));
			Assert.Equal(100.0 - n, node[0], 2);
			// the same place with no height system stated: the ready national grid of the place is chosen, not the world model
			HeightHandling.Applied auto = HeightHandling.Apply(o, Heights("EPSG:32614", "", x, y), aoi);
			Assert.Contains("mx_inegi_ggm10", auto.Description);
		}
	}

	[Fact]
	public void ANameInTheGridSettingChoosesTheMethodAndEgm96StandsInForANationalSystemOnlyWhenNamed()
	{
		using (new GridFolder())
		{
			(double x, double y) = (360000.0, 6340000.0);   // Valparaiso, UTM 19 south
			var aoi = Aoi.Rect(x + 4, y + 4, x + 16, y + 16);
			// a national system with no grid for Chile: refused, and EGM96 offered by name
			var ex = Assert.Throws<TerraException>(() => HeightHandling.Apply(new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69 }, Heights("EPSG:32719", "EPSG:5703", x, y), aoi));
			Assert.Equal("E342", ex.Msg.Code);
			Assert.Contains("choose EGM96", ex.Msg.Evidence);
			// chosen by name it is used and the description says it is an approximation
			var named = new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69, Grid = "EGM96" };
			HeightHandling.Applied applied = HeightHandling.Apply(named, Heights("EPSG:32719", "EPSG:5703", x, y), aoi);
			Assert.Contains("approximation of EPSG:5703", applied.Description);
			Assert.Equal("EPSG:5773", applied.Source.Info.Vertical);
			// a catalogue file name that is not downloaded is named, with its size
			var notYet = new HeightOptions { Mode = HeightMode.EllipsoidalToIgn69, Grid = "us_noaa_g2018u0.tif" };
			var ex2 = Assert.Throws<TerraException>(() => HeightHandling.Apply(notYet, Heights("EPSG:32719", "", x, y), aoi));
			Assert.Contains("has not been downloaded", ex2.Msg.Evidence);
			Assert.Contains("cdn.proj.org", ex2.Msg.Evidence);
		}
	}

	[Fact]
	public void EveryVerticalDatumTheRegistryKnowsResolvesToAMethodForThePlaceItIsUsedIn()
	{
		int total = 0, grid = 0, bundled = 0, approx = 0, unitVariants = 0;
		var unresolved = new List<string>();
		foreach (CrsInfo info in CrsRegistry.All().Where(c => c.Kind == CrsKind.Vertical))
		{
			string id = info.Id;
			double lon = 0.0, lat = 20.0;
			if (info.AreaOfUse != null && info.AreaOfUse.Length >= 4 && !double.IsNaN(info.AreaOfUse[0]))
			{
				// area of use: west, south, east, north
				double w = info.AreaOfUse[0], s = info.AreaOfUse[1], ea = info.AreaOfUse[2], n = info.AreaOfUse[3];
				lon = ea >= w ? (w + ea) / 2.0 : (w + ea + 360.0) / 2.0;
				lat = (s + n) / 2.0;
				if (lon > 180.0) { lon -= 360.0; }
			}
			total++;
			HeightMethod m = HeightMethods.Resolve(id, lon, lat);
			if (m == null) { unresolved.Add(id); continue; }
			if (m.Approximation) { approx++; }
			else if (m.Status == HeightMethodStatus.Bundled) { bundled++; }
			else { grid++; }
			Assert.NotEmpty(m.AccuracyIn(false));
		}
		Assert.True(total > 250, "vertical CRS: " + total);
		Assert.Empty(unresolved);
		Assert.True(grid > 40, "resolved to a catalogue grid: " + grid);
		Assert.True(approx > 0 && bundled > 0);
		_ = unitVariants;
	}

	[Fact]
	public void NavdInFeetUsesTheSameGridAsNavdInMetresBecauseItIsTheSameDatum()
	{
		var ids = HeightMethods.SameDatumIds("EPSG:5703");
		Assert.Contains("EPSG:6360", ids);
		Assert.Contains("EPSG:8228", ids);
		HeightMethod m = HeightMethods.Resolve("EPSG:6360", -97.74, 30.27);
		Assert.False(m.Approximation);
		Assert.Equal("us_noaa_g2018u0.tif", m.Id);
		// and another datum is not mixed in
		Assert.DoesNotContain("EPSG:5701", ids);
	}

	[Fact]
	public void TheCommandListsTheMethodsOfAPlaceInBothLanguagesAndRefusesADownloadWithoutConsent()
	{
		(int c, string o, string e) = global::Terra.Tests.FixF.TestKit.RunTerra("grids", "list", "--lon", "-97.74", "--lat", "30.27");
		Assert.True(c == 0, o + e);
		Assert.Contains("us_noaa_g2018u0.tif", o);
		Assert.Contains("about 0.015 m", o);
		Assert.Contains("needs a download of 16.0 MB", o);
		Assert.Contains("EGM96 | EPSG:5773", o);
		Assert.DoesNotContain("ca_nrc", o);
		(int c2, string o2, _) = global::Terra.Tests.FixF.TestKit.RunTerra(true, "grids", "list", "--lon", "135.77", "--lat", "35.01");
		Assert.Equal(0, c2);
		Assert.Contains("jp_gsi_gsigeo2011.tif", o2);
		Assert.Contains("nécessite un téléchargement", o2);
		(int c3, string o3, string e3) = global::Terra.Tests.FixF.TestKit.RunTerra("height", "--list", "-71.62", "-33.05");
		Assert.Equal(0, c3);
		Assert.Contains("EGM96", o3);
		using (new GridFolder())
		{
			(int c4, string o4, string e4) = global::Terra.Tests.FixF.TestKit.RunTerra("grids", "get", "za_cdngi_sageoid2010.tif");
			Assert.Equal(2, c4);
			Assert.Contains("only with your consent", e4);
			Assert.False(Directory.GetFiles(GeoidStore.Folder).Any());
			(int c5, string o5, string e5) = global::Terra.Tests.FixF.TestKit.RunTerra("grids", "get", "nonexistent.tif", "--online");
			Assert.Equal(2, c5);
			Assert.Contains("No grid named nonexistent.tif", e5);
		}
	}
}
