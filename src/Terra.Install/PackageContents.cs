using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Install;

/// <summary>
/// WHAT the offline folder of the package must hold, written once: <c>terra package check-folder</c> reads these lists (a deleted licence, a deleted plug-in library or a missing guide is an error even when
/// SHA256SUMS.txt was changed to match), and the tests keep them equal to the projects of the solution (<c>Terra.Plugin</c>, <c>Terra.Cli</c>) and to the "ship:" lines of docs/PACKAGE_DOCS.txt.
/// </summary>
public static class PackageContents
{
	/// <summary>The three plug-in layouts of the offline folder: Rhino 8 on the .NET Framework (net48) and on .NET (net7.0, and net8.0 with the same files).</summary>
	public static readonly string[] PluginLayouts = { "net48", "net7.0", "net8.0" };

	/// <summary>The Terrain Builder libraries next to the .rhp in every plug-in layout: the Terra.* assemblies the plug-in loads (the project references of Terra.Plugin, transitively).</summary>
	public static readonly string[] PluginLibraries =
	{
		"AnyPlace", "Audit", "City", "Core", "Env", "Figures", "Flora", "Geodesy", "IO", "Intent", "Materials", "Mosaic", "Pipeline", "Plants", "Render", "Rhino", "Style", "Sun", "Surface", "UI", "Verify"
	};

	/// <summary>The Terrain Builder libraries in cli/ (the project references of Terra.Cli, transitively).</summary>
	public static readonly string[] CliLibraries =
	{
		"AnyPlace", "Audit", "City", "Core", "Env", "Figures", "Flora", "Geodesy", "IO", "Install", "Intent", "Materials", "Mosaic", "Pipeline", "Plants", "Render", "Style", "Sun", "Surface", "Verify"
	};

	/// <summary>The libraries of Microsoft that the .NET Framework 4.8 layout carries next to the plug-in (they are not part of that runtime; each one is signed by Microsoft).</summary>
	public static readonly string[] Net48Support =
	{
		"Microsoft.Bcl.AsyncInterfaces", "Microsoft.Bcl.HashCode", "System.Buffers", "System.Memory", "System.Numerics.Vectors", "System.Runtime.CompilerServices.Unsafe", "System.Text.Encodings.Web", "System.Text.Json", "System.Threading.Tasks.Extensions", "System.ValueTuple"
	};

	/// <summary>The files at the root of the offline folder that a recipient needs (the start files are checked by the runnable entries).</summary>
	public static readonly string[] RootFiles =
	{
		"LICENSE", "README.md", "README.fr.md", "THIRD-PARTY-NOTICES.md", "manifest.yml", "manual.en.html", "manual.fr.html", "sbom.cdx.json", "START_HERE.md", "START_HERE.fr.md", "SHA256SUMS.txt"
	};

	/// <summary>The documents of docs/ in the offline folder: every "ship:" line of docs/PACKAGE_DOCS.txt except the two START_HERE files (they sit at the root), by the name the file has inside docs/.</summary>
	public static readonly string[] Docs =
	{
		"ANYPLACE_COVERAGE.md", "POSTAL_COVERAGE.md", "PLACES_COVERAGE.md", "PROVIDER_AUTOMATION.md", "APP_CONTROL.md", "CITY.md", "CRS_DATUMS.md", "CRS_NOT_IMPLEMENTED.md", "ENV.md", "FIGURES.md", "FLORA.md", "HEIGHT_GRIDS.md", "INTENT.md", "MATERIALS.md",
		"MESSAGE_CODES.md", "PLANTS.md", "PROVENANCE.md", "PROVIDER-NOTICES.md", "RENDER.md", "RHINO_VERIFICATION.md", "SIGNING_SETUP.md", "RHINO_VERIFICATION.fr.md", "THIRD-PARTY-NOTICES.md", "THIRD-PARTY-NOTICES.AnyPlace.md",
		"CRS_ACCURACY.md", "CRS_LIBRARY.md", "DATUM_ACCURACY.md", "ESTIMATE_ACCURACY.md", "LIDAR_TYPES.md", "LOCATION_LOOKUP.md"
	};

	/// <summary>Every file that must be in the offline folder, as paths relative to it with forward slashes. <paramref name="withExe"/>: terra.exe and the licence texts of the runtime inside it.</summary>
	public static List<string> Required(bool withExe)
	{
		List<string> list = new List<string>();
		list.AddRange(RootFiles);
		list.AddRange(OfflineFolderChecker.RunnableEntries);
		if (withExe)
		{
			list.Add("terra.exe");
			list.Add(RuntimeNotices.NoticesFile);
			list.Add(RuntimeNotices.LicenseFile);
		}
		foreach (string d in Docs)
		{
			list.Add("docs/" + d);
		}
		foreach (string layout in PluginLayouts)
		{
			list.Add(layout + "/TerrainBuilder.rhp");
			list.Add(layout + "/TerrainBuilder.Gh.gha");
			foreach (string lib in PluginLibraries)
			{
				list.Add(layout + "/Terra." + lib + ".dll");
			}
		}
		foreach (string lib in Net48Support)
		{
			list.Add("net48/" + lib + ".dll");
		}
		foreach (string lib in CliLibraries)
		{
			list.Add("cli/Terra." + lib + ".dll");
		}
		return list.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
	}
}
