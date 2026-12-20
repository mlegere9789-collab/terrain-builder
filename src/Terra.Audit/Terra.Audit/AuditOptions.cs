using Terra.Core;

namespace Terra.Audit;

public sealed class AuditOptions
{
	public double PlacementTolerance { get; set; } = 0.001;


	public double SpikeThreshold { get; set; } = 2.0;


	public double WaterFlatArea { get; set; } = 2500.0;


	public double SeamRatioLow { get; set; } = 0.8;


	public double SeamRatioHigh { get; set; } = 1.25;


	public double MinPlausibleZ { get; set; } = -500.0;


	public double MaxPlausibleZ { get; set; } = 9000.0;


	public double FarFromOriginKm { get; set; } = 5.0;


	public double ExpectedStep { get; set; } = 0.5;


	public double ExpectedPulseDensity { get; set; } = 10.0;


	public string[] AcceptedProducts { get; set; } = new string[1] { "MNT" };


	public RhinoEnv? Rhino { get; set; }

	public GridWindow? Aoi { get; set; }

	public double[]? AoiBox { get; set; }

	public SurfaceOptions? Surface { get; set; }

	public bool AllowResampling { get; set; }

	public Aoi? AoiArea { get; set; }
}
