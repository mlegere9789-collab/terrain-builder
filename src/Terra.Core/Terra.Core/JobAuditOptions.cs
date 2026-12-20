namespace Terra.Core;

public sealed class JobAuditOptions
{
	public string[] AcceptedProducts { get; set; } = new string[1] { "MNT" };


	public WarnPolicy WarnPolicy { get; set; }

	public double PlacementTolerance { get; set; } = 0.001;


	public double SpikeThreshold { get; set; } = 2.0;


	public double WaterFlatArea { get; set; } = 2500.0;

}
