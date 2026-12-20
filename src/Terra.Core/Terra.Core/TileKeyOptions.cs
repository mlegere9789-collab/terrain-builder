namespace Terra.Core;

public sealed class TileKeyOptions
{
	public TileKeyMode Mode { get; set; }

	public int CountPerEdge { get; set; } = 1;


	public int WidthNodes { get; set; } = 6;


	public double Depth { get; set; } = 2.0;


	public double HeightFraction { get; set; } = 0.5;

}
