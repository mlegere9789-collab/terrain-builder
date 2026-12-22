using System;
using System.IO;
using System.Linq;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>How a folder with a JPEG 2000 delivery is listed: the raster by its content, its sidecars as sidecars (not as files that cannot be used), a photograph as a photograph.</summary>
public sealed class Jp2IngestTests
{
	private static string Mass()
	{
		string d = Jp2Fixtures.NewTemp("ingest");
		Jp2Fixtures.CopyDir(Path.Combine(Jp2Fixtures.Dir, "massgis_like"), d);
		File.Delete(Path.Combine(d, "expected_sha256.txt"));
		File.Delete(Path.Combine(d, "expected_window_1020_0_80x40.bin"));
		return d;
	}

	[Fact]
	public void TheRasterIsRecognisedByItsContentEvenWithAnotherNameOrNoExtension()
	{
		string d = Jp2Fixtures.NewTemp("content");
		try
		{
			string src = Path.Combine(Jp2Fixtures.Dir, "massgis_like", "Lidar_Elevation_2013to2021.jp2");
			string noext = Path.Combine(d, "download");
			File.Copy(src, noext);
			Assert.Equal(FileKind.Jp2, FileDetect.DetectFile(noext));
			string raw = Path.Combine(d, "tile.bin");
			File.Copy(Path.Combine(Jp2Fixtures.Codec("rev_s16.j2k")), raw);
			Assert.Equal(FileKind.Jp2, FileDetect.DetectFile(raw));
			Assert.True(RasterOpener.IsExtraRaster(FileKind.Jp2));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ADeliveryFolderListsTheRasterAndSaysWhatEachSidecarIsUsedFor()
	{
		string d = Mass();
		try
		{
			IngestResult r = Ingest.Expand(new[] { d }, Path.Combine(d, "cache"));
			IngestItem raster = Assert.Single(r.Items, i => i.Kind == InputKind.Elevation);
			Assert.EndsWith("Lidar_Elevation_2013to2021.jp2", raster.Path);
			Assert.StartsWith("JPEG 2000 raster, 1,400 x 900 cells, 1 band 16-bit signed, cell 0.5", raster.Note);
			Assert.Contains("CRS EPSG:26919", raster.Note);
			Assert.Contains("values -77..1064 (metres", raster.Note);
			Assert.Contains("nodata 1099", raster.Note);
			var side = r.Items.Where(i => i.Kind == InputKind.WorldFile).ToList();
			Assert.Equal(7, side.Count);
			Assert.All(side, i => Assert.StartsWith("sidecar of Lidar_Elevation_2013to2021.jp2 (", i.Note));
			Assert.DoesNotContain(r.Items, i => i.Kind == InputKind.Other);
			Assert.Contains(side, i => i.Note.Contains("used for the coordinate system, statistics and no-data value"));
			Assert.Contains(side, i => i.Note.Contains("used for the coordinate system, units and no-data value"));
			Assert.Contains(side, i => i.Note.Contains("read to tell heights from classes"));
			Assert.Contains(side, i => i.Note.Contains("a display style, not read"));
			// the inventory (what the audit and the file list print) does not count them among the files that will not be used
			var inv = Ingest.Inventory(r);
			Assert.DoesNotContain(inv, x => x.Name == "Files that will not be used");
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void AJpeg2000PhotographStaysAPhotographAndAPaletteRasterIsNotElevation()
	{
		string d = Jp2Fixtures.NewTemp("photo");
		try
		{
			File.Copy(Path.Combine(Jp2Fixtures.Dir, "formats", "landcover_palette.jp2"), Path.Combine(d, "map.jp2"));
			File.Copy(Jp2Fixtures.Codec("three_components.j2k"), Path.Combine(d, "ortho.j2k"));
			IngestItem a = Ingest.Classify(Path.Combine(d, "map.jp2"), d);
			IngestItem b = Ingest.Classify(Path.Combine(d, "ortho.j2k"), d);
			Assert.Equal(InputKind.Photo, a.Kind);
			Assert.Equal(InputKind.Photo, b.Kind);
			Assert.StartsWith("JPEG 2000 image", b.Note);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ASingleBandRasterWithMoreThanEightBitsIsElevationAndAnEightBitOneNeedsAReasonToBe()
	{
		string d = Jp2Fixtures.NewTemp("bits");
		try
		{
			File.Copy(Jp2Fixtures.Codec("rev_u12.j2k"), Path.Combine(d, "a.j2k"));
			File.Copy(Jp2Fixtures.Codec("rev_u8.j2k"), Path.Combine(d, "b.j2k"));
			File.Copy(Jp2Fixtures.Codec("rev_u8.j2k"), Path.Combine(d, "dem_2m.j2k"));
			Assert.Equal(InputKind.Elevation, Ingest.Classify(Path.Combine(d, "a.j2k"), d).Kind);
			Assert.Equal(InputKind.Photo, Ingest.Classify(Path.Combine(d, "b.j2k"), d).Kind);
			Assert.Equal(InputKind.Elevation, Ingest.Classify(Path.Combine(d, "dem_2m.j2k"), d).Kind);
			Assert.Contains("WITHOUT georeference", Ingest.Classify(Path.Combine(d, "a.j2k"), d).Note);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ADamagedOrUnsupportedJpeg2000FileIsListedWithItsReason()
	{
		string d = Jp2Fixtures.NewTemp("bad");
		try
		{
			byte[] b = File.ReadAllBytes(Jp2Fixtures.Codec("rev_s16.j2k"));
			Array.Resize(ref b, 30);
			File.WriteAllBytes(Path.Combine(d, "cut.j2k"), b);
			IngestItem it = Ingest.Classify(Path.Combine(d, "cut.j2k"), d);
			Assert.Equal(InputKind.Other, it.Kind);
			Assert.StartsWith("JPEG 2000 file that cannot be used:", it.Note);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheSidecarsOfAGeoTiffAreNotTakenForSidecarsOfARasterThatIsNotThere()
	{
		string d = Jp2Fixtures.NewTemp("other");
		try
		{
			File.WriteAllText(Path.Combine(d, "tile.xml"), "<metadata/>");
			File.WriteAllText(Path.Combine(d, "tile.prj"), "x");
			Assert.False(Jp2Sidecars.TryGetOwner(Path.Combine(d, "tile.xml"), out _, out _));
			Assert.NotEqual(InputKind.WorldFile, Ingest.Classify(Path.Combine(d, "tile.xml"), d).Kind);
		}
		finally { Directory.Delete(d, true); }
	}
}
