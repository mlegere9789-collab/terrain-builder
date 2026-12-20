namespace Terra.Core;

public sealed class LabelOptions
{
	public bool Enabled { get; set; }

	public double Spacing { get; set; } = 50.0;


	public double TextHeight { get; set; } = 2.0;


	public bool IndexOnly { get; set; } = true;


	public int Decimals { get; set; } = -1;


	public LabelOrientation Orientation { get; set; }

	public double MaxBendDegrees { get; set; } = 25.0;


	public double Clearance { get; set; } = 0.25;

}
