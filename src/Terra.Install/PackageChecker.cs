using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Terra.Install;

/// <summary>What was found in a package.</summary>
public sealed class PackageReport
{
	public IReadOnlyList<PackageFinding> Findings { get; }

	public YakManifest Manifest { get; }

	public IReadOnlyList<string> Entries { get; }

	public long UncompressedBytes { get; }

	public PackageReport(IReadOnlyList<PackageFinding> findings, YakManifest manifest, IReadOnlyList<string> entries, long bytes)
	{
		Findings = findings;
		Manifest = manifest;
		Entries = entries;
		UncompressedBytes = bytes;
	}

	public bool Ok => !Findings.Any(f => f.Error);
}

/// <summary>The yakcheck / rhicheck / packcheck of the package: structure, manifest, checksums, safe paths.</summary>
public static class PackageChecker
{
	public const long WarnBytes = 60L * 1024 * 1024;

	public const long MaxBytes = 480L * 1024 * 1024; // the places data is carried inside Terra.AnyPlace.dll once per runtime folder (124 MB each, three folders); the in-memory budget of the checker is 512 MB

	public static PackageReport Check(string path, bool forPublishing = false, IEnumerable<string> requiredRuntimes = null, bool requireSigned = false, bool requireSbom = false)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		YakManifest manifest = null;
		List<string> names = new List<string>();
		long total = 0;
		string[] required = (requiredRuntimes ?? new[] { "net48", "net7.0" }).ToArray();
		if (!File.Exists(path))
		{
			f.Add(new PackageFinding(true, "P00", "the package file does not exist: " + path));
			return new PackageReport(f, null, names, 0);
		}
		ZipArchive zip;
		try
		{
			zip = ZipFile.OpenRead(path);
		}
		catch (InvalidDataException)
		{
			f.Add(new PackageFinding(true, "P00", "the file is not a valid zip archive"));
			return new PackageReport(f, null, names, 0);
		}
		using (zip)
		{
			Dictionary<string, byte[]> bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			// what the entries of one package may inflate to in all (QC10-05): the checker keeps every entry in memory
			Terra.Core.InflateBudget budget = new Terra.Core.InflateBudget(new FileInfo(path).Length, Path.GetFileName(path));
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (ZipArchiveEntry e in zip.Entries)
			{
				string n = e.FullName;
				if (n.EndsWith("/", StringComparison.Ordinal))
				{
					continue;
				}
				names.Add(n);
				total += e.Length;
				if (!SafePath(n))
				{
					f.Add(new PackageFinding(true, "P04", "unsafe path in the package: " + n));
					continue;
				}
				if (!seen.Add(n))
				{
					f.Add(new PackageFinding(true, "P07", "the same file name twice (ignoring case): " + n));
					continue;
				}
				if (e.Length > 192L * 1024 * 1024)
				{
					continue;
				}
				if (!budget.TryTake(e.Length))
				{
					f.Add(new PackageFinding(true, "P17", budget.Refusal(e.Length, n)));
					continue;
				}
				try
				{
					using (Stream s = e.Open())
					using (MemoryStream ms = new MemoryStream())
					{
						Terra.Core.InflateBudget.CopyLimited(s, ms, e.Length, n);
						bytes[n] = ms.ToArray();
					}
				}
				catch (Terra.Core.InflateLimitException ex)
				{
					f.Add(new PackageFinding(true, "P17", ex.Message));
				}
			}
			byte[] mb;
			if (!bytes.TryGetValue("manifest.yml", out mb))
			{
				f.Add(new PackageFinding(true, "P01", "manifest.yml is missing at the root of the package"));
			}
			else
			{
				try
				{
					manifest = YakManifest.Parse(Encoding.UTF8.GetString(mb));
					f.AddRange(manifest.Validate(forPublishing).Select(x => new PackageFinding(x.Error, "P01/" + x.Code, x.Text)));
				}
				catch (FormatException ex)
				{
					f.Add(new PackageFinding(true, "P01", "manifest.yml cannot be read: " + ex.Message));
				}
			}
			foreach (string rt in required)
			{
				string prefix = rt + "/";
				List<string> inRt = names.Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).ToList();
				if (inRt.Count == 0)
				{
					f.Add(new PackageFinding(true, "P02", "no files for runtime " + rt + " (Rhino 8 loads net48 or net7.0 from the package)"));
					continue;
				}
				List<string> rhp = inRt.Where(n => n.EndsWith(".rhp", StringComparison.OrdinalIgnoreCase) && n.IndexOf('/', prefix.Length) < 0).ToList();
				if (rhp.Count != 1)
				{
					f.Add(new PackageFinding(true, "P03", "runtime " + rt + " must hold exactly one .rhp at its top level (found " + rhp.Count.ToString() + ")"));
				}
				else
				{
					byte[] b;
					if (bytes.TryGetValue(rhp[0], out b) && !(b.Length > 64 && b[0] == (byte)'M' && b[1] == (byte)'Z'))
					{
						f.Add(new PackageFinding(true, "P08", rhp[0] + " is not a Windows/.NET assembly (no MZ header)"));
					}
				}
			}
			if (names.Any(n => n.StartsWith("net8.0/", StringComparison.Ordinal)) == false)
			{
				f.Add(new PackageFinding(false, "P02b", "no net8.0 folder: Rhino 8.20 and later on .NET 8 load the net7.0 folder, so this is fine"));
			}
			byte[] sb;
			if (!bytes.TryGetValue(PackageBuilder.SumsName, out sb))
			{
				f.Add(new PackageFinding(true, "P05", "SHA256SUMS is missing"));
			}
			else
			{
				Dictionary<string, string> listed = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (string line in Encoding.UTF8.GetString(sb).Replace("\r", "").Split('\n'))
				{
					if (line.Length == 0)
					{
						continue;
					}
					int sp = line.IndexOf("  ", StringComparison.Ordinal);
					if (sp != 64)
					{
						f.Add(new PackageFinding(true, "P05", "SHA256SUMS line not understood: " + line));
						continue;
					}
					listed[line.Substring(66)] = line.Substring(0, 64);
				}
				foreach (KeyValuePair<string, byte[]> e in bytes.Where(x => x.Key != PackageBuilder.SumsName))
				{
					string h;
					if (!listed.TryGetValue(e.Key, out h))
					{
						f.Add(new PackageFinding(true, "P05", "not in SHA256SUMS: " + e.Key));
					}
					else if (!string.Equals(h, PackageBuilder.Sha256(e.Value), StringComparison.Ordinal))
					{
						f.Add(new PackageFinding(true, "P05", "checksum does not match: " + e.Key));
					}
				}
				foreach (string missing in listed.Keys.Where(k => !names.Contains(k)))
				{
					f.Add(new PackageFinding(true, "P05", "listed in SHA256SUMS but not in the package: " + missing));
				}
			}
			CheckSigning(bytes, f, requireSigned);
			// P15/P16: the software bill of materials is in the package and describes exactly the program files that are in it (it is also listed in SHA256SUMS like every file)
			f.AddRange(SbomChecker.Check(bytes, "P15", "P16", strictBothWays: false, requireSbom: requireSbom));
			if (manifest != null && manifest.Icon.Length > 0 && !names.Contains(manifest.Icon))
			{
				f.Add(new PackageFinding(true, "P10", "the manifest names the icon " + manifest.Icon + " but it is not in the package"));
			}
			if (!names.Contains("LICENSE"))
			{
				// a person who receives the .yak or the .rhi alone must find the licence text (or the statement that none is chosen) inside it (QC-6 m-2)
				f.Add(new PackageFinding(true, "P14", "the package has no LICENSE file at its root: whoever gets this file alone has no licence text"));
			}
			string fileName = Path.GetFileName(path);
			if (manifest != null && fileName.EndsWith(".yak", StringComparison.OrdinalIgnoreCase) && !fileName.StartsWith(manifest.Name + "-" + manifest.Version + "-", StringComparison.Ordinal))
			{
				f.Add(new PackageFinding(true, "P09", "the file name must start with " + manifest.Name + "-" + manifest.Version + "- (got " + fileName + ")"));
			}
			if (total > MaxBytes)
			{
				f.Add(new PackageFinding(true, "P06", "the package holds " + (total / 1048576).ToString() + " MB uncompressed, above the limit of " + (MaxBytes / 1048576).ToString() + " MB"));
			}
			else if (total > WarnBytes)
			{
				f.Add(new PackageFinding(false, "P06", "the package holds " + (total / 1048576).ToString() + " MB uncompressed; the starter set should stay below 60 MB"));
			}
		}
		return new PackageReport(f, manifest, names, total);
	}

	/// <summary>
	/// P11: the signing record exists and is true. P12 (error): the record says "signed" for a file that carries no signature block, or the other way round. P13 (warning): some
	/// Terra program files are unsigned, so a computer that enforces App Control for Business (signed code only) will refuse the package; the finding says so plainly and never says "signed" for what is not.
	/// </summary>
	private static void CheckSigning(Dictionary<string, byte[]> bytes, List<PackageFinding> f, bool requireSigned)
	{
		List<PackageSigning.Record> actual = PackageSigning.Inspect(bytes.Where(x => x.Key != PackageBuilder.SumsName));
		byte[] sb;
		if (!bytes.TryGetValue(PackageSigning.EntryName, out sb))
		{
			f.Add(new PackageFinding(false, "P11", "no signing record (signing.json) in the package: whether the files are signed is not recorded"));
		}
		else
		{
			List<PackageSigning.Record> listed = PackageSigning.Parse(Encoding.UTF8.GetString(sb));
			if (listed == null)
			{
				f.Add(new PackageFinding(true, "P11", "signing.json cannot be read"));
			}
			else
			{
				Dictionary<string, PackageSigning.Record> byPath = new Dictionary<string, PackageSigning.Record>(StringComparer.Ordinal);
				foreach (PackageSigning.Record r in listed)
				{
					if (byPath.ContainsKey(r.Path))
					{
						f.Add(new PackageFinding(true, "P12", "signing.json lists " + r.Path + " twice"));
					}
					byPath[r.Path] = r;
				}
				foreach (PackageSigning.Record a in actual)
				{
					PackageSigning.Record l;
					if (!byPath.TryGetValue(a.Path, out l))
					{
						f.Add(new PackageFinding(true, "P12", "signing.json does not list " + a.Path));
					}
					else if (!string.Equals(l.State, a.State, StringComparison.Ordinal))
					{
						f.Add(new PackageFinding(true, "P12", "signing.json says " + l.Path + " is " + l.State + " but the file is " + a.State));
					}
				}
				foreach (string gone in byPath.Keys.Where(k => !actual.Any(a => a.Path == k)))
				{
					f.Add(new PackageFinding(true, "P12", "signing.json lists " + gone + " which is not in the package"));
				}
			}
		}
		if (actual.Any(a => a.State == PackageSigning.Unsigned))
		{
			// a release that must be signed (terra package check --require-signed) fails here; an ordinary developer build only says so
			f.Add(new PackageFinding(requireSigned, "P13", PackageSigning.Summary(actual, false)));
		}
		else if (actual.Count > 0)
		{
			f.Add(new PackageFinding(false, "P13", PackageSigning.Summary(actual, false)));
		}
	}

	/// <summary>A path inside a package: relative, forward slashes, no '..', no drive letter, no empty part.</summary>
	public static bool SafePath(string n)
	{
		if (string.IsNullOrEmpty(n) || n.Contains("\\") || n.StartsWith("/", StringComparison.Ordinal) || n.Length > 240)
		{
			return false;
		}
		if (n.Length >= 2 && n[1] == ':')
		{
			return false;
		}
		foreach (string part in n.Split('/'))
		{
			if (part.Length == 0 || part == ".." || part == "." || part.IndexOf('\0') >= 0)
			{
				return false;
			}
		}
		return true;
	}
}
