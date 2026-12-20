using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-8: the manual's search for chapters of the other Terra libraries used Assembly.LoadFrom on every Terra.*.dll found in the plug-in folder (a stray unsigned file dropped there would have been loaded), while the App Control
/// page said the product loads only its own libraries by name. The manual now loads the libraries that carry chapters by their own names (Assembly.Load of a name), from a fixed list that a test keeps equal to the projects
/// that embed chapters; nothing is loaded by path; and page 6 of APP_CONTROL.md says exactly what the single-file terra.exe does at run time.
/// </summary>
public sealed class AppControlManualTests
{
	[Fact]
	public void NoCodeLoadsAnAssemblyFromAPathAnywhereInTheProduct()
	{
		string root = KTestKit.Root;
		foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "src"), "*.cs", System.IO.SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")))
		{
			string text = System.IO.File.ReadAllText(file);
			Assert.False(text.Contains("Assembly.LoadFrom(") || text.Contains("Assembly.LoadFile(") || text.Contains("Assembly.UnsafeLoadFrom(") || text.Contains("LoadFromAssemblyPath("), file + " loads an assembly from a path");
		}
	}

	[Fact]
	public void TheManualLoadsOnlyTheLibrariesThatEmbedChaptersAndByTheirNames()
	{
		string manual = KTestKit.ReadRepo("src/Terra.Core/Terra.Core/Manual.cs");
		Assert.Contains("ChapterLibraries", manual);
		Assert.DoesNotContain("Directory.GetFiles(dir, \"Terra.*.dll\")", manual);
		Assert.Contains("Assembly.Load(new AssemblyName(", manual);
		var listed = Regex.Match(manual, "ChapterLibraries\\s*=\\s*new\\[\\]\\s*\\{([^}]*)\\}", RegexOptions.CultureInvariant).Groups[1].Value
			.Split(',').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 0).OrderBy(x => x, System.StringComparer.Ordinal).ToList();
		// the projects other than Terra.Core that embed a chapter named Terra.<Module>.Manual.<lang>.md
		var embedding = System.IO.Directory.GetFiles(System.IO.Path.Combine(KTestKit.Root, "src"), "*.csproj", System.IO.SearchOption.AllDirectories)
			.Where(f => Regex.IsMatch(System.IO.File.ReadAllText(f), "LogicalName=\"Terra\\.[A-Za-z0-9]+\\.Manual\\.en\\.md\"", RegexOptions.CultureInvariant) && !f.EndsWith("Terra.Core.csproj", System.StringComparison.Ordinal))
			.Select(f => System.IO.Path.GetFileNameWithoutExtension(f)).OrderBy(x => x, System.StringComparer.Ordinal).ToList();
		Assert.True(embedding.Count >= 3, string.Join(",", embedding));
		Assert.Equal(embedding, listed);
	}

	[Fact]
	public void TheManualStillFindsTheChaptersOfTheOtherLibraries()
	{
		// the chapters of Terra.Intent, Terra.Figures and Terra.Render appear in the English manual (they are embedded resources of those libraries)
		string html = Terra.Core.Manual.BuildHtml("en", "1.0.1");
		foreach (string word in new[] { "Natural-language", "people" })
		{
			Assert.Contains(word, html, System.StringComparison.OrdinalIgnoreCase);
		}
		Assert.True(Terra.Core.Manual.ModuleChapters("en").Count >= 3, "chapters: " + Terra.Core.Manual.ModuleChapters("en").Count);
		Assert.True(Terra.Core.Manual.ModuleChapters("fr").Count >= 3);
	}

	[Fact]
	public void AppControlPageSixSaysWhatTheSingleFileProgramDoesAtRunTime()
	{
		string text = KTestKit.ReadRepo("docs/APP_CONTROL.md");
		int en = text.IndexOf("## 6. Dynamic code, native code", System.StringComparison.Ordinal);
		int fr = text.IndexOf("## 6. Code dynamique", System.StringComparison.Ordinal);
		Assert.True(en > 0 && fr > en);
		string english = text.Substring(en, fr - en);
		string french = text.Substring(fr);
		foreach (string section in new[] { english, french })
		{
			Assert.Contains("terra.exe", section);
			Assert.Contains("EnableCompressionInSingleFile", section);
			Assert.Contains("IncludeNativeLibrariesForSelfExtract", section);
			Assert.Contains("DOTNET_BUNDLE_EXTRACT_BASE_DIR", section);
			Assert.DoesNotContain("loads nothing from memory", section);
		}
		Assert.Contains("extract", english);
		Assert.Contains("not verified on a locked-down Windows", english);
		Assert.Contains("RHINO_VERIFICATION", english);
		Assert.Contains("extrait", french);
		Assert.Contains("pas vérifié sur un Windows verrouillé", french);
		Assert.Contains("no Assembly.LoadFrom", english);   // the sweep of src (AppControlTests) is what keeps that true
	}
}
