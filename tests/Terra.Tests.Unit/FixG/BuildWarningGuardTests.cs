using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-15: the warnings that matter are not hidden. The build no longer switches off the obsolete-API (CS0618, CS0612), member-hiding (CS0108, CS0114) and unused-code warnings, a new obsolete call is an error,
/// and the seven calls of obsolete RhinoCommon that the old global list hid now use the API that RhinoCommon's own documentation names as the replacement.
/// </summary>
public sealed class BuildWarningGuardTests
{
	private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar)));

	[Fact]
	public void TheGlobalWarningListKeepsOnlyWhatIsNeededAndTurnsTheObsoleteWarningsIntoErrors()
	{
		string props = Read("Directory.Build.props");
		string noWarn = Regex.Match(props, "<NoWarn>([^<]*)</NoWarn>").Groups[1].Value;
		foreach (string hidden in new[] { "CS0618", "CS0612", "CS0108", "CS0114", "CS0809", "CS0168", "CS0219", "CS0649", "CS0169", "CS0414" })
		{
			Assert.DoesNotContain(hidden, noWarn);
		}
		// what stays off, and why (each has a reason in the comment above the list)
		foreach (string kept in new[] { "NU1701", "NETSDK1138", "CS8981", "CS8632" })
		{
			Assert.Contains(kept, noWarn);
		}
		string asErrors = Regex.Match(props, "<WarningsAsErrors>([^<]*)</WarningsAsErrors>").Groups[1].Value;
		foreach (string code in new[] { "CS0618", "CS0612", "CS0108", "CS0114", "CS0809" })
		{
			Assert.Contains(code, asErrors);
		}
	}

	[Fact]
	public void TheSevenObsoleteRhinoCommonCallsAreReplacedByTheDocumentedApi()
	{
		string all = string.Join("\n", Directory.GetFiles(Path.Combine(RepoRoot.Path, "src", "Terra.Rhino"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)).Select(File.ReadAllText));
		// InstanceDefinitionTable.Find(name, ignoreDeleted) -> Find(name) ("ignoreDeletedInstanceDefinitions is now redundant")
		Assert.DoesNotContain(".InstanceDefinitions.Find(", string.Join("\n", Regex.Matches(all, @"\.InstanceDefinitions\.Find\([^)]*, true\)").Select(m => m.Value)));
		Assert.Equal(0, Regex.Matches(all, @"InstanceDefinitions\.Find\([^()]*(?:\([^()]*\))?[^()]*,\s*(?:true|false)\)").Count);
		Assert.True(Regex.Matches(all, @"InstanceDefinitions\.Find\(").Count >= 4);
		// Mesh.CreateFromBrep(brep) -> CreateFromBrep(brep, MeshingParameters)
		Assert.DoesNotMatch(@"Mesh\.CreateFromBrep\(\w+\)", all);
		Assert.Contains("Mesh.CreateFromBrep(b, MeshingParameters.Default)", all);
		// NurbsSurfacePointList.SetControlPoint(u, v, Point3d) -> SetPoint
		Assert.DoesNotContain("SetControlPoint(", all);
		Assert.Contains(".Points.SetPoint(i, j, new Point3d(", all);
		// Sun.SkylightOn -> the document's Skylight
		Assert.DoesNotContain(".SkylightOn", all);
		Assert.Contains("doc.Lights.Skylight.Enabled = true;", all);
		// nothing is switched back off for the Rhino layer
		Assert.DoesNotContain("CS0618", Read("src/Terra.Rhino/Terra.Rhino.csproj"));
		Assert.DoesNotContain("#pragma warning disable CS0618", all);
		Assert.DoesNotContain("[Obsolete", all);
	}

	[Fact]
	public void TheRhinoProjectNoLongerReferencesTheSameDrawingPackageTwice()
	{
		string csproj = Read("src/Terra.Rhino/Terra.Rhino.csproj");
		Assert.Equal(1, Regex.Matches(csproj, "Include=\"System.Drawing.Common\"").Count);
	}

	[Fact]
	public void TheDialogsThatShareANameWithAnInheritedMemberSayNew()
	{
		Assert.Contains("private new FloraDialogResult Result()", Read("src/Terra.UI/Terra.UI/FloraDialog.cs"));
		Assert.Contains("private new PlantsDialogResult Result(bool back)", Read("src/Terra.UI/Terra.UI/PlantsDialog.cs"));
		Assert.Contains("private new void Load(MaterialOptions o)", Read("src/Terra.UI/Terra.UI/MaterialDialog.cs"));
	}
}
