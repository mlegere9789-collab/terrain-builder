namespace Terra.Core;

public sealed class FillOptions
{
	public double IdwPower { get; set; } = 2.0;


	public int IdwNeighbours { get; set; } = 8;


	public int MinCurvatureMaxIterations { get; set; } = 20000;


	public double MinCurvatureTolerance { get; set; } = 1E-08;


	public double MinCurvatureDirectMemoryMB { get; set; } = 700.0;


	[JobPath]
	public string OtherSourcePath { get; set; } = "";


	public string OtherSourceSha256 { get; set; } = "";


	public double OtherSourceMaxGap { get; set; }
}
