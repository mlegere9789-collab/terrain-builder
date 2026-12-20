namespace Terra.Core;

public sealed class AreaSpec
{
	public string Name { get; set; } = "Area";


	public Aoi? Aoi { get; set; }

	public SurfaceOverride? Surface { get; set; }

	public bool? SolidEnabled { get; set; }
}
