using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Env;
using Terra.Install;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>QC-4 M-2: the offline folder and zip no longer ship the README, manifest and manual pages recovered from the first delivery; they are generated from this version of the product.</summary>
[Collection("Localization")]
public sealed class PackageDocsTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	private static string Version => Regex.Match(Read("Directory.Build.props"), "<Version>([^<]+)</Version>").Groups[1].Value;

	private static string Suffix => Regex.Match(Read("Directory.Build.props"), "<TerraVersionSuffix>([^<]*)</TerraVersionSuffix>").Groups[1].Value;

	/// <summary>What the recovered first delivery said and this version must never say at the package root.</summary>
	private static readonly string[] Stale =
	{
		"IGN only", "working title", "Working title", "Not built or tested for macOS", "The network is used only on request", "no network access unless you use the optional download assistant"
	};

	private static IReadOnlyList<KeyValuePair<string, string>> Generated()
	{
		bool was = Localization.French;
		try
		{
			return global::PackageDocs.Files(Version, Version + Suffix, "https://example.invalid/terrain-builder");
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void ThePackageRootTextsAreGeneratedForThisVersionAndNameNothingStale()
	{
		var files = Generated();
		Assert.Equal(new[] { "README.md", "README.fr.md", "manifest.yml", "manual.en.html", "manual.fr.html" }, files.Select(f => f.Key).ToArray());
		var problems = new List<string>();
		foreach (var f in files)
		{
			Assert.True(f.Value.Length > 500, f.Key + " is nearly empty");
			foreach (string stale in Stale)
			{
				if (f.Value.Contains(stale, StringComparison.Ordinal)) problems.Add(f.Key + " says \"" + stale + "\"");
			}
			if (Version != "1.0.0" && Regex.IsMatch(f.Value, @"(^|[^0-9.])1\.0\.0([^0-9.]|$)")) problems.Add(f.Key + " names the version 1.0.0");
			Assert.Contains(Version, f.Value);
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void TheReadmesAreHonestAboutRhinoMacAndTheNetworkAndCarryTheGeneratedNetworkStatement()
	{
		var files = Generated().ToDictionary(f => f.Key, f => f.Value);
		string en = files["README.md"];
		string fr = files["README.fr.md"];
		Assert.Contains("never been run inside Rhino", en);
		Assert.Contains("jamais été exécutée dans Rhino", fr);
		Assert.Contains("Windows 11 and macOS are both intended", en);
		Assert.Contains("Windows 11 et macOS sont tous deux visés", fr);
		Assert.Contains("START_HERE.md", en);
		Assert.Contains("START_HERE.fr.md", fr);
		// the same statements as the easy guide and the verification file
		Assert.Contains("Windows 11 and macOS are both intended", Read("docs/START_HERE.md"));
		Assert.Contains("for Windows and for Mac", Read("docs/RHINO_VERIFICATION.md"));
		// the network statement is the generated one, in each language, not a sentence typed here
		bool was = Localization.French;
		try
		{
			Assert.Contains(NetworkStatement.Full(false), en);
			Assert.Contains(NetworkStatement.Full(true), fr);
		}
		finally
		{
			Localization.French = was;
		}
		Assert.Contains(NetworkStatement.IgnHost(), en);
		Assert.Contains(NetworkStatement.PlaceSearchHost(), en);
		Assert.Contains(NetworkStatement.LlmHost(), en);
		foreach (string h in NetworkStatement.AllHosts()) Assert.Contains(h, en);
		Assert.Contains("-recovered", Suffix);
		Assert.Contains(Suffix, en);
	}

	[Fact]
	public void TheManualPagesCarryTheChaptersOfThisVersion()
	{
		var files = Generated().ToDictionary(f => f.Key, f => f.Value);
		foreach (string page in new[] { "manual.en.html", "manual.fr.html" })
		{
			string html = files[page];
			foreach (string chapter in new[] { "TerrainProviders", "TerrainSun", "TerrainCity", "TerrainSettings", "TerrainMaterial" })
			{
				Assert.Contains(chapter, html);
			}
			Assert.DoesNotContain("unless you use the optional download assistant", html);
			Assert.Contains("Terrain Builder " + Version, html);
		}
	}

	[Fact]
	public void TheManifestIsTheOneInsideTheYakAndParses()
	{
		string yaml = Generated().First(f => f.Key == "manifest.yml").Value;
		YakManifest parsed = YakManifest.Parse(yaml);
		Assert.Equal(TerrainManifest.PackageName, parsed.Name);
		Assert.Equal(Version, parsed.Version);
		Assert.DoesNotContain("orking title", yaml);
		Assert.Contains("English and French", yaml);
	}

	[Fact]
	public void TheScriptGeneratesTheRootTextsAndChecksThemInsteadOfCopyingTheRecoveredOnes()
	{
		string script = Read("scripts/package.sh");
		Assert.DoesNotContain("\"$R\"/README.md", script);
		Assert.DoesNotContain("manual.en.html \"$R\"", script);
		Assert.DoesNotContain("\"$R\"/manifest.yml", script);
		Assert.Contains("package docs --out \"$OUT\" --version \"$VERSION\"", script);
		Assert.Contains("README.fr.md", script);
		foreach (string stale in new[] { "IGN only", "working title", "Not built or tested for macOS" })
		{
			Assert.Contains(stale, script);
		}
		Assert.Contains("still names the version 1.0.0", script);
		// the easy guide is at the root too, and says nothing stale
		foreach (string g in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(g);
			foreach (string stale in Stale) Assert.DoesNotContain(stale, text);
			Assert.DoesNotMatch(@"(^|[^0-9.])1\.0\.0([^0-9.]|$)", text);
		}
	}

	[Fact]
	public void TheTerraPackageDocsVerbWritesTheFilesAndTheManualVerbShowsTheProductVersion()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-pkgdocs-" + Guid.NewGuid().ToString("N"));
		TextWriter oldOut = Console.Out;
		bool was = Localization.French;
		try
		{
			int code;
			lock (Terra.Tests.FixM.ConsoleGate.Lock)
			{
				oldOut = Console.Out;
				Console.SetOut(new StringWriter());
				try { code = global::Cli.Run(new[] { "package", "docs", "--out", dir }); }
				finally { Console.SetOut(oldOut); }
			}
			Assert.Equal(0, code);
			foreach (string f in new[] { "README.md", "README.fr.md", "manifest.yml", "manual.en.html", "manual.fr.html" })
			{
				Assert.True(File.Exists(Path.Combine(dir, f)), f);
			}
			Assert.Contains("Terrain Builder " + Version, File.ReadAllText(Path.Combine(dir, "manual.en.html")));
			Assert.DoesNotContain("\r\n", File.ReadAllText(Path.Combine(dir, "README.md")));
			string manualOut = Path.Combine(dir, "m.html");
			lock (Terra.Tests.FixM.ConsoleGate.Lock)
			{
				TextWriter keep = Console.Out;
				Console.SetOut(new StringWriter());
				try { Assert.Equal(0, global::Cli.Run(new[] { "manual", "--lang", "en", "--out", manualOut })); }
				finally { Console.SetOut(keep); }
			}
			Assert.Contains("Terrain Builder " + Version, File.ReadAllText(manualOut));
			Assert.DoesNotContain("Terrain Builder 1.0.0", File.ReadAllText(manualOut));
		}
		finally
		{
			Localization.French = was;
			try { Directory.Delete(dir, true); } catch (IOException) { }
		}
	}
}
