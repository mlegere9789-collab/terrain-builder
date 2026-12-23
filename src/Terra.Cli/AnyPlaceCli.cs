using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Terra.Install;

/// <summary>terra place | providers | tiles | package: the data finder and the installer without Rhino.</summary>
internal static class AnyPlaceCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static int Run(string[] a)
	{
		try
		{
			if (Array.IndexOf(a, "--lang") >= 0)
			{
				Localization.French = Opt(a, "--lang", "en").StartsWith("fr", StringComparison.OrdinalIgnoreCase);
			}
			switch (a[0])
			{
			case "place":
				return Place(a);
			case "providers":
				return Providers(a);
			case "tiles":
				return Tiles(a);
			default:
				return Package(a);
			}
		}
		catch (TerraException ex)
		{
			Console.Error.WriteLine(ex.Msg.ToString());
			if (ex.Msg.Code == "E1041" && !Flag(a, "--online"))
			{
				// the message says "tick Online place search": the command line has no box
				Console.Error.WriteLine(Localization.T("cli.place.online"));
			}
			return 2;
		}
	}

	private static string Opt(string[] a, string name, string dflt)
	{
		int i = Array.IndexOf(a, name);
		return i < 0 || i + 1 >= a.Length ? dflt : a[i + 1];
	}

	private static bool Flag(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	/// <summary>The positional words after the verb, without options and their values.</summary>
	private static string Text(string[] a, int skip, params string[] optionsWithValue)
	{
		List<string> words = new List<string>();
		for (int i = skip; i < a.Length; i++)
		{
			if (a[i].StartsWith("--", StringComparison.Ordinal))
			{
				if (optionsWithValue.Contains(a[i]))
				{
					i++;
				}
				continue;
			}
			words.Add(a[i]);
		}
		return string.Join(" ", words);
	}

	private static ProviderKind KindOf(string s)
	{
		switch ((s ?? "").ToLowerInvariant())
		{
		case "lidar":
			return ProviderKind.Lidar;
		case "buildings":
			return ProviderKind.Buildings;
		case "imagery":
		case "images":
			return ProviderKind.Imagery;
		default:
			return ProviderKind.Dem;
		}
	}

	private static int Place(string[] a)
	{
		if (a.Length >= 2 && a[1] == "matrix")
		{
			Console.Write(PlaceMatrix.ToMarkdown());
			return 0;
		}
		string nearText = Opt(a, "--near", "");
		if (nearText.Length > 0)
		{
			return PlaceNear(nearText, Opt(a, "--within", "500"));
		}
		string text = Text(a, 1, "--side", "--lang", "--crs");
		if (text.Length == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra place <place or position> [--side 500] [--online] [--pick N] [--crs EPSG:xxxx | --auto] [--lang fr]\n       terra place --near \"lat, lon\" [--within 500] [--lang fr]\n       terra place matrix");
			return 2;
		}
		double side = double.Parse(Opt(a, "--side", "500"), Inv);
		bool online = Flag(a, "--online");
		PlaceFix fix;
		using (HttpClientGet http = new HttpClientGet(null, null, NetPurpose.PlaceSearch, () => online))
		{
			try
			{
				fix = PlaceResolver.ResolveAsync(text, new ResolveOptions { OnlineAllowed = online, Http = http, French = Localization.French }).GetAwaiter().GetResult();
			}
			catch (TerraException ex) when (ex.Msg.Code == "E1410")
			{
				// several places or countries fit: list them, take the one named by --pick N, never one by size
				IReadOnlyList<PlaceChoice> choices = PlaceParser.Choices(text);
				string pick = Opt(a, "--pick", "");
				int n;
				if (choices.Count < 2 || pick.Length == 0 || !int.TryParse(pick, NumberStyles.Integer, Inv, out n) || n < 1 || n > choices.Count)
				{
					Console.Error.WriteLine(ex.Msg.ToString());
					for (int i = 0; i < choices.Count; i++)
					{
						Console.Error.WriteLine((i + 1).ToString(Inv) + ") " + choices[i].Display + "  [" + choices[i].Typed + "]");
					}
					Console.Error.WriteLine(Localization.T("cli.place.pick"));
					return 2;
				}
				fix = choices[n - 1].Fix;
			}
		}
		PlacePlan plan = PlacePlan.For(fix, side);
		Console.WriteLine(plan.StatusLine(Localization.French));
		string nearest = plan.NearestLine(Localization.French);
		if (nearest.Length > 0)
		{
			Console.WriteLine(nearest);
		}
		Console.WriteLine(plan.Describe(Localization.French));
		foreach (Msg w in plan.Warnings)
		{
			Console.WriteLine(w.ToString());
		}
		string crs = Opt(a, "--crs", "");
		if (crs.Length > 0 || Flag(a, "--auto"))
		{
			PlaceArea area = PlaceWorkflow.AreaFor(fix, side, crs, "", Flag(a, "--auto"));
			foreach (Msg n in area.Notes)
			{
				Console.WriteLine(n.ToString());
			}
			Console.WriteLine("AOI " + side.ToString("0.###", Inv) + " m square in " + area.Crs.Epsg + ": " + area.Aoi.XMin.ToString("0.00", Inv) + "," + area.Aoi.YMin.ToString("0.00", Inv) + "," + area.Aoi.XMax.ToString("0.00", Inv) + "," + area.Aoi.YMax.ToString("0.00", Inv));
			string jobPath = Opt(a, "--job", "");
			if (jobPath.Length > 0)
			{
				Job job = File.Exists(jobPath) ? Terra.Pipeline.TerraApi.LoadJob(jobPath) : new Job();
				PlaceWorkflow.Record(job, fix, text, side, area, true);
				File.WriteAllText(jobPath, job.ToJson());
				Console.WriteLine("written to " + jobPath);
			}
		}
		else
		{
			Console.WriteLine(Localization.T("place.nocrs"));
		}
		if (fix.Kind == PlaceKind.Online)
		{
			Console.WriteLine(GeocoderOptions.AttributionText);
		}
		return 0;
	}

	/// <summary>terra place --near "lat, lon": the populated place nearest to a position, from the offline list ("2.1 km SW of Name, Region"); the position can be typed in any form the place box reads.</summary>
	private static int PlaceNear(string text, string withinText)
	{
		double within;
		if (!double.TryParse(withinText, NumberStyles.Float, Inv, out within) || within <= 0.0 || within > 20000.0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra place --near \"lat, lon\" [--within 500]   (kilometres, 1 to 20000)");
			return 2;
		}
		PlaceFix fix = PlaceParser.Parse(text);
		NearestPlaceResult r = NearestPlace.Find(fix.Lat, fix.Lon, within);
		string pos = fix.Lat.ToString("F5", Inv) + ", " + fix.Lon.ToString("F5", Inv);
		bool french = Localization.French;
		if (r == null)
		{
			Console.WriteLine(pos + " - " + (french ? "aucun lieu habité à moins de " : "no populated place within ") + within.ToString("0.###", Inv) + " km");
			return 1;
		}
		Console.WriteLine(pos + " - " + (french ? "lieu habité le plus proche : " : "nearest place: ") + NearestPlace.Describe(r, french));
		return 0;
	}

	private static int Providers(string[] a)
	{
		string country = Opt(a, "--country", "").ToUpperInvariant();
		string kind = Opt(a, "--kind", "");
		bool json = Flag(a, "--json");
		string near = Opt(a, "--near", "");
		if (near.Length > 0)
		{
			return ProvidersNear(near, Opt(a, "--side", "500"));
		}
		IEnumerable<Provider> list = ProviderRegistry.All;
		if (country.Length > 0)
		{
			list = list.Where(p => p.Countries.Contains(country, StringComparer.OrdinalIgnoreCase) || p.IsWorldWide);
		}
		if (kind.Length > 0)
		{
			ProviderKind k = KindOf(kind);
			list = list.Where(p => p.Supplies(k));
		}
		list = list.OrderBy(p => p.IsWorldWide ? 1 : 0).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
		if (json)
		{
			Console.WriteLine(JsonSerializer.Serialize(list.Select(p => new { p.Id, p.Name, p.Countries, p.Kinds, p.Access, p.Endpoint, p.Crs, p.ResolutionM, p.Licence, p.Credit, p.Checked }), new JsonSerializerOptions { WriteIndented = true }));
			return 0;
		}
		foreach (Provider p in list)
		{
			Console.WriteLine(p.Id.PadRight(36) + " " + string.Join("+", p.Kinds).PadRight(22) + " " + p.Access.PadRight(10) + " " + (p.Checked.Length > 0 ? "checked " + p.Checked : "from documentation") + " | " + p.Name);
		}
		Console.WriteLine(list.Count().ToString(Inv) + " providers");
		return 0;
	}

	/// <summary>The providers listed for a place, per kind, in the order the panel and the wizard show them: the region's (state or territory) first, then the country's, then the world-wide ones.</summary>
	private static int ProvidersNear(string place, string sideText)
	{
		PlaceFix fix = PlaceParser.Parse(place);
		double side = double.Parse(sideText, Inv);
		PlacePlan plan = PlacePlan.For(fix, side);
		Console.WriteLine(plan.Describe(Localization.French));
		return 0;
	}

	private static int Tiles(string[] a)
	{
		string id = Opt(a, "--provider", "");
		Provider p = ProviderRegistry.ById(id);
		string text = Text(a, 1, "--provider", "--side", "--kind", "--out", "--cache", "--folder", "--lang");
		if (p == null || text.Length == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra tiles <place or position> --provider <id> [--side 500] [--online] [--download --folder dir] [--out tiles.json] [--cache dir]\n       (terra providers lists the ids)");
			return 2;
		}
		double side = double.Parse(Opt(a, "--side", "500"), Inv);
		bool online = Flag(a, "--online");
		NetworkGate.SetOnlineDataSource(() => online);
		PlaceFix fix = PlaceParser.Parse(text);
		GeoBox area = GeoBox.Around(fix.Lat, fix.Lon, side, side);
		ProviderKind kind = Opt(a, "--kind", "").Length > 0 ? KindOf(Opt(a, "--kind", "")) : ProviderKind.None;
		TileSelection sel;
		using (HttpClientGet http = new HttpClientGet(null, ProviderHosts.RedirectAllowed))
		{
			SelectionContext ctx = new SelectionContext { OnlineAllowed = online, Http = http, CacheDir = Opt(a, "--cache", "") };
			sel = TileSelector.SelectAsync(p, area, ctx, default(System.Threading.CancellationToken), kind).GetAwaiter().GetResult();
		}
		foreach (Msg w in sel.Warnings)
		{
			Console.WriteLine(w.ToString());
		}
		Console.WriteLine(PlaceWorkflow.DescribeSelection(sel, Localization.French));
		foreach (TileRef t in sel.Tiles)
		{
			Console.WriteLine(t.Id + "  " + (t.SizeBytes >= 0 ? t.SizeBytes.ToString(Inv) + " bytes" : "size unknown") + "  " + t.Url);
		}
		string outPath = Opt(a, "--out", "");
		if (outPath.Length > 0)
		{
			File.WriteAllText(outPath, JsonSerializer.Serialize(new { provider = p.Id, credit = p.Credit, licence = p.Licence, tiles = sel.Tiles.Select(t => new { t.Id, t.Url, t.SizeBytes, t.Sha256, t.Date, t.Crs }) }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
			Console.WriteLine("written to " + outPath);
		}
		if (Flag(a, "--download"))
		{
			if (!online)
			{
				Console.WriteLine(AnyPlaceMessages.W1044("").ToString());
				return 2;
			}
			string folder = Opt(a, "--folder", PlaceWorkflow.DataFolder(Directory.GetCurrentDirectory(), fix, p));
			IReadOnlyList<DownloadOutcome> r;
			using (HttpBlobGet blob = new HttpBlobGet())
			{
				r = TileDownloader.DownloadAsync(sel.Tiles, new DownloadSettings { OnlineAllowed = online, Http = blob, Folder = folder, OnProgress = pr => Console.Error.Write("\r" + pr.Index.ToString(Inv) + "/" + pr.Count.ToString(Inv) + " " + pr.File + "   ") }).GetAwaiter().GetResult();
			}
			Console.Error.WriteLine();
			foreach (DownloadOutcome o in r)
			{
				Console.WriteLine(o.State.ToString().PadRight(12) + " " + TileDownloader.StoreName(o.Tile) + (o.Sha256.Length > 0 ? "  sha256 " + o.Sha256 : "") + (o.Problem != null ? "  " + o.Problem : ""));
			}
			Console.WriteLine(Credit.Line(string.Join("; ", ProviderRegistry.Credits(new[] { p }))));
			return r.All(o => o.State == DownloadState.Downloaded || o.State == DownloadState.AlreadyHave) ? 0 : 2;
		}
		return 0;
	}

	private static int Package(string[] a)
	{
		string verb = a.Length > 1 ? a[1] : "help";
		switch (verb)
		{
		case "diagnose":
		{
			// the start-up report for a folder of Terrain Builder files (use it when Rhino could not load the plug-in: docs/APP_CONTROL.md)
			string folder = a.Length > 2 && !a[2].StartsWith("--", StringComparison.Ordinal) ? a[2] : "";
			if (folder.Length == 0 || !Directory.Exists(folder))
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package diagnose <folder with TerrainBuilder.rhp and Terra.*.dll> [--lang en|fr]");
				return 2;
			}
			Console.Write(PackageSigning.DiagnoseFolder(folder, a.Contains("--fr") || Localization.French));   // --fr stays accepted; the global --lang fr does the same (QC12-12)
			return 0;
		}
		case "docs":
		{
			// the texts at the root of the offline package, generated from this version: README.md, README.fr.md, manifest.yml, manual.en.html, manual.fr.html (QC-4 M-2)
			string outFolder = Opt(a, "--out", "");
			if (outFolder.Length == 0)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package docs --out <folder> [--version <the product version>] [--url https://...]");
				return 2;
			}
			foreach (string written in PackageDocs.Write(outFolder, Opt(a, "--version", ProductVersion.Short), ProductVersion.Full, Opt(a, "--url", "https://example.invalid/terrain-builder")))
			{
				Console.WriteLine(written);
			}
			return 0;
		}
		case "sbom":
		{
			// the software bill of materials (CycloneDX 1.5 JSON) of an offline package folder: made from its files and from THIRD-PARTY-NOTICES.md
			string folder = Opt(a, "--folder", "");
			string notices = Opt(a, "--notices", "");
			string output = Opt(a, "--out", "");
			if (folder.Length == 0 || notices.Length == 0 || !Directory.Exists(folder) || !File.Exists(notices))
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package sbom --folder <offline folder> --notices <THIRD-PARTY-NOTICES.md> [--version <the product version>] [--runtime-version <version of the .NET runtime inside terra.exe>] [--out <file; default: <folder>/sbom.cdx.json>]");
				return 2;
			}
			try
			{
				string json = SbomWriter.BuildFromFolder(folder, Opt(a, "--version", ProductVersion.Short), File.ReadAllText(notices, Encoding.UTF8), Opt(a, "--runtime-version", null));
				string target = output.Length > 0 ? output : Path.Combine(folder, SbomWriter.FileName);
				File.WriteAllText(target, json, new UTF8Encoding(false));
				Console.WriteLine(target + " (CycloneDX " + SbomWriter.Spec + ", " + json.Split('\n').Count(x => x.StartsWith("    {\"type\"", StringComparison.Ordinal)).ToString(Inv) + " components)");
				return 0;
			}
			catch (InvalidDataException ex)
			{
				Console.Error.WriteLine(ex.Message);
				return 2;
			}
		}
		case "manifest":
			Console.Write(TerrainManifest.For(Opt(a, "--version", ProductVersion.Short), Opt(a, "--url", "https://example.invalid/terrain-builder")).ToYaml());
			return 0;
		case "build":
		{
			string build = Opt(a, "--build-dir", "");
			string outDir = Opt(a, "--out", ".");
			if (build.Length == 0)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package build --build-dir <folder with net48/ net7.0/ [net8.0/]> [--version <the product version>] [--out dir] [--url https://...] [--icon icon.png] [--license LICENSE] [--notices THIRD-PARTY-NOTICES.md] [--sbom sbom.cdx.json] [--docs dir] [--start-here dir]");
				return 2;
			}
			PackageSpec spec = new PackageSpec { Manifest = TerrainManifest.For(Opt(a, "--version", ProductVersion.Short), Opt(a, "--url", "https://example.invalid/terrain-builder")), BuildDir = build, IconFile = Opt(a, "--icon", "") };
			if (spec.IconFile.Length == 0)
			{
				spec.Manifest.Icon = "";
			}
			// the licence text of the product goes into the package: the file named by --license, else the LICENSE of the build folder (the offline folder has one at its root)
			string license = Opt(a, "--license", "");
			if (license.Length == 0 && File.Exists(Path.Combine(build, "LICENSE")))
			{
				license = Path.Combine(build, "LICENSE");
			}
			if (license.Length > 0)
			{
				if (!File.Exists(license))
				{
					Console.Error.WriteLine("the licence file does not exist: " + license);
					return 2;
				}
				spec.Extras["LICENSE"] = license;
			}
			string notices = Opt(a, "--notices", "");
			if (notices.Length > 0)
			{
				spec.Extras["THIRD-PARTY-NOTICES.md"] = notices;
			}
			// the software bill of materials made for this build (terra package sbom): shipped inside the package and listed in its SHA256SUMS
			string sbom = Opt(a, "--sbom", "");
			if (sbom.Length > 0)
			{
				if (!File.Exists(sbom))
				{
					Console.Error.WriteLine("the SBOM file does not exist: " + sbom);
					return 2;
				}
				spec.Extras[SbomWriter.FileName] = sbom;
			}
			string docs = Opt(a, "--docs", "");
			if (docs.Length > 0 && Directory.Exists(docs))
			{
				foreach (string f in Directory.GetFiles(docs, "*", SearchOption.AllDirectories))
				{
					spec.Extras["docs/" + f.Substring(docs.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/')] = f;
				}
			}
			// the easy guide (English and French) goes at the root of the package, where a person who opens it looks first
			string startHere = Opt(a, "--start-here", "");
			if (startHere.Length > 0)
			{
				foreach (string g in new[] { "START_HERE.md", "START_HERE.fr.md" })
				{
					string gp = Path.Combine(startHere, g);
					if (File.Exists(gp))
					{
						spec.Extras[g] = gp;
					}
				}
			}
			string yak = Path.Combine(outDir, PackageBuilder.YakFileName(spec));
			string rhi = Path.Combine(outDir, PackageBuilder.RhiFileName(spec));
			string h1 = PackageBuilder.Write(spec, yak);
			string h2 = PackageBuilder.Write(spec, rhi);
			File.WriteAllText(Path.Combine(outDir, "SHA256SUMS"), h1 + "  " + Path.GetFileName(yak) + "\n" + h2 + "  " + Path.GetFileName(rhi) + "\n", new UTF8Encoding(false));
			Console.WriteLine(yak + "\n" + rhi + "\nSHA256SUMS written");
			return CheckOne(yak, false, false, sbom.Length > 0) + CheckOne(rhi, false, false, sbom.Length > 0) == 0 ? 0 : 2;
		}
		case "check":
		{
			bool publish = Flag(a, "--publish");
			bool requireSigned = Flag(a, "--require-signed");
			int bad = 0;
			foreach (string f in a.Skip(2).Where(x => !x.StartsWith("--", StringComparison.Ordinal)))
			{
				bad += CheckOne(f, publish, requireSigned, !Flag(a, "--no-sbom"));
			}
			return bad == 0 ? 0 : 2;
		}
		case "check-folder":
		{
			// the offline folder of the package: runnable entry for every OS, no native program of the build machine, guides that name the entry, no build-machine path in any file,
			// SHA256SUMS.txt read and matched file by file, every file a package must hold present, the licence text of the runtime inside terra.exe shipped
			string folder = a.Skip(2).FirstOrDefault(x => !x.StartsWith("--", StringComparison.Ordinal) && x != Opt(a, "--build-root", "\u0001") && x != Opt(a, "--sums-sha256", "\u0001") && x != Opt(a, "--runtime-pack", "\u0001"));
			if (folder == null)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package check-folder <offline folder> [--sums-sha256 <SHA-256 of SHA256SUMS.txt from the release page>] [--build-root <folder the package was built from>] [--runtime-pack <folder of the runtime package's libraries>] [--no-exe] [--no-sbom]");
				return 2;
			}
			Terra.Install.FolderCheckOptions options = new Terra.Install.FolderCheckOptions { RequireChecksums = true, ExpectedSumsSha256 = Opt(a, "--sums-sha256", null) };
			string pack = Opt(a, "--runtime-pack", null);
			if (!string.IsNullOrEmpty(pack))
			{
				if (!Directory.Exists(pack))
				{
					Console.Error.WriteLine("terra: --runtime-pack " + pack + " is not a folder");
					return 2;
				}
				options.RuntimePackAssemblies = new HashSet<string>(Directory.GetFiles(pack, "*.dll").Select(Path.GetFileName), StringComparer.Ordinal);
			}
			List<Terra.Install.PackageFinding> findings = Terra.Install.OfflineFolderChecker.Check(folder, Terra.Install.OfflineFolderChecker.DefaultForbidden(Opt(a, "--build-root", "")), !Flag(a, "--no-exe"), !Flag(a, "--no-sbom"), options);
			foreach (Terra.Install.PackageFinding finding in findings)
			{
				Console.WriteLine((finding.Error ? "ERROR " : "note  ") + finding.Code + " " + finding.Text);
			}
			Console.WriteLine(findings.Any(x => x.Error) ? "offline folder: NOT ready to ship" : "offline folder: complete, every file matches SHA256SUMS.txt, runnable on Windows, macOS and Linux; no build-machine path in any file");
			return findings.Any(x => x.Error) ? 2 : 0;
		}
		case "install":
		{
			string pkg = a.Skip(2).FirstOrDefault(x => !x.StartsWith("--", StringComparison.Ordinal) && x != Opt(a, "--root", "\u0001"));
			if (pkg == null)
			{
				Console.Error.WriteLine(CliHelp.UsagePrefix + "terra package install <file.yak|file.rhi> [--root packages-folder] [--keep-old]");
				return 2;
			}
			string root = Opt(a, "--root", LocalInstaller.DefaultPackagesRoot());
			InstallResult r = LocalInstaller.Install(pkg, root, Flag(a, "--keep-old"));
			Console.WriteLine("installed " + r.Version + " into " + r.Folder + (r.RemovedVersions.Count > 0 ? "; removed " + string.Join(", ", r.RemovedVersions) : "") + ". Restart Rhino.");
			return 0;
		}
		case "uninstall":
		{
			string root = Opt(a, "--root", LocalInstaller.DefaultPackagesRoot());
			bool gone = LocalInstaller.Uninstall(root, TerrainManifest.PackageName, Opt(a, "--version", null));
			Console.WriteLine(gone ? "removed" : "nothing to remove");
			return 0;
		}
		case "status":
		{
			string root = Opt(a, "--root", LocalInstaller.DefaultPackagesRoot());
			Console.WriteLine(root + ": " + (LocalInstaller.InstalledVersions(root, TerrainManifest.PackageName).DefaultIfEmpty("no version installed").Aggregate((x, y) => x + ", " + y)));
			return 0;
		}
		default:
			Console.WriteLine(CliHelp.UsageText("package"));
			return verb == "help" ? 0 : 1;
		}
	}

	private static int CheckOne(string file, bool publish, bool requireSigned = false, bool requireSbom = false)
	{
		PackageReport r = PackageChecker.Check(file, publish, null, requireSigned, requireSbom);
		foreach (PackageFinding f in r.Findings)
		{
			Console.WriteLine(Path.GetFileName(file) + ": " + f);
		}
		Console.WriteLine(Path.GetFileName(file) + ": " + (r.Ok ? "OK" : "FAILED") + " (" + r.Entries.Count.ToString(Inv) + " files, " + (r.UncompressedBytes / 1048576.0).ToString("0.#", Inv) + " MB)");
		return r.Ok ? 0 : 1;
	}
}
