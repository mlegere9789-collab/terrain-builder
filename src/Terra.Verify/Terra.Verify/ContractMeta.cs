using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Verify;

public sealed class ContractMeta
{
	public string Title { get; init; } = "Accuracy contract report";


	public string PluginVersion { get; init; } = "";


	public string RhinoVersion { get; init; } = "not running inside Rhino (headless build)";


	public string Runtime { get; init; } = "";


	public string Machine { get; init; } = "";


	public string JobSha256 { get; init; } = "";


	public string LayerName { get; init; } = "";


	public string PartName { get; init; } = "";


	public string Attribution { get; init; } = "IGN - Programme LiDAR HD";


	public string License { get; init; } = "Licence Ouverte / Etalab 2.0";


	public string? CanonicalHash { get; init; }

	public string? StoredHash { get; init; }

	public DateTime? StampUtc { get; init; }

	public IReadOnlyList<(string Path, string Sha256)> Sources { get; init; } = Array.Empty<(string, string)>();


	public IReadOnlyList<string> BuildLog { get; init; } = Array.Empty<string>();


	public IReadOnlyDictionary<string, IReadOnlyList<Metric>> Facts { get; init; } = new Dictionary<string, IReadOnlyList<Metric>>();


	public IReadOnlyList<string> Acknowledged { get; init; } = Array.Empty<string>();


	public CaptureCensus? Capture { get; init; }

	public double? OriginDistanceKm { get; init; }
}
