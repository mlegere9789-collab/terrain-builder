using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Terra.Install;

/// <summary>Describes a package to build: the manifest, the folders built per runtime and extra files.</summary>
public sealed class PackageSpec
{
	public YakManifest Manifest { get; set; } = new YakManifest();

	/// <summary>Folder that holds one sub-folder per runtime (net48, net7.0, net8.0), each with the .rhp, the .gha and their dependencies.</summary>
	public string BuildDir { get; set; } = "";

	/// <summary>Runtime folders that must exist (Rhino 8 for Windows loads net48 or net7.0; net8.0 is optional).</summary>
	public List<string> RequiredRuntimes { get; set; } = new List<string> { "net48", "net7.0" };

	public List<string> OptionalRuntimes { get; set; } = new List<string> { "net8.0" };

	/// <summary>Files added at the given path inside the package (docs, notices, licence).</summary>
	public Dictionary<string, string> Extras { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

	/// <summary>The icon file on disk (.png); it is stored as the file named in the manifest.</summary>
	public string IconFile { get; set; } = "";

	/// <summary>Distribution tag in the file name: rh8_0 = Rhino 8.0 and later, any = any platform.</summary>
	public string Tag { get; set; } = "rh8_0-any";

	/// <summary>Moment stored on every entry (zip needs one); fixed so the same input gives the same bytes.</summary>
	public DateTime StampUtc { get; set; } = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
}

/// <summary>Writes .yak and .rhi packages deterministically: sorted entries, one fixed time stamp, forward slashes, a SHA256SUMS list.</summary>
public static class PackageBuilder
{
	public const string SumsName = "SHA256SUMS";

	public static string YakFileName(PackageSpec s)
	{
		return s.Manifest.Name + "-" + s.Manifest.Version + "-" + s.Tag + ".yak";
	}

	public static string RhiFileName(PackageSpec s)
	{
		return s.Manifest.Name + "-" + s.Manifest.Version + ".rhi";
	}

	/// <summary>The entries of the package as (path in the package, file on disk) pairs, without the manifest and the sums.</summary>
	public static List<KeyValuePair<string, string>> Plan(PackageSpec s)
	{
		if (!Directory.Exists(s.BuildDir))
		{
			throw new DirectoryNotFoundException("The build folder does not exist: " + s.BuildDir);
		}
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		foreach (string rt in s.RequiredRuntimes.Concat(s.OptionalRuntimes))
		{
			string dir = Path.Combine(s.BuildDir, rt);
			if (!Directory.Exists(dir))
			{
				if (s.RequiredRuntimes.Contains(rt))
				{
					throw new DirectoryNotFoundException("The runtime folder '" + rt + "' is missing in " + s.BuildDir + " (Rhino 8 loads net48 or net7.0 from the package).");
				}
				continue;
			}
			foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
			{
				string rel = f.Substring(dir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');
				list.Add(new KeyValuePair<string, string>(rt + "/" + rel, f));
			}
		}
		foreach (KeyValuePair<string, string> e in s.Extras)
		{
			if (!File.Exists(e.Value))
			{
				throw new FileNotFoundException("An extra file is missing: " + e.Value);
			}
			list.Add(new KeyValuePair<string, string>(e.Key.Replace('\\', '/'), e.Value));
		}
		if (s.Manifest.Icon.Length > 0)
		{
			if (s.IconFile.Length == 0 || !File.Exists(s.IconFile))
			{
				throw new FileNotFoundException("The manifest names an icon but the icon file is missing: " + s.IconFile);
			}
			list.Add(new KeyValuePair<string, string>(s.Manifest.Icon, s.IconFile));
		}
		return list.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
	}

	public static string Hex(byte[] b)
	{
		StringBuilder sb = new StringBuilder(b.Length * 2);
		foreach (byte x in b)
		{
			sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
		}
		return sb.ToString();
	}

	public static string Sha256(byte[] data)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return Hex(sha.ComputeHash(data));
		}
	}

	/// <summary>"hash  path" lines, sorted, LF endings, as sha256sum prints them.</summary>
	public static string SumsText(IEnumerable<KeyValuePair<string, byte[]>> files)
	{
		StringBuilder sb = new StringBuilder();
		foreach (KeyValuePair<string, byte[]> f in files.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			sb.Append(Sha256(f.Value)).Append("  ").Append(f.Key).Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>Writes the package; returns the SHA-256 of the written file.</summary>
	public static string Write(PackageSpec s, string outputPath)
	{
		IReadOnlyList<PackageFinding> problems = s.Manifest.Validate(forPublishing: false);
		PackageFinding bad = problems.FirstOrDefault(p => p.Error);
		if (bad != null)
		{
			throw new InvalidDataException("The manifest is not valid: " + bad);
		}
		List<KeyValuePair<string, string>> plan = Plan(s);
		if (!plan.Any(p => p.Key.EndsWith(".rhp", StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidDataException("No .rhp plug-in file was found in the runtime folders.");
		}
		Dictionary<string, byte[]> data = new Dictionary<string, byte[]>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, string> p in plan)
		{
			if (data.ContainsKey(p.Key))
			{
				throw new InvalidDataException("Two files would be stored as " + p.Key);
			}
			data[p.Key] = File.ReadAllBytes(p.Value);
		}
		byte[] manifest = new UTF8Encoding(false).GetBytes(s.Manifest.ToYaml());
		// which program files carry an Authenticode signature, read from the files themselves (never from a claim of the build script)
		byte[] signing = new UTF8Encoding(false).GetBytes(PackageSigning.ToJson(PackageSigning.Inspect(data)));
		List<KeyValuePair<string, byte[]>> ordered = new List<KeyValuePair<string, byte[]>>();
		ordered.Add(new KeyValuePair<string, byte[]>("manifest.yml", manifest));
		ordered.AddRange(data.Concat(new[] { new KeyValuePair<string, byte[]>(PackageSigning.EntryName, signing) }).OrderBy(x => x.Key, StringComparer.Ordinal));
		byte[] sums = new UTF8Encoding(false).GetBytes(SumsText(ordered));
		ordered.Add(new KeyValuePair<string, byte[]>(SumsName, sums));
		string dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}
		string tmp = outputPath + ".tmp";
		using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
		using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create, false, new UTF8Encoding(false)))
		{
			foreach (KeyValuePair<string, byte[]> e in ordered)
			{
				ZipArchiveEntry entry = zip.CreateEntry(e.Key, CompressionLevel.Optimal);
				entry.LastWriteTime = new DateTimeOffset(s.StampUtc);
				using (Stream es = entry.Open())
				{
					es.Write(e.Value, 0, e.Value.Length);
				}
			}
		}
		if (File.Exists(outputPath))
		{
			File.Delete(outputPath);
		}
		File.Move(tmp, outputPath);
		return Sha256(File.ReadAllBytes(outputPath));
	}
}
