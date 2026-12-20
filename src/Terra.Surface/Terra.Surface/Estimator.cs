using System;
using Terra.Core;

namespace Terra.Surface;

public static class Estimator
{
	public static Estimate For(GridWindow win, SurfaceOptions opt, double nodesPerSecond = 1500000.0, double adaptiveReduction = 20.0)
	{
		long count = win.Count;
		long num = Math.Max(0L, (long)(win.Cols - 1) * (long)(win.Rows - 1));
		long num2 = ((opt.Mode == SurfaceMode.ExactGrid || opt.MaxError == 0.0) ? (num * 2) : ((long)Math.Max(2.0, (double)(num * 2) / adaptiveReduction)));
		long num3 = ((opt.Mode == SurfaceMode.ExactGrid || opt.MaxError == 0.0) ? count : (num2 / 2 + 2));
		long memoryBytes = count * 4 + num3 * 24 + num2 * 12;
		double seconds = (double)count / nodesPerSecond * (double)((opt.Mode != SurfaceMode.AdaptiveTin) ? 1 : 4);
		return new Estimate(count, num2, num3, memoryBytes, seconds, "Estimate: adaptive reduction factor and rates are placeholders until calibrated (TerrainBenchmark)");
	}
}
