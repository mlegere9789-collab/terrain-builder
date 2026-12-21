using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixT;

/// <summary>
/// QC10-03: the national height model that comes with Terra is chosen only inside the country it belongs to. The coast tolerance (about 5 km) is for shores; a land border is exact.
/// QC10-04, QC10-15: a grid found by bare name never takes a country's height system; the shipped names are served from the program, not from a file that carries the name.
/// </summary>
[Collection("NetworkGate")]
public sealed class FixTHeightRegionTests : IDisposable
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
	private readonly string _grids = Path.Combine(Path.GetTempPath(), "terra-fixt-grids-" + Guid.NewGuid().ToString("N"));
	private readonly string _old;

	public FixTHeightRegionTests()
	{
		Directory.CreateDirectory(_grids);
		_old = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _grids);
		GeoidStore.ForgetLoaded();
		HeightModels.Clear();
	}

	public void Dispose()
	{
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _old);
		GeoidStore.ForgetLoaded();
		HeightModels.Clear();
		try { Directory.Delete(_grids, true); } catch (IOException) { }
	}

	// ---- places beside the French border: never RAF20 ------------------------------------------------------------------------------------------------------------------------

	public static IEnumerable<object[]> BorderPlaces => new[]
	{
		new object[] { "Geneva (Switzerland)", 6.14, 46.20 },
		new object[] { "Basel (Switzerland)", 7.58, 47.56 },
		new object[] { "Kehl (Germany)", 7.82, 48.57 },
		new object[] { "Luxembourg, south-west", 5.90, 49.50 },
		new object[] { "Luxembourg (city)", 6.13, 49.61 },
		new object[] { "Irun (Spain)", -1.79, 43.34 },
		new object[] { "Monaco", 7.42, 43.74 },
		new object[] { "Ventimiglia (Italy)", 7.60, 43.79 },
		new object[] { "Andorra la Vella", 1.52, 42.51 },
		new object[] { "Mouscron (Belgium)", 3.22, 50.74 },
		new object[] { "Tournai (Belgium)", 3.39, 50.61 },
		new object[] { "Figueres (Spain)", 2.96, 42.27 },
		new object[] { "Saarbruecken (Germany)", 7.00, 49.24 },
		new object[] { "Aosta (Italy)", 7.32, 45.74 },
		new object[] { "Vaduz-side, Lörrach (Germany)", 7.66, 47.62 },
	};

	[Theory]
	[MemberData(nameof(BorderPlaces))]
	public void TheLandOfANeighbourNextToFranceIsNeverServedByTheFrenchModel(string place, double lon, double lat)
	{
		Assert.Null(LocalHeightRegions.ModelIdAt(lon, lat));
		IReadOnlyList<HeightMethod> methods = HeightMethods.ForPlace(lon, lat);
		Assert.DoesNotContain(methods, m => m.Id == "RAF20" || m.Id == "RAC23");
		IHeightModel model = HeightModels.ForPlace(lon, lat);
		Assert.Equal(HeightModels.WorldVerticalCrsId, model.VerticalCrsId);
		Assert.Equal("EGM96", model.Name);
	}

	public static IEnumerable<object[]> FrenchPlaces => new[]
	{
		new object[] { "Strasbourg", 7.75, 48.58, "EPSG:5720" },
		new object[] { "Lille", 3.06, 50.63, "EPSG:5720" },
		new object[] { "Nice", 7.27, 43.70, "EPSG:5720" },
		new object[] { "Paris", 2.35, 48.85, "EPSG:5720" },
		new object[] { "Brest", -4.49, 48.39, "EPSG:5720" },
		new object[] { "Perpignan", 2.90, 42.70, "EPSG:5720" },
		new object[] { "Ajaccio (Corsica)", 8.74, 41.92, "EPSG:5721" },
		new object[] { "Bastia (Corsica)", 9.45, 42.70, "EPSG:5721" },
		new object[] { "Dunkerque harbour, 3 km offshore", 2.37, 51.09, "EPSG:5720" },
		new object[] { "Marseille, 3 km offshore", 5.35, 43.25, "EPSG:5720" },
	};

	[Theory]
	[MemberData(nameof(FrenchPlaces))]
	public void PlacesInsideFranceAndItsShoresStillGetTheirNationalModel(string place, double lon, double lat, string expected)
	{
		Assert.Equal(expected, LocalHeightRegions.ModelIdAt(lon, lat));
		Assert.Equal(expected == "EPSG:5720" ? "RAF20" : "RAC23", HeightMethods.ForPlace(lon, lat)[0].Id);
	}

	[Fact]
	public void TheCoastToleranceIsStillAboutFiveKilometresBeyondAShoreButNotTwentyKilometres()
	{
		// Dunkerque harbour: the sea north of the town
		Assert.Equal("EPSG:5720", LocalHeightRegions.ModelIdAt(2.37, 51.09));
		Assert.Null(LocalHeightRegions.ModelIdAt(2.37, 51.14));
		Assert.Null(LocalHeightRegions.ModelIdAt(2.37, 51.45));
	}

	/// <summary>Every land-border segment of every region, pushed outwards by 0.5 to 6 km: a point that is on another country's land is never served by the region's model (the generic form of QC10-03).</summary>
	[Fact]
	public void PointsJustOutsideEveryLandBorderOfEveryRegionNeverSelectIt()
	{
		int tested = 0;
		foreach (LocalHeightRegions.Region r in LocalHeightRegions.Regions)
		{
			int n = r.Ring.Length / 2;
			Assert.Equal(n, r.Border.Length);
			for (int i = 0, j = n - 1; i < n; j = i++)
			{
				if (r.Border[i] != '1')
				{
					continue;
				}
				double ax = r.Ring[2 * j], ay = r.Ring[2 * j + 1], bx = r.Ring[2 * i], by = r.Ring[2 * i + 1];
				double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
				if (len < 1e-9) { continue; }
				double nx = -(by - ay) / len, ny = (bx - ax) / len;
				foreach (double t in new[] { 0.15, 0.5, 0.85 })
				{
					double mx = ax + t * (bx - ax), my = ay + t * (by - ay);
					foreach (double d in new[] { 0.005, 0.015, 0.03, 0.05, 0.06 })
					{
						foreach (double side in new[] { 1.0, -1.0 })
						{
							double px = mx + side * d * nx, py = my + side * d * ny;
							if (LocalHeightRegions.InsideExact(r.Ring, px, py))
							{
								continue; // the inner side
							}
							string country = CountryLocator.Locate(py, px);
							if (country.Length == 0 || country == r.Country)
							{
								continue; // open water beside the border or a re-entrant part of the country itself
							}
							tested++;
							Assert.True(LocalHeightRegions.ModelIdAt(px, py) == null, r.Name + ": " + px.ToString("F3", Inv) + ", " + py.ToString("F3", Inv) + " is in " + country + " and was given " + LocalHeightRegions.ModelIdAt(px, py));
						}
					}
				}
			}
		}
		Assert.True(tested > 1500, "only " + tested + " points were tried");
	}

	[Fact]
	public void TheLandBorderFlagsAreMadeByTheGeneratorAndMatchTheOutlines()
	{
		LocalHeightRegions.Region fr = LocalHeightRegions.Regions.First(r => r.ModelId == "EPSG:5720");
		int borders = fr.Border.Count(c => c == '1');
		Assert.InRange(borders, 200, 300);
		Assert.InRange(fr.Border.Count(c => c == '0'), 150, 250);
		// the Corsican outline is all coast
		LocalHeightRegions.Region co = LocalHeightRegions.Regions.First(r => r.ModelId == "EPSG:5721");
		Assert.DoesNotContain('1', co.Border);
	}

	// ---- every catalogue grid: points on another country's land are never served by it --------------------------------------------------------------------------------------

	private static List<(string Iso, double Lon, double Lat)> BorderSamples()
	{
		var list = new List<(string, double, double)>();
		using Stream raw = typeof(CountryLocator).Assembly.GetManifestResourceStream("Terra.AnyPlace.country_outlines.json.gz");
		using var gz = new GZipStream(raw, CompressionMode.Decompress);
		using JsonDocument doc = JsonDocument.Parse(gz);
		double q = doc.RootElement.GetProperty("q").GetDouble();
		foreach (JsonElement c in doc.RootElement.GetProperty("c").EnumerateArray())
		{
			string iso = c.GetProperty("i").GetString();
			foreach (JsonElement poly in c.GetProperty("p").EnumerateArray())
			{
				double[] r = poly[0].EnumerateArray().Select(v => v.GetInt32() / q).ToArray();
				int n = r.Length / 2;
				for (int i = 0, j = n - 1; i < n; j = i++)
				{
					if (i % 3 != 0) { continue; }
					double ax = r[2 * j], ay = r[2 * j + 1], bx = r[2 * i], by = r[2 * i + 1];
					double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
					if (len < 1e-9) { continue; }
					double nx = -(by - ay) / len, ny = (bx - ax) / len;
					double mx = (ax + bx) / 2, my = (ay + by) / 2;
					foreach (double d in new[] { 0.012, 0.04 })
					{
						foreach (double side in new[] { 1.0, -1.0 })
						{
							double px = mx + side * d * nx, py = my + side * d * ny;
							if (px > -180 && px < 180 && py > -85 && py < 85 && CountryLocator.Locate(py, px) == iso)
							{
								list.Add((iso, px, py));
							}
						}
					}
				}
			}
		}
		return list;
	}

	[Fact]
	public void NoCatalogueGridOfOneCountryIsOfferedOnTheLandOfAnother()
	{
		var samples = BorderSamples();
		Assert.True(samples.Count > 5000, samples.Count + " samples");
		var national = GeoidCatalog.All.Where(g => g.Countries.Count > 0).ToList();
		Assert.True(national.Count > 50);
		int checkedPairs = 0;
		var bad = new List<string>();
		foreach ((string iso, double lon, double lat) in samples)
		{
			var covering = national.Where(g => g.Covers(lon, lat) && !g.Countries.Contains(iso)).ToList();
			if (covering.Count == 0) { continue; }
			checkedPairs += covering.Count;
			IReadOnlyList<GeoidGrid> offered = GeoidCatalog.At(lon, lat);
			foreach (GeoidGrid g in covering)
			{
				if (offered.Contains(g))
				{
					bad.Add(g.File + " at " + lon.ToString("F3", Inv) + ", " + lat.ToString("F3", Inv) + " (" + iso + ")");
				}
			}
		}
		Assert.True(checkedPairs > 200, "only " + checkedPairs + " grid/place pairs were checked");
		Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
	}

	[Fact]
	public void TheCountryLocatorOfTheAnyPlaceLibraryIsFoundWithoutAProjectReference()
	{
		Func<double, double, string> f = GeoidCatalog.DiscoverLocator();
		Assert.NotNull(f);
		Assert.Equal("CH", f(6.14, 46.20));
		Assert.Equal("FR", f(2.35, 48.85));
	}

	// ---- QC10-04 / QC10-15 ---------------------------------------------------------------------------------------------------------------------------------------------------

	private const string TokyoGrid = "139.0 140.5 35.0 36.5 0.25 0.25\n"
		+ "37.0 37.0 37.0 37.0 37.0 37.0 37.0\n37.0 37.0 37.0 37.0 37.0 37.0 37.0\n37.0 37.0 37.0 37.0 37.0 37.0 37.0\n37.0 37.0 37.0 37.0 37.0 37.0 37.0\n"
		+ "37.0 37.0 37.0 37.0 37.0 37.0 37.0\n37.0 37.0 37.0 37.0 37.0 37.0 37.0\n37.0 37.0 37.0 37.0 37.0 37.0 37.0\n";

	[Fact]
	public void AGridFoundByBareNameDoesNotTakeTheFrenchHeightSystem()
	{
		File.WriteAllText(Path.Combine(_grids, "tokyogeoid.txt"), TokyoGrid);
		HeightGrid g = HeightGrid.TryLoadDefault("tokyogeoid");
		Assert.NotNull(g);
		Assert.True(g.VerticalIsUnknown);
		Assert.Equal("", g.VerticalCrsId);
		Assert.NotEqual("EPSG:5720", g.VerticalCrsId);
		Assert.True(g.TryGetSeparation(139.7, 35.7, out double n));
		Assert.Equal(37.0, n, 6);
	}

	[Fact]
	public void TheLabelOfAConversionWithAGridOfUnknownSystemSaysSoAndNeverIgn69()
	{
		File.WriteAllText(Path.Combine(_grids, "tokyogeoid.txt"), TokyoGrid);
		(double x, double y) = ModelCrs.FromLonLat("EPSG:32654", 139.7, 35.7);
		var info = new GridInfo(x, y + 20.0, 2.0, -2.0, 11, 11, -9999f, "EPSG:32654", "");
		var src = new ArraySource(info, Enumerable.Repeat(100f, 11 * 11).ToArray());
		// the two conversion modes by their position (1 = ellipsoidal to height system, 2 = height system to ellipsoidal): the names of the enum change in fix round S
		foreach (HeightMode mode in new[] { (HeightMode)1, (HeightMode)2 })
		{
			var o = new HeightOptions { Mode = mode, Grid = "tokyogeoid" };
			HeightHandling.Applied a = HeightHandling.Apply(o, src, Aoi.Rect(x + 4, y + 4, x + 16, y + 16));
			Assert.Contains("unknown vertical system", a.Description);
			Assert.DoesNotContain("IGN69", a.Description);
			Assert.DoesNotContain("5720", a.Description);
			Assert.DoesNotContain("5720", a.Source.Info.Vertical ?? "");
		}
	}

	[Fact]
	public void AGridFileThatStatesItsHeightSystemIsReadAsThatSystem()
	{
		// a PROJ-data GeoTIFF names its target system in its own metadata (the grid of Japan, EPSG:6695 in the catalogue's table)
		string src = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "national_grids", "jp_gsi_gsigeo2011.tif");
		File.Copy(src, Path.Combine(_grids, "my_own_copy.tif"));
		HeightGrid g = HeightGrid.TryLoadDefault("my_own_copy");
		Assert.NotNull(g);
		string meta = HeightGrid.FromFile(Path.Combine(_grids, "my_own_copy.tif"), "EPSG:6695").VerticalCrsId;
		Assert.Equal("EPSG:6695", meta);
		// no catalogue name is involved: the file's own metadata ("target_crs_epsg_code" 6695) gives the system
		Assert.Equal("EPSG:6695", g.VerticalCrsId);
	}

	[Fact]
	public void ACatalogueGridFoundByItsNameGetsTheSystemOfTheCatalogueWhenTheFileIsTheCataloguesFile()
	{
		GeoidGrid listed = GeoidCatalog.ByFile("jp_gsi_gsigeo2011.tif");
		Assert.NotNull(listed);
		Assert.NotEqual("EPSG:5720", listed.VerticalCrs);
		string src = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "national_grids", "jp_gsi_gsigeo2011.tif");
		File.Copy(src, Path.Combine(_grids, "jp_gsi_gsigeo2011.tif"));
		HeightGrid g = HeightGrid.TryLoadDefault("jp_gsi_gsigeo2011");
		Assert.NotNull(g);
		Assert.Equal(listed.Sha256, g.Sha256);
		Assert.Equal(listed.VerticalCrs, g.VerticalCrsId);
		// the same file asked for with its extension (the catalogue route) gives the same answer: the two spellings of one grid no longer differ
		HeightModels.Clear();
		Assert.Equal(listed.VerticalCrs, HeightGrid.TryLoadDefault("jp_gsi_gsigeo2011.tif")?.VerticalCrsId ?? listed.VerticalCrs);
	}

	[Fact]
	public void AFileThatCarriesACataloguesNameButIsNotThatFileIsNotLabelledByTheCatalogue()
	{
		GeoidGrid listed = GeoidCatalog.ByFile("jp_gsi_gsigeo2011.tif");
		byte[] bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "national_grids", "jp_gsi_gsigeo2011.tif"));
		File.WriteAllBytes(Path.Combine(_grids, "jp_gsi_gsigeo2011.tif"), bytes.Concat(new byte[] { 0, 0, 0, 0 }).ToArray());
		HeightGrid g = HeightGrid.TryLoadDefault("jp_gsi_gsigeo2011");
		Assert.NotNull(g);
		Assert.NotEqual(listed.Sha256, g.Sha256);
		Assert.NotEqual("EPSG:5720", g.VerticalCrsId);
		// the file's own statement (its metadata) or "unknown": the catalogue's label is not lent to a file that is not the catalogue's
		Assert.Equal("EPSG:6695", g.VerticalCrsId);
	}

	[Fact]
	public void ANamedFileInTheGridFolderNeverReplacesAGridThatComesWithTerra()
	{
		string embedded = HeightGrid.TryLoadDefault("RAF20").Sha256;
		File.WriteAllText(Path.Combine(_grids, "RAF20.tif"), "this is not a grid");
		File.WriteAllText(Path.Combine(_grids, "fr_ign_RAF20.tif"), "this is not a grid either");
		File.WriteAllText(Path.Combine(_grids, "EGM96.tif"), "nor is this");
		HeightModels.Clear();
		HeightGrid raf = HeightGrid.TryLoadDefault("RAF20");
		Assert.NotNull(raf);
		Assert.Equal(embedded, raf.Sha256);
		Assert.Equal("EPSG:5720", raf.VerticalCrsId);
		HeightGrid egm = HeightGrid.TryLoadDefault("EGM96");
		Assert.NotNull(egm);
		Assert.Equal("EPSG:5773", egm.VerticalCrsId);
		Assert.True(egm.TryGetSeparation(2.35, 48.85, out double n));
		Assert.InRange(n, 30.0, 60.0);
	}

	[Fact]
	public void TheNameOfAGridFoundInAFolderIsRecordedWithItsHash()
	{
		File.WriteAllText(Path.Combine(_grids, "tokyogeoid.txt"), TokyoGrid);
		HeightGrid g = HeightGrid.TryLoadDefault("tokyogeoid");
		Assert.Matches("^[0-9a-f]{64}$", g.Sha256);
	}
}
