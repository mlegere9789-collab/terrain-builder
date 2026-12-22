using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Audit;
using Terra.City;
using Terra.Core;
using Terra.Env;
using Terra.Geodesy;
using Terra.Intent;
using Terra.Style;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixV;

/// <summary>Fix round V (QC-12): the behaviour of the product that the independent UX / language / honesty review found wrong, each with a test that fails on the code of master d71b225.</summary>
[Collection("WorkingFolder")]
public sealed class FixVProductTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	private static T InLanguage<T>(bool french, Func<T> f)
	{
		bool was = Localization.French;
		try
		{
			Localization.French = french;
			return f();
		}
		finally
		{
			Localization.French = was;
		}
	}

	// ---------------------------------------------------------------- QC12-03 (the place box) and QC12-14 (English in French mode)

	[Fact]
	public void TheTextsOfTheAp3StepAreWhatTheParserDoes()
	{
		// "91, 10" is a valid position (a first value above 90 is a longitude, as the documented rule says); the step must not call it refused
		Assert.True(PlaceParser.TryParse("91, 10", out PlaceFix fix, out Msg e0), e0?.ToString());
		Assert.Equal(10.0, fix.Lat, 6);
		Assert.Equal(91.0, fix.Lon, 6);
		// what is refused: a latitude or a longitude out of range, with the reason in the language of the run
		foreach (string bad in new[] { "100 100", "10, 200" })
		{
			Assert.False(PlaceParser.TryParse(bad, out _, out Msg e1), bad);
			Assert.Equal("E1040", e1.Code);
		}
		Msg lat = InLanguage(false, () => { PlaceParser.TryParse("100 100", out _, out Msg m); return m; });
		Assert.Contains("the latitude must be between -90 and 90", lat.ToString());
		Msg latFr = InLanguage(true, () => { PlaceParser.TryParse("100 100", out _, out Msg m); return m; });
		Assert.Contains("la latitude doit être comprise entre -90 et 90", latFr.ToString());
		Assert.DoesNotContain("must be", latFr.ToString());
		Msg lonFr = InLanguage(true, () => { PlaceParser.TryParse("10, 200", out _, out Msg m); return m; });
		Assert.Contains("la longitude doit être comprise entre -180 et 180", lonFr.ToString());
		// "hello world" is a name that is not in the built-in list: E1041 offline
		PlaceFix none = null;
		Msg hw = null;
		try
		{
			PlaceResolver.ResolveAsync("hello world", new ResolveOptions { OnlineAllowed = false }).GetAwaiter().GetResult();
		}
		catch (TerraException ex)
		{
			hw = ex.Msg;
		}
		Assert.NotNull(hw);
		Assert.Equal("E1041", hw.Code);
		Assert.Null(none);
		string en = Read("docs/RHINO_VERIFICATION.md");
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		foreach (string guide in new[] { en, fr })
		{
			Assert.Contains("`hello world`", guide);
			Assert.Contains("E1041", guide);
			Assert.Contains("`100 100`", guide);
			Assert.Contains("`10, 200`", guide);
			Assert.DoesNotMatch("`hello world` (et|and) `91, 10`", guide);
		}
	}

	[Fact]
	public void EveryParserReasonOfAPlaceThatCannotBeReadIsFrenchInAFrenchRun()
	{
		string[] texts = { "100 100", "10, 200", "35°70'0\"N 135°0'0\"E", "31U 50000 5770000", "31U 500000 99999999", "UTM 31 500000 5770000", "31UXX 1234 5678", "99U 500000 5770000", "8FVC9G8F+6X Nowhere-at-all-xyz", "1° 2' 3\" N 1° 2' 3\" N", "35.0116N 135.7681N", "EPSG:32631 500000", "N 35 0 41.76 S 135 46 5.16 E" };
		int reasons = 0;
		foreach (string t in texts)
		{
			string fr = InLanguage(true, () => { PlaceParser.TryParse(t, out _, out Msg m); return m?.ToString() ?? ""; });
			if (fr.Length == 0) { continue; }
			reasons++;
			Assert.DoesNotMatch("\\b(must be|is between|is outside|were expected|is missing|was not found|is impossible|given twice|cannot both|too short|not valid|not a full|not a short|not an MGRS|reference lies|need the same|odd number)\\b", fr);
		}
		Assert.True(reasons >= 8, "reasons seen: " + reasons);
	}

	[Fact]
	public void AFrenchRunNamesTheShapeAndWritesTheNumbersOfTheRegionsAndTheOriginInFrench()
	{
		RedetailRegion region = RedetailRegion.Rect("zone", 0, 0, 10, 10, 0.5);
		Assert.Equal("zone: rectangle, e = 0.5 m", InLanguage(false, () => region.ToString()));
		Assert.Equal("zone: rectangle, e = 0,5 m", InLanguage(true, () => region.ToString()));
		RedetailRegion poly = RedetailRegion.Circle("cercle", 0, 0, 5, 0.25);
		Assert.Equal("cercle: cercle, e = 0,25 m", InLanguage(true, () => poly.ToString()));
		Assert.Equal("cercle: circle, e = 0.25 m", InLanguage(false, () => poly.ToString()));
		OriginChoice choice = OriginChoice.SouthWest(100.0);
		string fr = InLanguage(true, () => choice.Build(Aoi.Rect(0, 0, 100, 100)).Description);
		string en = InLanguage(false, () => choice.Build(Aoi.Rect(0, 0, 100, 100)).Description);
		Assert.Equal("south-west corner of the area rounded down to 100 m = (0, 0)", en);
		Assert.Contains("angle sud-ouest", fr);
		Assert.DoesNotContain("south-west", fr);
	}

	[Fact]
	public void TheFrenchNamesOfTheProvidersWriteTheirResolutionWithTheDecimalComma()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			Assert.DoesNotMatch("\\b\\d\\.\\d+ m\\b", p.NameFr ?? "");
		}
		Assert.Contains("0,5 m", ProviderRegistry.All.First(p => p.Id == "nl-pdok-ahn-dtm").NameFr);
	}

	[Fact]
	public void TheStylePresetsHaveFrenchNamesAndDescriptionsAndTheEnglishNameStillFindsThem()
	{
		foreach (StylePreset p in StylePresetLibrary.Bundled)
		{
			string name = StylePresetLibrary.DisplayName(p, true);
			string description = StylePresetLibrary.DisplayDescription(p, true);
			Assert.NotEqual(p.Name, name);
			Assert.NotEqual(p.Description, description);
			Assert.Same(p, StylePresetLibrary.Find(name));
			Assert.Same(p, StylePresetLibrary.Find(p.Name));
			Assert.Equal(p.Name, StylePresetLibrary.DisplayName(p, false));
		}
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-style");
		try
		{
			var r = Terra.Tests.FixG.CliHarness.Run(dir, "style", "list", "--lang", "fr");
			Assert.Equal(0, r.Code);
			Assert.Contains("Hypsométrique doux: ", r.Out);
			Assert.DoesNotContain("Soft hypsometric", r.Out);
			var en = Terra.Tests.FixG.CliHarness.Run(dir, "style", "list");
			Assert.Contains("Soft hypsometric: ", en.Out);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheCrsDescriptionNamesItsFieldsInFrenchInAFrenchRun()
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-crs");
		try
		{
			var fr = Terra.Tests.FixG.CliHarness.Run(dir, "crs", "info", "EPSG:2056", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			foreach (string label in new[] { "genre :", "projection :", "unité :", "référentiel :", "décalage vers WGS 84 :", "zone d'usage (O S E N) :" })
			{
				Assert.Contains(label, fr.Out);
			}
			Assert.DoesNotContain("area of use (W S E N)", fr.Out);
			Assert.DoesNotContain("shift to WGS 84:", fr.Out);
			Assert.DoesNotContain("operation(s) by area of use", fr.Out);
			Assert.Contains("selon la zone d'usage", fr.Out);
			var en = Terra.Tests.FixG.CliHarness.Run(dir, "crs", "info", "EPSG:2056");
			Assert.Contains("area of use (W S E N):", en.Out);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheFrenchCountsAgreeWithTheirNumber()
	{
		Assert.Equal("1 fichier", Plurals.Resolve("1 fichiers", true));
		Assert.Equal("0 fichier", Plurals.Resolve("0 fichiers", true));
		Assert.Equal("2 fichiers", Plurals.Resolve("2 fichiers", true));
		Assert.Equal("1 fichier re-haché (SHA-256), inchangé", Plurals.Resolve("1 fichiers re-hachés (SHA-256), inchangé", true));
		Assert.Equal("10 fichiers", Plurals.Resolve("10 fichiers", true));
		Assert.Equal("21 dalles", Plurals.Resolve("21 dalles", true));
		Assert.Equal("1\u00a0000 dalles", Plurals.Resolve("1\u00a0000 dalles", true));
		Assert.Equal("0,28 points/m2", Plurals.Resolve("0,28 points/m2", true));
		Assert.Equal("A-01 : 1 nœud ; 4 600 points", Plurals.Resolve("A-01 : 1 nœuds ; 4 600 points", true));
		Assert.Equal("1 mètre carré", Plurals.Resolve("1 mètres carrés", true));
		Assert.Equal("1 files", Plurals.Resolve("1 files", false));   // English is not touched here (its plural marks are the "(s)" ones)
		// the strings of the table: with the count 1 no plural noun of the dictionary is left in a French sentence
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		int checkedStrings = 0;
		foreach (KeyValuePair<string, string> kv in fr)
		{
			if (!kv.Key.StartsWith("msg.", StringComparison.Ordinal) && !kv.Key.StartsWith("data.", StringComparison.Ordinal) && !kv.Key.StartsWith("audit.", StringComparison.Ordinal))
			{
				continue;
			}
			if (!Regex.IsMatch(kv.Value, "\\{0\\} (fichiers|dalles|nœuds|faces|sommets|objets|plantes|arbres)\\b"))
			{
				continue;
			}
			string one;
			try
			{
				one = Plurals.Resolve(string.Format(CultureInfo.InvariantCulture, kv.Value, 1, 1, 1, 1, 1), true);
			}
			catch (FormatException)
			{
				continue;
			}
			checkedStrings++;
			Assert.DoesNotMatch("(?<![\\d.,])1 (fichiers|dalles|nœuds|faces|sommets|objets|plantes|arbres)\\b", one);
		}
		Assert.True(checkedStrings >= 10, "strings checked: " + checkedStrings);
	}

	[Fact]
	public void TheAuditOfOneRasterFileAnswersInTheSingularInFrench()
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-plural");
		try
		{
			Terra.Tests.FixU.FixUKit.WriteTile(dir, "one", Terra.Tests.FixU.FixUKit.PlaneTile(0), 0);
			var r = Terra.Tests.FixG.CliHarness.Run(dir, "audit", Path.Combine(dir, "one.tif"), "--lang", "fr");
			Assert.Contains("1 fichier", r.Out.Replace("1 fichiers", "XX"));
			Assert.DoesNotContain("1 fichiers", r.Out);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void AFileThatCannotBeReadIsNamedInTheMessageAndAnErrorOfTheSettingsFileSaysWhichFile()
	{
		Assert.Contains("{0}", Localization.Table("en")["city.cmd.readfail"]);
		Assert.Contains("{0}", Localization.Table("fr")["city.cmd.readfail"]);
		Assert.Contains("{0}", Localization.Table("fr")["result.preset.failed"]);
		Assert.Contains("city.cmd.readfail", Read("src/Terra.Plugin/Terra.Plugin/CityCommands.cs"));
		Assert.Contains("result.preset.failed", Read("src/Terra.UI/Terra.UI/ResultDialog.cs"));
		Assert.DoesNotMatch("MessageBox\\.Show\\(\\(Control\\)\\(object\\)this, ex\\.Message", Read("src/Terra.UI/Terra.UI/ResultDialog.cs"));
	}

	// ---------------------------------------------------------------- QC12-12 (the command line help), QC12-13 (terra do examples)

	[Fact]
	public void TheHelpOfTheCommandsSaysWhatTheyDoNow()
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-help");
		try
		{
			foreach (string lang in new[] { "en", "fr" })
			{
				string Help(params string[] a) => Terra.Tests.FixG.CliHarness.Run(dir, a.Concat(new[] { "--lang", lang }).ToArray()).Out;
				var all = Help("help");
				var dl = Help("help", "download");
				Assert.DoesNotContain("IGN", dl);
				Assert.DoesNotContain("France", dl);
				var pk = Help("help", "package");
				foreach (string sub in new[] { "terra package diagnose", "terra package sbom", "terra package manifest", "terra package status", "terra package docs", "terra package check-folder" })
				{
					Assert.Contains(sub, pk);
				}
				Assert.Contains("--lang en|fr", pk.Substring(pk.IndexOf("terra package diagnose", StringComparison.Ordinal)).Split('\n')[0]);
				Assert.Contains("--method", Help("help", "height").Split('\n').First(l => l.StartsWith("  terra height <lon>", StringComparison.Ordinal)));
			}
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheUsageLinesOfAFrenchRunCarryNoEnglishProse()
	{
		bool was = Localization.French;
		try
		{
			Localization.French = true;
			int notes = 0;
			foreach (CliVerb v in CliHelp.Verbs)
			{
				foreach (string usage in v.Usage)
				{
					string text = CliHelp.ExpandNotes(usage);
					Assert.DoesNotContain("{cli.note.", text);
					foreach (string english in new[] { "the place decides", "lists every setting", "needs --online", "goes to the current folder", "name no country", "see the manual", "download a national grid" })
					{
						Assert.DoesNotContain(english, text);
					}
					notes += Regex.Matches(usage, "\\{cli\\.note\\.").Count;
				}
			}
			Assert.True(notes >= 14, "notes: " + notes);
		}
		finally
		{
			Localization.French = was;
		}
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> frT = Localization.Table("fr");
		foreach (string key in en.Keys.Where(k => k.StartsWith("cli.note.", StringComparison.Ordinal)))
		{
			Assert.NotEqual(en[key], frT[key]);
		}
		// a package diagnosis follows the language flag of the tool (the old --fr still works)
		Assert.Contains("Localization.French", Read("src/Terra.Cli/AnyPlaceCli.cs"));
	}

	[Theory]
	[InlineData("en", "building")]
	[InlineData("en", "tree")]
	[InlineData("en", "person")]
	[InlineData("fr", "building")]
	[InlineData("fr", "tree")]
	[InlineData("fr", "person")]
	public void TheExamplesOfTheScaleOperationDoWhatTheyShow(string lang, string selected)
	{
		IntentOperation op = OperationRegistry.CreateFull().All.First(o => o.Id == "geom.scale");
		Lang l = lang == "fr" ? Lang.Fr : Lang.En;
		foreach (string example in l == Lang.Fr ? op.ExamplesFr : op.ExamplesEn)
		{
			IntentEngine e = new IntentEngine(OperationRegistry.CreateFull());
			IntentContext ctx = IntentEval.Context(selected, l);
			ParseResult r = e.Parse(example, ctx);
			Assert.True(r.Decision == Decision.Act && r.Calls.Count == 1 && r.Calls[0].Operation == "geom.scale", example + " [" + selected + "]: " + r.Decision + " " + string.Join(",", r.Calls.Select(c => c.Operation)));
		}
		Assert.DoesNotContain("scale it to 50 percent", string.Join("|", op.ExamplesEn));
	}

	[Fact]
	public void TheStepAboutTheWholeSentenceNamesASpeciesSoThatThePlanListsTheTrees()
	{
		IntentEngine e = new IntentEngine(OperationRegistry.CreateFull());
		ParseResult named = e.Parse("add 10 olive trees near the river", IntentEval.Context("none", Lang.En));
		Assert.Equal(Decision.Act, named.Decision);
		Assert.Equal("flora.add_tree", named.Calls[0].Operation);
		ParseResult unnamed = new IntentEngine(OperationRegistry.CreateFull()).Parse("add 10 trees near the river", IntentEval.Context("none", Lang.En));
		Assert.Equal(Decision.Ask, unnamed.Decision);
		string guide = Read("docs/RHINO_VERIFICATION.md");
		Assert.Contains("`add 10 olive trees near the river`", guide);
		Assert.Contains("Which tree?", guide);
	}

	// ---------------------------------------------------------------- QC12-17 numbers, QC12-18 BlockDialog, QC12-08 layer root

	[Fact]
	public void TheLowSiteRuleReadsInTheOrderOfTheCodeAndTheNumberOfChecksIsTheNumberOfChecks()
	{
		Assert.Equal(HazardLevel.Moderate, HazardAnalysis.LowlandLevel(5.0));
		Assert.Equal(HazardLevel.Low, HazardAnalysis.LowlandLevel(5.01));
		Assert.Equal(HazardLevel.Low, HazardAnalysis.LowlandLevel(10.0));
		Assert.Equal(HazardLevel.None, HazardAnalysis.LowlandLevel(10.01));
		string en = Localization.Table("en")["env.hazard.lowland.rule"];
		string fr = Localization.Table("fr")["env.hazard.lowland.rule"];
		Assert.True(en.IndexOf("moderate up to 5 m", StringComparison.Ordinal) >= 0 && en.IndexOf("low from 5 to 10 m", StringComparison.Ordinal) > en.IndexOf("moderate up to 5 m", StringComparison.Ordinal), en);
		Assert.DoesNotContain("low up to 10 m, moderate up to 5 m", en);
		Assert.Contains("modéré jusqu'à 5 m, faible de 5 à 10 m", fr);
		Assert.Equal(24, AuditPlain.Ids.Count);
		foreach (string manual in new[] { "src/Terra.Core/Terra.Manual.Manual.en.md", "src/Terra.Core/Terra.Manual.Manual.fr.md" })
		{
			string m = Read(manual);
			Assert.Contains("A-06b", m);
			Assert.Contains("24", m);
		}
		Assert.DoesNotContain("2 contrôles", Read("docs/RHINO_VERIFICATION.fr.md").Replace("24 contrôles", ""));
	}

	[Fact]
	public void TheBlockWindowCallsItsWayOutExitInBothLanguagesAndTheStepSaysSo()
	{
		string src = Read("src/Terra.UI/Terra.UI/BlockDialog.cs");
		Assert.Contains("BlockFixAction.Cancel ? \"block.exit\"", src);
		Assert.Equal("Exit", Localization.Table("en")["block.exit"]);
		Assert.Equal("Quitter", Localization.Table("fr")["block.exit"]);
		Assert.Contains("the block-fix window has no Back", Read("docs/RHINO_VERIFICATION.md"));
		Assert.Contains("la fenêtre de correction de blocs n'a pas de Retour", Read("docs/RHINO_VERIFICATION.fr.md"));
	}

	[Fact]
	public void TheCityLayersAreUnderTerrainBuilderCityEverywhere()
	{
		Assert.Equal("Terrain Builder::City", CityKeys.LayerRoot);
		Assert.Equal("Terrain Builder::City::Buildings", CityLayers.Path(CityKind.Building, false));
		Assert.Equal("Terrain Builder::City::Bâtiments", CityLayers.Path(CityKind.Building, true));
		Assert.True(LayerGroups.Matches("buildings", "Terrain Builder::City::Buildings"));
		// a document written before the correction still answers "hide the buildings"
		Assert.True(LayerGroups.Matches("buildings", "Terra Builder::City::Buildings"));
		Assert.False(LayerGroups.Matches("buildings", "Terrain Builder::Figures"));
		// nothing of the source, the tests or the guides spells the product "Terra Builder" except the migration and the records of it
		string root = Terra.Tests.FixK.KTestKit.Root;
		string[] allowed = { "SampleKit.cs", "CityUi.cs", "RhinoCity.cs", "FixLIntentTests.cs", "VerificationDocTests.cs", "FixVCityLayerTests.cs", "FixVProductTests.cs", "FixVGuideLabelTests.cs", "Terra.Flora.species.psv", "Terra.Flora.grass.psv", "RHINO_VERIFICATION.md", "RHINO_VERIFICATION.fr.md", "FIXV.md", "GuideLabelReview.txt" };
		List<string> found = new List<string>();
		foreach (string dir in new[] { "src", "tests", "docs", "scripts", "tools" })
		{
			foreach (string f in Directory.GetFiles(Path.Combine(root, dir), "*", SearchOption.AllDirectories))
			{
				string p = f.Replace('\\', '/');
				if (p.Contains("/obj/") || p.Contains("/bin/") || p.EndsWith(".dll") || p.EndsWith(".png") || p.EndsWith(".gz") || p.EndsWith(".tif") || p.EndsWith(".laz") || p.EndsWith(".las") || p.EndsWith(".pdf") || p.EndsWith(".ico") || p.EndsWith(".jar") || p.EndsWith(".zip") || p.EndsWith(".exe") || p.EndsWith(".pdb"))
				{
					continue;
				}
				if (allowed.Contains(Path.GetFileName(f)))
				{
					continue;
				}
				string text;
				try { text = File.ReadAllText(f); } catch (IOException) { continue; }
				if (text.Contains("Terra Builder", StringComparison.Ordinal))
				{
					found.Add(p.Substring(root.Length));
				}
			}
		}
		Assert.True(found.Count == 0, "the product is spelt \"Terra Builder\" in: " + string.Join(", ", found));
		// the steps and the guides use the one spelling
		foreach (string guide in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			Assert.Contains("*Terrain Builder::City*", Read(guide));
		}
	}

	[Fact]
	public void LayersNamedWithTheOldSpellingAreFoundAndPlannedForTheNewOne()
	{
		string[] doc = { "Default", "Terra Builder", "Terra Builder::City", "Terra Builder::City::Buildings", "Terra Builder::City::Bâtiments", "Terrain::Base", "Terrain Builder", "Terrain Builder::Figures", "terra builder::city::Walls" };
		IReadOnlyList<CityLayerMove> plan = CityLayerMigration.Plan(doc);
		Assert.Equal(new[] { "Terra Builder::City", "Terra Builder::City::Buildings", "Terra Builder::City::Bâtiments", "terra builder::city::Walls" }, plan.Select(m => m.From).ToArray());
		Assert.Equal("Terrain Builder::City", plan[0].To);
		Assert.Equal("Terrain Builder::City::Buildings", plan[1].To);
		Assert.Equal("Terrain Builder::City::Walls", plan[3].To);
		Assert.All(plan, m => Assert.False(m.TargetExists));
		// the parent comes before its children
		Assert.True(plan.Select(m => m.From.Split(new[] { "::" }, StringSplitOptions.None).Length).SequenceEqual(plan.Select(m => m.From.Split(new[] { "::" }, StringSplitOptions.None).Length).OrderBy(n => n)));
		// a target that exists is said so
		IReadOnlyList<CityLayerMove> both = CityLayerMigration.Plan(new[] { "Terra Builder::City::Buildings", "Terrain Builder::City::Buildings" });
		Assert.Single(both);
		Assert.True(both[0].TargetExists);
		// nothing to do for a document that has only the right spelling
		Assert.Empty(CityLayerMigration.Plan(new[] { "Terrain Builder::City", "Terrain Builder::City::Buildings", "Terra", "Terra Builders::City" }));
		Assert.Null(CityLayerMigration.ToCurrent("Terrain Builder::City"));
		Assert.Equal("Terrain Builder::City::Sheds", CityLayerMigration.ToCurrent("Terra Builder::City::Sheds"));
		// the Rhino side carries the plan out before it adds objects
		string shell = Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoCity.cs");
		Assert.Contains("CityLayerMigration.Plan(", shell);
		Assert.Matches("AddMeshes\\([^)]*\\)\\s*\\{\\s*MigrateLegacyLayers\\(doc\\);", shell);
	}

	// ---------------------------------------------------------------- QC12-05 (tutorial offer) and QC12-23

	[Fact]
	public void TheTutorialOfferIsNeutralAndNamesItsRealOptionsAndTheStepsUseThem()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			string offer = t["tutorial.offer"];
			Assert.DoesNotContain(lang == "en" ? "builds an example terrain in southern France" : "construit un terrain d'exemple dans le sud de la France", offer);
			Assert.DoesNotContain("E-1027", offer);
			Assert.Contains(t["tutorial.later"], offer);
			Assert.Contains(t["tutorial.run"], offer);
			Assert.Contains(lang == "en" ? "both are invented" : "les deux sont inventés", offer);
			Assert.Contains(lang == "en" ? "any place on Earth" : "n'importe quel lieu sur Terre", offer);
			Assert.DoesNotContain("E-1027", t["firstrun.tip"]);
		}
		Assert.Equal("Skip", Localization.Table("en")["tutorial.later"]);
		Assert.Equal("Passer", Localization.Table("fr")["tutorial.later"]);
		string en = Read("docs/RHINO_VERIFICATION.md");
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		Assert.DoesNotContain("*Later*", en);
		Assert.DoesNotContain("*Plus tard*", fr);
		Assert.Contains("*Skip*", en);
		Assert.Contains("*Passer*", fr);
		// Enter takes the first example of the list, which is a synthetic one, in the guides as in the command
		Assert.Equal("SyntheticMetres", TutorialCatalog.Default.Id);
		Assert.Equal("SyntheticMetres", TutorialCatalog.All[0].Id);
		Assert.Contains("Enter takes `SyntheticMetres`", Read("docs/START_HERE.md"));
		Assert.Contains("Entrée prend `SynthetiqueMetres`", Read("docs/START_HERE.fr.md"));
		Assert.DoesNotContain("a villa on a coast, from real data, in a southern-hemisphere UTM zone", Read("docs/START_HERE.md"));
		Assert.DoesNotContain("tous deux en mètres, qui marchent où que vous soyez", Read("docs/START_HERE.fr.md"));
	}

	[Fact]
	public void TheGuidesNoLongerSayThatAnImplementedCoordinateSystemIsNot()
	{
		Assert.NotNull(CrsRegistry.Get("EPSG:6244"));
		Assert.Contains("col_urban", CrsRegistry.Get("EPSG:6244").ToString() + CrsCli_Describe("EPSG:6244"));
		foreach (string guide in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string text = Read(guide);
			Assert.DoesNotContain("not implemented yet", text);
			Assert.DoesNotContain("pas encore implémentée", text);
			Assert.DoesNotContain("Colombia Urban\" is not", text);
			Assert.DoesNotContain("« Colombia Urban »", text);
		}
		Assert.Contains("0 are left", Read("docs/CRS_NOT_IMPLEMENTED.md").Replace("none are left", "0 are left"));
	}

	private static string CrsCli_Describe(string id)
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-crs6244");
		try
		{
			return Terra.Tests.FixG.CliHarness.Run(dir, "crs", "info", id).Out;
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheOfflineClimateTextIsTheWorldMapTextAndTheStepExpectsIt()
	{
		string en = Localization.Table("en")["env.climate.rough"];
		Assert.Contains("an indication, not the measured climate", en);
		Assert.Contains("unknown offline", Localization.Table("en")["env.val.roughnone"]);
		string guide = Read("docs/RHINO_VERIFICATION.md");
		string guideFr = Read("docs/RHINO_VERIFICATION.fr.md");
		Assert.DoesNotContain("rough guess from the latitude", guide);
		Assert.DoesNotContain("estimation grossière à partir de la latitude", guideFr);
		Assert.Contains("an indication, not the measured climate of the site", guide);
		Assert.Contains("une indication, pas le climat mesuré du site", guideFr);
		Assert.Contains("unknown offline", guide);
		Assert.Contains("inconnue hors ligne", guideFr);
	}
}
