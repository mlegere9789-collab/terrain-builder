namespace Terra.Core;

public sealed class ControlSurfaceOptions
{
	public bool Enabled { get; set; }

	public double Tolerance { get; set; } = 0.05;


	public int Degree { get; set; } = 3;

}
