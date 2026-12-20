using System.IO;

namespace Terra.Core;

public sealed record DataFileInfo
{
	public string Path { get; init; } = "";


	public DataKind Kind { get; init; }

	public string Level { get; init; } = "";


	public string Problem { get; init; } = "";


	public string Detail { get; init; } = "";


	public string Origin { get; init; } = "";


	public string Product { get; init; } = "";


	public double? StepMeters { get; init; }

	public string Crs { get; init; } = "";


	public string NameTileKey { get; init; } = "";


	public long Points { get; init; }

	public SidecarFacts? Sidecar { get; init; }

	public bool SidecarUnreadable { get; init; }

	public string FileName => System.IO.Path.GetFileName(Path.TrimEnd(System.IO.Path.DirectorySeparatorChar, '/'));
}
