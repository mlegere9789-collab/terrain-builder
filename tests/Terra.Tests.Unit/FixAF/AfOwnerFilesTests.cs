using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixAF;

/// <summary>AF-1: the files of the owner's upload and the committed delivery fixtures go through the data step; each has a status, a reason and details.</summary>
public sealed class AfOwnerFilesTests
{
	private static string Dir(string sub) => Path.Combine(RepoFiles.Root, "tests", "data", "lidar_delivery", sub);

	[Fact]
	public void OwnerUpload_AddFolder_EveryFileHasStatusReasonAndDetails()
	{
		string root = Dir("owner_upload");
		List<AfRow> rows = AfKit.Add(new[] { root });
		AfKit.Dump("af1_owner_upload_add_folder", AfKit.Table("Add folder: owner_upload (11 map layers + 7 sidecars of the JPEG 2000 raster)", rows, root));
		Assert.True(rows.Count >= 18, "files listed: " + rows.Count);
		AfInvariants.AssertClean(rows);
	}

	[Fact]
	public void OwnerUpload_AddFiles_OneByOne_EveryFileHasStatusReasonAndDetails()
	{
		string root = Dir("owner_upload");
		string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToArray();
		List<AfRow> all = new List<AfRow>();
		foreach (string f in files)
		{
			all.AddRange(AfKit.Add(new[] { f }));
		}
		AfKit.Dump("af1_owner_upload_add_files_one_by_one", AfKit.Table("Add files, one at a time", all, root));
		Assert.Equal(files.Length, all.Count);
		AfInvariants.AssertClean(all);
	}

	[Fact]
	public void DeliveryFixtures_Clouds_AddFolder_EveryFileHasStatusReasonAndDetails()
	{
		string root = Dir("clouds");
		List<AfRow> rows = AfKit.Add(new[] { root });
		AfKit.Dump("af1_clouds_add_folder", AfKit.Table("Add folder: clouds (LAS/LAZ fixtures)", rows, root));
		Assert.True(rows.Count >= 20);
		AfInvariants.AssertClean(rows);
	}

	[Fact]
	public void DeliveryFixtures_NonData_AddFolder_EveryFileHasStatusReasonAndDetails()
	{
		string root = Dir("nondata");
		List<AfRow> rows = AfKit.Add(new[] { root });
		AfKit.Dump("af1_nondata_add_folder", AfKit.Table("Add folder: nondata", rows, root));
		AfInvariants.AssertClean(rows);
	}

	[Fact]
	public void OwnerSideFiles_WithTheInventedRaster_AddFolder_EveryFileHasStatusReasonAndDetails()
	{
		// the same delivery as the owner's, with an invented raster in place of the 3 GB one (tests/data/PROVENANCE.md)
		string root = Path.Combine(RepoFiles.Root, "tests", "data", "jp2", "massgis_like");
		List<AfRow> rows = AfKit.Add(new[] { root });
		AfKit.Dump("af1_massgis_like_add_folder", AfKit.Table("Add folder: massgis_like (invented raster + the owner's side files)", rows, root));
		Assert.NotEmpty(rows);
		AfInvariants.AssertClean(rows);
		AfRow raster = rows.Single(r => Path.GetFileName(r.Path) == "Lidar_Elevation_2013to2021.jp2");
		Assert.True(raster.Line.Status == DataLineStatus.Ok || raster.Line.Status == DataLineStatus.NeedsCrs, "raster line: " + raster.Line.Status + " " + raster.Line.Text);
		// the side files are beside their raster and in the list: no "missing data file" advice
		Assert.All(rows.Where(r => r.Path.EndsWith(".jp2.xml", StringComparison.Ordinal) || r.Path.EndsWith(".jp2.aux.xml", StringComparison.Ordinal)), r => Assert.DoesNotContain("not next to it", r.Line.NextStep));
	}
}
