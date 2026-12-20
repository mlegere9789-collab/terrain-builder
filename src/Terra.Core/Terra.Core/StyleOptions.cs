namespace Terra.Core;

public sealed class StyleOptions
{
	public string Ramp { get; set; } = "hypsometric-soft";


	public double BandInterval { get; set; }

	public double SunAzimuth { get; set; } = 315.0;


	public double SunAltitude { get; set; } = 40.0;


	public double HillshadeStrength { get; set; } = 0.35;


	public double[] SlopeThresholds { get; set; } = new double[4] { 10.0, 20.0, 30.0, 45.0 };


	public SlopeUnit SlopeUnit { get; set; }

	public double[] SlopeThresholdsPercent { get; set; } = new double[4] { 18.0, 36.0, 58.0, 100.0 };


	public string? SlopeRampJson { get; set; }

	public bool HillshadeMulti { get; set; }

	public bool BakeTexture { get; set; }

	public double ContourInterval { get; set; } = 1.0;


	public int IndexInterval { get; set; } = 5;


	public string ColorVision { get; set; } = "off";


	public bool ColorVisionApplyToModel { get; set; }

	public WaterStyleOptions Water { get; set; } = new WaterStyleOptions();


	public string? CustomRampJson { get; set; }

	public MaskStyleOptions Masks { get; set; } = new MaskStyleOptions();


	public string Materials { get; set; } = "Standard";


	public string? MaterialsJson { get; set; }

	public string? LayersJson { get; set; }
}
