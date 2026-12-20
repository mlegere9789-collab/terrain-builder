namespace Terra.Core;

public sealed class SeaLevelOptions
{
	public bool Detect { get; set; }

	public bool Flatten { get; set; }

	public double ThresholdM { get; set; } = 0.05;


	public double MinAreaM2 { get; set; } = 2500.0;

}
