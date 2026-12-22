using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;

namespace Terra.Cli;

/// <summary>
/// The coordinate system and the height unit a person names for data that states none (FixZ): <c>--crs EPSG:2249</c>, <c>--vertical EPSG:5703</c>, <c>--vertical-unit usft</c>. The same three values the wizard's
/// "Set the coordinate system..." writes into the job (JobSource.Crs, JobSource.Vertical, JobSource.VerticalUnit), so a command-line run and a wizard run read a file the same way. They apply to the files that
/// state none; a file's own coordinate system always wins. Nothing is guessed: without them a file without a coordinate system stops the audit (A-02).
/// </summary>
internal static class InputCrsCli
{
	private static string Opt(string[] a, string name)
	{
		int i = Array.IndexOf(a, name);
		return (i >= 0 && i + 1 < a.Length) ? a[i + 1] : "";
	}

	/// <summary>Writes the three options into every source of the job that has none of its own. Returns null when all is well, else the sentence to print (the exit code is then 2).</summary>
	public static string? Apply(Job job, string[] a)
	{
		string crs = Opt(a, "--crs").Trim();
		string vertical = Opt(a, "--vertical").Trim();
		string unit = Opt(a, "--vertical-unit").Trim();
		if (crs.Length > 0)
		{
			CrsCheck check = CrsChoices.Check(crs);
			if (check.Kind != CrsCheckKind.Valid)
			{
				return Bi.T("The coordinate system \"" + crs + "\" is not known: " + (check.Message.Length > 0 ? check.Message : "give an EPSG code such as EPSG:2249 (terra crs find <words> searches the registry)."), "Le système de coordonnées « " + crs + " » est inconnu : " + (check.Message.Length > 0 ? check.Message : "donnez un code EPSG tel que EPSG:2249 (terra crs find <mots> cherche dans le registre)."));
			}
			crs = check.Id;
		}
		if (vertical.Length > 0 && !VerticalUnitChoice.IsEllipsoidal(vertical))
		{
			CrsCheck check = CrsChoices.Check(vertical);
			if (check.Kind != CrsCheckKind.Valid)
			{
				return Bi.T("The height system \"" + vertical + "\" is not known: give an EPSG code such as EPSG:5703, or the word ellipsoidal.", "Le système d'altitude « " + vertical + " » est inconnu : donnez un code EPSG tel que EPSG:5703, ou le mot ellipsoidal.");
			}
			vertical = check.Id;
		}
		if (unit.Length > 0)
		{
			if (!VerticalUnitChoice.TryParse(unit, out VerticalUnitChoice choice))
			{
				return Bi.T("--vertical-unit takes m, usft or ft, not \"" + unit + "\".", "--vertical-unit accepte m, usft ou ft, pas « " + unit + " ».");
			}
			unit = choice.Id;
		}
		foreach (JobSource s in job.Sources)
		{
			if (crs.Length > 0 && s.Crs.Length == 0)
			{
				s.Crs = crs;
			}
			if (vertical.Length > 0 && s.Vertical.Length == 0)
			{
				s.Vertical = vertical;
			}
			if (unit.Length > 0 && s.VerticalUnit.Length == 0)
			{
				s.VerticalUnit = unit;
			}
		}
		return null;
	}

	/// <summary><c>terra crs suggest FILE... [--place "lat, lon"] [--max 5]</c>: the coordinate systems in which the numbers of the files would land where they should (what the wizard's "Suggest from the data" shows). A suggestion to confirm, never applied.</summary>
	public static int Suggest(string[] a)
	{
		List<string> files = new List<string>();
		for (int i = 2; i < a.Length; i++)
		{
			if (a[i] == "--place" || a[i] == "--max")
			{
				i++;
			}
			else if (!a[i].StartsWith("--", StringComparison.Ordinal))
			{
				files.Add(a[i]);
			}
		}
		if (files.Count == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra crs suggest <point-cloud or raster files or folders> [--place \"latitude, longitude\"] [--max 5]");
			return 2;
		}
		double lat = double.NaN;
		double lon = double.NaN;
		string place = Opt(a, "--place");
		if (place.Length > 0)
		{
			if (!LocationParser.TryParse(place, out LocationFix? fix, out string err, "") || fix == null)
			{
				Console.Error.WriteLine(Bi.T("The place \"" + place + "\" is not a position: write it as latitude, longitude (for example 52.09, 5.12). " + err, "Le lieu « " + place + " » n'est pas une position : écrivez latitude, longitude (par exemple 52,09, 5,12). " + err));
				return 2;
			}
			lat = fix.Lat;
			lon = fix.Lon;
		}
		int max = int.TryParse(Opt(a, "--max"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) && m > 0 ? m : 5;
		double[]? box = null;
		IngestResult res = Ingest.Expand(files);
		foreach (IngestItem it in res.Items.Where(x => x.Kind == InputKind.PointCloud || x.Kind == InputKind.Elevation))
		{
			DataProbeResult p = it.Kind == InputKind.PointCloud ? DataProbe.Cloud(it.Path) : DataProbe.Raster(it.Path, FileDetect.DetectFile(it.Path), "");
			if (p.ReadError.Length > 0)
			{
				Console.Error.WriteLine(Path.GetFileName(it.Path) + ": " + p.ReadError);
				continue;
			}
			if (p.Crs.Length > 0)
			{
				Console.WriteLine(Path.GetFileName(it.Path) + Bi.T(": states its own coordinate system, ", " : indique son propre système de coordonnées, ") + p.Crs + (p.CrsName.Length > 0 ? " (" + p.CrsName + ")" : ""));
				continue;
			}
			if (p.Extent == null)
			{
				Console.Error.WriteLine(Path.GetFileName(it.Path) + Bi.T(": its extent is not known, nothing to suggest from.", " : son étendue est inconnue, rien à proposer."));
				continue;
			}
			box = box == null ? (double[])p.Extent.Clone() : new[] { Math.Min(box[0], p.Extent[0]), Math.Max(box[1], p.Extent[1]), Math.Min(box[2], p.Extent[2]), Math.Max(box[3], p.Extent[3]), 0.0, 0.0 };
		}
		if (box == null)
		{
			Console.WriteLine(Bi.T("No file without a coordinate system was found.", "Aucun fichier sans système de coordonnées n'a été trouvé."));
			return 0;
		}
		IReadOnlyList<CrsSuggestion> list = CrsSuggest.Suggest(box[0], box[1], box[2], box[3], lat, lon, max);
		if (list.Count == 0)
		{
			Console.WriteLine(Bi.T("No registry coordinate system puts these numbers where the place is" + (double.IsNaN(lat) ? "; give --place \"latitude, longitude\" to narrow the search." : " (within " + CrsSuggest.DefaultRadiusKm.ToString("0", CultureInfo.InvariantCulture) + " km). Search by name with terra crs find <words>."), "Aucun système du registre ne place ces nombres à l'endroit du lieu" + (double.IsNaN(lat) ? " ; donnez --place \"latitude, longitude\" pour affiner." : " (à moins de " + CrsSuggest.DefaultRadiusKm.ToString("0", CultureInfo.InvariantCulture) + " km). Cherchez par nom avec terra crs find <mots>.")));
			return 0;
		}
		Console.WriteLine(Bi.T("Suggestions to confirm (nothing is applied; give the one you choose with --crs):", "Propositions à confirmer (rien n'est appliqué ; donnez celle que vous choisissez avec --crs) :"));
		foreach (CrsSuggestion s in list)
		{
			string where = double.IsNaN(s.DistanceKm) ? "" : Bi.T("  lands " + s.DistanceKm.ToString("0.#", CultureInfo.InvariantCulture) + " km from the place", "  tombe à " + s.DistanceKm.ToString("0.#", CultureInfo.InvariantCulture) + " km du lieu");
			Console.WriteLine("  " + s.Label(Localization.French) + where);
		}
		return 0;
	}
}
