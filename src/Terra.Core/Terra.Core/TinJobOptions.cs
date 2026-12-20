using System.Collections.Generic;

namespace Terra.Core;

public sealed class TinJobOptions
{
	public TinErrorMode ErrorMode { get; set; }

	public double PercentOfRelief { get; set; } = 0.5;


	public long TargetFaces { get; set; } = 100000L;


	public double TargetFaceTolerance { get; set; } = 0.02;


	public List<DetailZone> Zones { get; set; } = new List<DetailZone>();


	public List<BreakLine> BreakLines { get; set; } = new List<BreakLine>();


	public LodOptions Lod { get; set; } = new LodOptions();


	public List<RedetailRegion> Redetails { get; set; } = new List<RedetailRegion>();


	public bool HasZones => Zones.Count > 0;

	public bool HasBreakLines => BreakLines.Count > 0;
}
