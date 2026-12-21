using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Install;

/// <summary>
/// The .NET runtime inside <c>terra.exe</c> (a self-contained single-file program) brings its own third-party licences: the runtime package ships a THIRD-PARTY-NOTICES.TXT (zlib, Brotli, Unicode data, ...) and a
/// LICENSE.TXT, and several of those licences ask for their text to travel with the binary. The package builder copies both files from the very runtime package used to publish terra.exe (never from memory), the SBOM
/// points to them, and this class decides which assemblies of the bundle the runtime's notice covers.
/// </summary>
public static class RuntimeNotices
{
	/// <summary>Where the runtime's THIRD-PARTY-NOTICES.TXT is shipped (root of the offline folder).</summary>
	public const string NoticesFile = "DOTNET-RUNTIME-NOTICES.txt";

	/// <summary>Where the runtime's LICENSE.TXT is shipped (root of the offline folder).</summary>
	public const string LicenseFile = "DOTNET-RUNTIME-LICENSE.txt";

	/// <summary>The phrase that marks a row of the notices (part A1) as "a component inside the .NET runtime that terra.exe bundles".</summary>
	public const string BundledMarker = "inside the .NET runtime bundled in terra.exe";

	/// <summary>True for the assemblies of the .NET shared framework: System.*, Microsoft.* (the framework's own), mscorlib, netstandard and WindowsBase.</summary>
	public static bool IsRuntimeAssemblyName(string fileName)
	{
		string stem = Path.GetFileNameWithoutExtension(fileName);
		return stem.StartsWith("System.", StringComparison.Ordinal) || stem.StartsWith("Microsoft.", StringComparison.Ordinal)
			|| stem.Equals("mscorlib", StringComparison.Ordinal) || stem.Equals("netstandard", StringComparison.Ordinal) || stem.Equals("WindowsBase", StringComparison.Ordinal)
			|| stem.Equals("System", StringComparison.Ordinal);
	}

	/// <summary>
	/// F21: every managed assembly of the bundle is either built by this project or one the runtime's notice covers. <paramref name="runtimePackAssemblies"/>: the file names of the runtime package the program was
	/// published with (exact); null: the naming rule of <see cref="IsRuntimeAssemblyName"/> decides.
	/// </summary>
	public static List<PackageFinding> CheckBundle(BundleInfo bundle, ISet<string> runtimePackAssemblies)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		foreach (string name in bundle.AssemblyNames)
		{
			if (SbomWriter.IsOurs(name))
			{
				continue;
			}
			bool covered = runtimePackAssemblies != null ? runtimePackAssemblies.Contains(name) : IsRuntimeAssemblyName(name);
			if (!covered)
			{
				f.Add(new PackageFinding(true, "F21", "terra.exe holds the assembly " + name + ", which is neither built by this project nor part of the .NET runtime that " + NoticesFile + " covers: it has no row in THIRD-PARTY-NOTICES.md and no licence in the package"));
			}
		}
		return f;
	}

	/// <summary>
	/// The component names of a runtime THIRD-PARTY-NOTICES.TXT: every heading (a line followed by a line of dashes), without the words "License notice for", "License for" or "Third party notice for". The heading
	/// of a section is a component name as the .NET team wrote it; this project does not rename them.
	/// </summary>
	public static List<string> Headings(string noticesText)
	{
		List<string> list = new List<string>();
		string[] lines = noticesText.Replace("\r", "").Split('\n');
		string[] prefixes = { "License notice for ", "License for ", "Third party notice for " };
		for (int i = 0; i + 1 < lines.Length; i++)
		{
			string l = lines[i].Trim();
			if (l.Length == 0 || !lines[i + 1].StartsWith("---", StringComparison.Ordinal))
			{
				continue;
			}
			foreach (string pre in prefixes)
			{
				if (l.StartsWith(pre, StringComparison.Ordinal))
				{
					l = l.Substring(pre.Length).Trim();
					break;
				}
			}
			list.Add(l);
		}
		return list;
	}

	/// <summary>The name of a section as it is written in the notices table (the part before a link in brackets is kept; long names with web addresses are cut at the first one).</summary>
	public static string RowName(string heading)
	{
		int p = heading.IndexOf(" (http", StringComparison.Ordinal);
		string name = p > 0 ? heading.Substring(0, p) : heading;
		return name.Replace("\"", "'").Trim();
	}

	/// <summary>Plain-language line for the check output.</summary>
	public static string Describe(int assemblies)
	{
		return assemblies.ToString(CultureInfo.InvariantCulture) + " managed assemblies, each either built by this project or part of the .NET runtime whose notices are in " + NoticesFile;
	}
}
