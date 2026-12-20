using System;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Terra.Verify;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.AnyPlace;

/// <summary>Nothing in the engine may be specific to one country: no default coordinate system, no default credit, no foreign warnings.</summary>
[Collection("Localization")]
public class NoCountryDefaultsTests
{
	private static string Temp()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-nocountry-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	/// <summary>A small synthetic tile: a gentle slope with a bump, in the named coordinate system, at the named corner.</summary>
	internal static string WriteTile(string dir, string name, string crs, double x0, double y0, int n = 60, double step = 1.0)
	{
		float[] v = new float[n * n];
		for (int r = 0; r < n; r++)
		{
			for (int c = 0; c < n; c++)
			{
				double dx = c - n / 2.0;
				double dy = r - n / 2.0;
				v[r * n + c] = (float)(100.0 + 0.02 * c + 0.01 * r + 3.0 * Math.Exp(-(dx * dx + dy * dy) / 80.0));
			}
		}
		GridInfo info = new GridInfo(x0, y0 + (n - 1) * step, step, -step, n, n, -9999f, crs, "");
		string path = Path.Combine(dir, name);
		GeoTiffWriter.Write(path, new ArraySource(info, v), info.Full);
		return path;
	}

	[Fact]
	public void DefaultsNameNoCountry()
	{
		Assert.Equal("", new JobSource().Crs);
		Assert.Equal("", new JobSource().Vertical);
		Assert.Equal("", new VerifyOptions().Attribution);
		Assert.Equal("", new DatumContext().Horizontal);
		Assert.Equal("", new DatumContext().Vertical);
		Assert.Equal(0.0, new AuditOptions().ExpectedPulseDensity);
		Assert.Equal("", new ImageLoadOptions().ModelCrs);
		Assert.Equal("", new XyzOptions().Horizontal);
		Assert.Equal("", new GeoImage().CrsId);
		Assert.Equal("", new AuditSheetInfo().Attribution);
		Assert.Equal("", new ContractMetaProbe().Attribution);
		Assert.Equal("", new Job().Verify.Attribution);
	}

	private sealed class ContractMetaProbe
	{
		public string Attribution => new ContractMeta().Attribution;
	}

	[Fact]
	public void NoCoordinateSystemIsE201NotLambert93()
	{
		TerraException a = Assert.Throws<TerraException>(() => ModelCrs.ToLonLat("", 1059000, 6306000));
		Assert.Equal("E201", a.Msg.Code);
		TerraException b = Assert.Throws<TerraException>(() => ModelCrs.FromLonLat("  ", 7.4, 43.7));
		Assert.Equal("E201", b.Msg.Code);
		TerraException c = Assert.Throws<TerraException>(() => AoiCrsResolver.FromEpsg(4326, ""));
		Assert.Equal("E201", c.Msg.Code);
		Assert.Throws<TerraException>(() => AoiImport.LoadGeoJson("{\"type\":\"FeatureCollection\",\"features\":[]}"));
		// the explicit forms still work
		Assert.Equal(7.46, ModelCrs.ToLonLat("EPSG:2154", 1059291.97, 6305807.22).Lon, 1);
		Assert.Equal(3.0, ModelCrs.ToLonLat("EPSG:32631", 500000, 5770000).Lon, 6);
	}

	[Theory]
	[InlineData(52.09, 5.12, "EPSG:32631")] // Utrecht
	[InlineData(48.8566, 2.3522, "EPSG:32631")] // Paris gets UTM like anywhere else
	[InlineData(-33.05, -71.61, "EPSG:32719")] // Valparaiso
	[InlineData(-1.29, 36.82, "EPSG:32737")] // Nairobi
	[InlineData(35.01, 135.77, "EPSG:32653")] // Kyoto
	[InlineData(60.39, 5.32, "EPSG:32632")] // Bergen: the Norway exception
	[InlineData(78.22, 15.63, "EPSG:32633")] // Svalbard
	[InlineData(89.5, 10.0, "EPSG:5041")]
	[InlineData(-89.5, 10.0, "EPSG:5042")]
	public void GeographicRastersAreWarpedToThePlacesOwnGrid(double lat, double lon, string expected)
	{
		GridInfo g = new GridInfo(lon - 0.01, lat + 0.01, 0.0002, -0.0002, 100, 100, -9999f, "EPSG:4326", "");
		// EPSG:4326 stores latitude first, grids store x = longitude: the warp chooses from the grid centre as (x, y) = (lon, lat)
		Assert.Equal(expected, WarpedSource.ChooseTarget(g, ""));
		Assert.Equal("EPSG:2056", WarpedSource.ChooseTarget(g, "EPSG:2056"));
	}

	[Fact]
	public void CreditIsNeverFilledInFromAnotherCountry()
	{
		string none = Credit.Line("");
		Assert.DoesNotContain("IGN", none);
		Assert.DoesNotContain("Etalab", none);
		Assert.Contains("not recorded", none);
		Assert.DoesNotContain("IGN", Credit.Line(null));
		Assert.Equal("Source credit: Source: Federal Office of Topography swisstopo (swissALTI3D)", Credit.Line("Source: Federal Office of Topography swisstopo (swissALTI3D)"));
		// the IGN credit keeps its licence, as 1.0.0 wrote it
		Assert.Equal("Source credit: IGN - Programme LiDAR HD (Licence Ouverte / Etalab 2.0)", Credit.Line("IGN - Programme LiDAR HD"));
		Assert.Equal("", Credit.LicenceOf("Geobasis NRW (dl-de/zero-2-0)"));
		Assert.Equal("", Credit.LicenceOf(""));
		Assert.DoesNotContain("IGN", Credit.CsvComment("a,b", ""));
		Assert.DoesNotContain("IGN", Credit.DxfComment("0\nEOF\n", ""));
		Assert.DoesNotContain("IGN", Credit.SvgDesc("<svg></svg>", ""));
	}

	[Fact]
	public void ReportsQuoteOnlyTheProvidersOwnAccuracy()
	{
		Assert.DoesNotContain("IGN", SourceAccuracy.Statement(""));
		Assert.DoesNotContain("IGN", SourceAccuracy.Statement("Geobasis NRW (dl-de/zero-2-0)"));
		Assert.Contains("IGN specifies", SourceAccuracy.Statement("IGN - Programme LiDAR HD"));
		Assert.Equal(SourceAccuracy.IgnStatement, Verifier.SourceAccuracyStatement);
	}

	[Fact]
	public void DatumNotesNameNoCountryUnlessTheDataAreFrench()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string generic = string.Join("\n", DatumNotes.Paragraphs(lang, new DatumContext("EPSG:32631", "EPSG:5709")));
			Assert.DoesNotContain("IGN", generic);
			Assert.DoesNotContain("Lambert", generic);
			Assert.DoesNotContain("RAF20", generic);
			string unstated = string.Join("\n", DatumNotes.Paragraphs(lang));
			Assert.DoesNotContain("IGN", unstated);
			Assert.DoesNotContain("Lambert", unstated);
			string french = string.Join("\n", DatumNotes.Paragraphs(lang, new DatumContext("EPSG:2154", "EPSG:5720")));
			Assert.Contains("IGN69", french);
		}
	}

	private static Job JobFor(string path, double x0, double y0, int n, double step, string attribution = "")
	{
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, path);
		TerraApi.SetRectangle(job, x0 + 10 * step, y0 + 10 * step, x0 + (n - 10) * step, y0 + (n - 10) * step);
		job.Verify.Attribution = attribution;
		job.Verify.OpenReport = false;
		job.Solid.Enabled = false;
		job.AcknowledgeAllWarnings = true; // the synthetic tile has no stated height system: that warning is expected
		return job;
	}

	private static void Dispose(System.Collections.Generic.List<IDisposable> handles)
	{
		foreach (IDisposable h in handles)
		{
			h.Dispose();
		}
	}

	[Fact]
	public void AuditOfADutchLikeTileSaysNothingAboutFranceOrIgn()
	{
		string dir = Temp();
		try
		{
			string p = WriteTile(dir, "tile_a.tif", "EPSG:28992", 155000, 463000);
			(IElevationSource source, AuditReport r, System.Collections.Generic.List<IDisposable> handles) = PipelineRunner.Prepare(JobFor(p, 155000, 463000, 60, 1.0));
			try
			{
				string all = string.Join("\n", r.Items.Select(i => i.Id + " " + i.Name + " " + i.Status + " " + i.Evidence + " " + (i.Message == null ? "" : i.Message.ToString())));
				Assert.DoesNotContain("IGN", all);
				Assert.DoesNotContain("Lambert", all);
				Assert.DoesNotContain("2154", all);
				Assert.DoesNotContain("Etalab", all);
				AuditItem a02 = r.Items.First(i => i.Id == "A-02");
				Assert.Contains(a02.Status, new[] { "PASS", "INFO" }); // recognised: no warning for not being French
				AuditItem a16 = r.Items.First(i => i.Id == "A-16");
				Assert.Equal("WARN", a16.Status);
				Assert.Contains("no credit named", a16.Evidence);
				Assert.Equal("", r.Attribution);
				string html = AuditReportWriter.ToHtml(r);
				Assert.DoesNotContain("IGN", html);
				Assert.Contains("not recorded", html);
			}
			finally
			{
				Dispose(handles);
			}
			// a named credit is accepted and printed
			string credit = "Actueel Hoogtebestand Nederland (AHN), Rijkswaterstaat (CC0 1.0)";
			(IElevationSource source2, AuditReport r2, System.Collections.Generic.List<IDisposable> handles2) = PipelineRunner.Prepare(JobFor(p, 155000, 463000, 60, 1.0, credit));
			try
			{
				Assert.Equal("INFO", r2.Items.First(i => i.Id == "A-16").Status);
				Assert.Equal(credit, r2.Attribution);
				Assert.Contains(credit, AuditReportWriter.ToHtml(r2));
			}
			finally
			{
				Dispose(handles2);
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void AProjectedTileInAnotherCountryIsInfoNotAWarning()
	{
		string dir = Temp();
		try
		{
			string p = WriteTile(dir, "tile_b.tif", "EPSG:32719", 263000, 6370000);
			(IElevationSource source, AuditReport r, System.Collections.Generic.List<IDisposable> handles) = PipelineRunner.Prepare(JobFor(p, 263000, 6370000, 60, 1.0));
			try
			{
				Assert.DoesNotContain(r.Items, i => i.Id == "A-02" && i.Status == "WARN");
				Assert.DoesNotContain(r.Items, i => i.Id == "A-02" && i.Status == "BLOCK");
			}
			finally
			{
				Dispose(handles);
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void TileWithoutCrsAndWithoutAJobCrsIsBlockedWithE201()
	{
		string dir = Temp();
		try
		{
			string p = WriteTile(dir, "tile_c.tif", "", 263000, 6370000);
			Job job = JobFor(p, 263000, 6370000, 60, 1.0);
			Assert.Equal("", job.Sources[0].Crs); // the job names none either
			(IElevationSource source, AuditReport r, System.Collections.Generic.List<IDisposable> handles) = PipelineRunner.Prepare(job);
			try
			{
				AuditItem blocked = r.Items.First(i => i.Id == "A-02" && i.Status == "BLOCK");
				Assert.Equal("E201", blocked.Message.Code);
			}
			finally
			{
				Dispose(handles);
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void WholePipelineOnAChileanTileMentionsNoOtherCountry()
	{
		string dir = Temp();
		try
		{
			string p = WriteTile(dir, "valparaiso.tif", "EPSG:32719", 263000, 6370000);
			Job job = JobFor(p, 263000, 6370000, 60, 1.0, "Fuente: CIREN / IDE Chile");
			using (PipelineResult res = PipelineRunner.Run(job))
			{
				Assert.Equal("EPSG:32719", res.Source.Info.Horizontal);
				string html = ReportWriter.ToHtml(res.Parts[0].Verification, res.Job.Verify.Attribution, res.Log.Lines, null, null, null);
				foreach (string bad in new[] { "IGN", "Lambert", "Etalab", "RAF20", "RGF93" })
				{
					int at = html.IndexOf(bad, StringComparison.Ordinal);
					Assert.True(at < 0, bad + " in the report: ..." + (at < 0 ? "" : html.Substring(Math.Max(0, at - 150), Math.Min(300, html.Length - Math.Max(0, at - 150)))));
				}
				Assert.Contains("Fuente: CIREN / IDE Chile", html);
				Assert.Contains("accuracy of the source data is stated by its provider", html);
				Assert.Contains(res.Parts[0].Verification.Guarantees, g => g.Id == "AC-9" && !g.Detail.Contains("IGN"));
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void PipelineFillsTheCreditOnlyFromRecognisedProvenance()
	{
		string dir = Temp();
		try
		{
			// an IGN-named tile (the name carries the origin) gets IGN's credit; an unnamed one gets none
			string ign = WriteTile(dir, "LHD_FXX_0841_6529_MNT_O_0M50_LAMB93_IGN69.tif", "EPSG:2154", 841000, 6529000 - 39 * 0.5, 40, 0.5);
			Job j1 = JobFor(ign, 841000, 6529000 - 39 * 0.5, 40, 0.5);
			using (PipelineRunner.Run(j1))
			{
			}
			Assert.Equal(Credit.IgnLidarHdCredit, j1.Verify.EffectiveAttribution());
			Assert.Equal("", j1.Verify.Attribution); // the derived credit is never written into the setting
			string other = WriteTile(dir, "plain.tif", "EPSG:32631", 500000, 5770000, 40, 0.5);
			Job j2 = JobFor(other, 500000, 5770000, 40, 0.5);
			using (PipelineRunner.Run(j2))
			{
			}
			Assert.Equal("", j2.Verify.EffectiveAttribution());
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void LocalisedTextsNameNoDefaultCountry()
	{
		bool before = Localization.French;
		try
		{
			foreach (bool fr in new[] { false, true })
			{
				Localization.French = fr;
				foreach (string key in new[] { "xmin", "photo.bounds", "area.position", "origin.raw", "tip.origin", "sections.hint", "audit.plain.A-02.warn", "crs.none" })
				{
					string t = Localization.T(key);
					Assert.DoesNotContain("Lambert", t);
				}
				Assert.DoesNotContain("Lambert", new Msg("W340", Severity.Warn, "Raw map coordinates keep the model 5 km from the Rhino origin. A double keeps only 1e-12 m resolution there, but single-precision values (meshes, display, many Rhino commands) round to 0.001 m.", "", "Use a local origin (the default: south-west corner rounded to 100 m); the transform is stored so the map coordinates can always be recovered.").ToString());
			}
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void SettingsCatalogTipsNameNoDefaultCountry()
	{
		foreach (SettingEntry e in SettingsCatalog.All)
		{
			Assert.DoesNotContain("Lambert", e.TipEn);
			Assert.DoesNotContain("Lambert", e.TipFr);
			Assert.DoesNotContain("Lambert", e.LabelEn);
			Assert.DoesNotContain("Lambert", e.LabelFr);
		}
	}

	[Fact]
	public void FirstRunTextNamesNoProvider()
	{
		Assert.DoesNotContain("IGN", FirstRun.Explain(false));
		Assert.DoesNotContain("IGN", FirstRun.Explain(true));
		Assert.DoesNotContain("IGN", FirstRun.Hint(false));
		Assert.DoesNotContain("IGN", FirstRun.Hint(true));
		Assert.Contains("any place", FirstRun.Explain(false));
	}
}
