using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.IO;

namespace Terra.Audit;

public static class DataFileFacts
{
	private static readonly Regex StepIn = new Regex("at ([0-9]+(?:\\.[0-9]+)?) m", RegexOptions.CultureInvariant);

	private static readonly Regex PointsIn = new Regex("([0-9][0-9,]*) points", RegexOptions.CultureInvariant);

	private static readonly Regex StepInName = new Regex("^(\\d+)M(\\d{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public const long MaxSidecarBytes = 262144L;

	private static readonly Regex NoteCodeRx = new Regex("^[^:(]*cannot be (?:read|opened|used) \\(([a-z]+)\\):", RegexOptions.CultureInvariant);

	/// <summary>The code of a note like "file that cannot be read (locked): ..." ("" when it has none): it chooses the message and the next step of the line.</summary>
	internal static string NoteCode(string note)
	{
		Match m = NoteCodeRx.Match(note ?? "");
		return m.Success ? m.Groups[1].Value : "";
	}

	private static string OneSentence(string text)
	{
		string t = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
		if (t.Length == 0)
		{
			return "";
		}
		int dot = t.IndexOf(". ", StringComparison.Ordinal);
		if (dot > 0)
		{
			t = t.Substring(0, dot);
		}
		t = t.TrimEnd('.');
		return char.ToUpperInvariant(t[0]) + t.Substring(1) + ".";
	}

	/// <summary>
	/// The facts of a file once the person has named its coordinate system (FixZ): the file no longer "needs a coordinate system"; the line shows the name given and says it was named, and the unit of the plan
	/// coordinates is the one of that system. The system is checked here: an unknown text leaves the file as it was.
	/// </summary>
	public static DataFileInfo WithNamedCrs(DataFileInfo f, string namedCrs)
	{
		string text = (namedCrs ?? "").Trim();
		if (text.Length == 0 || !(f.Kind == DataKind.PointCloud || f.Kind == DataKind.Elevation))
		{
			return f;
		}
		Terra.Geodesy.ICrs? crs = Terra.Geodesy.ModelCrs.TryResolve(text);
		if (crs != null && f.SideFile.Length > 0 && !f.CrsMissing)
		{
			// the file beside it is used (fix round AH); a different choice is said on the line, not dropped in silence
			Terra.Geodesy.ICrs? side = Terra.Geodesy.ModelCrs.TryResolve(SidecarCrsFile.Find(f.Path)?.Crs ?? "");
			return f with { ChosenOver = (side == null || PrjCheck.SameSystem(side, crs, f.Extent)) ? "" : text };
		}
		if (crs == null || (f.Crs.Length > 0 && !f.CrsMissing))
		{
			// a file that states its own system keeps it: the named one is only for files that state none
			return f;
		}
		return f with
		{
			Crs = text,
			CrsName = crs.Name,
			CrsMissing = false,
			CrsUnknown = false,
			CrsNamed = true,
			UnitId = Terra.Geodesy.VerticalUnitChoice.DefaultFor(text),
			Level = (f.Level == "BLOCK" && f.Problem.Length == 0) ? "PASS" : f.Level
		};
	}

	public static DataFileInfo Describe(string path, FileStatus? status)
	{
		if (!File.Exists(path))
		{
			return new DataFileInfo
			{
				Path = path,
				Kind = DataKind.Other,
				Level = "BLOCK",
				Problem = "missing",
				Detail = "does not exist"
			};
		}
		IngestItem item;
		try
		{
			item = Ingest.Classify(path, Path.GetDirectoryName(path) ?? "");
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return new DataFileInfo
			{
				Path = path,
				Kind = DataKind.Other,
				Level = "BLOCK",
				Problem = PlainReason.CodeOf(ex).Length > 0 ? PlainReason.CodeOf(ex) : "unreadable",
				Detail = PlainReason.Of(ex)
			};
		}
		return Describe(item, status);
	}

	public static DataFileInfo Describe(IngestItem item, FileStatus? status)
	{
		DataKind dataKind = item.Kind switch
		{
			InputKind.Elevation => DataKind.Elevation, 
			InputKind.PointCloud => DataKind.PointCloud, 
			InputKind.Photo => DataKind.Photo, 
			InputKind.Sidecar => DataKind.Sidecar, 
			InputKind.WorldFile => DataKind.Sidecar, 
			InputKind.TileIndex => DataKind.Skipped, 
			InputKind.Document => DataKind.Skipped, 
			_ => DataKind.Other, 
		};
		string sniffReason = FileSniff.ReasonOf(item.Note);
		IgnNameParser.TryParse(item.Path, out IgnName name);
		string text = status?.Level ?? "";
		string text2 = "";
		string detail = ((status != null && text != "PASS") ? status.Summary : "");
		string readError = "";
		if (item.Kind == InputKind.TileIndex || item.Kind == InputKind.Document)
		{
			// not elevation data: skipped, nothing is wrong (FixZ)
			text = "INFO";
			detail = item.Note;
		}
		else if (item.Kind == InputKind.Other)
		{
			text = "BLOCK";
			if (item.Note.StartsWith("TIFF that cannot be used", StringComparison.Ordinal) || item.Note.StartsWith("file that cannot be read", StringComparison.Ordinal) || item.Note.StartsWith("folder that cannot be opened", StringComparison.Ordinal))
			{
				string code = NoteCode(item.Note);
				text2 = code.Length > 0 ? code : "unreadable";
				int colon = item.Note.IndexOf(": ", StringComparison.Ordinal);
				readError = (colon >= 0 && code.Length == 0) ? OneSentence(item.Note.Substring(colon + 2)) : "";
			}
			else
			{
				text2 = (sniffReason.Length > 0) ? sniffReason : "unrecognised";
			}
			detail = item.Note;
		}
		else if (text == "BLOCK")
		{
			string summary = status.Summary;
			text2 = (summary.Contains("missing", StringComparison.OrdinalIgnoreCase) ? "missing" : (summary.Contains("georeference", StringComparison.OrdinalIgnoreCase) ? "nogeo" : "unreadable"));
		}
		double? stepMeters = null;
		if (status != null)
		{
			Match match = StepIn.Match(status.Evidence);
			if (match != null && match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				stepMeters = result;
				goto IL_0215;
			}
		}
		if (name != null)
		{
			foreach (string item2 in name.Extra)
			{
				Match match2 = StepInName.Match(item2);
				if (match2 != null && match2.Success)
				{
					stepMeters = (double)int.Parse(match2.Groups[1].Value, CultureInfo.InvariantCulture) + (double)int.Parse(match2.Groups[2].Value, CultureInfo.InvariantCulture) / 100.0;
					break;
				}
			}
		}
		goto IL_0215;
		IL_0215:
		string text3 = status?.Crs ?? "";
		int num = text3.IndexOf(' ');
		if (num > 0)
		{
			text3 = text3.Substring(0, num);
		}
		if (text3.Length == 0 && name != null)
		{
			text3 = name.Srs;
		}
		long points = 0L;
		if (dataKind == DataKind.PointCloud)
		{
			Match match3 = PointsIn.Match(item.Note);
			if (match3 != null && match3.Success && long.TryParse(match3.Groups[1].Value.Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2))
			{
				points = result2;
			}
		}
		SidecarFacts sidecarFacts = null;
		bool sidecarUnreadable = false;
		bool flag = (uint)dataKind <= 1u;
		if (flag && text2.Length == 0)
		{
			string text4 = Sidecar.CandidatePaths(item.Path).FirstOrDefault(File.Exists);
			if (text4 != null)
			{
				try
				{
					if (new FileInfo(text4).Length <= 262144)
					{
						SidecarFacts sidecarFacts2 = SidecarFacts.Parse(File.ReadAllText(text4));
						if (sidecarFacts2.Readable)
						{
							sidecarFacts = sidecarFacts2;
						}
						else
						{
							sidecarUnreadable = true;
						}
					}
					else
					{
						sidecarUnreadable = true;
					}
				}
				catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
				{
					sidecarUnreadable = true;
				}
			}
		}
		string origin = ((name != null || string.Equals(sidecarFacts?.Acquirer, "IGN", StringComparison.OrdinalIgnoreCase)) ? "IGN" : "");
		string mapLayer = "";
		int mapShapes = 0;
		bool lidarIndex = false;
		if (dataKind == DataKind.Skipped)
		{
			if (FileSniff.TryMapInfo(item.Info, out string layer, out int shapes))
			{
				mapLayer = layer;
				mapShapes = shapes;
			}
			lidarIndex = sniffReason.StartsWith("tileindex.", StringComparison.Ordinal) && (FileSniff.LooksLikeLidarIndex(mapLayer) || FileSniff.LooksLikeLidarIndex(System.IO.Path.GetFileNameWithoutExtension(item.Path)));
		}
		string format = "";
		string crsName = "";
		bool crsMissing = false;
		bool crsUnknown = false;
		string unitId = "";
		double[] extent = null;
		bool allUnclassified = false;
		bool sideOnly = false;
		if (dataKind == DataKind.PointCloud)
		{
			if (item.Note.Contains("cannot be read", StringComparison.OrdinalIgnoreCase))
			{
				// "LAS/LAZ point cloud that cannot be read: <sentence> (<evidence>)": the sentence is what the person is told
				int colon = item.Note.IndexOf(": ", StringComparison.Ordinal);
				string tail = colon >= 0 ? item.Note.Substring(colon + 2) : "";
				int paren = tail.LastIndexOf(" (", StringComparison.Ordinal);
				string cloudCode = NoteCode(item.Note);
				readError = cloudCode.Length > 0 ? "" : OneSentence(paren > 0 ? tail.Substring(0, paren) : tail);
				text2 = cloudCode.Length > 0 ? cloudCode : "unreadable";
				text = "BLOCK";
			}
			else if (status != null)
			{
				DataProbeResult probe = DataProbe.Cloud(item.Path);
				if (probe.ReadError.Length > 0)
				{
					readError = probe.ReadError;
					text2 = "unreadable";
					text = "BLOCK";
				}
				else
				{
					format = probe.Format;
					crsName = probe.CrsName;
					crsMissing = probe.CrsMissing || probe.CrsUnknown;
					crsUnknown = probe.CrsUnknown;
					unitId = probe.UnitId;
					extent = probe.Extent;
					allUnclassified = probe.AllUnclassified;
					sideOnly = probe.CrsFromSideOnly;
					if (probe.Points > 0)
					{
						points = probe.Points;
					}
					if (text3.Length == 0)
					{
						text3 = probe.Crs;
					}
				}
			}
		}
		else if (dataKind == DataKind.Elevation && status != null && text != "BLOCK")
		{
			FileKind kind = FileKind.Unknown;
			try
			{
				kind = FileDetect.DetectFile(item.Path);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
			sideOnly = kind == FileKind.EsriAscii || kind == FileKind.Xyz;
			DataProbeResult probe = DataProbe.Raster(item.Path, kind, status.Crs);
			if (probe.ReadError.Length == 0)
			{
				format = probe.Format;
				crsName = probe.CrsName;
				crsMissing = probe.CrsMissing || probe.CrsUnknown;
				crsUnknown = probe.CrsUnknown;
				unitId = probe.UnitId;
				extent = probe.Extent;
				if (text3.Length == 0)
				{
					text3 = probe.Crs;
				}
			}
		}
		SidecarCrsFile? side = (sideOnly && text2.Length == 0) ? SidecarCrsFile.Find(item.Path) : null;
		string prjFile = "";
		string prjCrsName = "";
		if ((dataKind == DataKind.PointCloud || dataKind == DataKind.Elevation) && text2.Length == 0 && crsName.Length > 0 && !crsMissing)
		{
			PrjCheck.Differs(item.Path, text3, extent, out prjFile, out prjCrsName);
		}
		return new DataFileInfo
		{
			CrsFromSideOnly = sideOnly,
			SideFile = side is { Readable: true } ? side.FileName : "",
			SideKind = side is { Readable: true } ? side.Kind : "",
			SideUnreadable = side is { Readable: false } ? side.FileName : "",
			PrjFile = prjFile,
			PrjCrsName = prjCrsName,
			Reason = ((dataKind == DataKind.Skipped) ? sniffReason : ""),
			MapLayer = mapLayer,
			MapShapes = mapShapes,
			LidarIndex = lidarIndex,
			Format = format,
			CrsName = crsName,
			CrsMissing = crsMissing,
			CrsUnknown = crsUnknown,
			UnitId = unitId,
			Extent = extent,
			AllUnclassified = allUnclassified,
			ReadError = readError,
			Path = item.Path,
			Kind = dataKind,
			Level = text,
			Problem = text2,
			Detail = detail,
			Origin = origin,
			Product = (name?.Product ?? ""),
			StepMeters = stepMeters,
			Crs = DataSummary.CrsLabel(text3),
			NameTileKey = ((name != null) ? (name.XKm.ToString(CultureInfo.InvariantCulture) + "-" + name.YKm.ToString(CultureInfo.InvariantCulture)) : ""),
			Points = points,
			Sidecar = sidecarFacts,
			SidecarUnreadable = sidecarUnreadable
		};
	}
}
