namespace Terra.Core;

public sealed class LodLevel
{
	public string Name { get; set; } = "";


	public double? MaxError { get; set; }

	public double? ErrorFactor { get; set; }

	public long? TargetFaces { get; set; }
}
