using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.City;
using Xunit;

namespace Terra.Tests.City;

[Xunit.Collection("Localization")]
public class CityDocsTests
{
	private static List<JsonElement> Rows()
	{
		using (JsonDocument doc = JsonDocument.Parse(RepoFiles.Read("docs/traceability_expansion.json")))
		{
			return doc.RootElement.GetProperty("rows").EnumerateArray().Select((JsonElement e) => e.Clone()).Where((JsonElement e) => e.GetProperty("id").GetString().StartsWith("FM1-", StringComparison.Ordinal)).ToList();
		}
	}

	[Fact]
	public void EveryCityRowNamesRealTests()
	{
		List<JsonElement> rows = Rows();
		Assert.True(rows.Count >= 40);
		Assert.Equal(rows.Count, rows.Select((JsonElement r) => r.GetProperty("id").GetString()).Distinct().Count());
		System.Reflection.Assembly asm = typeof(CityDocsTests).Assembly;
		HashSet<string> covered = new HashSet<string>();
		foreach (JsonElement r in rows)
		{
			string id = r.GetProperty("id").GetString();
			Assert.Equal("M1-CITY", r.GetProperty("module").GetString());
			Assert.True(r.GetProperty("feature").GetString().Length > 25, id);
			JsonElement tests = r.GetProperty("tests");
			Assert.True(tests.GetArrayLength() >= 1, id);
			foreach (JsonElement t in tests.EnumerateArray())
			{
				string name = t.GetString();
				int dot = name.LastIndexOf('.');
				Type type = asm.GetType(name.Substring(0, dot));
				Assert.True(type != null, id + ": no test class " + name);
				System.Reflection.MethodInfo m = type.GetMethod(name.Substring(dot + 1));
				Assert.True(m != null, id + ": no test method " + name);
				Assert.True(m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0, id + ": " + name + " is not a test");
				covered.Add(name);
			}
		}
		Assert.True(covered.Count >= 150, "the rows name only " + covered.Count + " tests");
	}

	[Fact]
	public void EveryCityTestClassIsNamedByAtLeastOneRow()
	{
		string json = RepoFiles.Read("docs/traceability_expansion.json");
		foreach (string cls in new string[] { "CityGeometryTests", "RoofMeshTests", "CityDetectionTests", "CityMatrixTests", "CityClassifierTests", "CityGridTests", "CityMorphologyTests", "CityEditorTests", "CityUpdateTests", "CityModelIoTests", "CityExportTests", "CityGuardTests", "CityPreflightTests", "CityAdvisorTests", "CityTilingTests", "CityProviderTests", "CityRealDataTests", "CityReportTextTests", "CitySettingsTests", "CityMessageCatalogTests", "CityLocalisationTests", "CityShellGuardTests", "CityDialogModelTests" })
		{
			Assert.Contains("Terra.Tests.City." + cls + ".", json);
		}
	}

	[Fact]
	public void EveryCommandHasAClassAndASourceFile()
	{
		string[] commands = new string[5] { "TerrainCity", "TerrainCityEdit", "TerrainCityUpdate", "TerrainCityExport", "TerrainCityReport" };
		foreach (string c in commands)
		{
			string src = RepoFiles.Read("src/Terra.Plugin/Terra.Plugin/" + c + ".cs");
			Assert.Contains("class " + c + " : TerraCommand", src);
			Assert.Contains("EnglishName => \"" + c + "\"", src);
		}
		string traceability = RepoFiles.Read("docs/traceability_expansion.json");
		foreach (string c in commands)
		{
			Assert.Contains(c, traceability);
		}
	}

	[Fact]
	public void TheCommandLineHasACityCommandInTheCliAndTheManual()
	{
		string cli = RepoFiles.Read("src/Terra.Cli/Cli.cs");
		Assert.Contains("case \"city\":", cli);
		Assert.Contains("CityCli.Run(a)", cli);
		string src = RepoFiles.Read("src/Terra.Cli/CityCli.cs");
		foreach (string o in new string[] { "--crs", "--lod", "--classes", "--cell", "--out", "--export", "--update", "--french", "--no-fences" })
		{
			Assert.Contains("\"" + o + "\"", src);
			Assert.Contains(o, Terra.Core.Manual.Markdown("en"));
			Assert.Contains(o, Terra.Core.Manual.Markdown("fr"));
		}
		Assert.Contains("{#city-cli}", Terra.Core.Manual.Markdown("en"));
		Assert.Contains("{#city-cli}", Terra.Core.Manual.Markdown("fr"));
	}

	[Fact]
	public void TheVerificationStepsAreNumberedAndPlain()
	{
		string doc = RepoFiles.Read("docs/RHINO_VERIFICATION.md");
		int at = doc.IndexOf("## The city:", StringComparison.Ordinal);
		Assert.True(at >= 0);
		int next = doc.IndexOf("\n## ", at + 10, StringComparison.Ordinal);
		string section = next < 0 ? doc.Substring(at) : doc.Substring(at, next - at);
		List<int> nums = Regex.Matches(section, @"### CY-(\d+)\.").Cast<Match>().Select((Match m) => int.Parse(m.Groups[1].Value)).ToList();
		Assert.True(nums.Count >= 15);
		Assert.Equal(Enumerable.Range(1, nums.Count), nums);
		foreach (string c in new string[5] { "TerrainCity", "TerrainCityEdit", "TerrainCityUpdate", "TerrainCityExport", "TerrainCityReport" })
		{
			Assert.Contains(c, section);
		}
		Assert.Equal(nums.Count, Regex.Matches(section, @"\*\*Send back:\*\*").Count);
		foreach (string must in new string[] { "Undo", "Esc", "feet", "French", "Back", "Exit", "scroll", "CityJSON", "IFC" })
		{
			Assert.Contains(must, section);
		}
	}

	[Fact]
	public void ProvenanceAndNoticesCoverTheCityModule()
	{
		string prov = RepoFiles.Read("docs/PROVENANCE.md");
		Assert.Contains("## Terra.City", prov);
		Assert.Contains("3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75", prov);
		string notices = RepoFiles.Read("docs/THIRD-PARTY-NOTICES.md");
		Assert.Contains("autzen_trim.las", notices);
		Assert.Contains("BSD", notices);
		string doc = RepoFiles.Read("docs/CITY.md");
		foreach (string must in new string[] { "ICityPointProvider", "Limits", "M1.1", "M1.2", "M1.3", "M1.4", "M1.5", "M1.6" })
		{
			Assert.Contains(must, doc);
		}
		Assert.Contains("City (M1)", RepoFiles.Read("src/Terra.Core/Terra.RELEASE_NOTES.md"));
	}

	[Fact]
	public void TheProviderInterfaceInTheDocumentIsTheOneInTheCode()
	{
		string doc = RepoFiles.Read("docs/CITY.md");
		foreach (System.Reflection.MethodInfo m in typeof(ICityPointProvider).GetMethods().Where((System.Reflection.MethodInfo q) => !q.IsSpecialName))
		{
			Assert.Contains(m.Name, doc);
		}
		foreach (System.Reflection.PropertyInfo p in typeof(ICityPointProvider).GetProperties())
		{
			Assert.Contains(p.Name, doc);
		}
		Assert.Contains("Fetch", typeof(ICityFootprintProvider).GetMethods().Select((System.Reflection.MethodInfo m) => m.Name));
	}
}
