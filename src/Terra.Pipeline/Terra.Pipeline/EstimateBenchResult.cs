using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Pipeline;

public sealed record EstimateBenchResult(long Nodes, long ActualFaces, double ActualLiveBytes, double ActualSeconds, long QuickFaces, long QuickBytes, double QuickSeconds, long CalibratedFaces, long CalibratedBytes, double CalibratedSeconds, double SpeedFactor, IReadOnlyList<double> TimeRatios)
{
	public double QuickMemoryRatio => (double)QuickBytes / ActualLiveBytes;

	public double CalibratedMemoryRatio => (double)CalibratedBytes / ActualLiveBytes;

	public double BestTimeRatio => TimeRatios.OrderBy((double r) => Math.Abs(r - 1.0)).First();
}
