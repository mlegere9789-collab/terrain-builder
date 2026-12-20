namespace Terra.Core;

public sealed class CutFillOptions
{
	public CutFillDesign Design { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double A { get; set; }

	[JobCoordinate(JobCoordinateKind.Slope)]
	public double B { get; set; }

	[JobCoordinate(JobCoordinateKind.Slope)]
	public double C { get; set; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double X0 { get; set; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double Y0 { get; set; }

	[JobPath]
	public string DesignFile { get; set; } = "";

}
