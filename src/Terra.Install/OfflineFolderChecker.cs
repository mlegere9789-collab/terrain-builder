using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.Install;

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
	public static List<PackageFinding> Check(string folder, IEnumerable<string> forbidden, bool requireExe = true, bool requireSbom = false)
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
		CheckLaunchers(root, f);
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
			if (rel == SbomWriter.FileName || SbomWriter.IsProgramFile(rel))
			{
				sbomInput[rel] = File.ReadAllBytes(path);
			}
		}
		f.AddRange(SbomChecker.Check(sbomInput, "F12", "F13", strictBothWays: true, requireSbom: requireSbom));
		string sums = Path.Combine(root, "SHA256SUMS.txt");
		if (sbomInput.ContainsKey(SbomWriter.FileName) && File.Exists(sums) && File.ReadAllText(sums, Encoding.UTF8).IndexOf("  ./" + SbomWriter.FileName, StringComparison.Ordinal) < 0 && File.ReadAllText(sums, Encoding.UTF8).IndexOf("  " + SbomWriter.FileName, StringComparison.Ordinal) < 0)
		{
			f.Add(new PackageFinding(true, "F14", SbomWriter.FileName + " is not listed in SHA256SUMS.txt"));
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

	private static void CheckLaunchers(string root, List<PackageFinding> f)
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
