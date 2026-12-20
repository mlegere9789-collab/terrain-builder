namespace Terra.Core;

public sealed class GcpSpec
{
	public double Col { get; set; }

	public double Row { get; set; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double X { get; set; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double Y { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double Z { get; set; }
}
