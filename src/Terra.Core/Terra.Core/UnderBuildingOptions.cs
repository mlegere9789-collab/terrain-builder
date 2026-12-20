namespace Terra.Core;

public sealed class UnderBuildingOptions
{
	public bool Enabled { get; set; }

	public double CellSize { get; set; }

	public double MinArea { get; set; } = 16.0;


	public int BuildingClass { get; set; } = 6;


	public double MinBuildingFraction { get; set; } = 0.25;


	public bool OnlyBuildings { get; set; }

	public bool IncludeNodata { get; set; } = true;

}
