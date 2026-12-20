using System;

namespace Terra.Pipeline;

public sealed class BuildSummary
{
	public bool Verified { get; init; }

	public string Status { get; init; } = "";


	public int Parts { get; init; }

	public long Faces { get; init; }

	public string GeometryHash { get; init; } = "";


	public string ReportPath { get; init; } = "";


	public string[] Files { get; init; } = Array.Empty<string>();


	public string[] Messages { get; init; } = Array.Empty<string>();


	public string[] Failed { get; init; } = Array.Empty<string>();

}
