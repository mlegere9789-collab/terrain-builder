using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;
using FloraSource = Terra.Tests.Flora.FloraSource;

namespace Terra.Tests.Plants;

/// <summary>Source-level guards for the plants module (the project-wide rules, scoped to the module's own files).</summary>
internal static class PlantsSource
{
	public static IEnumerable<string> LibraryFiles => PRepo.SourceFiles("src/Terra.Plants");

	public static IEnumerable<string> ShellFiles => PRepo.SourceFiles("src/Terra.Rhino/Terra.RhinoPlants");

	public static IEnumerable<string> PluginFiles => new string[] { "PlantsCommon.cs", "TerrainGarden.cs", "TerrainGardenSchedule.cs" }.Select((string f) => PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", f));

	public static IEnumerable<string> UiFiles => new string[] { PRepo.Path_("src", "Terra.UI", "Terra.UI", "PlantsDialog.cs") };

	public static IEnumerable<string> RhinoSide => ShellFiles.Concat(PluginFiles).Concat(UiFiles);

	public static IEnumerable<string> All => LibraryFiles.Concat(RhinoSide);

	public static string Chapter(string lang)
	{
		string md = Manual.Markdown(lang);
		string head = lang == "en" ? "## Plants and gardens {#plants}" : "## Plantes et jardins {#plants}";
		int at = md.IndexOf(head, StringComparison.Ordinal);
		Assert.True(at >= 0, head);
		int end = md.IndexOf("\n## ", at + 5, StringComparison.Ordinal);
		return end < 0 ? md.Substring(at) : md.Substring(at, end - at);
	}
}

[Xunit.Collection("Localization")]
public class CommentSwallowGuardTests
{
	[Fact]
	public void No_plants_source_file_swallows_a_statement()
	{
		foreach (string f in PlantsSource.All)
		{
			List<string> bad = FloraSource.SwallowedStatements(File.ReadAllLines(f));
			Assert.True(bad.Count == 0, f + " " + string.Join(" | ", bad));
		}
	}

	[Fact]
	public void Every_plants_source_file_exists_and_is_not_empty()
	{
		Assert.True(PlantsSource.LibraryFiles.Count() >= 14);
		foreach (string f in PlantsSource.All)
		{
			Assert.True(File.Exists(f), f);
			Assert.True(new FileInfo(f).Length > 60, f);
		}
	}
}

[Xunit.Collection("Localization")]
public class RhinoStampGuardTests
{
	[Fact]
	public void Every_object_added_by_the_shell_goes_through_the_stamp()
	{
		Regex add = new Regex(@"Objects\.(AddMesh|AddInstanceObject|Add|AddBrep|AddCurve|AddPoint|AddText)\(");
		int found = 0;
		foreach (string f in PlantsSource.ShellFiles.Concat(PlantsSource.PluginFiles))
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				if (add.IsMatch(lines[i]))
				{
					found++;
					string window = string.Join("\n", lines.Skip(Math.Max(0, i - 30)).Take(31));
					Assert.True(window.Contains("RhinoStamp.Apply(") || window.Contains("RhinoStamp.Add"), f + ":" + (i + 1) + " adds an object without the stamp");
				}
			}
		}
		Assert.True(found >= 2, "expected the plant and the bed additions, found " + found);
	}

	[Theory]
	[InlineData("plant")]
	[InlineData("bed")]
	public void Stamp_for_a_plants_kind_has_every_required_key(string kind)
	{
		Dictionary<string, string> stamp = new Dictionary<string, string>
		{
			["Terra.JobId"] = "job-1",
			["Terra.SourceHashes"] = "",
			["Terra.Mode"] = "",
			["Terra.MaxError"] = "",
			["Terra.DiagonalRule"] = "",
			["Terra.Exaggeration"] = "",
			["Terra.Verification"] = "UNVERIFIED",
			["Terra.Attribution"] = ""
		};
		Dictionary<string, string> done = StampKeys.Complete((string k) => null, stamp, kind);
		Assert.Empty(StampKeys.Missing((string k) => done.TryGetValue(k, out string v) ? v : null));
		Assert.Equal(kind, done["Terra.Kind"]);
	}

	[Fact]
	public void The_shell_stamps_exactly_the_documented_kinds_and_uses_the_documented_user_keys()
	{
		string text = File.ReadAllText(PRepo.Path_("src", "Terra.Rhino", "Terra.RhinoPlants", "PlantsObjects.cs"));
		Assert.Contains("RhinoStamp.Apply(a, stamp, \"plant\")", text);
		Assert.Contains("RhinoStamp.Apply(a, stamp, \"bed\")", text);
		Assert.Equal("Terra.Plants.Kind", GardenRecord.UserKeyKind);
		Assert.Equal("Terra.Plants.Data", GardenRecord.UserKeyData);
		Assert.Contains("GardenRecord.UserKeyKind", text);
		Assert.Contains("GardenRecord.UserKeyData", text);
	}
}

[Xunit.Collection("Localization")]
public class BackgroundWorkGuardTests
{
	[Fact]
	public void Worker_code_never_touches_the_document_or_creates_progress_objects()
	{
		string[] forbidden = { "doc.", "RhinoDoc", "RhinoApp", "new Progress", "Progress<", "Objects.", "RhinoStamp", "PlantsObjects", "FloraObjects", "FloraMaterials", "Rhino.UI", "EndUndoRecord", "BeginUndoRecord" };
		int bodies = 0;
		foreach (string f in PlantsSource.PluginFiles)
		{
			string text = File.ReadAllText(f);
			foreach (string b in FloraSource.WorkerBodies(text))
			{
				bodies++;
				foreach (string bad in forbidden)
				{
					Assert.False(b.Contains(bad), f + ": worker code uses " + bad);
				}
			}
		}
		Assert.True(bodies >= 1, "expected the garden worker lambda, found " + bodies);
	}

	[Fact]
	public void The_heavy_step_runs_through_the_work_runner()
	{
		Assert.Contains("FloraCommon.Work(", File.ReadAllText(PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", "TerrainGarden.cs")));
		Assert.Contains("new WorkRunner()", File.ReadAllText(PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", "FloraCommon.cs")));
	}

	[Fact]
	public void The_worker_uses_a_standalone_ground_not_the_live_document()
	{
		string text = File.ReadAllText(PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", "TerrainGarden.cs"));
		Assert.Contains("GroundField", text);
		string ground = File.ReadAllText(PRepo.Path_("src", "Terra.Rhino", "Terra.RhinoPlants", "PlantsGround.cs"));
		Assert.DoesNotContain("RhinoApp", ground);
	}
}

[Xunit.Collection("Localization")]
public class PluginIdentityGuardTests
{
	[Theory]
	[InlineData("TerrainGarden", "TerrainGarden.cs")]
	[InlineData("TerrainGardenSchedule", "TerrainGardenSchedule.cs")]
	public void Command_class_follows_the_naming_and_base_class_rules(string name, string file)
	{
		string text = File.ReadAllText(PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", file));
		Assert.Contains("public sealed class " + name + " : TerraCommand", text);
		Assert.Contains("public override string EnglishName => \"" + name + "\";", text);
		Assert.Contains("protected override Result Execute(RhinoDoc doc, RunMode mode)", text);
		Assert.Contains("Loc.French = Help.French;", text);
	}

	[Fact]
	public void Command_names_are_unique_across_the_plugin_and_the_new_ones_exist()
	{
		List<string> names = new List<string>();
		foreach (string f in PRepo.SourceFiles("src/Terra.Plugin"))
		{
			Match m = Regex.Match(File.ReadAllText(f), "EnglishName => \"([A-Za-z0-9]+)\"");
			if (m.Success)
			{
				names.Add(m.Groups[1].Value);
			}
		}
		Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
		Assert.Contains("TerrainGarden", names);
		Assert.Contains("TerrainGardenSchedule", names);
	}

	[Fact]
	public void Projects_reference_the_library_and_the_solution_contains_it()
	{
		foreach (string p in new string[] { "src/Terra.Rhino/Terra.Rhino.csproj", "src/Terra.UI/Terra.UI.csproj", "src/Terra.Plugin/Terra.Plugin.csproj" })
		{
			Assert.Contains("Terra.Plants/Terra.Plants.csproj", PRepo.Read(p.Split('/')));
		}
		Assert.Contains("Terra.Plants", PRepo.Read("Terrain.sln"));
		string csproj = PRepo.Read("src", "Terra.Plants", "Terra.Plants.csproj");
		Assert.Contains("$(TerraLibTargets)", csproj);
		Assert.Contains("Terra.Core", csproj);
		Assert.Contains("Terra.Flora", csproj);
		Assert.DoesNotContain("RhinoCommon", csproj);
		Assert.DoesNotContain("Eto", csproj);
	}

	[Fact]
	public void Library_has_no_rhino_dependency_and_follows_the_net48_rules()
	{
		foreach (string f in PlantsSource.LibraryFiles)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("using Rhino", text);
			Assert.DoesNotContain("using Eto", text);
			Assert.DoesNotContain("Math.Clamp", text);
			Assert.DoesNotContain("double.IsFinite", text);
			Assert.DoesNotContain("float.IsFinite", text);
			Assert.DoesNotContain("CreateTempSubdirectory", text);
			Assert.False(Regex.IsMatch(text, @"\[\s*\^?\d*\s*\.\.\s*\^?\d*\s*\]"), f + " uses a range operator");
			Assert.False(Regex.IsMatch(text, @"\.(ToString|Parse|TryParse)\((?!\s*\)|\s*""|\s*CultureInfo|\s*Culture)[^)]*\)\s*;\s*//\s*culture"), f);
		}
	}

	[Fact]
	public void Embedded_resources_are_present_in_the_built_assembly()
	{
		string[] names = typeof(PlantLibrary).Assembly.GetManifestResourceNames();
		Assert.Contains("Terra.Plants.species.psv", names);
		Assert.Contains("Terra.Plants.companions.psv", names);
		Assert.Contains("Terra.Plants.SettingsCatalog.json", names);
	}

	[Fact]
	public void Invariant_culture_is_used_wherever_numbers_become_text()
	{
		foreach (string f in PlantsSource.LibraryFiles)
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, @"(double|int|long|ulong)\.(Parse|TryParse)\(([^;]*);"))
			{
				Assert.True(m.Value.Contains("CultureInfo.InvariantCulture") || m.Value.Contains("Invariant"), f + ": " + m.Value);
			}
		}
	}
}

[Xunit.Collection("Localization")]
public class UiLayoutGuardTests
{
	private static string Dialog => File.ReadAllText(PRepo.Path_("src", "Terra.UI", "Terra.UI", "PlantsDialog.cs"));

	[Fact]
	public void Dialog_scrolls_resizes_and_has_back_and_exit()
	{
		string text = Dialog;
		Assert.Contains("FormLayout.Scroll(", text);
		Assert.Contains("Resizable = true", text);
		Assert.Contains("MinimumSize", text);
		Assert.Contains("PlantsDialogLayout.Compute(", text);
		Assert.Contains("plants.button.back", text);
		Assert.Contains("plants.button.exit", text);
		Assert.Contains("AbortButton", text);
		Assert.Contains("DefaultButton", text);
		Assert.Contains("plants.search", text);
		Assert.Contains("Expander", text);
	}

	[Fact]
	public void Dialog_has_no_fixed_size_larger_than_the_clamped_one()
	{
		string text = Dialog;
		foreach (Match m in Regex.Matches(text, @"new Size\((\d+), (\d+)\)"))
		{
			Assert.True(int.Parse(m.Groups[1].Value) <= 20 && int.Parse(m.Groups[2].Value) <= 20, "spacing-sized Size expected, found " + m.Value);
		}
		Assert.DoesNotMatch(@"Size = new Size\(\d{3,}", text);
		Assert.DoesNotMatch(@"Width = \d{3,}", text);
	}

	[Fact]
	public void Layout_constants_fit_a_1366_by_768_screen_at_150_percent()
	{
		Assert.True(PlantsDialogLayout.MinWidth <= 910 * 0.9);
		Assert.True(PlantsDialogLayout.MinHeight <= 512 * 0.9);
	}

	[Fact]
	public void Every_dialog_string_key_exists_in_both_languages()
	{
		int n = 0;
		foreach (Match m in Regex.Matches(Dialog, "\"(plants\\.[a-z0-9.]+)\""))
		{
			string key = m.Groups[1].Value;
			if (key.EndsWith(".", StringComparison.Ordinal))
			{
				continue;
			}
			n++;
			Assert.True(Localization.Table("en").ContainsKey(key), "English text missing for " + key);
			Assert.True(Localization.Table("fr").ContainsKey(key), "French text missing for " + key);
		}
		Assert.True(n >= 15, "dialog keys found: " + n);
	}
}

[Xunit.Collection("Localization")]
public class ModelUnitScaleGuardTests
{
	[Fact]
	public void No_plants_file_uses_raw_unit_scale_calls()
	{
		foreach (string f in PlantsSource.All)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("RhinoMath.UnitScale", text);
			Assert.DoesNotContain("UnitScale(", text);
			Assert.DoesNotContain("ModelUnitSystem", text);
			Assert.DoesNotContain("UnitSystem.", text);
		}
	}

	[Fact]
	public void The_shell_converts_units_through_the_flora_helper()
	{
		string text = File.ReadAllText(PRepo.Path_("src", "Terra.Rhino", "Terra.RhinoPlants", "PlantsObjects.cs"));
		Assert.Contains("unitsPerMetre", text);
		Assert.Contains("FloraRhinoUnits", File.ReadAllText(PRepo.Path_("src", "Terra.Plugin", "Terra.Plugin", "TerrainGarden.cs")));
	}
}

[Xunit.Collection("Localization")]
public class OptionLabelGuardTests
{
	[Fact]
	public void Options_have_letter_digit_names_and_localised_labels()
	{
		int options = 0;
		foreach (string f in PlantsSource.PluginFiles)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotMatch(@"AddOption\(\s*""", text);
			foreach (Match m in Regex.Matches(text, @"Opt\(""([^""]*)"",\s*""([^""]+)""\)"))
			{
				options++;
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
				string key = m.Groups[2].Value;
				Assert.True(Localization.Table("en").ContainsKey(key) && Localization.Table("fr").ContainsKey(key), key);
			}
		}
		Assert.True(options >= 1);
	}

	[Fact]
	public void Option_labels_differ_between_languages()
	{
		Assert.Equal("Exit", Localization.Table("en")["plants.opt.exit"]);
		Assert.Equal("Quitter", Localization.Table("fr")["plants.opt.exit"]);
	}
}

[Xunit.Collection("Localization")]
public class AcceptNothingGuardTests
{
	[Fact]
	public void Every_prompt_that_can_be_ended_with_enter_says_so()
	{
		Regex make = new Regex(@"new (GetObject|GetPoint|GetOption|GetNumber|GetString)\(\)");
		int found = 0;
		foreach (string f in PlantsSource.PluginFiles)
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				if (make.IsMatch(lines[i]))
				{
					found++;
					string window = string.Join("\n", lines.Skip(i).Take(14));
					Assert.Contains("AcceptNothing(true)", window);
				}
			}
		}
		Assert.True(found >= 1, "expected at least one prompt, found " + found);
	}
}

[Xunit.Collection("Localization")]
public class LocalisationGuardTests
{
	[Fact]
	public void Command_code_has_no_literal_english_prompts()
	{
		Regex lit = new Regex("(SetCommandPrompt|WriteLine|SetCommandPromptDefault)\\(\\s*\"([^\"]*)\"");
		foreach (string f in PlantsSource.PluginFiles.Concat(PlantsSource.UiFiles))
		{
			foreach (Match m in lit.Matches(File.ReadAllText(f)))
			{
				Assert.True(!Regex.IsMatch(m.Groups[2].Value, "[A-Za-z]{3,}"), f + " has a literal prompt: " + m.Groups[2].Value);
			}
		}
	}

	[Fact]
	public void Dialog_has_no_literal_english_labels()
	{
		string text = File.ReadAllText(PRepo.Path_("src", "Terra.UI", "Terra.UI", "PlantsDialog.cs"));
		foreach (Match m in Regex.Matches(text, @"(Text|PlaceholderText|Title) = ""([^""]*)"""))
		{
			Assert.True(m.Groups[2].Value.Length == 0, "literal UI text: " + m.Value);
		}
	}

	[Fact]
	public void Every_localisation_key_used_by_plants_code_exists_in_both_languages()
	{
		HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
		Regex use = new Regex("(Loc|Localization|PlantsText)\\.(T|F)\\(\\s*\"([a-z][a-z0-9.]+)\"");
		foreach (string f in PlantsSource.All)
		{
			string text = File.ReadAllText(f);
			foreach (Match m in use.Matches(text))
			{
				keys.Add(m.Groups[3].Value);
			}
			foreach (Match m in Regex.Matches(text, "Opt\\(\"[A-Za-z0-9]+\",\\s*\"([a-z][a-z0-9.]+)\"\\)"))
			{
				keys.Add(m.Groups[1].Value);
			}
		}
		Assert.True(keys.Count >= 20, "keys found: " + keys.Count);
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string k in keys)
		{
			if (k.EndsWith(".", StringComparison.Ordinal))
			{
				continue;
			}
			Assert.True(en.ContainsKey(k) && en[k].Length > 0, "English missing: " + k);
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, "French missing: " + k);
		}
	}

	[Fact]
	public void Settings_choice_labels_exist_in_the_string_tables()
	{
		foreach (PlantsOption o in PlantsSettings.Options.Where((PlantsOption x) => x.Type == PlantsOptionType.Choice && x.Path != "Site.Region"))
		{
			foreach (string c in o.Choices)
			{
				string key = "plants.choice." + o.Path + "." + c;
				Assert.True(Localization.Table("en").ContainsKey(key), key);
				Assert.True(Localization.Table("fr").ContainsKey(key), key);
			}
		}
	}
}

[Xunit.Collection("Localization")]
public class ManualGuardTests
{
	[Theory]
	[InlineData("TerrainGarden")]
	[InlineData("TerrainGardenSchedule")]
	public void Every_command_is_documented_in_the_command_table_and_the_chapter_in_both_languages(string command)
	{
		foreach (string lang in new string[] { "en", "fr" })
		{
			Assert.Contains("| `" + command + "` |", Manual.Markdown(lang));
			Assert.True(PlantsSource.Chapter(lang).Split(new string[] { "`" + command + "`" }, StringSplitOptions.None).Length >= 3, command + " should be explained in the " + lang + " chapter");
		}
	}

	[Fact]
	public void Chapter_exists_with_the_plants_anchor_in_both_languages_and_in_the_html()
	{
		Assert.Contains("## Plants and gardens {#plants}", Manual.Markdown("en"));
		Assert.Contains("## Plantes et jardins {#plants}", Manual.Markdown("fr"));
		Assert.Contains("id=\"plants\"", Manual.BuildHtml("en", "1.0.0"));
		Assert.Contains("Plantes et jardins", Manual.BuildHtml("fr", "1.0.0"));
		Assert.Equal("plants", Manual.Topics["TerrainGarden"]);
		Assert.Equal("plants", Manual.Topics["TerrainGardenSchedule"]);
	}

	[Fact]
	public void Examples_rotate_over_places_and_no_example_names_one_country_only()
	{
		string chapter = PlantsSource.Chapter("en");
		int hit = new string[] { "Utrecht", "Kyoto", "Valparaiso", "Nairobi", "Austin", "Bern" }.Count((string c) => chapter.Contains(c));
		Assert.True(hit >= 4, "city examples in the chapter: " + hit);
		foreach (string lang in new string[] { "en", "fr" })
		{
			foreach (string banned in new string[] { "France", "Lambert", "IGN", "Paris", "Lyon", "Boston" })
			{
				Assert.DoesNotContain(banned, lang == "en" ? chapter : PlantsSource.Chapter("fr").Replace("la France", ""));
			}
		}
	}

	[Fact]
	public void The_chapter_describes_every_common_setting_by_its_label()
	{
		string lower = PlantsSource.Chapter("en").ToLowerInvariant();
		foreach (PlantsOption o in PlantsSettings.Options.Where((PlantsOption x) => x.Common))
		{
			PlantsSettingsCatalog.Entry e = PlantsSettingsCatalog.All.First((PlantsSettingsCatalog.Entry x) => x.Path == o.Path);
			Assert.True(e.KwEn.Any((string k) => lower.Contains(k.ToLowerInvariant())), o.Path + " (" + e.LabelEn + ") is not mentioned in the chapter");
		}
	}

	[Fact]
	public void The_chapter_says_plainly_that_the_table_is_an_approximation_in_both_languages()
	{
		Assert.Contains("approximation", PlantsSource.Chapter("en"));
		Assert.Contains("horticulturist", PlantsSource.Chapter("en"));
		Assert.Contains("approximation", PlantsSource.Chapter("fr"));
		Assert.Contains("horticult", PlantsSource.Chapter("fr"));
	}
}

[Xunit.Collection("Localization")]
public class ProvenanceGuardTests
{
	private static string Sha(string path)
	{
		using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
		{
			return string.Concat(sha.ComputeHash(File.ReadAllBytes(path)).Select((byte b) => b.ToString("x2")));
		}
	}

	private static string Section()
	{
		string prov = PRepo.Read("docs", "PROVENANCE.md");
		int at = prov.IndexOf("## Terra.Plants (plants and gardens)", StringComparison.Ordinal);
		Assert.True(at >= 0);
		int end = prov.IndexOf("\n## ", at + 5, StringComparison.Ordinal);
		return end < 0 ? prov.Substring(at) : prov.Substring(at, end - at);
	}

	[Theory]
	[InlineData("Terra.Plants.species.psv")]
	[InlineData("Terra.Plants.companions.psv")]
	[InlineData("Terra.Plants.SettingsCatalog.json")]
	public void Provenance_records_the_hash_of_each_bundled_table(string file)
	{
		string section = Section();
		Assert.Contains(file, section);
		Assert.Contains(Sha(PRepo.Path_("src", "Terra.Plants", file)), section);
	}

	[Fact]
	public void Provenance_declares_no_third_party_assets_and_calls_the_table_an_unverified_approximation()
	{
		string section = Section();
		Assert.Contains("no third-party", section);
		Assert.Contains("authored", section);
		Assert.Contains("SHA-256", section);
		Assert.Contains("approximation", section);
		Assert.Contains("horticulturist", section);
		Assert.Contains("never presented as authoritative", section);
		Assert.DoesNotContain("http://", section);
		Assert.DoesNotContain("https://", section);
	}

	[Fact]
	public void The_library_never_downloads_anything()
	{
		foreach (string f in PlantsSource.LibraryFiles.Concat(PlantsSource.ShellFiles))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("HttpClient", text);
			Assert.DoesNotContain("WebRequest", text);
			Assert.DoesNotContain("WebClient", text);
			Assert.DoesNotContain("https://", text);
		}
	}

	[Fact]
	public void The_source_blocks_and_the_compiled_table_agree_in_count()
	{
		int rows = PlantLibrary.All.Count;
		Assert.True(rows >= 2832, "species " + rows);
		Assert.Contains("3,500+", PRepo.Read("docs", "PLANTS.md"));
		Assert.True(rows >= 3500, "PLANTS.md says 3,500+ plants but the table has " + rows);
	}
}

[Xunit.Collection("Localization")]
public class NoCountryGuardTests
{
	[Fact]
	public void Plants_code_never_names_a_country_or_a_default_city()
	{
		foreach (string f in PlantsSource.All)
		{
			string text = File.ReadAllText(f);
			foreach (string banned in new string[] { "France", "Boston", "Lambert", "\"IGN\"", "Lyon", "Paris" })
			{
				Assert.False(text.Contains(banned), f + " mentions " + banned);
			}
		}
	}

	[Fact]
	public void Without_a_position_the_site_is_unknown()
	{
		Assert.Null(PlantsSite.Resolve(new PlantsSettings(), double.NaN, double.NaN));
	}
}

[Xunit.Collection("Localization")]
public class VerificationDocGuardTests
{
	[Fact]
	public void Rhino_verification_has_numbered_plain_steps_for_every_command()
	{
		string doc = PRepo.Read("docs", "RHINO_VERIFICATION.md");
		int at = doc.IndexOf("## Plants and gardens", StringComparison.Ordinal);
		Assert.True(at >= 0);
		int end = doc.IndexOf("\n## ", at + 5, StringComparison.Ordinal);
		string section = end < 0 ? doc.Substring(at) : doc.Substring(at, end - at);
		List<int> nums = Regex.Matches(section, @"### PL-(\d+)\.").Cast<Match>().Select((Match m) => int.Parse(m.Groups[1].Value)).ToList();
		Assert.True(nums.Count >= 15);
		Assert.Equal(Enumerable.Range(1, nums.Count), nums);
		foreach (string c in new string[] { "TerrainGarden", "TerrainGardenSchedule" })
		{
			Assert.Contains(c, section);
		}
		Assert.Equal(nums.Count, Regex.Matches(section, @"\*\*Send back:\*\*").Count);
		foreach (string must in new string[] { "Rendered", "Undo", "Esc", "feet", "French", "BlockManager", "Back", "Exit" })
		{
			Assert.Contains(must, section);
		}
	}
}

[Xunit.Collection("Localization")]
public class TraceabilityGateTests
{
	private static List<System.Text.Json.JsonElement> Rows()
	{
		using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(PRepo.Read("docs", "traceability_expansion.json")))
		{
			return doc.RootElement.GetProperty("rows").EnumerateArray().Select((System.Text.Json.JsonElement e) => e.Clone()).Where((System.Text.Json.JsonElement e) => e.GetProperty("id").GetString().StartsWith("FM5-", StringComparison.Ordinal)).ToList();
		}
	}

	[Fact]
	public void Every_plants_row_names_real_tests()
	{
		List<System.Text.Json.JsonElement> rows = Rows();
		Assert.True(rows.Count >= 25);
		Assert.Equal(rows.Count, rows.Select((System.Text.Json.JsonElement r) => r.GetProperty("id").GetString()).Distinct().Count());
		System.Reflection.Assembly asm = typeof(TraceabilityGateTests).Assembly;
		int checkedTests = 0;
		foreach (System.Text.Json.JsonElement r in rows)
		{
			string id = r.GetProperty("id").GetString();
			Assert.Equal("M5-PLANTS", r.GetProperty("module").GetString());
			Assert.True(r.GetProperty("feature").GetString().Length > 20, id);
			System.Text.Json.JsonElement tests = r.GetProperty("tests");
			Assert.True(tests.GetArrayLength() >= 2, id + " names too few tests");
			foreach (System.Text.Json.JsonElement t in tests.EnumerateArray())
			{
				string name = t.GetString();
				int dot = name.LastIndexOf('.');
				Type type = asm.GetType(name.Substring(0, dot));
				Assert.True(type != null, id + ": no test class " + name);
				System.Reflection.MethodInfo m = type.GetMethod(name.Substring(dot + 1));
				Assert.True(m != null, id + ": no test method " + name);
				Assert.True(m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0, id + ": " + name + " is not a test");
				checkedTests++;
			}
		}
		Assert.True(checkedTests >= 150, "tests named: " + checkedTests);
	}

	[Fact]
	public void Every_plants_test_class_is_traced_by_at_least_one_row()
	{
		HashSet<string> used = new HashSet<string>(Rows().SelectMany((System.Text.Json.JsonElement r) => r.GetProperty("tests").EnumerateArray().Select((System.Text.Json.JsonElement t) => t.GetString().Substring(0, t.GetString().LastIndexOf('.')))));
		foreach (Type t in typeof(TraceabilityGateTests).Assembly.GetTypes().Where((Type x) => x.Namespace == "Terra.Tests.Plants" && x.IsPublic && x.GetMethods().Any((System.Reflection.MethodInfo m) => m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0)))
		{
			Assert.True(used.Contains(t.FullName), t.Name + " is not named by any traceability row");
		}
	}

	[Fact]
	public void Every_command_and_every_message_code_is_covered()
	{
		string json = PRepo.Read("docs", "traceability_expansion.json");
		foreach (string c in new string[] { "TerrainGarden", "Message codes E1060", "TerrainGardenSchedule" })
		{
			Assert.Contains(c, json);
		}
		string codes = PRepo.Read("docs", "MESSAGE_CODES.md");
		foreach (PlantsMessages.Template t in PlantsMessages.Templates)
		{
			Assert.Contains(t.Code, codes);
		}
	}
}
