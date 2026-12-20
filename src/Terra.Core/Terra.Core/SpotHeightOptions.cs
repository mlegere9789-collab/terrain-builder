namespace Terra.Core;

public sealed class SpotHeightOptions
{
	public bool Enabled { get; set; }

	public double MinPeakProminence { get; set; } = 2.0;


	public double MinPitProminence { get; set; } = 2.0;


	public double MinSeparation { get; set; }

	public int MaxPerKind { get; set; }

	public int Decimals { get; set; } = 2;


	[JobCoordinate(JobCoordinateKind.HorizontalPairs)]
	public double[]? UserPointsXY { get; set; }
}
