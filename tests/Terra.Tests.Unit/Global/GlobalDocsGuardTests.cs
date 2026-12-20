using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Env;
using Terra.Install;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// Plug-in identity, user interface layout, manual and verification coverage of every command, notices of every provider and package consistency, applied to the whole of src/ and docs/.
/// </summary>
[Collection("Localization")]
public class GlobalDocsGuardTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant;

	// ------------------------------------------------------------------------------------------------ commands

	internal sealed class CommandInfo
	{
		public string Class = "";
		public string BaseClass = "";
		public string EnglishName = "";
		public string File = "";
		public bool Sealed;
	}

	private static readonly Regex ClassDecl = new Regex(@"(?<mods>(?:\b(?:public|internal|sealed|abstract|static|partial)\s+)*)class\s+(?<name>\w+)\s*:\s*(?<base>[\w\.]+)", Opt);

	/// <summary>The commands of src/: concrete classes that derive from TerraCommand, with their English name.</summary>
	internal static List<CommandInfo> Commands()
	{
		List<CommandInfo> list = new List<CommandInfo>();
		foreach (SrcFile f in Repo.Src)
		{
			string lit = f.Text.Literal;
			string code = f.Text.Code;
			MatchCollection ms = ClassDecl.Matches(code);
			for (int i = 0; i < ms.Count; i++)
			{
				Match m = ms[i];
				string b = m.Groups["base"].Value;
				if (b != "TerraCommand" && b != "Command" && !b.EndsWith("CommandBase", StringComparison.Ordinal))
				{
					continue;
				}
				int end = i + 1 < ms.Count ? ms[i + 1].Index : code.Length;
				string body = lit.Substring(m.Index, end - m.Index);
				Match e = Regex.Match(body, @"EnglishName\b[^;]{0,80}?""(?<n>\w+)""", Opt);
				list.Add(new CommandInfo { Class = m.Groups["name"].Value, BaseClass = b, EnglishName = e.Success ? e.Groups["n"].Value : "", File = f.Rel, Sealed = m.Groups["mods"].Value.Contains("sealed") });
			}
		}
		return list;
	}

	private static List<CommandInfo> UserCommands() => Commands().Where(c => c.EnglishName.Length > 0).ToList();

	[Fact]
	public void PluginAssemblyIdentity_TheAssemblyAndThePlugInShareOneGuidAndEveryCommandIsRegisteredByItsEnglishName()
	{
		string info = Repo.Read("src/Terra.Plugin/Properties/AssemblyInfo.cs");
		Match ag = Regex.Match(info, @"\[assembly:\s*Guid\(""([0-9a-f-]{36})""\)\]", Opt);
		Assert.True(ag.Success, "no assembly Guid");
		string plugin = Repo.Read("src/Terra.Plugin/Terra.Plugin/TerraPlugin.cs");
		Match pg = Regex.Match(plugin, @"\[Guid\(""([0-9a-f-]{36})""\)\]\s*public sealed class TerraPlugin\s*:\s*PlugIn", Opt);
		Assert.True(pg.Success, "TerraPlugin has no [Guid] or is not a PlugIn");
		Assert.Equal(ag.Groups[1].Value, pg.Groups[1].Value);
		Assert.True(Guid.TryParse(ag.Groups[1].Value, out Guid g) && g != Guid.Empty);
		Assert.Contains("[assembly: PlugInDescription(", info);
		// every Guid attribute of the repository is unique, except the assembly/plug-in pair above
		List<string> guids = Repo.Src.SelectMany(f => Regex.Matches(f.Text.Literal, @"\[(?:assembly:\s*)?Guid\(""([0-9a-fA-F-]{36})""\)\]", Opt).Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant())).ToList();
		var dups = guids.GroupBy(x => x).Where(x => x.Count() > 1 && x.Key != ag.Groups[1].Value.ToLowerInvariant()).Select(x => x.Key).ToList();
		Assert.True(dups.Count == 0, "duplicate Guid attributes: " + string.Join(", ", dups));
		Assert.Contains("<AssemblyName>TerrainBuilder</AssemblyName>", Repo.Read("src/Terra.Plugin/Terra.Plugin.csproj"));

		List<CommandInfo> cmds = UserCommands();
		Assert.True(cmds.Count >= 70, "commands: " + cmds.Count);
		foreach (CommandInfo c in cmds)
		{
			Assert.True(c.BaseClass == "TerraCommand" || c.BaseClass.EndsWith("CommandBase", StringComparison.Ordinal), c.Class + " does not derive from TerraCommand or a module command base (its guard and cancellation handling)");
			Assert.True(c.Sealed, c.Class + " is not sealed");
			Assert.Equal(c.Class, c.EnglishName);
			Assert.Matches("^Terrain[A-Z][A-Za-z]+$|^Terrain$", c.EnglishName);
			Assert.StartsWith("src/Terra.Plugin/", c.File);
		}
		Assert.Equal(cmds.Count, cmds.Select(c => c.EnglishName.ToLowerInvariant()).Distinct().Count());
		// the only Command that is not a typed command is the history replay base class
		Assert.All(Commands().Where(c => c.EnglishName.Length == 0), c => Assert.True(c.Class == "TerrainHistoryCommand" || c.Class == "TerraCommand" || c.Class.EndsWith("CommandBase", StringComparison.Ordinal), "a command without an English name: " + c.Class));
	}

	[Fact]
	public void PluginAssemblyIdentity_DetectorFindsABadCommand()
	{
		string bad = "public class Foo : Command\n{\n\tpublic override string EnglishName => \"foo\";\n}\n";
		Lexed lx = Lexer.Lex(bad);
		Match m = ClassDecl.Match(lx.Code);
		Assert.True(m.Success);
		Assert.False(m.Groups["mods"].Value.Contains("sealed"));
		Assert.Equal("Command", m.Groups["base"].Value);
		Assert.False(Regex.IsMatch("foo", "^Terrain[A-Z][A-Za-z]+$", Opt));
	}

	// ------------------------------------------------------------------------------------------------ manual

	private static string ManualLines(string lang)
	{
		return string.Join("\n", Manual.Markdown(lang).Split('\n').Where(l => l.StartsWith("|", StringComparison.Ordinal) || l.StartsWith("#", StringComparison.Ordinal)));
	}

	/// <summary>Command names of one language's manual that appear in a table row or a heading in backticks.</summary>
	internal static HashSet<string> DocumentedCommands(string lines)
	{
		return new HashSet<string>(Regex.Matches(lines, @"`(Terrain\w*)`", Opt).Cast<Match>().Select(m => m.Groups[1].Value));
	}

	[Fact]
	public void Manual_EveryCommandHasARowOrHeadingInTheEnglishAndTheFrenchManual()
	{
		HashSet<string> en = DocumentedCommands(ManualLines("en"));
		HashSet<string> fr = DocumentedCommands(ManualLines("fr"));
		List<string> problems = new List<string>();
		foreach (CommandInfo c in UserCommands())
		{
			if (!en.Contains(c.EnglishName))
			{
				problems.Add(c.EnglishName + " has no row or heading in the English manual");
			}
			if (!fr.Contains(c.EnglishName))
			{
				problems.Add(c.EnglishName + " has no row or heading in the French manual");
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
		Assert.Empty(en.Except(fr).Where(n => UserCommands().Any(c => c.EnglishName == n)));
	}

	[Fact]
	public void Manual_BothLanguagesHaveTheSameChaptersAndEveryTopicPointsAtOne()
	{
		string en = Manual.Markdown("en");
		string fr = Manual.Markdown("fr");
		HashSet<string> ea = new HashSet<string>(Regex.Matches(en, @"\{#([a-z0-9-]+)\}", Opt).Cast<Match>().Select(m => m.Groups[1].Value));
		HashSet<string> fa = new HashSet<string>(Regex.Matches(fr, @"\{#([a-z0-9-]+)\}", Opt).Cast<Match>().Select(m => m.Groups[1].Value));
		Assert.True(ea.Count > 50, "anchors: " + ea.Count);
		Assert.Empty(ea.Except(fa));
		Assert.Empty(fa.Except(ea));
		foreach (var kv in Manual.Topics)
		{
			Assert.True(ea.Contains(kv.Value), kv.Key + " points at the chapter '" + kv.Value + "' that the manual does not have");
		}
		foreach (CommandInfo c in UserCommands().Where(c => Manual.Topics.ContainsKey(c.EnglishName)))
		{
			Assert.Contains(c.EnglishName, ManualLines("en"));
		}
	}

	[Fact]
	public void Manual_DetectorFindsAMissingRow()
	{
		string table = "| Command | Purpose |\n|---|---|\n| `TerrainOne` | a |\n### `TerrainTwo` {#two}\n";
		HashSet<string> d = DocumentedCommands(table);
		Assert.Contains("TerrainOne", d);
		Assert.Contains("TerrainTwo", d);
		Assert.DoesNotContain("TerrainThree", d);
	}

	// ------------------------------------------------------------------------------------------------ Rhino verification

	private static readonly Regex StepHeading = new Regex(@"^(?:### |\*\*)[A-Z]{2}-\d+\. ", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	/// <summary>The text of every numbered step of the document (a "### XX-n. Title" heading and what follows it up to the next heading).</summary>
	internal static List<string> StepBlocks(string doc)
	{
		List<string> blocks = new List<string>();
		MatchCollection ms = StepHeading.Matches(doc);
		for (int i = 0; i < ms.Count; i++)
		{
			int end = i + 1 < ms.Count ? ms[i + 1].Index : doc.Length;
			string block = doc.Substring(ms[i].Index, end - ms[i].Index);
			int section = block.IndexOf("\n## ", StringComparison.Ordinal);
			blocks.Add(section >= 0 ? block.Substring(0, section) : block);
		}
		return blocks;
	}

	internal static List<string> CommandsWithoutAStep(IEnumerable<string> commands, string doc)
	{
		List<string> steps = StepBlocks(doc);
		return commands.Where(c => !steps.Any(b => Regex.IsMatch(b, @"\b" + Regex.Escape(c) + @"\b", Opt))).ToList();
	}

	[Fact]
	public void RhinoVerification_EveryCommandHasANumberedStepOfAPlainLanguageDocument()
	{
		List<string> missing = CommandsWithoutAStep(UserCommands().Select(c => c.EnglishName), Repo.Read("docs/RHINO_VERIFICATION.md"));
		Assert.True(missing.Count == 0, "commands with no step in docs/RHINO_VERIFICATION.md: " + string.Join(", ", missing));
	}

	[Fact]
	public void RhinoVerification_DetectorFindsACommandWithoutAStep()
	{
		string doc = "# Title\n\nProse about TerrainBeta that is not a step.\n\n### CO-1. First\n\n**Do and expect:** Run `TerrainAlpha` and look.\n\n**Send back:** a line.\n\n## Next section\n\nMore prose about TerrainGamma.\n";
		Assert.Equal(new[] { "TerrainBeta", "TerrainGamma" }, CommandsWithoutAStep(new[] { "TerrainAlpha", "TerrainBeta", "TerrainGamma" }, doc).ToArray());
	}

	// ------------------------------------------------------------------------------------------------ notices

	private static string Flat(string s) => Regex.Replace(s ?? "", @"\s+", " ").Replace("|", "\\|").Trim();

	[Fact]
	public void ProviderNotices_ListEveryProviderOfBothRegistriesWithTheCreditOfItsRecord()
	{
		string doc = Repo.Read("docs/PROVIDER-NOTICES.md");
		List<string> problems = new List<string>();
		Assert.True(ProviderRegistry.All.Count >= 90);
		foreach (Provider p in ProviderRegistry.All)
		{
			string row = doc.Split('\n').FirstOrDefault(l => l.StartsWith("| " + p.Id + " |", StringComparison.Ordinal));
			if (row == null)
			{
				problems.Add("no row for the provider " + p.Id);
				continue;
			}
			if (!row.Contains(Flat(p.Credit)))
			{
				problems.Add(p.Id + ": the credit of the record is not in its row");
			}
			if (!row.Contains(Flat(p.Licence)))
			{
				problems.Add(p.Id + ": the licence of the record is not in its row");
			}
			Assert.True(p.Credit.Length > 10 && p.Licence.Length > 3, p.Id + " has no credit or licence");
		}
		foreach (EnvProvider p in EnvProviderRegistry.Builtin)
		{
			string row = doc.Split('\n').FirstOrDefault(l => l.StartsWith("| " + p.Id + " |", StringComparison.Ordinal));
			if (row == null)
			{
				problems.Add("no row for the service " + p.Id);
				continue;
			}
			if (!row.Contains(Flat(p.Credit)) || !row.Contains(Flat(p.Licence)))
			{
				problems.Add(p.Id + ": credit or licence of the record is not in its row");
			}
		}
		Assert.True(problems.Count == 0, problems.Count + " problem(s):\n" + string.Join("\n", problems.Take(40)) + "\n(run scripts/gen_provider_notices.py)");
		Assert.Contains("PROVIDER-NOTICES.md", Repo.Read("docs/THIRD-PARTY-NOTICES.md"));
	}

	[Fact]
	public void ProviderNotices_DetectorFindsAProviderWithoutARowOrWithAnotherCredit()
	{
		string doc = "| Id | Name |\n|---|---|\n| p-one | One | DE | CC BY 4.0 | Credit one | https://x |\n";
		string row = doc.Split('\n').FirstOrDefault(l => l.StartsWith("| p-one |", StringComparison.Ordinal));
		Assert.NotNull(row);
		Assert.Contains(Flat("Credit one"), row);
		Assert.DoesNotContain(Flat("Credit two"), row);
		Assert.Null(doc.Split('\n').FirstOrDefault(l => l.StartsWith("| p-two |", StringComparison.Ordinal)));
		Assert.Equal("a \\| b c", Flat("a | b\n  c"));
	}

	[Fact]
	public void Notices_EveryBundledDataFileIsRecordedWithItsOriginAndLicence()
	{
		HashSet<string> docs = new HashSet<string>();
		StringBuilder all = new StringBuilder();
		foreach (string f in Directory.GetFiles(Repo.Full("docs"), "*.md", SearchOption.AllDirectories))
		{
			if (!f.Contains("/plan/"))
			{
				all.Append(File.ReadAllText(f, Encoding.UTF8)).Append('\n');
			}
		}
		string text = all.ToString();
		List<string> problems = new List<string>();
		foreach (string csproj in Directory.GetFiles(Repo.Full("src"), "*.csproj", SearchOption.AllDirectories))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(csproj), @"<EmbeddedResource Include=""([^""]+)""", Opt))
			{
				string file = Path.GetFileName(m.Groups[1].Value.Replace('\\', '/'));
				if (file.EndsWith(".md", StringComparison.Ordinal) || file.StartsWith("Terra.Strings.", StringComparison.Ordinal) || file.EndsWith("SettingsCatalog.json", StringComparison.Ordinal))
				{
					continue;
				}
				string stem = file.StartsWith("Terra.", StringComparison.Ordinal) ? file.Substring(file.IndexOf('.', 6) + 1) : file;
				if (!text.Contains(file) && !text.Contains(stem))
				{
					problems.Add(Path.GetFileName(csproj) + " embeds " + file + " and no document records it");
				}
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	// ------------------------------------------------------------------------------------------------ package

	private static string PropsVersion() => Regex.Match(Repo.Read("Directory.Build.props"), @"<Version>([^<]+)</Version>", Opt).Groups[1].Value;

	[Fact]
	public void YakManifest_TheManifestAndTheBuildScriptAgreeWithTheProductVersion()
	{
		string version = PropsVersion();
		Assert.Matches(YakManifest.VersionPattern, version);
		YakManifest m = TerrainManifest.For(version);
		Assert.Empty(m.Validate(false).Where(x => x.Error));
		Assert.Matches(YakManifest.NamePattern, m.Name);
		Assert.Equal("terrain-builder", m.Name);
		YakManifest round = YakManifest.Parse(m.ToYaml());
		Assert.Equal(m.Name, round.Name);
		Assert.Equal(m.Version, round.Version);
		Assert.Equal(m.Description, round.Description);
		string script = Repo.Read("scripts/package.sh");
		// the script takes the version from Directory.Build.props and builds all the files that leave the machine, then checks them
		Assert.Contains("<Version>", script);
		Assert.Contains("--version \"$VERSION\"", script);
		Assert.Contains("terrain-builder-$VERSION-rh8_0-any.yak", script);
		Assert.Contains("terrain-builder-$VERSION.rhi", script);
		Assert.Contains("-offline.zip", script);
		Assert.Contains("SHA256SUMS", script);
		Assert.Contains("package check", script);
		Assert.Contains("packcheck", script);
		Assert.Contains("package install", script);
		Assert.Contains("TerraVersionSuffix", script);
		// the placeholder address is announced until the owner names the project page: a warning when building, an error when publishing
		Assert.Contains(m.Validate(true), x => x.Text.Contains(YakManifest.PlaceholderHost));
	}

	[Fact]
	public void RhiPackage_YakAndRhiBuiltFromOneLayoutPassTheCheckerAndAgree()
	{
		string root = Path.Combine(Path.GetTempPath(), "terra-pkgguard-" + Guid.NewGuid().ToString("N"));
		try
		{
			string build = Path.Combine(root, "build");
			foreach (string rt in new[] { "net48", "net7.0", "net8.0" })
			{
				Directory.CreateDirectory(Path.Combine(build, rt));
				File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), Enumerable.Range(0, 80).Select(i => (byte)(i < 2 ? (i == 0 ? 0x4D : 0x5A) : i)).ToArray());
				File.WriteAllBytes(Path.Combine(build, rt, "Terra.Core.dll"), new byte[] { 0x4D, 0x5A, 9, 9 });
			}
			string icon = Path.Combine(root, "icon.png");
			File.WriteAllBytes(icon, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
			PackageSpec spec = new PackageSpec { Manifest = TerrainManifest.For(PropsVersion(), "https://example.org/terrain-builder"), BuildDir = build, IconFile = icon };
			spec.Extras["README.md"] = Path.Combine(root, "icon.png");
			spec.Extras["LICENSE"] = Path.Combine(root, "icon.png");
			string yak = Path.Combine(root, PackageBuilder.YakFileName(spec));
			PackageBuilder.Write(spec, yak);
			PackageSpec rhiSpec = new PackageSpec { Manifest = spec.Manifest, BuildDir = build, IconFile = icon };
			rhiSpec.Extras["LICENSE"] = Path.Combine(root, "icon.png");
			string rhi = Path.Combine(root, PackageBuilder.RhiFileName(rhiSpec));
			PackageBuilder.Write(rhiSpec, rhi);
			PackageReport ry = PackageChecker.Check(yak);
			PackageReport rr = PackageChecker.Check(rhi);
			Assert.True(ry.Ok, string.Join("\n", ry.Findings.Where(f => f.Error).Select(f => f.Code + " " + f.Text)));
			Assert.True(rr.Ok, string.Join("\n", rr.Findings.Where(f => f.Error).Select(f => f.Code + " " + f.Text)));
			Assert.StartsWith("terrain-builder-" + PropsVersion() + "-", Path.GetFileName(yak));
			Assert.Equal("terrain-builder-" + PropsVersion() + ".rhi", Path.GetFileName(rhi));
			// the same bytes twice: the package is deterministic
			string again = Path.Combine(root, "again.yak");
			PackageBuilder.Write(spec, again);
			Assert.Equal(File.ReadAllBytes(yak), File.ReadAllBytes(again));
			// a layout without a required runtime folder is refused before anything is written
			Directory.Delete(Path.Combine(build, "net7.0"), true);
			Assert.Throws<DirectoryNotFoundException>(() => PackageBuilder.Write(spec, Path.Combine(root, "broken.yak")));
		}
		finally
		{
			if (Directory.Exists(root))
			{
				Directory.Delete(root, true);
			}
		}
	}

	// ------------------------------------------------------------------------------------------------ dialogs

	/// <summary>Small confirmation cards that size themselves to a short, bounded content and have only the one way out; every other dialog must scroll, resize and fit a small screen.</summary>
	private static readonly string[] CompactCards = { "ResultDialog.cs" };

	private static readonly Regex DialogClass = new Regex(@"class\s+\w+\s*:\s*(?:Eto\.Forms\.)?(?:Dialog|Form)\b", Opt);

	internal static List<string> DialogViolations(string fileName, string code, bool compact, string literal = null)
	{
		List<string> found = new List<string>();
		if (!DialogClass.IsMatch(code))
		{
			return found;
		}
		// a way out: Esc closes it (AbortButton), or an Exit / Close / Cancel button is built (the dialogs that ask "really exit?" leave Esc alone on purpose)
		bool abort = Regex.IsMatch(code, @"\bAbortButton\s*=\s*(?!null\b)[A-Za-z_(]", Opt);
		bool exitButton = Regex.IsMatch(literal ?? code, @"Loc\.T\(""[^""]*\b(exit|close|cancel|done)\b[^""]*""\)", Opt);
		if (!abort && !exitButton)
		{
			found.Add("no way out: neither AbortButton nor an Exit / Close button");
		}
		foreach (Match m in Regex.Matches(code, @"\b(?:new\s+Size|Size\s*=\s*new\s+Size)\s*\(\s*(\d+)\s*,\s*(\d+)\s*\)", Opt))
		{
			int w = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
			int h = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
			// 1366 x 768 at 150 % is 910 x 512 device-independent pixels
			if (w > 910 || h > 512)
			{
				found.Add("a fixed size of " + w + " x " + h + " does not fit 1366 x 768 at 150 %");
			}
		}
		foreach (Match m in Regex.Matches(code, @"\b(?:Width|Height)\s*=\s*(\d{3,})\b", Opt))
		{
			if (int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) > 512)
			{
				found.Add("a fixed " + m.Value + " is larger than the small-screen budget");
			}
		}
		if (compact)
		{
			return found;
		}
		if (!Regex.IsMatch(code, @"\bResizable\s*=\s*true", Opt))
		{
			found.Add("the window is not resizable");
		}
		foreach (Match rf in Regex.Matches(code, @"\bResizable\s*=\s*false", Opt))
		{
			// only the dialog itself counts: a small prompt built inside it (((Window)obj).Resizable = false) is another window
			string before = code.Substring(Math.Max(0, rf.Index - 24), Math.Min(24, rf.Index));
			if (before.Contains("this).") || Regex.IsMatch(before, @"(^|[;{}]\s*)$", Opt))
			{
				found.Add("a window that cannot be resized");
			}
		}
		if (!Regex.IsMatch(code, @"FormLayout\s*\.\s*Scroll\s*\(|new\s+Scrollable\b", Opt))
		{
			found.Add("the content does not scroll");
		}
		if (!Regex.IsMatch(code, @"WindowPlacement\s*\.\s*Compute\s*\(|Layout\s*\.\s*Compute\s*\(|DialogModel\s*\.\s*WindowSize\s*\(|Screen\s*\.\s*PrimaryScreen", Opt))
		{
			found.Add("the size is not clamped to the screen");
		}
		return found;
	}

	[Fact]
	public void UiLayout_EveryDialogScrollsResizesHasAWayOutAndFitsA1366x768ScreenAt150Percent()
	{
		List<string> problems = new List<string>();
		int dialogs = 0;
		foreach (SrcFile f in Repo.Project("Terra.UI"))
		{
			if (!DialogClass.IsMatch(f.Text.Code))
			{
				continue;
			}
			dialogs++;
			foreach (string p in DialogViolations(f.Name, f.Text.Code, CompactCards.Contains(f.Name), f.Text.Literal))
			{
				problems.Add(f.Rel + ": " + p);
			}
		}
		Assert.True(dialogs >= 12, "dialogs found: " + dialogs);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, WindowPlacement.MinWidth, WindowPlacement.MinHeight, WindowPlacement.DefaultWidth, WindowPlacement.DefaultHeight);
		Assert.True(r.Width <= 1366 / 1.5 && r.Height <= 768 / 1.5 && r.MinWidth <= r.Width && r.MinHeight <= r.Height);
	}

	[Fact]
	public void UiLayout_DetectorFindsABadDialog()
	{
		string bad = "public sealed class D : Dialog<bool>\n{\n\tpublic D()\n\t{\n\t\tResizable = false;\n\t\tSize = new Size(1200, 700);\n\t\tAbortButton = null;\n\t}\n}\n";
		List<string> v = DialogViolations("D.cs", Lexer.Lex(bad).Code, false);
		Assert.Contains(v, p => p.Contains("no way out"));
		Assert.Contains(v, p => p.Contains("1200 x 700"));
		Assert.Contains(v, p => p.Contains("not resizable"));
		Assert.Contains(v, p => p.Contains("does not scroll"));
		Assert.Contains(v, p => p.Contains("not clamped"));
		string good = "public sealed class D : Dialog<bool>\n{\n\tpublic D()\n\t{\n\t\tResizable = true;\n\t\tvar r = WindowPlacement.Compute(null, 0, 0, w, h);\n\t\tContent = FormLayout.Scroll(x);\n\t\tAbortButton = exit;\n\t}\n}\n";
		Assert.Empty(DialogViolations("D.cs", Lexer.Lex(good).Code, false));
	}
}
