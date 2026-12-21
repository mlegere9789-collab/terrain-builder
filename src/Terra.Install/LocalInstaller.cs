using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Install;

public sealed class InstallResult
{
	public string Folder { get; }

	public string Version { get; }

	public IReadOnlyList<string> RemovedVersions { get; }

	public bool Replaced { get; }

	public InstallResult(string folder, string version, IReadOnlyList<string> removed, bool replaced)
	{
		Folder = folder;
		Version = version;
		RemovedVersions = removed;
		Replaced = replaced;
	}
}

/// <summary>
/// Installs a package without Yak, the way Yak lays it out: packages/8.0/{name}/{version}/{runtime}/... Used when Yak is not available
/// (and by the tests, with a temporary folder as the root). Never writes outside the root; refuses an invalid package.
/// </summary>
public static class LocalInstaller
{
	public const string ReceiptName = ".terrain-install.json";

	/// <summary>The packages folder of the person for the given Rhino version ("8.0"): Windows %APPDATA%, macOS Application Support.</summary>
	public static string DefaultPackagesRoot(string appData, string home, bool mac, string rhino = "8.0")
	{
		if (mac)
		{
			return Path.Combine(home, "Library", "Application Support", "McNeel", "Rhinoceros", "packages", rhino);
		}
		return Path.Combine(appData, "McNeel", "Rhinoceros", "packages", rhino);
	}

	public static string DefaultPackagesRoot(string rhino = "8.0")
	{
		bool mac = Environment.OSVersion.Platform == PlatformID.Unix && Directory.Exists("/Applications") && Directory.Exists("/System");
		string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		return DefaultPackagesRoot(appData, home, mac, rhino);
	}

	public static InstallResult Install(string packagePath, string packagesRoot, bool keepOlderVersions = false)
	{
		PackageReport rep = PackageChecker.Check(packagePath, forPublishing: false);
		PackageFinding bad = rep.Findings.FirstOrDefault(f => f.Error);
		if (bad != null)
		{
			throw new InvalidDataException("The package is not valid, nothing was installed: " + bad);
		}
		YakManifest m = rep.Manifest;
		string pkgDir = Path.Combine(packagesRoot, m.Name);
		string target = Path.Combine(pkgDir, m.Version);
		string root = Path.GetFullPath(packagesRoot);
		if (!Path.GetFullPath(target).StartsWith(root, StringComparison.Ordinal))
		{
			throw new InvalidDataException("The package name or version would leave the packages folder.");
		}
		Directory.CreateDirectory(pkgDir);
		string tmp = Path.Combine(pkgDir, "." + m.Version + ".installing-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		bool replaced = Directory.Exists(target);
		try
		{
			Directory.CreateDirectory(tmp);
			using (ZipArchive zip = ZipFile.OpenRead(packagePath))
			{
				// what the files of the package may expand to in all, and each one beyond what the directory declares (QC10-05)
				Terra.Core.InflateBudget budget = new Terra.Core.InflateBudget(new FileInfo(packagePath).Length, Path.GetFileName(packagePath));
				foreach (ZipArchiveEntry e in zip.Entries)
				{
					if (e.FullName.EndsWith("/", StringComparison.Ordinal))
					{
						continue;
					}
					string dest = Path.GetFullPath(Path.Combine(tmp, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
					if (!dest.StartsWith(Path.GetFullPath(tmp) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
					{
						throw new InvalidDataException("A file in the package would be written outside the install folder: " + e.FullName);
					}
					Directory.CreateDirectory(Path.GetDirectoryName(dest));
					budget.Take(e.Length, e.FullName);
					using (Stream src = e.Open())
					using (FileStream dst = new FileStream(dest, FileMode.Create, FileAccess.Write))
					{
						Terra.Core.InflateBudget.CopyLimited(src, dst, e.Length, e.FullName);
					}
				}
			}
			File.WriteAllText(Path.Combine(tmp, ReceiptName), "{\n \"name\": \"" + m.Name + "\",\n \"version\": \"" + m.Version + "\",\n \"package\": \"" + Path.GetFileName(packagePath) + "\",\n \"packageSha256\": \"" + PackageBuilder.Sha256(File.ReadAllBytes(packagePath)) + "\"\n}\n", new UTF8Encoding(false));
			if (replaced)
			{
				Directory.Delete(target, true);
			}
			Directory.Move(tmp, target);
		}
		catch
		{
			if (Directory.Exists(tmp))
			{
				Directory.Delete(tmp, true);
			}
			throw;
		}
		List<string> removed = new List<string>();
		if (!keepOlderVersions)
		{
			foreach (string v in InstalledVersions(packagesRoot, m.Name))
			{
				if (v != m.Version && Compare(v, m.Version) < 0)
				{
					Directory.Delete(Path.Combine(pkgDir, v), true);
					removed.Add(v);
				}
			}
		}
		return new InstallResult(target, m.Version, removed, replaced);
	}

	public static IReadOnlyList<string> InstalledVersions(string packagesRoot, string name)
	{
		string dir = Path.Combine(packagesRoot, name);
		if (!Directory.Exists(dir))
		{
			return new string[0];
		}
		return Directory.GetDirectories(dir).Select(Path.GetFileName).Where(n => YakManifest.VersionPattern.IsMatch(n)).OrderBy(v => v, Comparer<string>.Create(Compare)).ToList();
	}

	public static bool Uninstall(string packagesRoot, string name, string version = null)
	{
		if (version != null && !YakManifest.VersionPattern.IsMatch(version))
		{
			throw new ArgumentException("not a version: " + version);
		}
		if (!YakManifest.NamePattern.IsMatch(name ?? ""))
		{
			throw new ArgumentException("not a package name: " + name);
		}
		string dir = Path.Combine(packagesRoot, name);
		if (!Directory.Exists(dir))
		{
			return false;
		}
		if (version == null)
		{
			Directory.Delete(dir, true);
			return true;
		}
		string v = Path.Combine(dir, version);
		if (!Directory.Exists(v))
		{
			return false;
		}
		Directory.Delete(v, true);
		if (Directory.GetDirectories(dir).Length == 0)
		{
			Directory.Delete(dir, true);
		}
		return true;
	}

	/// <summary>Semantic-version order: numbers first, then a pre-release sorts before the release.</summary>
	public static int Compare(string a, string b)
	{
		Match ma = YakManifest.VersionPattern.Match(a ?? "");
		Match mb = YakManifest.VersionPattern.Match(b ?? "");
		if (!ma.Success || !mb.Success)
		{
			return string.CompareOrdinal(a, b);
		}
		for (int i = 1; i <= 3; i++)
		{
			int c = long.Parse(ma.Groups[i].Value, CultureInfo.InvariantCulture).CompareTo(long.Parse(mb.Groups[i].Value, CultureInfo.InvariantCulture));
			if (c != 0)
			{
				return c;
			}
		}
		string pa = ma.Groups[4].Value;
		string pb = mb.Groups[4].Value;
		if (pa.Length == 0 && pb.Length == 0)
		{
			return 0;
		}
		if (pa.Length == 0)
		{
			return 1;
		}
		if (pb.Length == 0)
		{
			return -1;
		}
		return string.CompareOrdinal(pa, pb);
	}
}
