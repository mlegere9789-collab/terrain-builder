using System;
using System.IO;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>QC-2 F-07: a file given by its bare name (no folder) with accents and spaces works in every verb that reads one, in the current folder.</summary>
[Collection("WorkingFolder")]
public sealed class BareFileNameTests
{
	private const string Job = "{\"Sources\":[{\"Path\":\"dém un.tif\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":1059242,\"YMin\":6305757,\"XMax\":1059262,\"YMax\":6305777},\"Surface\":{\"Mode\":\"ExactGrid\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true,\"Style\":{\"ContourInterval\":0}}";

	private static string Prepare()
	{
		string dir = CliHarness.NewFolder("bare");
		File.Copy(CliHarness.TutorialTif, Path.Combine(dir, "dém un.tif"));
		File.WriteAllText(Path.Combine(dir, "jôb été.terrajob"), Job);
		File.Copy(CliHarness.AutzenLas, Path.Combine(dir, "nuée.las"));
		return dir;
	}

	private static void NoPathComplaint((int Code, string Out, string Err) r)
	{
		string all = r.Out + r.Err;
		Assert.DoesNotContain("empty string", all);
		Assert.DoesNotContain("unexpected error", all);
		Assert.DoesNotContain("not valid", all);
	}

	[Fact]
	public void AuditOfABareGeoTiffNameWorks()
	{
		string dir = Prepare();
		try
		{
			var r = CliHarness.Run(dir, "audit", "dém un.tif");
			NoPathComplaint(r);
			Assert.Equal(0, r.Code);
			Assert.Contains("A-01", r.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void IngestPointsAndAuditOfABareNameWork()
	{
		string dir = Prepare();
		try
		{
			foreach (string[] args in new[] { new[] { "ingest", "dém un.tif" }, new[] { "points", "nuée.las" }, new[] { "audit", "nuée.las", "--crs", "EPSG:2992" } })
			{
				var r = CliHarness.Run(dir, args);
				NoPathComplaint(r);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void BuildEstimateExportReportAndRebuildCompareOfABareJobNameWork()
	{
		string dir = Prepare();
		try
		{
			foreach (string[] args in new[]
			{
				new[] { "estimate", "jôb été.terrajob" },
				new[] { "build", "jôb été.terrajob", "--out", "sortie é" },
				new[] { "export", "jôb été.terrajob", "--format", "obj", "--out", "export é" },
				new[] { "report", "jôb été.terrajob", "--out", "rapport é" },
				new[] { "rebuild-compare", "jôb été.terrajob" },
			})
			{
				var r = CliHarness.Run(dir, args);
				NoPathComplaint(r);
				Assert.True(r.Code == 0, string.Join(" ", args) + " -> " + r.Code + "\n" + r.Out + r.Err);
			}
			Assert.True(File.Exists(Path.Combine(dir, "export é", "roundtrip.html")));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void CropToABareOutputNameWorksAndAnUnreadableInputIsExplainedNotACrash()
	{
		string dir = Prepare();
		try
		{
			var ok = CliHarness.Run(dir, "crop", "--in", "dém un.tif", "--bbox", "1059242,6305757,1059262,6305777", "--out", "coupé.tif");
			NoPathComplaint(ok);
			Assert.Equal(0, ok.Code);
			Assert.True(File.Exists(Path.Combine(dir, "coupé.tif")));
			// a folder that holds other things than elevation grids (a job file, a point cloud): a sentence and exit 2, never a NullReferenceException
			var bad = CliHarness.Run(dir, "crop", "--in", ".", "--bbox", "1059242,6305757,1059262,6305777", "--out", "coupé2.tif");
			Assert.DoesNotContain("NullReference", bad.Out + bad.Err);
			Assert.Equal(2, bad.Code);
		}
		finally { Directory.Delete(dir, true); }
	}
}
