using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class WaterStyleOptions
{
	public WaterSource Source { get; set; }

	public string Color { get; set; } = "#4F86B5";


	public string MaterialName { get; set; } = "Water (glass-like)";


	public double Transparency { get; set; } = 0.55;


	public double Shine { get; set; } = 0.8;


	public double Opacity { get; set; } = 1.0;


	public double ShadeStrength { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double Level { get; set; }

	public double Tolerance { get; set; } = 0.05;


	public double MinArea { get; set; } = 2500.0;


	[JsonIgnore]
	public IWaterMask? Mask { get; set; }
}
