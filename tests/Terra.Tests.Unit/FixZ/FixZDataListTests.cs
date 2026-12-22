using System;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>
/// FIXZ-01..: the data list. The owner added a folder of map layers (outline polygons of the LiDAR tile index, parcels, census blocks ...) and the wizard said "11 files cannot be used" while the list stayed empty and
/// the details blank. Every file must have a line with a plain status; map layers and documents are skipped with a reason, not counted as failures; the status sentence says there is no elevation data and points to
/// "Find data for my place"; the counts are computed from the lines.
/// </summary>
public sealed class FixZDataListTests
{
	[Fact]
	public void TheLidarIndexDxfOfTheOwner_IsSkippedWithItsLayerAndShapeCount()
	{
		DataFileInfo f = ZKit.Facts(ZKit.MassGis("GISDATA.LIDARINDEX_POLY_CURRENT_BEST.dxf"));
		Assert.Equal(DataKind.Skipped, f.Kind);
		Assert.Equal("GISDATA.LIDARINDEX_POLY_CURRENT_BEST", f.MapLayer);
		Assert.Equal(1, f.MapShapes);
		Assert.True(f.LidarIndex);
		DataLine line = DataLines.One(f, false);
		Assert.Equal(DataLineStatus.Skipped, line.Status);
		Assert.Equal("Skipped: a map layer of polygon outlines (GISDATA.LIDARINDEX_POLY_CURRENT_BEST, 1 shape), not elevation data", line.Text);
		Assert.Contains("Find data for my place", line.NextStep);
	}

	[Fact]
	public void AnotherMapLayerOfTheOwner_IsSkippedToo_WithoutTheLidarAdvice()
	{
		DataFileInfo f = ZKit.Facts(ZKit.MassGis("GISDATA.MHCTOWNS_POLY.dxf"));
		DataLine line = DataLines.One(f, false);
		Assert.Equal(DataLineStatus.Skipped, line.Status);
		Assert.StartsWith("Skipped: a map layer of polygon outlines (GISDATA.MHCTOWNS_POLY, ", line.Text);
		Assert.EndsWith("), not elevation data", line.Text);
		Assert.False(f.LidarIndex);
		Assert.DoesNotContain("Find data", line.NextStep);
	}

	[Fact]
	public void TheWholeAddFolderPath_ListsEveryFile_SaysThereIsNoElevationData_AndOffersFindData()
	{
		// the headless equivalent of pressing Add folder: expand, classify, check, describe, build the lines and the status sentence
		var facts = ZKit.FolderFacts(ZKit.Dir("massgis"));
		Assert.Equal(2, facts.Count);
		var lines = DataLines.Build(facts, false);
		Assert.Equal(facts.Count, lines.Count);
		Assert.All(lines, l => Assert.Equal(DataLineStatus.Skipped, l.Status));
		DataLineSummary sum = DataLines.Summarise(lines, false);
		Assert.Equal(2, sum.Skipped);
		Assert.Equal(0, sum.Cannot);
		Assert.True(sum.OfferFindData);
		Assert.StartsWith("No elevation or LiDAR data in these 2 files. They are map layers.", sum.Headline);
		Assert.Contains("For the LiDAR index: it shows which LiDAR tiles cover which area; use Find data for my place... to get the LiDAR itself.", sum.Headline);
		var check = DataLines.CheckLines(lines, false);
		Assert.Equal(2, check.Count);
		Assert.All(check, c => Assert.False(string.IsNullOrWhiteSpace(c.Text)));
	}

	[Fact]
	public void ElevenMapLayersGiveElevenLines_AndNoFailure()
	{
		string dir = ZKit.TempDir();
		try
		{
			for (int i = 0; i < 11; i++)
			{
				File.Copy(ZKit.MassGis("GISDATA.MHCTOWNS_POLY.dxf"), Path.Combine(dir, "GISDATA.LAYER" + i + "_POLY.dxf"));
			}
			var lines = DataLines.Build(ZKit.FolderFacts(dir), false);
			Assert.Equal(11, lines.Count);
			Assert.All(lines, l => Assert.Equal(DataLineStatus.Skipped, l.Status));
			Assert.Equal("No elevation or LiDAR data in these 11 files. They are map layers.", DataLines.Summarise(lines, false).Headline);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AMixedDeliveryFolder_ClassifiesEveryFileByContent_AndTheCountsAgreeWithTheList()
	{
		var facts = ZKit.FolderFacts(ZKit.Dir("nondata"));
		var by = facts.ToDictionary(f => f.FileName, f => f);
		Assert.Equal(DataKind.Skipped, by["Lidar_Index_Tiles.dxf"].Kind);
		Assert.Equal("tileindex.dxf", by["Lidar_Index_Tiles.dxf"].Reason);
		Assert.Equal(4, by["Lidar_Index_Tiles.dxf"].MapShapes);
		Assert.Equal("tileindex.shp", by["Latest_and_Best_Lidar_Index.shp"].Reason);
		Assert.Equal("shapefile.part", by["Latest_and_Best_Lidar_Index.dbf"].Reason);
		Assert.Equal("shapefile.part", by["Latest_and_Best_Lidar_Index.shx"].Reason);
		Assert.Equal(DataKind.Sidecar, by["Latest_and_Best_Lidar_Index.prj"].Kind);
		Assert.Equal("tileindex.geojson", by["lidar_tile_index.geojson"].Reason);
		Assert.Equal("tileindex.kml", by["tile_outlines.kml"].Reason);
		Assert.Equal("document.readme", by["README.txt"].Reason);
		Assert.Equal("document.metadata", by["tile_metadata.xml"].Reason);
		Assert.Equal("document.report", by["delivery_report.pdf"].Reason);
		Assert.Equal("document.table", by["tile_list.csv"].Reason);
		var lines = DataLines.Build(facts, false);
		Assert.Equal(facts.Count, lines.Count);
		DataLineSummary s = DataLines.Summarise(lines, false);
		Assert.Equal(0, s.Cannot);
		Assert.Equal(lines.Count(l => l.Status == DataLineStatus.Skipped), s.Skipped);
		Assert.Equal(s.Total, s.Ok + s.NeedsCrs + s.Cannot + s.Skipped + s.Checking + s.Notes);
		Assert.True(s.OfferFindData);
	}

	[Fact]
	public void TheCountsOfTheStatusSentence_AreComputedFromTheLines_WhateverTheMix()
	{
		var files = new[]
		{
			new DataFileInfo { Path = "/a/ok.laz", Kind = DataKind.PointCloud, Level = "PASS", Format = "LAZ 1.4 point cloud", Points = 200000, Crs = "EPSG:2249", CrsName = "NAD83 / Massachusetts Mainland (ftUS)" },
			new DataFileInfo { Path = "/a/nocrs.laz", Kind = DataKind.PointCloud, Level = "PASS", Format = "LAZ 1.2 point cloud", Points = 240, CrsMissing = true },
			new DataFileInfo { Path = "/a/bad.laz", Kind = DataKind.PointCloud, Level = "BLOCK", Problem = "unreadable", ReadError = "The file ends before its last point." },
			new DataFileInfo { Path = "/a/index.dxf", Kind = DataKind.Skipped, Reason = "tileindex.dxf", MapLayer = "X", MapShapes = 3 },
			new DataFileInfo { Path = "/a/wait.laz", Kind = DataKind.PointCloud }
		};
		var lines = DataLines.Build(files, false);
		Assert.Equal("OK: LAZ 1.4 point cloud, 200,000 points, CRS NAD83 / Massachusetts Mainland (ftUS)", lines[0].Text);
		Assert.Equal(DataLineStatus.NeedsCrs, lines[1].Status);
		Assert.True(lines[1].CanSetCrs);
		Assert.StartsWith("Needs a coordinate system", lines[1].Text);
		Assert.Equal("Cannot be read: The file ends before its last point.", lines[2].Text);
		Assert.Equal(DataLineStatus.Checking, lines[4].Status);
		DataLineSummary s = DataLines.Summarise(lines, false);
		Assert.Equal((5, 1, 1, 1, 1, 1), (s.Total, s.Ok, s.NeedsCrs, s.Cannot, s.Skipped, s.Checking));
		Assert.Contains("1 file cannot be used", s.Headline);
		Assert.False(s.OfferFindData);
	}

	[Fact]
	public void FrenchLinesExist_ForEveryStatus()
	{
		var lines = DataLines.Build(new[]
		{
			new DataFileInfo { Path = "/a/index.dxf", Kind = DataKind.Skipped, Reason = "tileindex.dxf", MapLayer = "X", MapShapes = 3 },
			new DataFileInfo { Path = "/a/nocrs.laz", Kind = DataKind.PointCloud, Level = "PASS", CrsMissing = true }
		}, true);
		Assert.StartsWith("Ignoré", lines[0].Text);
		Assert.StartsWith("Il faut un système de coordonnées", lines[1].Text);
	}

	[Fact]
	public void ACadDrawingWithHeights_IsRecognisedAndSaidSpecifically_NotCalledNotRecognised()
	{
		string dir = ZKit.TempDir();
		try
		{
			string contours = Path.Combine(dir, "contours.dxf");
			File.WriteAllText(contours, "0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n8\nCONTOUR\n38\n12.5\n90\n2\n10\n0\n20\n0\n10\n5\n20\n5\n0\nENDSEC\n0\nEOF\n");
			string faces = Path.Combine(dir, "surface.dxf");
			File.WriteAllText(faces, "0\nSECTION\n2\nENTITIES\n0\n3DFACE\n8\nTIN\n10\n0\n20\n0\n30\n1\n11\n1\n21\n0\n31\n2\n12\n0\n22\n1\n32\n3\n13\n0\n23\n1\n33\n3\n0\nENDSEC\n0\nEOF\n");
			DataFileInfo c = ZKit.Facts(contours);
			Assert.Equal(DataKind.Other, c.Kind);
			Assert.Equal("cad.contours", c.Problem);
			DataLine cl = DataLines.One(c, false);
			Assert.Equal(DataLineStatus.Cannot, cl.Status);
			Assert.Contains("contour lines or 3D lines", cl.Text);
			Assert.Contains("break lines", cl.NextStep);
			DataFileInfo s = ZKit.Facts(faces);
			Assert.Equal("cad.surface", s.Problem);
			Assert.Contains("3D surfaces or points", DataLines.One(s, false).Text);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AShapefileOfThreeDLines_SaysItCanOnlyBeBreakLines()
	{
		string dir = ZKit.TempDir();
		try
		{
			byte[] shp = new byte[100];
			shp[2] = 0x27; shp[3] = 0x0A;
			shp[32] = 13;
			string path = Path.Combine(dir, "contours.shp");
			File.WriteAllBytes(path, shp);
			DataFileInfo f = ZKit.Facts(path);
			Assert.Equal("shapefile.lines3d", f.Problem);
			Assert.Contains("break lines", DataLines.One(f, false).Text);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void OneUnreadableFile_DoesNotStopTheFolder_AndIsListedWithItsReason()
	{
		string dir = ZKit.TempDir();
		try
		{
			File.Copy(ZKit.Cloud("wkt1_2249_las14_fmt6.laz"), Path.Combine(dir, "good.laz"));
			byte[] bytes = File.ReadAllBytes(ZKit.Cloud("wkt1_2249_las14_fmt6.laz"));
			File.WriteAllBytes(Path.Combine(dir, "truncated.laz"), bytes.Take(bytes.Length / 2).ToArray());
			File.WriteAllBytes(Path.Combine(dir, "empty.laz"), new byte[0]);
			var facts = ZKit.FolderFacts(dir);
			Assert.Equal(3, facts.Count);
			var lines = DataLines.Build(facts, false).ToDictionary(l => l.FileName);
			Assert.Equal(DataLineStatus.Ok, lines["good.laz"].Status);
			Assert.Equal(DataLineStatus.Cannot, lines["truncated.laz"].Status);
			Assert.StartsWith("Cannot be read: ", lines["truncated.laz"].Text);
			Assert.False(string.IsNullOrWhiteSpace(lines["truncated.laz"].NextStep));
			Assert.Equal(DataLineStatus.Cannot, lines["empty.laz"].Status);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ClassifySafeNeverThrowsForOneBadFile()
	{
		IngestItem item = Ingest.ClassifySafe(Path.Combine(Path.GetTempPath(), "terra-fixz-missing-" + Guid.NewGuid().ToString("N") + ".laz"), "");
		Assert.Equal(InputKind.Other, item.Kind);
		Assert.StartsWith("file that cannot be read", item.Note);
	}
}
