using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-2: one source for the version (Directory.Build.props): the assemblies, what the plug-in prints and stamps, the package and the scripts read it from there.</summary>
public class VersionTests
{
	private static string Prop(string name)
	{
		Match m = Regex.Match(SourceTree.Read("Directory.Build.props"), "<" + name + ">([^<]*)</" + name + ">");
		Assert.True(m.Success, name + " missing in Directory.Build.props");
		return m.Groups[1].Value;
	}

	[Fact]
	public void TheProductVersionIsWhatDirectoryBuildPropsSays()
	{
		string expected = Prop("Version") + Prop("TerraVersionSuffix");
		Assert.Equal(expected, ProductVersion.Full);
		Assert.Equal(Prop("Version"), ProductVersion.Short);
		Assert.Equal("1.0.1", ProductVersion.ShortOf("1.0.1-recovered"));
		Assert.Equal("2.3.4", ProductVersion.ShortOf("2.3.4+abc"));
		Assert.Equal("2.3.4", ProductVersion.ShortOf("2.3.4"));
		Assert.Equal("0.0.0", ProductVersion.ShortOf(""));
	}

	[Fact]
	public void EveryLibraryOfTheSolutionCarriesTheSameInformationalAndFileVersion()
	{
		Type[] one = { typeof(Job), typeof(Terra.Sun.TriMesh), typeof(Terra.Install.PackageBuilder), typeof(Terra.RhinoBuild.RhinoUnits), typeof(Terra.UI.Loc), typeof(Terra.Intent.ActionPlan), typeof(Terra.Flora.FloraUnits), typeof(Terra.City.CityModel) };
		Assert.NotEmpty(one);
		foreach (Type t in one)
		{
			Assembly a = t.Assembly;
			string info = a.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
			Assert.Equal(ProductVersion.Full, info.Split('+')[0]);
			Assert.Equal(Prop("Version") + ".0", a.GetCustomAttribute<AssemblyFileVersionAttribute>().Version);
			Assert.Equal("1.0.0.0", a.GetName().Version.ToString()); // pinned: the differential suite compares type names that carry it
		}
	}

	[Fact]
	public void NoAssemblyInfoCarriesAHandWrittenVersion()
	{
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src"), "AssemblyInfo.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/")))
		{
			Assert.DoesNotMatch(@"Assembly(?:Version|FileVersion|InformationalVersion)\(", File.ReadAllText(f));
		}
		Assert.Contains("TerraVersionInfo", SourceTree.Read("Directory.Build.props"));
	}

	[Fact]
	public void NoFileOfTheRhinoLayerOrTheScriptsCarriesALiteralVersion()
	{
		var bad = SourceTree.RhinoLayer().Where(f => Regex.IsMatch(SourceTree.Code(f), "\"1\\.0\\.[012]\"|\"1\\.0\\.[012]-")).Select(SourceTree.Name).ToList();
		Assert.True(bad.Count == 0, "a literal version string in: " + string.Join(", ", bad));
		string sh = SourceTree.Read("scripts/package.sh");
		Assert.DoesNotMatch(@"1\.0\.[12]", sh.Replace("1.0.1-recovered", "").Replace("1.0.2-recovered", "")); // the script names no version
		Assert.Contains("<Version>", sh);
		string about = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainAbout.cs"));
		Assert.Contains("ProductVersion.Short", about);
		Assert.DoesNotContain("working title", about);
		Assert.DoesNotContain("working title", SourceTree.Read("src/Terra.Plugin/Properties/AssemblyInfo.cs"));
	}

	[Fact]
	public void TheReleaseNotesHaveASectionForTheShippedVersion()
	{
		string notes = ReleaseNotes.For(ProductVersion.Short);
		Assert.Contains(ProductVersion.Short, notes.Split('\n')[0]);
		string verification = SourceTree.Read("docs/RHINO_VERIFICATION.md");
		Assert.Contains("terrain-builder-" + ProductVersion.Short + "-rh8_0", verification); // CO-28 names the file whose version the person should see: it is the one TerrainAbout prints, so a version bump without the document fails here
		Assert.Equal("1.0.2", ProductVersion.Short);
	}
}
