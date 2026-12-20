namespace Terra.Core;

public sealed class BaseLabelOptions
{
	public bool Enabled { get; set; }

	public string SiteName { get; set; } = "";


	public bool ShowScale { get; set; } = true;


	public double ScaleDenominator { get; set; }

	public bool ShowNorthArrow { get; set; } = true;


	public bool ShowCoordinates { get; set; } = true;


	public double TextHeight { get; set; } = 4.0;


	public bool Engrave { get; set; }

	public double EngraveDepth { get; set; } = 0.5;


	public double LineWidthFraction { get; set; } = 0.14;

}
