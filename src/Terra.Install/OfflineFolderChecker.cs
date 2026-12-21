using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Install;

/// <summary>What <see cref="OfflineFolderChecker.Check"/> checks beyond the start-up of the tool (the command <c>terra package check-folder</c> switches all of it on).</summary>
public sealed class FolderCheckOptions
{
	/// <summary>SHA256SUMS.txt must exist, list exactly the files of the folder and match them (F15 to F17), and the files of <see cref="PackageContents"/> must be there (F18).</summary>
	public bool RequireChecksums { get; set; }

	/// <summary>The SHA-256 that SHA256SUMS.txt itself must have (the value that came with the release, outside the folder); null: only reported (F20, a note).</summary>
	public string ExpectedSumsSha256 { get; set; }

	/// <summary>The file names of the runtime package terra.exe was published with (exact test of F21); null: the naming rule decides.</summary>
	public ISet<string> RuntimePackAssemblies { get; set; }
}

/// <summary>
/// The checks of the OFFLINE FOLDER of the package (the one that is zipped for people without Yak), beside the checks of the .yak and .rhi (<see cref="PackageChecker"/>):
/// the command-line tool can be started on every operating system, no native program of the build machine is shipped, the guides name how to start it, and no file carries
/// the path of the machine that built it (the build root, a home folder, a temporary folder).
/// </summary>
public static class OfflineFolderChecker
{
	/// <summary>The files that make `terra` runnable: the framework-dependent tool and one launcher per operating system family.</summary>
	public static readonly string[] RunnableEntries = { "cli/terra.dll", "cli/terra.runtimeconfig.json", "cli/terra.deps.json", "terra.cmd", "terra" };

	/// <summary>The guides that must tell the reader how to start the tool and which runtime it needs (relative to the folder).</summary>
	public static readonly string[] GuidesThatNameTheEntry = { "START_HERE.md", "START_HERE.fr.md", "docs/RHINO_VERIFICATION.md" };

	/// <summary>Texts that must appear in every one of those guides.</summary>
	public static readonly string[] GuideNeeds = { "terra.cmd", "terra.exe", ".NET 8" };

	/// <summary>The texts no shipped file may contain: the build root and the usual folders of a developer machine.</summary>
	public static IReadOnlyList<string> DefaultForbidden(string buildRoot)
	{
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(buildRoot))
		{
			string root = buildRoot.Replace('\\', '/').TrimEnd('/');
			if (root.Length > 1)
			{
				list.Add(root);
			}
		}
		// built at run time (string.Join) so that this very assembly, which is shipped and scanned, does not contain the texts it looks for
		list.Add(string.Join("/", "", "home", "user"));
		list.Add(string.Join("/", "", "tmp", ""));
		return list;
	}

	/// <summary>Checks the folder. <paramref name="requireExe"/>: terra.exe, the self-contained Windows program, must be there too (the guides say it is); false only when the build left it out on purpose.</summary>
	public static List<PackageFinding> Check(string folder, IEnumerable<string> forbidden, bool requireExe = true, bool requireSbom = false, FolderCheckOptions options = null)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		if (!Directory.Exists(folder))
		{
			f.Add(new PackageFinding(true, "F00", "the offline folder does not exist: " + folder));
			return f;
		}
		string root = Path.GetFullPath(folder);
		foreach (string rel in RunnableEntries)
		{
			if (!File.Exists(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar))))
			{
				f.Add(new PackageFinding(true, "F01", "no way to start terra on " + OsOf(rel) + ": " + rel + " is missing from the package"));
			}
		}
		if (requireExe && !File.Exists(Path.Combine(root, "terra.exe")))
		{
			f.Add(new PackageFinding(true, "F01", "no way to start terra on Windows without installing a runtime: terra.exe (self-contained) is missing from the package"));
		}
		CheckLaunchers(root, f, options != null ? options.RuntimePackAssemblies : null);
		List<string> files = Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToList();
		foreach (string path in files)
		{
			string rel = Relative(root, path);
			byte[] head = ReadHead(path, 4);
			if (head.Length >= 4 && ((head[0] == 0x7F && head[1] == (byte)'E' && head[2] == (byte)'L' && head[3] == (byte)'F') || IsMachO(head)))
			{
				f.Add(new PackageFinding(true, "F03", rel + " is a native program of the build machine (ELF or Mach-O): it runs on one operating system only and no guide documents it; ship the framework-dependent cli/terra.dll with the launchers"));
			}
		}
		// F12/F13: the software bill of materials describes exactly the program files of the folder; F14: it is listed in SHA256SUMS.txt like every file
		Dictionary<string, byte[]> sbomInput = new Dictionary<string, byte[]>(StringComparer.Ordinal);
		foreach (string path in files)
		{
			string rel = Relative(root, path);
			if (rel == SbomWriter.FileName || rel == RuntimeNotices.NoticesFile || SbomWriter.IsProgramFile(rel))
			{
				sbomInput[rel] = File.ReadAllBytes(path);
			}
		}
		f.AddRange(SbomChecker.Check(sbomInput, "F12", "F13", strictBothWays: true, requireSbom: requireSbom));
		string sums = Path.Combine(root, "SHA256SUMS.txt");
		if ((options == null || !options.RequireChecksums) && sbomInput.ContainsKey(SbomWriter.FileName) && File.Exists(sums) && File.ReadAllText(sums, Encoding.UTF8).IndexOf("  ./" + SbomWriter.FileName, StringComparison.Ordinal) < 0 && File.ReadAllText(sums, Encoding.UTF8).IndexOf("  " + SbomWriter.FileName, StringComparison.Ordinal) < 0)
		{
			f.Add(new PackageFinding(true, "F14", SbomWriter.FileName + " is not listed in SHA256SUMS.txt"));
		}
		string runtimeNotices = Path.Combine(root, RuntimeNotices.NoticesFile);
		string noticesMd = Path.Combine(root, "THIRD-PARTY-NOTICES.md");
		if (File.Exists(runtimeNotices) && File.Exists(noticesMd))
		{
			// F22: every component the runtime's own notice names has a row in THIRD-PARTY-NOTICES.md (a newer runtime that brings a new component stops the package until its row is written)
			string md = File.ReadAllText(noticesMd, Encoding.UTF8);
			foreach (string heading in RuntimeNotices.Headings(File.ReadAllText(runtimeNotices, Encoding.UTF8)))
			{
				if (md.IndexOf(RuntimeNotices.RowName(heading), StringComparison.OrdinalIgnoreCase) < 0)
				{
					f.Add(new PackageFinding(true, "F22", RuntimeNotices.NoticesFile + " names the component \"" + RuntimeNotices.RowName(heading) + "\" and THIRD-PARTY-NOTICES.md has no row for it: add the row (part A1), then build again"));
				}
			}
		}
		if (options != null && options.RequireChecksums)
		{
			f.AddRange(CheckChecksums(root, files, requireExe, options));
		}
		foreach (string guide in GuidesThatNameTheEntry)
		{
			string p = Path.Combine(root, guide.Replace('/', Path.DirectorySeparatorChar));
			if (!File.Exists(p))
			{
				f.Add(new PackageFinding(true, "F04", "the guide " + guide + " is missing"));
				continue;
			}
			string text = File.ReadAllText(p, Encoding.UTF8);
			foreach (string need in GuideNeeds)
			{
				if (need == "terra.exe" && !requireExe)
				{
					continue;
				}
				if (text.IndexOf(need, StringComparison.Ordinal) < 0)
				{
					f.Add(new PackageFinding(true, "F04", guide + " does not name \"" + need + "\" (how to start the command-line tool and the runtime it needs)"));
				}
			}
		}
		List<string> tokens = forbidden.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.Ordinal).ToList();
		foreach (string path in files)
		{
			string rel = Relative(root, path);
			byte[] data = File.ReadAllBytes(path);
			foreach (string token in tokens)
			{
				int n = Count(data, Encoding.UTF8.GetBytes(token)) + Count(data, Encoding.Unicode.GetBytes(token));
				if (n > 0)
				{
					f.Add(new PackageFinding(true, "F05", rel + " contains \"" + token + "\" (" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + "x): a path of the machine that built the package"));
				}
			}
		}
		return f;
	}

	/// <summary>
	/// F15 to F20: SHA256SUMS.txt is read. F15 it is missing or has a line that is not "hash, two spaces, path"; F16 a listed file is missing or has another hash; F17 a file of the folder is not listed; F18 a file that every
	/// package must hold (<see cref="PackageContents.Required"/>) is not there; F20 the hash of SHA256SUMS.txt itself differs from the value given from outside (a note with the value when none was given).
	/// A checksum file inside the folder it describes proves that the folder is consistent and complete, not that it is the one that was published: that needs the signatures of the program files, and the hash of the
	/// zip (or of SHA256SUMS.txt) from the release page, which is why F20 exists.
	/// </summary>
	private static List<PackageFinding> CheckChecksums(string root, List<string> files, bool requireExe, FolderCheckOptions options)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		string sums = Path.Combine(root, "SHA256SUMS.txt");
		Dictionary<string, string> listed = new Dictionary<string, string>(StringComparer.Ordinal);
		if (!File.Exists(sums))
		{
			f.Add(new PackageFinding(true, "F15", "SHA256SUMS.txt is missing: nothing says which files belong in this folder or what they should contain"));
		}
		else
		{
			string[] lines = File.ReadAllText(sums, Encoding.UTF8).Replace("\r", "").Split('\n');
			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i];
				if (line.Length == 0)
				{
					continue;
				}
				string number = (i + 1).ToString(CultureInfo.InvariantCulture);
				// "<64 hex digits>", then two spaces (text mode) or a space and a star (binary mode), then the path
				if (line.Length < 67 || (line[64] != ' ') || (line[65] != ' ' && line[65] != '*') || !IsHex(line, 64))
				{
					f.Add(new PackageFinding(true, "F15", "SHA256SUMS.txt line " + number + " is not \"64 hex digits, two spaces, a path\": it was damaged or changed"));
					continue;
				}
				string rel = line.Substring(66);
				if (rel.StartsWith("./", StringComparison.Ordinal))
				{
					rel = rel.Substring(2);
				}
				if (!PackageChecker.SafePath(rel))
				{
					f.Add(new PackageFinding(true, "F15", "SHA256SUMS.txt line " + number + " names a path that leaves the folder or is not a plain relative path: " + rel));
					continue;
				}
				if (listed.ContainsKey(rel))
				{
					f.Add(new PackageFinding(true, "F15", "SHA256SUMS.txt lists " + rel + " twice (line " + number + ")"));
					continue;
				}
				listed[rel] = line.Substring(0, 64).ToLowerInvariant();
			}
		}
		HashSet<string> onDisk = new HashSet<string>(StringComparer.Ordinal);
		foreach (string path in files)
		{
			string rel = Relative(root, path);
			if (rel == "SHA256SUMS.txt")
			{
				continue;
			}
			onDisk.Add(rel);
			string want;
			if (!listed.TryGetValue(rel, out want))
			{
				if (listed.Count > 0)
				{
					f.Add(new PackageFinding(true, "F17", rel + " is not listed in SHA256SUMS.txt: a file that was added to the folder, or a list that was changed"));
				}
				continue;
			}
			string have = Hash(path);
			if (!string.Equals(have, want, StringComparison.Ordinal))
			{
				f.Add(new PackageFinding(true, "F16", rel + " has been changed: its SHA-256 is " + have.Substring(0, 16) + "..., SHA256SUMS.txt says " + want.Substring(0, 16) + "..."));
			}
		}
		foreach (string rel in listed.Keys.OrderBy(x => x, StringComparer.Ordinal))
		{
			if (!onDisk.Contains(rel))
			{
				f.Add(new PackageFinding(true, "F16", rel + " is listed in SHA256SUMS.txt and is not in the folder (deleted or never copied)"));
			}
		}
		foreach (string need in PackageContents.Required(requireExe))
		{
			if (!onDisk.Contains(need) && !(need == "SHA256SUMS.txt" && File.Exists(sums)))
			{
				f.Add(new PackageFinding(true, "F18", need + " is missing: every Terrain Builder package holds it" + (listed.ContainsKey(need) ? "" : " (and SHA256SUMS.txt does not list it either, so the list itself was changed or built without it)")));
			}
		}
		if (File.Exists(sums))
		{
			string sumsHash = Hash(sums);
			if (!string.IsNullOrEmpty(options.ExpectedSumsSha256))
			{
				if (!string.Equals(options.ExpectedSumsSha256.Trim().ToLowerInvariant(), sumsHash, StringComparison.Ordinal))
				{
					f.Add(new PackageFinding(true, "F20", "SHA256SUMS.txt has SHA-256 " + sumsHash + " but you gave " + options.ExpectedSumsSha256.Trim() + ": this is not the folder that value belongs to"));
				}
				else
				{
					f.Add(new PackageFinding(false, "F20", "SHA256SUMS.txt has the SHA-256 you gave: the list is the published one, so every file that matches it is the published file"));
				}
			}
			else
			{
				f.Add(new PackageFinding(false, "F20", "SHA256SUMS.txt has SHA-256 " + sumsHash + ". This check shows the folder is complete and consistent with its list; compare that value with the one on the release page (or give it with --sums-sha256) to know it is the folder that was published"));
			}
		}
		return f;
	}

	private static bool IsHex(string s, int count)
	{
		for (int i = 0; i < count; i++)
		{
			char c = s[i];
			if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
			{
				return false;
			}
		}
		return true;
	}

	private static string Hash(string path)
	{
		using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
		using (FileStream fs = File.OpenRead(path))
		{
			return PackageBuilder.Hex(sha.ComputeHash(fs));
		}
	}

	private static string OsOf(string rel)
	{
		if (rel == "terra.cmd")
		{
			return "Windows";
		}
		if (rel == "terra")
		{
			return "macOS and Linux";
		}
		return "any operating system";
	}

	private static void CheckLaunchers(string root, List<PackageFinding> f, ISet<string> runtimePack)
	{
		string cmd = Path.Combine(root, "terra.cmd");
		if (File.Exists(cmd))
		{
			string text = File.ReadAllText(cmd, Encoding.UTF8);
			if (text.IndexOf("dotnet", StringComparison.Ordinal) < 0 || text.IndexOf("cli\\terra.dll", StringComparison.Ordinal) < 0)
			{
				f.Add(new PackageFinding(true, "F02", "terra.cmd does not run dotnet cli\\terra.dll"));
			}
			if (text.IndexOf("\r\n", StringComparison.Ordinal) < 0)
			{
				f.Add(new PackageFinding(true, "F02", "terra.cmd must have Windows line ends (CRLF)"));
			}
		}
		string sh = Path.Combine(root, "terra");
		if (File.Exists(sh))
		{
			string text = File.ReadAllText(sh, Encoding.UTF8);
			if (!text.StartsWith("#!/bin/sh", StringComparison.Ordinal))
			{
				f.Add(new PackageFinding(true, "F02", "terra (shell launcher) must start with #!/bin/sh"));
			}
			if (text.IndexOf("dotnet", StringComparison.Ordinal) < 0 || text.IndexOf("cli/terra.dll", StringComparison.Ordinal) < 0)
			{
				f.Add(new PackageFinding(true, "F02", "terra (shell launcher) does not run dotnet cli/terra.dll"));
			}
			if (text.IndexOf('\r') >= 0)
			{
				f.Add(new PackageFinding(true, "F02", "terra (shell launcher) must have Unix line ends (LF)"));
			}
		}
		string exe = Path.Combine(root, "terra.exe");
		if (File.Exists(exe))
		{
			byte[] head = ReadHead(exe, 2);
			if (head.Length < 2 || head[0] != (byte)'M' || head[1] != (byte)'Z')
			{
				f.Add(new PackageFinding(true, "F02", "terra.exe is not a Windows program (no MZ header)"));
			}
			else
			{
				// what terra.exe does at run time, read from its own bundle manifest (docs/APP_CONTROL.md, section 6): managed assemblies are read from inside the file, nothing is written to disk
				// unless the bundle holds a native binary, which the host would extract under %TEMP%\.net\ (or DOTNET_BUNDLE_EXTRACT_BASE_DIR) at the first start
				BundleInfo bundle = SingleFileBundle.Read(exe);
				if (bundle == null)
				{
					f.Add(new PackageFinding(false, "F10", "terra.exe holds no .NET single-file bundle that this check understands: what it extracts at start-up could not be read"));
				}
				else if (bundle.NativeBinaries.Count > 0)
				{
					f.Add(new PackageFinding(true, "F11", "terra.exe would write native files to disk at its first start (" + string.Join(", ", bundle.NativeBinaries) + "): docs/APP_CONTROL.md says it extracts nothing; change one or the other"));
				}
				else
				{
					f.Add(new PackageFinding(false, "F10", "terra.exe holds " + bundle.Assemblies.ToString(System.Globalization.CultureInfo.InvariantCulture) + " managed assemblies (" + bundle.Compressed.ToString(System.Globalization.CultureInfo.InvariantCulture) + " compressed, decompressed into memory) and no native file: nothing is extracted to disk at start-up"));
					f.AddRange(RuntimeNotices.CheckBundle(bundle, runtimePack));
				}
			}
		}
	}

	private static bool IsMachO(byte[] h)
	{
		uint m = (uint)(h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]);
		return m == 0xFEEDFACE || m == 0xFEEDFACF || m == 0xCEFAEDFE || m == 0xCFFAEDFE || m == 0xCAFEBABE;
	}

	private static byte[] ReadHead(string path, int n)
	{
		using (FileStream fs = File.OpenRead(path))
		{
			byte[] b = new byte[n];
			int got = fs.Read(b, 0, n);
			if (got == n)
			{
				return b;
			}
			byte[] shorter = new byte[got];
			Array.Copy(b, shorter, got);
			return shorter;
		}
	}

	private static string Relative(string root, string path)
	{
		return path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
	}

	/// <summary>How many times <paramref name="pattern"/> occurs in <paramref name="data"/> (byte-wise, overlapping occurrences count once).</summary>
	public static int Count(byte[] data, byte[] pattern)
	{
		if (pattern.Length == 0 || data.Length < pattern.Length)
		{
			return 0;
		}
		int count = 0;
		int i = 0;
		int last = data.Length - pattern.Length;
		while (i <= last)
		{
			i = Array.IndexOf(data, pattern[0], i, last - i + 1);
			if (i < 0)
			{
				break;
			}
			bool match = true;
			for (int k = 1; k < pattern.Length; k++)
			{
				if (data[i + k] != pattern[k])
				{
					match = false;
					break;
				}
			}
			if (match)
			{
				count++;
				i += pattern.Length;
			}
			else
			{
				i++;
			}
		}
		return count;
	}
}
