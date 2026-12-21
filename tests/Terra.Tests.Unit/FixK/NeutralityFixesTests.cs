using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// The instances that the neutrality reading of src found and that applied to any place (docs/NEUTRALITY_REVIEW.md, "Found and fixed"): a boundary import that took Lambert-93 as the model system, error texts that named Lambert-93 as the
/// general expectation, a footprint reader that took any "Lambert" for Lambert-93, a height conversion with a grid the person gives that was still called IGN69 (labels, notes, the drawing sheet), a hint with a French example in
/// a general message, and a runtime message that sent the reader to a document that does not ship.
/// </summary>
[Collection("WorkingFolder")]
public sealed class NeutralityFixesTests
{
	private const string Polygon = "{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"Feature\",\"properties\":{\"name\":\"plot\"},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[[5.1200,52.0900],[5.1210,52.0900],[5.1210,52.0908],[5.1200,52.0908],[5.1200,52.0900]]]}}]}";

	[Fact]
	public void ABoundaryImportNeverTakesLambert93AsTheModelSystemByDefault()
	{
		string dir = KTestKit.NewFolder("aoi");
		try
		{
			File.WriteAllText(Path.Combine(dir, "plot.geojson"), Polygon);
			// no model system named anywhere: E201 and how to name it, not a conversion into the French system
			var none = KTestKit.RunTerra(dir, "aoi", "import", "plot.geojson");
			Assert.Equal(2, none.Code);
			Assert.Contains("E201", none.Out + none.Err);
			Assert.Contains("--model-crs", none.Out + none.Err);
			Assert.DoesNotContain("Lambert", none.Out + none.Err);
			// named on the command line: the boundary comes out in that system (RD New, around Utrecht)
			var named = KTestKit.RunTerra(dir, "aoi", "import", "plot.geojson", "--model-crs", "EPSG:28992");
			Assert.True(named.Code == 0, named.Out + named.Err);
			Assert.Matches(@"\b1[3-5]\d{4}(\.\d+)?, ?4[5-6]\d{4}", named.Out);
			// named by the job
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), "{\"Place\":{\"Crs\":\"EPSG:28992\"}}");
			var viaJob = KTestKit.RunTerra(dir, "aoi", "import", "plot.geojson", "--job", "j.terrajob");
			Assert.True(viaJob.Code == 0, viaJob.Out + viaJob.Err);
			Assert.Contains("saved in", viaJob.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheBoundaryImportErrorsDoNotNameLambert93AsTheGeneralExpectation()
	{
		// the reader called directly (the command line wraps its errors in the generic "check the file" of the reader guard)
		TerraException unknownSystem = Assert.Throws<TerraException>(() => AoiImport.LoadGeoJson(Polygon, "EPSG:99999", "plot", "EPSG:32631"));
		Assert.Equal("E171", unknownSystem.Msg.Code);
		string all = unknownSystem.Msg.Text + " " + unknownSystem.Msg.Evidence + " " + unknownSystem.Msg.Fix;
		Assert.DoesNotContain("Lambert", all);
		Assert.DoesNotContain("2154", all);
		Assert.Contains("EPSG", unknownSystem.Msg.Fix);
		// the same for a crs member of the file that the library does not know
		string withMember = Polygon.Replace("\"features\"", "\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"urn:ogc:def:crs:EPSG::99999\"}},\"features\"");
		TerraException fromFile = Assert.Throws<TerraException>(() => AoiImport.LoadGeoJson(withMember, null, "plot", "EPSG:32631"));
		string fileAll = fromFile.Msg.Text + " " + fromFile.Msg.Evidence + " " + fromFile.Msg.Fix;
		Assert.DoesNotContain("2154", fileAll);
		Assert.DoesNotContain("Lambert", fileAll);
		Assert.Contains("EPSG", fromFile.Msg.Fix);
		// numbers that are neither degrees nor the model system: the message names the model system, not a French one
		string metres = Polygon.Replace("5.1200", "1500000").Replace("5.1210", "1500100").Replace("52.0900", "6500000").Replace("52.0908", "6500100");
		AoiImportResult ok = AoiImport.LoadGeoJson(metres, null, "plot", "EPSG:32631");
		Assert.Single(ok.Aois);
		Assert.DoesNotContain("Lambert", ok.Crs + string.Join(" ", ok.Messages.Select(m => m.ToString())));
	}

	[Fact]
	public void AFootprintFileNamedWithAnotherLambertIsNotTakenForLambert93()
	{
		string geojson = "{\"type\":\"FeatureCollection\",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"NTF (Paris) / Lambert zone II\"}},\"features\":[{\"type\":\"Feature\",\"properties\":{},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[[600000,2400000],[600100,2400000],[600100,2400100],[600000,2400100],[600000,2400000]]]}}]}";
		Assert.Throws<TerraException>(() => FootprintReader.ReadGeoJson(geojson, "EPSG:2154"));
		string l93 = geojson.Replace("NTF (Paris) / Lambert zone II", "urn:ogc:def:crs:EPSG::2154").Replace("600000", "700000").Replace("600100", "700100");
		Assert.Single(FootprintReader.ReadGeoJson(l93, "EPSG:2154"));
		string named = geojson.Replace("NTF (Paris) / Lambert zone II", "RGF93 / Lambert-93").Replace("600000", "700000").Replace("600100", "700100");
		Assert.Single(FootprintReader.ReadGeoJson(named, "EPSG:2154"));
	}

	private static ArraySource Altitudes(string crs, string vertical)
	{
		GridInfo info = new GridInfo(420000.0, 7210020.0, 2.0, -2.0, 11, 11, -9999f, crs, vertical);
		float[] v = Enumerable.Repeat(100f, 11 * 11).ToArray();
		return new ArraySource(info, v);
	}

	[Fact]
	public void AGridThePersonRegisteredConvertsThePlaceItCoversAndNothingIsCalledIgn69()
	{
		HeightModels.Clear();
		try
		{
			// a geoid grid of the place, 10 degrees wide, N = 10 m everywhere (the height system EPSG:5703 stands for any national system here)
			HeightGrid mine = new HeightGrid("my-geoid", "EPSG:5703", "a grid the person gave", 20.0, -30.0, 10.0, 10.0, 2, 2, new float[] { 10f, 10f, 10f, 10f });
			HeightModels.Register(mine);
			ArraySource src = Altitudes("EPSG:32735", "EPSG:5703");
			var o = new HeightOptions { Mode = HeightMode.GeoidToEllipsoidal };
			HeightHandling.Applied applied = HeightHandling.Apply(o, src);
			Assert.DoesNotContain("IGN", applied.Description);
			Assert.Contains("my-geoid", applied.Description);
			float[] node = new float[1];
			applied.Source.Read(new GridWindow(5, 5, 1, 1), node);
			Assert.Equal(110f, node[0], 3);   // h = H + N
			Assert.Equal(applied.Source.Info.Vertical == "EPSG:5720", false);
			// the notes of the report do not claim a French system either
			var datum = new DatumContext("EPSG:32735", "EPSG:5703", HeightMode.GeoidToEllipsoidal, 0.0, "my-geoid");
			Assert.False(DatumNotes.IsFrenchDatum(datum));
			Assert.DoesNotContain("IGN", DatumNotes.Text("en", datum));
			Assert.True(DatumNotes.IsFrenchDatum(new DatumContext("EPSG:2154", "EPSG:5720", HeightMode.GeoidToEllipsoidal, 0.0, "RAF20")));
			// a conversion with no model named says nothing French (the place chooses the model; the model is named in the context when it is French)
			Assert.False(DatumNotes.IsFrenchDatum(new DatumContext("EPSG:2154", "", HeightMode.EllipsoidalToGeoid, 0.0, null)));
			Assert.True(DatumNotes.IsFrenchDatum(new DatumContext("EPSG:2154", "", HeightMode.EllipsoidalToGeoid, 0.0, "RAF20")));
			// the drawing sheet says "from altitudes", not "from IGN69 altitudes"
			foreach (bool fr in new[] { false, true })
			{
				bool old = Localization.French;
				Localization.French = fr;
				try { Assert.DoesNotContain("IGN69", AnnotationText.Vertical(datum)); }
				finally { Localization.French = old; }
			}
		}
		finally { HeightModels.Clear(); }
	}

	[Fact]
	public void AGridFileThePersonGivesIsUsedWithoutAssumingIgn69()
	{
		string dir = KTestKit.NewFolder("grid");
		try
		{
			// an IGN-text grid file covering lon 20..30, lat -30..-20 with N = 5 m (the reader of the format is the same for any place)
			string path = Path.Combine(dir, "my-region-geoid.txt");
			File.WriteAllText(path, "20 30 -30 -20 10 10\n5 5\n5 5\n");
			ArraySource src = Altitudes("EPSG:32735", "");
			var o = new HeightOptions { Mode = HeightMode.EllipsoidalToGeoid, Grid = path };
			HeightHandling.Applied applied = HeightHandling.Apply(o, src, Aoi.Rect(420004, 7210004, 420016, 7210016));
			Assert.DoesNotContain("IGN69", applied.Description);
			Assert.Contains("my-region-geoid", applied.Description);
			Assert.NotEqual("EPSG:5720", applied.Source.Info.Vertical);
			float[] node = new float[1];
			applied.Source.Read(new GridWindow(5, 5, 1, 1), node);
			Assert.Equal(95f, node[0], 3);    // H = h - N
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheConversionStopsWithE342WhenTheGridDoesNotCoverTheWholeArea()
	{
		HeightModels.Clear();
		try
		{
			// the grid covers only longitudes 20 to 25: the area, about 26.2 degrees east (UTM zone 35 south, 80 km west of the central meridian), is outside it
			HeightGrid narrow = new HeightGrid("narrow", "EPSG:5703", "a narrow grid", 20.0, -30.0, 5.0, 10.0, 2, 2, new float[] { 10f, 10f, 10f, 10f });
			HeightModels.Register(narrow);
			ArraySource src = Altitudes("EPSG:32735", "EPSG:5703");
			var ex = Assert.Throws<TerraException>(() => HeightHandling.Apply(new HeightOptions { Mode = HeightMode.GeoidToEllipsoidal }, src, Aoi.Rect(420004, 7210004, 420016, 7210016)));
			Assert.Equal("E342", ex.Msg.Code);
			Assert.Contains("narrow", ex.Msg.Evidence);
			Assert.Contains("does not cover", ex.Msg.Evidence);
		}
		finally { HeightModels.Clear(); }
	}

	[Fact]
	public void TheHintOfTheCoordinateSystemErrorCarriesItsFrenchTextAndANeutralExample()
	{
		Msg m = GeodesyMessages.E341("x");
		Assert.Contains("EPSG:32631", m.Fix);
		bool old = Localization.French;
		Localization.French = true;
		try
		{
			string text = m.ToString();
			Assert.Contains("Utilisez un code EPSG", text);
			Assert.DoesNotContain("2154", text);
		}
		finally { Localization.French = old; }
	}

	[Fact]
	public void TheTipsOfTheHeightSettingsNameNoAgencyWhereTheyAreGeneral()
	{
		SettingEntry e = SettingsCatalog.All.First(x => x.Path == "Height.Bicubic");
		Assert.DoesNotContain("IGN", e.TipEn);
		Assert.DoesNotContain("IGN", e.TipFr);
		Assert.DoesNotMatch(@"for example IGN69\)", Localization.Table("en")["audit.plain.A-03.what"]);
	}

	[Fact]
	public void NoMessageSendsTheReaderToADocumentThatDoesNotShip()
	{
		string root = KTestKit.Root;
		foreach (string file in Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")))
		{
			string text = File.ReadAllText(file);
			foreach (string internalDoc in new[] { "FEATURE_STATUS", "AUDIT_AND_QC_LOG", "PLAN_CONFLICTS", "PLAN_REQUIREMENTS_MATRIX", "AUDIT_OF_USER_ZIP" })
			{
				Assert.False(text.Contains(internalDoc), file + " names the internal document " + internalDoc);
			}
		}
	}
}
