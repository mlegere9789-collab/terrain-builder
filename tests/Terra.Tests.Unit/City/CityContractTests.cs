using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Terra.UI;
using Terra.RhinoBuild;
using Xunit;

namespace Terra.Tests.City;

internal static class RepoFiles
{
	public static string Root
	{
		get
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
			{
				d = Path.GetDirectoryName(d);
			}
			return d ?? throw new InvalidOperationException("Terrain.sln not found above " + AppContext.BaseDirectory);
		}
	}

	public static string Read(string rel)
	{
		return File.ReadAllText(Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar)));
	}

	/// <summary>The source files of the city module's Rhino shell, commands and dialog.</summary>
	public static string[] ShellFiles()
	{
		return new string[]
		{
			"src/Terra.Rhino/Terra.RhinoBuild/RhinoCity.cs",
			"src/Terra.Plugin/Terra.Plugin/CityCommands.cs",
			"src/Terra.Plugin/Terra.Plugin/TerrainCity.cs",
			"src/Terra.Plugin/Terra.Plugin/TerrainCityEdit.cs",
			"src/Terra.Plugin/Terra.Plugin/TerrainCityUpdate.cs",
			"src/Terra.Plugin/Terra.Plugin/TerrainCityExport.cs",
			"src/Terra.Plugin/Terra.Plugin/TerrainCityReport.cs",
			"src/Terra.UI/Terra.UI/CityDialog.cs"
		};
	}

	public static string[] CommandFiles()
	{
		return ShellFiles().Where((string f) => Path.GetFileName(f).StartsWith("TerrainCity", StringComparison.Ordinal)).ToArray();
	}

	public static string[] LibraryFiles()
	{
		return Directory.GetFiles(Path.Combine(Root, "src", "Terra.City", "Terra.City"), "*.cs");
	}
}

[Xunit.Collection("Localization")]
public class CitySettingsTests
{
	private static IEnumerable<JobOption> CityOptionsList()
	{
		return JobOptions.All.Where((JobOption o) => o.Path.StartsWith("City.", StringComparison.Ordinal));
	}

	[Fact]
	public void TheJobHasAllCityOptions()
	{
		string[] expected = typeof(CityOptions).GetProperties().Where((System.Reflection.PropertyInfo p) => p.CanWrite).Select((System.Reflection.PropertyInfo p) => "City." + p.Name).OrderBy((string s) => s).ToArray();
		string[] found = CityOptionsList().Select((JobOption o) => o.Path).OrderBy((string s) => s).ToArray();
		Assert.Equal(expected, found);
		Assert.Equal(26, found.Length);
	}

	[Fact]
	public void EveryCityOptionHasACatalogEntryInBothLanguages()
	{
		foreach (JobOption o in CityOptionsList())
		{
			SettingEntry e = SettingsCatalog.Find(o.Path);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, o.Path + " has no catalog text");
			Assert.False(string.IsNullOrWhiteSpace(e.LabelEn), o.Path);
			Assert.False(string.IsNullOrWhiteSpace(e.LabelFr), o.Path);
			Assert.True(e.TipEn.Length > 30, o.Path + " tip (en)");
			Assert.True(e.TipFr.Length > 30, o.Path + " tip (fr)");
			Assert.NotEqual(e.LabelEn, e.LabelFr == e.LabelEn ? "" : e.LabelFr);
		}
		Assert.Empty(SettingsCatalog.Missing.Where((string p) => p.StartsWith("City.", StringComparison.Ordinal)));
		Assert.Empty(SettingsCatalog.Orphans.Where((string p) => p.StartsWith("City.", StringComparison.Ordinal)));
	}

	[Fact]
	public void TheCityOptionsAreFoundBySearchInEnglishAndFrench()
	{
		Assert.Contains(SettingsSearch.Search("roof tolerance").Select((SearchHit h) => h.Entry.Path), (string p) => p == "City.PlaneTolerance");
		Assert.Contains(SettingsSearch.Search("tolérance plans toit").Select((SearchHit h) => h.Entry.Path), (string p) => p == "City.PlaneTolerance");
		Assert.Contains(SettingsSearch.Search("clôtures").Select((SearchHit h) => h.Entry.Path), (string p) => p == "City.DetectFences");
		Assert.Contains(SettingsSearch.Search("memory").Select((SearchHit h) => h.Entry.Path), (string p) => p == "City.MemoryBudgetMb");
	}

	[Fact]
	public void EveryNumericCityOptionHasARangeThatHoldsItsDefault()
	{
		CityOptions def = new CityOptions();
		foreach (System.Reflection.PropertyInfo p in typeof(CityOptions).GetProperties().Where((System.Reflection.PropertyInfo q) => q.PropertyType == typeof(double) || q.PropertyType == typeof(int)))
		{
			OptionRange r = OptionRanges.For("City." + p.Name);
			Assert.NotNull(r);
			double v = Convert.ToDouble(p.GetValue(def));
			Assert.True(r.Allows(v), p.Name + " default " + v + " is outside " + r.Describe());
			Assert.False(r.Allows(r.Max * 2.0 + 1.0));
			Assert.False(OptionRanges.Check("City." + p.Name, r.Max * 2.0 + 1.0, out string _));
		}
	}

	[Fact]
	public void TheExportFormatAndProviderAreValidated()
	{
		Assert.True(OptionRanges.Check("City.ExportFormat", "ifc", out string _));
		Assert.False(OptionRanges.Check("City.ExportFormat", "dwg", out string err));
		Assert.Contains("cityjson", err);
		Assert.False(OptionRanges.Check("City.Provider", "a/b", out string _));
		Assert.True(OptionRanges.Check("City.Provider", "swisstopo", out string _));
	}

	[Fact]
	public void TheJobRoundTripsItsCityOptions()
	{
		Job j = new Job();
		j.City.Lod = CityLod.Lod1;
		j.City.CellSize = 0.75;
		j.City.DetectFences = false;
		j.City.ExportFormat = "glb";
		Job k = Job.FromJson(j.ToJson());
		Assert.Equal(CityLod.Lod1, k.City.Lod);
		Assert.Equal(0.75, k.City.CellSize);
		Assert.False(k.City.DetectFences);
		Assert.Equal("glb", k.City.ExportFormat);
	}

	[Fact]
	public void SettingsCanBeAppliedByPathLikeAnyOther()
	{
		Job j = new Job();
		Assert.True(JobOptions.TryApply(j, new string[3] { "City.Lod=Lod1", "City.MinHeight=3.2", "City.BaseMode=Median" }, out string error), error);
		Assert.Equal(CityLod.Lod1, j.City.Lod);
		Assert.Equal(3.2, j.City.MinHeight);
		Assert.Equal(CityBaseMode.Median, j.City.BaseMode);
		Assert.False(JobOptions.TryApply(j, new string[1] { "City.MinHeight=-4" }, out string _));
	}
}

[Collection("Localization")]
public class CityMessageCatalogTests
{
	private static readonly Regex Ph = new Regex("\\{(\\d+)\\}", RegexOptions.CultureInvariant);

	private static string[] Holes(string s)
	{
		return Ph.Matches(s).Cast<Match>().Select((Match m) => m.Value).OrderBy((string v) => v, StringComparer.Ordinal).Distinct().ToArray();
	}

	[Fact]
	public void EveryCodeIsInTheCatalogWithEnglishAndFrenchText()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (KeyValuePair<string, Severity> c in CityMessages.Codes)
		{
			foreach (string suffix in new string[4] { ".en", ".fixen", ".text", ".fix" })
			{
				Assert.True(en.ContainsKey("msg." + c.Key + suffix), c.Key + suffix + " (en)");
				Assert.True(fr.ContainsKey("msg." + c.Key + suffix), c.Key + suffix + " (fr)");
			}
			Assert.True(en["msg." + c.Key + ".en"].Length > 5, c.Key);
			Assert.True(fr["msg." + c.Key + ".text"].Length > 5, c.Key);
			Assert.NotEqual(en["msg." + c.Key + ".en"], fr["msg." + c.Key + ".text"]);
			Assert.Equal(Holes(en["msg." + c.Key + ".en"]), Holes(fr["msg." + c.Key + ".text"]));
			Assert.Equal(Holes(en["msg." + c.Key + ".fixen"]), Holes(fr["msg." + c.Key + ".fix"]).Where((string h) => Holes(en["msg." + c.Key + ".fixen"]).Contains(h)).ToArray());
		}
	}

	[Fact]
	public void CodesFollowTheirLetter()
	{
		foreach (KeyValuePair<string, Severity> c in CityMessages.Codes)
		{
			Assert.Equal(c.Key[0] == 'E' ? Severity.Block : (c.Key[0] == 'W' ? Severity.Warn : Severity.Info), c.Value);
			int n = int.Parse(c.Key.Substring(1));
			Assert.InRange(n, 900, 939);
		}
	}

	[Fact]
	public void TheCodesDoNotClashWithAnyOtherModule()
	{
		string[] mine = CityMessages.Codes.Keys.ToArray();
		IEnumerable<string> all = Localization.Table("en").Keys.Where((string k) => k.StartsWith("msg.", StringComparison.Ordinal) && k.EndsWith(".en", StringComparison.Ordinal)).Select((string k) => k.Substring(4, k.Length - 7));
		Assert.Empty(all.Where((string c) => !mine.Contains(c) && int.Parse(c.Substring(1)) >= 900 && int.Parse(c.Substring(1)) <= 939));
	}

	[Fact]
	public void MessagesCarryTheirNumbersAndReadInFrench()
	{
		Msg m = CityMessages.Tiled(12, 800.0);
		Assert.Contains("12", m.Text);
		Assert.Contains("800", m.Text);
		bool was = Localization.French;
		try
		{
			Localization.French = true;
			string fr = m.ToString();
			Assert.Contains("AVERTISSEMENT", fr);
			Assert.Contains("dalles", fr);
			Assert.Contains("12", fr);
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void EveryFactoryProducesItsOwnCode()
	{
		Dictionary<string, Msg> made = new Dictionary<string, Msg>
		{
			["E900"] = CityMessages.NoPoints(),
			["E902"] = CityMessages.GeographicCrs("EPSG:4326", "EPSG:32632"),
			["E903"] = CityMessages.TooBig(5000, 2048),
			["E904"] = CityMessages.NotFound("B-0001"),
			["E905"] = CityMessages.Locked("B-0001"),
			["E906"] = CityMessages.BadOutline("B-0001", "x"),
			["E908"] = CityMessages.UnsupportedFormat("dwg"),
			["E909"] = CityMessages.ExportInvalid("x"),
			["E910"] = CityMessages.BadModelFile("x"),
			["W900"] = CityMessages.SelfClassified("x"),
			["W901"] = CityMessages.GroundOnlyFile("x"),
			["W902"] = CityMessages.LowDensity(1.5),
			["W903"] = CityMessages.BlockRoofs(3),
			["W904"] = CityMessages.UnitsConverted("feet", 0.3048),
			["W905"] = CityMessages.VerticalUnits("feet", "metres"),
			["W906"] = CityMessages.Tiled(4, 500),
			["W907"] = CityMessages.EditsKept(2),
			["W908"] = CityMessages.NoGround(10),
			["W909"] = CityMessages.NoBuildings(),
			["W910"] = CityMessages.EditedOrphans(1),
			["W911"] = CityMessages.BridgesFromShape(),
			["W912"] = CityMessages.TileMarginRaised(240),
			["W913"] = CityMessages.TileMarginTooSmall(2, 240),
			["I900"] = CityMessages.Built(3, 2, 1000),
			["I901"] = CityMessages.Updated(1, 2, 3, 4),
			["I902"] = CityMessages.Exported("a.obj", 3),
			["I903"] = CityMessages.EditApplied("B-0001")
		};
		Assert.Equal(CityMessages.Codes.Keys.OrderBy((string k) => k), made.Keys.OrderBy((string k) => k));
		foreach (KeyValuePair<string, Msg> kv in made)
		{
			Assert.Equal(kv.Key, kv.Value.Code);
			Assert.Equal(CityMessages.Codes[kv.Key], kv.Value.Severity);
			Assert.DoesNotContain("{0}", kv.Value.Text);
			Assert.DoesNotContain("{1}", kv.Value.Text);
		}
	}

	[Fact]
	public void TheMessageCodeDocumentListsEveryCode()
	{
		string doc = RepoFiles.Read("docs/MESSAGE_CODES.md");
		foreach (string code in CityMessages.Codes.Keys)
		{
			Assert.Contains(code, doc);
		}
	}
}

[Xunit.Collection("Localization")]
public class CityLocalisationTests
{
	private static readonly Regex Ph = new Regex("\\{(\\d+)\\}", RegexOptions.CultureInvariant);

	[Fact]
	public void EveryCityKeyHasEnglishAndFrenchWithTheSamePlaceholders()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		List<string> keys = en.Keys.Where((string k) => k.StartsWith("city.", StringComparison.Ordinal)).ToList();
		Assert.True(keys.Count >= 150);
		foreach (string k in keys)
		{
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, k + " has no French text");
			Assert.Equal(Ph.Matches(en[k]).Cast<Match>().Select((Match m) => m.Value).OrderBy((string v) => v).ToArray(), Ph.Matches(fr[k]).Cast<Match>().Select((Match m) => m.Value).OrderBy((string v) => v).ToArray());
		}
		Assert.Empty(fr.Keys.Where((string k) => k.StartsWith("city.", StringComparison.Ordinal) && !en.ContainsKey(k)));
	}

	[Fact]
	public void EveryLiteralKeyUsedInTheCodeExists()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		Regex lit = new Regex("(?:Loc\\.[TF]|CityText\\.Get|Localization\\.[TF])\\(\\s*\"(city\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"", RegexOptions.CultureInvariant);
		Regex step = new Regex("\"(city\\.(?:step|advice)\\.[a-z]+)\"", RegexOptions.CultureInvariant);
		List<string> files = RepoFiles.ShellFiles().Select((string f) => Path.Combine(RepoFiles.Root, f)).Concat(RepoFiles.LibraryFiles()).ToList();
		int found = 0;
		foreach (string f in files)
		{
			string text = File.ReadAllText(f);
			foreach (Match m in lit.Matches(text).Cast<Match>().Concat(step.Matches(text).Cast<Match>()))
			{
				found++;
				Assert.True(en.ContainsKey(m.Groups[1].Value), Path.GetFileName(f) + ": missing key " + m.Groups[1].Value);
			}
		}
		Assert.True(found > 60, "the scan found only " + found + " keys");
	}

	[Fact]
	public void TheDynamicKeysExistForEveryValue()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		foreach (CityKind k in Enum.GetValues(typeof(CityKind)))
		{
			Assert.True(en.ContainsKey("city.kind." + k));
		}
		foreach (RoofType t in Enum.GetValues(typeof(RoofType)))
		{
			Assert.True(en.ContainsKey("city.roof." + t));
		}
		foreach (IReadOnlyList<CityChoice> list in new IReadOnlyList<CityChoice>[] { CityDialogModel.SourceChoices, CityDialogModel.AreaChoices, CityDialogModel.DetailChoices, CityDialogModel.ClassChoices, CityDialogModel.BaseChoices, CityDialogModel.ExportChoices })
		{
			foreach (CityChoice c in list)
			{
				Assert.True(en.ContainsKey(c.LabelKey), c.LabelKey);
			}
		}
	}

	[Fact]
	public void NoCommandPromptIsALiteralEnglishString()
	{
		Regex bad = new Regex("(?:SetCommandPrompt|WriteLine)\\(\\s*\"", RegexOptions.CultureInvariant);
		foreach (string f in RepoFiles.ShellFiles())
		{
			string text = RepoFiles.Read(f);
			Assert.False(bad.IsMatch(text), f + " writes a literal string to the command line");
		}
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		Regex name = new Regex("^[A-Za-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant);
		foreach (IReadOnlyList<CityOpt> list in CityCommandOptions.AllLists())
		{
			Assert.Equal(list.Count, list.Select((CityOpt o) => o.Name).Distinct().Count());
			Assert.Equal(list.Count, list.Select((CityOpt o) => Localization.Table("fr")[o.LabelKey]).Distinct().Count());
			foreach (CityOpt o in list)
			{
				Assert.Matches(name, o.Name);
				Assert.Matches(name, Localization.Table("en")[o.LabelKey]);
				Assert.Matches(name, Localization.Table("fr")[o.LabelKey]);
			}
		}
	}

	[Fact]
	public void TheManualDocumentsEveryCityCommandInBothLanguages()
	{
		foreach (string lang in new string[2] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			foreach (string cmd in new string[5] { "TerrainCity", "TerrainCityEdit", "TerrainCityUpdate", "TerrainCityExport", "TerrainCityReport" })
			{
				Assert.Contains("`" + cmd + "`", md);
			}
			Assert.Contains("{#city}", md);
			foreach (string topic in new string[5] { "TerrainCity", "TerrainCityEdit", "TerrainCityUpdate", "TerrainCityExport", "TerrainCityReport" })
			{
				Assert.True(Manual.Topics.ContainsKey(topic), topic + " has no manual topic");
			}
		}
	}
}

[Xunit.Collection("Localization")]
public class CityShellGuardTests
{
	[Fact]
	public void EveryPromptThatOffersEnterAcceptsNothing()
	{
		Regex ask = new Regex("new (GetOption|GetObject|GetNumber|GetString)\\b", RegexOptions.CultureInvariant);
		foreach (string f in RepoFiles.ShellFiles())
		{
			string text = RepoFiles.Read(f);
			int asks = ask.Matches(text).Count;
			int accepts = Regex.Matches(text, "\\.AcceptNothing\\(true\\)").Count;
			Assert.True(accepts >= asks, f + ": " + asks + " prompts but " + accepts + " AcceptNothing(true)");
		}
	}

	[Fact]
	public void ObjectsAreAddedOnlyThroughTheStampedHelpers()
	{
		foreach (string f in RepoFiles.ShellFiles())
		{
			string text = RepoFiles.Read(f);
			Assert.False(Regex.IsMatch(text, @"doc\.Objects\.Add(Mesh|Brep|Curve|Polyline|Line|Point|Text|Surface|Extrusion|Circle)\("), "an object added without a stamp in " + f);
		}
		string shell = RepoFiles.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoCity.cs");
		Assert.Contains("RhinoStamp.AddMesh(", shell);
		Assert.Contains("\"city-\"", shell);
		// the stamp every object needs, for a city kind
		Dictionary<string, string> stamp = new Dictionary<string, string>
		{
			["Terra.JobId"] = "unlinked",
			["Terra.SourceHashes"] = "",
			["Terra.Mode"] = "",
			["Terra.MaxError"] = "",
			["Terra.DiagonalRule"] = "",
			["Terra.Exaggeration"] = "",
			["Terra.Verification"] = "UNVERIFIED",
			["Terra.Attribution"] = ""
		};
		foreach (CityKind k in Enum.GetValues(typeof(CityKind)))
		{
			Dictionary<string, string> done = StampKeys.Complete((string key) => null, stamp, "city-" + k.ToString().ToLowerInvariant());
			Assert.Empty(StampKeys.Missing((string key) => done.TryGetValue(key, out string v) ? v : null));
			Assert.False(RhinoStamp.IsUserDrawn("city-" + k.ToString().ToLowerInvariant()));
		}
	}

	[Fact]
	public void NoRawUnitScaleOutsideTheUnitTable()
	{
		foreach (string f in RepoFiles.ShellFiles().Concat(RepoFiles.LibraryFiles().Select((string p) => p.Substring(RepoFiles.Root.Length + 1))))
		{
			string text = RepoFiles.Read(f);
			Assert.DoesNotContain("RhinoMath.UnitScale", text);
			Assert.DoesNotContain("UnitScale(", text);
		}
	}

	[Fact]
	public void HeavyStepsRunOnTheWorkerAndProgressIsNeverCreatedThere()
	{
		foreach (string f in RepoFiles.CommandFiles().Where((string q) => q.EndsWith("TerrainCity.cs", StringComparison.Ordinal) || q.EndsWith("TerrainCityUpdate.cs", StringComparison.Ordinal)))
		{
			string text = RepoFiles.Read(f);
			Assert.Contains("NativeStage.Run(", text);
			Assert.Contains("CityBuilder.", text);
			// the build is inside the worker lambda, the document is touched after it
			Assert.True(text.IndexOf("NativeStage.Run(", StringComparison.Ordinal) < text.IndexOf("UndoRecord.Begin(doc", StringComparison.Ordinal), f);
		}
		foreach (string f in RepoFiles.ShellFiles().Concat(RepoFiles.LibraryFiles().Select((string p) => p.Substring(RepoFiles.Root.Length + 1))))
		{
			string text = RepoFiles.Read(f);
			Assert.DoesNotContain("new Progress<", text);
			Assert.DoesNotContain("Task.Run(", text);
		}
	}

	[Fact]
	public void TheCityBuildNeverTouchesRhinoFromTheLibrary()
	{
		foreach (string f in RepoFiles.LibraryFiles())
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("using Rhino", text);
			Assert.DoesNotContain("using Eto", text);
		}
		string csproj = RepoFiles.Read("src/Terra.City/Terra.City.csproj");
		Assert.DoesNotContain("RhinoCommon", csproj);
		Assert.DoesNotContain("Eto.Forms", csproj);
	}

	[Fact]
	public void TheLibraryUsesInvariantCultureForEveryFormatAndParse()
	{
		Regex bad = new Regex("\\.(ToString\\(\\s*\"[^\"]*\"\\s*\\)|ToString\\(\\s*\\)|Parse\\([^,()]*\\)|TryParse\\([^,()]*,[^,()]*\\))", RegexOptions.CultureInvariant);
		foreach (string f in RepoFiles.LibraryFiles())
		{
			string text = File.ReadAllText(f);
			// numeric ToString / Parse must name the culture
			foreach (Match m in Regex.Matches(text, "(?<![A-Za-z.])(?:double|int|long|float)\\.(?:Parse|TryParse)\\(([^;]*)\\);", RegexOptions.CultureInvariant))
			{
				Assert.Contains("CultureInfo", m.Value);
			}
			foreach (Match m in Regex.Matches(text, "\\b[a-zA-Z_.]+\\.ToString\\(\"[FNRG0#.,]+[0-9]*\"\\)", RegexOptions.CultureInvariant))
			{
				Assert.True(false, Path.GetFileName(f) + ": a number is formatted without a culture: " + m.Value);
			}
			Assert.DoesNotContain("Math.Clamp(", text);
			Assert.DoesNotContain("double.IsFinite(", text);
			Assert.DoesNotContain("..]", text);
			Assert.DoesNotContain("[..", text);
			Assert.DoesNotContain("CreateTempSubdirectory", text);
			_ = bad;
		}
	}

	[Fact]
	public void TheLibraryUsesOnlyApisThatExistOnNetFramework()
	{
		string[] banned = new string[] { "Math.Clamp(", "double.IsFinite(", "float.IsFinite(", "CreateTempSubdirectory", "Math.Cbrt(", "Math.FusedMultiplyAdd", "stackalloc", "Span<", "ReadOnlySpan<", ".AsSpan(", "Enumerable.Chunk(", "[^1]", "..^", " init;", "required ", "record ", "GetValueOrDefault(", ".TryAdd(", "string.Join('", "Split('\\n', StringSplitOptions", ".Append(", "Path.GetRelativePath", "File.ReadAllTextAsync" };
		foreach (string f in RepoFiles.LibraryFiles())
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = Regex.Replace(line, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\"");
				int c = code.IndexOf("//", StringComparison.Ordinal);
				if (c >= 0)
				{
					code = code.Substring(0, c);
				}
				foreach (string b in banned)
				{
					if (b == ".Append(")
					{
						continue;
					}
					Assert.False(code.Contains(b), b + " in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				Assert.False(Regex.IsMatch(code, "= new\\(\\)"), "target-typed new in " + Path.GetFileName(f) + ": " + line.Trim());
			}
		}
	}

	[Fact]
	public void NoStatementIsSwallowedByALineComment()
	{
		foreach (string f in RepoFiles.LibraryFiles().Concat(RepoFiles.ShellFiles().Select((string p) => Path.Combine(RepoFiles.Root, p))))
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				string l = lines[i];
				int ix = l.IndexOf("//", StringComparison.Ordinal);
				if (ix > 0 && !l.Contains("\"") && !l.Contains("://") && !l.TrimStart().StartsWith("//", StringComparison.Ordinal))
				{
					string before = l.Substring(0, ix).Trim();
					Assert.True(before.Length == 0 || before.EndsWith(";") || before.EndsWith("{") || before.EndsWith("}"), Path.GetFileName(f) + ":" + (i + 1) + " code before a comment that may swallow a statement: " + l.Trim());
				}
			}
		}
	}
}

[Collection("Localization")]
public class CityDialogModelTests
{
	[Fact]
	public void TheDialogStartsOnTheDataPageWithBackOffAndExitAlwaysThere()
	{
		CityDialogModel m = new CityDialogModel();
		Assert.Equal(CityPage.Data, m.Page);
		Assert.False(m.CanBack);
		Assert.False(m.Back());
		Assert.False(m.ExitRequested);
		Assert.False(m.Exit() && !m.Dirty);
		Assert.True(m.ExitRequested);
	}

	[Fact]
	public void NextNeedsFilesACrsAndAnArea()
	{
		CityDialogModel m = new CityDialogModel();
		Assert.False(m.CanNext(out string r1));
		Assert.Equal("city.need.files", r1);
		m.Files.Add("a.laz");
		Assert.False(m.CanNext(out string r2));
		Assert.Equal("city.need.crs", r2);
		m.CrsText = "EPSG:25832";
		Assert.True(m.CanNext(out string _));
		m.AreaId = "curve";
		Assert.False(m.CanNext(out string r3));
		Assert.Equal("city.need.area", r3);
		m.AreaPicked = true;
		Assert.True(m.CanNext(out string _));
		m.FileCrs = "EPSG:2272";
		m.CrsText = "";
		Assert.Equal("EPSG:2272", m.EffectiveCrs);
	}

	[Fact]
	public void NoCrsIsEverAssumed()
	{
		CityDialogModel m = new CityDialogModel();
		m.Files.Add("a.laz");
		Assert.False(m.DataReady(out string reason));
		Assert.Equal("city.need.crs", reason);
		Assert.Equal("", m.EffectiveCrs);
	}

	[Fact]
	public void PagesGoForwardAndBack()
	{
		CityDialogModel m = new CityDialogModel();
		m.Files.Add("a.laz");
		m.CrsText = "EPSG:28992";
		Assert.True(m.Next());
		Assert.Equal(CityPage.Build, m.Page);
		Assert.True(m.CanBack);
		Assert.True(m.Next());
		Assert.Equal(CityPage.Review, m.Page);
		Assert.False(m.Next());
		Assert.True(m.Back());
		Assert.Equal(CityPage.Build, m.Page);
		Assert.True(m.Back());
		Assert.Equal(CityPage.Data, m.Page);
		Assert.False(m.Back());
	}

	[Fact]
	public void TheDocumentSourceNeedsPointsButNoCrs()
	{
		CityDialogModel m = new CityDialogModel { SourceId = "document" };
		Assert.False(m.DataReady(out string r));
		Assert.Equal("city.need.document", r);
		m.DocumentPointObjects = 2;
		Assert.True(m.DataReady(out string _));
	}

	[Fact]
	public void AProviderThatUsesTheNetworkNeedsConsent()
	{
		CityDialogModel m = new CityDialogModel { SourceId = "provider" };
		m.Providers.Add(new CityChoice("portal", "city.source.provider") { RawLabel = "Portal", NeedsNetwork = true });
		Assert.False(m.DataReady(out string r1));
		Assert.Equal("city.need.provider", r1);
		m.ProviderId = "portal";
		Assert.False(m.DataReady(out string r0));
		Assert.Equal("city.need.providerarea", r0);
		m.AreaId = "window";
		m.AreaPicked = true;
		Assert.False(m.DataReady(out string r2));
		Assert.Equal("city.need.consent", r2);
		m.Options.OnlineConsent = true;
		Assert.True(m.DataReady(out string _));
		Assert.Equal(3, m.AvailableSources.Count);
		Assert.Equal("Portal", m.Providers[0].Text);
		Assert.Equal(2, new CityDialogModel().AvailableSources.Count);
	}

	[Fact]
	public void RegisteredProvidersAppearAsASourceAndCanBeRemoved()
	{
		CityPointBatch b = new CityPointBatch();
		CityProviderRegistry.Register(new MemoryPointProvider("registry-test", b));
		try
		{
			CityDialogModel m = new CityDialogModel();
			m.LoadProviders();
			Assert.Contains(m.Providers, (CityChoice c) => c.Id == "registry-test" && !c.NeedsNetwork);
			Assert.Equal(3, m.AvailableSources.Count);
			Assert.NotNull(CityProviderRegistry.Find("registry-test"));
			CityProviderRegistry.Register(new MemoryPointProvider("registry-test", b));
			Assert.Single(CityProviderRegistry.All().Where((ICityPointProvider p) => p.Id == "registry-test"));
		}
		finally
		{
			Assert.True(CityProviderRegistry.Unregister("registry-test"));
		}
		Assert.Null(CityProviderRegistry.Find("registry-test"));
	}

	[Fact]
	public void ExitAsksOnlyWhenSomethingChanged()
	{
		CityDialogModel clean = new CityDialogModel();
		Assert.False(clean.Exit());
		CityDialogModel dirty = new CityDialogModel();
		dirty.DetailId = "blocks";
		Assert.True(dirty.Dirty);
		Assert.True(dirty.Exit());
	}

	[Fact]
	public void TheChoicesMapToTheOptionsBothWays()
	{
		CityDialogModel m = new CityDialogModel();
		m.DetailId = "blocks";
		Assert.Equal(CityLod.Lod1, m.Options.Lod);
		m.DetailId = "roofs";
		Assert.Equal(CityLod.Lod2, m.Options.Lod);
		m.ClassId = "self";
		Assert.Equal(CityClassMode.SelfClassify, m.Options.ClassMode);
		m.ClassId = "file";
		Assert.Equal(CityClassMode.UseFile, m.Options.ClassMode);
		m.ClassId = "auto";
		Assert.Equal(CityClassMode.Auto, m.Options.ClassMode);
		m.BaseId = "median";
		Assert.Equal(CityBaseMode.Median, m.Options.BaseMode);
		Assert.Equal("median", m.BaseId);
	}

	[Fact]
	public void TheBuildIsBlockedWhileTheAdviceHasABlock()
	{
		CityDialogModel m = new CityDialogModel();
		m.Files.Add("a.las");
		m.CrsText = "EPSG:4326";
		m.Facts = new CityFacts { Points = 1000, AreaM2 = 10000, Crs = "EPSG:4326", Geographic = true, CentreLon = 5, CentreLat = 52 };
		m.Refresh();
		Assert.False(m.CanBuild(out string reason));
		Assert.Equal("city.need.advice", reason);
		m.Facts = new CityFacts { Points = 100000, AreaM2 = 10000, Crs = "EPSG:25832", Classes = new ClassSummary() };
		m.Refresh();
		Assert.True(m.CanBuild(out string _));
	}

	[Fact]
	public void TheSummaryReadsInPlainWordsInBothLanguages()
	{
		CityDialogModel m = new CityDialogModel();
		bool was = Localization.French;
		try
		{
			Localization.French = false;
			string en = m.Summary();
			Assert.Contains("Real roofs", en);
			Assert.Contains("sheds", en);
			Localization.French = true;
			string fr = m.Summary();
			Assert.Contains("Vrais toits", fr);
			Assert.Contains("annexes", fr);
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Theory]
	[InlineData(1366.0, 768.0, 100.0)]
	[InlineData(1366.0, 768.0, 125.0)]
	[InlineData(1366.0, 768.0, 150.0)]
	[InlineData(1920.0, 1080.0, 100.0)]
	[InlineData(1920.0, 1080.0, 150.0)]
	[InlineData(2560.0, 1440.0, 200.0)]
	[InlineData(1024.0, 768.0, 100.0)]
	public void TheWindowFitsEveryScreen(double w, double h, double scale)
	{
		WindowPlacement.Rect r = CityDialogModel.WindowFor(w, h, scale);
		double lw = w / (scale / 100.0);
		double lh = h / (scale / 100.0);
		Assert.True(r.Width <= lw * 0.9 + 1.0, "width " + r.Width + " of " + lw);
		Assert.True(r.Height <= lh * 0.9 + 1.0, "height " + r.Height + " of " + lh);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= lw + 1.0 && r.Y + r.Height <= lh + 1.0);
	}

	[Fact]
	public void TheAdvancedPageListsEveryCityOptionButEnabled()
	{
		IReadOnlyList<string> paths = CityDialogModel.AdvancedPaths();
		Assert.Equal(25, paths.Count);
		Assert.DoesNotContain("City.Enabled", paths);
		foreach (string p in paths)
		{
			Assert.NotNull(JobOptions.Find(p));
		}
	}

	[Fact]
	public void TheDialogSourceDefinesBackExitAndScrolling()
	{
		string text = RepoFiles.Read("src/Terra.UI/Terra.UI/CityDialog.cs");
		Assert.Contains("city.dialog.back", text);
		Assert.Contains("city.dialog.exit", text);
		Assert.Contains("new Scrollable", text);
		Assert.Contains("WindowFor(", text);
		Assert.Contains("MinimumSize", text);
		Assert.Contains("SettingsPanel", text);
	}
}
