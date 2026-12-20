namespace Terra.Core;

public sealed class ContourOptions
{
	public double? Start { get; set; }

	public ContourSmoothing Smoothing { get; set; }

	public ContourSmoothingMethod SmoothingMethod { get; set; }
}
