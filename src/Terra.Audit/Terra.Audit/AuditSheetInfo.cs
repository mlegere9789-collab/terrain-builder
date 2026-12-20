using System;
using System.Collections.Generic;

namespace Terra.Audit;

public sealed class AuditSheetInfo
{
	public string Project { get; init; } = "";


	public string JobId { get; init; } = "";


	public string Operator { get; init; } = "";


	public string PluginVersion { get; init; } = "";


	public string RhinoVersion { get; init; } = "";


	public string Attribution { get; init; } = "IGN - Programme LiDAR HD";


	public string License { get; init; } = "Licence Ouverte / Etalab 2.0";


	public IReadOnlyList<string> Acknowledged { get; init; } = Array.Empty<string>();


	public DateTime CreatedUtc { get; init; } = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);


	public string Language { get; init; } = "en";

}
