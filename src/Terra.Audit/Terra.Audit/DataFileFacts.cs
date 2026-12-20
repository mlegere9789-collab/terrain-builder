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
				Problem = "unreadable",
				Detail = ex.Message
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
			_ => DataKind.Other, 
		};
		IgnNameParser.TryParse(item.Path, out IgnName name);
		string text = status?.Level ?? "";
		string text2 = "";
		string detail = ((status != null && text != "PASS") ? status.Summary : "");
		if (item.Kind == InputKind.Other)
		{
			text = "BLOCK";
			text2 = (item.Note.StartsWith("TIFF that cannot be used", StringComparison.Ordinal) ? "unreadable" : "unrecognised");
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
		return new DataFileInfo
		{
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
