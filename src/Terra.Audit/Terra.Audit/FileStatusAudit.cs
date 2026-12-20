using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.IO;

namespace Terra.Audit;

public static class FileStatusAudit
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static FileStatus Of(string path, AuditOptions opt, CancellationToken ct = default(CancellationToken))
	{
		using (Cancel.Scope(ct))
		{
			if (Directory.Exists(path))
			{
				return OfFolder(path, ct);
			}
			if (!File.Exists(path))
			{
				return new FileStatus("BLOCK", "missing", "", "", path + " does not exist");
			}
			IgnNameParser.TryParse(path, out IgnName name);
			string product = name?.Product ?? "";
			IngestItem ingestItem;
			try
			{
				ingestItem = Ingest.Classify(path, Path.GetDirectoryName(path) ?? "");
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				return new FileStatus("BLOCK", "cannot be read", product, "", ex.Message);
			}
			string text = System.FormattableString.Invariant($"{(double)ingestItem.Bytes / 1000000.0:F1} MB");
			switch (ingestItem.Kind)
			{
			case InputKind.Elevation:
			{
				FileKind fileKind = FileDetect.DetectFile(path);
				if ((uint)(fileKind - 1) <= 3u)
				{
					if (ingestItem.Note.Contains("WITHOUT georeference", StringComparison.Ordinal))
					{
						return new FileStatus("BLOCK", "no georeference", product, "", ingestItem.Note + "; " + text);
					}
					var (geoTiffSource, tileInfo) = TileLoader.Load(path, opt);
					using (geoTiffSource)
					{
						if (tileInfo.LoadError != null || geoTiffSource == null)
						{
							return new FileStatus("BLOCK", "cannot be used", product, "", (tileInfo.LoadError?.Text ?? "unreadable") + ((tileInfo.LoadError != null && tileInfo.LoadError.Evidence.Length > 0) ? (" (" + tileInfo.LoadError.Evidence + ")") : ""));
						}
						GridInfo grid = tileInfo.Grid;
						TileStats stats = tileInfo.Stats;
						List<string> list = new List<string>();
						string text2 = string.Join(" ", new string[2] { grid.Horizontal, grid.Vertical }.Where((string x) => !string.IsNullOrEmpty(x)));
						if (Math.Abs(grid.Step - opt.ExpectedStep) > 1E-09)
						{
							list.Add($"step {grid.Step.ToString("0.###", Inv)} m (the usual LiDAR HD step is {opt.ExpectedStep.ToString("0.###", Inv)} m)");
						}
						if (stats != null && stats.NodataCount > 0)
						{
							list.Add(System.FormattableString.Invariant($"{stats.NodataCount:N0} nodata node(s) ({100.0 * (double)stats.NodataCount / (double)Math.Max(1L, grid.NodeCount):F1} %)"));
						}
						if (stats != null && stats.NanCount > 0)
						{
							list.Add(System.FormattableString.Invariant($"{stats.NanCount:N0} NaN node(s)"));
						}
						if (stats != null && ((double)stats.Min < opt.MinPlausibleZ || (double)stats.Max > opt.MaxPlausibleZ))
						{
							list.Add(System.FormattableString.Invariant($"heights {stats.Min:F1} to {stats.Max:F1} m are outside the plausible range"));
						}
						if (name != null && name.Srs.Equals("LAMB93", StringComparison.OrdinalIgnoreCase) && grid.Horizontal.Length > 0 && !grid.Horizontal.Contains("2154", StringComparison.Ordinal))
						{
							list.Add("the name says Lambert-93 but the file says " + grid.Horizontal + " (the file wins)");
						}
						string evidence = $"{grid.Cols} x {grid.Rows} nodes at {grid.Step.ToString("0.###", Inv)} m, {text2}{((stats != null) ? $", heights {stats.Min:F1} to {stats.Max:F1} m" : "")}, {text}";
						return (list.Count == 0) ? new FileStatus("PASS", "grid read and measured", product, text2, evidence) : new FileStatus("WARN", string.Join("; ", list), product, text2, evidence);
					}
				}
				bool flag2 = ingestItem.Note.Contains("WITHOUT georeference", StringComparison.Ordinal) || ingestItem.Note.Contains("cannot", StringComparison.OrdinalIgnoreCase);
				return new FileStatus(flag2 ? "BLOCK" : "PASS", flag2 ? "cannot be used" : "recognised by content", product, "", ingestItem.Note + "; " + text);
			}
			case InputKind.PointCloud:
			{
				bool flag = ingestItem.Note.Contains("cannot be read", StringComparison.OrdinalIgnoreCase);
				return new FileStatus(flag ? "BLOCK" : "PASS", flag ? "cannot be read" : "point cloud recognised by content", product, "", ingestItem.Note + "; " + text);
			}
			case InputKind.Photo:
				return new FileStatus("INFO", "a photo, not elevation data", "", "", ingestItem.Note + "; " + text);
			case InputKind.Sidecar:
			case InputKind.WorldFile:
				return new FileStatus("INFO", "sidecar of a data file", "", "", ingestItem.Note);
			default:
				return ingestItem.Note.Contains("cannot be used", StringComparison.OrdinalIgnoreCase) ? new FileStatus("BLOCK", "cannot be used", product, "", ingestItem.Note + "; " + text) : new FileStatus("WARN", "not recognised", product, "", ingestItem.Note + "; " + text);
			}
		}
	}

	private static FileStatus OfFolder(string dir, CancellationToken ct)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		foreach (string item in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Take(5000))
		{
			ct.ThrowIfCancellationRequested();
			IngestItem ingestItem = Ingest.Classify(item, dir);
			if (ingestItem.Kind == InputKind.Elevation)
			{
				num++;
				if (ingestItem.Note.Contains("WITHOUT georeference", StringComparison.Ordinal) || ingestItem.Note.Contains("cannot", StringComparison.OrdinalIgnoreCase))
				{
					num4++;
				}
			}
			else if (ingestItem.Kind == InputKind.PointCloud)
			{
				num2++;
				if (ingestItem.Note.Contains("cannot be read", StringComparison.OrdinalIgnoreCase))
				{
					num4++;
				}
			}
			else if (ingestItem.Kind == InputKind.Other)
			{
				num3++;
			}
		}
		string evidence = $"{num} elevation grid(s), {num2} point cloud(s), {num3} file(s) not recognised";
		if (num + num2 == 0)
		{
			return new FileStatus("BLOCK", "no elevation data in this folder", "", "", evidence);
		}
		if (num4 <= 0)
		{
			return new FileStatus("PASS", "folder holds elevation data", "", "", evidence);
		}
		return new FileStatus("WARN", $"{num4} file(s) cannot be used", "", "", evidence);
	}
}
