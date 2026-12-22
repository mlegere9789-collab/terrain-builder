using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Terra.Tests.City;

namespace Terra.Tests.FixZ;

/// <summary>Fixtures and helpers of fix round Z (the data list): the small LiDAR-delivery files under tests/data/lidar_delivery, written by tests/data/lidar_delivery/tools.</summary>
internal static class ZKit
{
	public static string Dir(string sub) => Path.Combine(RepoFiles.Root, "tests", "data", "lidar_delivery", sub);

	public static string Cloud(string name) => Path.Combine(Dir("clouds"), name);

	public static string NonData(string name) => Path.Combine(Dir("nondata"), name);

	public static string MassGis(string name) => Path.Combine(Dir("massgis"), name);

	/// <summary>What the wizard knows about one file after its check: the classification, the status of the file and the facts of the data list.</summary>
	public static DataFileInfo Facts(string path)
	{
		IngestItem item = Ingest.ClassifySafe(path, Path.GetDirectoryName(path) ?? "");
		FileStatus status = null;
		if (item.Kind == InputKind.Elevation || item.Kind == InputKind.PointCloud)
		{
			status = FileStatusAudit.Of(path, new AuditOptions());
		}
		return DataFileFacts.Describe(item, status);
	}

	/// <summary>The facts of every file of a folder (what the wizard's "Add folder" produces).</summary>
	public static List<DataFileInfo> FolderFacts(string folder)
	{
		IngestResult r = Ingest.Expand(new[] { folder });
		List<DataFileInfo> list = new List<DataFileInfo>();
		foreach (IngestItem it in r.Items)
		{
			FileStatus status = (it.Kind == InputKind.Elevation || it.Kind == InputKind.PointCloud) ? FileStatusAudit.Of(it.Path, new AuditOptions()) : null;
			list.Add(DataFileFacts.Describe(it, status));
		}
		return list;
	}

	public static string TempDir()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-fixz-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(d);
		return d;
	}
}
