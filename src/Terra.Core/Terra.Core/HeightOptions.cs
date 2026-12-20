namespace Terra.Core;

public sealed class HeightOptions
{
	public HeightMode Mode { get; set; }

	public double Offset { get; set; }

	[JobPath(NameOrPath = true)]
	public string Grid { get; set; } = "";


	public bool Bicubic { get; set; }
}
