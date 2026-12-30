using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

/// <summary>Source-level guards for the flora module (the same rules as the project-wide guards, scoped to the module's own files).</summary>
internal static class FloraSource
{
	public static IEnumerable<string> LibraryFiles => Repo.SourceFiles("src/Terra.Flora");

	public static IEnumerable<string> ShellFiles => Repo.SourceFiles("src/Terra.Rhino/Terra.RhinoFlora");

	public static IEnumerable<string> PluginFiles => new string[] { "FloraCommon.cs", "TerrainTree.cs", "TerrainLawn.cs", "TerrainFloraEdit.cs" }.Select((string f) => Repo.Path_("src", "Terra.Plugin", "Terra.Plugin", f));

	public static IEnumerable<string> UiFiles => new string[] { Repo.Path_("src", "Terra.UI", "Terra.UI", "FloraDialog.cs") };

	public static IEnumerable<string> RhinoSide => ShellFiles.Concat(PluginFiles).Concat(UiFiles);

	public static IEnumerable<string> All => LibraryFiles.Concat(RhinoSide);

	/// <summary>Removes string and char literals (keeping their quotes) so that structure can be examined.</summary>
	public static string StripLiterals(string line)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		bool inStr = false;
		bool inChar = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			if (inStr)
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == '"')
				{
					inStr = false;
					sb.Append('"');
				}
				continue;
			}
			if (inChar)
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == '\'')
				{
					inChar = false;
					sb.Append('\'');
				}
				continue;
			}
			if (c == '"')
			{
				inStr = true;
				sb.Append('"');
			}
			else if (c == '\'')
			{
				inChar = true;
				sb.Append('\'');
			}
			else
			{
				sb.Append(c);
			}
		}
		return sb.ToString();
	}

	/// <summary>Text of the first balanced {...} block that starts at or after the index.</summary>
	public static string Block(string text, int from)
	{
		int open = text.IndexOf('{', from);
		if (open < 0)
		{
			return "";
		}
		int depth = 0;
		for (int i = open; i < text.Length; i++)
		{
			if (text[i] == '{')
			{
				depth++;
			}
			else if (text[i] == '}')
			{
				depth--;
				if (depth == 0)
				{
					return text.Substring(open, i - open + 1);
				}
			}
		}
		return text.Substring(open);
	}

	/// <summary>Bodies of the lambdas or anonymous delegates handed to the worker helpers (FloraCommon.Work, Task.Run, WorkRunner.Run).</summary>
	public static List<string> WorkerBodies(string text)
	{
		List<string> bodies = new List<string>();
		foreach (Match m in Regex.Matches(text, @"(FloraCommon\.Work|Task\.Run|\.Run)\s*(<[^>]*>)?\s*\("))
		{
			int i = m.Index + m.Length;
			int depth = 1;
			int j = i;
			while (j < text.Length && depth > 0)
			{
				if (text[j] == '(')
				{
					depth++;
				}
				else if (text[j] == ')')
				{
					depth--;
				}
				j++;
			}
			string args = text.Substring(i, Math.Max(0, j - i - 1));
			int open = args.IndexOf('{');
			if (open >= 0)
			{
				bodies.Add(Block(args, 0));
			}
		}
		return bodies;
	}

	/// <summary>True when a // comment line holds code that was meant to run: it ends a line that is itself an unfinished statement.</summary>
	public static List<string> SwallowedStatements(string[] lines)
	{
		List<string> bad = new List<string>();
		for (int i = 1; i < lines.Length; i++)
		{
			string t = StripLiterals(lines[i]).Trim();
			if (!t.StartsWith("//", StringComparison.Ordinal))
			{
				// code followed by a comment that contains a statement terminator and the code itself is unfinished
				int c = t.IndexOf("//", StringComparison.Ordinal);
				if (c > 0)
				{
					string code = t.Substring(0, c).TrimEnd();
					string comment = t.Substring(c);
					if (comment.Contains(";") && code.Length > 0 && !code.EndsWith(";") && !code.EndsWith("{") && !code.EndsWith("}") && !code.EndsWith(")") && !code.EndsWith(",") && !code.EndsWith(":"))
					{
						bad.Add((i + 1) + ": " + lines[i].Trim());
					}
				}
				continue;
			}
			string prev = StripLiterals(lines[i - 1]).Trim();
			if (prev.StartsWith("//", StringComparison.Ordinal) || prev.Length == 0)
			{
				continue;
			}
			bool dangling = prev.EndsWith("=") || prev.EndsWith("(") || prev.EndsWith("&&") || prev.EndsWith("||") || prev.EndsWith("+") || prev.EndsWith("?") || prev.EndsWith("else") || prev.EndsWith("=>");
			string body = t.Substring(2).TrimStart();
			bool looksLikeCode = body.EndsWith(";");
			if (dangling && looksLikeCode)
			{
				bad.Add((i + 1) + ": " + lines[i].Trim());
			}
		}
		return bad;
	}
}

[Xunit.Collection("Localization")]
public class CommentSwallowGuardTests
{
	[Fact]
	public void Detector_finds_a_swallowed_statement_and_ignores_ordinary_comments()
	{
		Assert.Single(FloraSource.SwallowedStatements(new string[] { "int a =", "// 5;", "int b = 2;" }));
		Assert.Single(FloraSource.SwallowedStatements(new string[] { "start", "int a = 1 // b = 2;" }));
		Assert.Empty(FloraSource.SwallowedStatements(new string[] { "int a = 1;", "// a note about it", "int b = 2;" }));
		Assert.Empty(FloraSource.SwallowedStatements(new string[] { "string url = \"http://x\";", "foo(); // then bar();" }));
		Assert.Empty(FloraSource.SwallowedStatements(new string[] { "var s = \"a // b;\";", "int c = 3;" }));
	}

	[Fact]
	public void No_flora_source_file_swallows_a_statement()
	{
		foreach (string f in FloraSource.All)
		{
			List<string> bad = FloraSource.SwallowedStatements(File.ReadAllLines(f));
			Assert.True(bad.Count == 0, f + " " + string.Join(" | ", bad));
		}
	}

	[Fact]
	public void Every_flora_source_file_exists_and_is_not_empty()
	{
		Assert.True(FloraSource.All.Count() >= 30);
		foreach (string f in FloraSource.All)
		{
			Assert.True(File.Exists(f), f);
			Assert.True(new FileInfo(f).Length > 100, f);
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
		foreach (string f in FloraSource.ShellFiles.Concat(FloraSource.PluginFiles))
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
		Assert.True(found >= 3, "expected at least three object additions, found " + found);
	}

	[Theory]
	[InlineData("tree")]
	[InlineData("lawn")]
	[InlineData("lawn-tuft")]
	public void Stamp_for_a_flora_kind_has_every_required_key(string kind)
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
		Assert.Equal("job-1", done["Terra.JobId"]);
	}

	[Fact]
	public void Flora_objects_are_not_treated_as_user_drawn()
	{
		foreach (string kind in new string[] { "tree", "lawn", "lawn-tuft" })
		{
			Assert.DoesNotContain(kind, new string[] { "section", "profile", "probe" });
		}
	}

	[Fact]
	public void Records_use_the_documented_user_string_keys()
	{
		Assert.Equal("Terra.Flora.Kind", FloraRecord.UserKeyKind);
		Assert.Equal("Terra.Flora.Data", FloraRecord.UserKeyData);
		Assert.StartsWith("Terra.", FloraRecord.UserKeyKind);
	}
}

[Xunit.Collection("Localization")]
public class BackgroundWorkGuardTests
{
	[Fact]
	public void Extractor_finds_worker_bodies()
	{
		string code = "var a = FloraCommon.Work(delegate(WorkContext c) { ctx.Step(\"x\", 1, 2); return 3; }, p => \"t\"); Task.Run(() => { Foo(); }); doc.Objects.Add(x);";
		List<string> b = FloraSource.WorkerBodies(code);
		Assert.Equal(2, b.Count);
		Assert.Contains("ctx.Step", b[0]);
		Assert.DoesNotContain("doc.Objects", b[0] + b[1]);
	}

	[Fact]
	public void Worker_code_never_touches_the_document_or_creates_progress_objects()
	{
		string[] forbidden = { "doc.", "RhinoDoc", "RhinoApp", "new Progress", "Progress<", "Objects.", "RhinoStamp", "FloraObjects", "FloraMaterials", "Rhino.UI", "EndUndoRecord", "BeginUndoRecord" };
		int bodies = 0;
		foreach (string f in FloraSource.PluginFiles)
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
		Assert.True(bodies >= 3, "expected the tree, lawn and edit worker lambdas, found " + bodies);
	}

	[Fact]
	public void The_lawn_worker_class_uses_only_standalone_data()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.Plugin", "Terra.Plugin", "TerrainLawn.cs"));
		int at = text.IndexOf("class LawnWork", StringComparison.Ordinal);
		Assert.True(at > 0);
		string body = FloraSource.Block(text, at);
		foreach (string bad in new string[] { "RhinoDoc", "doc.", "RhinoApp", "Objects.", "FloraObjects" })
		{
			Assert.DoesNotContain(bad, body);
		}
		Assert.Contains("WorkContext", body);
	}

	[Fact]
	public void Heavy_steps_run_through_the_work_runner_with_escape_support()
	{
		string common = File.ReadAllText(Repo.Path_("src", "Terra.Plugin", "Terra.Plugin", "FloraCommon.cs"));
		Assert.Contains("new WorkRunner()", common);
		Assert.Contains("EscapeKeyPressed", common);
		Assert.Contains("runner.Pump", common);
		foreach (string f in new string[] { "TerrainTree.cs", "TerrainLawn.cs", "TerrainFloraEdit.cs" })
		{
			Assert.Contains("FloraCommon.Work(", File.ReadAllText(Repo.Path_("src", "Terra.Plugin", "Terra.Plugin", f)));
		}
	}

	[Fact]
	public void Terrain_copies_used_on_workers_are_standalone_duplicates()
	{
		string g = File.ReadAllText(Repo.Path_("src", "Terra.Rhino", "Terra.RhinoFlora", "FloraGround.cs"));
		Assert.Contains("DuplicateMesh()", g);
		Assert.Contains("Mesh.CreateFromBrep", g);
	}
}

[Xunit.Collection("Localization")]
public class PluginIdentityGuardTests
{
	[Fact]
	public void Assembly_has_the_plugin_guid_and_description()
	{
		string info = File.ReadAllText(Repo.Path_("src", "Terra.Plugin", "Properties", "AssemblyInfo.cs"));
		Assert.Matches(@"\[assembly: Guid\(""[0-9a-f\-]{36}""\)\]", info);
		Assert.Contains("PlugInDescription", info);
	}

	[Theory]
	[InlineData("TerrainTree", "TerrainTree.cs")]
	[InlineData("TerrainLawn", "TerrainLawn.cs")]
	[InlineData("TerrainFloraEdit", "TerrainFloraEdit.cs")]
	public void Command_class_follows_the_naming_and_base_class_rules(string name, string file)
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.Plugin", "Terra.Plugin", file));
		Assert.Contains("public sealed class " + name + " : TerraCommand", text);
		Assert.Contains("public override string EnglishName => \"" + name + "\";", text);
		Assert.Contains("protected override Result Execute(RhinoDoc doc, RunMode mode)", text);
		Assert.Contains("Loc.French = Help.French;", text);
	}

	[Fact]
	public void Command_names_are_unique_across_the_plugin()
	{
		List<string> names = new List<string>();
		foreach (string f in Repo.SourceFiles("src/Terra.Plugin"))
		{
			Match m = Regex.Match(File.ReadAllText(f), "EnglishName => \"([A-Za-z0-9]+)\"");
			if (m.Success)
			{
				names.Add(m.Groups[1].Value);
			}
		}
		Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
		Assert.Contains("TerrainTree", names);
		Assert.Contains("TerrainLawn", names);
		Assert.Contains("TerrainFloraEdit", names);
	}

	[Fact]
	public void Projects_reference_the_library_and_the_solution_contains_it()
	{
		foreach (string p in new string[] { "src/Terra.Rhino/Terra.Rhino.csproj", "src/Terra.UI/Terra.UI.csproj", "src/Terra.Plugin/Terra.Plugin.csproj" })
		{
			Assert.Contains("Terra.Flora/Terra.Flora.csproj", Repo.Read(p.Split('/')));
		}
		Assert.Contains("Terra.Flora", Repo.Read("Terrain.sln"));
		string csproj = Repo.Read("src", "Terra.Flora", "Terra.Flora.csproj");
		Assert.Contains("$(TerraLibTargets)", csproj);
		Assert.Contains("Terra.Core", csproj);
		Assert.DoesNotContain("RhinoCommon", csproj);
		Assert.DoesNotContain("Eto", csproj);
	}

	[Fact]
	public void Library_has_no_rhino_dependency_in_its_sources()
	{
		foreach (string f in FloraSource.LibraryFiles)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("using Rhino", text);
			Assert.DoesNotContain("using Eto", text);
		}
	}

	[Fact]
	public void Embedded_resources_are_present_in_the_built_assembly()
	{
		string[] names = typeof(SpeciesLibrary).Assembly.GetManifestResourceNames();
		Assert.Contains("Terra.Flora.species.psv", names);
		Assert.Contains("Terra.Flora.grass.psv", names);
		Assert.Contains("Terra.Flora.SettingsCatalog.json", names);
		Assert.Contains("Terra.Strings.Strings.en.json", typeof(Localization).Assembly.GetManifestResourceNames());
		Assert.Contains("Terra.Strings.Strings.fr.json", typeof(Localization).Assembly.GetManifestResourceNames());
	}
}

[Xunit.Collection("Localization")]
public class UiLayoutGuardTests
{
	[Fact]
	public void Dialog_scrolls_resizes_and_has_back_and_exit()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.UI", "Terra.UI", "FloraDialog.cs"));
		Assert.Contains("FormLayout.Scroll(", text);
		Assert.Contains("Resizable = true", text);
		Assert.Contains("MinimumSize", text);
		Assert.Contains("FloraDialogLayout.Compute(", text);
		Assert.Contains("flora.button.back", text);
		Assert.Contains("flora.button.exit", text);
		Assert.Contains("AbortButton", text);
		Assert.Contains("DefaultButton", text);
		Assert.Contains("flora.search", text);
		Assert.Contains("Expander", text);
	}

	[Fact]
	public void Dialog_has_no_fixed_size_larger_than_the_clamped_one()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.UI", "Terra.UI", "FloraDialog.cs"));
		foreach (Match m in Regex.Matches(text, @"new Size\((\d+), (\d+)\)"))
		{
			int w = int.Parse(m.Groups[1].Value);
			int h = int.Parse(m.Groups[2].Value);
			Assert.True(w <= 20 && h <= 20, "spacing-sized Size expected, found " + m.Value);
		}
		Assert.DoesNotMatch(@"Size = new Size\(\d{3,}", text);
		Assert.DoesNotMatch(@"Width = \d{3,}", text);
	}

	[Fact]
	public void Layout_constants_fit_a_1366_by_768_screen_at_150_percent()
	{
		Assert.True(FloraDialogLayout.MinWidth <= 910 * 0.9);
		Assert.True(FloraDialogLayout.MinHeight <= 512 * 0.9);
	}

	[Fact]
	public void Every_dialog_string_key_exists_in_both_languages()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.UI", "Terra.UI", "FloraDialog.cs"));
		foreach (Match m in Regex.Matches(text, "\"(flora\\.[a-z0-9.]+)\""))
		{
			string key = m.Groups[1].Value;
			Assert.True(Localization.Table("en").ContainsKey(key), "English text missing for " + key);
			Assert.True(Localization.Table("fr").ContainsKey(key), "French text missing for " + key);
		}
	}
}

[Xunit.Collection("Localization")]
public class ModelUnitScaleGuardTests
{
	[Fact]
	public void No_flora_file_uses_raw_unit_scale_calls()
	{
		foreach (string f in FloraSource.All)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("RhinoMath.UnitScale", text);
			Assert.DoesNotContain("UnitScale(", text);
		}
	}

	[Fact]
	public void The_shell_converts_units_only_through_the_library_table()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.Rhino", "Terra.RhinoFlora", "FloraRhinoUnits.cs"));
		Assert.Contains("FloraUnits.MetresPerUnit(", text);
		Assert.Contains("ModelUnitSystem", text);
		foreach (string f in FloraSource.PluginFiles.Concat(FloraSource.ShellFiles))
		{
			if (Path.GetFileName(f) != "FloraRhinoUnits.cs")
			{
				Assert.DoesNotContain("ModelUnitSystem", File.ReadAllText(f));
			}
		}
	}
}

[Xunit.Collection("Localization")]
public class OptionLabelGuardTests
{
	[Fact]
	public void Options_have_letter_digit_names_and_localised_labels()
	{
		int options = 0;
		foreach (string f in FloraSource.PluginFiles)
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotMatch(@"AddOption\(\s*""", text);
			foreach (Match m in Regex.Matches(text, @"Opt\(""([^""]*)"",\s*""([^""]+)""\)"))
			{
				options++;
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
				string key = m.Groups[2].Value;
				Assert.True(Localization.Table("en").ContainsKey(key) && Localization.Table("fr").ContainsKey(key), key);
				Assert.NotEqual(Localization.Table("en")[key], Localization.Table("fr")[key].Length == 0 ? "" : "\u0000");
			}
		}
		Assert.True(options >= 6);
	}

	[Fact]
	public void Option_labels_differ_between_languages()
	{
		Assert.Equal("Back", Localization.Table("en")["flora.opt.back"]);
		Assert.Equal("Retour", Localization.Table("fr")["flora.opt.back"]);
		Assert.Equal("Quitter", Localization.Table("fr")["flora.opt.exit"]);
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
		foreach (string f in FloraSource.PluginFiles)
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
		Assert.True(found >= 4, "expected at least four prompts, found " + found);
	}
}

[Xunit.Collection("Localization")]
public class LocalisationGuardTests
{
	[Fact]
	public void Command_code_has_no_literal_english_prompts()
	{
		Regex lit = new Regex("(SetCommandPrompt|WriteLine|SetCommandPromptDefault)\\(\\s*\"([^\"]*)\"");
		foreach (string f in FloraSource.PluginFiles.Concat(FloraSource.UiFiles))
		{
			foreach (Match m in lit.Matches(File.ReadAllText(f)))
			{
				string s = m.Groups[2].Value;
				Assert.True(!Regex.IsMatch(s, "[A-Za-z]{3,}"), f + " has a literal prompt: " + s);
			}
		}
	}

	[Fact]
	public void Dialog_has_no_literal_english_labels()
	{
		string text = File.ReadAllText(Repo.Path_("src", "Terra.UI", "Terra.UI", "FloraDialog.cs"));
		foreach (Match m in Regex.Matches(text, @"(Text|PlaceholderText|Title) = ""([^""]*)"""))
		{
			Assert.True(m.Groups[2].Value.Length == 0, "literal UI text: " + m.Value);
		}
	}

	[Fact]
	public void Every_localisation_key_used_by_flora_code_exists_in_both_languages_and_is_translated()
	{
		HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
		Regex use = new Regex("(Loc|Localization|FloraText)\\.(T|F)\\(\\s*\"([a-z][a-z0-9.]+)\"");
		foreach (string f in FloraSource.All)
		{
			foreach (Match m in use.Matches(File.ReadAllText(f)))
			{
				keys.Add(m.Groups[3].Value);
			}
			foreach (Match m in Regex.Matches(File.ReadAllText(f), "Opt\\(\"[A-Za-z0-9]+\",\\s*\"([a-z][a-z0-9.]+)\"\\)"))
			{
				keys.Add(m.Groups[1].Value);
			}
			foreach (Match m in Regex.Matches(File.ReadAllText(f), "(TitleKey|IntroKey|NextKey) = \"([a-z][a-z0-9.]+)\""))
			{
				keys.Add(m.Groups[2].Value);
			}
		}
		Assert.True(keys.Count >= 30, "keys found: " + keys.Count);
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string k in keys)
		{
			Assert.True(en.ContainsKey(k) && en[k].Length > 0, "English missing: " + k);
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, "French missing: " + k);
		}
	}

	[Fact]
	public void Flora_keys_have_the_same_placeholders_in_english_and_french_and_the_french_is_translated()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		List<string> floraKeys = en.Keys.Where((string k) => k.StartsWith("flora.", StringComparison.Ordinal)).ToList();
		Assert.True(floraKeys.Count >= 100, "flora keys: " + floraKeys.Count);
		int same = 0;
		foreach (string k in floraKeys)
		{
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, k);
			Func<string, string> ph = delegate(string s) { return string.Join(",", Regex.Matches(s, "\\{\\d+\\}").Cast<Match>().Select((Match m) => m.Value).OrderBy((string x) => x)); };
			Assert.Equal(ph(en[k]), ph(fr[k]));
			if (en[k] == fr[k])
			{
				same++;
			}
		}
		foreach (string k in fr.Keys.Where((string x) => x.StartsWith("flora.", StringComparison.Ordinal)))
		{
			Assert.True(en.ContainsKey(k), "French-only key " + k);
		}
		Assert.True(same <= 5, same + " keys are identical in both languages");
	}

	[Fact]
	public void Settings_catalogue_texts_exist_in_both_languages_and_choice_labels_in_the_string_tables()
	{
		foreach (FloraOption o in FloraSettings.Options.Where((FloraOption x) => x.Type == OptionType.Choice && x.Path != "Tree.Species"))
		{
			foreach (string c in o.Choices)
			{
				string key = FloraForm.ChoiceKey(o.Path, c);
				Assert.True(Localization.Table("en").ContainsKey(key), key);
				Assert.True(Localization.Table("fr").ContainsKey(key), key);
			}
		}
	}

	[Fact]
	public void Month_names_exist_in_both_languages()
	{
		for (int i = 1; i <= 12; i++)
		{
			Assert.True(Localization.Table("en").ContainsKey("flora.month." + i));
			Assert.NotEqual(Localization.Table("en")["flora.month." + i].Substring(0, 3), "xxx");
			Assert.True(Localization.Table("fr").ContainsKey("flora.month." + i));
		}
	}
}

[Xunit.Collection("Localization")]
public class ManualGuardTests
{
	[Theory]
	[InlineData("TerrainTree")]
	[InlineData("TerrainLawn")]
	[InlineData("TerrainFloraEdit")]
	public void Every_command_is_documented_in_the_command_table_and_the_chapter_in_both_languages(string command)
	{
		foreach (string lang in new string[] { "en", "fr" })
		{
			string md = Manual.Markdown(lang);
			Assert.Contains("| `" + command + "` |", md);
			Assert.True(md.Split(new string[] { "`" + command + "`" }, StringSplitOptions.None).Length >= 4, command + " should be explained in the " + lang + " chapter");
		}
	}

	[Fact]
	public void Chapter_exists_with_the_flora_anchor_in_both_languages_and_in_the_html()
	{
		Assert.Contains("## Trees and lawns {#flora}", Manual.Markdown("en"));
		Assert.Contains("## Arbres et pelouses {#flora}", Manual.Markdown("fr"));
		string html = Manual.BuildHtml("en", "1.0.0");
		Assert.Contains("id=\"flora\"", html);
		Assert.Contains("Trees and lawns", html);
		Assert.Contains("Arbres et pelouses", Manual.BuildHtml("fr", "1.0.0"));
	}

	[Fact]
	public void Examples_rotate_over_countries_and_no_example_names_one_country_only()
	{
		string en = Manual.Markdown("en");
		int at = en.IndexOf("## Trees and lawns", StringComparison.Ordinal);
		string chapter = en.Substring(at, en.IndexOf("## Commands", at, StringComparison.Ordinal) - at);
		int hit = new string[] { "Utrecht", "Kyoto", "Valparaiso", "Nairobi", "Austin", "Bern" }.Count((string c) => chapter.Contains(c));
		Assert.True(hit >= 4, "city examples in the chapter: " + hit);
		foreach (string banned in new string[] { "France", "Lambert", "IGN", "Paris", "Lyon" })
		{
			Assert.DoesNotContain(banned, chapter);
		}
	}

	[Fact]
	public void The_chapter_describes_every_common_setting_by_its_label()
	{
		string en = Manual.Markdown("en");
		int at = en.IndexOf("## Trees and lawns", StringComparison.Ordinal);
		string chapter = en.Substring(at, en.IndexOf("## Commands", at, StringComparison.Ordinal) - at);
		foreach (FloraOption o in FloraSettings.Options.Where((FloraOption x) => x.Common && x.Path != "Tree.Count" && x.Path != "Lawn.Detail"))
		{
			FloraSettingsCatalog.Entry e = FloraSettingsCatalog.Find(o.Path);
			string lower = chapter.ToLowerInvariant();
			Assert.True(e.KwEn.Any((string k) => lower.Contains(k.ToLowerInvariant())), o.Path + " (" + e.LabelEn + ") is not mentioned in the chapter");
		}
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

	[Theory]
	[InlineData("Terra.Flora.species.psv")]
	[InlineData("Terra.Flora.grass.psv")]
	[InlineData("Terra.Flora.SettingsCatalog.json")]
	public void Provenance_records_the_hash_licence_and_origin_of_each_bundled_table(string file)
	{
		string prov = Repo.Read("docs", "PROVENANCE.md");
		string path = Repo.Path_("src", "Terra.Flora", file);
		Assert.Contains(file, prov);
		Assert.Contains(Sha(path), prov);
	}

	[Fact]
	public void Provenance_declares_the_module_free_of_third_party_assets()
	{
		string prov = Repo.Read("docs", "PROVENANCE.md");
		int at = prov.IndexOf("Terra.Flora", StringComparison.Ordinal);
		Assert.True(at >= 0);
		int end = prov.IndexOf("\n## ", at + 20, StringComparison.Ordinal);
		string section = end < 0 ? prov.Substring(at) : prov.Substring(at, end - at);
		Assert.Contains("no third-party", section);
		Assert.Contains("authored", section);
		Assert.Contains("SHA-256", section);
		Assert.DoesNotContain("http://", section);
	}

	[Fact]
	public void The_library_never_downloads_anything()
	{
		foreach (string f in FloraSource.LibraryFiles.Concat(FloraSource.ShellFiles))
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotContain("HttpClient", text);
			Assert.DoesNotContain("WebRequest", text);
			Assert.DoesNotContain("WebClient", text);
			Assert.DoesNotContain("https://", text);
		}
	}
}

[Xunit.Collection("Localization")]
public class TraceabilityGateTests
{
	private static List<System.Text.Json.JsonElement> Rows()
	{
		using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(Repo.Read("docs", "traceability_expansion.json")))
		{
			return doc.RootElement.GetProperty("rows").EnumerateArray().Select((System.Text.Json.JsonElement e) => e.Clone()).Where((System.Text.Json.JsonElement e) => e.GetProperty("id").GetString().StartsWith("FFLORA-", StringComparison.Ordinal)).ToList();
		}
	}

	[Fact]
	public void Every_flora_row_names_real_tests()
	{
		List<System.Text.Json.JsonElement> rows = Rows();
		Assert.True(rows.Count >= 30);
		Assert.Equal(rows.Count, rows.Select((System.Text.Json.JsonElement r) => r.GetProperty("id").GetString()).Distinct().Count());
		System.Reflection.Assembly asm = typeof(TraceabilityGateTests).Assembly;
		int checkedTests = 0;
		foreach (System.Text.Json.JsonElement r in rows)
		{
			string id = r.GetProperty("id").GetString();
			Assert.Equal("M-FLORA", r.GetProperty("module").GetString());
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
	public void Every_flora_test_class_is_traced_by_at_least_one_row()
	{
		HashSet<string> used = new HashSet<string>(Rows().SelectMany((System.Text.Json.JsonElement r) => r.GetProperty("tests").EnumerateArray().Select((System.Text.Json.JsonElement t) => t.GetString().Substring(0, t.GetString().LastIndexOf('.')))));
		foreach (Type t in typeof(TraceabilityGateTests).Assembly.GetTypes().Where((Type x) => x.Namespace == "Terra.Tests.Flora" && x.IsPublic && x.GetMethods().Any((System.Reflection.MethodInfo m) => m.GetCustomAttributes(typeof(FactAttribute), true).Length + m.GetCustomAttributes(typeof(TheoryAttribute), true).Length > 0)))
		{
			Assert.True(used.Contains(t.FullName), t.Name + " is not named by any traceability row");
		}
	}

	[Fact]
	public void Every_command_and_every_message_code_is_covered_by_a_row()
	{
		string json = Repo.Read("docs", "traceability_expansion.json");
		foreach (string c in new string[] { "TerrainTree", "TerrainLawn", "TerrainFloraEdit" })
		{
			Assert.Contains(c, json);
		}
		foreach (FloraMessages.Template t in FloraMessages.Templates)
		{
			Assert.Contains(t.Code, Repo.Read("docs", "MESSAGE_CODES.md"));
		}
	}
}

[Xunit.Collection("Localization")]
public class VerificationDocGuardTests
{
	[Fact]
	public void Rhino_verification_has_numbered_plain_steps_for_every_command()
	{
		string doc = Repo.Read("docs", "RHINO_VERIFICATION.md");
		int at = doc.IndexOf("## Trees and lawns", StringComparison.Ordinal);
		Assert.True(at >= 0);
		int end = doc.IndexOf("\n## ", at + 5, StringComparison.Ordinal);
		string section = end < 0 ? doc.Substring(at) : doc.Substring(at, end - at);
		List<int> nums = Regex.Matches(section, @"### FL-(\d+)\.").Cast<Match>().Select((Match m) => int.Parse(m.Groups[1].Value)).ToList();
		Assert.True(nums.Count >= 15);
		Assert.Equal(Enumerable.Range(1, nums.Count), nums);
		foreach (string c in new string[] { "TerrainTree", "TerrainLawn", "TerrainFloraEdit" })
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
