using Terra.Surface;

namespace Terra.Pipeline;

public sealed record MosaicScaleResult(int TilesAcross, int TilesDown, long Nodes, long Valid, long NoData, double Min, double Max, double Mean, ulong BitChecksum, double OpenSeconds, double CensusSeconds, double SeamSeconds, double SensitivitySeconds, double EstimateSeconds, double WindowBuildSeconds, double SmallMosaicWindowBuildSeconds, long WindowFaces, bool WindowVerified, long PeakWorkingSetBytes, long PeakManagedBytes, long LiveAfterStagesBytes, double SeamRatioEw, double SeamRatioNs, SensitivityReport? Sensitivity)
{
	public override string ToString()
	{
		return System.FormattableString.Invariant($"{TilesAcross} x {TilesDown} tiles = {Nodes:N0} nodes ({Valid:N0} valid, {NoData:N0} nodata); open {OpenSeconds:F2} s; census {CensusSeconds:F1} s; seams {SeamSeconds:F1} s; ") + ((Sensitivity != null) ? System.FormattableString.Invariant($"sensitivity {SensitivitySeconds:F1} s; ") : "") + System.FormattableString.Invariant($"estimate {EstimateSeconds:F2} s; 600x600 window build+verify {WindowBuildSeconds:F2} s (same window in a 1-tile mosaic {SmallMosaicWindowBuildSeconds:F2} s); ") + System.FormattableString.Invariant($"peak working set {(double)PeakWorkingSetBytes / 1048576.0:F0} MB, peak managed heap (sampled, includes uncollected garbage) {(double)PeakManagedBytes / 1048576.0:F0} MB, largest live heap after any stage {(double)LiveAfterStagesBytes / 1048576.0:F0} MB");
	}
}
