using System.Collections.Generic;

namespace Terra.Core;

public sealed class JobImage
{
	[JobPath]
	public string Path { get; set; } = "";


	public string Sha256 { get; set; } = "";


	[JobPath]
	public string Origin { get; set; } = "";


	[JobCoordinate(JobCoordinateKind.HorizontalPairs)]
	public double[]? Bounds { get; set; }

	public bool FitToArea { get; set; }

	public string Role { get; set; } = "Ortho";


	public string? Crs { get; set; }

	public List<GcpSpec>? Gcps { get; set; }

	public string GcpModel { get; set; } = "Auto";


	public int[]? NoDataColor { get; set; }

	public int NoDataTolerance { get; set; }

	public CameraSpec? Camera { get; set; }
}
