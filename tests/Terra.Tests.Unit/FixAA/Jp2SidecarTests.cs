using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>What the files beside a JPEG 2000 raster say, read from the owner's real MassGIS sidecars and from files of the other styles (GeoJP2, GMLJP2, world file, GDAL .aux.xml): each fact with its source, nothing guessed.</summary>
public sealed class Jp2SidecarTests
{
	private static string MassGisFolder()
	{
		string d = Jp2Fixtures.NewTemp("mass");
		Jp2Fixtures.CopyDir(Path.Combine(Jp2Fixtures.Dir, "massgis_like"), d);
		return d;
	}

	private static string Fmt(string name) => Path.Combine(Jp2Fixtures.Dir, "formats", name);

	[Fact]
	public void TheRealMassGisSidecarsGiveTheCoordinateSystemTheCellAndThePlacement()
	{
		string d = MassGisFolder();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				Jp2Facts f = s.Facts;
				Assert.Equal("EPSG:26919", f.Crs);
				Assert.False(f.CrsAssumed);
				Assert.Equal(0.5, f.CellX);
				Assert.Equal(0.5, f.CellY);
				// the centre of the first cell of the GML RectifiedGrid of the .aux.xml
				Assert.Equal(126791.25, s.Info.X0, 6);
				Assert.Equal(4750500.25, s.Info.Y0, 6);
				Assert.Equal(0.5, s.Info.Dx);
				Assert.Equal(-0.5, s.Info.Dy);
				Assert.Contains("aux.xml", f.PlacementBasis);
				Assert.Equal(1, f.Bands);
				Assert.Equal(16, f.BitDepth);
				Assert.True(f.Signed);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheNoDataValueAndTheExcludedValuesAreReadFromTheProducersWords()
	{
		string d = MassGisFolder();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				Jp2Facts f = s.Facts;
				Assert.Equal(new[] { 1099.0 }, f.NoDataRaw.ToArray());
				Assert.Contains("NoData set to 1099", f.NoDataBasis);
				Assert.Equal(new[] { 32767.0 }, f.ExcludedRaw.ToArray());
				Assert.Contains("STATISTICS_EXCLUDEDVALUES", f.ExcludedBasis);
				Assert.Equal(-77.0, f.ValueMin);
				Assert.Equal(1064.0, f.ValueMax);
				string text = string.Join("\n", f.Findings("x.jp2").Select(x => x.Id + " " + x.Status + " " + x.Text));
				Assert.Contains("J-03 INFO", text);
				Assert.Contains("32767", text);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheHeightUnitIsMetresBecauseTheMetadataSaysSoAndTheDatumIsNavd88()
	{
		string d = MassGisFolder();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				Jp2Facts f = s.Facts;
				Assert.Equal("metre", f.VerticalUnit);
				Assert.Equal(1.0, f.VerticalUnitToMetre);
				Assert.Contains("Elevation in meters", f.VerticalUnitBasis);
				Assert.Equal("NAVD88", f.VerticalDatum);
				Assert.Equal("EPSG:5703", s.Info.Vertical);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheValueTableHasOneRowForEveryWholeValueSoTheValuesAreHeightsNotClasses()
	{
		string d = MassGisFolder();
		try
		{
			Jp2Sidecars sc = Jp2Sidecars.Load(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"));
			Assert.NotNull(sc.Vat);
			Assert.Equal(1143, sc.Vat.Rows);
			Assert.Equal(-77.0, sc.Vat.ValueMin);
			Assert.Equal(1099.0, sc.Vat.ValueMax);
			Assert.True(sc.Vat.OneRowPerWholeValue);
			Assert.Equal("FEET", sc.Vat.ConversionField);
			Assert.Equal(3.28084, sc.Vat.ConversionRatio.Value, 4);
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				Assert.Equal(Jp2ValueKind.Heights, s.Facts.Kind);
				Assert.Contains("1,143 rows", s.Facts.KindWhy);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheLayerFilesAreRecordedAsDisplayStylesAndNotUsedForHeights()
	{
		string d = MassGisFolder();
		try
		{
			Jp2Sidecars sc = Jp2Sidecars.Load(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"));
			Assert.Contains("Elevation from Lidar (2013-2021).lyrx", sc.LayerFile);
			Assert.Equal(2, sc.Files.Count(x => x.Role.StartsWith("layer file")));
			Assert.All(sc.Files.Where(x => x.Role.StartsWith("layer file")), x => Assert.Contains("not used for heights", x.Detail));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheAuditSaysWholeMetresGiveOneMetreStepsOnAHalfMetreGridAndDoesNotStopTheBuild()
	{
		string d = MassGisFolder();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				s.Sample();
				Jp2Finding w = s.Facts.Findings("x.jp2").Single(x => x.Id == "J-06");
				Assert.Equal("WARN", w.Status);
				Assert.Equal("Heights are stored as whole metres: the terrain will have 1 m steps. For a smooth site model use the original LiDAR point cloud or a floating-point DEM (for example USGS 3DEP 1 m).", w.Text);
				Assert.DoesNotContain(s.Facts.Findings("x.jp2"), x => x.Status == "BLOCK");
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void WholeFeetOnAOneMetreGridGetTheSameWarningInFeet()
	{
		string d = Jp2Fixtures.NewTemp("feet");
		try
		{
			File.Copy(Fmt("auxxml.j2k"), Path.Combine(d, "dem.j2k"));
			// the same raster with the unit in feet, stored in whole feet (no scale) and a cell of 1 m
			File.WriteAllText(Path.Combine(d, "dem.j2k.aux.xml"), File.ReadAllText(Fmt("auxxml.j2k.aux.xml")).Replace("<Offset>-50</Offset><Scale>0.1</Scale>", ""));
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "dem.j2k"), new Jp2OpenOptions()))
			{
				s.Sample();
				Jp2Finding w = s.Facts.Findings("dem.j2k").Single(x => x.Id == "J-06");
				Assert.Contains("whole international feet", w.Text);
				Assert.Contains("0.3048 m steps", w.Text);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void AGdalAuxXmlGivesTheCoordinateSystemTheGeoTransformTheUnitTheScaleAndTheNoData()
	{
		string d = Jp2Fixtures.NewTemp("aux");
		try
		{
			foreach (string n in new[] { "auxxml.j2k", "auxxml.j2k.aux.xml" }) File.Copy(Fmt(n), Path.Combine(d, n));
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "auxxml.j2k"), new Jp2OpenOptions()))
			{
				Jp2Facts f = s.Facts;
				Assert.Equal("EPSG:26910", f.Crs);
				Assert.Equal(550000.5, s.Info.X0, 6);
				Assert.Equal(5049999.5, s.Info.Y0, 6);
				Assert.Equal(new[] { 0.0 }, f.NoDataRaw.ToArray());
				Assert.Equal("international foot", f.VerticalUnit);
				Assert.Equal(0.1, f.Scale);
				Assert.Equal(-50.0, f.Offset);
				Assert.Equal(-40.0, f.ValueMin.Value, 9);
				Assert.Equal(-10.0, f.ValueMax.Value, 9);
				// the unit of the heights is stated, so the height system carries it (feet here, no datum named)
				Assert.Equal(0.3048, Terra.Geodesy.LengthUnits.FactorsOf("EPSG:26910", s.Info.Vertical).Vertical, 9);
				Assert.Contains("J-05", string.Join(" ", f.Findings("x").Select(x => x.Id)));
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void AGeoJp2BoxGivesTheSystemTheCornerTheCellAndTheNoData()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Fmt("geojp2_utm17.jp2"), new Jp2OpenOptions()))
		{
			Assert.Equal("EPSG:32617", s.Info.Horizontal);
			Assert.Contains("GeoJP2", s.Facts.CrsBasis);
			Assert.Equal(500001.0, s.Info.X0, 6);
			Assert.Equal(4399999.0, s.Info.Y0, 6);
			Assert.Equal(2.0, s.Info.Dx);
			Assert.Equal(-2.0, s.Info.Dy);
			Assert.Equal(new[] { 0.0 }, s.Facts.NoDataRaw.ToArray());
			Assert.Contains("GeoJP2", s.Facts.NoDataBasis);
		}
	}

	[Fact]
	public void AGmlJp2BoxGivesTheOriginAtTheCentreOfTheFirstCell()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Fmt("gmljp2_rd.jp2"), new Jp2OpenOptions()))
		{
			Assert.Equal("EPSG:28992", s.Info.Horizontal);
			Assert.Equal(136500.5, s.Info.X0, 6);
			Assert.Equal(456999.5, s.Info.Y0, 6);
			Assert.Equal(1.0, s.Info.Dx);
			Assert.Equal(-1.0, s.Info.Dy);
			Assert.Contains("GMLJP2", s.Facts.PlacementBasis);
		}
	}

	[Fact]
	public void AWorldFileAndAPrjFileGiveThePlacementAndTheSystemOfARawCodestream()
	{
		string d = Jp2Fixtures.NewTemp("wld");
		try
		{
			foreach (string n in new[] { "worldfile.j2k", "worldfile.j2w", "worldfile.prj" }) File.Copy(Fmt(n), Path.Combine(d, n));
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "worldfile.j2k"), new Jp2OpenOptions()))
			{
				Assert.Equal("EPSG:32719", s.Info.Horizontal);
				Assert.Equal(350002.5, s.Info.X0, 6);
				Assert.Equal(6300002.5, s.Info.Y0, 6);
				Assert.Equal(5.0, s.Info.Dx);
				Assert.Equal(-5.0, s.Info.Dy);
				Assert.Contains("world file", s.Facts.PlacementBasis);
				Assert.Contains(".prj", s.Facts.CrsBasis);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void WithoutAnyPositionTheRasterIsRefusedWithTheMissingCoordinateSystemMessage()
	{
		string d = Jp2Fixtures.NewTemp("nopos");
		try
		{
			File.Copy(Fmt("worldfile.j2k"), Path.Combine(d, "alone.j2k"));
			TerraException ex = Assert.Throws<TerraException>(() => Jp2ElevationSource.Open(Path.Combine(d, "alone.j2k"), new Jp2OpenOptions()));
			Assert.Equal("E201", ex.Msg.Code);
			Assert.Contains("without a position", ex.Msg.Evidence);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void WhenNothingIsStatedTheAuditSaysSoAndDoesNotAssumeMetresOrANoDataValue()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Fmt("nothing_stated.jp2"), new Jp2OpenOptions { JobVertical = "" }))
		{
			Jp2Facts f = s.Facts;
			Assert.Empty(f.NoDataRaw);
			Assert.False(f.VerticalUnitToMetre.HasValue);
			Assert.Equal("", s.Info.Vertical);
			var rows = f.Findings("nothing_stated.jp2");
			Assert.Equal("WARN", rows.Single(x => x.Id == "J-03").Status);
			Assert.Contains("no no-data value is stated", rows.Single(x => x.Id == "J-03").Text);
			Jp2Finding unit = rows.Single(x => x.Id == "J-04");
			Assert.Equal("WARN", unit.Status);
			Assert.Contains("is not stated", unit.Text);
			Assert.Contains("NOT assumed to be metres", unit.Text);
			Assert.Equal("WARN", rows.Single(x => x.Id == "J-07").Status);
		}
	}

	[Fact]
	public void TheHeightSystemTheUserGivesIsKeptWhenNothingBesideTheFileStatesAUnit()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Fmt("nothing_stated.jp2"), new Jp2OpenOptions { JobVertical = "EPSG:6360" }))
		{
			Assert.Equal("EPSG:6360", s.Info.Vertical);
		}
	}

	[Theory]
	[InlineData("Elevation in meters (above/below sea level)", true, "metre", 1.0)]
	[InlineData("heights in U.S. feet", true, "US survey foot", 1200.0 / 3937.0)]
	[InlineData("Elevation in feet", true, "international foot", 0.3048)]
	[InlineData("m", true, "metre", 1.0)]
	[InlineData("elevation in meters and feet", false, "", 0.0)]
	[InlineData("count of pixels", false, "", 0.0)]
	public void AUnitIsReadFromWordsAndTwoUnitsInOneTextStateNothing(string text, bool known, string name, double factor)
	{
		bool ok = Jp2Sidecars.TryParseUnit(text, out string n, out double f);
		Assert.Equal(known, ok);
		if (known)
		{
			Assert.Equal(name, n);
			Assert.Equal(factor, f, 12);
		}
	}

	[Fact]
	public void APaletteRasterIsClassesAndIsRefusedAsHeights()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Fmt("landcover_palette.jp2"), new Jp2OpenOptions()))
		{
			Assert.Equal(Jp2ValueKind.Classes, s.Facts.Kind);
			Assert.Contains("palette", s.Facts.KindWhy);
			Assert.Equal("BLOCK", s.Facts.Findings("landcover_palette.jp2").Single(x => x.Id == "J-07").Status);
		}
		TerraException ex = Assert.Throws<TerraException>(() => RasterOpener.Open(Fmt("landcover_palette.jp2"), FileKind.Jp2, "", ""));
		Assert.Contains("This raster looks like classes, not heights", ex.Msg.Text);
		Assert.Equal("E110", ex.Msg.Code);
	}

	[Fact]
	public void AnEightBitRasterOfFiveDifferentValuesIsClassesEvenWithoutAPaletteOrATable()
	{
		TerraException ex = Assert.Throws<TerraException>(() => RasterOpener.Open(Fmt("classes_plain.jp2"), FileKind.Jp2, "", ""));
		Assert.Contains("This raster looks like classes, not heights", ex.Msg.Text);
		Assert.Contains("only 5 different values", ex.Msg.Evidence);
	}

	[Fact]
	public void SidecarsAreRecognisedByNameAndTheLayerFileBelongsToTheOneRasterOfItsFolder()
	{
		string d = MassGisFolder();
		try
		{
			string raster = Path.Combine(d, "Lidar_Elevation_2013to2021.jp2");
			foreach (string n in new[] { "Lidar_Elevation_2013to2021.jp2.aux.xml", "Lidar_Elevation_2013to2021.jp2.xml", "Lidar_Elevation_2013to2021.jp2.vat.dbf", "Lidar_Elevation_2013to2021.jp2.vat.CPG", "Lidar_Elevation_2013to2021.jp2.vat.dbf.xml", "Elevation from Lidar (2013-2021).lyr", "Elevation from Lidar (2013-2021).lyrx" })
			{
				Assert.True(Jp2Sidecars.TryGetOwner(Path.Combine(d, n), out string owner, out string role), n);
				Assert.Equal(raster, owner);
				Assert.NotEmpty(role);
			}
			// with two rasters in the folder a layer file belongs to neither
			File.Copy(raster, Path.Combine(d, "other.jp2"));
			Assert.False(Jp2Sidecars.TryGetOwner(Path.Combine(d, "Elevation from Lidar (2013-2021).lyr"), out _, out _));
			Assert.False(Jp2Sidecars.TryGetOwner(Path.Combine(d, "expected_sha256.txt"), out _, out _));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheValueTableReaderRefusesFilesThatAreNotDbfTables()
	{
		string f = Path.Combine(Path.GetTempPath(), "terra-notdbf-" + Guid.NewGuid().ToString("N") + ".dbf");
		try
		{
			File.WriteAllBytes(f, new byte[200]);
			Assert.Throws<InvalidDataException>(() => DbfTable.Read(f));
			File.WriteAllBytes(f, new byte[10]);
			Assert.Throws<InvalidDataException>(() => DbfTable.Read(f));
		}
		finally { File.Delete(f); }
	}
}
