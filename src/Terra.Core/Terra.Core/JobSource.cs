namespace Terra.Core;

public sealed class JobSource
{
	[JobPath]
	public string Origin { get; set; } = "";


	[JobPath]
	public string Path { get; set; } = "";


	public string Sha256 { get; set; } = "";


	public string Product { get; set; } = "MNT";


	/// <summary>Coordinate system to use when a file states none. Empty = none assumed (the audit then blocks with E201).</summary>
	public string Crs { get; set; } = "";


	/// <summary>Height system to use when a file states none. Empty = none assumed.</summary>
	public string Vertical { get; set; } = "";

}
