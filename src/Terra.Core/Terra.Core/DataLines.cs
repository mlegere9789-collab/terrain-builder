using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.Core;

/// <summary>What one line of the data list says about a file (FixZ).</summary>
public enum DataLineStatus
{
	/// <summary>The file is being read or checked.</summary>
	Checking,
	/// <summary>The file is usable.</summary>
	Ok,
	/// <summary>A companion file (photo, world file, JSON sidecar): nothing is wrong and nothing is used as elevation.</summary>
	Note,
	/// <summary>A point cloud or raster that states no coordinate system and none was named: one action away from usable.</summary>
	NeedsCrs,
	/// <summary>The file cannot be used; the line says why and what to do.</summary>
	Cannot,
	/// <summary>The file is not elevation data (an outline map, part of a shapefile, a README ...): skipped with a one-line reason, nothing is wrong.</summary>
	Skipped,
	/// <summary>The check of the file was stopped by the person before it finished (fix round AF).</summary>
	Stopped,
	/// <summary>A notice about what was added, not a file: an empty folder, a file that was already in the list, a reading that was stopped (fix round AF).</summary>
	Notice
}

/// <summary>One line of the data list: every file or folder the person added has exactly one, with a plain-English status.</summary>
/// <param name="Path">The file.</param>
/// <param name="FileName">The name that is shown.</param>
/// <param name="Status">Ok, NeedsCrs, Cannot, Skipped ...</param>
/// <param name="Text">The line: "OK: LAZ 1.4 point cloud, 200,000 points, CRS WGS 84 / UTM zone 31N".</param>
/// <param name="NextStep">What to do for this file ("" when nothing).</param>
/// <param name="CanSetCrs">True when the line offers "Set the coordinate system...".</param>
/// <param name="Reason">For a skipped file, why ("tileindex.dxf" ...).</param>
/// <param name="LidarIndex">True for the outline map of the LiDAR tiles.</param>
public sealed record DataLine(string Path, string FileName, DataLineStatus Status, string Text, string NextStep, bool CanSetCrs, string Reason = "", bool LidarIndex = false)
{
	/// <summary>The name, the status text and the next step, as one string for a list row.</summary>
	public string Row => FileName + "  -  " + Text;

	/// <summary>The text of the details pane: the row and, on the next line, what to do.</summary>
	public string Detail => Row + (NextStep.Length > 0 ? "\n" + NextStep : "");
}

/// <summary>The counts of the data list. They are computed from the lines, so the status line and the list can never disagree.</summary>
/// <param name="OfferFindData">True when none of the files is usable data (or waiting for a coordinate system): the wizard offers "Find data for my place..." right beside the sentence.</param>
public sealed record DataLineSummary(int Total, int Ok, int NeedsCrs, int Cannot, int Skipped, int Checking, int Notes, string Headline, bool OfferFindData = false, int Stopped = 0);

/// <summary>
/// The data list of the wizard (FixZ). The owner added a folder that held only an outline map of LiDAR tiles and was told "11 files cannot be used" while the list stayed empty and the details were blank. The rule now:
/// every file the person added has a line with a plain status; files that are not data are SKIPPED with a reason (they are not failures); a point cloud or raster without a coordinate system is a line that offers to
/// set one; and the numbers of the status line are counted from the lines. All decisions are here, headless; the wizard only shows the lines.
/// </summary>
public static class DataLines
{
	private static string S(bool fr, string key, params object[] args)
	{
		string value;
		string text = ((Localization.Table(fr ? "fr" : "en").TryGetValue(key, out value) && value.Length > 0) ? value : (Localization.Table("en").TryGetValue(key, out string en) ? en : key));
		return args.Length != 0 ? string.Format(CultureInfo.InvariantCulture, text, args) : text;
	}

	/// <summary>The words of a skip reason ("DXF index file", "part of a shapefile", "README"), in the language asked; empty reason gives "other file".</summary>
	public static string SkipWords(string reason, bool french)
	{
		string key = "data.skip." + (reason ?? "");
		return Localization.Table("en").ContainsKey(key) ? S(french, key) : S(french, "data.skip.other");
	}

	/// <summary>The line of each file, in the order given.</summary>
	/// <param name="files">What is known about each file (a file still being checked has an empty Level).</param>
	/// <param name="french">The language of the text.</param>
	/// <param name="selectedClasses">The point classes the job uses (Points.Classes); a file whose points are all class 0 is usable only when 0 is among them. Null = the default (2, 66, 9).</param>
	public static IReadOnlyList<DataLine> Build(IEnumerable<DataFileInfo> files, bool french, IReadOnlyCollection<int>? selectedClasses = null)
	{
		bool zeroSelected = selectedClasses != null && selectedClasses.Contains(0);
		List<DataFileInfo> all = files.ToList();
		List<DataLine> lines = new List<DataLine>();
		foreach (DataFileInfo f in all)
		{
			DataLine line = One(f, french, zeroSelected);
			if (Companion.Applies(f))
			{
				string hint = Companion.Hint(f, all, french);
				if (hint.Length > 0)
				{
					line = line with { NextStep = hint };
				}
			}
			lines.Add(line);
		}
		return lines;
	}

	/// <summary>The line of one file.</summary>
	public static DataLine One(DataFileInfo f, bool fr, bool zeroSelected = false)
	{
		string name = f.FileName.Length > 0 ? f.FileName : f.Path;
		switch (f.Kind)
		{
		case DataKind.Skipped:
		{
			bool map = f.Reason.StartsWith("tileindex.", StringComparison.Ordinal);
			bool tileLike = map && Regex.IsMatch(f.MapLayer + " " + System.IO.Path.GetFileNameWithoutExtension(f.Path), "tile|index", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
			string next = f.LidarIndex ? S(fr, "data.skip.lidarindex.next") : (tileLike ? S(fr, "data.skip.tile.next") : (map ? S(fr, "data.skip.map.next") : S(fr, "data.skip.next.none")));
			string skipText = S(fr, "data.ln.skipped", SkipWords(f.Reason, fr));
			if (map)
			{
				string layer = f.MapLayer.Length > 0 ? f.MapLayer : name;
				skipText = S(fr, f.MapShapes == 1 ? "data.ln.skipped.map.one" : "data.ln.skipped.map", layer, DataSummary.Count(f.MapShapes, fr));
			}
			return new DataLine(f.Path, name, DataLineStatus.Skipped, skipText, next, false, f.Reason, f.LidarIndex);
		}
		case DataKind.Photo:
			return new DataLine(f.Path, name, DataLineStatus.Note, S(fr, "data.ln.photo"), "", false);
		case DataKind.Sidecar:
			return new DataLine(f.Path, name, DataLineStatus.Note, S(fr, "data.ln.sidecar"), "", false);
		case DataKind.Other:
			return Cannot(f, name, fr);
		}
		if (f.NotChecked && f.Level.Length == 0 && f.Problem.Length == 0)
		{
			return new DataLine(f.Path, name, DataLineStatus.Stopped, S(fr, "data.ln.stopped"), S(fr, "data.ln.stopped.next"), false);
		}
		if (f.Level.Length == 0 && f.Problem.Length == 0)
		{
			return new DataLine(f.Path, name, DataLineStatus.Checking, S(fr, "data.ln.checking"), "", false);
		}
		if (f.CrsMissing)
		{
			string what = Describe(f, fr, withCrs: false);
			if (f.CrsFromSideOnly && f.SideUnreadable.Length > 0)
			{
				return new DataLine(f.Path, name, DataLineStatus.NeedsCrs, S(fr, "data.ln.needcrs.side.bad", what, f.SideUnreadable), S(fr, "data.ln.needcrs.side.bad.next", f.SideUnreadable), true);
			}
			return new DataLine(f.Path, name, DataLineStatus.NeedsCrs, S(fr, f.CrsUnknown ? "data.ln.needcrs.unknown" : (f.CrsFromSideOnly ? "data.ln.needcrs.side" : "data.ln.needcrs"), what), S(fr, "data.ln.needcrs.next"), true);
		}
		if (f.Problem.Length > 0 || f.Level == "BLOCK")
		{
			return Cannot(f, name, fr);
		}
		string text = S(fr, "data.ln.ok", Describe(f, fr, withCrs: true));
		if (f.AllUnclassified && !zeroSelected)
		{
			return new DataLine(f.Path, name, DataLineStatus.Cannot, S(fr, "data.ln.noclass"), S(fr, "data.ln.noclass.next"), false);
		}
		if (f.AllUnclassified)
		{
			text += "; " + S(fr, "data.ln.noclass.used");
		}
		if (f.Level == "WARN" && f.Detail.Length > 0)
		{
			text += "; " + S(fr, "data.ln.note", f.Detail);
		}
		if (f.PrjFile.Length > 0)
		{
			text += "; " + S(fr, "data.ln.note", S(fr, "data.ln.prj.differs", f.PrjFile, f.PrjCrsName, f.CrsName.Length > 0 ? f.CrsName : f.Crs));
		}
		if (f.ChosenOver.Length > 0)
		{
			text += "; " + S(fr, "data.ln.note", S(fr, "data.ln.side.chosen", f.ChosenOver, f.SideFile, f.CrsName.Length > 0 ? f.CrsName : f.Crs));
		}
		return new DataLine(f.Path, name, DataLineStatus.Ok, text, "", f.CrsNamed);
	}

	private static DataLine Cannot(DataFileInfo f, string name, bool fr)
	{
		string reason = f.ReadError;
		string next;
		if (reason.Length == 0)
		{
			string code = f.Problem.Length > 0 ? f.Problem : (f.Kind == DataKind.Other ? "unrecognised" : "unreadable");
			if (code != "missing" && code != "nogeo" && code != "unreadable" && code != "unrecognised" && code != "cad.surface" && code != "cad.binary" && code != "shapefile.points" && code != "archive.unopened" && code != "cad.contours" && code != "shapefile.lines3d" && code != "geojson.elevation" && code != "empty" && code != "locked" && code != "denied" && code != "toolong" && code != "cut")
			{
				code = "unreadable";
			}
			reason = S(fr, "data.fail." + code);
			next = S(fr, "data.fail." + code + ".next");
		}
		else
		{
			next = S(fr, "data.fail.unreadable.next");
		}
		return new DataLine(f.Path, name, DataLineStatus.Cannot, S(fr, "data.ln.cannot", reason), next, false);
	}

	private static string Describe(DataFileInfo f, bool fr, bool withCrs)
	{
		List<string> parts = new List<string>();
		string kind = f.Format.Length > 0 ? f.Format : (f.Kind == DataKind.PointCloud ? S(fr, "data.line.cloud") : S(fr, "data.line.tile"));
		parts.Add(kind);
		long points = f.Sidecar?.Points ?? f.Points;
		if (points > 0)
		{
			parts.Add(S(fr, "data.sum.points", DataSummary.Count(points, fr)));
		}
		if (withCrs)
		{
			string crs = f.CrsName.Length > 0 ? f.CrsName : f.Crs;
			if (crs.Length > 0)
			{
				parts.Add(f.CrsNamed ? S(fr, f.CrsFromSideOnly ? "data.ln.crs.chosen" : "data.ln.crs.named", crs) : (f.SideKind.Length > 0 ? S(fr, "data.ln.crs.side", crs, f.SideKind) : S(fr, "data.ln.crs", crs)));
			}
		}
		return string.Join(", ", parts);
	}

	/// <summary>The counts of the lines and the sentence that says them.</summary>
	public static DataLineSummary Summarise(IReadOnlyList<DataLine> allLines, bool fr)
	{
		// notices (an empty folder, a file added twice ...) are not files: they are not counted, and when they are all there is, they are what the sentence says
		List<DataLine> notices = allLines.Where(l => l.Status == DataLineStatus.Notice).ToList();
		IReadOnlyList<DataLine> lines = notices.Count == 0 ? allLines : allLines.Where(l => l.Status != DataLineStatus.Notice).ToList();
		if (lines.Count == 0 && notices.Count > 0)
		{
			return new DataLineSummary(0, 0, 0, 0, 0, 0, 0, string.Join(" ", notices.Select(n => n.Text)), OfferFindData: true);
		}
		int ok = lines.Count(l => l.Status == DataLineStatus.Ok);
		int need = lines.Count(l => l.Status == DataLineStatus.NeedsCrs);
		int cannot = lines.Count(l => l.Status == DataLineStatus.Cannot);
		int skipped = lines.Count(l => l.Status == DataLineStatus.Skipped);
		int checking = lines.Count(l => l.Status == DataLineStatus.Checking);
		int notes = lines.Count(l => l.Status == DataLineStatus.Note);
		int stopped = lines.Count(l => l.Status == DataLineStatus.Stopped);
		List<string> parts = new List<string>();
		if (lines.Count == 0)
		{
			return new DataLineSummary(0, 0, 0, 0, 0, 0, 0, S(fr, "quick.nodata"));
		}
		if (checking > 0)
		{
			parts.Add(S(fr, "data.sum2.checking", checking));
		}
		if (ok > 0)
		{
			parts.Add(S(fr, ok == 1 ? "data.sum2.ok.one" : "data.sum2.ok.many", ok));
		}
		if (need > 0)
		{
			parts.Add(S(fr, need == 1 ? "data.sum2.needcrs.one" : "data.sum2.needcrs.many", need));
		}
		if (cannot > 0)
		{
			parts.Add(S(fr, cannot == 1 ? "data.sum2.cannot.one" : "data.sum2.cannot.many", cannot));
		}
		if (skipped > 0)
		{
			parts.Add(S(fr, skipped == 1 ? "data.sum2.skipped.one" : "data.sum2.skipped.many", skipped));
		}
		if (stopped > 0)
		{
			parts.Add(S(fr, stopped == 1 ? "data.sum2.stopped.one" : "data.sum2.stopped.many", stopped));
		}
		if (parts.Count == 0)
		{
			parts.Add(S(fr, "data.sum2.notes", notes));
		}
		bool anyUsable = ok > 0 || need > 0;
		if (!anyUsable && checking == 0 && cannot == 0 && skipped > 0 && skipped + notes == lines.Count)
		{
			// only outline maps and documents: say plainly that there is no elevation data here, and where to get some (FixZ)
			bool maps = lines.Where(l => l.Status == DataLineStatus.Skipped).All(l => l.Reason.StartsWith("tileindex.", StringComparison.Ordinal) || l.Reason == "map.features");
			string head = S(fr, maps ? (skipped == 1 ? "data.sum2.onlymaps.one" : "data.sum2.onlymaps.many") : (skipped == 1 ? "data.sum2.onlyother.one" : "data.sum2.onlyother.many"), skipped);
			if (lines.Any(l => l.LidarIndex))
			{
				head += " " + S(fr, "data.sum2.lidarindex");
			}
			return new DataLineSummary(lines.Count, ok, need, cannot, skipped, checking, notes, head, OfferFindData: true);
		}
		return new DataLineSummary(lines.Count, ok, need, cannot, skipped, checking, notes, string.Join("; ", parts) + ".", OfferFindData: !anyUsable && checking == 0, Stopped: stopped);
	}

	/// <summary>
	/// The lines of "Details of the check" before, or without, the full audit (FixZ: the list was empty whenever the audit had not run, which is always the case when no file is usable). One line per file with the
	/// check that applies to it (A-01 integrity, A-02 coordinate system), in plain words, so that a click on a line always has something to explain.
	/// </summary>
	public static IReadOnlyList<(string Id, string Status, string Name, string Text)> CheckLines(IReadOnlyList<DataLine> lines, bool fr)
	{
		List<(string, string, string, string)> list = new List<(string, string, string, string)>();
		foreach (DataLine l in lines)
		{
			switch (l.Status)
			{
			case DataLineStatus.Ok:
				list.Add(("A-01", "PASS", l.FileName, l.Text));
				break;
			case DataLineStatus.NeedsCrs:
				list.Add(("A-02", "BLOCK", l.FileName, l.Text + " " + l.NextStep));
				break;
			case DataLineStatus.Cannot:
				list.Add(("A-01", "BLOCK", l.FileName, l.Text + " " + l.NextStep));
				break;
			case DataLineStatus.Skipped:
				list.Add(("A-00", "INFO", l.FileName, l.Text + (l.NextStep.Length > 0 ? " " + l.NextStep : "")));
				break;
			case DataLineStatus.Checking:
				list.Add(("A-00", "INFO", l.FileName, l.Text));
				break;
			default:
				list.Add(("A-00", "INFO", l.FileName, l.Text + (l.NextStep.Length > 0 ? " " + l.NextStep : "")));
				break;
			}
		}
		return list;
	}

	/// <summary>The files that state one coordinate system, grouped by it: more than one group means files of several systems in one folder, which cannot make one terrain.</summary>
	public static IReadOnlyList<SystemGroup> SystemGroups(IEnumerable<DataFileInfo> files)
	{
		return files.Where(f => (f.Kind == DataKind.PointCloud || f.Kind == DataKind.Elevation) && !f.CrsMissing && f.Crs.Length > 0 && f.Problem.Length == 0 && f.ReadError.Length == 0)
			.GroupBy(f => f.Crs, StringComparer.Ordinal)
			.Select(g => new SystemGroup(g.Key, g.First().CrsName, g.Select(f => f.Path).ToList()))
			.OrderByDescending(g => g.Paths.Count).ThenBy(g => g.Crs, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>The sentence that says which files are in which system and what to do ("" when there is only one system).</summary>
	public static string MixedText(IReadOnlyList<SystemGroup> groups, bool fr)
	{
		if (groups.Count < 2)
		{
			return "";
		}
		string list = string.Join("; ", groups.Select(g => g.Crs + (g.Name.Length > 0 ? " " + g.Name : "") + ": " + g.Paths.Count.ToString(CultureInfo.InvariantCulture)));
		return S(fr, "data.mixed", list);
	}
}

/// <summary>The files of one coordinate system (FixZ): the system, its name and the files.</summary>
public sealed record SystemGroup(string Crs, string Name, IReadOnlyList<string> Paths);

/// <summary>
/// A companion file (world file, .prj, .aux.xml, metadata of a raster) and the data file it goes with (fix round AF). The owner's upload held the metadata of a JPEG 2000 raster and not the raster: the line said
/// "Skipped: not elevation data (metadata, XML)" and nothing about the missing raster. The hint names the data file and whether it is next to the companion and in the list.
/// </summary>
public static class Companion
{
	private static readonly string[] DataExtensions = { "tif", "tiff", "jp2", "j2k", "las", "laz", "asc", "xyz", "img", "bil", "hgt", "dem", "e57", "ply", "pcd" };

	private static readonly string[] StemSidecars = { ".tfw", ".tifw", ".jgw", ".j2w", ".jp2w", ".pgw", ".wld", ".prj" };

	/// <summary>True for the files that can have a hint: companion files, and metadata or attribute tables of a raster.</summary>
	public static bool Applies(DataFileInfo f)
	{
		return f.Kind == DataKind.Sidecar || (f.Kind == DataKind.Skipped && (f.Reason == "document.metadata" || f.Reason == "shapefile.part"));
	}

	/// <summary>The data file the companion goes with: "Lidar.jp2" for "Lidar.jp2.xml", "tile.*" for "tile.tfw"; "" when the name says nothing.</summary>
	public static string Guess(string path)
	{
		string name = System.IO.Path.GetFileName(path);
		string lower = name.ToLowerInvariant();
		int best = -1;
		int bestLength = 0;
		foreach (string e in DataExtensions)
		{
			int at = lower.IndexOf("." + e + ".", StringComparison.Ordinal);
			if (at > 0 && (best < 0 || at < best))
			{
				best = at;
				bestLength = e.Length + 1;
			}
		}
		if (best > 0)
		{
			return name.Substring(0, best + bestLength);
		}
		string ext = System.IO.Path.GetExtension(lower);
		if (StemSidecars.Contains(ext))
		{
			return System.IO.Path.GetFileNameWithoutExtension(name) + ".*";
		}
		return "";
	}

	public static string Hint(DataFileInfo f, IReadOnlyList<DataFileInfo> all, bool fr)
	{
		string guess = Guess(f.Path);
		if (guess.Length == 0)
		{
			return "";
		}
		string dir = System.IO.Path.GetDirectoryName(f.Path) ?? "";
		bool stem = guess.EndsWith(".*", StringComparison.Ordinal);
		string found = "";
		try
		{
			if (!stem)
			{
				found = File.Exists(System.IO.Path.Combine(dir, guess)) ? guess : "";
			}
			else if (Directory.Exists(dir))
			{
				string prefix = guess.Substring(0, guess.Length - 1);
				found = Directory.EnumerateFiles(dir).Select(System.IO.Path.GetFileName).FirstOrDefault(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && DataExtensions.Contains(System.IO.Path.GetExtension(n).TrimStart('.').ToLowerInvariant())) ?? "";
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return "";
		}
		if (found.Length == 0)
		{
			return Fmt(fr, "data.companion.missing", guess);
		}
		string foundPath = System.IO.Path.Combine(dir, found);
		bool listed = all.Any(o => (o.Kind == DataKind.PointCloud || o.Kind == DataKind.Elevation) && PathKey.Same(o.Path, foundPath));
		return listed ? "" : Fmt(fr, "data.companion.unlisted", found);
	}

	private static string Fmt(bool fr, string key, string arg)
	{
		string text = Localization.Table(fr ? "fr" : "en").TryGetValue(key, out string v) && v.Length > 0 ? v : (Localization.Table("en").TryGetValue(key, out string en) ? en : key);
		return string.Format(CultureInfo.InvariantCulture, text, arg);
	}
}
