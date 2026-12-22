using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>
/// FIXZ-10..: real-world delivery quirks of point clouds. LAS 1.0 to 1.4, point formats 0 to 10, LAZ, a coordinate system written as GeoKeys, WKT 1, WKT 2 or a compound system, none at all, header bounds that are empty or
/// wrong, points never classified, files of several systems in one folder. Each file is either usable or has a line with a specific reason and an action.
/// </summary>
[Collection("Localization")]
public sealed class FixZCloudTests
{
	public static IEnumerable<object[]> AllClouds()
	{
		foreach (string f in Directory.GetFiles(ZKit.Dir("clouds")).OrderBy(x => x, StringComparer.Ordinal))
		{
			yield return new object[] { Path.GetFileName(f) };
		}
	}

	[Theory]
	[MemberData(nameof(AllClouds))]
	public void EveryDeliveryFixture_IsReadable_WithItsPointsAndItsExtent(string name)
	{
		DataFileInfo f = ZKit.Facts(ZKit.Cloud(name));
		Assert.Equal(DataKind.PointCloud, f.Kind);
		Assert.Equal("", f.ReadError);
		Assert.Equal(240, f.Points);
		Assert.NotNull(f.Extent);
		Assert.True(f.Extent[1] > f.Extent[0] && f.Extent[3] > f.Extent[2], name + " has no extent");
		Assert.Matches("^(LAS|LAZ) 1\\.[0-4] point cloud$", f.Format);
	}

	[Theory]
	[InlineData("nocrs_las12_fmt1.laz")]
	[InlineData("las10_nocrs.las")]
	[InlineData("las11_nocrs.las")]
	[InlineData("fmt0_las12_nocrs.laz")]
	[InlineData("fmt3_las12_nocrs.laz")]
	[InlineData("fmt5_las13_nocrs.laz")]
	[InlineData("fmt6_las14_nocrs.laz")]
	[InlineData("fmt8_las14_nocrs.laz")]
	[InlineData("fmt10_las14_nocrs.laz")]
	[InlineData("utrecht_rd_nocrs.laz")]
	[InlineData("valparaiso_utm19s_nocrs.laz")]
	[InlineData("nairobi_utm37s_nocrs.laz")]
	[InlineData("kyoto_jgd2011_vi_nocrs.laz")]
	public void AFileWithoutACoordinateSystem_IsALineThatNeedsOne_NotADeadEnd(string name)
	{
		DataFileInfo f = ZKit.Facts(ZKit.Cloud(name));
		Assert.True(f.CrsMissing, name);
		DataLine line = DataLines.One(f, false);
		Assert.Equal(DataLineStatus.NeedsCrs, line.Status);
		Assert.True(line.CanSetCrs);
		Assert.Contains("Set the coordinate system", line.NextStep);
	}

	[Theory]
	[InlineData("geokeys_2249_las12_fmt1.las", "EPSG:2249", "usft", "Massachusetts")]
	[InlineData("wkt1_2249_las14_fmt6.laz", "EPSG:2249", "usft", "Massachusetts")]
	[InlineData("wkt2_26986_las14_fmt7.laz", "EPSG:26986", "m", "Massachusetts")]
	[InlineData("compound_6491_6360_las14_fmt6.laz", "EPSG:6491", "m", "Massachusetts")]
	[InlineData("USGS_LPC_MA_CentralEastern_2021_B21_19TCH123456.laz", "EPSG:6348", "m", "UTM zone 19N")]
	[InlineData("utm19n_las12_fmt0.las", "EPSG:26919", "m", "UTM zone 19N")]
	public void AStatedCoordinateSystem_IsReadFromGeoKeysWktOrACompoundSystem_AndShownWithItsUnit(string name, string crs, string unit, string words)
	{
		DataFileInfo f = ZKit.Facts(ZKit.Cloud(name));
		Assert.False(f.CrsMissing, name);
		Assert.StartsWith(crs, f.Crs);
		Assert.Equal(unit, f.UnitId);
		Assert.Contains(words, f.CrsName);
		DataLine line = DataLines.One(f, false);
		Assert.Equal(DataLineStatus.Ok, line.Status);
		Assert.StartsWith("OK: ", line.Text);
		Assert.Contains("240 points", line.Text);
		Assert.Contains("CRS " + crs.Substring(0, 5), line.Text.Replace("CRS NAD", "CRS EPSG:2").Replace("CRS WGS", "CRS EPSG:2") + "EPSG:", StringComparison.Ordinal);
	}

	[Fact]
	public void AHeaderThatStatesNoBounds_IsMeasuredFromThePoints_NotShownAtTheOrigin()
	{
		using PointCloudFile file = PointCloudFile.Open(ZKit.Cloud("wrongbounds_2249_las12.las"));
		Assert.True(file.HeaderBoundsEmpty);
		Assert.True(file.MeasureBoundsIfSuspect());
		Assert.True(file.BoundsMeasured);
		Assert.InRange(file.Bounds.MinX, 761000, 762000);
		Assert.InRange(file.Bounds.MinY, 2961000, 2962000);
		IngestItem item = Ingest.Classify(ZKit.Cloud("wrongbounds_2249_las12.las"), "");
		Assert.DoesNotContain("extent 0,0 to 0,0", item.Note);
	}

	[Fact]
	public void AHeaderWhoseBoundsAreWrongButNotEmpty_DoesNotMakeTheFileLookEmptyForTheArea()
	{
		string dir = ZKit.TempDir();
		try
		{
			string path = Path.Combine(dir, "wrong.las");
			File.Copy(ZKit.Cloud("geokeys_2249_las12_fmt1.las"), path);
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
			{
				fs.Seek(179, SeekOrigin.Begin);
				byte[] b = new byte[48];
				Buffer.BlockCopy(BitConverter.GetBytes(10.0), 0, b, 0, 8);
				Buffer.BlockCopy(BitConverter.GetBytes(5.0), 0, b, 8, 8);
				Buffer.BlockCopy(BitConverter.GetBytes(10.0), 0, b, 16, 8);
				Buffer.BlockCopy(BitConverter.GetBytes(5.0), 0, b, 24, 8);
				fs.Write(b, 0, 48);
			}
			using PointCloudSet set = PointCloudSet.Open(new[] { path }, census: true);
			PointBounds real = set.Infos[0].Bounds.Value;
			// the cloud is presented in metres (its system counts in US survey feet): 761,192 ft = 232,012 m
			Assert.InRange(real.MinX, 232000, 233000);
			PointSet pts = set.Read(new PointQuery { XMin = 232000, XMax = 233000, YMin = 902000, YMax = 903000, ExcludeWithheld = false });
			Assert.Equal(240, pts.Count);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void PointsNeverClassified_AreSaidPlainly_AndUsableOnceClassZeroIsChosen()
	{
		DataFileInfo f = ZKit.Facts(ZKit.Cloud("emptyclass_las14_fmt8.laz"));
		Assert.True(f.AllUnclassified);
		DataLine blocked = DataLines.One(f, false, zeroSelected: false);
		Assert.Equal(DataLineStatus.Cannot, blocked.Status);
		Assert.Contains("no point is classified", blocked.Text);
		Assert.Contains("A-22", blocked.NextStep);
		DataLine used = DataLines.One(f, false, zeroSelected: true);
		Assert.Equal(DataLineStatus.Ok, used.Status);
		Assert.Contains("every point is used as ground", used.Text);
		Assert.True(AuditFixes.TryGet("A-22", out var fix));
		Assert.Equal("Points.Classes=0,2,66,9", fix.settings[0]);
	}

	private static Job JobOf(params string[] paths)
	{
		Job job = new Job();
		foreach (string p in paths)
		{
			job.Sources.Add(new JobSource { Path = p });
		}
		return job;
	}

	private static List<AuditItem> Audit(Job job)
	{
		var prepared = PipelineRunner.Prepare(job);
		foreach (IDisposable d in prepared.handles)
		{
			d.Dispose();
		}
		return prepared.audit.Items.ToList();
	}

	[Fact]
	public void WithoutANamedSystemTheAuditBlocks_WithANamedOneItUsesItAndSaysSo()
	{
		string p = ZKit.Cloud("nocrs_las12_fmt1.laz");
		Assert.Contains(Audit(JobOf(p)), i => i.Id == "A-02" && i.Status == "BLOCK");
		Job named = JobOf(p);
		named.Sources[0].Crs = "EPSG:2249";
		named.Sources[0].VerticalUnit = "usft";
		List<AuditItem> items = Audit(named);
		Assert.DoesNotContain(items, i => i.Status == "BLOCK");
		Assert.Contains(items, i => i.Id == "A-02" && i.Status == "WARN" && i.Name.StartsWith("CRS assumed"));
		Assert.Contains(items, i => i.Id == "A-03" && i.Name == "Height unit named by you: usft");
	}

	[Fact]
	public void TheNamedHeightUnit_ScalesTheHeights_AndNothingElse()
	{
		string p = ZKit.Cloud("nocrs_las12_fmt1.laz");
		double Zmax(string unit)
		{
			using PointCloudSet set = PointCloudSet.Open(new[] { p }, census: true, default(System.Threading.CancellationToken), null, _ => ("EPSG:2249", null), _ => unit);
			return set.Read(new PointQuery { ExcludeWithheld = false }).Z.Take(240).Max();
		}
		double metres = Zmax("m");
		double usft = Zmax("usft");
		double feet = Zmax("ft");
		Assert.Equal(metres * VerticalUnitChoice.UsSurveyFoot, usft, 3);
		Assert.Equal(metres * 0.3048, feet, 3);
		// no named unit: the heights follow the unit of the plan coordinates (US survey feet here), as before
		using PointCloudSet plain = PointCloudSet.Open(new[] { p }, census: true, default(System.Threading.CancellationToken), null, _ => ("EPSG:2249", null));
		Assert.Equal(usft, plain.Read(new PointQuery { ExcludeWithheld = false }).Z.Take(240).Max(), 3);
	}

	[Fact]
	public void FilesOfSeveralCoordinateSystemsInOneFolder_GiveOneClearBlock_ThatNamesTheGroups()
	{
		Job job = JobOf(ZKit.Cloud("wkt1_2249_las14_fmt6.laz"), ZKit.Cloud("utm19n_las12_fmt0.las"));
		List<AuditItem> items = Audit(job);
		AuditItem same = items.Single(i => i.Name == "Same CRS on every point-cloud file");
		Assert.Equal("BLOCK", same.Status);
		Assert.Contains("wkt1_2249_las14_fmt6.laz", same.Evidence);
		Assert.Contains("utm19n_las12_fmt0.las", same.Evidence);
		var facts = new[] { ZKit.Facts(ZKit.Cloud("wkt1_2249_las14_fmt6.laz")), ZKit.Facts(ZKit.Cloud("utm19n_las12_fmt0.las")), ZKit.Facts(ZKit.Cloud("geokeys_2249_las12_fmt1.las")) };
		var groups = DataLines.SystemGroups(facts);
		Assert.Equal(2, groups.Count);
		Assert.Equal(2, groups.Single(g => g.Crs.StartsWith("EPSG:2249")).Paths.Count);
		Assert.Contains("different coordinate systems", DataLines.MixedText(groups, false));
	}

	[Fact]
	public void AGeoTiffWithoutACoordinateSystem_TakesTheNamedOne_AndSaysItWasAssumed()
	{
		string dir = ZKit.TempDir();
		try
		{
			string tif = Terra.Tests.AnyPlace.NoCountryDefaultsTests.WriteTile(dir, "nocrs.tif", "", 761000, 2961000);
			Assert.Contains(Audit(JobOf(tif)), i => i.Id == "A-02" && i.Status == "BLOCK");
			DataFileInfo f = ZKit.Facts(tif);
			Assert.True(f.CrsMissing);
			Job named = JobOf(tif);
			named.Sources[0].Crs = "EPSG:2249";
			List<AuditItem> items = Audit(named);
			Assert.DoesNotContain(items, i => i.Status == "BLOCK" && i.Id == "A-02");
			Assert.Contains(items, i => i.Id == "A-02" && i.Status == "WARN" && i.Name.StartsWith("CRS assumed"));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AHeaderWithAZeroScale_IsALineThatSaysWhy_NotACrashOrASilentEmptyFile()
	{
		string dir = ZKit.TempDir();
		try
		{
			string path = Path.Combine(dir, "zeroscale.las");
			File.Copy(ZKit.Cloud("geokeys_2249_las12_fmt1.las"), path);
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
			{
				fs.Seek(131, SeekOrigin.Begin);
				fs.Write(BitConverter.GetBytes(0.0), 0, 8);
			}
			DataFileInfo f = ZKit.Facts(path);
			DataLine line = DataLines.One(f, false);
			Assert.NotEqual(DataLineStatus.Ok, line.Status);
			Assert.False(string.IsNullOrWhiteSpace(line.Text));
			Assert.Equal(DataLineStatus.Cannot, line.Status);
			Assert.StartsWith("Cannot be read: ", line.Text);
		}
		finally { Directory.Delete(dir, true); }
	}
}
