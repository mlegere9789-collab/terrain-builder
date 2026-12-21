using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Install;

/// <summary>
/// The software bill of materials of a package (CycloneDX 1.5, JSON), made by the package builder from the files that are really in the package folder and from the
/// third-party notices: for every program file (.dll, .rhp, .gha, .exe) its name, version, SHA-256, licence and purpose; for every library, algorithm and embedded data set of the notices
/// that is not a separate file, a component without hash that says where it is compiled in. Deterministic: the same folder gives the same bytes (no time stamp, a serial number derived from the content).
/// A shipped third-party program file that the notices do not describe stops the build (an SBOM with a hole is not written).
/// </summary>
public static class SbomWriter
{
	public const string FileName = "sbom.cdx.json";

	public const string Spec = "1.5";

	private static readonly string[] SpdxIds = { "MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC", "CC0-1.0", "Unlicense", "Zlib" };

	/// <summary>What each program file of this product is for (the plan's solution layout, and the modules added later). The test <c>SbomTests</c> keeps this equal to the projects of the solution.</summary>
	public static readonly IReadOnlyDictionary<string, string> Purposes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["Terra.Core"] = "Value types (grid, window, area of interest), results, error model, job file, hashing, logging, localisation",
		["Terra.Geodesy"] = "Coordinate systems, datum shifts, vertical datums and conversion grids, project-origin maths, location parsing",
		["Terra.IO"] = "File-type detection, GeoTIFF / LAS / LAZ / COPC and other readers and writers, sidecar JSON, provider clients",
		["Terra.Audit"] = "The pre-flight audit of the input files and its reports",
		["Terra.Mosaic"] = "Exact tile placement, virtual raster, seam checks, resampling and nodata policies",
		["Terra.Surface"] = "Exact grid triangulation, adaptive TIN, point-cloud TIN, NURBS patch planning, solid topology (walls, base) as plain arrays",
		["Terra.Style"] = "Colour ramps, slope, aspect, hillshade, curvature, contour extraction, textures",
		["Terra.Verify"] = "Re-sampling, volume integrals, topology checks and the verification report writer",
		["Terra.Pipeline"] = "The build pipeline: job to verified model, estimates, budgets, exports, benchmarks",
		["Terra.AnyPlace"] = "Places and positions anywhere on Earth, the data-provider registry, tile finding and download",
		["Terra.Install"] = "Package building and checking (.yak, .rhi), the signing record, the software bill of materials, local install",
		["Terra.City"] = "Buildings and other structures extracted from LiDAR point clouds, their exports",
		["Terra.Sun"] = "Sun position, shadows, light studies for any place and time",
		["Terra.Figures"] = "People and animals as figures with skeletons, poses and crowds",
		["Terra.Flora"] = "Trees, lawns and their seasons",
		["Terra.Plants"] = "Garden plants, plant library, ecology and the planting simulator",
		["Terra.Materials"] = "Realistic materials, textures and skies",
		["Terra.Env"] = "Site data (weather, climate, soil, hazards) and the site report",
		["Terra.Intent"] = "The natural-language layer: requests in English or French turned into plans",
		["Terra.Render"] = "The offline path-tracing renderer and scene export",
		["Terra.Rhino"] = "Turns core output into RhinoCommon meshes, solids, curves, materials and layers (Rhino shell)",
		["Terra.UI"] = "The wizard, panels and dialogs (Eto) with themes and localisation",
		["TerrainBuilder"] = "The Rhino 8 plug-in (.rhp): entry point, commands, settings, undo records",
		["TerrainBuilder.Gh"] = "The Grasshopper components (.gha)",
		["terra"] = "The terra command-line tool: every non-Rhino feature from a terminal",
		["Terra.Plugin"] = "The Rhino plug-in implementation assembly",
		["Terra.Gh"] = "The Grasshopper components implementation assembly",
		["Terra.Cli"] = "The terra command-line tool implementation assembly",
	};

	/// <summary>
	/// What this SBOM covers and what it does not (written into its metadata, QC10-16): the components are program files and the data sets built into them; the other files of the package are not components,
	/// and are covered by the checksum list instead.
	/// </summary>
	public const string Scope = "Components: every program file of the package (.dll, .rhp, .gha, .exe) with its SHA-256, and the data sets built into the programs (from THIRD-PARTY-NOTICES.md). Not components: documentation, launchers, configuration files, debugging symbols and the tutorial rasters, which are not code and add no library; every file of the package, program or not, is listed with its SHA-256 in SHA256SUMS at the package root, which terra package check compares with the package (P05).";

	/// <summary>True for a file that is a program of the package (what the SBOM lists with a hash).</summary>
	public static bool IsProgramFile(string path)
	{
		string ext = Path.GetExtension(path);
		return ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) || ext.Equals(".rhp", StringComparison.OrdinalIgnoreCase) || ext.Equals(".gha", StringComparison.OrdinalIgnoreCase) || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>True for a file this project builds (the others are third-party libraries that ship next to them).</summary>
	public static bool IsOurs(string path)
	{
		string n = Path.GetFileName(path);
		return n.StartsWith("Terra.", StringComparison.OrdinalIgnoreCase) || n.StartsWith("TerrainBuilder", StringComparison.OrdinalIgnoreCase) || n.Equals("terra.dll", StringComparison.OrdinalIgnoreCase) || n.Equals("terra.exe", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>One row of the notices tables that describes a library, an algorithm or a data set.</summary>
	public sealed class Notice
	{
		public string Name = "";

		public string Version = "";

		public string License = "";

		public string Use = "";

		/// <summary>The file names this row stands for when it describes shipped libraries (System.Text.Json ...), else empty.</summary>
		public List<string> Files = new List<string>();
	}

	private static readonly Regex FileLike = new Regex(@"^[A-Za-z][A-Za-z0-9]*(\.[A-Za-z0-9]+)+$", RegexOptions.CultureInvariant);

	/// <summary>The rows of parts A1 and A2 of THIRD-PARTY-NOTICES.md (what ships inside the package).</summary>
	public static List<Notice> ParseNotices(string markdown)
	{
		List<Notice> list = new List<Notice>();
		string part = "";
		foreach (string raw in markdown.Replace("\r", "").Split('\n'))
		{
			if (raw.StartsWith("### A1", StringComparison.Ordinal)) { part = "A1"; continue; }
			if (raw.StartsWith("### A2", StringComparison.Ordinal)) { part = "A2"; continue; }
			if (raw.StartsWith("## ", StringComparison.Ordinal) || raw.StartsWith("### ", StringComparison.Ordinal)) { part = ""; continue; }
			if (part.Length == 0 || !raw.StartsWith("|", StringComparison.Ordinal) || raw.StartsWith("|---", StringComparison.Ordinal))
			{
				continue;
			}
			string[] cells = SplitRow(raw);
			if (cells.Length < 4 || cells[0] == "Component" || cells[0].StartsWith("File (", StringComparison.Ordinal))
			{
				continue;
			}
			Notice n = new Notice();
			if (part == "A1")
			{
				n.Name = Clean(cells[0]);
				n.Version = Clean(cells[1]);
				n.License = Clean(cells[2]);
				n.Use = Clean(cells[3]);
				List<string> names = StripParen(cells[0]).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().Trim('`')).ToList();
				if (names.Count > 0 && names.All(x => FileLike.IsMatch(x)))
				{
					n.Files = names;
				}
			}
			else
			{
				n.Name = Clean(cells[0]);
				n.Version = "embedded data";
				n.License = Clean(cells[2]);
				n.Use = Clean(cells[1] + " " + cells[3]);
			}
			list.Add(n);
		}
		return list;
	}

	private static string[] SplitRow(string row)
	{
		string t = row.Trim();
		if (t.StartsWith("|", StringComparison.Ordinal)) t = t.Substring(1);
		if (t.EndsWith("|", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1);
		List<string> cells = new List<string>();
		StringBuilder sb = new StringBuilder();
		bool tick = false;
		for (int i = 0; i < t.Length; i++)
		{
			char c = t[i];
			if (c == '`') tick = !tick;
			if (c == '|' && !tick) { cells.Add(sb.ToString().Trim()); sb.Clear(); }
			else sb.Append(c);
		}
		cells.Add(sb.ToString().Trim());
		return cells.ToArray();
	}

	private static string StripParen(string s)
	{
		int i = s.LastIndexOf(" (", StringComparison.Ordinal);
		return i > 0 && s.EndsWith(")", StringComparison.Ordinal) ? s.Substring(0, i) : s;
	}

	private static string Clean(string s)
	{
		return Regex.Replace(s.Replace("`", "").Replace("**", ""), @"\s+", " ", RegexOptions.CultureInvariant).Trim();
	}

	/// <summary>Resolves a shipped third-party file to its version and licence through the notices; null when no row describes it.</summary>
	public static (string version, string license, string use)? Resolve(string fileName, IReadOnlyList<Notice> notices)
	{
		string stem = Path.GetFileNameWithoutExtension(fileName);
		foreach (Notice n in notices)
		{
			int i = n.Files.FindIndex(x => x.Equals(stem, StringComparison.OrdinalIgnoreCase));
			if (i < 0)
			{
				continue;
			}
			string[] versions = n.Version.Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
			string v = versions.Length == n.Files.Count ? versions[i] : (versions.Length == 1 ? versions[0] : "");
			if (v.Length == 0)
			{
				return null;
			}
			return (v, n.License, n.Use);
		}
		return null;
	}

	private sealed class Item
	{
		public string Name = "";

		public string Version = "";

		public string Sha256 = "";

		public string License = "";

		public string Purpose = "";

		public bool Ours;

		public string Kind = "library";

		public List<string> Paths = new List<string>();
	}

	/// <summary>Builds the SBOM of the package folder. <paramref name="files"/> are the files of the folder (path relative to it with forward slashes, to bytes).</summary>
	public static string Build(IEnumerable<KeyValuePair<string, byte[]>> files, string version, string noticesMarkdown, string runtimeNoticesSha256 = null, string runtimeVersion = null)
	{
		List<Notice> notices = ParseNotices(noticesMarkdown);
		SortedDictionary<string, Item> items = new SortedDictionary<string, Item>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, byte[]> f in files.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			if (!IsProgramFile(f.Key))
			{
				continue;
			}
			string name = Path.GetFileName(f.Key);
			string sha = PackageBuilder.Sha256(f.Value);
			string key = name + "|" + sha;
			Item it;
			if (!items.TryGetValue(key, out it))
			{
				it = new Item { Name = name, Sha256 = sha };
				if (IsOurs(name))
				{
					string stem = Path.GetFileNameWithoutExtension(name);
					string purpose;
					if (!Purposes.TryGetValue(stem, out purpose))
					{
						throw new InvalidDataException("The SBOM cannot be written: no purpose is recorded for the Terrain Builder file " + name + " (add it to SbomWriter.Purposes).");
					}
					it.Ours = true;
					it.Version = version;
					it.License = "Terrain Builder's own terms: all rights reserved, licence to be chosen by the owner (see LICENSE at the package root)";
					it.Purpose = purpose;
					it.Kind = name.EndsWith(".rhp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "application" : "library";
				}
				else
				{
					(string version, string license, string use)? r = Resolve(name, notices);
					if (r == null)
					{
						throw new InvalidDataException("The SBOM cannot be written: the shipped third-party file " + name + " (" + f.Key + ") has no row with a version in THIRD-PARTY-NOTICES.md (part A1). Add the row, then build again.");
					}
					it.Version = r.Value.version;
					it.License = r.Value.license;
					it.Purpose = r.Value.use;
				}
				items[key] = it;
			}
			it.Paths.Add(f.Key);
		}
		StringBuilder comps = new StringBuilder();
		bool first = true;
		List<string> refs = new List<string>();
		foreach (Item it in items.Values)
		{
			string bomRef = "file:" + it.Name + "@" + it.Sha256.Substring(0, 16);
			refs.Add(bomRef);
			comps.Append(first ? "\n" : ",\n");
			first = false;
			comps.Append("    {\"type\": ").Append(Q(it.Kind)).Append(", \"bom-ref\": ").Append(Q(bomRef)).Append(", \"name\": ").Append(Q(it.Name)).Append(", \"version\": ").Append(Q(it.Version));
			comps.Append(", \"description\": ").Append(Q(it.Purpose));
			comps.Append(", \"hashes\": [{\"alg\": \"SHA-256\", \"content\": ").Append(Q(it.Sha256)).Append("}]");
			comps.Append(", \"licenses\": [").Append(License(it.License)).Append(']');
			comps.Append(", \"properties\": [{\"name\": \"terra:origin\", \"value\": ").Append(Q(it.Ours ? "built by this project" : "third-party library shipped as a file")).Append("}");
			foreach (string p in it.Paths.OrderBy(x => x, StringComparer.Ordinal))
			{
				comps.Append(", {\"name\": \"terra:path\", \"value\": ").Append(Q(p)).Append('}');
			}
			comps.Append("]}");
		}
		// libraries, algorithms and data of the notices that are not separate files: compiled or embedded into the assemblies above, so there is no file hash to give
		HashSet<string> fileRows = new HashSet<string>(StringComparer.Ordinal);
		int n2 = 0;
		foreach (Notice n in notices)
		{
			string bomRef;
			string kind;
			string where;
			if (n.Files.Count > 0)
			{
				// shipped as files (the net48 support libraries): already listed above with their hash
				if (n.Files.Any(x => items.Values.Any(i => !i.Ours && Path.GetFileNameWithoutExtension(i.Name).Equals(x, StringComparison.OrdinalIgnoreCase))))
				{
					continue;
				}
			}
			n2++;
			bool runtimeRow = n.Name.IndexOf("runtime and base class libraries", StringComparison.OrdinalIgnoreCase) >= 0;
			bool bundled = runtimeRow || n.Use.IndexOf(RuntimeNotices.BundledMarker, StringComparison.OrdinalIgnoreCase) >= 0;
			kind = runtimeRow ? "framework" : (n.Version == "embedded data" ? "data" : "library");
			where = bundled ? "bundled inside terra.exe (its SHA-256 above covers it); no separate file"
				: n.Version == "embedded data" ? "embedded as a resource of a Terrain Builder assembly (the assembly's SHA-256 above covers it); no separate file"
				: "compiled into the Terrain Builder assemblies or used as a published method (see the notices); no separate file";
			bomRef = "notice:" + n2.ToString("000", CultureInfo.InvariantCulture);
			refs.Add(bomRef);
			comps.Append(first ? "\n" : ",\n");
			first = false;
			comps.Append("    {\"type\": ").Append(Q(kind)).Append(", \"bom-ref\": ").Append(Q(bomRef)).Append(", \"name\": ").Append(Q(Shorten(n.Name, 160))).Append(", \"version\": ").Append(Q(bundled && !string.IsNullOrEmpty(runtimeVersion) ? runtimeVersion : (n.Version.Length == 0 ? "unversioned" : Shorten(n.Version, 120))));
			comps.Append(", \"description\": ").Append(Q(Shorten(n.Use.Length == 0 ? n.Name : n.Use, 400)));
			comps.Append(", \"licenses\": [").Append(License(n.License.Length == 0 ? "not stated in the notices" : n.License)).Append(']');
			comps.Append(", \"properties\": [{\"name\": \"terra:hash\", \"value\": ").Append(Q(where)).Append('}');
			if (bundled)
			{
				// the licence text of the runtime travels with the package: its name and SHA-256 are recorded so that a change to it is found (SbomChecker, F13)
				comps.Append(", {\"name\": \"terra:licence-text\", \"value\": ").Append(Q(runtimeNoticesSha256 != null ? RuntimeNotices.NoticesFile + " (SHA-256 " + runtimeNoticesSha256 + ")" : "not in this package (a package without terra.exe carries no part of the runtime)")).Append('}');
			}
			comps.Append("]}");
		}
		string body = comps.ToString();
		string serial;
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(version + "\n" + body));
			h[6] = (byte)((h[6] & 0x0F) | 0x50);
			h[8] = (byte)((h[8] & 0x3F) | 0x80);
			string x = PackageBuilder.Hex(h).Substring(0, 32);
			serial = x.Substring(0, 8) + "-" + x.Substring(8, 4) + "-" + x.Substring(12, 4) + "-" + x.Substring(16, 4) + "-" + x.Substring(20, 12);
		}
		StringBuilder sb = new StringBuilder();
		sb.Append("{\n");
		sb.Append("  \"bomFormat\": \"CycloneDX\",\n");
		sb.Append("  \"specVersion\": \"").Append(Spec).Append("\",\n");
		sb.Append("  \"serialNumber\": \"urn:uuid:").Append(serial).Append("\",\n");
		sb.Append("  \"version\": 1,\n");
		sb.Append("  \"metadata\": {\n");
		sb.Append("    \"tools\": {\"components\": [{\"type\": \"application\", \"name\": \"terra package sbom\", \"version\": ").Append(Q(version)).Append(", \"description\": \"Made by the package builder from the files of the package folder and THIRD-PARTY-NOTICES.md. No time stamp is written so that the same package gives the same bytes.\"}]},\n");
		sb.Append("    \"component\": {\"type\": \"application\", \"bom-ref\": \"terrain-builder\", \"name\": \"Terrain Builder\", \"version\": ").Append(Q(version)).Append(", \"description\": \"Rhino 8 plug-in that builds verified solid terrain models from LiDAR and elevation data for any place on Earth\", \"licenses\": [{\"license\": {\"name\": \"All rights reserved; licence to be chosen by the owner (see LICENSE)\"}}],\n");
		sb.Append("      \"properties\": [{\"name\": \"terra:sbom-scope\", \"value\": ").Append(Q(Scope)).Append("}]}\n");
		sb.Append("  },\n");
		sb.Append("  \"components\": [").Append(body).Append("\n  ],\n");
		sb.Append("  \"dependencies\": [{\"ref\": \"terrain-builder\", \"dependsOn\": [");
		for (int i = 0; i < refs.Count; i++)
		{
			sb.Append(i == 0 ? "\n      " : ",\n      ").Append(Q(refs[i]));
		}
		sb.Append("\n    ]}]\n");
		sb.Append("}\n");
		return sb.ToString();
	}

	/// <summary>Reads every file under <paramref name="folder"/> (relative paths with forward slashes) and builds the SBOM.</summary>
	public static string BuildFromFolder(string folder, string version, string noticesMarkdown, string runtimeVersion = null)
	{
		string root = Path.GetFullPath(folder);
		List<KeyValuePair<string, byte[]>> files = new List<KeyValuePair<string, byte[]>>();
		foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
		{
			if (!IsProgramFile(f))
			{
				continue;
			}
			string rel = f.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');
			files.Add(new KeyValuePair<string, byte[]>(rel, File.ReadAllBytes(f)));
		}
		string rt = Path.Combine(root, RuntimeNotices.NoticesFile);
		return Build(files, version, noticesMarkdown, File.Exists(rt) ? PackageBuilder.Sha256(File.ReadAllBytes(rt)) : null, runtimeVersion);
	}

	private static string Shorten(string s, int n)
	{
		return s.Length <= n ? s : s.Substring(0, n - 3) + "...";
	}

	private static string License(string text)
	{
		string t = text.Trim();
		if (SpdxIds.Contains(t, StringComparer.Ordinal))
		{
			return "{\"license\": {\"id\": " + Q(t) + "}}";
		}
		return "{\"license\": {\"name\": " + Q(Shorten(t, 200)) + "}}";
	}

	private static string Q(string s)
	{
		StringBuilder sb = new StringBuilder("\"");
		foreach (char c in s)
		{
			switch (c)
			{
			case '"': sb.Append("\\\""); break;
			case '\\': sb.Append("\\\\"); break;
			case '\n': sb.Append("\\n"); break;
			case '\r': sb.Append("\\r"); break;
			case '\t': sb.Append("\\t"); break;
			default:
				if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
				else sb.Append(c);
				break;
			}
		}
		return sb.Append('"').ToString();
	}
}

/// <summary>The checks of the SBOM inside a package or an offline folder (P15, P16 for the packages; F12, F13 for the folder).</summary>
public static class SbomChecker
{
	/// <summary>Checks <c>sbom.cdx.json</c> against the files. <paramref name="files"/>: path to bytes of everything in the package. <paramref name="strictBothWays"/>: every component with a hash must also match a file (the offline folder); the .yak holds fewer files than the folder, so it only requires the reverse.</summary>
	public static List<PackageFinding> Check(IReadOnlyDictionary<string, byte[]> files, string missingCode, string badCode, bool strictBothWays, bool requireSbom = true)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		byte[] raw;
		if (!files.TryGetValue(SbomWriter.FileName, out raw))
		{
			// not required (a developer's quick package, the old tests): nothing is said; required (terra package check, check-folder): an error
			if (requireSbom)
			{
				f.Add(new PackageFinding(true, missingCode, "the package has no software bill of materials (" + SbomWriter.FileName + ")"));
			}
			return f;
		}
		Dictionary<string, List<string>> haveByHash = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		try
		{
			using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(raw)))
			{
				System.Text.Json.JsonElement root = doc.RootElement;
				if (!Str(root, "bomFormat").Equals("CycloneDX", StringComparison.Ordinal) || !Str(root, "specVersion").Equals(SbomWriter.Spec, StringComparison.Ordinal))
				{
					f.Add(new PackageFinding(true, badCode, SbomWriter.FileName + " is not a CycloneDX " + SbomWriter.Spec + " document"));
					return f;
				}
				if (!root.TryGetProperty("components", out System.Text.Json.JsonElement comps) || comps.ValueKind != System.Text.Json.JsonValueKind.Array || comps.GetArrayLength() == 0)
				{
					f.Add(new PackageFinding(true, badCode, SbomWriter.FileName + " lists no component"));
					return f;
				}
				int idx = 0;
				foreach (System.Text.Json.JsonElement c in comps.EnumerateArray())
				{
					idx++;
					string name = Str(c, "name");
					if (name.Length == 0 || Str(c, "version").Length == 0 || Str(c, "description").Length == 0)
					{
						f.Add(new PackageFinding(true, badCode, "SBOM component #" + idx.ToString(CultureInfo.InvariantCulture) + " (" + name + ") has no name, version or purpose"));
					}
					bool lic = false;
					if (c.TryGetProperty("licenses", out System.Text.Json.JsonElement ls) && ls.ValueKind == System.Text.Json.JsonValueKind.Array)
					{
						foreach (System.Text.Json.JsonElement l in ls.EnumerateArray())
						{
							if (l.TryGetProperty("license", out System.Text.Json.JsonElement lo) && (Str(lo, "id").Length > 0 || Str(lo, "name").Length > 0))
							{
								lic = true;
							}
						}
					}
					if (!lic)
					{
						f.Add(new PackageFinding(true, badCode, "SBOM component " + name + " has no licence"));
					}
					if (c.TryGetProperty("hashes", out System.Text.Json.JsonElement hs) && hs.ValueKind == System.Text.Json.JsonValueKind.Array)
					{
						foreach (System.Text.Json.JsonElement h in hs.EnumerateArray())
						{
							string hv = Str(h, "content");
							if (Str(h, "alg").Equals("SHA-256", StringComparison.Ordinal) && hv.Length == 64)
							{
								List<string> l;
								if (!haveByHash.TryGetValue(hv, out l)) haveByHash[hv] = l = new List<string>();
								l.Add(name);
							}
						}
					}
				}
			}
		}
		catch (System.Text.Json.JsonException ex)
		{
			f.Add(new PackageFinding(true, badCode, SbomWriter.FileName + " cannot be read: " + ex.Message));
			return f;
		}
		// the licence text of the runtime named in the SBOM is the file that is in the package
		byte[] rtText;
		string sbomText = Encoding.UTF8.GetString(raw);
		int at = sbomText.IndexOf(RuntimeNotices.NoticesFile + " (SHA-256 ", StringComparison.Ordinal);
		if (at >= 0)
		{
			string claimed = sbomText.Substring(at + (RuntimeNotices.NoticesFile + " (SHA-256 ").Length, 64);
			if (files.TryGetValue(RuntimeNotices.NoticesFile, out rtText))
			{
				if (!string.Equals(PackageBuilder.Sha256(rtText), claimed, StringComparison.Ordinal))
				{
					f.Add(new PackageFinding(true, badCode, RuntimeNotices.NoticesFile + " does not match the SHA-256 the SBOM records for it: the licence text of the runtime was changed"));
				}
			}
			else if (strictBothWays)
			{
				f.Add(new PackageFinding(true, badCode, "the SBOM names " + RuntimeNotices.NoticesFile + " and the folder does not hold it"));
			}
		}
		HashSet<string> fileHashes = new HashSet<string>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, byte[]> e in files.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			if (!SbomWriter.IsProgramFile(e.Key))
			{
				continue;
			}
			string sha = PackageBuilder.Sha256(e.Value);
			fileHashes.Add(sha);
			if (!haveByHash.ContainsKey(sha))
			{
				f.Add(new PackageFinding(true, badCode, "the SBOM has no component for " + e.Key + " (SHA-256 " + sha.Substring(0, 16) + "...): the file was changed after the SBOM was made, or it is missing from it"));
			}
		}
		if (strictBothWays)
		{
			foreach (KeyValuePair<string, List<string>> h in haveByHash.OrderBy(x => x.Key, StringComparer.Ordinal))
			{
				if (!fileHashes.Contains(h.Key))
				{
					f.Add(new PackageFinding(true, badCode, "the SBOM lists " + h.Value[0] + " with a SHA-256 that matches no file of the folder"));
				}
			}
		}
		return f;
	}

	private static string Str(System.Text.Json.JsonElement e, string name)
	{
		return e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty(name, out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() ?? "" : "";
	}
}
