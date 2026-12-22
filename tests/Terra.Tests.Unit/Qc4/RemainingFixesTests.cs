using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;
using Terra.Pipeline;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>QC-4 M-3 (the texts of the estimate, the progress line and the drawing), m-4, m-5, m-8, m-9, m-12.</summary>
[Collection("Localization")]
public sealed class RemainingFixesTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	private static void WithLanguage(bool french, Action act)
	{
		bool was = Localization.French;
		Localization.French = french;
		try { act(); }
		finally { Localization.French = was; }
	}

	// ---- M-3: the estimate
	private static BuildEstimate Sample(bool exact, string basis)
	{
		return new BuildEstimate(40401, 40401, 80000, 80000, 31457280, 2.04, exact, 70000, 90000, basis);
	}

	[Fact]
	public void TheEstimateIsEnglishOnTheCommandLineToolAndFrenchInAFrenchWizard()
	{
		BuildEstimate e = Sample(true, "exact count from the data");
		Assert.Equal("40,401 nodes, 80,000 faces (40,401 vertices), about 30 MB, about 2.0 s [exact count from the data]", e.ToString());
		Assert.Equal(e.ToString(), e.Describe(false));
		string fr = e.Describe(true);
		Assert.Contains("nœuds", fr);
		Assert.Contains("sommets", fr);
		Assert.Contains("environ 30 Mo", fr);
		Assert.Contains("environ 2,0 s", fr);
		Assert.Contains("décompte exact d'après les données", fr);
		Assert.DoesNotContain("nodes", fr);
		Assert.DoesNotContain("about", fr);
		Assert.Contains("40\u00A0401", fr);
		string approx = Sample(false, "area size only (adaptive reduction factor assumed)").Describe(true);
		Assert.Contains("environ 80\u00A0000 faces", approx);
	}

	[Fact]
	public void EveryBasisTheEstimatorsWriteHasAFrenchTranslation()
	{
		string[] bases =
		{
			"area size only (adaptive reduction factor assumed)",
			"exact count from the data",
			"complete cells assumed, sampled",
			"pilot = the real TIN (area fits the pilot size)",
			"pilot = the real TIN (second pilot stride is 1)",
			"pilot TIN at strides 2 and 8, extrapolated (exponent 1.35)",
			"sampled curvature of 4,096 cells, e=0.02 m",
			"sampled curvature of 4,096 cells, model corrected x1.10 and time scaled x0.90 by real TINs on 3 sampled blocks (24,000 nodes), e=0.02 m",
			"exact count from the data; timing pilot not possible",
			"sampled curvature of 4,096 cells, e=0.02 m; time scaled x1.20 from a measured pilot of 120,000 nodes (1.50 s, model 1.25 s) and x3.00 for the larger area",
			"pilot TIN at strides 2 and 8, extrapolated (exponent 1.35); includes the second geometry build of the AC-8 reproducibility check (areas up to 4,000,000 nodes, Verify.RebuildCheck)",
			"exact grid: two per complete cell"
		};
		foreach (string b in bases)
		{
			string fr = EstimateText.Basis(b, true, out bool complete);
			Assert.True(complete, "no translation for: " + b);
			Assert.NotEqual(b, fr);
			Assert.DoesNotMatch(@"\b(sampled|pilot|extrapolated|scaled|measured|assumed|larger area|reproducibility)\b", fr);
		}
		Assert.Equal("anything else", EstimateText.Basis("anything else", true, out bool known) );
		Assert.False(known);
		Assert.Equal(bases[1], EstimateText.Basis(bases[1], false, out _));
	}

	[Fact]
	public void TheBasisOfRealEstimatesIsTranslated()
	{
		var info = new GridInfo(0, 100, 1, -1, 101, 101, -9999f, "EPSG:32631", "");
		float[] v = new float[101 * 101];
		for (int r = 0; r < 101; r++) for (int c = 0; c < 101; c++) v[r * 101 + c] = (float)(10.0 * Math.Sin(c / 9.0) + 5.0 * Math.Cos(r / 7.0));
		var src = new ArraySource(info, v);
		Aoi aoi = Aoi.Rect(0, 0, 100, 100);
		var exact = Estimates.Quick(src, aoi, new SurfaceOptions { Mode = SurfaceMode.ExactGrid }, new TinJobOptions(), true);
		var adaptive = Estimates.Quick(src, aoi, new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = 0.05 }, new TinJobOptions(), true);
		var window = Estimates.ForWindow(new GridWindow(0, 0, 500, 500), new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = 0.05 });
		foreach (BuildEstimate e in new[] { exact, adaptive, window })
		{
			EstimateText.Basis(e.Basis, true, out bool complete);
			Assert.True(complete, "basis not translated: " + e.Basis);
			Assert.DoesNotContain("nodes", e.Describe(true));
		}
	}

	[Fact]
	public void TheWizardSessionSaysItsEstimateAndItsProblemsThroughTheStringTable()
	{
		string src = Read("src/Terra.Plugin/Terra.Plugin/WizardSession.cs");
		Assert.Contains("buildEstimate.Describe(Loc.French)", src);
		Assert.DoesNotContain("$\"Estimate:", src);
		Assert.DoesNotContain("\"Estimate: \"", src);
		foreach (string lang in new[] { "en", "fr" })
		{
			var t = Localization.Table(lang);
			foreach (string k in new[] { "wizard.session.noarea", "wizard.session.estimate", "wizard.session.refined", "wizard.session.p.nosources", "wizard.session.p.closed", "wizard.session.p.reading", "wizard.session.p.auditblocks", "wizard.session.areafirst" })
			{
				Assert.True(t.ContainsKey(k) && t[k].Length > 2, lang + " " + k);
			}
		}
		WithLanguage(true, () => Assert.Equal("Choisissez une zone pour voir l'estimation.", Localization.T("wizard.session.noarea")));
	}

	// ---- M-3: the live progress line
	[Fact]
	public void TheProgressLineIsBuiltFromTheStringTableInBothLanguages()
	{
		WithLanguage(false, () =>
		{
			Assert.Equal("Reading the data 10%, about 90 s left (Esc cancels)", StageText.Line("ingest", 0.10, 10.0));
			Assert.Equal("Done 100% (Esc cancels)", StageText.Line("done", 1.0, 30.0));
			Assert.Equal("Checking the data (2/3) 3% (Esc cancels)", StageText.Line("audit (2/3)", 0.03, 1.0));
			Assert.Equal("LOD 12: Triangulating 50%, about 5 s left (Esc cancels)", StageText.Line("LOD 12: triangulate", 0.5, 5.0));
			Assert.Equal("something new 50%, about 5 s left (Esc cancels)", StageText.Line("something new", 0.5, 5.0));
		});
		WithLanguage(true, () =>
		{
			Assert.Equal("Lecture des données 10 %, environ 90 s restantes (Échap annule)", StageText.Line("ingest", 0.10, 10.0));
		});
		string run = Read("src/Terra.Plugin/Terra.Plugin/BuildRunner.cs");
		Assert.Contains("StageText.Line(", run);
		Assert.DoesNotContain("(Esc cancels)", run);
		Assert.DoesNotContain("s left", run);
	}

	[Fact]
	public void EveryStageIdThePipelineReportsHasAWordInBothLanguages()
	{
		var ids = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\.Step\\(\"([a-z][a-z ]*)\""))
			{
				ids.Add(m.Groups[1].Value);
			}
		}
		Assert.True(ids.Count >= 15, "stage ids found: " + string.Join(",", ids));
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string id in ids)
		{
			string key = StageText.KeyOf(id);
			Assert.True(en.ContainsKey(key) && fr.ContainsKey(key) && fr[key].Length > 0, "stage id without a word: " + id);
		}
	}

	// ---- M-3 / m-12: the drawing text
	[Fact]
	public void TheTextOnTheDrawingFollowsTheLanguageAndNamesNoCountryByDefault()
	{
		var generic = new DatumContext("EPSG:32631", "EPSG:5773", HeightMode.AsSupplied, 0.0);
		var shifted = new DatumContext("EPSG:32631", "EPSG:5773", HeightMode.AsSupplied, 1.5);
		var france = new DatumContext("EPSG:2154", "EPSG:5720", HeightMode.AsSupplied, 0.0);
		var ellips = new DatumContext("EPSG:2154", "EPSG:5720", HeightMode.GeoidToEllipsoidal, -0.25);
		WithLanguage(false, () =>
		{
			Assert.Equal("altitudes EPSG:5773", AnnotationText.Vertical(generic));
			Assert.Equal("altitudes EPSG:5773, +1.5 m offset", AnnotationText.Vertical(shifted));
			Assert.Equal("altitudes IGN69 (EPSG:5720)", AnnotationText.Vertical(france));
			Assert.Equal("ellipsoidal heights (converted from IGN69 altitudes), -0.25 m offset", AnnotationText.Vertical(ellips));
			Assert.Equal("Colours show: Slope (not a height ramp, so no height legend)", AnnotationText.ColoursShow("Slope"));
			Assert.Equal("EPSG:32631, altitudes EPSG:5773; origin X 641000 Y 5770000.5", AnnotationText.Origin("EPSG:32631", "altitudes EPSG:5773", 641000, 5770000.5));
			Assert.Equal("coordinate system not named, v; origin X 0 Y 0", AnnotationText.Origin("", "v", 0, 0));
			Assert.Equal("Exact grid; vertical exaggeration 1", AnnotationText.Mode(SurfaceMode.ExactGrid, 1.0));
			Assert.Equal("Adaptive TIN; vertical exaggeration 2.5", AnnotationText.Mode(SurfaceMode.AdaptiveTin, 2.5));
			Assert.Equal("Terrain Builder 1.0.1; VERIFIED", AnnotationText.Brand("1.0.1", "VERIFIED"));
		});
		WithLanguage(true, () =>
		{
			Assert.Equal("altitudes EPSG:5773, décalage de +1.5 m", AnnotationText.Vertical(shifted));
			Assert.Equal("hauteurs ellipsoïdales (converties depuis les altitudes IGN69), décalage de -0.25 m", AnnotationText.Vertical(ellips));
			Assert.Equal("système de coordonnées non nommé", Localization.T("ann.nocrs"));
			Assert.Equal("Grille exacte ; exagération verticale 1", AnnotationText.Mode(SurfaceMode.ExactGrid, 1.0));
			Assert.Equal("Terrain Builder 1.0.1 ; VÉRIFIÉ", AnnotationText.Brand("1.0.1", "VERIFIED"));
			Assert.Equal("Terrain Builder 1.0.1 ; NON VÉRIFIÉ", AnnotationText.Brand("1.0.1", "UNVERIFIED"));
		});
		string src = Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoAnnotations.cs");
		Assert.Contains("AnnotationText.Vertical(", src);
		Assert.DoesNotContain("RGF93", src);
		Assert.DoesNotContain("\"altitudes ", src);
	}

	// ---- m-4
	[Fact]
	public void ACustomUnitDocumentUsesItsOwnScaleAndIsNeverSilentlyMetres()
	{
		Assert.Equal(1.0 / 0.3048, FloraUnits.UnitsPerMetreOfCustom(true, 0.3048, out bool a1), 12);
		Assert.False(a1);
		Assert.Equal(4.0, FloraUnits.UnitsPerMetreOfCustom(true, 0.25, out bool a2), 12);
		Assert.False(a2);
		foreach (double bad in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
		{
			Assert.Equal(1.0, FloraUnits.UnitsPerMetreOfCustom(true, bad, out bool assumed));
			Assert.True(assumed, "scale " + bad);
		}
		Assert.Equal(1.0, FloraUnits.UnitsPerMetreOfCustom(false, 0.3048, out bool unread));
		Assert.True(unread);
		string src = Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoUnits.cs");
		Assert.Contains("us == UnitSystem.CustomUnits", src);
		Assert.Contains("doc.GetCustomUnitSystem(true", src);
		Assert.Contains("FloraUnits.UnitsPerMetreOfCustom(", src);
		// the sun, the city and the flora shells read the same scale
		Assert.Contains("RhinoSunUnits.MetresPerUnit(doc)", Read("src/Terra.Plugin/Terra.Plugin/SunActions.cs"));
		Assert.DoesNotContain("RhinoSunUnits.MetresPerUnit(doc.ModelUnitSystem)", Read("src/Terra.Plugin/Terra.Plugin/SunActions.cs"));
		Assert.Contains("UnitSystem.CustomUnits", Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoCity.cs"));
		Assert.Contains("UnitSystem.CustomUnits", Read("src/Terra.Rhino/Terra.RhinoFlora/FloraRhinoUnits.cs"));
	}

	// ---- m-5
	[Fact]
	public void UndoRecordsAreOpenedInOnePlaceThatSaysWhatRhinoDoesWithTheName()
	{
		string helper = Read("src/Terra.Plugin/Terra.Plugin/UndoRecord.cs");
		Assert.Contains("Command.InCommand()", helper);
		Assert.Contains("returns 0", helper);
		var direct = new List<string>();
		foreach (string f in SourceTree.Files("src/Terra.Plugin"))
		{
			if (f.EndsWith("UndoRecord.cs", StringComparison.Ordinal)) continue;
			foreach (string line in File.ReadAllLines(f))
			{
				string code = line.TrimStart();
				if (!code.StartsWith("//", StringComparison.Ordinal) && !code.StartsWith("///", StringComparison.Ordinal) && code.Contains(".BeginUndoRecord("))
				{
					direct.Add(Path.GetFileName(f) + ": " + code);
				}
			}
		}
		Assert.True(direct.Count == 0, "undo records opened outside UndoRecord.Begin:\n" + string.Join("\n", direct));
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		int keys = 0;
		foreach (string f in SourceTree.Files("src/Terra.Plugin"))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(f), "UndoRecord\\.Begin\\(\\w+, (?:[^\"\\n;]*\\? )?\"([A-Za-z0-9.]+)\"(?: : \"([A-Za-z0-9.]+)\")?"))
			{
				foreach (int g in new[] { 1, 2 })
				{
					if (!m.Groups[g].Success) continue;
					keys++;
					Assert.True(en.ContainsKey(m.Groups[g].Value) && fr.ContainsKey(m.Groups[g].Value) && fr[m.Groups[g].Value].Length > 0, "undo name without a key: " + m.Groups[g].Value);
				}
			}
		}
		Assert.True(keys >= 20, "undo names found: " + keys);
		Assert.DoesNotContain("BeginUndoRecord(\"Terrain", string.Join("\n", SourceTree.Files("src/Terra.Plugin").Select(File.ReadAllText)));
		Assert.Contains("Rhino names the step after the command", Read("docs/RHINO_VERIFICATION.md"));
	}

	// ---- m-8
	[Fact]
	public void TheStartHereGuideNamesThePackageAsTheScriptBuildsItAndDoesNotStateAnUnverifiedRuntimeMapping()
	{
		string script = Read("scripts/package.sh");
		Assert.Contains("NAME=TerrainBuilder-${VERSION}${SUFFIX}-offline", script);
		string props = Read("Directory.Build.props");
		string version = Regex.Match(props, "<Version>([^<]+)</Version>").Groups[1].Value;
		string suffix = Regex.Match(props, "<TerraVersionSuffix>([^<]*)</TerraVersionSuffix>").Groups[1].Value;
		foreach (string g in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(g);
			Assert.Contains("TerrainBuilder-<version><label>-offline", text);
			Assert.Contains("TerrainBuilder-<version>" + suffix + "-offline", text);
			Assert.DoesNotMatch(@"8\.20", text);
			Assert.DoesNotMatch(@"8\.19", text);
			Assert.Contains("TerrainAbout", text);
		}
		Assert.DoesNotMatch(@"8\.20", Read("docs/RHINO_VERIFICATION.md").Split('\n').First(l => l.StartsWith("**Do and expect:** Close Rhino. Unzip the package once", StringComparison.Ordinal)));
	}

	// ---- m-9
	[Theory]
	[InlineData(3.0)]
	[InlineData(20.0)]
	[InlineData(300.0)]
	[InlineData(3000.0)]
	public void TheContourDefaultFollowsTheReliefUnlessThePersonSetOne(double relief)
	{
		double got = ContourDefaults.Suggest(1.0, relief);
		Assert.True(relief / got <= 25.000000001 || got == 100.0, "too many lines: " + got); // 100 m is the largest interval of the series
		Assert.Equal(QuickPath.ContourIntervalFor(relief), got);
		Assert.True(got > 0.0);
	}

	[Fact]
	public void AnIntervalThePersonChoseAndAnUnknownReliefAreKept()
	{
		Assert.Equal(5.0, ContourDefaults.Suggest(5.0, 3000.0));
		Assert.Equal(0.5, ContourDefaults.Suggest(0.5, 3.0));
		Assert.Equal(1.0, ContourDefaults.Suggest(1.0, 0.0));
		Assert.Equal(1.0, ContourDefaults.Suggest(0.0, double.NaN));
		Assert.Equal(1.0, new StyleOptions().ContourInterval); // the job's own default does not move: the command-line tool and old jobs depend on it
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainContours.cs");
		Assert.Contains("ContourDefaults.Suggest(", cmd);
		Assert.Contains("TerrainReliefMetres(", cmd);
	}

	[Fact]
	public void TheAreaIsNamedInTheUnitOfItsCoordinateSystem()
	{
		Assert.Equal(1.0, CrsUnits.UnitToMetre("EPSG:32631"));
		Assert.Equal("m", CrsUnits.Symbol("EPSG:32631"));
		Assert.Equal("m", CrsUnits.Symbol(""));
		Assert.Equal("m", CrsUnits.SymbolOf(1.0));
		Assert.Equal("ft", CrsUnits.SymbolOf(0.3048));
		Assert.Equal("US ft", CrsUnits.SymbolOf(1200.0 / 3937.0));
		Assert.Equal("0.5 m", CrsUnits.SymbolOf(0.5));
		Assert.DoesNotContain("(m)", Localization.Table("en")["xmin"]);
		Assert.DoesNotContain("(m)", Localization.Table("fr")["xmin"]);
		Assert.Contains("map units", Localization.Table("en")["xmin"]);
		Assert.Contains("CrsUnits.Symbol(", Read("src/Terra.Plugin/Terra.Plugin/Ui.cs"));
	}

	// ---- m-12
	[Fact]
	public void NoCountryNameStandsAloneInTheLabelsOfTheRhinoLayer()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (var t in new[] { en, fr })
		{
			Assert.Contains("France", t["opt.Texture.IgnImagery"]);
			Assert.DoesNotContain("France", t["firstrun.tip"]);   // no real example of one country is offered any more (fix round Y)
		}
		string ui = Read("src/Terra.Plugin/Terra.Plugin/Ui.cs");
		Assert.DoesNotContain("\"Lambert-93\"", ui);
		Assert.Contains("ModelCrs.Describe(", ui);
		var cat = SettingsCatalog.Find("Texture.IgnImagery");
		Assert.Contains("France", cat.LabelEn);
		Assert.Contains("France", cat.LabelFr);
	}
}
