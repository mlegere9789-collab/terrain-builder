using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Intent;

/// <summary>One command of the terra tool: its name, the group it is listed under and its usage lines (the words of the summary are in the string table under cli.verb.&lt;name&gt;).</summary>
internal sealed record CliVerb(string Name, string Group, string[] Usage);

/// <summary>terra help, terra help &lt;command&gt;, terra --help, terra &lt;command&gt; --help, terra --version; the one language flag; the clean message and usage printed instead of a stack trace when a command line is wrong.</summary>
internal static class CliHelp
{
	public static readonly string[] Groups = { "data", "build", "draw", "place", "world", "tools", "dev" };

	public static readonly IReadOnlyList<CliVerb> Verbs = new CliVerb[]
	{
		new CliVerb("ingest", "data", new[] { "terra ingest <files or folders>" }),
		new CliVerb("audit", "data", new[] { "terra audit <files or folders> [--crs EPSG:n] [--vertical-unit m|usft|ft] [--vertical EPSG:n] [--set Input.TextColumns=x,y,z,class] [--masks dir] [--out folder|file.html]   ({cli.note.audit})" }),
		new CliVerb("points", "data", new[] { "terra points <point-cloud files> [--bbox xmin,ymin,xmax,ymax] [--classes 2,66,9] [--crs EPSG:n] [--out file]" }),
		new CliVerb("crop", "data", new[] { "terra crop --in <folder> --bbox xmin,ymin,xmax,ymax --out file.tif" }),
		new CliVerb("download", "data", new[] { "terra download --bbox xmin,ymin,xmax,ymax --crs EPSG:n|4326 [--provider id] --out <dir> [--product pointcloud|mnt|mns|mnh|imagery] [--list] [--online] [--cache <dir>]   ({cli.note.download})" }),
		new CliVerb("imagery", "data", new[] { "terra imagery --bbox xmin,ymin,xmax,ymax --out folder [--resolution 0.5] [--crs EPSG:n] [--offline] [--list]" }),
		new CliVerb("crs", "data", new[] { "terra crs info <crs>", "terra crs suggest <files or folders> [--place \"lat, lon\"] [--max 5]", "terra crs transform <from> <to> [x y [z]] [options]" }),
		new CliVerb("build", "build", new[] { "terra build job.terrajob [--crs EPSG:n] [--vertical-unit m|usft|ft] [--out dir] [--export contour-dxf,shp,geojson] [--set Path=value]..." }),
		new CliVerb("export", "build", new[] { "terra export job.terrajob [--format obj,stl,step,geotiff] [--out dir] [--units mm|m|ft]" }),
		new CliVerb("rebuild-compare", "build", new[] { "terra rebuild-compare job.terrajob [--hash sha256]" }),
		new CliVerb("report", "build", new[] { "terra report job.terrajob [--out dir] [--report-format html,pdf,json] [--lang en|fr]", "terra report --site (--lat N --lon N | --place \"Valparaiso, Chile\") [options of terra env]" }),
		new CliVerb("estimate", "build", new[] { "terra estimate job.terrajob" }),
		new CliVerb("sensitivity", "build", new[] { "terra sensitivity job.terrajob" }),
		new CliVerb("redetail", "build", new[] { "terra redetail job.terrajob --e metres [--region xmin,ymin,xmax,ymax | --circle cx,cy,r | --polygon x,y;x,y;...] [--name text]" }),
		new CliVerb("batch", "build", new[] { "terra batch <folder|list.txt|job.terrajob...> [--out dir] [--export obj,stl] [--summary file] [--recursive] [--stop-on-error] [--jobs N]" }),
		new CliVerb("serve", "build", new[] { "terra serve [--port N] [--host 127.0.0.1] [--token text] [--root dir]" }),
		new CliVerb("preset", "build", new[] { "terra preset export <job> <file.terrapreset>", "terra preset import <file.terrapreset> <job>", "terra preset show <file.terrapreset>" }),
		new CliVerb("options", "build", new[] { "terra options [--lang en|fr] [--set Path=value] [--out file]   ({cli.note.options})" }),
		new CliVerb("manual", "build", new[] { "terra manual [--lang en|fr] [--out file.html]" }),
		new CliVerb("recent", "build", new[] { "terra recent list|add|pin|unpin|remove <path> [--kind folder|job] [--store file]", "terra recent clear [--all]" }),
		new CliVerb("aoi", "build", new[] { "terra aoi list|add|remove|use|stats <job> ...", "terra aoi import <file.shp|file.geojson> [--crs EPSG:4326] [--job job.terrajob [--name N]]", "terra aoi area list|add|remove <job> ..." }),
		new CliVerb("contours", "draw", new[] { "terra contours job.terrajob [--out dir] [--interval m] [--index n] [--start m] [--dxf [file]] [--dxf-version v] [--shp [file]] [--geojson [file]] [--geojson-native [file]] [--svg [file]]" }),
		new CliVerb("profile", "draw", new[] { "terra profile job.terrajob (--from x,y --to x,y | --path x,y;x,y;...) [--vexag N] [--csv [file]] [--dxf [file]] [--svg [file]]" }),
		new CliVerb("section", "draw", new[] { "terra section job.terrajob [--vexag N] [--dxf-version v] [--save]" }),
		new CliVerb("spot", "draw", new[] { "terra spot job.terrajob [--max N] [--prominence m] [--pit-prominence m] [--separation m] [--user x,y] [--csv [file]] [--dxf [file]] [--geojson [file]] [--geojson-native [file]]" }),
		new CliVerb("curvature", "draw", new[] { "terra curvature job.terrajob [--kind name] [--method name] [--tif [file]]" }),
		new CliVerb("grid", "draw", new[] { "terra grid job.terrajob [--grid-interval m] [--crosses] [--km] [--dxf [file]] [--svg [file]]" }),
		new CliVerb("footprint", "draw", new[] { "terra footprint job.terrajob --file footprint.shp [--csv [file]]" }),
		new CliVerb("rampcheck", "draw", new[] { "terra rampcheck job.terrajob [--ramp name | --ramp-json file] [--classes N] [--zmin m] [--zmax m] [--json [file]] [--svg [file]]" }),
		new CliVerb("style", "draw", new[] { "terra style list", "terra style export <name> <file.terrastyle>", "terra style validate <file.terrastyle>", "terra style apply <file.terrastyle> <job.terrajob>" }),
		new CliVerb("underbuilding", "draw", new[] { "terra underbuilding job.terrajob [options]   ({cli.note.underbuilding})" }),
		new CliVerb("place", "place", new[] { "terra place <place or position> [--side 500] [--online] [--crs EPSG:xxxx | --auto] [--lang en|fr]", "terra place --near \"lat, lon\" [--within 500]   (the populated place nearest to a position, offline)", "terra place matrix" }),
		new CliVerb("providers", "place", new[] { "terra providers [--country XX] [--kind lidar|elevation|buildings|imagery] [--json]", "terra providers --near <place or position> [--side 500]   (the list for that place: the state or territory first, then the country, then world-wide)" }),
		new CliVerb("tiles", "place", new[] { "terra tiles <place or position> --provider <id> [--side 500] [--online] [--download --folder dir] [--out tiles.json] [--cache dir]" }),
		new CliVerb("lookup", "place", new[] { "terra lookup <position> [--size 100] [--job job.terrajob]", "terra lookup --place \"Valparaiso, Chile\" --online [--pick N]   ({cli.note.lookup})" }),
		new CliVerb("origin", "place", new[] { "terra origin (--job file.terrajob | --aoi xmin,ymin,xmax,ymax) --mode sw|center|picked|custom|raw [--round 100] [--x X --y Y --z Z] [--write]" }),
		new CliVerb("height", "place", new[] { "terra height <lon> <lat> <z> [--to-ellipsoidal] [--model EPSG:n | --grid file | --method id]   ({cli.note.height1})", "terra height --list <lon> <lat>   ({cli.note.height2})" }),
		new CliVerb("grids", "place", new[] { "terra grids list --lon X --lat Y   ({cli.note.grids1})", "terra grids get <file> --online   ({cli.note.grids2})", "terra grids path   ({cli.note.grids3})" }),
		new CliVerb("datumnotes", "place", new[] { "terra datumnotes [--lon X --lat Y] [--horizontal EPSG:n --vertical EPSG:n] [--mode as-supplied|ellipsoidal-to-orthometric|orthometric-to-ellipsoidal] [--lang en|fr]   ({cli.note.datumnotes})" }),
		new CliVerb("city", "world", new[] { "terra city FILE.laz... [--crs EPSG:n] [--lod 1|2] [--classes auto|file|self] [--out city.json] [--export cityjson|ifc|obj|gltf|glb|dxf PATH] [--update city.json] [--lang en|fr]" }),
		new CliVerb("env", "world", new[] { "terra env (--lat N --lon N | --place \"Valparaiso, Chile\") [--elevation M] [--zone ZONE] [--online | --offline] [--cache DIR] [--topics all|weather,climate,soil,hazards,elevation] [--units metric|imperial] [--format html|text|json|all] [--out DIR] [--lang en|fr]", "terra env providers [--lang en|fr]" }),
		new CliVerb("materials", "world", new[] { "terra materials list [--lang en|fr] [--category Roof] [--search brick]", "terra materials bake <id> (<folder> | --out folder)", "terra materials ask \"<request>\"", "terra materials sky <id> <file.hdr>" }),
		new CliVerb("render", "world", new[] { "terra render image|export|animate|modes|panorama|batch|walkthrough [--lat N --lon N] [--date yyyy-MM-dd] [--time HH:mm] [--quality draft|good|best] [--width px] [--lang en|fr]" }),
		new CliVerb("do", "world", new[] { "terra do \"request\" [--lang en|fr] [--today yyyy-MM-dd] [--site lat,lon] [--select person|tree|lawn|building|wall|roof] [--trace]" }),
		new CliVerb("package", "tools", new[] { "terra package build --build-dir <folder with net48/ net7.0/ [net8.0/]> [--version 1.0.2] [--out dir] [--url https://...] [--icon icon.png] [--license LICENSE] [--notices THIRD-PARTY-NOTICES.md] [--sbom sbom.cdx.json] [--docs dir] [--start-here dir]", "terra package docs --out <folder> [--version v] [--url https://...]   ({cli.note.package.docs})",
			"terra package manifest [--version v] [--url https://...]   ({cli.note.package.manifest})", "terra package sbom --folder <offline folder> --notices <THIRD-PARTY-NOTICES.md> [--version v] [--runtime-version v] [--out file]   ({cli.note.package.sbom})",
			"terra package diagnose <folder with TerrainBuilder.rhp and Terra.*.dll> [--lang en|fr]   ({cli.note.package.diagnose})",
			"terra package check <file.yak|file.rhi>", "terra package check-folder <offline folder> [--sums-sha256 hash] [--build-root dir] [--no-exe] [--no-sbom]", "terra package install <file.yak|file.rhi> [--root packages-folder] [--keep-old]", "terra package uninstall [--root packages-folder] [--version v]", "terra package status [--root packages-folder]   ({cli.note.package.status})" }),
		new CliVerb("selftest", "dev", new[] { "terra selftest" }),
		new CliVerb("bench", "dev", new[] { "terra bench" }),
		new CliVerb("known-answer", "dev", new[] { "terra known-answer [--nodes 101] [--step 0.5]" }),
		new CliVerb("printer", "dev", new[] { "terra printer <job> [--profile name | --profile-json file] [--units-to-mm n] [--out dir]", "terra printer --list" }),
		new CliVerb("cutfill", "dev", new[] { "terra cutfill <job> (--plane z [--tilt deg] | --design file) [--map file]" }),
		new CliVerb("snapshot", "dev", new[] { "terra snapshot <job> [--out dir] [--check file]" }),
		new CliVerb("stack", "dev", new[] { "terra stack <job> [--out dir] [--units-to-mm n]" }),
		new CliVerb("golden", "dev", new[] { "terra golden [folder] [--tile-nodes 2000]" }),
		new CliVerb("sample", "tools", new[] { "terra sample [folder] [--no-city]   ({cli.note.sample})" }),
		new CliVerb("fit-estimator", "dev", new[] { "terra fit-estimator <folder> [--pattern *.tif] [--table] [--pilot]" }),
		new CliVerb("estimate-bench", "dev", new[] { "terra estimate-bench [--size N] [--e metres] [--adaptive]" }),
		new CliVerb("scale", "dev", new[] { "terra scale [--sizes list] [--mosaic folder] [--gate]" }),
		new CliVerb("fuzz", "dev", new[] { "terra fuzz [--iterations N] [--seed N] [--timeout-seconds N] [--save dir]" }),
		new CliVerb("prof", "dev", new[] { "terra prof" }),
		new CliVerb("refdump", "dev", new[] { "terra refdump <folder>" }),
	};

	private static readonly string[] Helpers = { "help", "version" };

	public static bool IsKnown(string verb)
	{
		return Verbs.Any((CliVerb v) => v.Name == verb) || Array.IndexOf(Helpers, verb) >= 0;
	}

	public static CliVerb Find(string verb)
	{
		return Verbs.FirstOrDefault((CliVerb v) => v.Name == verb);
	}

	/// <summary>The prose of a usage line is a note of the string table ({cli.note.NAME}) so that a French run prints it in French; the syntax itself is the same in both languages.</summary>
	public static string ExpandNotes(string usage)
	{
		return System.Text.RegularExpressions.Regex.Replace(usage ?? "", "\\{(cli\\.note\\.[A-Za-z0-9.]+)\\}", (System.Text.RegularExpressions.Match m) => Localization.T(m.Groups[1].Value), System.Text.RegularExpressions.RegexOptions.CultureInvariant);
	}

	public static string Summary(string verb)
	{
		return Localization.T("cli.verb." + verb);
	}

	public static string GroupName(string group)
	{
		return Localization.T("cli.group." + group);
	}

	/// <summary>True for terra, terra help, terra --help, terra -h, terra &lt;command&gt; --help and terra help &lt;command&gt;.</summary>
	public static bool WantsHelp(string[] a)
	{
		if (a.Length == 0)
		{
			return true;
		}
		if (a[0] == "help" || a[0] == "--help" || a[0] == "-h" || a[0] == "/?")
		{
			return true;
		}
		return a.Skip(1).Any((string x) => x == "--help" || x == "-h");
	}

	public static bool WantsVersion(string[] a)
	{
		return a.Length >= 1 && (a[0] == "--version" || a[0] == "-V" || a[0] == "-v" || a[0] == "version");
	}

	public static int Version(TextWriter o)
	{
		o.WriteLine("terra " + ProductInfo.Version);
		return 0;
	}

	/// <summary>Prints the list of commands, or the usage of one command. Returns 0.</summary>
	public static int Show(string[] a, TextWriter o)
	{
		string verb = null;
		if (a.Length >= 2 && (a[0] == "help"))
		{
			verb = a[1];
		}
		else if (a.Length >= 1 && a[0] != "help" && a[0] != "--help" && a[0] != "-h" && a[0] != "/?")
		{
			verb = a[0];
		}
		if (verb != null && !IsKnown(verb))
		{
			o.WriteLine(Localization.F("cli.help.unknown", verb));
			string near = Closest(verb);
			if (near != null)
			{
				o.WriteLine(Localization.F("cli.help.didyoumean", near));
			}
			o.WriteLine(Localization.T("cli.help.seeall"));
			return 2;
		}
		if (verb != null && Find(verb) != null)
		{
			o.WriteLine(Describe(Find(verb)));
			return 0;
		}
		o.WriteLine(ListAll());
		return 0;
	}

	public static string Describe(CliVerb v)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("terra ").Append(v.Name).Append(" - ").AppendLine(Summary(v.Name));
		sb.AppendLine(Localization.T("cli.usage"));
		foreach (string u in v.Usage)
		{
			sb.Append("  ").AppendLine(ExpandNotes(u));
		}
		if (v.Name == "do")
		{
			sb.Append(OperationList());
		}
		sb.Append(Localization.T("cli.help.langline"));
		return sb.ToString();
	}

	/// <summary>The operations of "terra do" with a one-line help (the name of the operation in the language of the run) and an example in English and in French each (fix round Q).</summary>
	public static string OperationList()
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine();
		sb.AppendLine(Localization.F("cli.help.do.ops", OperationRegistry.CreateFull().All.Count));
		foreach (IntentOperation op in OperationRegistry.CreateFull().All)
		{
			sb.Append("  ").Append(op.Id.PadRight(24)).AppendLine(Localization.French ? op.Name.Fr : op.Name.En);
			sb.Append("      ").Append(Localization.T("cli.help.do.en")).Append(' ').AppendLine(op.ExamplesEn.FirstOrDefault() ?? "");
			sb.Append("      ").Append(Localization.T("cli.help.do.fr")).Append(' ').AppendLine(op.ExamplesFr.FirstOrDefault() ?? "");
		}
		sb.AppendLine();
		return sb.ToString();
	}

	public static string ListAll()
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine(Localization.F("cli.help.title", ProductInfo.Version));
		sb.AppendLine(Localization.T("cli.help.how"));
		foreach (string g in Groups)
		{
			sb.AppendLine();
			sb.AppendLine(GroupName(g));
			foreach (CliVerb v in Verbs.Where((CliVerb x) => x.Group == g))
			{
				sb.Append("  ").Append(v.Name.PadRight(16)).AppendLine(Summary(v.Name));
			}
		}
		sb.AppendLine();
		sb.AppendLine(Localization.T("cli.help.langline"));
		sb.AppendLine(Localization.T("cli.help.exitcodes"));
		sb.Append(Localization.T("cli.help.more"));
		return sb.ToString();
	}

	/// <summary>"Usage: " / "Utilisation : " in the language of the run, for the one-line usage a command prints when its arguments are missing (the syntax itself is the same in both languages).</summary>
	public static string UsagePrefix => Localization.T("cli.usage") + " ";

	/// <summary>The usage lines of a command (empty for an unknown one).</summary>
	public static string UsageText(string verb)
	{
		CliVerb v = Find(verb);
		return (v == null) ? "" : (Localization.T("cli.usage") + "\n" + string.Join("\n", v.Usage.Select((string u) => "  " + ExpandNotes(u))));
	}

	/// <summary>A clean message with the usage of the command, for stderr.</summary>
	public static string Problem(string verb, string messageKey, params object[] args)
	{
		StringBuilder sb = new StringBuilder();
		object[] full = new object[args.Length + 1];
		full[0] = verb;
		Array.Copy(args, 0, full, 1, args.Length);
		sb.AppendLine(Localization.F(messageKey, full));
		string usage = UsageText(verb);
		if (usage.Length > 0)
		{
			sb.AppendLine(usage);
		}
		sb.Append(Localization.F("cli.help.forthis", verb));
		return sb.ToString();
	}

	/// <summary>True when the first frame of the exception that is not framework code lies in this tool (the command line code), not in a library of the program.</summary>
	internal static bool ThrownByTheCommandLine(Exception ex)
	{
		foreach (System.Diagnostics.StackFrame frame in new System.Diagnostics.StackTrace(ex, false).GetFrames() ?? new System.Diagnostics.StackFrame[0])
		{
			Type type = frame.GetMethod()?.DeclaringType;
			string ns = type?.Namespace ?? "";
			if (ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal) || ns.StartsWith("Microsoft.", StringComparison.Ordinal))
			{
				continue;
			}
			return type != null && type.Assembly == typeof(CliHelp).Assembly;
		}
		return true;
	}

	/// <summary>Turns an exception caused by a wrong command line into a clean message with usage. Null when the exception is not of that kind.</summary>
	public static string Describe(string verb, Exception ex)
	{
		if (ex is IndexOutOfRangeException || ex is ArgumentOutOfRangeException)
		{
			// only an argument missing from the command line is reported as that: the same exception from inside a library is a fault of the program, not of the command line
			if (!ThrownByTheCommandLine(ex))
			{
				return null;
			}
			return Problem(verb, "cli.err.missing");
		}
		if (ex is FormatException || ex is OverflowException)
		{
			return Problem(verb, "cli.err.number", ex.Message);
		}
		if (ex is FileNotFoundException || ex is DirectoryNotFoundException)
		{
			return Problem(verb, "cli.err.file", ex.Message);
		}
		if (ex is UnauthorizedAccessException || ex is IOException)
		{
			return Problem(verb, "cli.err.access", ex.Message);
		}
		if (ex is System.Text.Json.JsonException)
		{
			// a job, preset or settings file that is not valid JSON is a mistake of the user's file, not a failure of the tool
			return Problem(verb, "cli.err.json", ex.Message.Replace("\r", "").Split('\n')[0]);
		}
		if (ex is Terra.Geodesy.CrsException)
		{
			// an unknown or unusable coordinate system: its own text already says what to type instead
			return Problem(verb, "cli.err.crs", ex.Message.Replace("\r", "").Split('\n')[0]);
		}
		if (ex is ArgumentException || ex is InvalidOperationException && ex.Message.IndexOf("Sequence contains", StringComparison.Ordinal) >= 0)
		{
			return Problem(verb, "cli.err.bad", ex.Message.Replace("\r", "").Split('\n')[0]);
		}
		return null;
	}

	private static string Closest(string verb)
	{
		string best = null;
		int bestD = 3;
		foreach (CliVerb v in Verbs)
		{
			int d = Distance(verb, v.Name);
			if (d < bestD || (v.Name.StartsWith(verb, StringComparison.Ordinal) && verb.Length >= 3))
			{
				best = v.Name;
				bestD = Math.Min(d, bestD);
			}
		}
		return best;
	}

	private static int Distance(string a, string b)
	{
		int[,] d = new int[a.Length + 1, b.Length + 1];
		for (int i = 0; i <= a.Length; i++)
		{
			d[i, 0] = i;
		}
		for (int j = 0; j <= b.Length; j++)
		{
			d[0, j] = j;
		}
		for (int i = 1; i <= a.Length; i++)
		{
			for (int j = 1; j <= b.Length; j++)
			{
				d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
			}
		}
		return d[a.Length, b.Length];
	}

	// ---- the language flag -------------------------------------------------------------------

	/// <summary>Verbs that read the language from "--french" (their own parser); every other verb reads "--lang en|fr".</summary>
	private static readonly string[] FrenchFlagVerbs = { "city", "env" };

	/// <summary>Verbs that read neither flag: they only print what the pipeline prints.</summary>
	private static readonly string[] NoLanguageVerbs = { "help", "version", "ingest", "audit", "points", "crop", "download", "imagery", "crs", "build", "export", "rebuild-compare", "estimate", "sensitivity", "redetail", "batch", "serve", "preset", "recent", "aoi", "contours", "profile", "section", "spot", "curvature", "grid", "footprint", "rampcheck", "style", "underbuilding", "lookup", "origin", "height", "grids", "package", "selftest", "bench", "known-answer", "printer", "cutfill", "snapshot", "stack", "golden", "sample", "fit-estimator", "estimate-bench", "scale", "fuzz", "prof", "refdump" };

	/// <summary>
	/// The one language flag: "--lang en|fr" (also "--lang=fr"); "--french" is an alias of "--lang fr". Takes the flag out of the arguments, sets the language of the messages,
	/// and gives the command the flag in the spelling its own parser reads. Returns null (and an error text) when the language is not en or fr.
	/// </summary>
	public static string[] NormaliseLanguage(string[] a, out bool? french, out string error)
	{
		error = null;
		french = null;
		List<string> rest = new List<string>();
		for (int i = 0; i < a.Length; i++)
		{
			string x = a[i];
			if (x == "--french")
			{
				french = true;
			}
			else if (x == "--lang" || x.StartsWith("--lang=", StringComparison.Ordinal))
			{
				string value = null;
				if (x == "--lang")
				{
					if (i + 1 < a.Length)
					{
						value = a[++i];
					}
				}
				else
				{
					value = x.Substring("--lang=".Length);
				}
				string v = (value ?? "").Trim().ToLowerInvariant();
				if (v == "fr" || v == "french" || v == "francais" || v == "français")
				{
					french = true;
				}
				else if (v == "en" || v == "english")
				{
					french = false;
				}
				else
				{
					error = Localization.F("cli.err.lang", value ?? "");
					return null;
				}
			}
			else
			{
				rest.Add(x);
			}
		}
		if (french.HasValue)
		{
			Localization.French = french.Value;
			string verb = rest.Count > 0 ? rest[0] : "";
			bool site = verb == "report" && rest.Skip(1).Any((string y) => y == "--site" || y == "site");
			if (Array.IndexOf(FrenchFlagVerbs, verb) >= 0 || site)
			{
				if (french.Value)
				{
					rest.Add("--french");
				}
			}
			else if (Array.IndexOf(NoLanguageVerbs, verb) < 0)
			{
				rest.Add("--lang");
				rest.Add(french.Value ? "fr" : "en");
			}
		}
		return rest.ToArray();
	}
}
