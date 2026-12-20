using System.Collections.Generic;

namespace Terra.Core;

public sealed class CameraSpec
{
	public double FocalPx { get; set; }

	public double FocalMm { get; set; }

	public double SensorWidthMm { get; set; }

	public double? Cx { get; set; }

	public double? Cy { get; set; }

	public double K1 { get; set; }

	public double K2 { get; set; }

	public double P1 { get; set; }

	public double P2 { get; set; }

	[JobCoordinate(JobCoordinateKind.Xyz)]
	public double[]? Position { get; set; }

	public double YawDeg { get; set; }

	public double PitchDeg { get; set; } = 90.0;


	public double RollDeg { get; set; }

	public double[]? Rotation { get; set; }

	public List<GcpSpec> Gcps { get; set; } = new List<GcpSpec>();


	public bool Refine { get; set; } = true;

}
