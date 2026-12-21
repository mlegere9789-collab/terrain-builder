using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.Rhino;

/// <summary>Structure tests of the Rhino layer that need no Rhino: the sources are read as text.</summary>
public class RhinoLayerStructureTests
{
	private const RegexOptions Opt = RegexOptions.CultureInvariant | RegexOptions.Multiline;

	private static readonly string Root = FindRoot();

	private static string FindRoot()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln"))) d = Path.GetDirectoryName(d);
		return d ?? throw new InvalidOperationException("repository root not found");
	}

	private static string P(string rel) => Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar));

	private static IEnumerable<string> Cs(string dir) => Directory.GetFiles(P(dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)).OrderBy(f => f, StringComparer.Ordinal);

	private static readonly string[] RhinoProjects = { "src/Terra.Plugin", "src/Terra.Rhino", "src/Terra.UI", "src/Terra.Gh" };

	private sealed record ClassInfo(string Name, string Base, bool Sealed, bool Abstract, string File);

	private static List<ClassInfo> Classes()
	{
		List<ClassInfo> list = new List<ClassInfo>();
		foreach (string f in Cs("src/Terra.Plugin"))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(f), @"^\s*(?:public\s+|internal\s+)?(sealed\s+|abstract\s+)?class\s+(\w+)\s*(?:<[^>]*>)?\s*:\s*([\w.]+)", Opt))
			{
				list.Add(new ClassInfo(m.Groups[2].Value, m.Groups[3].Value.Split('.').Last(), m.Groups[1].Value.StartsWith("sealed", StringComparison.Ordinal), m.Groups[1].Value.StartsWith("abstract", StringComparison.Ordinal), Path.GetFileName(f)));
			}
		}
		return list;
	}

	/// <summary>
	/// The commands of the plug-in: every concrete class that derives (through the plug-in's own bases) from a Rhino command and is named Terrain...: Rhino names such a command after its class
	/// unless the class overrides EnglishName, and the overrides are added to the set.
	/// </summary>
	private static (List<ClassInfo> Classes, List<string> Names) Commands()
	{
		List<ClassInfo> all = Classes();
		Dictionary<string, string> baseOf = all.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Base);
		Func<string, string> root = n =>
		{
			HashSet<string> seen = new HashSet<string>();
			while (baseOf.ContainsKey(n) && seen.Add(n)) n = baseOf[n];
			return n;
		};
		List<ClassInfo> commands = all.Where(c => !c.Abstract && c.Name.StartsWith("Terrain", StringComparison.Ordinal) && (root(c.Name) == "Command" || root(c.Name) == "TerrainHistoryCommand")).ToList();
		List<string> names = commands.Select(c => c.Name).ToList();
		foreach (string n in CommandNames()) if (!names.Contains(n)) names.Add(n);
		return (commands, names.OrderBy(n => n, StringComparer.Ordinal).ToList());
	}

	private static List<string> CommandNames() => Directory.GetFiles(P("src/Terra.Plugin/Terra.Plugin"), "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), @"EnglishName\s*=>\s*""(\w+)""", Opt).Cast<Match>().Select(m => m.Groups[1].Value)).ToList();

	[Fact]
	public void TheCommandsOfThePlugin_AreNamedTerrainSomething_AreUnique_AndThereAreSeventyFourOrMore()
	{
		List<string> names = Commands().Names;
		Assert.True(names.Count >= 74, "commands found: " + names.Count);
		Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
		Assert.All(names, n => Assert.Matches("^Terrain([A-Z][A-Za-z0-9]*)?$", n));
		foreach (string must in new[] { "Terrain", "TerrainHelp", "TerrainSettings", "TerrainAudit", "TerrainVerify", "TerrainExport", "TerrainContours", "TerrainSection", "TerrainSelfTest", "TerrainTutorial", "TerrainBuild", "TerrainMaterial", "TerrainSky", "TerrainSun", "TerrainCity", "TerrainRenderImage", "TerrainDo" })
		{
			Assert.Contains(must, names);
		}
		// a command named by its class has the class's name; one that overrides EnglishName names the same thing (a class and its command never drift apart)
		foreach (ClassInfo c in Commands().Classes)
		{
			string text = File.ReadAllText(Directory.GetFiles(P("src/Terra.Plugin"), c.File, SearchOption.AllDirectories).First());
			Match m = Regex.Match(text, @"class\s+" + c.Name + @"\b[\s\S]*?EnglishName\s*=>\s*""(\w+)""", Opt);
			if (m.Success && !Regex.IsMatch(text.Substring(m.Index + 10, m.Value.Length - 10), @"class\s+\w+\s*:")) Assert.Equal(c.Name, m.Groups[1].Value);
		}
	}

	[Fact]
	public void EveryCommandClassIsSealed_AndDerivesFromTheGuardedBase_ThatCatchesALibraryWindowsRefusesToLoad()
	{
		Dictionary<string, string> baseOf = Classes().GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Base);
		foreach (ClassInfo c in Commands().Classes)
		{
			Assert.True(c.Sealed, c.Name + " in " + c.File + " is not sealed");
			// the chain of bases must reach TerraCommand, the base whose RunCommand catches a load failure, before it reaches Rhino's Command
			string n = c.Name;
			bool guarded = false;
			HashSet<string> seen = new HashSet<string>();
			while (baseOf.ContainsKey(n) && seen.Add(n))
			{
				n = baseOf[n];
				if (n == "TerraCommand") guarded = true;
			}
			Assert.True(guarded || n == "TerrainHistoryCommand", c.Name + " does not derive from TerraCommand: a library Windows refuses to load would crash it");
		}
		string guard = File.ReadAllText(P("src/Terra.Plugin/Terra.Plugin/TerraCommand.cs"));
		Assert.Contains("protected sealed override Result RunCommand", guard);
		Assert.Contains("LoadDiagnostic.IsLoadFailure", guard);
	}

	[Fact]
	public void EveryCommandIsNamedInAnOwnerRunVerificationStep_OrTheManual()
	{
		string verification = File.ReadAllText(P("docs/RHINO_VERIFICATION.md"));
		string manual = File.ReadAllText(P("src/Terra.Core/Terra.Manual.Manual.en.md"));
		List<string> orphans = Commands().Names.Where(n => !Regex.IsMatch(verification, @"\b" + n + @"\b") && !Regex.IsMatch(manual, @"\b" + n + @"\b")).ToList();
		Assert.True(orphans.Count == 0, "commands that no owner step and no manual chapter names: " + string.Join(", ", orphans));
		List<string> unchecked_ = Commands().Names.Where(n => !Regex.IsMatch(verification, @"\b" + n + @"\b")).ToList();
		Assert.True(unchecked_.Count == 0, "commands no verification step runs: " + string.Join(", ", unchecked_));
	}

	[Fact]
	public void TheVerificationSteps_NameOnlyCommandsThatExist()
	{
		string verification = File.ReadAllText(P("docs/RHINO_VERIFICATION.md"));
		HashSet<string> commands = new HashSet<string>(Commands().Names, StringComparer.Ordinal);
		// names that are not commands: the product, a temporary folder of the plug-in, and the prefix of the folder of the tree textures
		HashSet<string> notCommands = new HashSet<string>(StringComparer.Ordinal) { "TerrainBuilder", "TerrainFigureTextures", "TerrainFlora" };
		HashSet<string> named = new HashSet<string>(Regex.Matches(verification, @"\bTerrain[A-Z][A-Za-z0-9]*\b", Opt).Cast<Match>().Select(m => m.Value), StringComparer.Ordinal);
		List<string> strangers = named.Where(n => !commands.Contains(n) && !notCommands.Contains(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
		Assert.True(strangers.Count == 0, "the owner is told to run something that is not a command: " + string.Join(", ", strangers));
	}

	[Fact]
	public void TheOwnerRunSteps_AreNumberedWithoutGaps_AndEachSaysWhatToDoAndWhatToSendBack()
	{
		string text = File.ReadAllText(P("docs/RHINO_VERIFICATION.md"));
		List<(int Pos, string Prefix, int N)> heads = Regex.Matches(text, @"^### ([A-Z]{2})-(\d+)\.", Opt).Cast<Match>().Select(m => (m.Index, m.Groups[1].Value, int.Parse(m.Groups[2].Value))).ToList();
		Assert.True(heads.Count >= 257, "steps: " + heads.Count);
		foreach (IGrouping<string, (int Pos, string Prefix, int N)> g in heads.GroupBy(h => h.Prefix))
		{
			// every block of the numbers runs from its own start, none missing, none twice (the one rule, shared with the unit tests)
			global::Terra.Tests.Shared.VerificationStepBlocks.AssertNoHoles(g.Key, g.Select(h => h.N));
		}
		for (int i = 0; i < heads.Count; i++)
		{
			int end = i + 1 < heads.Count ? heads[i + 1].Pos : text.Length;
			string section = text.Substring(heads[i].Pos, end - heads[i].Pos);
			Assert.True(section.Contains("**Do and expect:**"), heads[i].Prefix + "-" + heads[i].N + " has no 'Do and expect'");
			Assert.True(section.Contains("**Send back:**"), heads[i].Prefix + "-" + heads[i].N + " has no 'Send back'");
		}
	}

	[Fact]
	public void RhinoCommon_IsPinnedToOneVersion_InEveryProjectThatUsesIt_AndOnlyThere()
	{
		const string pinned = "8.0.23304.9001";
		foreach (string csproj in Directory.GetFiles(P("src"), "*.csproj", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(csproj);
			string project = Path.GetFileName(Path.GetDirectoryName(csproj));
			MatchCollection refs = Regex.Matches(text, @"<PackageReference\s+Include=""RhinoCommon""\s+Version=""([^""]+)""", Opt);
			bool rhinoLayer = RhinoProjects.Any(p => p.EndsWith(project, StringComparison.Ordinal));
			if (!rhinoLayer || refs.Count == 0)
			{
				Assert.True(refs.Count == 0 || rhinoLayer || project.StartsWith("Terra.Rhino", StringComparison.Ordinal), project + " references RhinoCommon but is not part of the Rhino layer");
			}
			foreach (Match m in refs) Assert.Equal(pinned, m.Groups[1].Value);
		}
		string props = File.ReadAllText(P("Directory.Build.props"));
		Assert.DoesNotContain("PackageReference Include=\"RhinoCommon\"", props, StringComparison.Ordinal);   // the version lives in the four Rhino-layer projects, not in a shared file that every library inherits
	}

	/// <summary>The code of a file without its comments and the text of its string literals: documentation may name RhinoCommon (a library comment explains why a decision is Rhino-free), code may not use it.</summary>
	private static string StripCommentsAndStrings(string text)
	{
		text = Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"@""(?:[^""]|"""")*""", "\"\"", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"""(?:[^""\\\r\n]|\\.)*""", "\"\"", RegexOptions.CultureInvariant);
		return Regex.Replace(text, @"//[^\r\n]*", "", RegexOptions.CultureInvariant);
	}

	[Fact]
	public void TheLibraries_NeverTouchRhino_SoEveryDecisionIsTestableHeadless()
	{
		List<string> offenders = new List<string>();
		foreach (string dir in Directory.GetDirectories(P("src"), "Terra.*"))
		{
			string name = Path.GetFileName(dir);
			if (RhinoProjects.Any(p => p.EndsWith(name, StringComparison.Ordinal)) || name == "Terra.Cli") continue;
			if (name == "Terra.Rhino") continue;
			foreach (string f in Cs("src/" + name))
			{
				string text = StripCommentsAndStrings(File.ReadAllText(f));
				if (Regex.IsMatch(text, @"^\s*using\s+(Rhino|Eto)(\.|;)", Opt) || Regex.IsMatch(text, @"\bRhinoApp\.|\bRhinoDoc\b|\bRhino\.Geometry\.", Opt)) offenders.Add(name + "/" + Path.GetFileName(f));
			}
			string proj = File.ReadAllText(Path.Combine(dir, name + ".csproj"));
			Assert.False(Regex.IsMatch(proj, @"RhinoCommon|Eto\.Forms|Grasshopper"), name + ".csproj references Rhino");
		}
		Assert.True(offenders.Count == 0, "library files that use Rhino: " + string.Join(", ", offenders));
	}

	[Fact]
	public void TheRhinoLayer_ReachesTheLibrariesOnlyThroughProjectReferences_AndEveryRhinoProjectBuildsForBothRhinoRuntimes()
	{
		foreach (string name in new[] { "Terra.Plugin", "Terra.Rhino", "Terra.UI", "Terra.Gh" })
		{
			string proj = File.ReadAllText(P("src/" + name + "/" + name + ".csproj"));
			Assert.Contains("RhinoCommon", proj);
			Assert.Contains("$(TerraLibTargets)", proj);   // the same two targets as the libraries: the .NET 7/8 runtime and .NET Framework 4.8 of Rhino 8
		}
		string props = File.ReadAllText(P("Directory.Build.props"));
		Match m = Regex.Match(props, @"<TerraLibTargets[^>]*>([^<]+)</TerraLibTargets>", Opt);
		Assert.True(m.Success, "Directory.Build.props defines TerraLibTargets");
		Assert.Contains("net7.0", m.Groups[1].Value);
		Assert.Contains("net48", m.Groups[1].Value);
	}

	[Fact]
	public void ThePlugin_HasOnePlugInClass_WithAGuid_AndTheAssemblyIsNamedForRhino()
	{
		string plugin = File.ReadAllText(P("src/Terra.Plugin/Terra.Plugin/TerraPlugin.cs"));
		Assert.Single(Regex.Matches(plugin, @"class\s+TerraPlugin\s*:\s*PlugIn", Opt).Cast<Match>());
		Assert.Matches(@"\[Guid\(""[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}""\)\]", Regex.Match(plugin, @"\[Guid\([^\]]+\]", Opt).Value);
		string proj = File.ReadAllText(P("src/Terra.Plugin/Terra.Plugin.csproj"));
		Assert.Contains("<AssemblyName>TerrainBuilder</AssemblyName>", proj);
		Assert.Contains("RhinoCommon\" Version=\"8.0.23304.9001\"", proj);
	}

	[Fact]
	public void TheRhinoLayerFiles_AreAccountedFor_WithTheirSize_SoAGrowingUntestedShellIsSeen()
	{
		// the Rhino layer is compile-only on the build machine: its size is the amount of code that only the owner-run steps exercise
		Dictionary<string, (int Files, int Lines)> sizes = new Dictionary<string, (int, int)>();
		foreach (string project in RhinoProjects.Concat(new[] { "src/Terra.Rhino" }).Distinct())
		{
			string[] files = Cs(project).ToArray();
			sizes[project] = (files.Length, files.Sum(f => File.ReadAllLines(f).Length));
		}
		string doc = File.ReadAllText(P("docs/RHINO_TESTS.md"));
		Assert.True(sizes["src/Terra.Plugin"].Files >= 90, "plug-in files " + sizes["src/Terra.Plugin"].Files);
		Assert.Contains("Terra.Plugin", doc);
		Assert.Contains("compile-only", doc);
		// the document states the size to the nearest thousand lines of the whole layer: it must be re-stated when the layer doubles
		int total = sizes.Values.Sum(v => v.Lines);
		Assert.True(total < 200000, "the Rhino layer has " + total + " lines");
	}

	[Fact]
	public void TheDocument_ThatExplainsWhyThereAreNoTestsInsideRhino_ExistsAndSaysWhatCoversTheirPlace()
	{
		string doc = File.ReadAllText(P("docs/RHINO_TESTS.md"));
		Assert.Contains("Rhino.Testing", doc);
		Assert.Contains("RHINO_VERIFICATION.md", doc);
		Assert.Contains("257", doc);
		foreach (string what in new[] { "IsSolid", "volume", "save and reopen", "export", "compatibility matrix" }) Assert.Contains(what, doc, StringComparison.OrdinalIgnoreCase);
	}
}
