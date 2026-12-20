using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Tests.AnyPlace;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Diff;

/// <summary>
/// Found by the differential suite (1.0.0 binaries against master): with no credit recorded the report, the OBJ/STEP/PLY/FBX headers and the
/// DXF/GeoJSON/GeoTIFF writers say "not recorded", but the accuracy contract printed "Source credit: . ." and a footer "()", and the IGES
/// description printed an empty "Source credit: ". A recorded credit must print exactly as 1.0.0 printed it.
/// </summary>
[Collection("Localization")]
public sealed class CreditConsistencyTests
{
	private static (VerificationReport Report, string Dir) Build(string dir)
	{
		string tile = NoCountryDefaultsTests.WriteTile(dir, "tile.tif", "EPSG:32719", 263000, 6370000);
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, tile);
		TerraApi.SetRectangle(job, 263010, 6370010, 263050, 6370050);
		job.Verify.OpenReport = false;
		job.Solid.Enabled = false;
		job.AcknowledgeAllWarnings = true;
		using PipelineResult res = PipelineRunner.Run(job);
		return (res.Parts[0].Verification, dir);
	}

	[Fact]
	public void ContractSaysNotRecordedInHtmlAndPdfWhenNoCreditIsNamed()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-credit-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			VerificationReport r = Build(dir).Report;
			ContractMeta none = new ContractMeta();
			string html = ContractReportWriter.ToHtml(r, none);
			Assert.Contains("<p>Source credit: " + Credit.NotRecordedText.Replace(">", "&gt;") + ".</p>", html);
			Assert.DoesNotContain("Source credit: . .", html);
			PdfDocument pdf = ContractReportWriter.ToPdf(r, none);
			Assert.Equal(Credit.NotRecordedText, pdf.FooterText);
			Assert.DoesNotContain("()", pdf.FooterText);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void ContractKeepsTheCreditAndLicenceExactlyAsBefore()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-credit-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			VerificationReport r = Build(dir).Report;
			// a credit with a known licence (the credit text of the IGN LiDAR HD tiles): the 1.0.0 wording
			ContractMeta ign = new ContractMeta { Attribution = Credit.IgnLidarHdCredit };
			Assert.Contains("<p>Source credit: IGN - Programme LiDAR HD. Licence Ouverte / Etalab 2.0.</p>", ContractReportWriter.ToHtml(r, ign));
			Assert.Equal("IGN - Programme LiDAR HD (Licence Ouverte / Etalab 2.0)", ContractReportWriter.ToPdf(r, ign).FooterText);
			// a credit that carries its own licence: no empty licence is appended
			ContractMeta own = new ContractMeta { Attribution = "Fuente: CIREN / IDE Chile (licencia CC BY 4.0)" };
			string html = ContractReportWriter.ToHtml(r, own);
			Assert.Contains("<p>Source credit: Fuente: CIREN / IDE Chile (licencia CC BY 4.0).</p>", html);
			Assert.DoesNotContain(". .", html);
			Assert.Equal("Fuente: CIREN / IDE Chile (licencia CC BY 4.0)", ContractReportWriter.ToPdf(r, own).FooterText);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void IgesDescriptionKeepsARecordedCreditAndWrapsTheNotRecordedText()
	{
		Assert.Equal("Source credit: IGN - Programme LiDAR HD", ExportService.IgesCreditLines("IGN - Programme LiDAR HD"));
		string[] lines = ExportService.IgesCreditLines("").Split('\n');
		Assert.All(lines, l => Assert.True(l.Length <= 72, l));
		Assert.Equal("Source credit: " + Credit.NotRecordedText, string.Join(" ", lines));
		Assert.Equal(ExportService.IgesCreditLines(""), ExportService.IgesCreditLines("   "));
	}

	[Fact]
	public void SpotHeightGeoJsonNamesTheCoordinateSystemOfTheModelNotLambert93()
	{
		Assert.Equal(",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"urn:ogc:def:crs:EPSG::2154\"}}", DerivedCommands.SpotCrsMember("EPSG:2154")); // as 1.0.0 wrote it
		Assert.Equal(",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"urn:ogc:def:crs:EPSG::32719\"}}", DerivedCommands.SpotCrsMember("EPSG:32719"));
		Assert.Equal(",\"crs_not_recorded\":true", DerivedCommands.SpotCrsMember(""));
		string dir = Path.Combine(Path.GetTempPath(), "terra-spotcrs-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			string tile = NoCountryDefaultsTests.WriteTile(dir, "valparaiso.tif", "EPSG:32719", 263000, 6370000);
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, tile);
			TerraApi.SetRectangle(job, 263010, 6370010, 263050, 6370050);
			job.Verify.OpenReport = false;
			job.AcknowledgeAllWarnings = true;
			string jobPath = Path.Combine(dir, "job.terrajob");
			TerraApi.SaveJob(job, jobPath);
			System.IO.StringWriter o = new System.IO.StringWriter();
			Assert.Equal(0, DerivedCommands.Run(new[] { "spot", jobPath, "--geojson", "--out", Path.Combine(dir, "out") }, o));
			string json = File.ReadAllText(Path.Combine(dir, "out", "spot_heights.geojson"));
			Assert.Contains("urn:ogc:def:crs:EPSG::32719", json);
			Assert.DoesNotContain("2154", json);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
