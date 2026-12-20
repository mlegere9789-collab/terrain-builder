using System.Collections.Generic;
using Terra.Core;
using Terra.Pipeline.Guards;
using Terra.Surface;

namespace Terra.Pipeline;

public static class AoiGuard
{
	public sealed record Estimate(long Nodes, long Faces, long MemoryBytes, double Seconds);

	public static Estimate Estimate_(GridInfo g, Aoi aoi, SurfaceOptions so, double buffer = 0.0)
	{
		Terra.Surface.Estimate estimate = Estimator.For(Buffering.Grow(aoi, buffer).NodeWindow(g).Intersect(g.Full), so);
		return new Estimate(estimate.Nodes, estimate.Faces, estimate.MemoryBytes, estimate.Seconds);
	}

	public static List<Msg> Evaluate(GridInfo g, Aoi aoi, SurfaceOptions so, IBudget budget, double bufferM = 0.0)
	{
		List<Msg> list = new List<Msg>();
		Estimate estimate = Estimate_(g, aoi, so, bufferM);
		bool flag = so.Mode == SurfaceMode.ExactGrid || so.MaxError <= 0.0;
		if (estimate.Faces > budget.MaxFaces)
		{
			if (flag)
			{
				list.Add(Messages.E140(estimate.Faces, budget.MaxFaces));
			}
			else
			{
				list.Add(Messages.W309((double)estimate.Faces / 1000000.0, (double)budget.MaxFaces / 1000000.0));
			}
		}
		if (estimate.MemoryBytes > budget.MaxMemoryBytes)
		{
			list.Add(new Msg("W354", Severity.Warn, System.FormattableString.Invariant($"The area needs an estimated {(double)estimate.MemoryBytes / 1048576.0:N0} MB (budget {(double)budget.MaxMemoryBytes / 1048576.0:N0} MB) for {estimate.Nodes:N0} nodes."), "", "Use an adaptive mode with a larger error bound, build a smaller area, or raise the memory budget."));
		}
		if (budget.MaxSeconds > 0.0 && estimate.Seconds > budget.MaxSeconds)
		{
			list.Add(new Msg("W355", Severity.Warn, System.FormattableString.Invariant($"The build is estimated to take about {estimate.Seconds:N0} s (budget {budget.MaxSeconds:N0} s)."), "", "Use a smaller area or a larger error bound."));
		}
		return list;
	}
}
