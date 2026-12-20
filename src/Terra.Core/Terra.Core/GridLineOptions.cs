namespace Terra.Core;

public sealed class GridLineOptions
{
	public bool Enabled { get; set; }

	public double Interval { get; set; }

	public int TargetLines { get; set; } = 6;


	public GridLabelStyle LabelStyle { get; set; }

	public bool Crosses { get; set; }

	public double TickFraction { get; set; } = 0.08;

}
