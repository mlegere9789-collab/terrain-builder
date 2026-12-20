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


	/// <summary>No real height or depth, on Earth or on another planet, has this size in metres: a value beyond it is a fill value the file did not declare (blocks, E1150).</summary>
	public double ImpossibleZ { get; set; } = 100000.0;


	public double FarFromOriginKm { get; set; } = 5.0;


	public double ExpectedStep { get; set; } = 0.5;


	/// <summary>Pulses per m2 the provider promises (0 = none stated, nothing is compared). Tiles recognised as IGN LiDAR HD use its published 10 per m2 when this is 0.</summary>
	public double ExpectedPulseDensity { get; set; }


	/// <summary>The credit the job names for the data (Verify.EffectiveAttribution()); "" = none, the audit then says what was recognised.</summary>
	public string Attribution { get; set; } = "";


	public string[] AcceptedProducts { get; set; } = new string[1] { "MNT" };


	public RhinoEnv? Rhino { get; set; }

	public GridWindow? Aoi { get; set; }

	public double[]? AoiBox { get; set; }

	public SurfaceOptions? Surface { get; set; }

	public bool AllowResampling { get; set; }

	public Aoi? AoiArea { get; set; }
}
