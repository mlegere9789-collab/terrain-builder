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


	/// <summary>Height system to use when a file states none. Empty = none assumed. "ellipsoidal" names heights counted from the ellipsoid.</summary>
	public string Vertical { get; set; } = "";

	/// <summary>
	/// The unit of the HEIGHTS of a file whose own coordinate system does not state one, named by the person (FixZ): "m", "usft" (US survey feet) or "ft" (international feet). Empty = the same unit as the horizontal
	/// system, as before. Heights are never converted without this or a stated vertical system being said in the audit.
	/// </summary>
	public string VerticalUnit { get; set; } = "";

}
