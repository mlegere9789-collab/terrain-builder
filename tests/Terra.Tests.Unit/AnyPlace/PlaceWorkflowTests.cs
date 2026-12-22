using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class PlaceWorkflowTests
{
	[Fact]
	public void PositionTextRoundTripsAndRefusesNonsense()
	{
		string t = PlaceWorkflow.FormatPosition(-33.0472, -71.6127);
		Assert.Equal("-33.0472, -71.6127", t);
		Assert.True(PlaceWorkflow.TryReadPosition(t, out double lat, out double lon));
		Assert.Equal(-33.0472, lat, 9);
		Assert.Equal(-71.6127, lon, 9);
		foreach (string bad in new[] { "", "1", "1,2,3", "x,y", "91, 0", "0, 181", null })
		{
			Assert.False(PlaceWorkflow.TryReadPosition(bad, out _, out _));
		}
	}

	[Theory]
	[InlineData("Utrecht, Netherlands", "EPSG:32631")]
	[InlineData("Valparaíso, Chile", "EPSG:32719")]
	[InlineData("Nairobi, Kenya", "EPSG:32737")]
	[InlineData("Kyoto, Japan", "EPSG:32653")]
	public void AutomaticAreaIsASquareInTheMapZone(string place, string epsg)
	{
		PlaceFix fix = PlaceParser.Parse(place);
		PlaceArea a = PlaceWorkflow.AreaFor(fix, 400, "", "", true);
		Assert.Equal(epsg, a.Crs.Epsg);
		Assert.Equal(400.0, a.Aoi.XMax - a.Aoi.XMin, 6);
		Assert.Equal(400.0, a.Aoi.YMax - a.Aoi.YMin, 6);
		Assert.Contains(a.Notes, n => n.Code == "I1047");
		// the centre converts back to the place
		(double lon, double lat) = ModelCrs.ToLonLat(epsg, (a.Aoi.XMin + a.Aoi.XMax) / 2.0, (a.Aoi.YMin + a.Aoi.YMax) / 2.0);
		Assert.True(PlaceParserTests.DistanceM(lat, lon, fix.Lat, fix.Lon) < 0.01);
	}

	[Fact]
	public void NoCoordinateSystemNoAreaE201()
	{
		PlaceFix fix = PlaceParser.Parse("Bern, Switzerland");
		TerraException ex = Assert.Throws<TerraException>(() => PlaceWorkflow.AreaFor(fix, 400, "", "", false));
		Assert.Equal("E201", ex.Msg.Code);
	}

	[Fact]
	public void NamedThenDataThenAuto()
	{
		PlaceFix fix = PlaceParser.Parse("Bern, Switzerland");
		PlaceArea named = PlaceWorkflow.AreaFor(fix, 400, "EPSG:2056", "EPSG:32632", true);
		Assert.Equal("EPSG:2056", named.Crs.Epsg);
		Assert.InRange((named.Aoi.XMin + named.Aoi.XMax) / 2.0, 2599000.0, 2602000.0); // LV95 easting of Bern
		PlaceArea data = PlaceWorkflow.AreaFor(fix, 400, "", "EPSG:21781", false);
		Assert.Equal("EPSG:21781", data.Crs.Epsg);
		Assert.InRange((data.Aoi.XMin + data.Aoi.XMax) / 2.0, 599000.0, 602000.0); // LV03
		Assert.DoesNotContain(named.Notes, n => n.Code == "I1047");
	}

	[Fact]
	public void GeographicOrUnknownSystemsAreRefusedForAMetricArea()
	{
		PlaceFix fix = PlaceParser.Parse("Bern, Switzerland");
		Assert.Equal("E207", Assert.Throws<TerraException>(() => PlaceWorkflow.AreaFor(fix, 400, "EPSG:4326", "", false)).Msg.Code);
		Assert.Equal("E341", Assert.Throws<TerraException>(() => PlaceWorkflow.AreaFor(fix, 400, "EPSG:999999", "", false)).Msg.Code);
		Assert.Throws<ArgumentException>(() => PlaceWorkflow.AreaFor(fix, 0, "EPSG:2056", "", false));
	}

	[Fact]
	public void RecordWritesPlaceAndAreaIntoTheJob()
	{
		Job job = TerraApi.NewJob();
		PlaceFix fix = PlaceParser.Parse("Nairobi, Kenya");
		PlaceArea a = PlaceWorkflow.AreaFor(fix, 300, "", "", true);
		PlaceWorkflow.Record(job, fix, "Nairobi, Kenya", 300, a, nameTheCrs: true);
		Assert.Equal("EPSG:32737", job.Place.Crs);
		Assert.Equal(300.0, job.Place.AreaSide);
		Assert.Equal("Nairobi, Kenya", job.Place.Text);
		Assert.Equal(a.Aoi, job.Aoi);
		Assert.True(PlaceWorkflow.TryReadPosition(job.Place.Position, out double lat, out _));
		Assert.Equal(fix.Lat, lat, 6);
		// recording without naming the system leaves it empty
		Job j2 = TerraApi.NewJob();
		PlaceWorkflow.Record(j2, fix, "x", 300, PlaceWorkflow.AreaFor(fix, 300, "", "EPSG:32737", false), nameTheCrs: false);
		Assert.Equal("", j2.Place.Crs);
		// the job file carries the place and comes back
		Job back = Job.FromJson(job.ToJson());
		Assert.Equal(job.Place.Position, back.Place.Position);
		Assert.Equal("EPSG:32737", back.Place.Crs);
	}

	[Fact]
	public void ChosenProviderFallsBackToTheBestOne()
	{
		Job job = TerraApi.NewJob();
		PlacePlan plan = PlacePlan.For(PlaceParser.Parse("Bern, Switzerland"), 500);
		Assert.Equal("ch-swisstopo-swissalti3d", PlaceWorkflow.ChosenProvider(job, ProviderKind.Dem, plan).Id);
		PlaceWorkflow.SetChosen(job, ProviderKind.Dem, "xx-copernicus-glo30");
		Assert.Equal("xx-copernicus-glo30", PlaceWorkflow.ChosenProvider(job, ProviderKind.Dem, plan).Id);
		Assert.Equal("xx-copernicus-glo30", job.Place.ElevationSource);
		PlaceWorkflow.SetChosen(job, ProviderKind.Dem, "no-such-provider");
		Assert.Equal("ch-swisstopo-swissalti3d", PlaceWorkflow.ChosenProvider(job, ProviderKind.Dem, plan).Id);
		PlaceWorkflow.SetChosen(job, ProviderKind.Dem, "ch-swisstopo-swissimage"); // wrong kind: ignored
		Assert.Equal("ch-swisstopo-swissalti3d", PlaceWorkflow.ChosenProvider(job, ProviderKind.Dem, plan).Id);
		foreach (ProviderKind k in PlacePlan.Kinds)
		{
			PlaceWorkflow.SetChosen(job, k, "x");
		}
		Assert.Equal(new[] { "x", "x", "x", "x" }, new[] { job.Place.LidarSource, job.Place.ElevationSource, job.Place.BuildingsSource, job.Place.ImagerySource });
	}

	[Fact]
	public void DataFolderIsPerPlaceAndProviderAndSafe()
	{
		PlaceFix fix = PlaceParser.Parse("Zürich, Switzerland");
		string f = PlaceWorkflow.DataFolder(Path.Combine("base", "x"), fix, ProviderRegistry.ById("ch-swisstopo-swissalti3d"));
		Assert.Equal(Path.Combine("base", "x", "terrain-data", "Zurich__CH", "ch-swisstopo-swissalti3d"), f);
		PlaceFix odd = new PlaceFix(1, 2, PlaceKind.Online, "../../etc: passwd?", 1);
		string oddFolder = PlaceWorkflow.DataFolder("b", odd, ProviderRegistry.ById("xx-osm-overpass"));
		Assert.StartsWith(Path.GetFullPath("b") + Path.DirectorySeparatorChar, Path.GetFullPath(oddFolder));
		Assert.Equal(3, oddFolder.Substring("b".Length + 1).Split(Path.DirectorySeparatorChar).Length);
	}

	[Fact]
	public void SelectionTextsAreHonest()
	{
		Provider p = ProviderRegistry.ById("ch-swisstopo-swissalti3d");
		GeoBox a = new GeoBox(7, 46, 8, 47);
		TileSelection none = new TileSelection(p, a, new TileRef[0], new Msg[0], 1, false);
		Assert.Contains("no tile found", PlaceWorkflow.DescribeSelection(none, false));
		Assert.Contains("aucune dalle trouvée", PlaceWorkflow.DescribeSelection(none, true));
		TileSelection some = new TileSelection(p, a, new[] { new TileRef("a", "https://x/a", p.Id, ProviderKind.Dem, null, 2097152), new TileRef("b", "https://x/b", p.Id, ProviderKind.Dem, null, -1) }, new Msg[0], 1, true);
		string en = PlaceWorkflow.DescribeSelection(some, false);
		Assert.Contains("2 tile(s), 2 MB + 1 of unknown size", en);
		Assert.Contains("1 tile(s), 1 of unknown size", PlaceWorkflow.DescribeSelection(new TileSelection(p, a, new[] { new TileRef("b", "https://x/b", p.Id, ProviderKind.Dem, null, -1) }, new Msg[0], 1, false), false));
		Assert.Contains("list incomplete", en);
		Assert.Contains("1 de taille inconnue", PlaceWorkflow.DescribeSelection(some, true));
		TileSelection portal = new TileSelection(ProviderRegistry.ById("de-by-opengeodata"), a, new TileRef[0], new Msg[0], 0, false, "https://geodaten.bayern.de/opengeodata/");
		Assert.Contains("no automatic interface", PlaceWorkflow.DescribeSelection(portal, false));
	}

	// ------------------------------------------------------------------ the job settings

	[Fact]
	public void PlaceSettingsAreInTheCatalogInBothLanguages()
	{
		string[] paths = { "Place.Position", "Place.Text", "Place.AreaSide", "Place.Crs", "Place.LidarSource", "Place.ElevationSource", "Place.BuildingsSource", "Place.ImagerySource" };
		foreach (string p in paths)
		{
			Assert.NotNull(JobOptions.Find(p));
			SettingEntry e = SettingsCatalog.Find(p);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, p);
			Assert.NotEmpty(e.LabelEn);
			Assert.NotEmpty(e.LabelFr);
			Assert.NotEqual(e.LabelEn, e.LabelFr);
			Assert.NotEmpty(e.TipEn);
			Assert.NotEmpty(e.TipFr);
		}
		Assert.Empty(SettingsCatalog.Orphans);
		Assert.Empty(SettingsCatalog.Missing);
		Assert.Contains(SettingsSearch.Search("area around the place", 0, false).Select(h => h.Entry.Path), p => p == "Place.AreaSide");
		Assert.Contains(SettingsSearch.Search("zone autour du lieu", 0, true).Select(h => h.Entry.Path), p => p == "Place.AreaSide");
	}

	[Fact]
	public void AreaSideIsRangeChecked()
	{
		Job job = TerraApi.NewJob();
		job.Place.AreaSide = 5.0;
		TerraException ex = Assert.Throws<TerraException>(() => JobValidator.Check(job));
		Assert.Equal("E192", ex.Msg.Code);
		job.Place.AreaSide = 100001.0;
		Assert.Throws<TerraException>(() => JobValidator.Check(job));
		job.Place.AreaSide = 750.0;
		JobValidator.Check(job);
	}

	[Fact]
	public void TheNamedSystemIsUsedForASourceThatStatesNone()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-place-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			string asc = Path.Combine(dir, "grid.asc");
			StringBuilder sb = new StringBuilder("ncols 60\nnrows 60\nxllcorner 500000\nyllcorner 5770000\ncellsize 1\nNODATA_value -9999\n");
			for (int r = 0; r < 60; r++)
			{
				sb.Append(string.Join(" ", Enumerable.Range(0, 60).Select(c => (100.0 + 0.02 * c + 0.01 * r).ToString("0.###", CultureInfo.InvariantCulture)))).Append('\n');
			}
			File.WriteAllText(asc, sb.ToString());
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, asc);
			TerraApi.SetRectangle(job, 500010, 5770010, 500050, 5770050);
			job.Verify.OpenReport = false;
			job.Solid.Enabled = false;
			job.AcknowledgeAllWarnings = true;
			// nothing named: the audit blocks with E201 (no country is assumed)
			var (s1, audit1, h1) = PipelineRunner.Prepare(job);
			try
			{
				Assert.Contains(audit1.Items, i => i.Id == "A-02" && i.Status == "BLOCK" && i.Message.Code == "E201");
			}
			finally
			{
				foreach (IDisposable d in h1)
				{
					d.Dispose();
				}
			}
			// the user names it: it is used, and the report says it was assumed
			job.Place.Crs = "EPSG:32631";
			var (s2, audit2, h2) = PipelineRunner.Prepare(job);
			try
			{
				Assert.DoesNotContain(audit2.Items, i => i.Id == "A-02" && i.Status == "BLOCK");
				Assert.Contains(audit2.Items, i => i.Id == "A-02" && i.Name.StartsWith("CRS assumed", StringComparison.Ordinal));
				Assert.Equal("EPSG:32631", s2.Info.Horizontal);
			}
			finally
			{
				foreach (IDisposable d in h2)
				{
					d.Dispose();
				}
			}
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
