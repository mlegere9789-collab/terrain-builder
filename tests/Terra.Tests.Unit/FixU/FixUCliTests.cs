using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Tests.FixG;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>QC-7 m-1, m-4, m-5, m-6, m-7, m-8: the small faults of the command line, each with a test that fails on the code of master bcd4b95.</summary>
[Collection("WorkingFolder")]
public sealed class FixUCliTests
{
	private static string Job(string dir, string settings = "")
	{
		string tif = FixUKit.WriteTile(dir, "tile", MKit.Tile(41, 41, 0.5, MKit.X0, MKit.YTop, (x, y) => 100.0 + 0.5 * (x - MKit.X0) + 0.25 * (y - (MKit.YTop - 20.0)), null, MKit.Crs, ""), 0);
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, tif);
		TerraApi.SetRectangle(job, MKit.X0 + 2, MKit.YTop - 18, MKit.X0 + 18, MKit.YTop - 2);
		job.AcknowledgeAllWarnings = true;      // the synthetic tile states no height system and no licence
		if (settings.Length > 0)
		{
			Assert.True(string.IsNullOrEmpty(TerraApi.Set(job, settings)));
		}
		string path = Path.Combine(dir, "site.terrajob");
		TerraApi.SaveJob(job, path);
		return path;
	}

	// ---- m-1: terra audit --out ----------------------------------------------------------------------------------------------

	[Fact]
	public void Audit_WritesItsSheetToTheCurrentFolder_NotTheTemporaryFolder_AndNamesItAfterTheData()
	{
		string dir = FixUKit.NewDir("a1");
		try
		{
			string data = Path.Combine(dir, "utrecht-tiles");
			Directory.CreateDirectory(data);
			FixUKit.WriteTile(data, "t0", FixUKit.PlaneTile(0), 0);
			var r = CliHarness.Run(dir, "audit", data);
			string printed = r.Out.TrimEnd().Split('\n').Last().Trim();
			Assert.Equal(Path.Combine(".", "terra-audit-utrecht-tiles.html"), printed);
			Assert.True(File.Exists(Path.Combine(dir, "terra-audit-utrecht-tiles.html")));
			Assert.DoesNotContain(Path.GetTempPath().TrimEnd('/') + "/terra-audit.html", r.Out);
			// another data set does not overwrite it
			string other = Path.Combine(dir, "valparaiso.tif");
			FixUKit.WriteTile(dir, "valparaiso", FixUKit.PlaneTile(1), 0);
			Assert.Equal(0, CliHarness.Run(dir, "audit", other).Code);
			Assert.True(File.Exists(Path.Combine(dir, "terra-audit-valparaiso.html")));
			Assert.True(File.Exists(Path.Combine(dir, "terra-audit-utrecht-tiles.html")));
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void Audit_Out_NamesAFolderOrAFile_AndIsNotTakenForAData_Source()
	{
		string dir = FixUKit.NewDir("a2");
		try
		{
			FixUKit.WriteTile(dir, "s35", FixUKit.PlaneTile(0), 0);
			string tif = Path.Combine(dir, "s35.tif");
			var toFolder = CliHarness.Run(dir, "audit", tif, "--out", Path.Combine(dir, "sheets", "nairobi"));
			Assert.Equal(0, toFolder.Code);
			Assert.True(File.Exists(Path.Combine(dir, "sheets", "nairobi", "terra-audit-s35.html")));
			var toFile = CliHarness.Run(dir, "audit", tif, "--out", Path.Combine(dir, "kyoto", "my-audit.html"));
			Assert.Equal(0, toFile.Code);
			Assert.True(File.Exists(Path.Combine(dir, "kyoto", "my-audit.html")));
			Assert.Contains("my-audit.html", toFile.Out);
			// the folder given to --out was not audited as if it were data
			Assert.DoesNotContain("sheets", string.Join("\n", toFolder.Out.Split('\n').Where(l => l.StartsWith("A-0"))));
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- m-4: terra style ----------------------------------------------------------------------------------------------------

	[Fact]
	public void TheStyleUsageInTheHelp_IsAFormTheVerbAccepts()
	{
		string dir = FixUKit.NewDir("st");
		try
		{
			CliVerb verb = CliHelp.Find("style");
			string help = CliHelp.Describe(verb);
			Assert.DoesNotContain("<what>", help);
			Assert.DoesNotContain("job.terrajob <input>", help);
			string preset = Path.Combine(dir, "mine.terrastyle");
			string job = Job(dir);
			Assert.Equal(0, CliHelp.Verbs.First(v => v.Name == "style").Usage.Count(u => u.StartsWith("terra style list")) == 1 ? CliHarness.Run(dir, "style", "list").Code : 99);
			string first = StylePresetLibraryFirstName();
			Assert.Equal(0, CliHarness.Run(dir, "style", "export", first, preset).Code);
			Assert.True(File.Exists(preset));
			Assert.Equal(0, CliHarness.Run(dir, "style", "validate", preset).Code);
			Assert.Equal(0, CliHarness.Run(dir, "style", "apply", preset, job).Code);
			// the four usage lines are exactly the four forms
			Assert.Equal(new[] { "terra style list", "terra style export <name> <file.terrastyle>", "terra style validate <file.terrastyle>", "terra style apply <file.terrastyle> <job.terrajob>" }, verb.Usage);
			// the form the help used to document is answered with the usage, and a missing argument is a usage error, not a crash
			var old = CliHarness.Run(dir, "style", job, "hillshade", "in.tif", "out.tif");
			Assert.Equal(2, old.Code);
			var missing = CliHarness.Run(dir, "style", "export", first);
			Assert.Equal(2, missing.Code);
			Assert.DoesNotContain("Unhandled", missing.Err + missing.Out);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	private static string StylePresetLibraryFirstName() => Terra.Style.StylePresetLibrary.Bundled[0].Name;

	// ---- m-5: terra contours -------------------------------------------------------------------------------------------------

	[Fact]
	public void Contours_AtAnIntervalOfZero_RefuseAndWriteNothing_AndTheHelpListsTheInterval()
	{
		string dir = FixUKit.NewDir("c0");
		try
		{
			string job = Job(dir, "Style.ContourInterval=0");
			string outDir = Path.Combine(dir, "lines");
			var r = CliHarness.Run(dir, "contours", job, "--out", outDir, "--geojson", "--svg", "--dxf");
			Assert.Equal(2, r.Code);
			string text = r.Out + r.Err;
			Assert.Contains("E1282", text);
			Assert.Contains("--interval 5", text);
			Assert.False(Directory.Exists(outDir) && Directory.GetFiles(outDir).Length > 0, "no empty file may be written");
			string help = CliHelp.Describe(CliHelp.Find("contours"));
			Assert.Contains("--interval m", help);
			Assert.Contains("--index n", help);
			// --interval puts the lines back
			var ok = CliHarness.Run(dir, "contours", job, "--out", outDir, "--interval", "2", "--geojson");
			Assert.True(ok.Code == 0, ok.Out + ok.Err);
			Assert.True(new FileInfo(Path.Combine(outDir, "contours.geojson")).Length > 100);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void Contours_OfANegativeInterval_AreRefusedToo_InFrenchWithTheFrenchText()
	{
		string dir = FixUKit.NewDir("c1");
		try
		{
			string job = Job(dir);
			var r = CliHarness.Run(dir, "contours", job, "--interval", "-3", "--lang", "fr");
			Assert.Equal(2, r.Code);
			string text = r.Out + r.Err;
			Assert.Contains("L'intervalle des courbes de niveau est de -3 m", text);
			Assert.Contains("Donnez un intervalle positif en mètres", text);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- m-6: terra printer --------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(50.0, "50")]
	[InlineData(99.6, "99.6")]
	[InlineData(12.34, "12")]
	[InlineData(4.7, "4.7")]
	[InlineData(0.7, "0.70")]
	[InlineData(0.07, "0.070")]
	[InlineData(0.0042, "0.0042")]
	public void AScalePercent_KeepsTwoSignificantDigits(double percent, string expected)
	{
		bool french = Localization.French;
		Localization.French = false;
		try
		{
			Assert.Equal(expected, PrinterReadiness.ScalePercent(percent));
		}
		finally
		{
			Localization.French = french;
		}
	}

	[Fact]
	public void AThirtyMetreModelInMillimetres_IsToldToScaleToAboutSevenTenthsOfAPercent_NotToZero()
	{
		ArraySource src = MKit.Plane(31, 31, 1.0, 0.0, 0.0, 2.0);      // 30 m x 30 m, 2 m high, in metres
		SolidResult s = SolidBuilder.Build(MKit.Exact(src), new SolidOptions { BaseElevation = 0.0, CleanWalls = true });
		ReadinessReport r = PrinterReadiness.Check(s.Vertices, s.Triangles, MachineProfile.Find("Prusa MK4"), unitsToMm: 1000.0);
		ReadinessFinding size = r.Get("SIZE");
		Assert.Equal("FAIL", size.Status);
		// the printer is 250 x 210 mm: 210 / 30,000 = 0.7 percent
		Assert.Contains("Reduce the scale to 0.70 percent of the current one", size.Suggestion);
		Assert.DoesNotContain("to 0 percent", size.Suggestion);
	}

	// ---- m-7: terra help datumnotes ------------------------------------------------------------------------------------------

	[Fact]
	public void TheDatumNotesHelp_NamesNoCountry_InEnglishAndInFrench()
	{
		foreach (bool french in new[] { false, true })
		{
			bool was = Localization.French;
			Localization.French = french;
			try
			{
				string summary = CliHelp.Summary("datumnotes");
				Assert.DoesNotContain("IGN", summary);
				Assert.DoesNotContain("French", summary);
				Assert.DoesNotContain("français", summary);
				Assert.Contains("--lon", summary);
				Assert.Contains("--horizontal", summary);
			}
			finally
			{
				Localization.French = was;
			}
		}
	}

	// ---- m-8: terra do in French ---------------------------------------------------------------------------------------------

	[Theory]
	[InlineData("quelles plantes pour un jardin ombragé à Berne", "lumière ombre", "shade")]
	[InlineData("quelles plantes pour un jardin en plein soleil à Utrecht", "lumière plein soleil", "full")]
	[InlineData("quelles plantes pour un jardin sec et en plein soleil à Nairobi", "humidité sec", "dry")]
	public void ThePlanOfAPlantRequest_ShowsFrenchWordsForTheChoicesInAFrenchRun(string request, string expected, string english)
	{
		string dir = FixUKit.NewDir("do");
		try
		{
			var r = CliHarness.Run(dir, "do", request, "--lang", "fr");
			string text = r.Out + r.Err;
			Assert.Contains(expected, text);
			Assert.DoesNotContain("lumière " + english, text);
			Assert.DoesNotContain("humidité " + english, text);
			// the English plan keeps the English words
			var en = CliHarness.Run(dir, "do", request, "--lang", "en");
			Assert.DoesNotContain(expected, en.Out);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void EveryChoiceOfThePlantSlots_HasAFrenchWord()
	{
		foreach (string v in new[] { "shade", "part", "full" })
		{
			Assert.NotEqual(v, Terra.Intent.IntentSettings.FrChoice("light", v));
		}
		foreach (string v in new[] { "dry", "moderate", "wet" })
		{
			Assert.NotEqual(v, Terra.Intent.IntentSettings.FrChoice("moisture", v));
		}
		foreach (string v in new[] { "acid", "neutral", "alkaline" })
		{
			Assert.NotEqual(v, Terra.Intent.IntentSettings.FrChoice("soil", v));
		}
		foreach (string v in new[] { "drifts", "rows", "grid", "scatter" })
		{
			Assert.NotEqual(v, Terra.Intent.IntentSettings.FrChoice("style", v));
		}
		foreach (string v in new[] { "Pollinators", "Wildlife", "Food", "LowWater", "Fragrance", "Colour", "Screening", "Shade" })
		{
			Assert.NotEqual(v, Terra.Intent.IntentSettings.FrChoice("goal", v));
		}
		Assert.Equal("anything", Terra.Intent.IntentSettings.FrChoice("light", "anything"));
	}
}
