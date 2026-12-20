namespace Terra.Core;

public sealed class CurvatureOptions
{
	public CurvatureKind Kind { get; set; }

	public CurvatureMethod Method { get; set; }

	public double ClipPercentile { get; set; } = 98.0;

}
