namespace Terra.Core;

public sealed class MaskStyleOptions
{
	public bool Layer { get; set; } = true;


	public bool ColorFilled { get; set; } = true;


	public string FilledColor { get; set; } = "#E000E0";


	public bool ColorWater { get; set; }

	public string WaterColor { get; set; } = "#3B7FC4";


	public string WaterMaterial { get; set; } = "Water";


	public string FilledMaterial { get; set; } = "Filled data";


	public string FilledLayer { get; set; } = "Filled (not data)";


	public string WaterLayer { get; set; } = "Water";

}
