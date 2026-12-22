using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.City;
using Terra.Core;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// What the product shows and ships holds no real example (fix round Y): no villa, no tile of it, no French COPC sample, no face count of the real example. The tile lives under tests/data as test data only.
/// The IGN service is one provider among the others: no default, no first-run mention, no IGN setting among the common ones.
/// </summary>
public sealed class FixYShipTests
{
	private static readonly string[] Forbidden = { "E-1027", "E1027", "Eileen", "Roquebrune", "Alpes-Maritimes", "82,398", "80,806", "82 398", "80 806", "82\u00a0398", "80\u00a0806", "real-lidar-france", "sample-copc", "southern France", "sud de la France", "villa", "Villa" };

	private static IEnumerable<(string Name, string Text)> ShippedTexts()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			foreach (KeyValuePair<string, string> kv in Localization.Table(lang))
			{
				yield return ("string " + lang + ":" + kv.Key, kv.Value);
			}
			yield return ("manual " + lang, SourceTree.Read("src/Terra.Core/Terra.Manual.Manual." + lang + ".md"));
		}
		foreach (string f in new[] { "src/Terra.Core/Terra.RELEASE_NOTES.md", "src/Terra.Core/Terra.RELEASE_NOTES.fr.md", "src/Terra.Core/Terra.SettingsCatalog.json" })
		{
			yield return (f, SourceTree.Read(f));
		}
		foreach (string line in SourceTree.Read("docs/PACKAGE_DOCS.txt").Split('\n'))
		{
			string l = line.Trim();
			if (l.StartsWith("ship:", StringComparison.Ordinal))
			{
				string rel = "docs/" + l.Substring(5).Trim();
				yield return (rel, SourceTree.Read(rel));
			}
		}
		yield return ("tools/tutorial/SYNTHETIC.txt", SourceTree.Read("tools/tutorial/SYNTHETIC.txt"));
		yield return ("samples README", SourceTree.Read("docs/recovered_1.0.0/samples/README.md"));
		yield return ("samples script", SourceTree.Read("docs/recovered_1.0.0/samples/python/build_example.py"));
		foreach (bool fr in new[] { false, true })
		{
			yield return ("README " + (fr ? "fr" : "en"), global::PackageDocs.Readme("1.0.2", "1.0.2", fr));
		}
		yield return ("terra sample README en", SampleKit.Readme(false));
		yield return ("terra sample README fr", SampleKit.Readme(true));
	}

	[Fact]
	public void NothingThatShipsOrIsShownNamesTheVillaItsTileTheRealSampleOrTheirNumbers()
	{
		List<string> problems = new List<string>();
		foreach ((string name, string text) in ShippedTexts())
		{
			foreach (string bad in Forbidden)
			{
				// "villa" inside a longer word of a place list does not count: only the word itself
				if (bad == "villa" || bad == "Villa" ? Regex.IsMatch(text, @"\bvilla\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) : text.Contains(bad, StringComparison.Ordinal))
				{
					problems.Add(name + " names " + bad);
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems.Take(30)));
	}

	[Fact]
	public void TheProductCodeNamesNoRealExample()
	{
		List<string> problems = new List<string>();
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src"), "*.cs", SearchOption.AllDirectories).Where(x => !x.Contains("/obj/") && !x.Contains("/bin/")))
		{
			string t = File.ReadAllText(f);
			foreach (string bad in new[] { "E-1027", "E1027", "real-lidar-france", "1059242", "6305757" })
			{
				if (t.Contains(bad, StringComparison.Ordinal))
				{
					problems.Add(f + " names " + bad);
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
		Assert.False(File.Exists(SourceTree.Path_("src/Terra.Plugin/Terra.Tutorial.E-1027_MNT_300m.tif")));
		Assert.DoesNotContain("E-1027", SourceTree.Read("src/Terra.Plugin/Terra.Plugin.csproj"));
		Assert.DoesNotContain("copc", SourceTree.Read("src/Terra.City/Terra.City.csproj"), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void TheE1027TileIsTestDataOnlyAndNothingOfThePackageCopiesIt()
	{
		Assert.True(File.Exists(SourceTree.Path_("tests/data/e1027/E-1027_MNT_300m.tif")));
		Assert.True(File.Exists(SourceTree.Path_("tests/data/e1027/ATTRIBUTION.txt")));
		Assert.False(File.Exists(SourceTree.Path_("docs/recovered_1.0.0/tutorial/E-1027_MNT_300m.tif")));
		string package = SourceTree.Read("scripts/package.sh");
		Assert.DoesNotContain("1027", package);
		Assert.DoesNotContain("tests/data", package);
		Assert.DoesNotContain("\"$R\"/tutorial", package);
		Assert.Contains("tools/tutorial/SYNTHETIC.txt", package);
		// the tests and the differential suite read it from there
		foreach (string f in new[] { "tests/Terra.Tests.Differential/Sides.cs", "tests/Terra.Tests.Golden/Gd1Tests.cs", "tests/Terra.Tests.Unit/FixG/CliHarness.cs", "tests/Terra.Tests.Unit/FixM/Original100SampleTests.cs" })
		{
			Assert.Contains("tests/data/e1027", SourceTree.Read(f).Replace("\"tests\", \"data\", \"e1027\"", "tests/data/e1027"));
		}
		Assert.Contains("TEST DATA ONLY", SourceTree.Read("tests/data/PROVENANCE.md"));
	}

	[Fact]
	public void ThePackagedTutorialFolderHoldsOnlyTheSyntheticTilesAndTheirNote()
	{
		string package = SourceTree.Read("scripts/package.sh");
		Assert.Contains("mkdir -p \"$OUT\"/tutorial", package);
		Assert.Contains("Terra.Tutorial.Synthetic_*.tif", package);
		Assert.Equal(TutorialCatalog.All.Select(e => e.FileName).OrderBy(x => x), Directory.GetFiles(SourceTree.Path_("src/Terra.Plugin"), "Terra.Tutorial.*.tif").Select(f => Path.GetFileName(f).Substring("Terra.Tutorial.".Length)).OrderBy(x => x));
		Assert.All(TutorialCatalog.All, e => Assert.True(e.Synthetic));
		string note = SourceTree.Read("tools/tutorial/SYNTHETIC.txt");
		Assert.Contains("SYNTHETIC", note);
		Assert.DoesNotContain("real data", note);
	}

	[Fact]
	public void TheSamplesHoldNoRealDataAndNoFolderOfAnyCountry()
	{
		IReadOnlyList<SampleItem> items = SampleKit.Items(true);
		Assert.All(items, i => Assert.True(i.Synthetic, i.Path));
		Assert.DoesNotContain(items, i => i.Path.Contains("real", StringComparison.OrdinalIgnoreCase) || i.Path.Contains("france", StringComparison.OrdinalIgnoreCase) || i.Path.EndsWith(".copc.laz", StringComparison.Ordinal));
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixy-sample-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			IReadOnlyList<string> written = SampleKit.Write(dir, false, cities: false);
			Assert.DoesNotContain(written, w => w.Contains("france", StringComparison.OrdinalIgnoreCase) || w.Contains("copc", StringComparison.OrdinalIgnoreCase));
			Assert.False(Directory.Exists(Path.Combine(dir, "real-lidar-france")));
			Assert.Contains("surface-with-buildings/Synthetic_UTM35S_metres.tif", written);
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Fact]
	public void TheGuidesStateTheFaceCountsThatTheSyntheticTutorialsReallyGive()
	{
		string en = SourceTree.Read("docs/RHINO_VERIFICATION.md");
		string fr = SourceTree.Read("docs/RHINO_VERIFICATION.fr.md").Replace('\u00a0', ' ').Replace('\u202f', ' ');
		foreach (string id in new[] { "SyntheticMetres", "SyntheticAlbers" })
		{
			bool ok;
			string hash;
			long clean = FixYTutorialTests.TutorialFaces(id, out ok, out hash, cleanWalls: true);
			Assert.True(ok, id + " must verify");
			long raw = FixYTutorialTests.TutorialFaces(id, out ok, out hash, cleanWalls: false);
			Assert.True(ok);
			Assert.True(raw > clean, "clean walls merge wall faces");
			Assert.Contains("**" + clean.ToString("N0", CultureInfo.InvariantCulture) + " faces**", en);
			Assert.Contains(raw.ToString("N0", CultureInfo.InvariantCulture), en);
			string frClean = clean.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
			Assert.Contains("**" + frClean + " faces**", fr);
			Assert.Contains(raw.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' '), fr);
		}
		// the manual's example of the wall rule is the first example, too
		long first = FixYTutorialTests.TutorialFaces("SyntheticMetres", out _, out _, cleanWalls: true);
		long firstRaw = FixYTutorialTests.TutorialFaces("SyntheticMetres", out _, out _, cleanWalls: false);
		Assert.Contains(first.ToString("N0", CultureInfo.InvariantCulture) + " faces instead of " + firstRaw.ToString("N0", CultureInfo.InvariantCulture), SourceTree.Read("src/Terra.Core/Terra.Manual.Manual.en.md"));
	}

	[Fact]
	public void TheSelfTestReadsASyntheticTile()
	{
		Assert.Equal(120, Terra.IO.ReaderProbe.TutorialCols);
		string self = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/SelfTest.cs");
		Assert.Contains("TutorialCatalog.Default", self);
	}

	[Fact]
	public void TheIgnServiceIsOneProviderAmongTheOthers_NoDefault_NoFirstRunMention_NoCommonSetting()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			foreach (string key in new[] { "firstrun.tip", "firstrun.title", "firstrun.try", "tutorial.offer", "panel.t.download", "panel.a.download", "place.box.hint", "place.which", "panel.none", "panel.t.providers", "cli.sample.done" })
			{
				Assert.DoesNotContain("IGN", t[key]);
				Assert.DoesNotContain("France", t[key]);
			}
		}
		Assert.DoesNotContain("IGN", FirstRun.Hint(false));
		Assert.DoesNotContain("IGN", FirstRun.Explain(false));
		// the imagery of IGN is an advanced setting: found by search, never listed with the common ones of the wizard
		using JsonDocument doc = JsonDocument.Parse(SourceTree.Read("src/Terra.Core/Terra.SettingsCatalog.json"));
		JsonElement ign = doc.RootElement.GetProperty("settings").EnumerateArray().First(s => s.GetProperty("path").GetString() == "Texture.IgnImagery");
		Assert.Equal("more", ign.GetProperty("tier").GetString());
		// the button that downloads IGN tiles appears only for an area inside metropolitan France
		string block = SourceTree.Read("src/Terra.UI/Terra.UI/FindDataBlock.cs");
		Assert.Contains("_ign.Visible = card.ShowIgn;", block);
		string model = SourceTree.Read("src/Terra.Pipeline/Terra.Pipeline/DataStartModel.cs");
		Assert.Contains("only when the area is inside metropolitan France", model);
		foreach (string f in new[] { "src/Terra.Plugin/Terra.Plugin/TerrainPanelView.cs", "src/Terra.UI/Terra.UI/PlaceBox.cs", "src/Terra.Core/Terra.Core/PanelActions.cs" })
		{
			Assert.DoesNotContain("IGN", SourceTree.Code(SourceTree.Path_(f)), StringComparison.Ordinal);
		}
	}

	[Fact]
	public void ThePanelHasItsBlocksInOrder_WithOneHeadingEach_AndNoLongText()
	{
		string panel = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainPanelView.cs"));
		int last = -1;
		foreach (string key in PanelLayout.HeadingKeys)
		{
			int at = key == "place.title" ? panel.IndexOf("new PlaceBox(", StringComparison.Ordinal) : panel.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
			Assert.True(at > last, key + " is not in its place in the panel");
			last = at;
		}
		Assert.Equal(6, PanelLayout.HeadingKeys.Length);
		Assert.True(Regex.Matches(panel, "Divider\\(\\)").Count >= 6, "a thin line above each block");
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			foreach (string key in PanelLayout.HeadingKeys.Concat(PanelLayout.ShortTextKeys))
			{
				Assert.True(t.ContainsKey(key), lang + " " + key);
				Assert.True(t[key].Length <= PanelLayout.MaxHintChars, lang + " " + key + " is " + t[key].Length + " characters: " + t[key]);
			}
		}
		// every text the panel shows as a label is one sentence
		Assert.True(FirstRun.Hint(false).Length <= PanelLayout.MaxHintChars, FirstRun.Hint(false));
		Assert.DoesNotContain("\n", FirstRun.Hint(false));
	}

	[Fact]
	public void ThePlaceBoxAnswersInTwoShortLinesAtMost_TheStatusAndTheCountOfDataListed()
	{
		PlaceFix f;
		Msg e;
		Assert.True(PlaceParser.TryParse("Utrecht, Netherlands", out f, out e));
		PlacePlan plan = PlacePlan.For(f, 500.0);
		string summary = plan.Summary(false);
		Assert.StartsWith("Data listed: LiDAR ", summary);
		Assert.True(summary.Length < 80, summary);
		Assert.DoesNotContain("\n", summary);
		Assert.DoesNotContain("\n", plan.StatusLine(false));
		Assert.StartsWith("Données listées : LiDAR ", plan.Summary(true));
	}
}
