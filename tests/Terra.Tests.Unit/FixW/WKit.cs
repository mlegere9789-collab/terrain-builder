using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Terra.Install;
using Terra.Tests.Fix;

namespace Terra.Tests.FixW;

/// <summary>Helpers of fix round W: a complete synthetic offline folder (every file a package must hold, an SBOM, SHA256SUMS.txt), and the project graph read from the .csproj files.</summary>
internal static class WKit
{
	public const string GoodGuide = "Start the tool with terra.exe or terra.cmd; it needs the .NET 8 Runtime.";

	public static string NoticesMarkdown => SourceTree.Read("docs/THIRD-PARTY-NOTICES.md");

	public static string RuntimeNoticesText => File.ReadAllText(SourceTree.Path_("tools/runtime-notices/8.0.34/THIRD-PARTY-NOTICES.TXT"));

	public static string Sha256(string path)
	{
		using (SHA256 sha = SHA256.Create())
		using (FileStream fs = File.OpenRead(path))
		{
			return PackageBuilder.Hex(sha.ComputeHash(fs));
		}
	}

	/// <summary>A folder that passes <c>terra package check-folder</c>: every required file with its own bytes, the real notices and runtime notices, an SBOM made from the files, and SHA256SUMS.txt.</summary>
	public static string FullFolder(bool withExe = true)
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-w-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		foreach (string rel in PackageContents.Required(withExe))
		{
			if (rel == "SHA256SUMS.txt" || rel == "sbom.cdx.json")
			{
				continue;
			}
			string path = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string ext = Path.GetExtension(rel).ToLowerInvariant();
			if (rel == "terra.cmd" || rel == "terra")
			{
				File.Copy(SourceTree.Path_("scripts/launchers/" + rel), path);
			}
			else if (rel == "THIRD-PARTY-NOTICES.md")
			{
				File.WriteAllText(path, NoticesMarkdown, new UTF8Encoding(false));
			}
			else if (rel == RuntimeNotices.NoticesFile)
			{
				File.WriteAllText(path, RuntimeNoticesText, new UTF8Encoding(false));
			}
			else if (rel == "START_HERE.md" || rel == "START_HERE.fr.md" || rel == "docs/RHINO_VERIFICATION.md")
			{
				File.WriteAllText(path, GoodGuide);
			}
			else if (ext == ".dll" || ext == ".rhp" || ext == ".gha" || ext == ".exe")
			{
				// a program file with its own bytes (the SBOM keys components by name and hash)
				File.WriteAllBytes(path, new byte[] { (byte)'M', (byte)'Z', 1, 2 }.Concat(Encoding.UTF8.GetBytes("file " + rel)).ToArray());
			}
			else
			{
				File.WriteAllText(path, "content of " + rel + "\n");
			}
		}
		File.WriteAllText(Path.Combine(dir, "sbom.cdx.json"), SbomWriter.BuildFromFolder(dir, "1.0.1", NoticesMarkdown, "8.0.34"), new UTF8Encoding(false));
		WriteSums(dir);
		return dir;
	}

	/// <summary>SHA256SUMS.txt of the folder in the format scripts/pkgtools.py writes ("hash", two spaces, "./path", sorted by path, LF).</summary>
	public static void WriteSums(string dir)
	{
		string root = Path.GetFullPath(dir);
		StringBuilder sb = new StringBuilder();
		foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(p => p.Substring(root.Length + 1).Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal))
		{
			if (path == "SHA256SUMS.txt")
			{
				continue;
			}
			sb.Append(Sha256(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)))).Append("  ./").Append(path).Append('\n');
		}
		File.WriteAllText(Path.Combine(root, "SHA256SUMS.txt"), sb.ToString(), new UTF8Encoding(false));
	}

	public static List<PackageFinding> Check(string dir, string expectedSums = null)
	{
		return OfflineFolderChecker.Check(dir, OfflineFolderChecker.DefaultForbidden(""), true, true, new FolderCheckOptions { RequireChecksums = true, ExpectedSumsSha256 = expectedSums });
	}

	public static List<string> ErrorCodes(IEnumerable<PackageFinding> f) => f.Where(x => x.Error).Select(x => x.Code).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

	public static void Delete(string dir) { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

	/// <summary>The names of the assemblies a project builds, with the Terra.* ones it references, directly and through the projects it references.</summary>
	public static SortedSet<string> TerraClosure(string startProject)
	{
		SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		Queue<string> todo = new Queue<string>();
		todo.Enqueue(SourceTree.Path_(startProject));
		while (todo.Count > 0)
		{
			string file = Path.GetFullPath(todo.Dequeue());
			if (!seen.Add(file))
			{
				continue;
			}
			XDocument doc = XDocument.Load(file);
			foreach (XElement r in doc.Descendants("ProjectReference"))
			{
				string inc = (string)r.Attribute("Include");
				string target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), inc.Replace('/', Path.DirectorySeparatorChar)));
				todo.Enqueue(target);
				XDocument other = XDocument.Load(target);
				string asm = other.Descendants("AssemblyName").Select(x => x.Value).FirstOrDefault() ?? Path.GetFileNameWithoutExtension(target);
				names.Add(asm);
			}
		}
		return names;
	}
}
